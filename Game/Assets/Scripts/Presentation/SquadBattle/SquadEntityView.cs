using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Core.Monsters;
using PlanetDiscover.Core.SquadBattle;
using PlanetDiscover.Presentation.Combat;
using PlanetDiscover.Presentation.ConstructionVfx;
using PlanetDiscover.Presentation.Cosmos;
using UnityEngine;
using UnityEngine.UI;

namespace PlanetDiscover.Presentation.SquadBattle
{
    /// <summary>
    /// Visual 3D de uma entidade da simulação: modelo (FBX existente ou placeholder), anel de seleção, brilho de facção,
    /// animação humanoide via <see cref="HeroAnimationController"/>, drivers de monstros planetários/espaciais
    /// (<see cref="PlanetaryMonsterAnimationDriver"/> / <see cref="SpaceMonsterAnimationDriver"/> /
    /// <see cref="UniversalMonsterIdleAndCombatAnimator"/>) ou balanço procedural, e feedback de status via
    /// <see cref="MaterialPropertyBlock"/> (sem vazamento de renderer.material).
    /// </summary>
    public sealed class SquadEntityView : MonoBehaviour
    {
        private const float HoverFlightAltitude = 2.6f;
        private const float AirMinAltitude = 4.5f;
        private const float AirMaxAltitude = 7.5f;
        private const float CosmicMinAltitude = 12.0f;
        private const float CosmicMaxAltitude = 16.5f;
        private const float GravityPulledAltitude = 6.0f;
        private const float EnsnaredFlightAltitude = 0.25f;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        private static readonly Color CloakedAllyTint = new Color(0.56f, 0.72f, 0.90f, 0.38f);
        private static readonly Color CloakedAllyEmission = new Color(0.16f, 0.30f, 0.46f);
        private static readonly Color RevealCyan = new Color(0.24f, 0.95f, 1.00f);
        private static readonly Color RevealGold = new Color(1.00f, 0.86f, 0.38f);
        private static readonly Color ShieldCyan = new Color(0.28f, 0.90f, 1.00f);
        private static readonly Color ShieldGold = new Color(1.00f, 0.84f, 0.42f);
        private static readonly Color GravityPullTint = new Color(0.66f, 0.60f, 1.00f, 1f);
        private static readonly Color GravityPullEmission = new Color(0.26f, 0.16f, 0.56f);
        private static readonly Color EnsnareTint = new Color(0.68f, 0.86f, 0.82f, 1f);
        private static readonly Color EnsnareEmission = new Color(0.14f, 0.32f, 0.28f);
        private static readonly Color PoisonTint = new Color(0.58f, 0.96f, 0.44f, 1f);
        private static readonly Color PoisonEmission = new Color(0.18f, 0.46f, 0.12f);
        private static readonly Color ArmorShredTint = new Color(1.00f, 0.56f, 0.38f, 1f);
        private static readonly Color ArmorShredEmission = new Color(0.46f, 0.18f, 0.08f);
        private static readonly Color SilenceTint = new Color(0.76f, 0.56f, 1.00f, 1f);
        private static readonly Color SilenceEmission = new Color(0.28f, 0.14f, 0.48f);
        private static readonly Color SiegeEmission = new Color(1.00f, 0.62f, 0.18f);
        private static readonly Color TauntCrimson = new Color(1.00f, 0.22f, 0.26f, 1f);
        private static readonly Color StimpackOrange = new Color(1.00f, 0.40f, 0.12f, 1f);
        private static readonly Color VoidCrystalColor = new Color(1.00f, 0.22f, 0.32f, 1f);

        private static Texture2D _shadowDiscTex;
        private static readonly Dictionary<int, Material> _cloakMaterialCache = new Dictionary<int, Material>();
        private static readonly int SurfaceId = Shader.PropertyToID("_Surface");
        private static readonly int BlendId = Shader.PropertyToID("_Blend");
        private static readonly int SrcBlendId = Shader.PropertyToID("_SrcBlend");
        private static readonly int DstBlendId = Shader.PropertyToID("_DstBlend");
        private static readonly int ZWriteId = Shader.PropertyToID("_ZWrite");

        private static Material GetOrCreateCloakMaterial(Material src)
        {
            if (src == null) return null;
            int id = Unity67IdCompat.LegacyInstanceId(src);
            if (_cloakMaterialCache.TryGetValue(id, out var cached) && cached != null)
                return cached;

            var clone = new Material(src) { name = src.name + "_Cloak" };
            if (clone.HasProperty(SurfaceId)) clone.SetFloat(SurfaceId, 1f);
            if (clone.HasProperty(BlendId)) clone.SetFloat(BlendId, 0f);
            clone.SetOverrideTag("RenderType", "Transparent");
            clone.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            clone.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            clone.DisableKeyword("_ALPHATEST_ON");
            if (clone.HasProperty(SrcBlendId)) clone.SetFloat(SrcBlendId, (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            if (clone.HasProperty(DstBlendId)) clone.SetFloat(DstBlendId, (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            if (clone.HasProperty(ZWriteId)) clone.SetFloat(ZWriteId, 0f);
            clone.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            if (clone.HasProperty(BaseColorId))
            {
                var c = clone.GetColor(BaseColorId);
                c.a = CloakedAllyTint.a;
                clone.SetColor(BaseColorId, c);
            }
            if (clone.HasProperty(ColorId))
            {
                var c = clone.GetColor(ColorId);
                c.a = CloakedAllyTint.a;
                clone.SetColor(ColorId, c);
            }
            _cloakMaterialCache[id] = clone;
            return clone;
        }

        private const float CompletionPopDuration = 0.45f;
        private const float WorldBarCanvasWidth = 276f;
        private const float WorldBarCanvasHeight = 76f;
        private const float WorldBarWidth = 222f;
        private const float WorldBarHeight = 40f;
        private const float WorldBarIconSize = 38f;
        private const string BuildFrameAnuPath = "Textures/UI/ConstructionVfx/frame_build_progress_anu_9s";
        private const string BuildFrameArchonPath = "Textures/UI/ConstructionVfx/frame_build_progress_archon_9s";
        private const string BuildIconScaffoldPath = "Textures/UI/ConstructionVfx/icon_build_scaffold";
        private const string BuildIconUpgradingPath = "Textures/UI/ConstructionVfx/icon_build_upgrading";
        private const string WorldBarFontPath = "Fonts/PlanetDiscoverRunic";

        private static Texture2D _barFillWhiteTex;
        private static Sprite _barFillWhiteSprite;
        private static Sprite _frameBuildAnuSprite;
        private static Sprite _frameBuildArchonSprite;
        private static Sprite _iconBuildScaffoldSprite;
        private static Sprite _iconBuildUpgradingSprite;
        private static Font _worldBarFont;
        private static bool _worldBarAssetsLoaded;

        public static void ClearStaticCaches()
        {
            foreach (var kv in _cloakMaterialCache)
            {
                if (kv.Value != null) SquadVisualKit.SafeDestroy(kv.Value);
            }
            _cloakMaterialCache.Clear();
            if (_shadowDiscTex != null)
            {
                SquadVisualKit.SafeDestroy(_shadowDiscTex);
                _shadowDiscTex = null;
            }
            if (_barFillWhiteSprite != null)
            {
                SquadVisualKit.SafeDestroy(_barFillWhiteSprite);
                _barFillWhiteSprite = null;
            }
            if (_barFillWhiteTex != null)
            {
                SquadVisualKit.SafeDestroy(_barFillWhiteTex);
                _barFillWhiteTex = null;
            }
            _frameBuildAnuSprite = null;
            _frameBuildArchonSprite = null;
            _iconBuildScaffoldSprite = null;
            _iconBuildUpgradingSprite = null;
            _worldBarFont = null;
            _worldBarAssetsLoaded = false;
        }

        private static Texture2D ShadowDiscTexture
        {
            get
            {
                if (_shadowDiscTex != null) return _shadowDiscTex;
                const int n = 64;
                _shadowDiscTex = new Texture2D(n, n, TextureFormat.RGBA32, false)
                {
                    name = "SquadAirShadowDisc",
                    wrapMode = TextureWrapMode.Clamp
                };
                var px = new Color32[n * n];
                for (int y = 0; y < n; y++)
                {
                    for (int x = 0; x < n; x++)
                    {
                        float dx = (x + 0.5f) / n * 2f - 1f;
                        float dy = (y + 0.5f) / n * 2f - 1f;
                        float r = Mathf.Sqrt(dx * dx + dy * dy);
                        float a = 1f - Mathf.SmoothStep(0.68f, 0.96f, r);
                        px[y * n + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(a) * 255f));
                    }
                }
                _shadowDiscTex.SetPixels32(px);
                _shadowDiscTex.Apply(false, true);
                return _shadowDiscTex;
            }
        }

        public int EntityId;
        public SquadEntityKind Kind;
        public SquadFaction Faction;
        public SquadFaction ViewerFaction = SquadFaction.Expedition;
        public float PickRadius = 0.8f;
        public float VisualHeight = 1.8f;
        public bool IsDying;

        private Transform _motionRoot;
        private Transform _model;
        private GameObject _ring;
        private GameObject _teamGlow;
        private GameObject _airShadow;
        private GameObject _cosmicShadow;
        private GameObject _groundContactShadow;
        private GameObject _groundAnchorDisc;
        private GameObject _detectorRing;
        private MeshRenderer _detectorRingRenderer;
        private float _detectorRadius;
        private bool _isDetectorUnit;
        private GameObject _shieldDome;
        private MeshRenderer _shieldDomeRenderer;
        private GameObject _ensnareWeb;
        private GameObject _gravityBeam;
        private GameObject _revealRing;
        private GameObject _tauntRing;
        private GameObject _stimpackGlow;
        private GameObject _silenceRing;
        private GameObject _poisonRing;
        private GameObject _armorShredRing;
        private GameObject _buildVisual;
        private GameObject _tierEvoRoot;
        private Transform _tierOrbiterRoot;
        private Transform _tierUpperHalo;
        private string _activeBuildingTierPath;
        private int _appliedBuildingTier = -1;
        private int _appliedBuildingLevel = -1;
        private bool _appliedBuildingComplete;
        private float _baseBuildingHeight = 3.5f;
        private float _baseBuildingFootprintSize = 4f;
        private float _baseBuildingPickRadius = 2.2f;
        private float _tierExtraHeight;
        private Color _tierEmissionBoost = Color.black;
        private ConstructionUpgradeVfxRig _constructionRig;
        private bool _wasUnderConstruction;
        private bool _wasUpgrading;
        private int _lastCompletedLevel = 1;
        private bool _constructionRigActive;
        private float _lastConstructionProgress01;
        private bool _lastConstructionIsUpgrade;
        private float _completionPopTimer;
        private Vector3 _buildVisualBaseLocalPos;
        private bool _appliedHammerOffset;
        private GameObject _worldProgressRoot;
        private Canvas _worldProgressCanvas;
        private Image _worldProgressIconImg;
        private Image _worldProgressFrameImg;
        private RectTransform _worldProgressFillSlot;
        private RectTransform _worldProgressFillRt;
        private Image _worldProgressFillImg;
        private Image _worldProgressSheenImg;
        private Text _worldProgressLabel;
        private bool _worldProgressLastArchon;
        private bool _worldProgressLastUpgrade;
        private bool _worldProgressStyled;
        private int _worldProgressLastLayer = -1;
        private int _worldProgressLastPct = -1;
        private int _worldProgressLastSec = -1;
        private int _worldProgressLastTargetLv = -1;
        private float _deathStartAltitude;
        private Vector3 _deathStartMotionPos;
        private Quaternion _deathStartMotionRot = Quaternion.identity;
        private Vector3 _deathStartMotionScale = Vector3.one;
        private HeroAnimationController _anim;
        private CharacterWeaponAttachmentController _weaponCtrl;
        private UniversalMonsterIdleAndCombatAnimator _monsterAnim;
        private PlanetaryMonsterAnimationDriver _planetaryAnim;
        private SpaceMonsterAnimationDriver _spaceAnim;
        private Renderer[] _renderers;
        private UnityEngine.Rendering.ShadowCastingMode[] _originalShadowModes;
        private Material[][] _originalSharedMaterials;
        private Material[][] _cloakSharedMaterials;
        private bool[] _isCloakSwapped;
        private bool[] _isBodyRenderer;
        private bool[] _isMultiMaterial;
        private bool[] _hasInitialMpbEmission;
        private Color[] _initialBaseColors;
        private Color[] _initialEmissionColors;
        private bool[] _hasBaseColorProp;
        private bool[] _hasColorProp;
        private bool[] _hasEmissionProp;
        private bool _visible = true;
        private bool _selected;
        private bool _airShadowActive;
        private bool _cosmicShadowActive;
        private bool _contactShadowActive;
        private bool _anchorActive;
        private float _bobPhase;
        private float _workAnimPhase;
        private float _workActionCooldown;
        private float _statusClock;
        private float _dyingTimer;
        private Vector3 _lastPos;
        private float _lastYawDeg;
        private float _attackKick;
        private float _turretKickTimer;
        private const float TurretKickDuration = 0.22f;
        private bool _hadTurretScalePulse;
        private Vector3 _tierUpperHaloBaseScale = Vector3.one;
        private Vector3 _tierOrbiterBaseScale = Vector3.one;
        private bool _isCatalogShip;
        private float _shipBankAngle;
        private float _hitFlashTimer;
        private float _hitFlashDuration = 0.22f;
        private bool _hitFlashBlocked;
        private float _hitReactCooldown;
        private int _attackComboStep;
        private float _lastAttackEventTime = -999f;
        private bool _guardStanceActive;
        private bool _guardStanceUsesLoopClip;
        private string _equippedWeaponPath;
        private string _humanoidProfileId;
        private float _rangedAttackRange;
        private float _memoryTint = 1f;
        private float _baseFlightAltitude;
        private float _baseShadowSize = 1.6f;
        private SquadAltitudeLayer _baseAltitudeLayer = SquadAltitudeLayer.Ground;
        private float _siegeBlend;
        private bool _hadStatusMpb;
        private Color _lastStatusTintMul = Color.white;
        private float _lastStatusAlphaMul = 1f;
        private Color _lastStatusEmisAdd = Color.black;
        private MaterialPropertyBlock _mpb;
        private List<Material> _ownedMaterials;

        public float FlightAltitude;
        public HeroAnimationController Anim => _anim;
        public CharacterWeaponAttachmentController WeaponController => _weaponCtrl;
        public float LiveVisualHeight => VisualHeight > 0.1f
            ? VisualHeight
            : (Kind == SquadEntityKind.Building
                ? Mathf.Max(0.9f, (_baseBuildingHeight + (_appliedBuildingComplete ? _tierExtraHeight : 0f)) * ComputeBuildingVertScale(Mathf.Max(1, _appliedBuildingLevel)))
                : 1.8f);
        public Vector3 VisualBasePosition => _motionRoot != null ? _motionRoot.position : (transform.position + Vector3.up * FlightAltitude);
        public Vector3 CenterPosition => VisualBasePosition + Vector3.up * (VisualHeight * 0.45f);
        public Vector3 TopPosition => VisualBasePosition + Vector3.up * (VisualHeight + 0.35f);

        public void SetViewerFaction(SquadFaction viewerFaction)
        {
            ViewerFaction = viewerFaction;
        }

        private void OnDestroy()
        {
            if (_constructionRig != null)
            {
                _constructionRig.SetState(false, 0f, false, false);
                _constructionRig = null;
            }
            _constructionRigActive = false;
            _worldProgressRoot = null;
            _worldProgressCanvas = null;
            _worldProgressIconImg = null;
            _worldProgressFrameImg = null;
            _worldProgressFillSlot = null;
            _worldProgressFillRt = null;
            _worldProgressFillImg = null;
            _worldProgressSheenImg = null;
            _worldProgressLabel = null;
            if (_ownedMaterials == null) return;
            for (int i = 0; i < _ownedMaterials.Count; i++)
            {
                if (_ownedMaterials[i] != null)
                    SquadVisualKit.SafeDestroy(_ownedMaterials[i]);
            }
            _ownedMaterials.Clear();
        }

        private static bool IsLegacyFleetShipId(string id)
        {
            return string.Equals(id, "ship_interceptor_t1", StringComparison.OrdinalIgnoreCase)
                || string.Equals(id, "ship_interceptor_upg", StringComparison.OrdinalIgnoreCase)
                || string.Equals(id, "ship_bomber_t1", StringComparison.OrdinalIgnoreCase)
                || string.Equals(id, "ship_bomber_upg", StringComparison.OrdinalIgnoreCase)
                || string.Equals(id, "ship_artillery_t1", StringComparison.OrdinalIgnoreCase)
                || string.Equals(id, "ship_artillery_upg", StringComparison.OrdinalIgnoreCase);
        }

        private static PlayableShipDefinition FindCatalogShipByModelPath(string modelPath)
        {
            if (string.IsNullOrWhiteSpace(modelPath)) return null;
            var all = PlayableShipCatalog.GetAll();
            for (int i = 0; i < all.Count; i++)
            {
                if (string.Equals(all[i].ModelResourcePath, modelPath, StringComparison.OrdinalIgnoreCase))
                    return all[i];
            }
            string modelId = ExtractModelId(modelPath);
            if (IsLegacyFleetShipId(modelId))
                return PlayableShipVisualHelper.ResolveLegacyFleetVisualShip(modelId);
            return PlayableShipCatalog.TryGetExact(modelId);
        }

        private static string NormalizePath(string path)
        {
            return string.IsNullOrEmpty(path) ? string.Empty : path.Replace('\\', '/');
        }

        private static string ExtractModelId(string modelPath)
        {
            string s = NormalizePath(modelPath).Trim();
            int slash = s.LastIndexOf('/');
            if (slash >= 0) s = s.Substring(slash + 1);
            if (s.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase))
                s = s.Substring(0, s.Length - 4);
            return s.Replace("(Clone)", string.Empty).Trim();
        }

        private static PlanetaryMonsterSpeciesDef ClonePlanetarySpeciesForRts(
            PlanetaryMonsterSpeciesDef src, float targetHeightMeters, bool isFlying)
        {
            if (src == null) return null;
            return new PlanetaryMonsterSpeciesDef
            {
                SpeciesId = src.SpeciesId,
                MapId = src.MapId,
                PlanetId = src.PlanetId,
                NamePt = src.NamePt,
                NameEn = src.NameEn,
                LocomotionMode = isFlying && src.LocomotionMode == PlanetaryMonsterLocomotionMode.Grounded
                    ? PlanetaryMonsterLocomotionMode.Hovering
                    : src.LocomotionMode,
                HoverHeightMeters = src.HoverHeightMeters,
                ScaleMeters = Mathf.Max(0.8f, targetHeightMeters),
                HitRadiusMeters = Mathf.Max(0.5f, targetHeightMeters * 0.5f),
                PrimaryHex = src.PrimaryHex,
                SecondaryHex = src.SecondaryHex,
                ModelResourcePath = src.ModelResourcePath,
                TexturePrefix = src.TexturePrefix
            };
        }

        private static SpaceMonsterSpeciesDef CloneSpaceSpeciesForRts(
            SpaceMonsterSpeciesDef src, float targetHeightMeters)
        {
            if (src == null) return null;
            return new SpaceMonsterSpeciesDef
            {
                SpeciesId = src.SpeciesId,
                NamePt = src.NamePt,
                NameEn = src.NameEn,
                ThreatTier = src.ThreatTier,
                ScaleMeters = Mathf.Clamp(targetHeightMeters, 1f, 8f),
                HitRadiusMeters = Mathf.Max(0.5f, targetHeightMeters * 0.5f),
                PrimaryHex = src.PrimaryHex,
                SecondaryHex = src.SecondaryHex,
                ModelResourcePath = src.ModelResourcePath
            };
        }

        private static float ComputeBaseAltitude(SquadEntity e)
        {
            if (e == null || e.Unit == null) return 0f;
            var layer = e.Unit.ResolveAltitudeLayer();
            if (layer == SquadAltitudeLayer.Cosmic)
                return Mathf.Clamp(e.Unit.FlightAltitude, CosmicMinAltitude, CosmicMaxAltitude);
            if (layer == SquadAltitudeLayer.Air)
                return Mathf.Clamp(e.Unit.FlightAltitude, AirMinAltitude, AirMaxAltitude);
            if ((e.Unit.Tags & SquadUnitTags.Hover) != 0)
                return HoverFlightAltitude;
            return 0f;
        }

        private float ComputeTargetAltitude(SquadEntity e)
        {
            if (e == null || e.Unit == null) return 0f;
            var eff = e.EffectiveAltitudeLayer;
            if (_baseAltitudeLayer == SquadAltitudeLayer.Cosmic)
            {
                if (eff == SquadAltitudeLayer.Ground && e.EnsnareTimer > 0f)
                    return EnsnaredFlightAltitude;
                if (e.GravityPulledTimer > 0f || eff == SquadAltitudeLayer.Air)
                    return GravityPulledAltitude;
                return _baseFlightAltitude;
            }
            if (_baseAltitudeLayer == SquadAltitudeLayer.Air)
            {
                if (e.EnsnareTimer > 0f || eff == SquadAltitudeLayer.Ground)
                    return EnsnaredFlightAltitude;
                return _baseFlightAltitude;
            }
            if (_baseFlightAltitude > 0.1f)
            {
                return e.EnsnareTimer > 0f ? EnsnaredFlightAltitude : _baseFlightAltitude;
            }
            return 0f;
        }

        public static SquadEntityView Create(SquadEntity e, Transform parent)
            => Create(e, parent, false);

        public static SquadEntityView Create(SquadEntity e, Transform parent, bool nearVoidBase)
        {
            var go = new GameObject(e.Kind + "_" + e.DefId + "_" + e.Id);
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(e.Pos.X, 0f, e.Pos.Z);
            go.transform.rotation = Quaternion.Euler(0f, e.FacingDeg, 0f);
            var v = go.AddComponent<SquadEntityView>();
            v.EntityId = e.Id; v.Kind = e.Kind; v.Faction = e.Faction;
            v._baseAltitudeLayer = e.Unit != null ? e.Unit.ResolveAltitudeLayer() : SquadAltitudeLayer.Ground;
            v._baseFlightAltitude = ComputeBaseAltitude(e);
            v.FlightAltitude = v.ComputeTargetAltitude(e);
            v._bobPhase = (e.Id * 0.37f) % 6.28f;
            v._lastYawDeg = e.FacingDeg;
            v.Build(e, nearVoidBase);
            v._lastPos = go.transform.position;
            return v;
        }

        private void Build(SquadEntity e, bool nearVoidBase)
        {
            var team = SquadVisualKit.FactionColor(e.Faction);
            if (e.IsResource)
            {
                bool metal = e.DefId == SquadCatalog.ResMetal;
                bool organic = e.DefId == SquadCatalog.ResOrganic;
                bool crimsonCrystal = !metal && !organic && nearVoidBase;
                Color resColor = metal ? SquadVisualKit.MetalColor : organic ? SquadVisualKit.OrganicColor : crimsonCrystal ? VoidCrystalColor : SquadVisualKit.CrystalColor;
                GameObject prefab = null;
                string usedResourcePath = null;
                if (metal)
                {
                    prefab = Resources.Load<GameObject>("Models/Props/resource_source_metals");
                    if (prefab != null) usedResourcePath = "Models/Props/resource_source_metals";
                    if (prefab == null)
                    {
                        prefab = Resources.Load<GameObject>("Models/Props/ore_pile_unit");
                        if (prefab != null) usedResourcePath = "Models/Props/ore_pile_unit";
                    }
                }
                else if (organic)
                {
                    prefab = Resources.Load<GameObject>(SquadVisualKit.ResourceOrganicSporeNodePath);
                    if (prefab != null) usedResourcePath = SquadVisualKit.ResourceOrganicSporeNodePath;
                    if (prefab == null)
                    {
                        prefab = Resources.Load<GameObject>("Models/Props/resource_source_organics");
                        if (prefab != null) usedResourcePath = "Models/Props/resource_source_organics";
                    }
                    if (prefab == null)
                    {
                        prefab = Resources.Load<GameObject>("Models/SelvaVyr/Props/prop_vyr_crystal_root_node");
                        if (prefab != null) usedResourcePath = "Models/SelvaVyr/Props/prop_vyr_crystal_root_node";
                    }
                    if (prefab == null)
                    {
                        prefab = Resources.Load<GameObject>("Models/Props/CrystalCluster");
                        if (prefab != null) usedResourcePath = "Models/Props/CrystalCluster";
                    }
                }
                else if (crimsonCrystal)
                {
                    prefab = Resources.Load<GameObject>(SquadVisualKit.ArchonCrimsonCrystalNodePath);
                    if (prefab != null) usedResourcePath = SquadVisualKit.ArchonCrimsonCrystalNodePath;
                    if (prefab == null)
                    {
                        prefab = Resources.Load<GameObject>("Models/TerraNova/tn_ore_crystal_node");
                        if (prefab != null) usedResourcePath = "Models/TerraNova/tn_ore_crystal_node";
                    }
                    if (prefab == null)
                    {
                        prefab = Resources.Load<GameObject>("Models/Props/CrystalCluster");
                        if (prefab != null) usedResourcePath = "Models/Props/CrystalCluster";
                    }
                }
                else
                {
                    prefab = Resources.Load<GameObject>("Models/TerraNova/tn_ore_crystal_node");
                    if (prefab != null) usedResourcePath = "Models/TerraNova/tn_ore_crystal_node";
                    if (prefab == null)
                    {
                        prefab = Resources.Load<GameObject>("Models/Props/CrystalCluster");
                        if (prefab != null) usedResourcePath = "Models/Props/CrystalCluster";
                    }
                }
                GameObject m;
                if (prefab != null)
                {
                    m = Instantiate(prefab, transform);
                    SquadBattleModelVisuals.ApplyTexturesIfUntextured(m, usedResourcePath);
                    foreach (var col in m.GetComponentsInChildren<Collider>(true)) SquadVisualKit.SafeDestroy(col);
                }
                else
                {
                    m = SquadVisualKit.CreateFallbackMeshObject(organic ? "OrganicNode" : "Crystal", transform, Vector3.zero, new Vector3(0.8f, 1.6f, 0.8f), SquadVisualKit.Lit(resColor, 0f, 0.9f, resColor * 1.5f));
                }
                _model = m.transform;
                SquadVisualKit.FitToHeight(_model, metal ? 1.1f : organic ? 1.85f : 2.2f);
                _model.localRotation = Quaternion.Euler(0f, e.Id * 47f, 0f);
                if (!metal) TintEmissive(_model, resColor, crimsonCrystal ? 1.4f : 1.1f);
                VisualHeight = metal ? 1.1f : organic ? 1.85f : 2.2f;
                PickRadius = 1.2f;
                _teamGlow = SquadVisualKit.GroundQuad("ResGlow", transform, 3.2f, SquadVisualKit.Transparent(new Color(resColor.r, resColor.g, resColor.b, 0.35f), SquadVisualKit.GlowTexture, true));
            }
            else if (e.IsBuilding)
            {
                int lv = Mathf.Max(1, e.StructureLevel);
                string basePath = SquadVisualKit.ResolveBuildingBaseModelPath(e.Building);
                _activeBuildingTierPath = SquadVisualKit.TryResolveBuildingTierModelPath(basePath, lv);
                _buildVisual = SquadVisualKit.BuildBuildingVisual(e.Building, transform, lv);
                _model = _buildVisual.transform;
                _buildVisualBaseLocalPos = _buildVisual.transform.localPosition;
                _appliedHammerOffset = false;
                _lastCompletedLevel = lv;
                _wasUnderConstruction = false;
                _wasUpgrading = false;
                _constructionRigActive = false;
                _completionPopTimer = 0f;
                _baseBuildingFootprintSize = e.Footprint * SquadGrid.TileSize;
                _baseBuildingPickRadius = _baseBuildingFootprintSize * 0.55f;
                _baseBuildingHeight = MeasureBuildingBodyHeight(_buildVisual, e.Building);
                VisualHeight = _baseBuildingHeight;
                PickRadius = _baseBuildingPickRadius;
                _ring = SquadVisualKit.GroundQuad("SelectRing", transform, _baseBuildingFootprintSize * 1.25f, SquadVisualKit.Transparent(team, SquadVisualKit.RingTexture, true, 2));
                _teamGlow = SquadVisualKit.GroundQuad("TeamGlow", transform, _baseBuildingFootprintSize * 1.4f, SquadVisualKit.Transparent(new Color(team.r, team.g, team.b, 0.25f), SquadVisualKit.GlowTexture, true, 1), 0.03f);
                ApplyBuildingEvolution(e, forceImmediate: true, refreshRenderers: false);
            }
            else
            {
                var def = e.Unit;
                VisualHeight = def.ModelHeight;
                bool isAirOrCosmic = def.IsFlying || _baseAltitudeLayer != SquadAltitudeLayer.Ground;
                var pivotGo = new GameObject("MotionPivot");
                pivotGo.transform.SetParent(transform, false);
                _motionRoot = pivotGo.transform;
                _motionRoot.localPosition = FlightAltitude > 0.1f ? new Vector3(0f, FlightAltitude, 0f) : Vector3.zero;
                _motionRoot.localRotation = Quaternion.identity;
                _motionRoot.localScale = Vector3.one;

                var catalogShip = isAirOrCosmic ? FindCatalogShipByModelPath(def.ModelPath) : null;
                GameObject m;
                if (catalogShip != null)
                {
                    _isCatalogShip = true;
                    _ownedMaterials = new List<Material>();
                    m = PlayableShipVisualHelper.InstantiateFittedShip(
                        catalogShip,
                        _motionRoot,
                        targetRadius: Mathf.Max(0.95f, def.ModelHeight * 0.58f),
                        lockedHologram: false,
                        disableShadows: false,
                        createdMaterialsOut: _ownedMaterials);
                }
                else
                {
                    GameObject prefab = null;
                    string usedModelPath = def.ModelPath;
                    var genDef = e.IsHero && e.Hero != null ? SquadConquestCatalog.GetArchonGeneral(e.Hero.HeroId) : null;
                    if (genDef != null && !string.IsNullOrEmpty(genDef.ModelPath))
                    {
                        prefab = Resources.Load<GameObject>(genDef.ModelPath);
                        if (prefab != null)
                            usedModelPath = genDef.ModelPath;
                    }
                    if (prefab == null && !string.IsNullOrEmpty(def.ModelPath))
                    {
                        prefab = Resources.Load<GameObject>(def.ModelPath);
                        if (prefab != null)
                            usedModelPath = def.ModelPath;
                    }
                    if (prefab == null && !string.IsNullOrEmpty(def.FallbackModelPath))
                    {
                        prefab = Resources.Load<GameObject>(def.FallbackModelPath);
                        if (prefab != null)
                            usedModelPath = def.FallbackModelPath;
                    }
                    if (prefab == null && genDef != null && !string.IsNullOrEmpty(genDef.FallbackModelPath))
                    {
                        prefab = Resources.Load<GameObject>(genDef.FallbackModelPath);
                        if (prefab != null)
                            usedModelPath = genDef.FallbackModelPath;
                    }
                    if (prefab != null)
                    {
                        m = Instantiate(prefab, _motionRoot);
                        SquadBattleModelVisuals.ApplyTexturesIfUntextured(m, usedModelPath);
                        m.transform.localPosition = Vector3.zero;
                        m.transform.localRotation = Quaternion.identity;
                        var animator = m.GetComponentInChildren<Animator>(true);
                        bool humanoid = animator != null && animator.avatar != null && animator.avatar.isHuman;
                        if (humanoid)
                        {
                            HeroRuntimeSpawnAndLocomotion.ScaleUprightToTargetHeight(m.transform, def.ModelHeight);
                            _humanoidProfileId = ResolveHumanoidProfileId(e, usedModelPath);
                            _anim = HeroRuntimeSpawnAndLocomotion.AttachAmbientHumanoidAnimation(m, HeroMotionState.IdleOrStop, _bobPhase, true, _humanoidProfileId);
                            if (_anim != null)
                            {
                                _anim.UseUnscaledTime = true;
                                _anim.SetFootPlantingEnabled(false);
                                _weaponCtrl = TryAttachHumanoidWeapons(m, animator, _humanoidProfileId);
                                if (_weaponCtrl != null && _anim.ActiveWeaponPreset != null)
                                    _anim.ApplyWeaponMotionStyle(_anim.ActiveWeaponStyle, refreshCurrentClip: false);
                                _anim.SetCombatStance(true, playTransitionAnim: false, forceRefresh: true);
                                _anim.SetCombatReadyIdle(true);
                            }
                        }
                        else
                        {
                            SquadVisualKit.FitToHeight(m.transform, def.ModelHeight);
                            AttachMonsterAnimationDriver(m, usedModelPath, def.ModelHeight, isAirOrCosmic);
                        }
                    }
                    else
                    {
                        var chassisPrefab = Resources.Load<GameObject>("Models/TerraNova/tn_rts_unit_chassis");
                        if (chassisPrefab != null)
                        {
                            m = Instantiate(chassisPrefab, _motionRoot);
                            SquadBattleModelVisuals.ApplyTexturesIfUntextured(m, "Models/TerraNova/tn_rts_unit_chassis");
                            SquadVisualKit.FitToHeight(m.transform, def.ModelHeight);
                            TintEmissive(m.transform, team, 1.15f);
                        }
                        else
                        {
                            var bodyMat = SquadVisualKit.Lit(Color.Lerp(team, Color.gray, 0.5f), 0.4f, 0.5f, team * 0.45f);
                            m = SquadVisualKit.CreateFallbackMeshObject("UnitChassisFallback", _motionRoot, Vector3.zero,
                                new Vector3(def.Radius * 1.5f, Mathf.Max(0.8f, def.ModelHeight), def.Radius * 1.5f), bodyMat);
                        }
                    }
                }
                StripColliders(m);
                _model = m.transform;
                PickRadius = Mathf.Max(0.7f, def.Radius * (isAirOrCosmic ? 2.1f : 1.6f));
                _rangedAttackRange = def.AttackRange;
                float ringSize = e.IsHero ? 2.6f : Mathf.Max(1.4f, def.Radius * 3.2f);
                _ring = SquadVisualKit.GroundQuad("SelectRing", transform, ringSize, SquadVisualKit.Transparent(e.IsHero ? SquadVisualKit.FactionAccent(e.Faction) : team, SquadVisualKit.RingTexture, true, 2));
                _teamGlow = SquadVisualKit.GroundQuad("TeamGlow", transform, ringSize * (e.IsHero ? 1.4f : 1.1f), SquadVisualKit.Transparent(new Color(team.r, team.g, team.b, e.IsHero ? 0.45f : 0.22f), SquadVisualKit.GlowTexture, true, 1), 0.025f);

                bool isHover = _baseFlightAltitude > 0.1f;
                if (isAirOrCosmic || isHover)
                {
                    _baseShadowSize = Mathf.Max(1.4f, def.Radius * 2.8f);
                    _airShadow = SquadVisualKit.GroundQuad(
                        "AirShadow",
                        transform,
                        _baseShadowSize * 1.0f,
                        SquadVisualKit.Transparent(new Color(0.01f, 0.02f, 0.05f, 0.38f), ShadowDiscTexture, false, 0),
                        0.015f);
                    if (_baseAltitudeLayer == SquadAltitudeLayer.Cosmic)
                    {
                        _cosmicShadow = SquadVisualKit.GroundQuad(
                            "CosmicShadow",
                            transform,
                            _baseShadowSize * 1.85f,
                            SquadVisualKit.Transparent(new Color(0.01f, 0.02f, 0.05f, 0.22f), SquadVisualKit.GlowTexture, false, -1),
                            0.012f);
                        Color anchorCol = SquadVisualKit.FactionAccent(e.Faction);
                        _groundAnchorDisc = SquadVisualKit.GroundQuad(
                            "GroundAnchorDisc",
                            transform,
                            _baseShadowSize * 1.15f,
                            SquadVisualKit.Transparent(new Color(anchorCol.r, anchorCol.g, anchorCol.b, 0.36f), SquadVisualKit.RingTexture, true, 1),
                            0.022f);
                    }
                    UpdateGroundProjectionVisuals(e);
                }
                else
                {
                    float contactSize = Mathf.Max(1.05f, def.Radius * 2.6f);
                    _groundContactShadow = SquadVisualKit.GroundQuad(
                        "ContactShadow",
                        transform,
                        contactSize,
                        SquadVisualKit.Transparent(new Color(0.01f, 0.02f, 0.05f, 0.42f), ShadowDiscTexture, false, 0),
                        0.014f);
                    _contactShadowActive = ShouldShowGroundContactShadow();
                    _groundContactShadow.SetActive(_contactShadowActive);
                }

                if (def.IsDetector || (e.Tags & SquadUnitTags.Detector) != 0)
                {
                    _isDetectorUnit = true;
                    _detectorRadius = def.DetectionRadius > 0f ? def.DetectionRadius : def.SightRange;
                    float detDiam = Mathf.Max(4f, _detectorRadius * 2f);
                    var detMat = SquadVisualKit.Transparent(new Color(0.24f, 0.92f, 1.00f, 0.28f), SquadVisualKit.RingTexture, true, 3);
                    _detectorRing = SquadVisualKit.GroundQuad("DetectorRangeRing", transform, detDiam, detMat, 0.032f);
                    _detectorRingRenderer = _detectorRing.GetComponent<MeshRenderer>();
                    _detectorRing.SetActive(false);
                }
            }
            if (_ring != null) _ring.SetActive(false);
            _renderers = GetComponentsInChildren<Renderer>(true);
            CaptureInitialRendererColors();
            if (e.IsBuilding && _tierEmissionBoost.maxColorComponent > 0.001f)
            {
                if (_mpb == null) _mpb = new MaterialPropertyBlock();
                for (int i = 0; i < _renderers.Length; i++)
                {
                    if (_isBodyRenderer[i] && _renderers[i] != null)
                        RestoreRendererPropertyBlock(i, _renderers[i]);
                }
            }
        }

        private static void StripColliders(GameObject root)
        {
            if (root == null) return;
            var cols = root.GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < cols.Length; i++)
            {
                if (cols[i] != null)
                    SquadVisualKit.SafeDestroy(cols[i]);
            }
        }

        private static int ResolveBuildingVisualTier(int level)
        {
            if (level >= 5) return 2;
            if (level >= 3) return 1;
            return 0;
        }

        private static float ComputeBuildingHorizScale(int level)
        {
            int lv = Mathf.Clamp(level, 1, 5);
            if (lv >= 5) return 1.14f;
            if (lv >= 3) return 1.07f + (lv - 3) * 0.03f;
            return 1.00f + (lv - 1) * 0.03f;
        }

        private static float ComputeBuildingVertScale(int level)
        {
            int lv = Mathf.Clamp(level, 1, 5);
            if (lv >= 5) return 1.26f;
            if (lv >= 3) return 1.12f + (lv - 3) * 0.05f;
            return 1.00f + (lv - 1) * 0.04f;
        }

        private static bool IsImposingBuilding(SquadBuildingDef def)
        {
            if (def == null) return false;
            return def.IsMain
                || def.StructureBranch == SquadStructureBranch.Citadel
                || def.StructureBranch == SquadStructureBranch.GroundBarracks
                || def.StructureBranch == SquadStructureBranch.MonsterDen
                || def.StructureBranch == SquadStructureBranch.ShipHangar
                || def.Id == SquadCatalog.ExpBarracks || def.Id == SquadCatalog.VoidBarracks
                || def.Id == SquadConquestCatalog.ExpMonsterDen || def.Id == SquadConquestCatalog.VoidMonsterPit
                || def.Id == SquadConquestCatalog.ExpShipHangar || def.Id == SquadConquestCatalog.VoidShipyard;
        }

        private float MeasureBuildingBodyHeight(GameObject visualRoot, SquadBuildingDef def)
        {
            float fallback = def != null ? Mathf.Max(1.0f, def.ModelHeight * (IsImposingBuilding(def) ? 1.12f : 1.0f)) : 3.5f;
            if (visualRoot == null) return fallback;
            var rs = visualRoot.GetComponentsInChildren<Renderer>(true);
            bool hasBounds = false;
            Bounds combined = default;
            float baseWorldY = transform.position.y;
            for (int i = 0; i < rs.Length; i++)
            {
                var r = rs[i];
                if (r == null) continue;
                if (_tierEvoRoot != null && r.transform.IsChildOf(_tierEvoRoot.transform)) continue;
                if (IsChildNamed(r.transform, visualRoot.transform, "FactionTrim")) continue;
                if (!hasBounds)
                {
                    combined = r.bounds;
                    hasBounds = true;
                }
                else
                {
                    combined.Encapsulate(r.bounds);
                }
            }
            if (!hasBounds) return fallback;
            float measured = (combined.max.y - baseWorldY) / Mathf.Max(0.01f, visualRoot.transform.lossyScale.y);
            if (measured <= 0.25f) return fallback;
            float minClamp = def != null ? Mathf.Max(1.0f, def.ModelHeight * 0.55f) : 1.0f;
            float maxClamp = def != null ? Mathf.Max(2.0f, def.ModelHeight * 1.35f) : 14f;
            return Mathf.Clamp(measured, minClamp, maxClamp);
        }

        private static bool IsChildNamed(Transform t, Transform stopAt, string targetName)
        {
            while (t != null && t != stopAt)
            {
                if (string.Equals(t.name, targetName, StringComparison.Ordinal)) return true;
                t = t.parent;
            }
            return false;
        }

        private static GameObject CreateTierBox(string name, Transform parent, Vector3 localPos, Quaternion localRot, Vector3 localScale, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            go.transform.localScale = localScale;
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = SquadVisualKit.SharedUnitBoxMesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            mr.receiveShadows = true;
            return go;
        }

        private static GameObject CreateTierSphere(string name, Transform parent, Vector3 localPos, Vector3 localScale, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = localScale;
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = SquadVisualKit.SharedUnitSphereMesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            return go;
        }

        private void RebuildBuildingTierEvolution(SquadBuildingDef def, int tier)
        {
            if (_tierEvoRoot != null)
            {
                _tierEvoRoot.SetActive(false);
                _tierEvoRoot.transform.SetParent(null, false);
                SquadVisualKit.SafeDestroy(_tierEvoRoot);
                _tierEvoRoot = null;
            }
            _tierOrbiterRoot = null;
            _tierUpperHalo = null;
            _tierUpperHaloBaseScale = Vector3.one;
            _tierOrbiterBaseScale = Vector3.one;
            _hadTurretScalePulse = false;
            _tierExtraHeight = 0f;

            if (tier <= 0 || _buildVisual == null || def == null) return;

            bool isVoid = def.Faction == SquadFaction.Void;
            Color trimCol = SquadVisualKit.FactionColor(def.Faction);
            Color accentCol = isVoid ? new Color(1.00f, 0.22f, 0.34f) : SquadVisualKit.ExpeditionAccent;
            Color armorCol = isVoid ? new Color(0.14f, 0.08f, 0.20f) : new Color(0.84f, 0.85f, 0.88f);

            var armorMat = SquadVisualKit.Lit(armorCol, isVoid ? 0.72f : 0.62f, 0.58f);
            var trimMat = SquadVisualKit.Lit(Color.Lerp(armorCol, trimCol, 0.65f), 0.55f, 0.72f, trimCol * (tier >= 2 ? 1.55f : 1.15f));
            var accentMat = SquadVisualKit.Lit(accentCol, 0.45f, 0.82f, accentCol * (tier >= 2 ? 1.95f : 1.35f));

            float size = _baseBuildingFootprintSize;
            float halfS = size * 0.5f;
            float h = _baseBuildingHeight;
            var branch = def.StructureBranch;

            _tierEvoRoot = new GameObject("TierEvoRoot");
            _tierEvoRoot.transform.SetParent(_buildVisual.transform, false);
            _tierEvoRoot.transform.localPosition = Vector3.zero;
            _tierEvoRoot.transform.localRotation = Quaternion.identity;
            _tierEvoRoot.transform.localScale = Vector3.one;

            // 1. Anel emissivo na base
            Color baseRingCol = tier >= 2 ? accentCol : trimCol;
            SquadVisualKit.GroundQuad(
                "TierBaseGlowRing",
                _tierEvoRoot.transform,
                size * (tier >= 2 ? 1.24f : 1.12f),
                SquadVisualKit.Transparent(new Color(baseRingCol.r, baseRingCol.g, baseRingCol.b, tier >= 2 ? 0.60f : 0.42f), SquadVisualKit.RingTexture, true, 2),
                0.06f);

            // 2. Frisos perimetrais blindados
            float barThick = Mathf.Clamp(size * 0.045f, 0.16f, 0.42f);
            float barHeight = tier >= 2 ? 0.24f : 0.16f;
            float barLen = size * 0.74f;
            float edgeOff = halfS * 0.90f;
            CreateTierBox("TierTrimN", _tierEvoRoot.transform, new Vector3(0f, 0f, edgeOff), Quaternion.identity, new Vector3(barLen, barHeight, barThick), armorMat);
            CreateTierBox("TierTrimS", _tierEvoRoot.transform, new Vector3(0f, 0f, -edgeOff), Quaternion.identity, new Vector3(barLen, barHeight, barThick), armorMat);
            CreateTierBox("TierTrimE", _tierEvoRoot.transform, new Vector3(edgeOff, 0f, 0f), Quaternion.identity, new Vector3(barThick, barHeight, barLen), armorMat);
            CreateTierBox("TierTrimW", _tierEvoRoot.transform, new Vector3(-edgeOff, 0f, 0f), Quaternion.identity, new Vector3(barThick, barHeight, barLen), armorMat);

            float glowLen = barLen * 0.68f;
            float glowThick = barThick * 0.55f;
            CreateTierBox("TierGlowN", _tierEvoRoot.transform, new Vector3(0f, barHeight, edgeOff), Quaternion.identity, new Vector3(glowLen, 0.06f, glowThick), trimMat);
            CreateTierBox("TierGlowS", _tierEvoRoot.transform, new Vector3(0f, barHeight, -edgeOff), Quaternion.identity, new Vector3(glowLen, 0.06f, glowThick), trimMat);
            CreateTierBox("TierGlowE", _tierEvoRoot.transform, new Vector3(edgeOff, barHeight, 0f), Quaternion.identity, new Vector3(glowThick, 0.06f, glowLen), trimMat);
            CreateTierBox("TierGlowW", _tierEvoRoot.transform, new Vector3(-edgeOff, barHeight, 0f), Quaternion.identity, new Vector3(glowThick, 0.06f, glowLen), trimMat);

            // 3. Quatro pilones / contrafortes / torretas nos cantos conforme o ramo
            float cornerOff = halfS * 0.80f;
            float pylonW = Mathf.Clamp(size * (tier >= 2 ? 0.105f : 0.085f), 0.30f, 1.05f);
            float pylonH;
            switch (branch)
            {
                case SquadStructureBranch.Tower:
                    pylonH = h * (tier >= 2 ? 0.64f : 0.52f);
                    break;
                case SquadStructureBranch.Citadel:
                case SquadStructureBranch.GeneralAltar:
                    pylonH = h * (tier >= 2 ? 0.62f : 0.42f);
                    break;
                case SquadStructureBranch.GroundBarracks:
                case SquadStructureBranch.MonsterDen:
                case SquadStructureBranch.ShipHangar:
                    pylonH = h * (tier >= 2 ? 0.48f : 0.30f);
                    break;
                default:
                    pylonH = h * (tier >= 2 ? 0.56f : 0.36f);
                    break;
            }
            float orbDiam = pylonW * (tier >= 2 ? 0.92f : 0.78f);
            int cornerIdx = 0;
            for (int sx = -1; sx <= 1; sx += 2)
            {
                for (int sz = -1; sz <= 1; sz += 2)
                {
                    var cornerPos = new Vector3(sx * cornerOff, 0f, sz * cornerOff);
                    CreateTierBox("TierPylon" + cornerIdx, _tierEvoRoot.transform, cornerPos, Quaternion.identity, new Vector3(pylonW, pylonH, pylonW), armorMat);
                    CreateTierBox("TierPylonCollar" + cornerIdx, _tierEvoRoot.transform, new Vector3(cornerPos.x, pylonH * 0.72f, cornerPos.z), Quaternion.identity, new Vector3(pylonW * 1.24f, 0.10f, pylonW * 1.24f), trimMat);
                    CreateTierSphere("TierPylonOrb" + cornerIdx, _tierEvoRoot.transform, new Vector3(cornerPos.x, pylonH + orbDiam * 0.36f, cornerPos.z), Vector3.one * orbDiam, tier >= 2 ? accentMat : trimMat);

                    if (branch == SquadStructureBranch.Tower)
                    {
                        float yaw = Mathf.Atan2(sx, sz) * Mathf.Rad2Deg;
                        var barrelRot = Quaternion.Euler(78f, yaw, 0f);
                        float barrelLen = Mathf.Clamp(size * 0.24f, 0.55f, 1.35f);
                        float barrelW = Mathf.Clamp(pylonW * 0.34f, 0.12f, 0.28f);
                        CreateTierBox("TierTurretBarrel" + cornerIdx, _tierEvoRoot.transform,
                            new Vector3(cornerPos.x, pylonH * 0.92f, cornerPos.z), barrelRot,
                            new Vector3(barrelW, barrelLen, barrelW), armorMat);
                        if (tier >= 2)
                        {
                            CreateTierBox("TierTurretBarrelHi" + cornerIdx, _tierEvoRoot.transform,
                                new Vector3(cornerPos.x, pylonH + 0.16f, cornerPos.z), barrelRot,
                                new Vector3(barrelW * 0.85f, barrelLen * 1.15f, barrelW * 0.85f), accentMat);
                        }
                    }
                    cornerIdx++;
                }
            }

            // 4. Halo intermediario
            SquadVisualKit.GroundQuad(
                "TierMidHalo",
                _tierEvoRoot.transform,
                size * 0.96f,
                SquadVisualKit.Transparent(new Color(trimCol.r, trimCol.g, trimCol.b, tier >= 2 ? 0.56f : 0.44f), SquadVisualKit.RingTexture, true, 3),
                h * 0.68f);

            // 5. Evolucao vertical (crista Nv.3 ou pinaculo + orbitadores Nv.5)
            if (tier == 1)
            {
                float crestW = Mathf.Clamp(size * 0.08f, 0.24f, 0.72f);
                float crestH = Mathf.Max(0.35f, h * 0.11f);
                CreateTierSphere("Tier3Crest", _tierEvoRoot.transform, new Vector3(0f, h + crestH * 0.58f, 0f), new Vector3(crestW, crestH, crestW), trimMat);
                _tierExtraHeight = Mathf.Max(0.45f, h * 0.14f);
            }
            else
            {
                var upperHalo = SquadVisualKit.GroundQuad(
                    "Tier5UpperHalo",
                    _tierEvoRoot.transform,
                    size * 0.80f,
                    SquadVisualKit.Transparent(new Color(accentCol.r, accentCol.g, accentCol.b, 0.68f), SquadVisualKit.RingTexture, true, 4),
                    h * 0.94f);
                _tierUpperHalo = upperHalo.transform;
                _tierUpperHaloBaseScale = _tierUpperHalo.localScale;

                float spireW = Mathf.Clamp(size * 0.085f, 0.26f, 0.82f);
                float spireH = Mathf.Max(0.85f, h * 0.24f);
                CreateTierBox("Tier5SpireBase", _tierEvoRoot.transform, new Vector3(0f, h * 0.96f, 0f), Quaternion.Euler(0f, 45f, 0f), new Vector3(spireW * 1.45f, spireH * 0.34f, spireW * 1.45f), armorMat);
                CreateTierBox("Tier5SpireCore", _tierEvoRoot.transform, new Vector3(0f, h * 0.96f + spireH * 0.22f, 0f), Quaternion.Euler(0f, 45f, 0f), new Vector3(spireW * 0.72f, spireH * 0.72f, spireW * 0.72f), accentMat);
                CreateTierSphere("Tier5SpireFinial", _tierEvoRoot.transform, new Vector3(0f, h * 0.96f + spireH, 0f), Vector3.one * (spireW * 0.95f), trimMat);

                var orbRoot = new GameObject("Tier5Orbiters");
                orbRoot.transform.SetParent(_tierEvoRoot.transform, false);
                orbRoot.transform.localPosition = new Vector3(0f, h * 1.08f, 0f);
                float orbRadius = Mathf.Clamp(size * 0.24f, 0.9f, 2.2f);
                float nodeDiam = Mathf.Clamp(size * 0.055f, 0.18f, 0.44f);
                for (int oi = 0; oi < 4; oi++)
                {
                    float ang = oi * (Mathf.PI * 0.5f);
                    var npos = new Vector3(Mathf.Cos(ang) * orbRadius, 0f, Mathf.Sin(ang) * orbRadius);
                    CreateTierSphere("Tier5Node" + oi, orbRoot.transform, npos, Vector3.one * nodeDiam, oi % 2 == 0 ? accentMat : trimMat);
                }
                _tierOrbiterRoot = orbRoot.transform;
                _tierOrbiterBaseScale = _tierOrbiterRoot.localScale;
                _tierExtraHeight = Mathf.Max(1.05f, h * 0.30f);
            }

            SquadBattleController.SetLayerRecursive(_tierEvoRoot, gameObject.layer);
        }

        private void ApplyBuildingEvolution(SquadEntity e, bool forceImmediate, bool refreshRenderers = true)
        {
            if (e == null || e.Building == null || _buildVisual == null) return;
            int lv = Mathf.Max(1, e.StructureLevel);
            int tier = ResolveBuildingVisualTier(lv);
            bool complete = !e.UnderConstruction;
            bool needRendererRefresh = false;

            string basePath = SquadVisualKit.ResolveBuildingBaseModelPath(e.Building);
            string desiredTierPath = SquadVisualKit.TryResolveBuildingTierModelPath(basePath, lv);
            bool needModelSwap = !forceImmediate
                && !string.Equals(desiredTierPath ?? string.Empty, _activeBuildingTierPath ?? string.Empty, StringComparison.OrdinalIgnoreCase);

            if (needModelSwap)
            {
                _buildVisual.SetActive(false);
                _buildVisual.transform.SetParent(null, false);
                SquadVisualKit.SafeDestroy(_buildVisual);
                _tierEvoRoot = null;
                _tierOrbiterRoot = null;
                _tierUpperHalo = null;
                _tierExtraHeight = 0f;
                _buildVisual = SquadVisualKit.BuildBuildingVisual(e.Building, transform, lv);
                _model = _buildVisual.transform;
                _buildVisualBaseLocalPos = _buildVisual.transform.localPosition;
                _appliedHammerOffset = false;
                SquadBattleController.SetLayerRecursive(_buildVisual, gameObject.layer);
                _activeBuildingTierPath = desiredTierPath;
                _baseBuildingHeight = MeasureBuildingBodyHeight(_buildVisual, e.Building);
                needRendererRefresh = true;
            }

            bool completionChanged = forceImmediate || complete != _appliedBuildingComplete;
            bool needEvoRebuild = needModelSwap || forceImmediate || tier != _appliedBuildingTier || (complete && tier >= 1 && _tierEvoRoot == null);
            if (needEvoRebuild)
            {
                RebuildBuildingTierEvolution(e.Building, tier);
                needRendererRefresh = true;
            }

            if (_tierEvoRoot != null && _tierEvoRoot.activeSelf != complete)
                _tierEvoRoot.SetActive(complete);

            bool isVoid = e.Building.Faction == SquadFaction.Void;
            Color trimCol = SquadVisualKit.FactionColor(e.Building.Faction);
            Color accentCol = isVoid ? new Color(1.00f, 0.22f, 0.34f) : SquadVisualKit.ExpeditionAccent;
            Color desiredBoost = (complete && tier >= 1)
                ? (tier >= 2 ? accentCol * 0.42f : trimCol * 0.22f)
                : Color.black;
            if (completionChanged || needEvoRebuild || desiredBoost != _tierEmissionBoost)
            {
                _tierEmissionBoost = desiredBoost;
                needRendererRefresh = true;
            }

            float horizScale = ComputeBuildingHorizScale(lv);
            float vertScale = ComputeBuildingVertScale(lv);
            float progressK = complete ? 1f : Mathf.Lerp(0.15f, 1f, Mathf.Clamp01(e.BuildProgress));
            _buildVisual.transform.localScale = new Vector3(horizScale, progressK * vertScale, horizScale);

            float liveExtraH = complete ? _tierExtraHeight : 0f;
            VisualHeight = Mathf.Max(0.9f, (_baseBuildingHeight + liveExtraH) * vertScale * progressK);

            if (forceImmediate || needModelSwap || lv != _appliedBuildingLevel)
            {
                PickRadius = _baseBuildingPickRadius * horizScale;
                if (_ring != null)
                {
                    float rs = _baseBuildingFootprintSize * 1.25f * horizScale;
                    _ring.transform.localScale = new Vector3(rs, rs, 1f);
                }
                if (_teamGlow != null)
                {
                    float gs = _baseBuildingFootprintSize * 1.40f * horizScale;
                    _teamGlow.transform.localScale = new Vector3(gs, gs, 1f);
                }
            }

            _appliedBuildingTier = tier;
            _appliedBuildingLevel = lv;
            _appliedBuildingComplete = complete;

            if (refreshRenderers && needRendererRefresh)
            {
                Dictionary<Renderer, (Color emis, bool hasEmis, bool hasMpbEmis)> preserved = null;
                if (!needModelSwap && _renderers != null && _initialEmissionColors != null && _hasEmissionProp != null)
                {
                    preserved = new Dictionary<Renderer, (Color, bool, bool)>(_renderers.Length);
                    for (int i = 0; i < _renderers.Length; i++)
                    {
                        var r = _renderers[i];
                        if (r != null && _isBodyRenderer != null && i < _isBodyRenderer.Length && _isBodyRenderer[i])
                        {
                            bool hadMpbEmis = _hasInitialMpbEmission != null && i < _hasInitialMpbEmission.Length && _hasInitialMpbEmission[i];
                            preserved[r] = (_initialEmissionColors[i], _hasEmissionProp[i], hadMpbEmis);
                        }
                    }
                }
                _renderers = GetComponentsInChildren<Renderer>(true);
                _hadStatusMpb = false;
                CaptureInitialRendererColors(preserved);
                if (_mpb == null) _mpb = new MaterialPropertyBlock();
                for (int i = 0; i < _renderers.Length; i++)
                {
                    if (_isBodyRenderer[i] && _renderers[i] != null)
                        RestoreRendererPropertyBlock(i, _renderers[i]);
                }
                RefreshRendererVisibility();
            }
        }

        private static string ResolveHumanoidProfileId(SquadEntity e, string usedModelPath)
        {
            var allProfiles = CharacterActionProfileCatalog.AllProfiles;
            if (e != null && e.IsHero && e.Hero != null)
            {
                if (!string.IsNullOrWhiteSpace(e.Hero.HeroId) && allProfiles.ContainsKey(e.Hero.HeroId))
                    return e.Hero.HeroId;
                if (!string.IsNullOrWhiteSpace(e.Hero.ClassId) && allProfiles.ContainsKey(e.Hero.ClassId))
                    return e.Hero.ClassId;
            }

            if (e != null && e.Unit != null && !string.IsNullOrWhiteSpace(e.Unit.SourceClassOrSpeciesId)
                && allProfiles.ContainsKey(e.Unit.SourceClassOrSpeciesId))
                return e.Unit.SourceClassOrSpeciesId;

            string defId = e != null ? e.DefId : null;
            if (!string.IsNullOrEmpty(defId))
            {
                switch (defId)
                {
                    case SquadCatalog.ExpMelee: return "vanguarda";
                    case SquadCatalog.ExpRanged: return "atirador_fotons";
                    case SquadCatalog.ExpElite: return "ronin_cristal";
                    case SquadCatalog.ExpCaster: return "luminar";
                    case SquadCatalog.ExpSiege: return "lancador_orbital";
                    case SquadCatalog.VoidMelee: return "saqueador";
                    case SquadCatalog.VoidRanged: return "espectro_fase";
                    case SquadCatalog.VoidElite: return "holografico";
                    case SquadCatalog.VoidCaster: return "tecela_neon";
                    case SquadCatalog.VoidSiege: return "arcanista_plasma";
                }
            }

            string modelId = ExtractModelId(usedModelPath).ToLowerInvariant();
            if (!string.IsNullOrEmpty(modelId))
            {
                foreach (var kv in allProfiles)
                {
                    if (modelId.Contains(kv.Key.ToLowerInvariant().Replace("_", string.Empty))
                        || modelId.Contains(kv.Key.ToLowerInvariant()))
                        return kv.Key;
                }
                if (modelId.Contains("hero_female")) return "hero_princess_anu";
                if (modelId.Contains("hero_male")) return "hero_prince_anu";
                if (modelId.Contains("angelica")) return "paladina_solar";
                if (modelId.Contains("valerius")) return "grao_arquiteto_lamina";
                if (modelId.Contains("dante")) return "engenheiro_balistico";
                if (modelId.Contains("lucien")) return "inquisidor_psionico";
                if (modelId.Contains("nyra")) return "hibrida_draconica";
                if (modelId.Contains("rhea")) return "quebradora_sistemas";
                if (modelId.Contains("kieran")) return "mercenario_dimensional";
                if (modelId.Contains("selene")) return "gemea_celeste";
                if (modelId.Contains("noxian")) return "gemeo_abissal";
                if (modelId.Contains("darian")) return "corsario_estelar";
            }

            bool isVoid = e != null && e.Faction == SquadFaction.Void;
            SquadUnitRole role = e != null && e.Unit != null ? e.Unit.Role : SquadUnitRole.Melee;
            switch (role)
            {
                case SquadUnitRole.Caster: return isVoid ? "tecela_neon" : "luminar";
                case SquadUnitRole.Ranged: return isVoid ? "espectro_fase" : "atirador_fotons";
                case SquadUnitRole.Siege: return isVoid ? "arcanista_plasma" : "lancador_orbital";
                case SquadUnitRole.Elite: return isVoid ? "holografico" : "ronin_cristal";
                default: return isVoid ? "saqueador" : "vanguarda";
            }
        }

        private CharacterWeaponAttachmentController TryAttachHumanoidWeapons(GameObject modelGo, Animator animator, string profileId)
        {
            if (modelGo == null || animator == null || animator.avatar == null || !animator.avatar.isHuman)
                return null;

            bool hasHandBone = animator.GetBoneTransform(HumanBodyBones.RightHand) != null
                || animator.GetBoneTransform(HumanBodyBones.LeftHand) != null;
            if (!hasHandBone)
                return null;

            try
            {
                string mainPath;
                string offPath;
                bool dualWield;
                if (CharacterWeaponAttachmentController.IsValeriusProfile(profileId))
                {
                    mainPath = CharacterWeaponAttachmentController.ValeriusLavaBladeResourcePath;
                    offPath = null;
                    dualWield = false;
                }
                else
                {
                    CharacterWeaponAttachmentController.ResolveDefaultLoadoutForProfile(profileId, out mainPath, out offPath, out dualWield);
                }

                bool hasMain = !string.IsNullOrEmpty(mainPath) && Resources.Load<GameObject>(mainPath) != null;
                if (!hasMain) mainPath = null;

                string effectiveOff = dualWield ? mainPath : offPath;
                bool hasOff = !string.IsNullOrEmpty(effectiveOff) && Resources.Load<GameObject>(effectiveOff) != null;
                if (!hasOff) effectiveOff = null;

                if (mainPath == null && effectiveOff == null)
                    return null;

                var wpn = modelGo.GetComponent<CharacterWeaponAttachmentController>()
                    ?? modelGo.AddComponent<CharacterWeaponAttachmentController>();
                wpn.AllowAutoHolster = false;
                if (CharacterWeaponAttachmentController.IsValeriusProfile(profileId) && mainPath != null)
                {
                    wpn.ApplyLoadoutForProfile(profileId);
                }
                else
                {
                    wpn.AttachWeapons(mainPath, effectiveOff, isOffhandShield: !dualWield && !string.IsNullOrEmpty(effectiveOff), enhanceLevel: 0);
                }
                wpn.SetWeaponsHolstered(false);
                _equippedWeaponPath = !string.IsNullOrEmpty(wpn.ActiveRightModelPath) ? wpn.ActiveRightModelPath : mainPath;
                return wpn;
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[SquadEntityView] Falha segura ao acoplar arma para '" + profileId + "': " + ex.Message);
                return null;
            }
        }

        private bool HasWeaponKeyword(params string[] keywords)
        {
            string w = (_equippedWeaponPath ?? string.Empty).ToLowerInvariant();
            string p = (_humanoidProfileId ?? string.Empty).ToLowerInvariant();
            for (int i = 0; i < keywords.Length; i++)
            {
                string kw = keywords[i];
                if (!string.IsNullOrEmpty(kw) && (w.Contains(kw) || p.Contains(kw)))
                    return true;
            }
            return false;
        }

        private string ResolveBlockIdleClipName()
        {
            string presetBlock = _anim != null && _anim.ActiveWeaponPreset != null ? _anim.ActiveWeaponPreset.BlockIdleClip : null;
            if (!string.IsNullOrEmpty(presetBlock) && HeroAnimationController.LoadClipByResourceName(presetBlock) != null)
                return presetBlock;
            if (HeroAnimationController.LoadClipByResourceName(CharacterIdlePersonalityCatalog.ReactionSwordShieldBlockIdle) != null)
                return CharacterIdlePersonalityCatalog.ReactionSwordShieldBlockIdle;
            if (HeroAnimationController.LoadClipByResourceName(CharacterIdlePersonalityCatalog.ReactionAxeBlockIdle) != null)
                return CharacterIdlePersonalityCatalog.ReactionAxeBlockIdle;
            return CharacterIdlePersonalityCatalog.ReactionSwordShieldBlockIdle;
        }

        private void AttachMonsterAnimationDriver(GameObject modelGo, string usedModelPath, float modelHeight, bool isFlying)
        {
            if (modelGo == null) return;
            string normalized = NormalizePath(usedModelPath);
            string speciesId = ExtractModelId(normalized);

            bool isHydraModel = string.Equals(speciesId, "monster_dragao_tres_cabecas", StringComparison.OrdinalIgnoreCase);
            bool isMiniBoss = normalized.IndexOf("StrategicMiniBosses/", StringComparison.OrdinalIgnoreCase) >= 0 || isHydraModel;
            bool isPlanetary = normalized.IndexOf("PlanetaryMonsters/", StringComparison.OrdinalIgnoreCase) >= 0;
            if (isMiniBoss || isPlanetary)
            {
                string lookupId = isHydraModel ? StrategicMiniBossCatalog.IdHydraGeneral : speciesId;
                PlanetaryMonsterSpeciesDef rawSpecies = isMiniBoss
                    ? StrategicMiniBossCatalog.GetBySpeciesId(lookupId)?.Species
                    : PlanetaryMonsterCatalog.GetSpecies(speciesId);
                if (rawSpecies != null)
                {
                    var hostGo = _motionRoot != null ? _motionRoot.gameObject : gameObject;
                    var driver = hostGo.AddComponent<PlanetaryMonsterAnimationDriver>();
                    driver.Initialize(ClonePlanetarySpeciesForRts(rawSpecies, modelHeight, isFlying), modelGo.transform);
                    driver.TriggerSpawn();
                    _planetaryAnim = driver;
                    return;
                }
            }

            bool isSpaceMonster = normalized.IndexOf("SpaceMonsters/", StringComparison.OrdinalIgnoreCase) >= 0;
            if (isSpaceMonster)
            {
                SpaceMonsterSpeciesDef rawSpace = SpaceMonsterCatalog.GetSpecies(speciesId);
                if (rawSpace != null)
                {
                    Vector3 fittedScale = modelGo.transform.localScale;
                    _spaceAnim = SpaceMonsterAnimationDriver.Attach(modelGo, CloneSpaceSpeciesForRts(rawSpace, modelHeight));
                    if (_spaceAnim != null)
                    {
                        // Restaura escala RTS ajustada caso Initialize altere ou fixe piso de 8m para espaco aberto
                        modelGo.transform.localScale = fittedScale;
                        float boundSize = Mathf.Max(6f, modelHeight * 3.5f);
                        var smrs = modelGo.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                        for (int i = 0; i < smrs.Length; i++)
                        {
                            if (smrs[i] != null)
                                smrs[i].localBounds = new Bounds(new Vector3(0f, modelHeight * 0.5f, 0f), new Vector3(boundSize, boundSize, boundSize));
                        }
                        _spaceAnim.TriggerSpawn();
                    }
                    return;
                }
            }

            _monsterAnim = UniversalMonsterIdleAndCombatAnimator.Attach(modelGo, usedModelPath, modelHeight);
            // SquadBattleLauncher seta Time.timeScale = 0f para pausar o RPG de fundo; o congelamento em modais RTS e feito via Session.Paused em SetRtsPauseState.
            if (_monsterAnim != null)
            {
                _monsterAnim.UseUnscaledTime = true;
                if (_monsterAnim.HasActiveAnimator) _monsterAnim.PlaySpawn();
            }
        }

        private static bool ShouldShowGroundContactShadow()
        {
            return QualitySettings.shadows == ShadowQuality.Disable || QualitySettings.GetQualityLevel() <= 1;
        }

        private bool IsStatusVfxObject(Transform t)
        {
            if (t == null) return false;
            return (_shieldDome != null && t.IsChildOf(_shieldDome.transform))
                || (_ensnareWeb != null && t.IsChildOf(_ensnareWeb.transform))
                || (_gravityBeam != null && t.IsChildOf(_gravityBeam.transform))
                || (_revealRing != null && t.IsChildOf(_revealRing.transform))
                || (_tauntRing != null && t.IsChildOf(_tauntRing.transform))
                || (_stimpackGlow != null && t.IsChildOf(_stimpackGlow.transform))
                || (_silenceRing != null && t.IsChildOf(_silenceRing.transform))
                || (_poisonRing != null && t.IsChildOf(_poisonRing.transform))
                || (_armorShredRing != null && t.IsChildOf(_armorShredRing.transform))
                || (_tierEvoRoot != null && t.IsChildOf(_tierEvoRoot.transform))
                || (_constructionRig != null && t.IsChildOf(_constructionRig.transform))
                || (_worldProgressRoot != null && t.IsChildOf(_worldProgressRoot.transform));
        }

        private static bool HasMultipleMaterials(Renderer r)
        {
            if (r == null) return false;
            var mats = r.sharedMaterials;
            return mats != null && mats.Length > 1;
        }

        private bool IsMultiMaterialRenderer(int index, Renderer r)
        {
            if (_isMultiMaterial != null && index >= 0 && index < _isMultiMaterial.Length)
                return _isMultiMaterial[index];
            return HasMultipleMaterials(r);
        }

        private void CaptureInitialRendererColors(Dictionary<Renderer, (Color emis, bool hasEmis, bool hasMpbEmis)> preservedEmissions = null)
        {
            if (_renderers == null || _renderers.Length == 0)
            {
                _isBodyRenderer = Array.Empty<bool>();
                _isMultiMaterial = Array.Empty<bool>();
                _hasInitialMpbEmission = Array.Empty<bool>();
                _originalShadowModes = Array.Empty<UnityEngine.Rendering.ShadowCastingMode>();
                _originalSharedMaterials = Array.Empty<Material[]>();
                _cloakSharedMaterials = Array.Empty<Material[]>();
                _isCloakSwapped = Array.Empty<bool>();
                _initialBaseColors = Array.Empty<Color>();
                _initialEmissionColors = Array.Empty<Color>();
                _hasBaseColorProp = Array.Empty<bool>();
                _hasColorProp = Array.Empty<bool>();
                _hasEmissionProp = Array.Empty<bool>();
                return;
            }

            int n = _renderers.Length;
            _isBodyRenderer = new bool[n];
            _isMultiMaterial = new bool[n];
            _hasInitialMpbEmission = new bool[n];
            _originalShadowModes = new UnityEngine.Rendering.ShadowCastingMode[n];
            _originalSharedMaterials = new Material[n][];
            _cloakSharedMaterials = new Material[n][];
            _isCloakSwapped = new bool[n];
            _initialBaseColors = new Color[n];
            _initialEmissionColors = new Color[n];
            _hasBaseColorProp = new bool[n];
            _hasColorProp = new bool[n];
            _hasEmissionProp = new bool[n];

            if (_mpb == null) _mpb = new MaterialPropertyBlock();

            for (int i = 0; i < n; i++)
            {
                var r = _renderers[i];
                bool isHelperQuad = r != null && (
                    r.gameObject == _ring ||
                    r.gameObject == _teamGlow ||
                    r.gameObject == _airShadow ||
                    r.gameObject == _cosmicShadow ||
                    r.gameObject == _groundContactShadow ||
                    r.gameObject == _groundAnchorDisc ||
                    r.gameObject == _detectorRing ||
                    IsStatusVfxObject(r.transform));
                bool isBody = r != null && !isHelperQuad;
                _isBodyRenderer[i] = isBody;
                if (r != null) _originalShadowModes[i] = r.shadowCastingMode;
                Color baseCol = Color.white;
                Color emisCol = Color.black;
                bool hasBase = false;
                bool hasCol = false;
                bool hasEmis = false;
                bool isMultiMat = false;
                bool hasMpbEmis = false;

                if (isBody)
                {
                    var origMats = r.sharedMaterials;
                    if (origMats != null && origMats.Length > 0)
                    {
                        var copy = new Material[origMats.Length];
                        Array.Copy(origMats, copy, origMats.Length);
                        _originalSharedMaterials[i] = copy;
                        isMultiMat = origMats.Length > 1;
                    }
                    Material shared = r.sharedMaterial;
                    if (shared != null)
                    {
                        hasBase = shared.HasProperty(BaseColorId);
                        hasCol = shared.HasProperty(ColorId);
                        hasEmis = shared.HasProperty(EmissionColorId);
                        if (!isMultiMat)
                        {
                            if (hasBase) baseCol = shared.GetColor(BaseColorId);
                            else if (hasCol) baseCol = shared.GetColor(ColorId);
                            if (hasEmis) emisCol = shared.GetColor(EmissionColorId);
                        }
                    }
                    if (isMultiMat && origMats != null)
                    {
                        for (int m = 0; m < origMats.Length; m++)
                        {
                            if (origMats[m] != null && origMats[m].HasProperty(EmissionColorId))
                            {
                                hasEmis = true;
                                break;
                            }
                        }
                    }
                    if (preservedEmissions != null && preservedEmissions.TryGetValue(r, out var prev))
                    {
                        emisCol = prev.emis;
                        hasEmis = prev.hasEmis || hasEmis;
                        hasMpbEmis = prev.hasMpbEmis;
                    }
                    else
                    {
                        r.GetPropertyBlock(_mpb);
                        Color blockEmis = _mpb.GetColor(EmissionColorId);
                        if (blockEmis.maxColorComponent > 0.001f)
                        {
                            emisCol = blockEmis;
                            hasEmis = true;
                            hasMpbEmis = true;
                        }
                    }
                }

                _isMultiMaterial[i] = isMultiMat;
                _hasInitialMpbEmission[i] = hasMpbEmis;
                _initialBaseColors[i] = baseCol;
                _initialEmissionColors[i] = emisCol;
                _hasBaseColorProp[i] = hasBase;
                _hasColorProp[i] = hasCol;
                _hasEmissionProp[i] = hasEmis;
            }
        }

        private void ApplyCloakMaterialSwap(bool useCloak)
        {
            if (_renderers == null || _isCloakSwapped == null) return;
            for (int i = 0; i < _renderers.Length; i++)
            {
                var r = _renderers[i];
                if (r == null || !_isBodyRenderer[i]) continue;
                if (_isCloakSwapped[i] == useCloak) continue;

                var orig = _originalSharedMaterials[i];
                if (orig == null || orig.Length == 0) continue;

                if (useCloak)
                {
                    if (_cloakSharedMaterials[i] == null)
                    {
                        var cloakMats = new Material[orig.Length];
                        for (int m = 0; m < orig.Length; m++)
                            cloakMats[m] = GetOrCreateCloakMaterial(orig[m]) ?? orig[m];
                        _cloakSharedMaterials[i] = cloakMats;
                    }
                    r.sharedMaterials = _cloakSharedMaterials[i];
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
                else
                {
                    r.sharedMaterials = orig;
                    if (_originalShadowModes != null && i < _originalShadowModes.Length)
                        r.shadowCastingMode = _originalShadowModes[i];
                }
                _isCloakSwapped[i] = useCloak;
            }
        }

        private void ApplyHelperQuadVisibility()
        {
            bool show = _visible && !IsDying;
            if (_ring != null && _ring.activeSelf != (_selected && show))
                _ring.SetActive(_selected && show);
            if (_airShadow != null && _airShadow.activeSelf != (_airShadowActive && show))
                _airShadow.SetActive(_airShadowActive && show);
            if (_cosmicShadow != null && _cosmicShadow.activeSelf != (_cosmicShadowActive && show))
                _cosmicShadow.SetActive(_cosmicShadowActive && show);
            if (_groundContactShadow != null && _groundContactShadow.activeSelf != (_contactShadowActive && show))
                _groundContactShadow.SetActive(_contactShadowActive && show);
            if (_groundAnchorDisc != null && _groundAnchorDisc.activeSelf != (_anchorActive && show))
                _groundAnchorDisc.SetActive(_anchorActive && show);
            if (_detectorRing != null)
            {
                bool showDet = show && _isDetectorUnit && (_selected || Faction == ViewerFaction);
                if (_detectorRing.activeSelf != showDet) _detectorRing.SetActive(showDet);
                if (showDet && _detectorRingRenderer != null)
                {
                    if (_mpb == null) _mpb = new MaterialPropertyBlock();
                    float a = _selected ? 0.56f : 0.16f;
                    _detectorRingRenderer.GetPropertyBlock(_mpb);
                    var dc = new Color(0.24f, 0.92f, 1.00f, a);
                    _mpb.SetColor(BaseColorId, dc);
                    _mpb.SetColor(ColorId, dc);
                    _detectorRingRenderer.SetPropertyBlock(_mpb);
                }
            }
            if (!show)
            {
                if (_shieldDome != null && _shieldDome.activeSelf) _shieldDome.SetActive(false);
                if (_ensnareWeb != null && _ensnareWeb.activeSelf) _ensnareWeb.SetActive(false);
                if (_gravityBeam != null && _gravityBeam.activeSelf) _gravityBeam.SetActive(false);
                if (_revealRing != null && _revealRing.activeSelf) _revealRing.SetActive(false);
                if (_tauntRing != null && _tauntRing.activeSelf) _tauntRing.SetActive(false);
                if (_stimpackGlow != null && _stimpackGlow.activeSelf) _stimpackGlow.SetActive(false);
                if (_silenceRing != null && _silenceRing.activeSelf) _silenceRing.SetActive(false);
                if (_poisonRing != null && _poisonRing.activeSelf) _poisonRing.SetActive(false);
                if (_armorShredRing != null && _armorShredRing.activeSelf) _armorShredRing.SetActive(false);
            }
        }

        private void UpdateGroundProjectionVisuals(SquadEntity e)
        {
            if (_airShadow == null && _cosmicShadow == null && _groundAnchorDisc == null && _groundContactShadow == null) return;
            var eff = e != null ? e.EffectiveAltitudeLayer : SquadAltitudeLayer.Ground;
            if (eff == SquadAltitudeLayer.Cosmic)
            {
                _airShadowActive = false;
                _cosmicShadowActive = true;
                _contactShadowActive = false;
                _anchorActive = true;
                if (_groundAnchorDisc != null)
                {
                    float pulse = 0.96f + 0.04f * Mathf.Sin(_statusClock * 3.0f + _bobPhase);
                    float s = _baseShadowSize * 1.15f * pulse;
                    _groundAnchorDisc.transform.localScale = new Vector3(s, s, 1f);
                }
            }
            else if (eff == SquadAltitudeLayer.Air)
            {
                _airShadowActive = true;
                _cosmicShadowActive = false;
                _contactShadowActive = false;
                _anchorActive = false;
            }
            else
            {
                bool showHoverShadow = _baseFlightAltitude > 0.35f && FlightAltitude > 0.35f;
                _airShadowActive = showHoverShadow;
                _cosmicShadowActive = false;
                _contactShadowActive = _groundContactShadow != null && !showHoverShadow && ShouldShowGroundContactShadow();
                _anchorActive = false;
            }
            ApplyHelperQuadVisibility();
        }

        private static void TintEmissive(Transform t, Color c, float k)
        {
            if (t == null) return;
            var mpb = new MaterialPropertyBlock();
            foreach (var r in t.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null) continue;
                r.GetPropertyBlock(mpb);
                mpb.SetColor(EmissionColorId, c * k);
                r.SetPropertyBlock(mpb);
            }
        }

        public void SetSelected(bool on)
        {
            if (_selected == on) return;
            _selected = on;
            ApplyHelperQuadVisibility();
        }

        private void RefreshRendererVisibility()
        {
            bool on = _visible;
            if (_renderers != null)
            {
                foreach (var r in _renderers)
                {
                    if (r == null) continue;
                    if ((_constructionRig != null && r.transform.IsChildOf(_constructionRig.transform))
                        || (_worldProgressRoot != null && r.transform.IsChildOf(_worldProgressRoot.transform)))
                        continue;
                    if (r.gameObject == _ring) r.enabled = on && _selected && !IsDying;
                    else if (r.gameObject == _airShadow) r.enabled = on && _airShadowActive && !IsDying;
                    else if (r.gameObject == _cosmicShadow) r.enabled = on && _cosmicShadowActive && !IsDying;
                    else if (r.gameObject == _groundContactShadow) r.enabled = on && _contactShadowActive && !IsDying;
                    else if (r.gameObject == _groundAnchorDisc) r.enabled = on && _anchorActive && !IsDying;
                    else if (r.gameObject == _detectorRing) r.enabled = on && _isDetectorUnit && (_selected || Faction == ViewerFaction) && !IsDying;
                    else r.enabled = on;
                }
            }
            if (_worldProgressRoot != null && (!on || IsDying) && _worldProgressRoot.activeSelf)
                _worldProgressRoot.SetActive(false);
            if (_constructionRig != null)
            {
                bool shouldEnableRig = on && !IsDying && (_constructionRigActive || _constructionRig.IsPlayingCompletionBurst);
                if (!on || IsDying)
                {
                    if (_constructionRig.gameObject.activeSelf)
                        _constructionRig.gameObject.SetActive(false);
                }
                else if (shouldEnableRig && !_constructionRig.gameObject.activeSelf)
                {
                    _constructionRig.gameObject.SetActive(true);
                }
            }
            ApplyHelperQuadVisibility();
        }

        public void SetVisible(bool on)
        {
            if (_visible == on) return;
            _visible = on;
            RefreshRendererVisibility();
        }

        /// <summary>Construções lembradas na névoa ficam escurecidas (memória do mapa, como no SC2).</summary>
        public void SetMemoryTint(bool remembered)
        {
            float target = remembered ? 0.45f : 1f;
            if (Mathf.Approximately(target, _memoryTint) || _renderers == null) return;
            _memoryTint = target;
            if (_mpb == null) _mpb = new MaterialPropertyBlock();
            bool hasDriverEmission = _planetaryAnim != null || _spaceAnim != null;
            bool hasTierBoost = Kind == SquadEntityKind.Building && _tierEmissionBoost.maxColorComponent > 0.001f;
            for (int i = 0; i < _renderers.Length; i++)
            {
                var r = _renderers[i];
                if (r == null || !_isBodyRenderer[i]) continue;
                bool isMultiMat = IsMultiMaterialRenderer(i, r);
                bool hasMpbEmis = _hasInitialMpbEmission != null && i < _hasInitialMpbEmission.Length && _hasInitialMpbEmission[i];
                Color baseEmis = (!isMultiMat || hasMpbEmis) ? _initialEmissionColors[i] : Color.black;
                Color tierEmis = hasTierBoost && _hasEmissionProp[i] ? _tierEmissionBoost * (remembered ? 0.45f : 1f) : Color.black;
                if (_hadStatusMpb)
                {
                    if (isMultiMat && !hasDriverEmission) _mpb.Clear();
                    else r.GetPropertyBlock(_mpb);
                    if (!isMultiMat)
                    {
                        Color baseCol = _initialBaseColors[i];
                        Color finalBase = new Color(
                            baseCol.r * _lastStatusTintMul.r * _memoryTint,
                            baseCol.g * _lastStatusTintMul.g * _memoryTint,
                            baseCol.b * _lastStatusTintMul.b * _memoryTint,
                            baseCol.a * _lastStatusAlphaMul);
                        _mpb.SetColor(BaseColorId, finalBase);
                        if (_hasColorProp[i]) _mpb.SetColor(ColorId, finalBase);
                    }
                    if (!hasDriverEmission)
                        _mpb.SetColor(EmissionColorId, baseEmis + tierEmis + _lastStatusEmisAdd * (remembered ? 0.45f : 1f));
                    if (!isMultiMat || !hasDriverEmission)
                        r.SetPropertyBlock(_mpb);
                }
                else if (remembered)
                {
                    if (isMultiMat)
                    {
                        if ((hasTierBoost && _hasEmissionProp[i]) || hasMpbEmis)
                        {
                            _mpb.Clear();
                            _mpb.SetColor(EmissionColorId, baseEmis + tierEmis);
                            r.SetPropertyBlock(_mpb);
                        }
                        else
                        {
                            r.SetPropertyBlock(null);
                        }
                    }
                    else
                    {
                        r.GetPropertyBlock(_mpb);
                        Color tinted = _initialBaseColors[i] * target;
                        tinted.a = _initialBaseColors[i].a;
                        _mpb.SetColor(BaseColorId, tinted);
                        if (_hasColorProp[i]) _mpb.SetColor(ColorId, tinted);
                        if (hasTierBoost && _hasEmissionProp[i])
                            _mpb.SetColor(EmissionColorId, _initialEmissionColors[i] + tierEmis);
                        r.SetPropertyBlock(_mpb);
                    }
                }
                else
                {
                    RestoreRendererPropertyBlock(i, r);
                }
            }
        }

        private void RestoreRendererPropertyBlock(int index, Renderer r)
        {
            if (r == null) return;
            if (_mpb == null) _mpb = new MaterialPropertyBlock();
            bool isMultiMat = IsMultiMaterialRenderer(index, r);
            bool hasMpbEmis = _hasInitialMpbEmission != null && index < _hasInitialMpbEmission.Length && _hasInitialMpbEmission[index];
            if (_planetaryAnim != null || _spaceAnim != null)
            {
                if (isMultiMat) return;
                r.GetPropertyBlock(_mpb);
                Color baseCol = _initialBaseColors[index];
                if (_memoryTint < 0.999f)
                {
                    baseCol.r *= _memoryTint;
                    baseCol.g *= _memoryTint;
                    baseCol.b *= _memoryTint;
                }
                _mpb.SetColor(BaseColorId, baseCol);
                if (_hasColorProp[index]) _mpb.SetColor(ColorId, baseCol);
                r.SetPropertyBlock(_mpb);
                return;
            }
            bool applyTierBoost = Kind == SquadEntityKind.Building && _tierEmissionBoost.maxColorComponent > 0.001f && _hasEmissionProp[index];
            Color tierEmis = applyTierBoost ? _tierEmissionBoost * (_memoryTint < 0.999f ? _memoryTint : 1f) : Color.black;
            if (isMultiMat)
            {
                if (hasMpbEmis || applyTierBoost)
                {
                    _mpb.Clear();
                    Color baseEmis = hasMpbEmis ? _initialEmissionColors[index] : Color.black;
                    _mpb.SetColor(EmissionColorId, baseEmis + tierEmis);
                    r.SetPropertyBlock(_mpb);
                }
                else
                {
                    r.SetPropertyBlock(null);
                }
                return;
            }
            if (_initialEmissionColors[index].maxColorComponent > 0.001f || applyTierBoost)
            {
                r.GetPropertyBlock(_mpb);
                Color baseCol = _initialBaseColors[index];
                if (_memoryTint < 0.999f)
                {
                    baseCol.r *= _memoryTint;
                    baseCol.g *= _memoryTint;
                    baseCol.b *= _memoryTint;
                }
                _mpb.SetColor(BaseColorId, baseCol);
                if (_hasColorProp[index]) _mpb.SetColor(ColorId, baseCol);
                _mpb.SetColor(EmissionColorId, _initialEmissionColors[index] + tierEmis);
                r.SetPropertyBlock(_mpb);
            }
            else if (_memoryTint < 0.999f)
            {
                r.GetPropertyBlock(_mpb);
                Color baseCol = _initialBaseColors[index];
                baseCol.r *= _memoryTint;
                baseCol.g *= _memoryTint;
                baseCol.b *= _memoryTint;
                _mpb.SetColor(BaseColorId, baseCol);
                if (_hasColorProp[index]) _mpb.SetColor(ColorId, baseCol);
                r.SetPropertyBlock(_mpb);
            }
            else
            {
                r.SetPropertyBlock(null);
            }
        }

        private GameObject EnsureStatusRing(ref GameObject field, string name, float diameter, Color col, float yOffset, bool onMotionRoot = false)
        {
            if (field == null)
            {
                Transform parent = onMotionRoot && _motionRoot != null ? _motionRoot : transform;
                var mat = SquadVisualKit.Transparent(col, SquadVisualKit.RingTexture, true, 9);
                field = SquadVisualKit.GroundQuad(name, parent, diameter, mat, yOffset);
                SquadBattleController.SetLayerRecursive(field, gameObject.layer);
            }
            return field;
        }

        private void SyncStatus3DVisuals(bool shielded, bool gravityPulled, bool ensnared, bool revealed, bool taunted, bool stimpacked, bool silenced, bool poisoned, bool armorShred, float pulse)
        {
            bool show = _visible && !IsDying;
            float baseDiam = Mathf.Max(1.6f, PickRadius * 2.8f);

            // Domo translucido de Shield
            if (shielded && show)
            {
                if (_shieldDome == null)
                {
                    var parent = _motionRoot != null ? _motionRoot : transform;
                    _shieldDome = new GameObject("StatusShieldDome");
                    _shieldDome.transform.SetParent(parent, false);
                    var mf = _shieldDome.AddComponent<MeshFilter>();
                    mf.sharedMesh = SquadVisualKit.SharedUnitSphereMesh;
                    _shieldDomeRenderer = _shieldDome.AddComponent<MeshRenderer>();
                    SquadCombatVfxLibrary.ApplyHexShieldMaterial(_shieldDomeRenderer, new Color(0.28f, 0.90f, 1.00f, 0.34f));
                    _shieldDomeRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    _shieldDomeRenderer.receiveShadows = false;
                    SquadBattleController.SetLayerRecursive(_shieldDome, gameObject.layer);
                }
                if (!_shieldDome.activeSelf) _shieldDome.SetActive(true);
                float domeScale = Mathf.Max(1.8f, Mathf.Max(VisualHeight * 1.18f, PickRadius * 2.35f)) * (0.98f + 0.04f * pulse);
                _shieldDome.transform.localPosition = new Vector3(0f, VisualHeight * 0.45f, 0f);
                _shieldDome.transform.localScale = Vector3.one * domeScale;
                if (_shieldDomeRenderer != null)
                {
                    Color sc = Color.Lerp(ShieldCyan, ShieldGold, 0.25f + 0.35f * pulse);
                    sc.a = 0.26f + 0.14f * pulse;
                    _shieldDomeRenderer.GetPropertyBlock(_mpb);
                    _mpb.SetColor(BaseColorId, sc);
                    _mpb.SetColor(ColorId, sc);
                    _shieldDomeRenderer.SetPropertyBlock(_mpb);
                }
            }
            else if (_shieldDome != null && _shieldDome.activeSelf) _shieldDome.SetActive(false);

            // Teia / anel no chao para Ensnare
            if (ensnared && show)
            {
                if (_ensnareWeb == null)
                {
                    _ensnareWeb = new GameObject("StatusEnsnareWeb");
                    _ensnareWeb.transform.SetParent(transform, false);
                    var webRing = SquadVisualKit.GroundQuad("EnsnareRing", _ensnareWeb.transform, baseDiam * 1.18f, null, 0.055f);
                    var webRingMr = webRing.GetComponent<MeshRenderer>();
                    if (webRingMr != null)
                        SquadCombatVfxLibrary.ApplyEnsnareWebMaterial(webRingMr, new Color(0.45f, 0.95f, 0.80f, 0.72f));
                    for (int bi = 0; bi < 3; bi++)
                    {
                        var bar = SquadVisualKit.CreateQuadObject("WebStrand" + bi, _ensnareWeb.transform,
                            new Vector3(0f, 0.065f, 0f),
                            Quaternion.Euler(90f, bi * 60f, 0f),
                            new Vector3(baseDiam * 1.18f, 0.16f, 1f),
                            null, false, false);
                        var barMr = bar.GetComponent<MeshRenderer>();
                        if (barMr != null)
                            SquadCombatVfxLibrary.ApplyEnsnareWebMaterial(barMr, new Color(0.55f, 0.98f, 0.86f, 0.68f));
                    }
                    SquadBattleController.SetLayerRecursive(_ensnareWeb, gameObject.layer);
                }
                if (!_ensnareWeb.activeSelf) _ensnareWeb.SetActive(true);
                _ensnareWeb.transform.localRotation = Quaternion.Euler(0f, _statusClock * 18f, 0f);
            }
            else if (_ensnareWeb != null && _ensnareWeb.activeSelf) _ensnareWeb.SetActive(false);

            // Feixe vertical violeta-ciano de GravityPull
            if (gravityPulled && show)
            {
                if (_gravityBeam == null)
                {
                    _gravityBeam = new GameObject("StatusGravityBeam");
                    _gravityBeam.transform.SetParent(transform, false);
                    var beamMat = SquadVisualKit.Transparent(new Color(0.56f, 0.42f, 1.00f, 0.52f), SquadVisualKit.GlowTexture, true, 16);
                    SquadVisualKit.CreateQuadObject("BeamA", _gravityBeam.transform, Vector3.zero, Quaternion.identity, Vector3.one, beamMat, false, false);
                    SquadVisualKit.CreateQuadObject("BeamB", _gravityBeam.transform, Vector3.zero, Quaternion.Euler(0f, 90f, 0f), Vector3.one, beamMat, false, false);
                    SquadVisualKit.GroundQuad("GravAnchor", _gravityBeam.transform, baseDiam * 1.1f, SquadVisualKit.Transparent(new Color(0.38f, 0.86f, 1.00f, 0.55f), SquadVisualKit.RingTexture, true, 11), 0.048f);
                    SquadBattleController.SetLayerRecursive(_gravityBeam, gameObject.layer);
                }
                if (!_gravityBeam.activeSelf) _gravityBeam.SetActive(true);
                float h = Mathf.Max(2.2f, FlightAltitude + VisualHeight * 0.5f);
                float w = 0.85f + 0.25f * pulse;
                var ba = _gravityBeam.transform.Find("BeamA");
                var bb = _gravityBeam.transform.Find("BeamB");
                if (ba != null) { ba.localPosition = new Vector3(0f, h * 0.5f, 0f); ba.localScale = new Vector3(w, h, 1f); }
                if (bb != null) { bb.localPosition = new Vector3(0f, h * 0.5f, 0f); bb.localScale = new Vector3(w, h, 1f); }
            }
            else if (_gravityBeam != null && _gravityBeam.activeSelf) _gravityBeam.SetActive(false);

            // Anel pulsante de Reveal
            if (revealed && show)
            {
                var rr = EnsureStatusRing(ref _revealRing, "StatusRevealRing", baseDiam * 1.18f, new Color(0.24f, 0.95f, 1f, 0.72f), 0.062f);
                if (!rr.activeSelf) rr.SetActive(true);
                float rs = 0.94f + 0.14f * pulse;
                rr.transform.localScale = new Vector3(baseDiam * 1.18f * rs, baseDiam * 1.18f * rs, 1f);
            }
            else if (_revealRing != null && _revealRing.activeSelf) _revealRing.SetActive(false);

            // Onda/anel vermelho de Taunt
            if (taunted && show)
            {
                var tr = EnsureStatusRing(ref _tauntRing, "StatusTauntRing", baseDiam * 1.25f, new Color(1f, 0.22f, 0.26f, 0.78f), 0.058f);
                if (!tr.activeSelf) tr.SetActive(true);
                float ts = 0.92f + 0.22f * pulse;
                tr.transform.localScale = new Vector3(baseDiam * 1.25f * ts, baseDiam * 1.25f * ts, 1f);
            }
            else if (_tauntRing != null && _tauntRing.activeSelf) _tauntRing.SetActive(false);

            // Glow de Stimpack
            if (stimpacked && show)
            {
                if (_stimpackGlow == null)
                {
                    var parent = _motionRoot != null ? _motionRoot : transform;
                    var sgMat = SquadVisualKit.Transparent(new Color(1f, 0.36f, 0.12f, 0.48f), SquadVisualKit.GlowTexture, true, 10);
                    _stimpackGlow = SquadVisualKit.GroundQuad("StatusStimpackGlow", parent, baseDiam * 1.1f, sgMat, 0.08f);
                    SquadBattleController.SetLayerRecursive(_stimpackGlow, gameObject.layer);
                }
                if (!_stimpackGlow.activeSelf) _stimpackGlow.SetActive(true);
                float ss = 0.95f + 0.16f * pulse;
                _stimpackGlow.transform.localScale = new Vector3(baseDiam * 1.1f * ss, baseDiam * 1.1f * ss, 1f);
            }
            else if (_stimpackGlow != null && _stimpackGlow.activeSelf) _stimpackGlow.SetActive(false);

            // Anel de Silence acima da cabeca
            if (silenced && show)
            {
                var sr = EnsureStatusRing(ref _silenceRing, "StatusSilenceRing", baseDiam * 0.65f, new Color(0.76f, 0.44f, 1f, 0.76f), VisualHeight + 0.2f, onMotionRoot: true);
                if (!sr.activeSelf) sr.SetActive(true);
                sr.transform.localRotation = Quaternion.Euler(90f, _statusClock * 70f, 0f);
            }
            else if (_silenceRing != null && _silenceRing.activeSelf) _silenceRing.SetActive(false);

            // Anel toxico de PoisonDoT
            if (poisoned && show)
            {
                var pr = EnsureStatusRing(ref _poisonRing, "StatusPoisonRing", baseDiam * 0.98f, new Color(0.46f, 0.98f, 0.28f, 0.65f), 0.044f, onMotionRoot: true);
                if (!pr.activeSelf) pr.SetActive(true);
            }
            else if (_poisonRing != null && _poisonRing.activeSelf) _poisonRing.SetActive(false);

            // Anel laranja-ferrugem de ArmorShred
            if (armorShred && show)
            {
                var ar = EnsureStatusRing(ref _armorShredRing, "StatusArmorShredRing", baseDiam * 1.06f, new Color(1f, 0.48f, 0.22f, 0.68f), 0.052f, onMotionRoot: true);
                if (!ar.activeSelf) ar.SetActive(true);
                ar.transform.localRotation = Quaternion.Euler(90f, -_statusClock * 42f, 0f);
            }
            else if (_armorShredRing != null && _armorShredRing.activeSelf) _armorShredRing.SetActive(false);
        }

        private void ApplyStatusVisuals(SquadEntity e, float dt)
        {
            if (_renderers == null || _renderers.Length == 0 || e == null) return;
            _statusClock += dt;
            if (_mpb == null) _mpb = new MaterialPropertyBlock();

            bool cloaked = e.IsCurrentlyCloaked;
            bool cloakedAlly = cloaked && e.Faction == ViewerFaction;
            bool revealed = e.RevealedTimer > 0f;
            bool shielded = e.ShieldHp > 0f;
            bool gravityPulled = e.GravityPulledTimer > 0f;
            bool ensnared = e.EnsnareTimer > 0f;
            bool poisoned = e.PoisonTimer > 0f;
            bool armorShred = e.ArmorShredTimer > 0f;
            bool silenced = e.SilenceTimer > 0f;
            bool taunted = e.TauntTimer > 0f;
            bool stimpacked = e.StimpackTimer > 0f;
            bool siege = e.SiegeModeActive;

            // Transparencia URP/Lit real (material cacheado por sharedMaterial, zero leak de renderer.material)
            ApplyCloakMaterialSwap(cloakedAlly);

            float pulse = 0.5f + 0.5f * Mathf.Sin(_statusClock * 5.2f + _bobPhase);
            SyncStatus3DVisuals(shielded, gravityPulled, ensnared, revealed, taunted, stimpacked, silenced, poisoned, armorShred, pulse);

            float hitFlash01 = (_hitFlashTimer > 0f && _hitFlashDuration > 0.001f)
                ? Mathf.Clamp01(_hitFlashTimer / _hitFlashDuration)
                : 0f;
            float turretKick01 = (Kind == SquadEntityKind.Building && _turretKickTimer > 0f)
                ? Mathf.Clamp01(_turretKickTimer / TurretKickDuration)
                : 0f;
            Color pulseEmis = Color.black;
            if (hitFlash01 > 0f)
            {
                Color flashCol = _hitFlashBlocked
                    ? new Color(0.70f, 0.92f, 1.00f)
                    : new Color(1.00f, 0.86f, 0.72f);
                pulseEmis += flashCol * (hitFlash01 * hitFlash01 * 0.95f);
            }
            if (turretKick01 > 0f)
            {
                Color kickCol = e.Faction == SquadFaction.Void
                    ? new Color(1.00f, 0.28f, 0.42f)
                    : SquadVisualKit.ExpeditionAccent;
                pulseEmis += kickCol * (turretKick01 * 0.85f);
            }
            bool hasPulse = pulseEmis.maxColorComponent > 0.001f;

            bool anyStatus = cloaked || revealed || shielded || gravityPulled || ensnared || poisoned || armorShred || silenced || taunted || stimpacked || siege;
            if (!anyStatus && !hasPulse)
            {
                if (_hadStatusMpb)
                {
                    for (int i = 0; i < _renderers.Length; i++)
                    {
                        if (_isBodyRenderer[i])
                            RestoreRendererPropertyBlock(i, _renderers[i]);
                    }
                    _hadStatusMpb = false;
                }
                return;
            }

            Color tintMul = Color.white;
            float alphaMul = 1f;
            Color emisAdd = pulseEmis;

            if (cloaked)
            {
                if (cloakedAlly)
                {
                    tintMul = Color.Lerp(tintMul, new Color(CloakedAllyTint.r, CloakedAllyTint.g, CloakedAllyTint.b, 1f), 0.65f);
                    alphaMul = CloakedAllyTint.a;
                    emisAdd += CloakedAllyEmission * (0.75f + pulse * 0.35f);
                }
                else
                {
                    // Inimigo furtivo so fica com _visible=true quando revelado por Detector/Reveal.
                    Color detected = Color.Lerp(RevealCyan, RevealGold, 0.35f + 0.35f * pulse);
                    tintMul = Color.Lerp(tintMul, detected, 0.28f);
                    emisAdd += detected * (0.38f + pulse * 0.22f);
                }
            }

            if (revealed)
            {
                Color revCol = Color.Lerp(RevealCyan, RevealGold, 0.30f + 0.45f * pulse);
                tintMul = Color.Lerp(tintMul, revCol, 0.25f);
                emisAdd += revCol * (0.45f + pulse * 0.28f);
            }

            if (shielded)
            {
                Color shCol = Color.Lerp(ShieldCyan, ShieldGold, 0.35f + 0.30f * Mathf.Sin(_statusClock * 3.8f + _bobPhase));
                emisAdd += shCol * (0.34f + pulse * 0.22f);
            }

            if (gravityPulled)
            {
                tintMul = Color.Lerp(tintMul, GravityPullTint, 0.28f);
                emisAdd += GravityPullEmission * (0.85f + pulse * 0.45f);
            }

            if (ensnared)
            {
                tintMul = Color.Lerp(tintMul, EnsnareTint, 0.35f);
                emisAdd += EnsnareEmission * (0.8f + pulse * 0.3f);
            }

            if (poisoned)
            {
                tintMul = Color.Lerp(tintMul, PoisonTint, 0.36f);
                emisAdd += PoisonEmission * (0.75f + pulse * 0.55f);
            }

            if (armorShred)
            {
                tintMul = Color.Lerp(tintMul, ArmorShredTint, 0.32f);
                emisAdd += ArmorShredEmission * (0.75f + pulse * 0.45f);
            }

            if (silenced)
            {
                tintMul = Color.Lerp(tintMul, SilenceTint, 0.30f);
                emisAdd += SilenceEmission * (0.75f + pulse * 0.45f);
            }

            if (taunted)
            {
                tintMul = Color.Lerp(tintMul, TauntCrimson, 0.26f);
                emisAdd += TauntCrimson * (0.28f + pulse * 0.22f);
            }

            if (stimpacked)
            {
                tintMul = Color.Lerp(tintMul, StimpackOrange, 0.24f);
                emisAdd += StimpackOrange * (0.30f + pulse * 0.24f);
            }

            if (siege)
            {
                emisAdd += SiegeEmission * (0.26f + pulse * 0.14f);
            }

            _lastStatusTintMul = tintMul;
            _lastStatusAlphaMul = alphaMul;
            _lastStatusEmisAdd = emisAdd;

            bool hasDriverEmission = _planetaryAnim != null || _spaceAnim != null;
            bool writeSingleMatBase = anyStatus || _memoryTint < 0.999f;
            float memScale = _memoryTint < 0.999f ? _memoryTint : 1f;
            for (int i = 0; i < _renderers.Length; i++)
            {
                var r = _renderers[i];
                if (r == null || !_isBodyRenderer[i]) continue;

                bool isMultiMat = IsMultiMaterialRenderer(i, r);
                bool hasMpbEmis = _hasInitialMpbEmission != null && i < _hasInitialMpbEmission.Length && _hasInitialMpbEmission[i];
                if (isMultiMat && !hasDriverEmission) _mpb.Clear();
                else r.GetPropertyBlock(_mpb);

                if (!isMultiMat && writeSingleMatBase)
                {
                    Color baseCol = _initialBaseColors[i];
                    Color finalBase = new Color(
                        baseCol.r * tintMul.r * _memoryTint,
                        baseCol.g * tintMul.g * _memoryTint,
                        baseCol.b * tintMul.b * _memoryTint,
                        baseCol.a * alphaMul);

                    _mpb.SetColor(BaseColorId, finalBase);
                    if (_hasColorProp[i]) _mpb.SetColor(ColorId, finalBase);
                }

                Color currentEmis = hasDriverEmission
                    ? _mpb.GetColor(EmissionColorId)
                    : ((!isMultiMat || hasMpbEmis) ? _initialEmissionColors[i] : Color.black);
                Color tierEmis = (!hasDriverEmission && Kind == SquadEntityKind.Building && _tierEmissionBoost.maxColorComponent > 0.001f && _hasEmissionProp[i])
                    ? _tierEmissionBoost
                    : Color.black;
                _mpb.SetColor(EmissionColorId, currentEmis + (tierEmis + emisAdd) * memScale);
                r.SetPropertyBlock(_mpb);
            }

            _hadStatusMpb = true;
        }

        public void TriggerAttack(SquadEntity e) => TriggerAttack(e, null, 1f);

        public void TriggerAttack(SquadEntity e, Vector3? targetWorldPos, float simTimeScale = 1f)
        {
            _guardStanceActive = false;
            _guardStanceUsesLoopClip = false;
            _attackKick = 1f;
            if ((e != null && e.IsBuilding) || Kind == SquadEntityKind.Building)
            {
                _turretKickTimer = TurretKickDuration;
                return;
            }
            if (_isCatalogShip)
                _attackComboStep = (_attackComboStep + 1) % 2;

            float baseCd = e != null && e.Unit != null
                ? e.Unit.AttackCooldown
                : (e != null && e.Building != null ? e.Building.AttackCooldown : 1.2f);
            float effCd = Mathf.Max(0.22f, baseCd * (e != null ? e.EffectiveAttackCooldownFactor : 1f));
            float atkDur = Mathf.Clamp(effCd * 0.78f, 0.35f, 1.2f);
            if (_planetaryAnim != null)
            {
                _planetaryAnim.TriggerAttack(Mathf.Clamp(effCd * 0.75f, 0.32f, 1.35f));
            }
            if (_spaceAnim != null) _spaceAnim.TriggerAttack();
            if (_monsterAnim != null)
            {
                float safeTimeScale = (float.IsNaN(simTimeScale) || float.IsInfinity(simTimeScale)) ? 1f : simTimeScale;
                _monsterAnim.ExternalTimeScale = Mathf.Clamp(safeTimeScale, 0f, 4f);
                _monsterAnim.PlayAttack(effCd);
            }
            if (_anim == null) return;

            float now = Time.unscaledTime;
            if (now - _lastAttackEventTime <= 2.8f)
                _attackComboStep = (_attackComboStep + 1) % 3;
            else
                _attackComboStep = 0;
            _lastAttackEventTime = now;

            string tag = "basic_" + (_attackComboStep + 1);
            float speedMult = Mathf.Clamp(0.85f / Mathf.Max(0.35f, atkDur), 0.78f, 1.55f);
            GunFamily gun = _anim.EquippedGunFamily;
            bool isBow = gun == GunFamily.Bow || HasWeaponKeyword("arco", "bow");
            bool isGun = GunAnimationRules.IsGun(gun) || HasWeaponKeyword("rifle", "pistola", "pistol", "canhao", "engenheiro");
            bool isCaster = (e != null && e.Unit != null && e.Unit.Role == SquadUnitRole.Caster)
                || HasWeaponKeyword("cajado", "staff", "orbe", "orb", "grimorio", "varinha");
            bool isRanged = e != null && e.Unit != null ? e.Unit.IsRanged : (_rangedAttackRange > 3f);

            if (isBow)
            {
                string bowClip = _anim.ResolveRangedFireClipForBasic(GunFamily.Bow, _attackComboStep)
                    ?? GunAnimationRules.BowShootClip;
                var info = _anim.PlayTimedAction(bowClip, HeroMotionState.ArcherShootArrow, atkDur * 0.45f, tag, maxTotalSeconds: atkDur);
                if (!info.Valid)
                    _anim.TriggerActionAnimation(HeroMotionState.ArcherShootArrow, atkDur);
                _weaponCtrl?.TriggerWeaponSwingTrail(Mathf.Clamp(atkDur * 0.6f, 0.22f, 0.5f), null, _attackComboStep == 2 ? 1.2f : 0.95f, 0.18f);
                return;
            }

            if (isGun)
            {
                GunFamily gunFam = GunAnimationRules.IsGun(gun)
                    ? gun
                    : (HasWeaponKeyword("pistola", "pistol") ? GunFamily.Pistol : GunFamily.Rifle);
                string fireClip = _anim.ResolveRangedFireClipForBasic(gunFam, _attackComboStep)
                    ?? GunAnimationRules.FireClip(gunFam)
                    ?? GunAnimationRules.RifleFireClip;
                var info = _anim.PlayTimedAction(fireClip, HeroMotionState.MagicCast1, atkDur * 0.35f, tag, maxTotalSeconds: atkDur);
                if (!info.Valid)
                    _anim.TriggerActionAnimation(HeroMotionState.MagicCast1, atkDur);
                return;
            }

            if (isCaster && isRanged)
            {
                HeroMotionState castState = _attackComboStep == 0
                    ? HeroMotionState.MagicCast1
                    : (_attackComboStep == 1 ? HeroMotionState.MeleeDownwardAttack : HeroMotionState.CriticalStepBackAttack);
                string castClip = _attackComboStep == 0
                    ? _anim.ActiveProfile?.CastDefaultClip
                    : (_attackComboStep == 1 ? _anim.ActiveProfile?.Attack2Clip : _anim.ActiveProfile?.Attack3Clip);
                if (!string.IsNullOrEmpty(castClip))
                {
                    var info = _anim.PlayTimedAction(castClip, castState, atkDur * 0.42f, tag, maxTotalSeconds: atkDur);
                    if (info.Valid)
                    {
                        _weaponCtrl?.TriggerWeaponSwingTrail(Mathf.Clamp(atkDur * 0.65f, 0.22f, 0.55f), null, 0.9f, 0.2f);
                        return;
                    }
                }
                _anim.TriggerActionAnimation(castState, atkDur);
                return;
            }

            if (isRanged && e != null && e.Unit != null && e.Unit.Role == SquadUnitRole.Siege)
            {
                string siegeClip = _anim.ResolveRangedFireClipForBasic(GunFamily.Rifle, _attackComboStep)
                    ?? GunAnimationRules.RifleFireClip;
                var info = _anim.PlayTimedAction(siegeClip, HeroMotionState.MagicCast1, atkDur * 0.38f, tag, maxTotalSeconds: atkDur);
                if (!info.Valid)
                    _anim.TriggerActionAnimation(HeroMotionState.MagicCast1, atkDur);
                return;
            }

            if (_anim.PreferWeaponCombo || _anim.ActiveWeaponPreset != null)
            {
                _anim.TriggerWeaponComboAttack(targetWorldPos: targetWorldPos, speedMultiplier: speedMult);
                return;
            }

            HeroMotionState meleeState = _attackComboStep == 0
                ? HeroMotionState.StrikeObject
                : (_attackComboStep == 1 ? HeroMotionState.MeleeDownwardAttack : HeroMotionState.CriticalStepBackAttack);
            _anim.TriggerActionAnimation(meleeState, atkDur);
        }

        public void TriggerHitReaction(bool isBlocked) => TriggerHitReaction(isBlocked, null);

        public void TriggerHitReaction(bool isBlocked, Vector3? attackerWorldPos)
        {
            if (IsDying) return;
            _hitFlashDuration = isBlocked ? 0.14f : 0.22f;
            _hitFlashTimer = _hitFlashDuration;
            _hitFlashBlocked = isBlocked;
            if (_planetaryAnim != null) _planetaryAnim.TriggerHitFlash();
            if (_monsterAnim != null) _monsterAnim.PlayHit();
            if (_anim == null) return;

            if (isBlocked)
            {
                if (_anim.IsActionCommitted) return;
                _guardStanceActive = false;
                _guardStanceUsesLoopClip = false;
                _hitReactCooldown = 0.28f;
                _anim.TriggerActionAnimation(HeroMotionState.BlockReactLarge, 0.45f);
                return;
            }

            if (_hitReactCooldown <= 0f
                && !_anim.IsActionCommitted
                && _anim.CurrentState != HeroMotionState.Dying
                && _anim.CurrentState != HeroMotionState.MagicCast1
                && _anim.CurrentState != HeroMotionState.MagicHeal)
            {
                Vector3 hitFromPos = attackerWorldPos.HasValue
                    ? attackerWorldPos.Value
                    : (transform.position + transform.forward * 2f);
                if (_anim.TriggerTimedHitReact(hitFromPos, 0.42f))
                {
                    _guardStanceActive = false;
                    _guardStanceUsesLoopClip = false;
                    _hitReactCooldown = 0.55f;
                }
            }
        }

        public void TriggerCast(string skillId, Vector3 at)
        {
            _guardStanceActive = false;
            _guardStanceUsesLoopClip = false;
            _attackKick = 1f;
            if (_planetaryAnim != null)
            {
                string sid = skillId != null ? skillId.ToLowerInvariant() : string.Empty;
                if (sid.Contains("shield") || sid.Contains("defend") || sid.Contains("taunt") || sid.Contains("ward"))
                    _planetaryAnim.TriggerDefend(1.1f);
                else if (sid.Contains("heal") || sid.Contains("reveal") || sid.Contains("dispel") || sid.Contains("cleanse") || sid.Contains("mana"))
                    _planetaryAnim.TriggerCastMagic(1.1f);
                else
                    _planetaryAnim.TriggerSkill(1.25f);
            }
            if (_spaceAnim != null) _spaceAnim.TriggerSkill(1.1f, SquadVisualKit.FactionAccent(Faction));
            if (_monsterAnim != null) _monsterAnim.PlaySkill(ShouldUseSecondSkillClip(skillId));
            if (_anim == null) return;
            if (skillId == "heal") { _anim.TriggerActionAnimation(HeroMotionState.MagicHeal, 0.9f); return; }
            _anim.PlaySkillChoreography(skillId, at, 1.1f);
        }

        private static readonly string[] SecondSkillTokens =
        {
            "heal", "mend", "siphon", "restore",
            "shield", "ward", "armor_pact", "steel",
            "rally", "inspire", "dispel", "purge",
            "silence", "siege", "frenzy", "reveal",
            "slow", "nova", "eclipse", "colap",
            "apocalipse", "collapse", "breath", "detonate",
            "skill2", "ult", "blindagem", "egide"
        };

        private static bool ShouldUseSecondSkillClip(string skillId)
        {
            if (string.IsNullOrEmpty(skillId)) return false;
            for (int i = 0; i < SecondSkillTokens.Length; i++)
            {
                if (skillId.IndexOf(SecondSkillTokens[i], StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
            }
            return false;
        }

        public void BeginDeath()
        {
            IsDying = true;
            _dyingTimer = 0f;
            _hitFlashTimer = 0f;
            _hitFlashBlocked = false;
            _turretKickTimer = 0f;
            if (_hadTurretScalePulse)
            {
                if (_tierUpperHalo != null) _tierUpperHalo.localScale = _tierUpperHaloBaseScale;
                if (_tierOrbiterRoot != null) _tierOrbiterRoot.localScale = _tierOrbiterBaseScale;
                _hadTurretScalePulse = false;
            }
            _guardStanceActive = false;
            _guardStanceUsesLoopClip = false;
            _deathStartAltitude = FlightAltitude;
            _deathStartMotionPos = _motionRoot != null ? _motionRoot.localPosition : Vector3.zero;
            _deathStartMotionRot = _motionRoot != null ? _motionRoot.localRotation : Quaternion.identity;
            _deathStartMotionScale = _motionRoot != null ? _motionRoot.localScale : Vector3.one;
            ApplyCloakMaterialSwap(false);
            _lastStatusTintMul = Color.white;
            _lastStatusAlphaMul = 1f;
            _lastStatusEmisAdd = Color.black;
            _hadStatusMpb = false;
            if (_renderers != null && _isBodyRenderer != null)
            {
                if (_mpb == null) _mpb = new MaterialPropertyBlock();
                for (int i = 0; i < _renderers.Length; i++)
                {
                    if (i < _isBodyRenderer.Length && _isBodyRenderer[i] && _renderers[i] != null)
                        RestoreRendererPropertyBlock(i, _renderers[i]);
                }
            }
            SetSelected(false);
            if (_teamGlow != null) _teamGlow.SetActive(false);
            _constructionRigActive = false;
            _wasUnderConstruction = false;
            _wasUpgrading = false;
            _completionPopTimer = 0f;
            if (_appliedHammerOffset && _buildVisual != null)
            {
                _buildVisual.transform.localPosition = _buildVisualBaseLocalPos;
                _appliedHammerOffset = false;
            }
            if (_constructionRig != null)
            {
                _constructionRig.SetState(false, 0f, false, false);
                _constructionRig.gameObject.SetActive(false);
            }
            if (_worldProgressRoot != null && _worldProgressRoot.activeSelf)
                _worldProgressRoot.SetActive(false);
            ApplyHelperQuadVisibility();
            if (_anim != null) _anim.TriggerDeath();
            if (_planetaryAnim != null) _planetaryAnim.TriggerDeath();
            if (_spaceAnim != null) _spaceAnim.TriggerDeath();
            if (_monsterAnim != null) _monsterAnim.PlayDeath();
        }

        private static bool IsRtsSessionPaused()
        {
            var ctrl = SquadBattleController.Active;
            return ctrl != null && ctrl.IsMatchPaused;
        }

        private void SetRtsPauseState(bool paused)
        {
            if (_anim != null)
            {
                if (_anim.PlaybackFrozen != paused) _anim.SetPlaybackFrozen(paused);
                if (_anim.UseUnscaledTime == paused) _anim.UseUnscaledTime = !paused;
            }
            if (_monsterAnim != null)
            {
                if (_monsterAnim.UseUnscaledTime == paused) _monsterAnim.UseUnscaledTime = !paused;
                if (_monsterAnim.enabled == paused) _monsterAnim.enabled = !paused;
            }
            if (_constructionRig != null && (_constructionRigActive || _constructionRig.IsActive || _constructionRig.IsPlayingCompletionBurst))
            {
                _constructionRig.SetState(_constructionRigActive, _lastConstructionProgress01, _lastConstructionIsUpgrade, paused);
            }
        }

        /// <summary>Retorna false quando o cadáver terminou de afundar e pode ser destruído.</summary>
        public bool TickDeath(float dt)
        {
            bool rtsPaused = IsRtsSessionPaused();
            SetRtsPauseState(rtsPaused);
            if (rtsPaused) return true;
            _dyingTimer += dt;
            if (Kind == SquadEntityKind.Building)
            {
                transform.localScale = Vector3.one * Mathf.Max(0.05f, 1f - _dyingTimer * 0.6f);
                transform.position += Vector3.down * dt * 2f;
                return _dyingTimer < 1.6f;
            }
            if (_planetaryAnim != null) _planetaryAnim.TickAnimation(dt, 0f);
            if (_spaceAnim != null) _spaceAnim.TickAnimation(dt, false, 0f, 0f, 0f);
            bool useProceduralDeathRot = _anim == null
                && _planetaryAnim == null
                && _spaceAnim == null
                && (_monsterAnim == null || !_monsterAnim.HasActiveAnimator);
            if (_deathStartAltitude > 0.1f)
            {
                float sinkTarget = -Mathf.Max(0.9f, VisualHeight * 0.85f);
                float descentDur = _baseAltitudeLayer == SquadAltitudeLayer.Cosmic ? 3.2f : 2.5f;
                float t = Mathf.Clamp01(_dyingTimer / descentDur);
                float eased = Mathf.Pow(t, 1.75f);
                FlightAltitude = Mathf.Lerp(_deathStartAltitude, sinkTarget, eased);
                if (_motionRoot != null)
                {
                    _motionRoot.localPosition = new Vector3(_deathStartMotionPos.x, FlightAltitude, _deathStartMotionPos.z);
                    if (useProceduralDeathRot)
                    {
                        float rollSign = (EntityId % 2 == 0) ? 1f : -1f;
                        var crashRot = _deathStartMotionRot * Quaternion.Euler(68f, 0f, rollSign * 38f);
                        _motionRoot.localRotation = Quaternion.Slerp(_deathStartMotionRot, crashRot, Mathf.SmoothStep(0f, 1f, t));
                    }
                    if (_dyingTimer > descentDur)
                    {
                        float tFade = Mathf.Clamp01((_dyingTimer - descentDur) / 0.55f);
                        _motionRoot.localScale = Vector3.Lerp(_deathStartMotionScale, Vector3.one * 0.05f, tFade);
                    }
                }
                else
                {
                    var p = transform.position;
                    p.y = FlightAltitude;
                    transform.position = p;
                }
                return _dyingTimer < (descentDur + 0.55f);
            }
            if (useProceduralDeathRot)
            {
                Transform rotTarget = _motionRoot != null ? _motionRoot : _model;
                if (rotTarget != null) rotTarget.localRotation = Quaternion.Slerp(rotTarget.localRotation, Quaternion.Euler(80f, 0f, 0f), dt * 4f);
            }
            if (_dyingTimer > 2.2f) transform.position += Vector3.down * dt * 0.8f;
            return _dyingTimer < 4f;
        }

        public void Sync(SquadEntity e, float dt, bool heroDead)
        {
            bool rtsPaused = IsRtsSessionPaused();
            SetRtsPauseState(rtsPaused);
            if (rtsPaused) return;
            var target = new Vector3(e.Pos.X, 0f, e.Pos.Z);
            var pos = transform.position;
            float follow = 1f - Mathf.Exp(-dt * 18f);
            pos = Vector3.Lerp(pos, target, follow);
            if ((pos - target).sqrMagnitude > 25f) pos = target; // teleporte (renascer)
            transform.position = pos;
            if (e.IsUnitLike)
            {
                var rot = Quaternion.Euler(0f, e.FacingDeg, 0f);
                transform.rotation = Quaternion.Slerp(transform.rotation, rot, 1f - Mathf.Exp(-dt * 12f));
                float invDt = 1f / Mathf.Max(0.0001f, dt);
                Vector3 deltaMove = pos - _lastPos;
                Vector3 worldVel = deltaMove * invDt;
                float speed = deltaMove.magnitude * invDt;
                _lastPos = pos;
                float currentYaw = transform.eulerAngles.y;
                float yawRate = Mathf.DeltaAngle(_lastYawDeg, currentYaw) / Mathf.Max(0.001f, dt);
                _lastYawDeg = currentYaw;
                float max = e.Unit != null ? e.Unit.MoveSpeed : 4f;
                float speed01 = Mathf.Clamp01(speed / Mathf.Max(0.1f, max));

                // Altitude em 3 camadas: Ground (0m) / Hover (2.6m) / Air (4.5-7.5m, 0.25m em Ensnare) / Cosmic (12-16.5m, ~6m em GravityPull)
                var effLayer = e.EffectiveAltitudeLayer;
                bool isGravityPulled = e.GravityPulledTimer > 0f;
                bool isEnsnaredAir = e.EnsnareTimer > 0f && _baseFlightAltitude > 0.1f;
                float targetAlt = ComputeTargetAltitude(e);
                float altLerpRate = (_baseAltitudeLayer == SquadAltitudeLayer.Cosmic || isGravityPulled) ? 6.5f : 7f;
                FlightAltitude = Mathf.Lerp(FlightAltitude, targetAlt, 1f - Mathf.Exp(-dt * altLerpRate));

                // Ancoragem visual em modo assalto (SiegeModeActive)
                float targetSiege = e.SiegeModeActive ? 1f : 0f;
                _siegeBlend = Mathf.Lerp(_siegeBlend, targetSiege, 1f - Mathf.Exp(-dt * 8f));
                float verticalDebuffPitch = isEnsnaredAir ? 6f : (isGravityPulled && _baseAltitudeLayer == SquadAltitudeLayer.Cosmic ? 8f : 0f);

                _attackKick = Mathf.Max(0f, _attackKick - dt * (_isCatalogShip ? 5.8f : 4f));
                _hitFlashTimer = Mathf.Max(0f, _hitFlashTimer - dt);
                _hitReactCooldown = Mathf.Max(0f, _hitReactCooldown - dt);
                _workActionCooldown = Mathf.Max(0f, _workActionCooldown - dt);

                bool isWorking = e.IsWorker && e.AttackAnimTimer > 0f
                    && (e.Order.Type == SquadOrderType.Gather || e.Order.Type == SquadOrderType.Repair || e.Order.Type == SquadOrderType.Build);
                if (isWorking) _workAnimPhase += dt * 11f;
                float workBob = isWorking ? Mathf.Abs(Mathf.Sin(_workAnimPhase)) * 0.10f : 0f;
                float workPitch = isWorking ? Mathf.Sin(_workAnimPhase) * 9.5f + 5.0f : 0f;
                float workRoll = isWorking ? Mathf.Cos(_workAnimPhase * 0.5f) * 4.5f : 0f;

                if (_motionRoot != null)
                {
                    _motionRoot.localScale = Vector3.Lerp(Vector3.one, new Vector3(1.08f, 0.88f, 1.08f), _siegeBlend);
                }

                if (_anim != null)
                {
                    if (_motionRoot != null)
                    {
                        _motionRoot.localPosition = new Vector3(0f, FlightAltitude + workBob * 0.5f, 0f);
                        _motionRoot.localRotation = Quaternion.Euler(4.5f * _siegeBlend + verticalDebuffPitch + workPitch * 0.65f, 0f, workRoll * 0.5f);
                    }
                    bool wantsGuardIdle = !isWorking && (e.IsDefendingStance || e.Order.Type == SquadOrderType.Hold)
                        && speed <= 0.25f && e.AttackAnimTimer <= 0f;
                    if (isWorking)
                    {
                        _guardStanceActive = false;
                        _guardStanceUsesLoopClip = false;
                        _anim.SetCombatStance(true, playTransitionAnim: false);
                        if (!_anim.IsActionCommitted && _anim.ActionOverrideRemaining <= 0f && _workActionCooldown <= 0f)
                        {
                            _anim.TriggerActionAnimation(HeroMotionState.StrikeObject, 0.42f);
                            _workActionCooldown = 0.55f;
                        }
                        else if (speed > 0.25f)
                        {
                            _anim.UpdateArenaCombatLocomotion(worldVel, currentYaw, 0f, dt);
                        }
                    }
                    else if (wantsGuardIdle)
                    {
                        if (_anim.ActionOverrideRemaining <= 0f && (!_guardStanceActive || !_guardStanceUsesLoopClip))
                        {
                            string blockClip = ResolveBlockIdleClipName();
                            if (_anim.PlayCombatIdleClip(blockClip, 0.16f))
                            {
                                _guardStanceActive = true;
                                _guardStanceUsesLoopClip = true;
                            }
                            else
                            {
                                _anim.TriggerActionAnimation(HeroMotionState.BlockIdle, 1.8f);
                                _guardStanceActive = true;
                                _guardStanceUsesLoopClip = false;
                            }
                        }
                    }
                    else
                    {
                        _guardStanceActive = false;
                        _guardStanceUsesLoopClip = false;
                        _anim.SetCombatStance(true, playTransitionAnim: false);
                        _anim.SetCombatReadyIdle(true);
                        _anim.UpdateArenaCombatLocomotion(worldVel, currentYaw, 0f, dt);
                    }
                }
                else if (_planetaryAnim != null)
                {
                    if (_motionRoot != null)
                    {
                        _motionRoot.localPosition = new Vector3(0f, FlightAltitude + workBob * 0.7f, 0f);
                        _motionRoot.localRotation = Quaternion.Euler(4.5f * _siegeBlend + verticalDebuffPitch + workPitch * 0.8f, 0f, workRoll * 0.65f);
                    }
                    if (isWorking && _workActionCooldown <= 0f)
                    {
                        _planetaryAnim.TriggerAttack(0.42f);
                        _workActionCooldown = 0.60f;
                    }
                    float rollDeg = _baseFlightAltitude > 0.1f && !isEnsnaredAir && !isGravityPulled
                        ? Mathf.Clamp(-yawRate * 0.14f, -22f, 22f)
                        : 0f;
                    bool defendingAura = e.IsDefendingStance || e.ShieldHp > 0f || e.TauntTimer > 0f;
                    _planetaryAnim.TickAnimation(dt, speed01, rollDeg, defendingAura, _bobPhase);
                }
                else if (_spaceAnim != null)
                {
                    if (_motionRoot != null)
                    {
                        _motionRoot.localPosition = new Vector3(0f, FlightAltitude + workBob * 0.6f, 0f);
                        _motionRoot.localRotation = Quaternion.Euler(4.5f * _siegeBlend + verticalDebuffPitch + workPitch * 0.6f, 0f, workRoll * 0.6f);
                    }
                    float hitFlash01 = _hitFlashTimer > 0f ? 1f : 0f;
                    _spaceAnim.TickAnimation(dt, speed > 0.25f, speed01, 0f, hitFlash01);
                }
                else if (_monsterAnim != null)
                {
                    if (_motionRoot != null)
                    {
                        float hoverBob = 0f;
                        if (_baseFlightAltitude > 0.1f && !isEnsnaredAir)
                        {
                            float bobFreq = effLayer == SquadAltitudeLayer.Cosmic ? 1.5f : 2.2f;
                            float bobAmp = isGravityPulled ? 0.10f : (effLayer == SquadAltitudeLayer.Cosmic ? 0.24f : 0.18f);
                            _bobPhase += dt * bobFreq;
                            hoverBob = Mathf.Sin(_bobPhase) * bobAmp;
                        }
                        _motionRoot.localPosition = new Vector3(0f, FlightAltitude + hoverBob + workBob * 0.75f, 0f);
                        float rollDeg = _baseFlightAltitude > 0.1f && !isEnsnaredAir && !isGravityPulled
                            ? Mathf.Clamp(-yawRate * 0.14f, -20f, 20f)
                            : 0f;
                        _motionRoot.localRotation = Quaternion.Euler(4.5f * _siegeBlend + verticalDebuffPitch + workPitch * 0.8f, 0f, rollDeg + workRoll * 0.7f);
                    }
                    var activeCtrl = SquadBattleController.Active;
                    _monsterAnim.ExternalTimeScale = activeCtrl != null ? Mathf.Clamp(activeCtrl.SimTimeScale, 0f, 4f) : 1f;
                    if (isWorking && _workActionCooldown <= 0f)
                    {
                        _monsterAnim.PlayAttack();
                        _workActionCooldown = 0.62f;
                    }
                    _monsterAnim.SetMoving(speed > 0.25f, speed);
                    _monsterAnim.SetCombatAlert(e.AttackAnimTimer > 0f || e.IsDefendingStance || isWorking);
                }
                else if (_motionRoot != null)
                {
                    if (_baseFlightAltitude > 0.1f)
                    {
                        // Naves Aereas/Cosmicas/Hover: voo orbital elevado com bobbing suave, banking ao manobrar e recoil de disparo
                        float bobFreq = isEnsnaredAir ? 1.1f : (effLayer == SquadAltitudeLayer.Cosmic ? 1.5f : 2.4f);
                        float bobAmp = isEnsnaredAir ? 0.08f : (isGravityPulled ? 0.12f : (effLayer == SquadAltitudeLayer.Cosmic ? 0.28f : 0.42f));
                        _bobPhase += dt * bobFreq;
                        float hoverY = FlightAltitude + Mathf.Sin(_bobPhase) * bobAmp + workBob;
                        float shipTurnBank = (_isCatalogShip && !isEnsnaredAir && !isGravityPulled)
                            ? Mathf.Clamp(-yawRate * 0.24f, -26f, 26f)
                            : 0f;
                        _shipBankAngle = Mathf.Lerp(_shipBankAngle, shipTurnBank, 1f - Mathf.Exp(-dt * 8f));
                        float recoilZ = _isCatalogShip ? (-_attackKick * 0.56f) : (_attackKick * 0.45f);
                        float firePitch = _isCatalogShip ? (-_attackKick * 6.0f) : 0f;
                        float fireRoll = _isCatalogShip ? (_attackKick * ((_attackComboStep % 2 == 0) ? 7.5f : -7.5f)) : 0f;
                        float idleRoll = (isEnsnaredAir || isGravityPulled) ? 0f : Mathf.Sin(_bobPhase * 0.7f) * (speed > 0.5f ? 11f : 3.5f);
                        _motionRoot.localPosition = new Vector3(0f, hoverY, recoilZ);
                        _motionRoot.localRotation = Quaternion.Euler(
                            (speed > 0.5f ? 8f : 0f) + 4.5f * _siegeBlend + verticalDebuffPitch + workPitch + firePitch,
                            0f,
                            idleRoll + _shipBankAngle + fireRoll + workRoll);
                    }
                    else
                    {
                        _bobPhase += dt * (speed > 0.3f ? 10f : 2.2f);
                        float bob = (e.SiegeModeActive ? 0f : (speed > 0.3f ? Mathf.Abs(Mathf.Sin(_bobPhase)) * 0.08f : Mathf.Sin(_bobPhase) * 0.03f)) + workBob;
                        if (e.IsWorker) bob += 0.05f;
                        _motionRoot.localPosition = new Vector3(0f, bob, _attackKick * 0.35f);
                        _motionRoot.localRotation = Quaternion.Euler(
                            (speed > 0.3f ? 6f : 0f) + 4.5f * _siegeBlend + workPitch,
                            0f,
                            (e.SiegeModeActive ? 0f : Mathf.Sin(_bobPhase * 0.5f) * (speed > 0.3f ? 3f : 0.6f)) + workRoll);
                    }
                }

                ApplyStatusVisuals(e, dt);
                UpdateGroundProjectionVisuals(e);
            }
            else if (e.IsBuilding && _buildVisual != null)
            {
                _hitFlashTimer = Mathf.Max(0f, _hitFlashTimer - dt);
                _turretKickTimer = Mathf.Max(0f, _turretKickTimer - dt);
                ApplyBuildingEvolution(e, forceImmediate: false);
                if (!e.UnderConstruction)
                {
                    bool isVoid = e.Faction == SquadFaction.Void;
                    if (_tierOrbiterRoot != null)
                        _tierOrbiterRoot.localRotation = Quaternion.Euler(0f, _statusClock * (isVoid ? -36f : 32f), 0f);
                    if (_tierUpperHalo != null)
                        _tierUpperHalo.localRotation = Quaternion.Euler(90f, _statusClock * (isVoid ? 18f : -18f), 0f);
                }
                SyncBuildingConstructionVfxAndBar(e, dt, rtsPaused);
                if (_turretKickTimer > 0f && !e.UnderConstruction)
                {
                    float kick01 = Mathf.Clamp01(_turretKickTimer / TurretKickDuration);
                    float recoil = kick01 * kick01;
                    Vector3 bs = _buildVisual.transform.localScale;
                    _buildVisual.transform.localScale = new Vector3(bs.x * (1f + recoil * 0.045f), bs.y * (1f - recoil * 0.055f), bs.z * (1f + recoil * 0.045f));
                    if (_tierUpperHalo != null)
                        _tierUpperHalo.localScale = _tierUpperHaloBaseScale * (1f + recoil * 0.16f);
                    if (_tierOrbiterRoot != null)
                        _tierOrbiterRoot.localScale = _tierOrbiterBaseScale * (1f + recoil * 0.12f);
                    _hadTurretScalePulse = true;
                }
                else if (_hadTurretScalePulse)
                {
                    if (_tierUpperHalo != null) _tierUpperHalo.localScale = _tierUpperHaloBaseScale;
                    if (_tierOrbiterRoot != null) _tierOrbiterRoot.localScale = _tierOrbiterBaseScale;
                    _hadTurretScalePulse = false;
                }
                ApplyStatusVisuals(e, dt);
            }
            else if (e.IsResource && _model != null && e.ResourceMax > 0)
            {
                float k = Mathf.Lerp(0.55f, 1f, e.ResourceAmount / (float)e.ResourceMax);
                transform.localScale = new Vector3(k, k, k);
            }
        }

        private void LateUpdate()
        {
            if (_worldProgressRoot != null && _worldProgressRoot.activeSelf)
                UpdateWorldProgressBillboard(ResolveVfxLayer());
        }

        private int ResolveVfxLayer()
        {
            return gameObject.layer != 0 ? gameObject.layer : SquadBattleController.WorldLayer;
        }

        private static Camera _cachedLayerCamera;
        private static int _cachedLayerMask;
        private static int _lastLayerCamMissCount = -1;
        private static float _lastLayerCamMissTime = -10f;

        private static Camera ResolveLayerCamera(int layer)
        {
            int mask = 1 << Mathf.Clamp(layer, 0, 31);
            Camera mainCam = Camera.main;
            if (mainCam != null && mainCam.isActiveAndEnabled && (mainCam.cullingMask & mask) != 0)
            {
                _cachedLayerCamera = mainCam;
                _cachedLayerMask = mask;
                _lastLayerCamMissCount = -1;
                return mainCam;
            }

            if (_cachedLayerCamera != null
                && _cachedLayerMask == mask
                && _cachedLayerCamera.isActiveAndEnabled
                && (_cachedLayerCamera.cullingMask & mask) != 0)
            {
                return _cachedLayerCamera;
            }

            int camCount = Camera.allCamerasCount;
            if (_cachedLayerCamera == null
                && _cachedLayerMask == mask
                && camCount == _lastLayerCamMissCount
                && Mathf.Abs(Time.unscaledTime - _lastLayerCamMissTime) < 0.5f)
            {
                return mainCam;
            }

            Camera[] all = Camera.allCameras;
            for (int i = 0; i < all.Length; i++)
            {
                Camera c = all[i];
                if (c != null && c.isActiveAndEnabled && (c.cullingMask & mask) != 0)
                {
                    _cachedLayerCamera = c;
                    _cachedLayerMask = mask;
                    _lastLayerCamMissCount = -1;
                    return c;
                }
            }
            _cachedLayerCamera = null;
            _cachedLayerMask = mask;
            _lastLayerCamMissCount = camCount;
            _lastLayerCamMissTime = Time.unscaledTime;
            return mainCam;
        }

        private static void EnsureWorldBarAssetsLoaded()
        {
            if (_worldBarAssetsLoaded) return;
            _worldBarAssetsLoaded = true;
            _frameBuildAnuSprite = Resources.Load<Sprite>(BuildFrameAnuPath);
            _frameBuildArchonSprite = Resources.Load<Sprite>(BuildFrameArchonPath);
            _iconBuildScaffoldSprite = Resources.Load<Sprite>(BuildIconScaffoldPath);
            _iconBuildUpgradingSprite = Resources.Load<Sprite>(BuildIconUpgradingPath);
            _worldBarFont = Resources.Load<Font>(WorldBarFontPath)
                ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf")
                ?? Resources.GetBuiltinResource<Font>("Arial.ttf");

            if (_barFillWhiteTex == null)
            {
                _barFillWhiteTex = new Texture2D(4, 4, TextureFormat.RGBA32, false)
                {
                    name = "SquadWorldBarWhite",
                    wrapMode = TextureWrapMode.Clamp
                };
                var px = new Color32[16];
                for (int i = 0; i < px.Length; i++) px[i] = new Color32(255, 255, 255, 255);
                _barFillWhiteTex.SetPixels32(px);
                _barFillWhiteTex.Apply(false, true);
            }
            if (_barFillWhiteSprite == null && _barFillWhiteTex != null)
            {
                _barFillWhiteSprite = Sprite.Create(
                    _barFillWhiteTex,
                    new Rect(0f, 0f, _barFillWhiteTex.width, _barFillWhiteTex.height),
                    new Vector2(0.5f, 0.5f),
                    100f);
                _barFillWhiteSprite.name = "SquadWorldBarWhiteSprite";
            }
        }

        private static string ResolveLevelPrefix()
        {
            switch (PlanetDiscover.Core.LocalizationCatalog.ActiveLanguage)
            {
                case PlanetDiscover.Core.GameLanguage.BR:
                case PlanetDiscover.Core.GameLanguage.PT:
                    return "NV.";
                case PlanetDiscover.Core.GameLanguage.FR:
                    return "NIV.";
                case PlanetDiscover.Core.GameLanguage.AL:
                    return "ST.";
                case PlanetDiscover.Core.GameLanguage.CH:
                case PlanetDiscover.Core.GameLanguage.AR:
                case PlanetDiscover.Core.GameLanguage.EN:
                default:
                    // PlanetDiscoverRunic.ttf lacks CJK/Arabic glyphs and has no fallback fonts configured;
                    // keep ASCII-safe "LV." for EN/CH/AR so world-space build badges never render tofu boxes.
                    return "LV.";
            }
        }

        private static string FormatRemainingSeconds(float seconds)
        {
            int sec = Mathf.Max(0, Mathf.CeilToInt(seconds));
            if (sec >= 60)
                return (sec / 60) + "m " + (sec % 60).ToString("00") + "s";
            return sec + "s";
        }

        private void SyncBuildingConstructionVfxAndBar(SquadEntity e, float dt, bool isPaused)
        {
            if (e == null || _buildVisual == null) return;

            bool isUnderConstruction = e.Alive && e.UnderConstruction;
            bool isUpgrading = e.Alive && e.Upgrading;
            bool isActive = isUnderConstruction || isUpgrading;
            bool isUpgrade = !isUnderConstruction && isUpgrading;
            float progress = isUnderConstruction
                ? Mathf.Clamp01(e.BuildProgress)
                : (isUpgrading ? Mathf.Clamp01(e.UpgradeProgress) : 0f);

            bool buildCompleted = _wasUnderConstruction && !e.UnderConstruction && e.Alive;
            bool upgradeCompleted = _wasUpgrading && !e.Upgrading && e.Alive && e.StructureLevel > _lastCompletedLevel;
            bool completed = buildCompleted || upgradeCompleted;
            bool upgradeCanceled = _wasUpgrading && !e.Upgrading && (!e.Alive || e.StructureLevel <= _lastCompletedLevel);
            bool buildCanceledOrDead = _wasUnderConstruction && !e.UnderConstruction && !e.Alive;
            bool deadOrCanceled = !e.Alive || (!isActive && (upgradeCanceled || buildCanceledOrDead));

            int vfxLayer = ResolveVfxLayer();
            float footprintRadius = Mathf.Max(1.2f, e.Footprint * SquadGrid.TileSize * 0.52f);
            int targetLv = Mathf.Max(1, isUpgrade && e.UpgradeTargetLevel > 0 ? e.UpgradeTargetLevel : e.StructureLevel);
            float targetScaleY = ComputeBuildingVertScale(targetLv);
            float rigHeight = Mathf.Max(2.2f, (_baseBuildingHeight + _tierExtraHeight) * targetScaleY);
            ConstructionVfxTheme theme = e.Faction == SquadFaction.Void
                ? ConstructionVfxTheme.ArchonCrimsonViolet
                : ConstructionVfxTheme.AnuGoldenCyan;

            if (completed)
            {
                if (_appliedHammerOffset)
                {
                    _buildVisual.transform.localPosition = _buildVisualBaseLocalPos;
                    _appliedHammerOffset = false;
                }
                _lastCompletedLevel = Mathf.Max(_lastCompletedLevel, e.StructureLevel);
                _constructionRigActive = false;
                _lastConstructionProgress01 = 1f;
                _lastConstructionIsUpgrade = upgradeCompleted;
                if (_visible && !IsDying)
                {
                    if (_constructionRig == null)
                        _constructionRig = ConstructionUpgradeVfxRig.AttachOrGet(transform, footprintRadius, rigHeight, theme, vfxLayer, upgradeCompleted);
                    else
                        _constructionRig.Configure(footprintRadius, rigHeight, theme, vfxLayer, upgradeCompleted);
                    if (_constructionRig != null)
                    {
                        if (!_constructionRig.gameObject.activeSelf)
                            _constructionRig.gameObject.SetActive(true);
                        _constructionRig.PlayCompletionBurst();
                    }
                    _completionPopTimer = CompletionPopDuration;
                }
                else if (_constructionRig != null)
                {
                    _constructionRig.SetState(false, 0f, false, false);
                    _constructionRig.gameObject.SetActive(false);
                }
            }
            else if (isActive && _visible && !IsDying)
            {
                bool wasActive = _constructionRigActive;
                if (_constructionRig == null)
                {
                    _constructionRig = ConstructionUpgradeVfxRig.AttachOrGet(transform, footprintRadius, rigHeight, theme, vfxLayer, isUpgrade);
                }
                else if (!wasActive
                    || _constructionRig.AssignedLayer != vfxLayer
                    || _constructionRig.Theme != theme
                    || Mathf.Abs(_constructionRig.FootprintRadius - footprintRadius) > 0.05f
                    || Mathf.Abs(_constructionRig.Height - rigHeight) > 0.1f)
                {
                    _constructionRig.Configure(footprintRadius, rigHeight, theme, vfxLayer, isUpgrade);
                }

                if (_constructionRig != null)
                {
                    if (!_constructionRig.gameObject.activeSelf)
                        _constructionRig.gameObject.SetActive(true);
                    _constructionRig.SetState(true, progress, isUpgrade, isPaused);
                    _constructionRigActive = true;
                    _lastConstructionProgress01 = progress;
                    _lastConstructionIsUpgrade = isUpgrade;

                    if (!isPaused)
                    {
                        float vOff = _constructionRig.RecommendedVerticalPulseOffset;
                        float sy = Mathf.Clamp(_constructionRig.RecommendedSquashScaleY, 0.90f, 1.12f);
                        _buildVisual.transform.localPosition = _buildVisualBaseLocalPos + new Vector3(0f, vOff, 0f);
                        Vector3 bs = _buildVisual.transform.localScale;
                        _buildVisual.transform.localScale = new Vector3(bs.x, bs.y * sy, bs.z);
                        _appliedHammerOffset = true;
                    }
                }
            }
            else
            {
                if (_constructionRig != null && (_constructionRigActive || deadOrCanceled || _constructionRig.IsActive))
                {
                    _constructionRig.SetState(false, 0f, false, false);
                    if (deadOrCanceled && _constructionRig.gameObject.activeSelf)
                        _constructionRig.gameObject.SetActive(false);
                }
                _constructionRigActive = false;
                _lastConstructionProgress01 = 0f;
                if (_appliedHammerOffset)
                {
                    _buildVisual.transform.localPosition = _buildVisualBaseLocalPos;
                    _appliedHammerOffset = false;
                }
            }

            if (_completionPopTimer > 0f)
            {
                _completionPopTimer = Mathf.Max(0f, _completionPopTimer - dt);
                float t = 1f - (_completionPopTimer / CompletionPopDuration);
                float pop = t < 0.28f
                    ? Mathf.Lerp(1.0f, 1.12f, Mathf.Sin((t / 0.28f) * Mathf.PI * 0.5f))
                    : Mathf.Lerp(1.12f, 1.0f, 1f - Mathf.Pow(1f - (t - 0.28f) / 0.72f, 2.2f));
                Vector3 curScale = _buildVisual.transform.localScale;
                _buildVisual.transform.localScale = new Vector3(curScale.x * pop, curScale.y * pop, curScale.z * pop);
            }

            if (e.Alive && !e.UnderConstruction && !e.Upgrading && e.StructureLevel > _lastCompletedLevel)
                _lastCompletedLevel = e.StructureLevel;

            _wasUnderConstruction = isUnderConstruction;
            _wasUpgrading = isUpgrading;

            UpdateWorldProgressBar(e, isActive && _visible && !IsDying, isUpgrade, progress, footprintRadius, vfxLayer);
        }

        private void EnsureWorldProgressBar(int layer)
        {
            if (_worldProgressRoot != null) return;
            EnsureWorldBarAssetsLoaded();

            _worldProgressRoot = new GameObject("WorldBuildProgressCanvas");
            _worldProgressRoot.transform.SetParent(transform, false);
            var rootRt = _worldProgressRoot.AddComponent<RectTransform>();
            rootRt.sizeDelta = new Vector2(WorldBarCanvasWidth, WorldBarCanvasHeight);
            rootRt.pivot = new Vector2(0.5f, 0.5f);

            _worldProgressCanvas = _worldProgressRoot.AddComponent<Canvas>();
            _worldProgressCanvas.renderMode = RenderMode.WorldSpace;
            _worldProgressCanvas.overrideSorting = true;
            _worldProgressCanvas.sortingOrder = 15;
            _worldProgressCanvas.worldCamera = ResolveLayerCamera(layer);

            var labelGo = new GameObject("StatusLabel", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text), typeof(Outline));
            labelGo.transform.SetParent(_worldProgressRoot.transform, false);
            var labelRt = labelGo.GetComponent<RectTransform>();
            labelRt.anchorMin = new Vector2(0.5f, 0f);
            labelRt.anchorMax = new Vector2(0.5f, 0f);
            labelRt.pivot = new Vector2(0.5f, 0f);
            labelRt.anchoredPosition = new Vector2(23f, 44f);
            labelRt.sizeDelta = new Vector2(WorldBarWidth + 28f, 28f);
            _worldProgressLabel = labelGo.GetComponent<Text>();
            _worldProgressLabel.font = _worldBarFont;
            _worldProgressLabel.fontSize = 21;
            _worldProgressLabel.fontStyle = FontStyle.Bold;
            _worldProgressLabel.alignment = TextAnchor.MiddleCenter;
            _worldProgressLabel.horizontalOverflow = HorizontalWrapMode.Overflow;
            _worldProgressLabel.verticalOverflow = VerticalWrapMode.Overflow;
            _worldProgressLabel.raycastTarget = false;
            var outline = labelGo.GetComponent<Outline>();
            outline.effectColor = new Color(0f, 0f, 0f, 0.92f);
            outline.effectDistance = new Vector2(1.5f, -1.5f);

            var iconGo = new GameObject("BuildIcon", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            iconGo.transform.SetParent(_worldProgressRoot.transform, false);
            var iconRt = iconGo.GetComponent<RectTransform>();
            iconRt.anchorMin = new Vector2(0f, 0f);
            iconRt.anchorMax = new Vector2(0f, 0f);
            iconRt.pivot = new Vector2(0f, 0.5f);
            iconRt.anchoredPosition = new Vector2(4f, 22f);
            iconRt.sizeDelta = new Vector2(WorldBarIconSize, WorldBarIconSize);
            _worldProgressIconImg = iconGo.GetComponent<Image>();
            _worldProgressIconImg.preserveAspect = true;
            _worldProgressIconImg.raycastTarget = false;

            var frameGo = new GameObject("BarFrame", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            frameGo.transform.SetParent(_worldProgressRoot.transform, false);
            var frameRt = frameGo.GetComponent<RectTransform>();
            frameRt.anchorMin = new Vector2(1f, 0f);
            frameRt.anchorMax = new Vector2(1f, 0f);
            frameRt.pivot = new Vector2(1f, 0.5f);
            frameRt.anchoredPosition = new Vector2(-4f, 22f);
            frameRt.sizeDelta = new Vector2(WorldBarWidth, WorldBarHeight);
            _worldProgressFrameImg = frameGo.GetComponent<Image>();
            _worldProgressFrameImg.type = Image.Type.Sliced;
            _worldProgressFrameImg.pixelsPerUnitMultiplier = 40f / WorldBarHeight;
            _worldProgressFrameImg.raycastTarget = false;

            var slotGo = new GameObject("FillSlot", typeof(RectTransform));
            slotGo.transform.SetParent(frameGo.transform, false);
            _worldProgressFillSlot = slotGo.GetComponent<RectTransform>();
            _worldProgressFillSlot.anchorMin = Vector2.zero;
            _worldProgressFillSlot.anchorMax = Vector2.one;

            var fillGo = new GameObject("FillBar", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            fillGo.transform.SetParent(slotGo.transform, false);
            _worldProgressFillRt = fillGo.GetComponent<RectTransform>();
            _worldProgressFillRt.anchorMin = Vector2.zero;
            _worldProgressFillRt.anchorMax = new Vector2(0f, 1f);
            _worldProgressFillRt.offsetMin = Vector2.zero;
            _worldProgressFillRt.offsetMax = Vector2.zero;
            _worldProgressFillImg = fillGo.GetComponent<Image>();
            _worldProgressFillImg.sprite = _barFillWhiteSprite;
            _worldProgressFillImg.type = Image.Type.Simple;
            _worldProgressFillImg.raycastTarget = false;

            var sheenGo = new GameObject("FillSheen", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            sheenGo.transform.SetParent(fillGo.transform, false);
            var sheenRt = sheenGo.GetComponent<RectTransform>();
            sheenRt.anchorMin = new Vector2(0f, 0.58f);
            sheenRt.anchorMax = Vector2.one;
            sheenRt.offsetMin = Vector2.zero;
            sheenRt.offsetMax = Vector2.zero;
            _worldProgressSheenImg = sheenGo.GetComponent<Image>();
            _worldProgressSheenImg.sprite = _barFillWhiteSprite;
            _worldProgressSheenImg.type = Image.Type.Simple;
            _worldProgressSheenImg.raycastTarget = false;

            SquadBattleController.SetLayerRecursive(_worldProgressRoot, layer, includeUi: true);
            _worldProgressLastLayer = layer;
            _worldProgressStyled = false;
        }

        private void UpdateWorldProgressBar(SquadEntity e, bool show, bool isUpgrade, float progress, float footprintRadius, int layer)
        {
            if (!show)
            {
                if (_worldProgressRoot != null && _worldProgressRoot.activeSelf)
                    _worldProgressRoot.SetActive(false);
                return;
            }

            EnsureWorldProgressBar(layer);
            if (!_worldProgressRoot.activeSelf)
                _worldProgressRoot.SetActive(true);

            if (_worldProgressLastLayer != layer)
            {
                SquadBattleController.SetLayerRecursive(_worldProgressRoot, layer, includeUi: true);
                _worldProgressLastLayer = layer;
            }

            bool isArchon = e.Faction == SquadFaction.Void;
            if (!_worldProgressStyled || _worldProgressLastArchon != isArchon || _worldProgressLastUpgrade != isUpgrade)
            {
                _worldProgressStyled = true;
                _worldProgressLastArchon = isArchon;
                _worldProgressLastUpgrade = isUpgrade;

                Sprite frameSprite = isArchon ? _frameBuildArchonSprite : _frameBuildAnuSprite;
                _worldProgressFrameImg.sprite = frameSprite;
                _worldProgressFrameImg.enabled = frameSprite != null;
                _worldProgressFrameImg.type = Image.Type.Sliced;
                _worldProgressFrameImg.pixelsPerUnitMultiplier = 40f / WorldBarHeight;
                _worldProgressFrameImg.color = Color.white;

                float s = WorldBarHeight / 40f;
                if (isArchon)
                {
                    _worldProgressFillSlot.offsetMin = new Vector2(26f * s, 13f * s);
                    _worldProgressFillSlot.offsetMax = new Vector2(-26f * s, -13f * s);
                }
                else
                {
                    _worldProgressFillSlot.offsetMin = new Vector2(17f * s, 14f * s);
                    _worldProgressFillSlot.offsetMax = new Vector2(-17f * s, -13f * s);
                }

                Sprite iconSprite = isUpgrade ? _iconBuildUpgradingSprite : _iconBuildScaffoldSprite;
                _worldProgressIconImg.sprite = iconSprite;
                _worldProgressIconImg.enabled = iconSprite != null;
                _worldProgressIconImg.color = Color.white;

                if (isArchon)
                {
                    _worldProgressFillImg.color = isUpgrade
                        ? new Color(0.86f, 0.22f, 0.64f, 0.98f)
                        : new Color(0.92f, 0.34f, 0.54f, 0.96f);
                    _worldProgressSheenImg.color = isUpgrade
                        ? new Color(1.00f, 0.52f, 0.88f, 0.52f)
                        : new Color(1.00f, 0.68f, 0.78f, 0.45f);
                    _worldProgressLabel.color = new Color(1.00f, 0.88f, 0.94f, 1.0f);
                }
                else
                {
                    _worldProgressFillImg.color = isUpgrade
                        ? new Color(1.00f, 0.80f, 0.24f, 0.98f)
                        : new Color(0.36f, 0.92f, 0.96f, 0.96f);
                    _worldProgressSheenImg.color = isUpgrade
                        ? new Color(1.00f, 0.96f, 0.72f, 0.55f)
                        : new Color(1.00f, 0.90f, 0.56f, 0.50f);
                    _worldProgressLabel.color = isUpgrade
                        ? new Color(1.00f, 0.92f, 0.64f, 1.0f)
                        : new Color(0.88f, 0.97f, 1.00f, 1.0f);
                }
            }

            float clamped = Mathf.Clamp01(progress);
            _worldProgressFillRt.anchorMax = new Vector2(clamped, 1f);
            bool fillVisible = clamped > 0.002f;
            if (_worldProgressFillImg.enabled != fillVisible)
                _worldProgressFillImg.enabled = fillVisible;
            if (_worldProgressSheenImg.enabled != fillVisible)
                _worldProgressSheenImg.enabled = fillVisible;

            int pct = Mathf.Clamp(Mathf.RoundToInt(clamped * 100f), 0, 100);
            float remaining = isUpgrade
                ? Mathf.Max(0f, e.UpgradeRemainingSeconds)
                : Mathf.Max(0f, (e.Building != null ? Mathf.Max(1f, e.Building.BuildSeconds) : 20f) * (1f - clamped));
            int remSec = Mathf.Max(0, Mathf.CeilToInt(remaining));
            int dispTargetLv = isUpgrade ? Mathf.Max(2, e.UpgradeTargetLevel) : 0;
            if (pct != _worldProgressLastPct || remSec != _worldProgressLastSec || dispTargetLv != _worldProgressLastTargetLv)
            {
                _worldProgressLastPct = pct;
                _worldProgressLastSec = remSec;
                _worldProgressLastTargetLv = dispTargetLv;
                string timeText = FormatRemainingSeconds(remaining);
                _worldProgressLabel.text = isUpgrade
                    ? ResolveLevelPrefix() + dispTargetLv + " \u00B7 " + pct + "% \u00B7 " + timeText
                    : pct + "% \u00B7 " + timeText;
            }

            float worldScale = Mathf.Clamp(0.0155f + footprintRadius * 0.0020f, 0.0175f, 0.0235f);
            _worldProgressRoot.transform.localScale = new Vector3(worldScale, worldScale, worldScale);
            _worldProgressRoot.transform.localPosition = new Vector3(0f, Mathf.Max(2.8f, VisualHeight + 1.1f), 0f);
            UpdateWorldProgressBillboard(layer);
        }

        private void UpdateWorldProgressBillboard(int layer)
        {
            if (_worldProgressRoot == null) return;
            Camera cam = ResolveLayerCamera(layer);
            if (cam == null) return;
            _worldProgressRoot.transform.rotation = Quaternion.LookRotation(cam.transform.forward, cam.transform.up);
            if (_worldProgressCanvas != null && _worldProgressCanvas.worldCamera != cam)
                _worldProgressCanvas.worldCamera = cam;
        }
    }
}
