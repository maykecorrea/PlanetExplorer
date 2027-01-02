using System;
using System.Collections.Generic;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Combat.FFXI;
using PlanetDiscover.Core.Farming;
using PlanetDiscover.Core.Monsters;
using PlanetDiscover.Core.Base;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Core.World;
using PlanetDiscover.Presentation.ConstructionVfx;
using PlanetDiscover.Presentation.Vfx;
using UnityEngine;
using UnityEngine.Rendering;

namespace PlanetDiscover.Presentation
{
    public class TileColliderTag : MonoBehaviour
    {
        public int Tx;
        public int Tz;
    }

    public class CharacterClickTag : MonoBehaviour
    {
        public string UnitId;
    }

    public sealed class TerraNovaBuildingInteractable : MonoBehaviour, IWorldInteractable
    {
        public string BuildingId;
        public float SearchRadiusMeters = 3.2f;
        public float VisualSearchRadiusMeters => Mathf.Max(0.8f, SearchRadiusMeters);
    }

    /// <summary>
    /// Renderiza o mundo 3D carregando Prefabs/FBX exportados do Blender em Resources/Models/<id>
    /// (com fallback limpo enquanto os modelos .fbx do Blender estão sendo importados),
    /// suportando movimentação livre em 360º na exploração e grade estilo Final Fantasy Tactics no combate.
    /// </summary>
    public class PlanetSurfaceRenderer : MonoBehaviour
    {
        public const int ViewRadius = 15;
        public const float TileScale = 1.60f;
        public const float HeightStep = 0.45f;

        public static Vector3 TileToWorldPos(float tx, float tz, float y) => new Vector3(tx * TileScale, y, tz * TileScale);

        private static string ResolveArenaMonsterWeaponSpeciesId(string modelResPath, string monsterProfileId)
        {
            if (MonsterWeaponCatalog.IsHumanoidCompatible(monsterProfileId))
                return monsterProfileId;
            string p = (modelResPath ?? string.Empty).ToLowerInvariant();
            if (p.Contains("paladin")) return "monster_abyssal_paladin";
            if (p.Contains("colosso")) return "monster_colosso_pedra_general";
            if (p.Contains("cavern_stone")) return "cavern_stone_monster";
            if (p.Contains("scout_strong")) return "khardun_scout_strong";
            if (p.Contains("scout_weak") || p.Contains("scout")) return "khardun_scout_weak";
            return monsterProfileId;
        }

        private const string TnTileGrassPath = "Models/TerraNova/tn_tile_grass";
        private const string TnTileSoilPath = "Models/TerraNova/tn_tile_soil";
        private const string TnTileSandPath = "Models/TerraNova/tn_tile_sand";
        private const string TnTileRockPath = "Models/TerraNova/tn_tile_rock";
        private const string TnTileWaterPath = "Models/TerraNova/tn_tile_water";
        private const string TnTileMineralPath = "Models/TerraNova/tn_tile_mineral";
        private const string TnTileLavaPath = "Models/TerraNova/tn_tile_lava";
        private const string TnBridgePath = "Models/TerraNova/tn_colonial_bridge";
        private const string TnBasePadPath = "Models/TerraNova/tn_base_pad";
        private const string TnWhiteboxPath = "Models/TerraNova/tn_whitebox_structure";
        private const string TnArenaPlateauRoundPath = "Models/TerraNova/tn_arena_plateau_round";
        private const string TnArenaRampPath = "Models/TerraNova/tn_arena_ramp";
        private const string TnArenaBorderPylonPath = "Models/TerraNova/tn_arena_border_pylon";
        private const string TnTileHighlightFramePath = "Models/TerraNova/tn_tile_highlight_frame";
        private const string TnBoulderClusterPath = "Models/TerraNova/tn_rts_boulder_cluster";
        private const string TnOreCrystalNodePath = "Models/TerraNova/tn_ore_crystal_node";

        private readonly struct TileMeshTemplate
        {
            public readonly Mesh Mesh;
            public readonly bool IsGroundedY01;

            public TileMeshTemplate(Mesh mesh, bool isGroundedY01)
            {
                Mesh = mesh;
                IsGroundedY01 = isGroundedY01;
            }
        }

        private PixelArtGenerator _art;
        private Material _baseLitTemplate;
        private Material _cutoutTemplate;
        private Material _transparentTemplate;
        private bool _ownsBaseLitTemplate;
        private readonly Dictionary<string, Material> _groundMaterials = new Dictionary<string, Material>();
        private readonly Dictionary<string, Material[]> _tileSlotMaterials = new Dictionary<string, Material[]>();
        private readonly Dictionary<string, Material> _spriteMaterials = new Dictionary<string, Material>();
        private readonly Dictionary<string, Material> _highlightMaterials = new Dictionary<string, Material>();
        private readonly Dictionary<string, Material> _ringMaterials = new Dictionary<string, Material>();
        private readonly Dictionary<GroundType, TileMeshTemplate> _tileMeshCache = new Dictionary<GroundType, TileMeshTemplate>();
        private readonly Dictionary<string, Mesh> _terraNovaPropMeshCache = new Dictionary<string, Mesh>();
        private Mesh _proceduralUnitQuadMesh;
        private Mesh _proceduralFlatQuadMesh;
        private Mesh _proceduralUnitBoxMesh;
        private Mesh _proceduralRoundDaisMesh;
        private Mesh _whiteboxGridMesh;

        private readonly Dictionary<TileCoord, GameObject> _tileBlocks = new Dictionary<TileCoord, GameObject>();
        private readonly Dictionary<TileCoord, GameObject> _baseZonePickColliders = new Dictionary<TileCoord, GameObject>();
        private readonly List<GameObject> _dynamicObjects = new List<GameObject>();
        private readonly List<GameObject> _highlightQuads = new List<GameObject>();
        private GameObject _hoverCursor;
        private GameObject _liveHeroObject;
        private bool _liveHeroIs3D;
        private string _liveHeroUnitId;
        private string _liveHeroProfileId;
        private string _liveHeroModelPath;
        private HeroProtagonistGender _liveHeroGender = HeroProtagonistGender.Male;
        private float _liveHeroSmoothedY;
        private bool _hasLiveHeroSmoothedY;
        private float _liveHeroFootOffsetY;
        private TileCoord _lastRebuiltCenterTile;
        private bool _hasRebuiltCenterTile;
        public HeroAnimationController LiveHeroAnimator { get; private set; }
        public GameObject LiveHeroObject => _liveHeroObject;
        private readonly Dictionary<string, HeroAnimationController> _combatUnitAnimators = new Dictionary<string, HeroAnimationController>();
        // Ataque básico de ciclo cheio dos 5 heróis da Arena 360° (AttackTimingRules): ritmo medido entre golpes,
        // combo por velocidade, e números/sangue/projétil soltos no quadro do impacto do clip.
        private readonly Dictionary<string, float> _arenaLastAutoAttackAt = new Dictionary<string, float>();
        private readonly Dictionary<string, int> _arenaComboStep = new Dictionary<string, int>();
        private readonly Dictionary<string, int> _arenaImpactDeferFrame = new Dictionary<string, int>();
        private readonly Dictionary<string, float> _arenaImpactReleaseAt = new Dictionary<string, float>();
        private struct ArenaDeferredPopup { public float At; public CombatDamagePopupEvent Ev; }
        private readonly List<ArenaDeferredPopup> _arenaDeferredPopups = new List<ArenaDeferredPopup>();
        private readonly List<CombatDamagePopupEvent> _arenaPopupWork = new List<CombatDamagePopupEvent>();
        private struct ArenaDeferredAction { public float At; public System.Action Run; }
        private readonly List<ArenaDeferredAction> _arenaDeferredActions = new List<ArenaDeferredAction>();
        private readonly List<string> _arenaHeldDeaths = new List<string>();
        private readonly Dictionary<string, MonsterAnimationController> _arenaMonsterAnimators = new Dictionary<string, MonsterAnimationController>();
        private readonly Dictionary<string, Vector3> _combatUnitPositions = new Dictionary<string, Vector3>();
        private readonly Dictionary<string, Vector3> _arenaPrevPositions = new Dictionary<string, Vector3>();
        private readonly HashSet<Material> _ownedGroundMaterials = new HashSet<Material>();
        private readonly HashSet<string> _arenaDeathFluidTriggered = new HashSet<string>(StringComparer.Ordinal);
        private readonly HashSet<string> _arenaDeathAnimTriggered = new HashSet<string>(StringComparer.Ordinal);

        private sealed class TrackedBaseBuildingVfx
        {
            public string BuildingId;
            public Transform Transform;
            public Vector3 BaseLocalScale;
            public GameObject RigHost;
            public float FootprintRadius;
            public float Height;
            public bool IsBaseHub;
            public bool HasLinkedModule;
            public BaseModuleType LinkedModule;
            public bool WasUpgrading;
            public int LastObservedLevel;
            public float PopAnimTimer = -1f;
            public ConstructionUpgradeVfxRig Rig;
        }

        private const float BuildingVfxSyncIntervalSeconds = 0.25f;
        private const float BuildingPopAnimDurationSeconds = 0.45f;
        private readonly List<TrackedBaseBuildingVfx> _trackedBaseBuildingVfx = new List<TrackedBaseBuildingVfx>();
        private GameSession _lastSurfaceSession;
        private float _buildingVfxSyncTimer = BuildingVfxSyncIntervalSeconds;

        private void OnEnable()
        {
            LevelUpCelestialVfxController.RegisterTargetResolver(ResolveLevelUpTarget);
            if (_lastSurfaceSession != null)
            {
                _lastSurfaceSession.OnStateChanged -= HandleSurfaceSessionStateChanged;
                _lastSurfaceSession.OnStateChanged += HandleSurfaceSessionStateChanged;
            }
        }

        private void OnDisable()
        {
            LevelUpCelestialVfxController.UnregisterTargetResolver(ResolveLevelUpTarget);
            if (_lastSurfaceSession != null)
                _lastSurfaceSession.OnStateChanged -= HandleSurfaceSessionStateChanged;
        }

        private void BindSurfaceSession(GameSession session)
        {
            if (ReferenceEquals(_lastSurfaceSession, session)) return;
            if (_lastSurfaceSession != null)
                _lastSurfaceSession.OnStateChanged -= HandleSurfaceSessionStateChanged;
            _lastSurfaceSession = session;
            if (_lastSurfaceSession != null && isActiveAndEnabled)
                _lastSurfaceSession.OnStateChanged += HandleSurfaceSessionStateChanged;
        }

        private void HandleSurfaceSessionStateChanged()
        {
            _buildingVfxSyncTimer = BuildingVfxSyncIntervalSeconds;
        }

        private bool ResolveLevelUpTarget(CombatUnitState unit, out Transform target, out float footOffsetY)
        {
            target = null;
            footOffsetY = 0f;
            if (unit == null) return false;
            if (!string.IsNullOrEmpty(unit.UnitId)
                && _combatUnitAnimators.TryGetValue(unit.UnitId, out var anim)
                && anim != null)
            {
                target = anim.transform;
                return true;
            }
            if (_liveHeroObject != null
                && (string.IsNullOrEmpty(_liveHeroUnitId)
                    || string.Equals(_liveHeroUnitId, unit.UnitId, StringComparison.OrdinalIgnoreCase)))
            {
                target = _liveHeroObject.transform;
                return true;
            }
            return false;
        }
        private readonly Dictionary<string, GameObject> _arenaCombatantObjects = new Dictionary<string, GameObject>();
        private bool _isWhiteboxSandboxMode;
        private Material _whiteboxFloorMat;
        private Material _whiteboxCubeMat;
        private Material _whiteboxRampMat;
        private Material _whiteboxGridLineMat;

        public bool TryGetCombatUnitWorldPos(string unitId, out Vector3 worldPos)
        {
            if (!string.IsNullOrEmpty(unitId) && _combatUnitPositions.TryGetValue(unitId, out worldPos))
                return true;
            worldPos = Vector3.zero;
            return false;
        }

        public void PlayUnitSkillChoreography(string unitId, string skillId, Vector3 targetWorldPos)
        {
            if (!string.IsNullOrEmpty(unitId) && _combatUnitAnimators.TryGetValue(unitId, out var unitAnim) && unitAnim != null)
            {
                if (SamuraiFlameBladeRules.IsSamuraiSkill(skillId))
                {
                    var flamePal = SamuraiFlameBladeRules.ResolveForSkill(skillId);
                    var wpn = unitAnim.GetComponent<CharacterWeaponAttachmentController>() ?? unitAnim.GetComponentInChildren<CharacterWeaponAttachmentController>(true);
                    wpn?.TriggerVolumetricFlameSwing(flamePal, 0.56f);
                    if (Application.isPlaying)
                        PlanetDiscover.Presentation.Vfx.VolumetricFlameVfxLibrary.SpawnShapeForPalette(flamePal, unitAnim.transform.position, targetWorldPos, 2.5f);
                }
                unitAnim.PlaySkillChoreography(skillId, targetWorldPos);
                return;
            }
            if (LiveHeroAnimator != null)
            {
                if (SamuraiFlameBladeRules.IsSamuraiSkill(skillId))
                {
                    var flamePal = SamuraiFlameBladeRules.ResolveForSkill(skillId);
                    var wpn = LiveHeroAnimator.GetComponent<CharacterWeaponAttachmentController>() ?? LiveHeroAnimator.GetComponentInChildren<CharacterWeaponAttachmentController>(true);
                    wpn?.TriggerVolumetricFlameSwing(flamePal, 0.56f);
                    if (Application.isPlaying)
                        PlanetDiscover.Presentation.Vfx.VolumetricFlameVfxLibrary.SpawnShapeForPalette(flamePal, LiveHeroAnimator.transform.position, targetWorldPos, 2.5f);
                }
                LiveHeroAnimator.PlaySkillChoreography(skillId, targetWorldPos);
                return;
            }
            Vector3 casterPos = (!string.IsNullOrEmpty(unitId) && _combatUnitPositions.TryGetValue(unitId, out var pos))
                ? pos
                : targetWorldPos;
            AetherMagicArtEffect3DController.PlaySkillEffect(skillId, casterPos, targetWorldPos, this);
        }

        private Transform _worldRoot;
        private Transform _entitiesRoot;
        private Transform _highlightsRoot;
        private HangarLaunchAndThrusterController _hangarController;
        private MothershipLandingAndGravityCollectorController _mothershipController;
        public MothershipLandingAndGravityCollectorController MothershipController => _mothershipController;
        private PetCompanionController _petController;
        public PetCompanionController PetController => _petController;
        private Chapter01KharDunSceneController _chapter01Controller;
        public Chapter01KharDunSceneController Chapter01Controller => _chapter01Controller;
        private TreasureChestWorldController _treasureChestController;
        public TreasureChestWorldController TreasureChestController => _treasureChestController;
        private RealisticWaterInteractionController _waterController;
        public RealisticWaterInteractionController WaterController => _waterController;
        private CombatFieldEntity3DController _fieldEntityController;
        public CombatFieldEntity3DController FieldEntityController => _fieldEntityController;
        public ScenarioMonumentalBoundaryBuilder.BoundaryBuildReport LastBoundaryReport { get; private set; }
        public bool IsWorldVisible { get; private set; } = true;

        // Open-world ~1000m x 1000m (-312..+312 tiles) habitat discovery and subtle fog tint state
        public const float SurfaceHabitatPollIntervalSeconds = 0.25f;
        public const float SurfaceFogLerpSpeed = 1.6f;
        public event Action<string> OnSurfaceHabitatChangedToast;
        public PlanetarySurfaceHabitatKind CurrentSurfaceHabitat => _currentSurfaceHabitat;
        public string CurrentSurfaceHabitatName => _currentSurfaceHabitatName;

        private PlanetarySurfaceHabitatKind _currentSurfaceHabitat = PlanetarySurfaceHabitatKind.ColonyHeartland;
        private string _currentSurfaceHabitatName = string.Empty;
        private string _surfaceHabitatPlanetKey = string.Empty;
        private PlanetBiome _surfaceHabitatBiome = PlanetBiome.Temperate;
        private readonly HashSet<PlanetarySurfaceHabitatKind> _discoveredSurfaceHabitats = new HashSet<PlanetarySurfaceHabitatKind>();
        private static readonly Color GlacialFogBaseColor = new Color(0.58f, 0.78f, 0.94f, 1f);
        private const float GlacialFogBaseDensity = 0.0022f;
        private static readonly Color GlacialSkyBgColor = new Color(0.10f, 0.22f, 0.38f, 1f);
        private static readonly Color GlacialAmbientSkyColor = new Color(0.56f, 0.78f, 0.96f, 1f);
        private static readonly Color GlacialAmbientEquatorColor = new Color(0.36f, 0.56f, 0.72f, 1f);
        private static readonly Color GlacialAmbientGroundColor = new Color(0.12f, 0.20f, 0.30f, 1f);
        private const float TileGapOverlapFactor = 1.004f;
        private bool _hasBaseSurfaceFog;
        private Color _baseSurfaceFogColor;
        private float _baseSurfaceFogDensity;
        private bool _hasTargetSurfaceFog;
        private Color _targetSurfaceFogColor;
        private float _targetSurfaceFogDensity;
        private float _surfaceHabitatPollTimer;
        private EndlessHorizonVistaController _horizonVista;
        private EndlessHorizonBiome _horizonVistaBiome;
        private bool _hasHorizonVista;
        private OpenWorldTerrainBuildResult _outerChunkedTerrain;
        private string _outerTerrainPlanetKey;
        private PlanetDiscover.Presentation.UI.CombatFloatingFeedbackController _cachedFeedbackController;
        private bool _didSearchFeedbackController;

        /// <summary>
        /// Oculta/exibe APENAS os containers filhos do mundo 3D (NUNCA desativa this.gameObject / GameRoot,
        /// que também hospeda GameBootstrapController, UIDocument, ExclusiveUI e GameAudioManager!).
        /// </summary>
        public void SetWorldVisible(bool visible)
        {
            IsWorldVisible = visible;
            if (_worldRoot != null) _worldRoot.gameObject.SetActive(visible);
            if (_entitiesRoot != null) _entitiesRoot.gameObject.SetActive(visible);
            if (_highlightsRoot != null) _highlightsRoot.gameObject.SetActive(visible);
            if (!visible)
            {
                _hangarController?.SetVisible(false);
                _mothershipController?.SetVisible(false);
                _petController?.SetVisible(false);
            }
            if (_chapter01Controller != null)
            {
                var chRoot = transform.Find("Chapter01KharDunRoot");
                if (chRoot != null) chRoot.gameObject.SetActive(visible);
            }
        }

        public void Initialize(PixelArtGenerator art)
        {
            _art = art;
            _baseLitTemplate = Resources.Load<Material>("HD2D_PBRNormalTemplate")
                            ?? Resources.Load<Material>("HD2D_LitTemplate");
            _cutoutTemplate = Resources.Load<Material>("HD2D_SpriteCutoutTemplate");
            _transparentTemplate = Resources.Load<Material>("HD2D_TransparentTemplate");
            if (_baseLitTemplate == null || InteractableVisualGuard.IsErrorShader(_baseLitTemplate.shader))
            {
                var shader = Shader.Find("Universal Render Pipeline/Lit")
                          ?? Shader.Find("Universal Render Pipeline/Unlit")
                          ?? Shader.Find("Sprites/Default");
                _baseLitTemplate = new Material(shader);
                _ownsBaseLitTemplate = true;
            }
            if (_cutoutTemplate == null || InteractableVisualGuard.IsErrorShader(_cutoutTemplate.shader))
                _cutoutTemplate = _baseLitTemplate;
            if (_transparentTemplate == null || InteractableVisualGuard.IsErrorShader(_transparentTemplate.shader))
                _transparentTemplate = _baseLitTemplate;

            _worldRoot = new GameObject("TerrainRoot").transform;
            _worldRoot.SetParent(transform, false);

            _entitiesRoot = new GameObject("EntitiesRoot").transform;
            _entitiesRoot.SetParent(transform, false);

            _highlightsRoot = new GameObject("HighlightsRoot").transform;
            _highlightsRoot.SetParent(transform, false);

            _hangarController = gameObject.GetComponent<HangarLaunchAndThrusterController>()
                                ?? gameObject.AddComponent<HangarLaunchAndThrusterController>();
            _hangarController.EnsureRoot(transform);

            _mothershipController = gameObject.GetComponent<MothershipLandingAndGravityCollectorController>()
                                    ?? gameObject.AddComponent<MothershipLandingAndGravityCollectorController>();
            _mothershipController.EnsureRoot(transform);

            _petController = gameObject.GetComponent<PetCompanionController>()
                             ?? gameObject.AddComponent<PetCompanionController>();
            _petController.EnsureRoot(transform);

            _chapter01Controller = gameObject.GetComponent<Chapter01KharDunSceneController>()
                                   ?? gameObject.AddComponent<Chapter01KharDunSceneController>();
            _chapter01Controller.EnsureRoot(transform);

            _treasureChestController = gameObject.GetComponent<TreasureChestWorldController>()
                                       ?? gameObject.AddComponent<TreasureChestWorldController>();
            _treasureChestController.EnsureRoot(transform);

            _waterController = gameObject.GetComponent<RealisticWaterInteractionController>()
                               ?? gameObject.AddComponent<RealisticWaterInteractionController>();
            _fieldEntityController = gameObject.GetComponent<CombatFieldEntity3DController>()
                                     ?? gameObject.AddComponent<CombatFieldEntity3DController>();
            _fieldEntityController.EnsureRoot(transform);

            CreateHoverCursor();
        }

        public void SetVisible(bool visible)
        {
            if (_worldRoot != null) _worldRoot.gameObject.SetActive(visible);
            if (_entitiesRoot != null) _entitiesRoot.gameObject.SetActive(visible);
            if (_highlightsRoot != null) _highlightsRoot.gameObject.SetActive(visible);
            if (_hangarController != null) _hangarController.SetVisible(visible);
            if (_mothershipController != null) _mothershipController.SetVisible(visible);
            if (_petController != null) _petController.SetVisible(visible);
            if (_chapter01Controller != null && !visible) _chapter01Controller.SyncWithState(null, false);
            if (_treasureChestController != null && !visible) _treasureChestController.SyncWithSession(null, false);
        }

        public void UpdateLiveWorldAnimations(GameSession session, float dt)
        {
            if (session != null && session.IsInChapter01KharDun && _chapter01Controller != null)
            {
                _chapter01Controller.UpdateAnimations(session.Chapter01, dt);
                if (_petController != null) _petController.UpdateLive(session, this, dt);
                return;
            }
            if (_hangarController != null)
                _hangarController.UpdateLive(session, this, dt);
            if (_mothershipController != null)
                _mothershipController.UpdateLive(session, this, dt);
            if (_petController != null)
                _petController.UpdateLive(session, this, dt);
            if (_waterController != null && session != null && _liveHeroObject != null)
                _waterController.TickWaterInteraction(_liveHeroObject.transform.position, dt);

            if (!_isWhiteboxSandboxMode
                && session != null
                && session.CurrentMode == GameModeState.FarmAndExplore
                && session.ActiveGrid != null)
            {
                UpdateSurfaceHabitatFeedback(session, session.ActiveGrid, dt, snapFog: false);
            }

            if (session != null && session.CurrentMode == GameModeState.FreeRoamArenaCombat &&
                session.PlayerSquad != null && session.PlayerSquad.Count > 0 &&
                _arenaCombatantObjects.TryGetValue(session.PlayerSquad[0].UnitId, out var arenaHeroGo) && arenaHeroGo != null)
            {
                PlanetDiscover.Presentation.UI.WorldOverheadVitalsAndTargetOverlay.RegisterLiveHero(arenaHeroGo.transform);
            }
            else if (_liveHeroObject != null)
            {
                PlanetDiscover.Presentation.UI.WorldOverheadVitalsAndTargetOverlay.RegisterLiveHero(_liveHeroObject.transform);
            }
        }

        public float GetWorldSurfaceY(WorldGrid3D grid, int tx, int tz)
        {
            var cell = grid.PeekTile(tx, tz);
            float h = Mathf.Max(0.25f, cell.Height * HeightStep);
            return cell.Ground == GroundType.Water || cell.Ground == GroundType.LavaCrust ? 0.18f : h;
        }

        public void RefreshLiveHeroEquipment(GameSession session)
        {
            if (session == null || _liveHeroObject == null || session.PlayerSquad.Count == 0) return;
            var hero = session.PlayerSquad[0];
            if (_liveHeroIs3D)
            {
                var staleEqCtrl = _liveHeroObject.GetComponent<CharacterVisualEquipmentController>();
                if (staleEqCtrl != null)
                    staleEqCtrl.ClearAllSpawnedAttachments();
                HeroRuntimeSpawnAndLocomotion.SyncModularAvatarEquipment(_liveHeroObject, hero, session.Avatar);
                string activeProfile = !string.IsNullOrEmpty(_liveHeroProfileId)
                    ? _liveHeroProfileId
                    : GameSettingsManager.GetActiveHeroProfileId();
                var wpnCtrl = _liveHeroObject.GetComponent<CharacterWeaponAttachmentController>() ?? _liveHeroObject.AddComponent<CharacterWeaponAttachmentController>();
                wpnCtrl.ApplyLoadoutForUnit(hero, activeProfile, session.WeaponEnchants);
            }
            else
            {
                var eqCtrl = _liveHeroObject.GetComponent<CharacterVisualEquipmentController>() ?? _liveHeroObject.AddComponent<CharacterVisualEquipmentController>();
                eqCtrl.ApplyVisualLoadout(hero, session.MedicalBackpack);
            }
        }

        public float SampleLiveSurfaceY(WorldGrid3D grid, float tileX, float tileZ)
        {
            float gridY = TerraNovaLocomotionRules.SampleSmoothSurfaceY(grid, tileX, tileZ);
            if (!Application.isPlaying)
                return gridY;
            Vector3 probePos = TileToWorldPos(tileX, tileZ, gridY);
            return HeroRuntimeSpawnAndLocomotion.SampleGroundY(
                probePos,
                gridY,
                _liveHeroObject != null ? _liveHeroObject.transform : null,
                null,
                maxStepUp: 1.35f);
        }

        public bool NeedsChunkWindowRebuild(TileCoord currentHeroTile)
        {
            if (!_hasRebuiltCenterTile) return true;
            return TerraNovaLocomotionRules.ShouldRebuildChunkWindow(
                _lastRebuiltCenterTile.X,
                _lastRebuiltCenterTile.Z,
                currentHeroTile.X,
                currentHeroTile.Z);
        }

        public void UpdateFreeHeroTransform(
            GameSession session,
            float rawInputX = 0f,
            float rawInputZ = 0f,
            float dt = 0f,
            bool isWalkMode = false,
            bool isSprintMode = false,
            bool isCrouching = false,
            float jumpOffsetY = 0f,
            float strideSpeedMultiplier = 1.0f,
            Vector3? actualWorldVelocityOverride = null)
        {
            if (session == null || session.CurrentMode != GameModeState.FarmAndExplore) return;
            if (session.PlayerSquad.Count > 0)
            {
                ResolveLiveHeroModelAndProfile(session, session.PlayerSquad[0], out string desiredModelPath, out string desiredProfile);
                if (_liveHeroObject != null && (_liveHeroProfileId != desiredProfile || _liveHeroModelPath != desiredModelPath))
                {
                    EnsureOrSwapLiveHeroModel(session, session.ActiveGrid);
                }
            }
            if (_liveHeroObject == null) return;
            float hy = (session.IsInChapter01KharDun && session.Chapter01 != null)
                ? session.Chapter01.SampleFloorY(session.HeroWorldX * TileScale, session.HeroWorldZ * TileScale)
                : SampleLiveSurfaceY(session.ActiveGrid, session.HeroWorldX, session.HeroWorldZ);
            float targetY = _liveHeroIs3D ? hy : (hy + 0.575f);
            if (!_hasLiveHeroSmoothedY || dt <= 0f || Mathf.Abs(targetY - _liveHeroSmoothedY) > 2.0f)
                _liveHeroSmoothedY = targetY;
            else
                _liveHeroSmoothedY = Mathf.MoveTowards(_liveHeroSmoothedY, targetY, 14.0f * dt);
            _hasLiveHeroSmoothedY = true;

            float footOffset = _liveHeroIs3D ? _liveHeroFootOffsetY : 0f;
            float clampedJumpY = Mathf.Max(0f, jumpOffsetY);
            _liveHeroObject.transform.position = TileToWorldPos(session.HeroWorldX, session.HeroWorldZ, _liveHeroSmoothedY + footOffset + clampedJumpY);
            _liveHeroObject.transform.rotation = Quaternion.Euler(0f, session.HeroYawDegrees, 0f);
            PotionLiquidAuraController.BindHero(_liveHeroObject.transform, () =>
                session != null && session.PlayerSquad != null && session.PlayerSquad.Count > 0 ? session.PlayerSquad[0] : null);

            // Velocidade horizontal REAL (em m/s): nunca anima corrida no lugar contra paredes/prédios
            // e mantém paridade 1:1 com Khar-Dûn e Vael-Mora (DriveExplorationAnimation + passada casada).
            Vector3 heroPosNow = _liveHeroObject.transform.position;
            Vector3 measuredVel = Vector3.zero;
            float measuredSpeed = -1f;
            if (_hasLiveHeroPrevPos && dt > 0f)
            {
                Vector3 d = heroPosNow - _liveHeroPrevPos; d.y = 0f;
                float v = d.magnitude / dt;
                if (v < LocomotionTeleportSpeed)
                {
                    measuredSpeed = v;
                    measuredVel = d / dt;
                }
            }
            _liveHeroPrevPos = heroPosNow;
            _hasLiveHeroPrevPos = true;

            Vector3 effectiveVel = actualWorldVelocityOverride.HasValue
                ? new Vector3(actualWorldVelocityOverride.Value.x, 0f, actualWorldVelocityOverride.Value.z)
                : measuredVel;
            float targetSpeed = actualWorldVelocityOverride.HasValue
                ? effectiveVel.magnitude
                : (measuredSpeed < 0f ? 0f : measuredSpeed);
            _liveHeroMeasuredSpeed = Mathf.Lerp(_liveHeroMeasuredSpeed, targetSpeed, dt > 0f ? Mathf.Clamp01(dt * 18f) : 1f);

            if (LiveHeroAnimator != null && dt > 0f)
            {
                if (isCrouching)
                {
                    bool actuallyMoving = _liveHeroMeasuredSpeed > 0.08f;
                    LiveHeroAnimator.UpdateLocomotion(
                        actuallyMoving ? rawInputX : 0f,
                        actuallyMoving ? rawInputZ : 0f,
                        _liveHeroSmoothedY,
                        dt,
                        isWalkMode,
                        isSprintMode: false,
                        isCrouching: true,
                        strideSpeedMultiplier,
                        groundSpeedMetersPerSec: actuallyMoving ? _liveHeroMeasuredSpeed : -1f);
                }
                else
                {
                    float maxRunRef = TerraNovaLocomotionRules.RunSpeedMetersPerSec * Mathf.Max(0.5f, session.HeroMovementSpeedMultiplier);
                    HeroRuntimeSpawnAndLocomotion.DriveExplorationAnimation(
                        LiveHeroAnimator,
                        effectiveVel,
                        _liveHeroSmoothedY,
                        dt,
                        isSprintMode && !isWalkMode,
                        maxRunRef);
                }

                if (Application.isPlaying && _liveHeroIs3D && clampedJumpY <= 0.02f
                    && (LiveHeroAnimator == null || !LiveHeroAnimator.IsMountedPoseActive))
                {
                    _liveHeroFootOffsetY = HeroRuntimeSpawnAndLocomotion.RefineFootOffsetForCurrentPose(
                        _liveHeroObject.transform,
                        LiveHeroAnimator,
                        _liveHeroFootOffsetY,
                        _liveHeroSmoothedY,
                        dt);
                }
            }
        }

        private const float LocomotionTeleportSpeed = 25f;
        private Vector3 _liveHeroPrevPos;
        private bool _hasLiveHeroPrevPos;
        private float _liveHeroMeasuredSpeed;
        /// <summary>Velocidade horizontal real do herói na superfície (m/s), a mesma que casa a passada do clip.</summary>
        public float LiveHeroMeasuredSpeed => _liveHeroMeasuredSpeed;

        public void Rebuild(
            GameSession session,
            TileCoord centerTile,
            TileCoord hoverTile,
            List<TileCoord> moveTiles,
            List<TileCoord> attackTiles,
            List<TileCoord> aoeTiles)
        {
            if (_art == null) return;
            BindSurfaceSession(session);
            _buildingVfxSyncTimer = BuildingVfxSyncIntervalSeconds;
            _lastRebuiltCenterTile = centerTile;
            _hasRebuiltCenterTile = true;
            var grid = session.ActiveCombatOrSurfaceGrid;

            bool isWhitebox = session != null && session.IsWhiteboxSandboxArena;
            _isWhiteboxSandboxMode = isWhitebox;
            if (Camera.main != null && isWhitebox)
            {
                Camera.main.clearFlags = CameraClearFlags.SolidColor;
                Camera.main.backgroundColor = new Color(0.92f, 0.94f, 0.97f);
            }

            bool isChapter01Explore = !isWhitebox
                                      && session != null
                                      && session.IsInChapter01KharDun
                                      && session.CurrentMode == GameModeState.FarmAndExplore;

            if (Camera.main != null && isChapter01Explore)
            {
                bool isCavern = session.Chapter01.CurrentMap == PlanetDiscover.Core.Story.Chapter01MapId.Map2_KharDunCavern;
                Camera.main.clearFlags = CameraClearFlags.SolidColor;
                Camera.main.backgroundColor = isCavern
                    ? new Color(0.02f, 0.03f, 0.06f)
                    : new Color(0.28f, 0.16f, 0.12f);
            }

            if (_chapter01Controller != null)
                _chapter01Controller.SyncWithState(session?.Chapter01, isChapter01Explore);
            if (_treasureChestController != null)
                _treasureChestController.SyncWithSession(session, !isWhitebox && !isChapter01Explore && session != null && session.CurrentMode == GameModeState.FarmAndExplore);

            if (grid != null)
            {
                _activeBiome = grid.Biome;
                _activeWaterPreset = ResolveWaterPresetForBiome(grid.Biome);
                _waterController?.SetColorPreset(_activeWaterPreset);
            }
            RealisticWaterSurfaceLibrary.EnsureCameraWaterFeatures(Camera.main);

            if (!isWhitebox && !isChapter01Explore && Camera.main != null
                && Camera.main.farClipPlane < EndlessHorizonVistaRules.MinFarClipMeters)
            {
                Camera.main.farClipPlane = EndlessHorizonVistaRules.MinFarClipMeters;
            }
            if (!isWhitebox && !isChapter01Explore && grid != null && grid.Biome == PlanetBiome.Glacial)
            {
                ApplyGlacialAtmosphereAndFog();
            }

            if (isWhitebox || isChapter01Explore)
            {
                foreach (var kv in _tileBlocks)
                    kv.Value.SetActive(false);
                foreach (var kv in _baseZonePickColliders)
                    if (kv.Value != null) kv.Value.SetActive(false);
                if (_hangarController != null) _hangarController.SetVisible(false);
                if (_mothershipController != null)
                {
                    if (isChapter01Explore)
                        _mothershipController.PrepareForPlanet(PlanetDiscover.Core.Cosmos.PlanetConquestManager.Chapter01OriginPlanetId);
                    _mothershipController.SetVisible(false);
                }
                if (isWhitebox && _petController != null) _petController.SetVisible(false);
                _horizonVista?.SetVistaVisible(false);
                if (_outerChunkedTerrain?.Root != null) _outerChunkedTerrain.Root.SetActive(false);
                ClearDynamicObjects();
            }
            else
            {
                EnsureExplorationHorizonAndOuterTerrain(session, grid);
                if (grid != null && session != null && session.CurrentMode == GameModeState.FarmAndExplore)
                {
                    UpdateSurfaceHabitatFeedback(session, grid, dt: 0f, snapFog: true);
                }
                var needed = new HashSet<TileCoord>();
                for (int dz = -ViewRadius; dz <= ViewRadius; dz++)
                {
                    for (int dx = -ViewRadius; dx <= ViewRadius; dx++)
                    {
                        var coord = new TileCoord(centerTile.X + dx, centerTile.Z + dz);
                        needed.Add(coord);
                        UpdateOrCreateTileBlock(grid, coord);
                    }
                }

                foreach (var kv in _tileBlocks)
                {
                    kv.Value.SetActive(needed.Contains(kv.Key));
                }

                string effectivePlanetId = (session != null && session.IsInChapter01KharDun)
                    ? PlanetDiscover.Core.Cosmos.PlanetConquestManager.Chapter01OriginPlanetId
                    : session?.ActivePlanet?.PlanetId;
                _mothershipController?.PrepareForPlanet(effectivePlanetId);
                ClearDynamicObjects();
                var drawnStructures = new HashSet<TileCoord>();

                for (int dz = -ViewRadius; dz <= ViewRadius; dz++)
                {
                    for (int dx = -ViewRadius; dx <= ViewRadius; dx++)
                    {
                        var coord = new TileCoord(centerTile.X + dx, centerTile.Z + dz);
                        var cell = grid.PeekTile(coord.X, coord.Z);
                        float surfY = GetWorldSurfaceY(grid, coord.X, coord.Z);

                        if (cell.Crop != null && cell.Crop.HasSeed)
                        {
                            var tex = _art.GetCropTexture(cell.Crop.CropId, cell.Crop.VisualStage);
                            string cropFallbackPath = ResolveCropFallbackModelPath(cell.Crop.VisualStage);
                            SpawnModelOrBillboard($"Crop_{coord.X}_{coord.Z}", $"Models/crop_{cell.Crop.CropId}_{cell.Crop.VisualStage}", tex, TileToWorldPos(coord.X, coord.Z, surfY), 0.95f, cropFallbackPath);
                        }
                        else if (cell.ResourceNode != ResourceNodeType.None && cell.ResourceUses > 0)
                        {
                            var tex = _art.GetStructureOrResourceTexture(cell.ResourceNode.ToString());
                            ResolveResourceModelPaths(cell.ResourceNode, grid.Biome, out string resModelPath, out string resFallbackPath);
                            SpawnModelOrBillboard($"Res_{coord.X}_{coord.Z}", resModelPath, tex, TileToWorldPos(coord.X, coord.Z, surfY), 1.05f, resFallbackPath);
                        }
                        else if (cell.Structure != null)
                        {
                            var origin = new TileCoord(cell.Structure.OriginX, cell.Structure.OriginZ);
                            if (drawnStructures.Add(origin))
                            {
                                SpawnGridStructure(session, grid, cell.Structure, origin);
                            }
                        }
                    }
                }

                bool isColonySurface = session.CurrentMode != GameModeState.PvPArena
                                    && !session.IsInChapter01KharDun
                                    && session.ActivePlanet != null
                                    && !string.Equals(session.ActivePlanet.PlanetId, PlanetDiscover.Core.Cosmos.PlanetConquestManager.Chapter01OriginPlanetId, StringComparison.OrdinalIgnoreCase);

                if (isColonySurface)
                {
                    bool needOuterPickColliders = session.CurrentMode == GameModeState.FarmAndExplore;
                    var zone = BaseBuildZone.Expanded;
                    for (int z = zone.MinZ; z <= zone.MaxZ; z++)
                    {
                        for (int x = zone.MinX; x <= zone.MaxX; x++)
                        {
                            var coord = new TileCoord(x, z);
                            bool inView = needed.Contains(coord);
                            if (inView)
                            {
                                if (_baseZonePickColliders.TryGetValue(coord, out var existingPick) && existingPick != null)
                                    existingPick.SetActive(false);
                                continue;
                            }

                            if (needOuterPickColliders)
                                UpdateOrCreateBaseZonePickCollider(grid, coord);
                            else if (_baseZonePickColliders.TryGetValue(coord, out var existingPick) && existingPick != null)
                                existingPick.SetActive(false);

                            var cell = grid.PeekTile(x, z);
                            var st = cell.Structure;
                            if (st != null && st.Kind == StructureKind.Anchor && BaseBuildingCatalog.TryGet(st.BuildingId, out _))
                            {
                                var origin = new TileCoord(st.OriginX, st.OriginZ);
                                if (drawnStructures.Add(origin))
                                    SpawnGridStructure(session, grid, st, origin);
                            }
                        }
                    }
                }
                else
                {
                    foreach (var kv in _baseZonePickColliders)
                        if (kv.Value != null) kv.Value.SetActive(false);
                }

                bool isColonizedPlanet = session.ActivePlanet != null
                    && (PlanetDiscover.Core.Cosmos.TerraNovaOrbitalEntryRules.IsTerraNovaPlanetId(session.ActivePlanet.PlanetId)
                        || session.ActivePlanet.IsColonized
                        || (session.PlanetConquest != null && session.PlanetConquest.IsPlanetConquered(session.ActivePlanet.PlanetId)));
                if (isColonySurface && isColonizedPlanet && session.Livestock?.Animals != null && session.Livestock.Animals.Count > 0)
                {
                    for (int i = 0; i < session.Livestock.Animals.Count; i++)
                    {
                        var animal = session.Livestock.Animals[i];
                        int ax = -11 + (i % 3);
                        int az = -6 - (i / 3);
                        if (Mathf.Abs(ax - centerTile.X) <= ViewRadius && Mathf.Abs(az - centerTile.Z) <= ViewRadius)
                        {
                            float ay = GetWorldSurfaceY(grid, ax, az);
                            var tex = _art.GetAnimalTexture(animal.Species);
                            string animalFallback = ResolveLivestockFallbackModelPath(animal.Species);
                            SpawnModelOrBillboard($"Animal_{animal.Name}", $"Models/animal_{animal.Species}", tex, TileToWorldPos(ax, az, ay), 0.95f, animalFallback);
                        }
                    }
                }

                if (isColonySurface)
                {
                    if (_hangarController != null)
                        _hangarController.UpdateLive(session, this, 0f);
                    if (_mothershipController != null)
                        _mothershipController.UpdateLive(session, this, 0f);
                }
                else
                {
                    if (_hangarController != null) _hangarController.SetVisible(false);
                    if (_mothershipController != null) _mothershipController.SetVisible(false);
                }
                if (_petController != null) _petController.SetVisible(true);
            }

            _combatUnitAnimators.Clear();
            _arenaMonsterAnimators.Clear();
            _combatUnitPositions.Clear();
            _arenaCombatantObjects.Clear();
            _arenaDeathFluidTriggered.Clear();
            _arenaDeathAnimTriggered.Clear();
            // Nova arena / fim de luta: descarta dano e números segurados (sem herança para a próxima luta)
            ArenaHpDisplay.Clear();
            _arenaDeferredPopups.Clear();
            _arenaDeferredActions.Clear();
            _arenaHeldDeaths.Clear();
            _arenaImpactDeferFrame.Clear();
            _arenaImpactReleaseAt.Clear();
            _arenaLastAutoAttackAt.Clear();
            _arenaComboStep.Clear();

            if (session.CurrentMode == GameModeState.FreeRoamArenaCombat && session.ArenaCombat != null)
            {
                if (_liveHeroObject != null)
                {
                    SafeDestroy(_liveHeroObject);
                    _liveHeroObject = null;
                    _liveHeroUnitId = null;
                    _hasLiveHeroSmoothedY = false;
                    LiveHeroAnimator = null;
                }

                // Desenha o Cenário Branco (se modo Whitebox), fronteira e relevo 3D (Colinas em Cubo / Platôs / Rampas / Água)
                if (isWhitebox)
                    BuildWhiteboxFloorAndGrid(session.ArenaCombat);
                BuildClosedArenaBoundaryRing(grid, session.ArenaCombat);

                GameSettingsManager.EnsureLoaded();
                SyncArenaEnemiesToActivePlanetNativeMonsters(session, isWhitebox);
                int arenaArmedMobIdx = 0;
                foreach (var c in session.ArenaCombat.Combatants)
                {
                    if (!c.IsAlive) continue;
                    float floatHover = c.HasStatus(StatusEffectType.Float) ? 1.0f : 0f;
                    float cy = ComputeArenaWorldY(grid, c.PositionX, c.PositionZ, c.ElevationY + floatHover);
                    Vector3 worldPos = TileToWorldPos(c.PositionX, c.PositionZ, cy);

                    string resPath = ResolveFreeRoamArenaModelPath(c, session.ArenaLeaderUnitId, session);
                    var mobProf = !c.IsPlayerTeam ? MonsterBattleCatalog.Get(c.MonsterProfileId) : null;
                    float visualScale = mobProf != null ? mobProf.VisualScale : (c.HasTailSpikeFlail ? 1.55f : 1.15f);
                    var tex = _art.GetUnitTexture(c.IsPlayerTeam, c.IsRangedArchetype ? JobType.BioMage : JobType.Vanguard, c.IsPlayerTeam ? null : "void_beetle");
                    var go = SpawnModelOrBillboard($"Arena_{c.UnitId}", resPath, tex, worldPos, visualScale, applyScaleTo3D: !c.IsPlayerTeam);
                    GroundCombatantModelToSurface(go, worldPos.y, isMonster: !c.IsPlayerTeam);
                    go.transform.rotation = Quaternion.Euler(0f, c.FacingYawDeg, 0f);
                    AttachArenaClickCollider(go, c.UnitId, c.IsPlayerTeam);
                    _arenaCombatantObjects[c.UnitId] = go;
                    _combatUnitPositions[c.UnitId] = go.transform.position;

                    if (c.IsPlayerTeam && go.name.StartsWith("Blender_", StringComparison.Ordinal))
                    {
                        string arenaProfileId = ResolveFreeRoamArenaProfileId(c, session.ArenaLeaderUnitId);
                        var matchedUnit = FindSquadUnitById(session, c.UnitId, c.UnitId == session.ArenaLeaderUnitId);
                        string arenaGenderIdle = ResolveGenderIdleClipForSurfaceUnit(matchedUnit, session.Avatar, arenaProfileId, resPath, c.UnitId == session.ArenaLeaderUnitId);
                        var anim = go.GetComponent<HeroAnimationController>() ?? go.AddComponent<HeroAnimationController>();
                        anim.ApplyProfile(arenaProfileId, combatStance: true, preferredIdleClipOverride: arenaGenderIdle);
                        _combatUnitAnimators[c.UnitId] = anim;
                        if (go.GetComponent<ZeroGDreadlockPhysics>() == null)
                            go.AddComponent<ZeroGDreadlockPhysics>();

                        HeroRuntimeSpawnAndLocomotion.SyncModularAvatarEquipment(go, matchedUnit, session.Avatar);
                        var wpnCtrl = go.GetComponent<CharacterWeaponAttachmentController>() ?? go.AddComponent<CharacterWeaponAttachmentController>();
                        wpnCtrl.ApplyLoadoutForUnit(matchedUnit, arenaProfileId, session.WeaponEnchants);
                    }
                    else if (!c.IsPlayerTeam)
                    {
                        MonsterAnimationController.EnforceAlwaysVisible(go);
                        if (go.name.StartsWith("Blender_", StringComparison.Ordinal))
                        {
                            var mobAnim = go.GetComponent<MonsterAnimationController>() ?? go.AddComponent<MonsterAnimationController>();
                            mobAnim.Initialize(System.IO.Path.GetFileName(resPath));
                            _arenaMonsterAnimators[c.UnitId] = mobAnim;
                        }
                        // Sem rig/clips (Planta Carnívora, Serpe-Cristal...): marcha procedural — saltos plantados no chão
                        // ou voo que nunca encosta — em vez de deslizar rígido pela arena.
                        // Com rig do Blender (round 3) a marcha continua procedural por cima dos clips (planta salta plantada,
                        // serpe nunca encosta no chão), mexendo no nó do esqueleto.
                        bool flyer = mobProf != null && (mobProf.StartsFloatingPermanent || mobProf.Archetype == MonsterArchetypeKind.AerialWyvern);
                        if (ProceduralRiglessGait.WantsGait(go, flyer))
                            ProceduralRiglessGait.Attach(go, flyer ? ProceduralRiglessGait.Mode.Hover : ProceduralRiglessGait.Mode.Hop);
                        string arenaSpecies = ResolveArenaMonsterWeaponSpeciesId(resPath, c.MonsterProfileId);
                        if (MonsterWeaponCatalog.IsHumanoidCompatible(arenaSpecies))
                            MonsterWeaponRig.AttachIfArmed(go, arenaSpecies, Math.Max(1, c.Level), arenaArmedMobIdx++);
                    }
                }
                EnsureArenaTargetSelectionRing();
                UpdateArenaTargetSelectionRing(session, 0f);
            }
            else if (session.CurrentMode == GameModeState.TacticalCombat || session.CurrentMode == GameModeState.PvPArena)
            {
                if (_liveHeroObject != null)
                {
                    SafeDestroy(_liveHeroObject);
                    _liveHeroObject = null;
                    _liveHeroUnitId = null;
                    _hasLiveHeroSmoothedY = false;
                    LiveHeroAnimator = null;
                }
                GameSettingsManager.EnsureLoaded();
                bool heroIsFemale = GameSettingsManager.HeroGender == HeroProtagonistGender.Female;
                string mainHeroId = session.PlayerSquad.Count > 0 ? session.PlayerSquad[0].UnitId : null;
                foreach (var unit in session.Combat.Units)
                {
                    if (!unit.IsAlive) continue;
                    float uy = GetWorldSurfaceY(grid, unit.Position.X, unit.Position.Z);
                    Vector3 unitWorldPos = TileToWorldPos(unit.Position.X, unit.Position.Z, uy);
                    var tex = _art.GetUnitTexture(unit.IsPlayerTeam, unit.ActiveJob, unit.MonsterSpeciesId);
                    bool isProtagUnit = PlanetDiscover.Core.Story.PartyLeaderSwitchRules.IsProtagonistUnit(unit)
                        || (!CharacterActionProfileCatalog.HasDistinctNonAvatarIdentity(unit) && unit.UnitId == mainHeroId);
                    CharacterActionProfileCatalog.ResolveStageModelAndProfileForUnit(
                        unit,
                        session.Avatar,
                        isMainHero: isProtagUnit,
                        isFemaleHero: heroIsFemale,
                        out string resolvedStageModel,
                        out string profileId);
                    var motionProfile = CharacterActionProfileCatalog.GetProfile(profileId);

                    string resPath = $"Models/unit_{unit.UnitId}";
                    if (!unit.IsPlayerTeam && !string.IsNullOrEmpty(unit.MonsterSpeciesId))
                    {
                        var mobProfile = MonsterBattleCatalog.Get(unit.MonsterSpeciesId);
                        if (mobProfile != null && !string.IsNullOrEmpty(mobProfile.ModelResourcePath))
                            resPath = mobProfile.ModelResourcePath;
                    }
                    if (unit.IsPlayerTeam && Resources.Load<GameObject>(resPath) == null)
                    {
                        if (!string.IsNullOrEmpty(resolvedStageModel) && Resources.Load<GameObject>(resolvedStageModel) != null)
                        {
                            resPath = resolvedStageModel;
                        }
                        else if (motionProfile != null && !string.IsNullOrEmpty(motionProfile.ModelResourcePath) &&
                            Resources.Load<GameObject>(motionProfile.ModelResourcePath) != null)
                        {
                            resPath = motionProfile.ModelResourcePath;
                        }
                        else
                        {
                            resPath = unit.UnitId == mainHeroId
                                ? GameSettingsManager.GetHeroModelResourcePath()
                                : "Models/Characters/Hero_Male_Base";
                        }
                    }

                    var go = SpawnModelOrBillboard($"Unit_{unit.UnitId}", resPath, tex, unitWorldPos, 1.15f, applyScaleTo3D: !unit.IsPlayerTeam);
                    _combatUnitPositions[unit.UnitId] = unitWorldPos;

                    if (unit.IsPlayerTeam)
                    {
                        AttachClickCollider(go, unit.UnitId);

                        if (go.name.StartsWith("Blender_", StringComparison.Ordinal))
                        {
                            var staleEqCtrl = go.GetComponent<CharacterVisualEquipmentController>();
                            if (staleEqCtrl != null)
                                staleEqCtrl.ClearAllSpawnedAttachments();
                            HeroRuntimeSpawnAndLocomotion.SyncModularAvatarEquipment(go, unit, session.Avatar);
                            var unitAnim = go.GetComponent<HeroAnimationController>() ?? go.AddComponent<HeroAnimationController>();
                            string unitGenderIdle = ResolveGenderIdleClipForSurfaceUnit(unit, session.Avatar, profileId, resPath, unit.UnitId == mainHeroId);
                            unitAnim.ApplyProfile(profileId, combatStance: true, preferredIdleClipOverride: unitGenderIdle);
                            _combatUnitAnimators[unit.UnitId] = unitAnim;

                            if (go.GetComponent<ZeroGDreadlockPhysics>() == null)
                                go.AddComponent<ZeroGDreadlockPhysics>();

                            var wpnCtrl = go.GetComponent<CharacterWeaponAttachmentController>() ?? go.AddComponent<CharacterWeaponAttachmentController>();
                            wpnCtrl.ApplyLoadoutForUnit(unit, profileId, session.WeaponEnchants);
                        }
                        else
                        {
                            var eqCtrl = go.GetComponent<CharacterVisualEquipmentController>() ?? go.AddComponent<CharacterVisualEquipmentController>();
                            eqCtrl.ApplyVisualLoadout(unit, unit.UnitId == mainHeroId ? session.MedicalBackpack : null);
                        }
                    }
                    AttachUnitBars(go.transform, unit);
                    var vfxCtrl = go.GetComponent<AetherStatusVfx3DController>() ?? go.AddComponent<AetherStatusVfx3DController>();
                    vfxCtrl.BindUnit(unit);
                }
            }
            else if (session.PlayerSquad.Count > 0)
            {
                EnsureOrSwapLiveHeroModel(session, grid);
            }

            // Pets (24h no Mapa Mundo seguindo o herói; ocultos em combate/PvP)
            if (_petController != null)
                _petController.UpdateLive(session, this, 0f);

            // Cursor quadrado amarelo fica OCULTO na exploração MMORPG (aparece apenas se houver tiles táticos ativos!)
            bool showTacticalGridCursor = (moveTiles != null && moveTiles.Count > 0)
                                       || (attackTiles != null && attackTiles.Count > 0)
                                       || (aoeTiles != null && aoeTiles.Count > 0);
            RebuildHighlights(grid, hoverTile, moveTiles, attackTiles, aoeTiles, showTacticalGridCursor);

            // Mundo autoral da base de Terra Nova (terreno texturizado + cenário): substitui visualmente os blocos de tile,
            // mantendo os colisores dos tiles para clique/hover.
            UpdateTerraNovaBaseWorld(session, grid, isWhitebox || isChapter01Explore);

            if (Application.isPlaying && !isWhitebox && !isChapter01Explore)
            {
                InteractableVisualGuard.VerifyRuntimeScene(gameObject.scene, "PlanetSurfaceRenderer.TerraNova");
            }
        }

        private TerraNovaBaseWorldController _terraNovaBaseWorld;

        private void UpdateTerraNovaBaseWorld(GameSession session, WorldGrid3D grid, bool hiddenMode)
        {
            bool want = !hiddenMode && grid != null && session != null && session.ActivePlanet != null
                        && session.CurrentMode != GameModeState.PvPArena
                        && PlanetDiscover.Core.Cosmos.TerraNovaOrbitalEntryRules.IsTerraNovaPlanetId(session.ActivePlanet.PlanetId);
            if (!want && _terraNovaBaseWorld == null) return;
            if (_terraNovaBaseWorld == null)
            {
                _terraNovaBaseWorld = gameObject.AddComponent<TerraNovaBaseWorldController>();
            }
            bool shown = _terraNovaBaseWorld.Sync(want, _worldRoot);
            if (!shown) return;
            _terraNovaBaseWorld.SyncOccupiedTiles(grid);
            foreach (var kv in _tileBlocks)
            {
                if (kv.Value == null) continue;
                var mr = kv.Value.GetComponent<MeshRenderer>();
                if (mr != null) mr.enabled = false;
            }
        }

        private static RealisticWaterPreset ResolveWaterPresetForBiome(PlanetBiome biome)
        {
            return biome == PlanetBiome.Glacial
                ? RealisticWaterPreset.CrystallineAetherCyan
                : RealisticWaterSurfaceLibrary.PresetForBiome(biome);
        }

        private static void ApplyGlacialAtmosphereAndFog()
        {
            if (Camera.main != null && Camera.main.clearFlags == CameraClearFlags.SolidColor)
                Camera.main.backgroundColor = GlacialSkyBgColor;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = GlacialFogBaseColor;
            RenderSettings.fogDensity = GlacialFogBaseDensity;
            RenderSettings.ambientSkyColor = GlacialAmbientSkyColor;
            RenderSettings.ambientEquatorColor = GlacialAmbientEquatorColor;
            RenderSettings.ambientGroundColor = GlacialAmbientGroundColor;
        }

        private static EndlessHorizonBiome ResolveHorizonBiome(PlanetBiome biome)
        {
            switch (biome)
            {
                case PlanetBiome.Oceanic: return EndlessHorizonBiome.Phase9_MarDeNevoaIonicHorizon;
                case PlanetBiome.Volcanic: return EndlessHorizonBiome.Phase3_FerrumIXVolcanicHorizon;
                case PlanetBiome.Crystalline: return EndlessHorizonBiome.Phase5_MiragemMirrorHorizon;
                case PlanetBiome.Arid: return EndlessHorizonBiome.Phase1_KharDunSteppe;
                case PlanetBiome.Glacial: return EndlessHorizonBiome.DreamWorld_AstralHorizon;
                default: return EndlessHorizonBiome.Phase2_VaelMoraEmeraldValley;
            }
        }

        private void EnsureExplorationHorizonAndOuterTerrain(GameSession session, WorldGrid3D grid)
        {
            if (grid == null || _worldRoot == null) return;

            EndlessHorizonBiome desiredBiome = ResolveHorizonBiome(grid.Biome);
            if (_horizonVista == null || !_hasHorizonVista || _horizonVistaBiome != desiredBiome)
            {
                if (_horizonVista != null) SafeDestroy(_horizonVista.gameObject);
                _horizonVista = EndlessHorizonVistaController.Attach(_worldRoot, desiredBiome, Vector3.zero, applySkybox: true, addSkyFillLight: true);
                _horizonVistaBiome = desiredBiome;
                _hasHorizonVista = true;
            }
            else
            {
                _horizonVista.SetVistaVisible(true);
            }

            bool isTerraNovaBase = session?.ActivePlanet != null
                                && session.CurrentMode != GameModeState.PvPArena
                                && PlanetDiscover.Core.Cosmos.TerraNovaOrbitalEntryRules.IsTerraNovaPlanetId(session.ActivePlanet.PlanetId);
            string planetId = session?.ActivePlanet?.PlanetId ?? $"seed_{grid.Seed}";
            string outerKey = $"{planetId}:{grid.Seed}:{(int)grid.Biome}:{(isTerraNovaBase ? "tnb" : "col")}";

            if (_outerChunkedTerrain?.Root == null || !string.Equals(_outerTerrainPlanetKey, outerKey, StringComparison.Ordinal))
            {
                if (_outerChunkedTerrain?.Root != null)
                    SafeDestroy(_outerChunkedTerrain.Root);

                _outerTerrainPlanetKey = outerKey;
                int seed = grid.Seed;
                PlanetBiome biome = grid.Biome;
                float worldSpanMeters = PlanetSurfaceGenerator.OpenWorldHalfTiles * 2f * TileScale; // 998.4m x 998.4m (~1000m) aligned to TileScale=1.60f

                string albedoTex = biome == PlanetBiome.Arid ? "Textures/PBR/ground_sand"
                                 : biome == PlanetBiome.Volcanic ? "Textures/PBR/mat_basalt_ore"
                                 : biome == PlanetBiome.Crystalline ? "Textures/PBR/ground_crystal"
                                 : biome == PlanetBiome.Glacial ? "Textures/PBR/ground_snow"
                                 : "Textures/PBR/ground_grass";
                string normalTex = albedoTex + "_normal";

                _outerChunkedTerrain = OpenWorldTerrainMeshBuilder.BuildChunkedTerrain(
                    parent: _worldRoot,
                    namePrefix: $"OuterPlanet_{planetId}",
                    sizeMeters: worldSpanMeters,
                    sampleVisualY: (wx, wz) => SampleOuterWorldTerrainY(wx, wz, seed, biome, isTerraNovaBase),
                    sampleVertexColor: (wx, wz) => SampleOuterWorldVertexColor(wx, wz, seed, biome),
                    uvMetersPerTile: 16f,
                    albedoTexPath: albedoTex,
                    normalTexPath: normalTex,
                    metallic: biome == PlanetBiome.Crystalline ? 0.14f : (biome == PlanetBiome.Glacial ? 0.10f : 0.04f),
                    smoothness: biome == PlanetBiome.Crystalline ? 0.54f : (biome == PlanetBiome.Glacial ? 0.58f : 0.24f),
                    tint: biome == PlanetBiome.Glacial ? new Color(0.88f, 0.95f, 1.00f, 1f) : Color.white,
                    skipChunkPredicate: null,
                    chunksPerSide: 8,
                    quadsPerChunk: 24,
                    addMeshColliders: false,
                    originOffsetX: 0f,
                    originOffsetZ: 0f);
            }
            else if (!_outerChunkedTerrain.Root.activeSelf)
            {
                _outerChunkedTerrain.Root.SetActive(true);
            }
        }

        private static float SampleOuterWorldTerrainY(float wx, float wz, int seed, PlanetBiome biome, bool isTerraNovaBase)
        {
            int tx = Mathf.RoundToInt(wx / TileScale);
            int tz = Mathf.RoundToInt(wz / TileScale);
            var cell = PlanetSurfaceGenerator.GenerateCell(tx, tz, seed, biome);
            float tileTopY = (cell.Ground == GroundType.Water || cell.Ground == GroundType.LavaCrust)
                ? 0.02f
                : Mathf.Max(0.25f, cell.Height * HeightStep) - 0.18f;

            // Suaviza o relevo macro para a paisagem distante fluir naturalmente até o horizonte sem escadas
            float macroHill = (PlanetSurfaceGenerator.Fbm2D(wx * 0.012f, wz * 0.012f, seed + 307) - 0.5f) * 2.4f;
            float distEdge = Mathf.Max(Mathf.Abs(wx), Mathf.Abs(wz));

            if (isTerraNovaBase)
            {
                // Mantém tnb_world.json intacto: mergulha suavemente o terreno externo sob a borda ±61..68m da base autoral
                if (distEdge < 61f)
                    return -1.8f;
                float t = Mathf.Clamp01((distEdge - 61f) / 14f);
                float smooth = t * t * (3f - 2f * t);
                float targetY = tileTopY + macroHill * Mathf.Clamp01((distEdge - 72f) / 90f);
                return Mathf.Lerp(-1.8f, targetY, smooth);
            }

            // Nas demais colônias, fica -0.18m abaixo dos blocos ativos para evitar Z-fighting e cobre todo o horizonte ~1000x1000m
            return tileTopY + macroHill * Mathf.Clamp01((distEdge - 28f) / 80f);
        }

        private static Color SampleOuterWorldVertexColor(float wx, float wz, int seed, PlanetBiome biome)
        {
            int tx = Mathf.RoundToInt(wx / TileScale);
            int tz = Mathf.RoundToInt(wz / TileScale);
            var cell = PlanetSurfaceGenerator.GenerateCell(tx, tz, seed, biome);
            var habitat = PlanetSurfaceGenerator.ClassifySurfaceHabitat(tx, tz, seed, biome);

            if (cell.Ground == GroundType.Water)
                return biome == PlanetBiome.Glacial
                    ? new Color(0.24f, 0.62f, 0.84f, 1f)
                    : new Color(0.16f, 0.42f, 0.62f, 1f);
            if (cell.Ground == GroundType.LavaCrust)
                return new Color(0.84f, 0.28f, 0.12f, 1f);

            switch (habitat)
            {
                case PlanetarySurfaceHabitatKind.CrystalVeinRidge:
                    return biome == PlanetBiome.Glacial
                        ? new Color(0.62f, 0.92f, 1.00f, 1f)
                        : new Color(0.56f, 0.84f, 1.00f, 1f);
                case PlanetarySurfaceHabitatKind.AncientAnuRuins:
                    return biome == PlanetBiome.Glacial
                        ? new Color(0.76f, 0.84f, 0.94f, 1f)
                        : new Color(0.88f, 0.78f, 0.60f, 1f);
                case PlanetarySurfaceHabitatKind.ApexPredatorBasin:
                    return biome == PlanetBiome.Volcanic
                        ? new Color(0.58f, 0.30f, 0.24f, 1f)
                        : biome == PlanetBiome.Glacial
                            ? new Color(0.42f, 0.58f, 0.78f, 1f)
                            : new Color(0.76f, 0.58f, 0.46f, 1f);
                case PlanetarySurfaceHabitatKind.GeothermalOrTidalBasin:
                    return biome == PlanetBiome.Oceanic
                        ? new Color(0.46f, 0.78f, 0.76f, 1f)
                        : biome == PlanetBiome.Glacial
                            ? new Color(0.44f, 0.82f, 0.92f, 1f)
                            : new Color(0.60f, 0.52f, 0.46f, 1f);
                case PlanetarySurfaceHabitatKind.HorizonOverlook:
                    return biome == PlanetBiome.Glacial
                        ? new Color(0.90f, 0.96f, 1.00f, 1f)
                        : new Color(0.94f, 0.90f, 0.84f, 1f);
                default:
                    return biome == PlanetBiome.Glacial
                        ? new Color(0.88f, 0.95f, 1.00f, 1f)
                        : Color.white;
            }
        }

        private static string ResolveCropFallbackModelPath(int visualStage)
        {
            if (visualStage < 0) return "Models/EnvironmentKit/Phase1/kd_grass_dry_tuft";
            if (visualStage == 0) return "Models/EnvironmentKit/Phase2/vm_moss_carpet";
            if (visualStage == 1) return "Models/EnvironmentKit/Phase2/vm_fern_clump";
            if (visualStage == 2) return "Models/EnvironmentKit/Phase2/vm_lupine_bush";
            return "Models/EnvironmentKit/Phase2/vm_flower_glass_lily";
        }

        private static void ResolveResourceModelPaths(ResourceNodeType node, PlanetBiome biome, out string primary, out string fallback)
        {
            switch (node)
            {
                case ResourceNodeType.OreVein:
                    if (biome == PlanetBiome.Glacial)
                    {
                        primary = "Models/EnvironmentKit/Phase8/ice_crystal_spire_cluster";
                        fallback = TnOreCrystalNodePath;
                    }
                    else
                    {
                        primary = TnOreCrystalNodePath;
                        fallback = "Models/Props/CrystalCluster";
                    }
                    break;
                case ResourceNodeType.CrystalCluster:
                    if (biome == PlanetBiome.Glacial)
                    {
                        primary = "Models/EnvironmentKit/Phase8/ice_crystal_spire_cluster";
                        fallback = "Models/Props/CrystalCluster";
                    }
                    else
                    {
                        primary = "Models/Props/CrystalCluster";
                        fallback = TnOreCrystalNodePath;
                    }
                    break;
                case ResourceNodeType.WildHerb:
                    if (biome == PlanetBiome.Arid)
                    {
                        primary = "Models/EnvironmentKit/Phase1/kd_flower_gazania";
                        fallback = "Models/EnvironmentKit/Phase1/kd_grass_dry_tuft";
                    }
                    else if (biome == PlanetBiome.Volcanic)
                    {
                        primary = "Models/EnvironmentKit/Phase3/fx_plant_ash_fern";
                        fallback = "Models/EnvironmentKit/Phase1/kd_flower_ember_lotus";
                    }
                    else if (biome == PlanetBiome.Crystalline)
                    {
                        primary = "Models/EnvironmentKit/Phase5/mv_flower_quartz_sun";
                        fallback = "Models/EnvironmentKit/Phase5/mv_grass_crystal_dune";
                    }
                    else if (biome == PlanetBiome.Glacial)
                    {
                        primary = "Models/EnvironmentKit/Phase8/eg_flower_starlight_lotus";
                        fallback = "Models/EnvironmentKit/Phase5/mv_grass_crystal_dune";
                    }
                    else
                    {
                        primary = "Models/EnvironmentKit/Phase2/vm_fern_clump";
                        fallback = "Models/Stage01Props/prop_flower_alien_01";
                    }
                    break;
                case ResourceNodeType.FallenMeteor:
                    if (biome == PlanetBiome.Glacial)
                    {
                        primary = "Models/EnvironmentKit/Phase8/ice_crystal_spire_cluster";
                        fallback = "Models/Stage01Props/prop_basalt_boulder";
                    }
                    else
                    {
                        primary = "Models/EnvironmentKit/Phase3/fx_rock_slag_cluster";
                        fallback = "Models/Stage01Props/prop_basalt_boulder";
                    }
                    break;
                default:
                    primary = $"Models/{node}";
                    fallback = TnBoulderClusterPath;
                    break;
            }
        }

        private static string ResolveStructureModelPath(string buildingId, PlanetBiome biome, int tx, int tz, out string fallback)
        {
            fallback = null;
            if (string.Equals(buildingId, "rock_pillar", StringComparison.OrdinalIgnoreCase))
            {
                int variant = Mathf.Abs(tx * 17 + tz * 31) % 3;
                fallback = TnBoulderClusterPath;
                if (biome == PlanetBiome.Glacial)
                {
                    if (variant == 1) return "Models/EnvironmentKit/Phase8/ice_aurora_obelisk_beacon";
                    if (variant == 2) return TnBoulderClusterPath;
                    return "Models/EnvironmentKit/Phase8/ice_crystal_spire_cluster";
                }
                if (variant == 1) return "Models/Stage01Props/prop_basalt_boulder";
                if (variant == 2) return "Models/EnvironmentKit/Phase1/kd_boulder_namaq_02";
                return TnBoulderClusterPath;
            }
            if (string.Equals(buildingId, "tree", StringComparison.OrdinalIgnoreCase))
            {
                int variant = Mathf.Abs(tx * 13 + tz * 29) % 4;
                fallback = "Models/Props/tree";
                switch (biome)
                {
                    case PlanetBiome.Oceanic:
                        if (variant == 0) return "Models/EnvironmentKit/Phase2/vm_island_tree_01";
                        if (variant == 1) return "Models/EnvironmentKit/Phase2/vm_willow_tree";
                        if (variant == 2) return "Models/EnvironmentKit/Phase2/vm_banyan_tree";
                        return "Models/Props/tree";
                    case PlanetBiome.Crystalline:
                        if (variant == 0 || variant == 1) return "Models/EnvironmentKit/Phase2/vm_tree_willow_glass";
                        return "Models/EnvironmentKit/Phase5/mv_tree_glass_palm";
                    case PlanetBiome.Glacial:
                        fallback = "Models/EnvironmentKit/Phase8/ice_crystal_spire_cluster";
                        if (variant == 0 || variant == 1) return "Models/EnvironmentKit/Phase8/ice_crystal_spire_cluster";
                        if (variant == 2) return "Models/EnvironmentKit/Phase8/ice_aurora_obelisk_beacon";
                        return "Models/EnvironmentKit/Phase5/mv_tree_glass_palm";
                    case PlanetBiome.Volcanic:
                    case PlanetBiome.Arid:
                        return variant % 2 == 0
                            ? "Models/EnvironmentKit/Phase1/kd_old_gnarled_tree"
                            : "Models/EnvironmentKit/Phase1/kd_dead_tree_trunk";
                    default:
                        if (variant == 1) return "Models/Stage01Props/prop_tree_lush_01";
                        if (variant == 2) return "Models/Stage01Props/prop_tree_lush_02";
                        if (variant == 3) return "Models/EnvironmentKit/Phase2/vm_jacaranda_tree";
                        return "Models/Props/tree";
                }
            }
            return $"Models/{buildingId}";
        }

        private static string ResolveLivestockFallbackModelPath(AnimalSpecies species)
        {
            switch (species)
            {
                case AnimalSpecies.Moowarp: return "Models/Pets/pet_t1_tatu_ferrugem";
                case AnimalSpecies.CrystalHen: return "Models/Pets/pet_t1_coruja_polen";
                default: return "Models/Pets/pet_t1_lebre_sucata";
            }
        }

        private void UpdateSurfaceHabitatFeedback(GameSession session, WorldGrid3D grid, float dt, bool snapFog)
        {
            if (session == null || grid == null) return;

            if (_hasTargetSurfaceFog && dt > 0f && RenderSettings.fog)
            {
                float k = 1f - Mathf.Exp(-SurfaceFogLerpSpeed * dt);
                RenderSettings.fogColor = Color.Lerp(RenderSettings.fogColor, _targetSurfaceFogColor, k);
                RenderSettings.fogDensity = Mathf.Lerp(RenderSettings.fogDensity, _targetSurfaceFogDensity, k);
            }

            if (!snapFog && dt > 0f)
            {
                _surfaceHabitatPollTimer -= dt;
                if (_surfaceHabitatPollTimer > 0f) return;
            }
            _surfaceHabitatPollTimer = SurfaceHabitatPollIntervalSeconds;

            string planetKey = session.ActivePlanet != null && !string.IsNullOrEmpty(session.ActivePlanet.PlanetId)
                ? session.ActivePlanet.PlanetId
                : $"seed_{grid.Seed}";
            if (!string.Equals(_surfaceHabitatPlanetKey, planetKey, StringComparison.Ordinal)
                || _surfaceHabitatBiome != grid.Biome)
            {
                _surfaceHabitatPlanetKey = planetKey;
                _surfaceHabitatBiome = grid.Biome;
                _discoveredSurfaceHabitats.Clear();
                // Preserva o nucleo da colonia (-16..+16) sem disparar toast no spawn inicial.
                _discoveredSurfaceHabitats.Add(PlanetarySurfaceHabitatKind.ColonyHeartland);
                if (session.HabitatDiscovery != null)
                {
                    session.HabitatDiscovery.EnsureInitialized();
                    foreach (PlanetarySurfaceHabitatKind kind in Enum.GetValues(typeof(PlanetarySurfaceHabitatKind)))
                    {
                        if (kind == PlanetarySurfaceHabitatKind.ColonyHeartland) continue;
                        if (session.HabitatDiscovery.HasDiscoveredSurfaceHabitat(planetKey, kind.ToString()))
                            _discoveredSurfaceHabitats.Add(kind);
                    }
                }
                _currentSurfaceHabitat = PlanetarySurfaceHabitatKind.ColonyHeartland;
                _currentSurfaceHabitatName = string.Empty;
                if (grid.Biome == PlanetBiome.Glacial)
                {
                    _baseSurfaceFogColor = GlacialFogBaseColor;
                    _baseSurfaceFogDensity = GlacialFogBaseDensity;
                    if (RenderSettings.fog) RenderSettings.fogMode = FogMode.ExponentialSquared;
                }
                else
                {
                    _baseSurfaceFogColor = RenderSettings.fogColor;
                    _baseSurfaceFogDensity = RenderSettings.fogDensity;
                }
                _hasBaseSurfaceFog = true;
                _targetSurfaceFogColor = _baseSurfaceFogColor;
                _targetSurfaceFogDensity = _baseSurfaceFogDensity;
                _hasTargetSurfaceFog = true;
            }
            else if (!_hasBaseSurfaceFog)
            {
                if (grid.Biome == PlanetBiome.Glacial)
                {
                    _baseSurfaceFogColor = GlacialFogBaseColor;
                    _baseSurfaceFogDensity = GlacialFogBaseDensity;
                    if (RenderSettings.fog) RenderSettings.fogMode = FogMode.ExponentialSquared;
                }
                else
                {
                    _baseSurfaceFogColor = RenderSettings.fogColor;
                    _baseSurfaceFogDensity = RenderSettings.fogDensity;
                }
                _hasBaseSurfaceFog = true;
            }

            int half = PlanetSurfaceGenerator.OpenWorldHalfTiles;
            int tx = Mathf.Clamp(Mathf.RoundToInt(session.HeroWorldX), -half, half);
            int tz = Mathf.Clamp(Mathf.RoundToInt(session.HeroWorldZ), -half, half);
            PlanetarySurfaceHabitatKind habitat = PlanetSurfaceGenerator.ClassifySurfaceHabitat(tx, tz, grid.Seed, grid.Biome);
            bool isEnglish = session.ActiveLanguage == PlanetDiscover.Core.GameLanguage.EN;
            string displayName = PlanetSurfaceGenerator.GetSurfaceHabitatDisplayName(habitat, grid.Biome, isEnglish);

            _currentSurfaceHabitat = habitat;
            _currentSurfaceHabitatName = displayName;

            ComputeSurfaceHabitatFogTint(
                habitat,
                grid.Biome,
                _baseSurfaceFogColor,
                _baseSurfaceFogDensity,
                out _targetSurfaceFogColor,
                out _targetSurfaceFogDensity);
            _hasTargetSurfaceFog = true;

            if (snapFog && RenderSettings.fog)
            {
                RenderSettings.fogColor = _targetSurfaceFogColor;
                RenderSettings.fogDensity = _targetSurfaceFogDensity;
            }

            if (habitat != PlanetarySurfaceHabitatKind.ColonyHeartland && !_discoveredSurfaceHabitats.Contains(habitat))
            {
                bool isFirst = false;
                bool recorded = session.RecordSurfaceHabitatDiscovered(planetKey, habitat.ToString(), out isFirst);
                _discoveredSurfaceHabitats.Add(habitat);
                if (recorded && isFirst)
                {
                    string toast = isEnglish
                        ? $"[HABITAT DISCOVERED] {displayName} - Open Frontier"
                        : $"[HABITAT DESCOBERTO] {displayName} - Fronteira Aberta";
                    DispatchSurfaceHabitatToast(toast);
                }
            }
        }

        private static void ComputeSurfaceHabitatFogTint(
            PlanetarySurfaceHabitatKind habitat,
            PlanetBiome biome,
            Color baseColor,
            float baseDensity,
            out Color targetColor,
            out float targetDensity)
        {
            if (habitat == PlanetarySurfaceHabitatKind.ColonyHeartland)
            {
                targetColor = baseColor;
                targetDensity = baseDensity;
                return;
            }

            Color accent;
            float blend;
            float densityScale;
            switch (habitat)
            {
                case PlanetarySurfaceHabitatKind.CrystalVeinRidge:
                    accent = biome == PlanetBiome.Glacial
                        ? new Color(0.54f, 0.84f, 0.98f, 1f)
                        : new Color(0.46f, 0.72f, 0.88f, 1f);
                    blend = 0.28f;
                    densityScale = 1.04f;
                    break;
                case PlanetarySurfaceHabitatKind.AncientAnuRuins:
                    accent = biome == PlanetBiome.Glacial
                        ? new Color(0.62f, 0.76f, 0.92f, 1f)
                        : new Color(0.68f, 0.60f, 0.44f, 1f);
                    blend = 0.30f;
                    densityScale = 1.08f;
                    break;
                case PlanetarySurfaceHabitatKind.ApexPredatorBasin:
                    accent = biome == PlanetBiome.Volcanic
                        ? new Color(0.70f, 0.36f, 0.26f, 1f)
                        : biome == PlanetBiome.Glacial
                            ? new Color(0.36f, 0.54f, 0.78f, 1f)
                            : new Color(0.66f, 0.44f, 0.38f, 1f);
                    blend = 0.34f;
                    densityScale = 1.12f;
                    break;
                case PlanetarySurfaceHabitatKind.GeothermalOrTidalBasin:
                    accent = biome == PlanetBiome.Oceanic
                        ? new Color(0.36f, 0.68f, 0.74f, 1f)
                        : biome == PlanetBiome.Glacial
                            ? new Color(0.42f, 0.78f, 0.94f, 1f)
                            : new Color(0.74f, 0.50f, 0.36f, 1f);
                    blend = 0.32f;
                    densityScale = 1.10f;
                    break;
                case PlanetarySurfaceHabitatKind.HorizonOverlook:
                    accent = biome == PlanetBiome.Glacial
                        ? new Color(0.74f, 0.90f, 1.00f, 1f)
                        : new Color(0.70f, 0.76f, 0.88f, 1f);
                    blend = 0.24f;
                    densityScale = 0.90f;
                    break;
                case PlanetarySurfaceHabitatKind.FrontierWilds:
                default:
                    accent = biome == PlanetBiome.Arid
                        ? new Color(0.74f, 0.62f, 0.46f, 1f)
                        : biome == PlanetBiome.Glacial
                            ? new Color(0.60f, 0.80f, 0.96f, 1f)
                            : new Color(0.56f, 0.68f, 0.64f, 1f);
                    blend = 0.16f;
                    densityScale = 1.02f;
                    break;
            }

            targetColor = Color.Lerp(baseColor, accent, blend);
            targetDensity = Mathf.Max(0f, baseDensity * densityScale);
        }

        private void DispatchSurfaceHabitatToast(string message)
        {
            if (string.IsNullOrEmpty(message)) return;
            OnSurfaceHabitatChangedToast?.Invoke(message);

            if (!Application.isPlaying) return;
            if (_cachedFeedbackController == null && !_didSearchFeedbackController)
            {
                _didSearchFeedbackController = true;
                var bootstrap = GetComponent<GameBootstrapController>();
                _cachedFeedbackController = bootstrap != null && bootstrap.ExclusiveUI != null
                    ? bootstrap.ExclusiveUI.Feedback
                    : FindFirstObjectByType<PlanetDiscover.Presentation.UI.CombatFloatingFeedbackController>();
            }
            if (_cachedFeedbackController != null)
            {
                _cachedFeedbackController.ShowToast(
                    message,
                    PlanetDiscover.Presentation.UI.CombatFeedbackStyle.AchievementToast,
                    3.6f);
            }
        }

        private static string ResolveGenderIdleClipForSurfaceUnit(
            CombatUnitState unit,
            PlanetDiscover.Core.Characters.AvatarCustomizationData avatar,
            string profileId,
            string modelPath,
            bool isMainHeroHint)
        {
            bool isMainHero = isMainHeroHint
                || unit == null
                || PlanetDiscover.Core.Story.PartyLeaderSwitchRules.IsProtagonistUnit(unit)
                || !CharacterActionProfileCatalog.HasDistinctNonAvatarIdentity(unit);
            if (unit != null && CharacterActionProfileCatalog.IsCustomAvatarUnit(unit, avatar, isMainHero))
            {
                string preset = !string.IsNullOrWhiteSpace(unit.BodyPresetId)
                    ? unit.BodyPresetId
                    : (avatar != null ? avatar.BodyPresetId : null);
                bool isFemaleAvatar = !string.IsNullOrEmpty(preset)
                    ? preset.StartsWith("F", StringComparison.OrdinalIgnoreCase)
                    : (avatar != null && avatar.IsFemale);
                return CharacterIdlePersonalityCatalog.GetGenderIdleClip(isFemaleAvatar);
            }
            if (unit != null && CharacterActionProfileCatalog.IsCanonicalAllyUnit(unit, out bool allyFemale))
                return CharacterIdlePersonalityCatalog.GetGenderIdleClip(allyFemale);
            bool isFemale = CharacterIdlePersonalityCatalog.IsFemaleCharacterId(profileId)
                || CharacterIdlePersonalityCatalog.IsFemaleCharacterId(modelPath);
            return CharacterIdlePersonalityCatalog.GetGenderIdleClip(isFemale);
        }

        private static void ResolveLiveHeroModelAndProfile(
            GameSession session,
            CombatUnitState hero,
            out string heroModelPath,
            out string desiredProfileId)
        {
            GameSettingsManager.EnsureLoaded();
            if (!string.IsNullOrEmpty(GameSettingsManager.ActiveCharacterProfileOverrideId))
            {
                desiredProfileId = GameSettingsManager.GetActiveHeroProfileId();
                heroModelPath = GameSettingsManager.GetHeroModelResourcePath();
                return;
            }
            bool isFemale = session?.Journey != null && session.Journey.HeroCreated
                ? session.Journey.HeroIsFemale
                : (GameSettingsManager.HeroGender == HeroProtagonistGender.Female);
            bool isMainHero = hero == null
                || PlanetDiscover.Core.Story.PartyLeaderSwitchRules.IsProtagonistUnit(hero)
                || !CharacterActionProfileCatalog.HasDistinctNonAvatarIdentity(hero);
            CharacterActionProfileCatalog.ResolveStageModelAndProfileForUnit(
                hero,
                session?.Avatar,
                isMainHero: isMainHero,
                isFemaleHero: isFemale,
                out heroModelPath,
                out desiredProfileId);
            if (string.IsNullOrWhiteSpace(heroModelPath))
                heroModelPath = GameSettingsManager.GetHeroModelResourcePath();
            if (string.IsNullOrWhiteSpace(desiredProfileId))
                desiredProfileId = GameSettingsManager.GetActiveHeroProfileId();
        }

        public void EnsureOrSwapLiveHeroModel(GameSession session, WorldGrid3D grid)
        {
            if (session == null || session.PlayerSquad.Count == 0 || grid == null) return;
            var hero = session.PlayerSquad[0];
            float hy = (session.IsInChapter01KharDun && session.Chapter01 != null)
                ? session.Chapter01.SampleFloorY(session.HeroWorldX * TileScale, session.HeroWorldZ * TileScale)
                : GetWorldSurfaceY(grid, session.HeroMapTile.X, session.HeroMapTile.Z);
            ResolveLiveHeroModelAndProfile(session, hero, out string heroModelPath, out string desiredProfileId);

            if (_liveHeroObject == null
                || _liveHeroUnitId != hero.UnitId
                || _liveHeroGender != GameSettingsManager.HeroGender
                || _liveHeroProfileId != desiredProfileId
                || _liveHeroModelPath != heroModelPath)
            {
                if (_liveHeroObject != null) SafeDestroy(_liveHeroObject);
                var tex = _art != null ? _art.GetUnitTexture(true, hero.ActiveJob) : null;
                _liveHeroGender = GameSettingsManager.HeroGender;
                _liveHeroProfileId = desiredProfileId;
                _liveHeroModelPath = heroModelPath;
                _liveHeroObject = SpawnModelOrBillboard("HeroPlayer", heroModelPath, tex, TileToWorldPos(session.HeroWorldX, session.HeroWorldZ, hy), 1.15f, applyScaleTo3D: false);
                _dynamicObjects.Remove(_liveHeroObject); // Persiste durante Rebuild ao andar para nao reiniciar o PlayableGraph!
                _liveHeroUnitId = hero.UnitId;
                _liveHeroIs3D = _liveHeroObject.name.StartsWith("Blender_");
                _liveHeroFootOffsetY = 0f;
                _hasLiveHeroPrevPos = false;
                _liveHeroMeasuredSpeed = 0f;
                _liveHeroSmoothedY = _liveHeroIs3D ? hy : (hy + 0.575f);
                _hasLiveHeroSmoothedY = true;
                _liveHeroObject.transform.position = TileToWorldPos(session.HeroWorldX, session.HeroWorldZ, _liveHeroSmoothedY);
                _liveHeroObject.transform.rotation = Quaternion.Euler(0f, session.HeroYawDegrees, 0f);
                LiveHeroAnimator = _liveHeroObject.GetComponent<HeroAnimationController>() ?? _liveHeroObject.AddComponent<HeroAnimationController>();
                string liveGenderIdle = ResolveGenderIdleClipForSurfaceUnit(hero, session.Avatar, desiredProfileId, heroModelPath, isMainHeroHint: false);
                LiveHeroAnimator.ApplyProfile(desiredProfileId, combatStance: false, preferredIdleClipOverride: liveGenderIdle);
                LiveHeroAnimator.SetPreferredIdleClip(liveGenderIdle, refreshNow: true);
                bool isCustomAvatar = CharacterActionProfileCatalog.IsCustomAvatarUnit(
                    hero,
                    session.Avatar,
                    PlanetDiscover.Core.Story.PartyLeaderSwitchRules.IsProtagonistUnit(hero)
                        || !CharacterActionProfileCatalog.HasDistinctNonAvatarIdentity(hero));
                string liveIdleId = isCustomAvatar && !string.IsNullOrWhiteSpace(hero.BodyPresetId)
                    ? hero.BodyPresetId
                    : (isCustomAvatar && session.Avatar != null && !string.IsNullOrWhiteSpace(session.Avatar.BodyPresetId)
                        ? session.Avatar.BodyPresetId
                        : desiredProfileId);
                if (LiveHeroAnimator.PlayPersonalityIdle(liveIdleId, 0.1f, fullLayer: false))
                    LiveHeroAnimator.BypassStanceYawCorrection = false;
                if (_liveHeroIs3D && _liveHeroObject.GetComponent<ZeroGDreadlockPhysics>() == null)
                    _liveHeroObject.AddComponent<ZeroGDreadlockPhysics>();
                AttachClickCollider(_liveHeroObject, hero.UnitId);
            }
            if (_liveHeroIs3D)
            {
                var staleEqCtrl = _liveHeroObject.GetComponent<CharacterVisualEquipmentController>();
                if (staleEqCtrl != null)
                    staleEqCtrl.ClearAllSpawnedAttachments();
                HeroRuntimeSpawnAndLocomotion.SyncModularAvatarEquipment(_liveHeroObject, hero, session.Avatar);
                var wpnCtrl = _liveHeroObject.GetComponent<CharacterWeaponAttachmentController>() ?? _liveHeroObject.AddComponent<CharacterWeaponAttachmentController>();
                wpnCtrl.ApplyLoadoutForUnit(hero, desiredProfileId, session.WeaponEnchants);
            }
            else
            {
                var eqCtrl = _liveHeroObject.GetComponent<CharacterVisualEquipmentController>() ?? _liveHeroObject.AddComponent<CharacterVisualEquipmentController>();
                eqCtrl.ApplyVisualLoadout(hero, session.MedicalBackpack);
            }
        }

        private static void AttachClickCollider(GameObject go, string unitId)
        {
            if (go == null || string.IsNullOrEmpty(unitId)) return;
            var tag = go.GetComponent<CharacterClickTag>() ?? go.AddComponent<CharacterClickTag>();
            tag.UnitId = unitId;
            if (go.GetComponent<Collider>() == null)
            {
                var col = go.AddComponent<BoxCollider>();
                col.center = new Vector3(0f, 0.35f, 0f);
                col.size = new Vector3(0.75f, 1.45f, 0.75f);
            }
        }

        private GameObject SpawnModelOrBillboard(string objName, string resourceModelPath, Texture2D fallbackTex, Vector3 groundPos, float scale, string fallbackModelPath = null, bool applyScaleTo3D = true)
        {
            var blenderPrefab = Resources.Load<GameObject>(resourceModelPath)
                                ?? Resources.Load<GameObject>(resourceModelPath.Replace("Models/", "Models/Buildings/"))
                                ?? Resources.Load<GameObject>(resourceModelPath.Replace("Models/", "Models/Props/"));
            string loadedPath = resourceModelPath;
            if (blenderPrefab == null && !string.IsNullOrEmpty(fallbackModelPath))
            {
                blenderPrefab = Resources.Load<GameObject>(fallbackModelPath);
                if (blenderPrefab != null)
                    loadedPath = fallbackModelPath;
            }
            if (blenderPrefab != null)
            {
                // Preserva a rotação nativa do Prefab FBX (evita derrubar modelos 1-mesh do Blender a 90° no chão!)
                Quaternion nativeRot = blenderPrefab.transform.localRotation;
                var inst = Instantiate(blenderPrefab, groundPos, nativeRot, _entitiesRoot);
                inst.name = "Blender_" + objName;
                float recommendedScale = AAAVisualMaterialUpgrader.GetRecommendedWorldScale(objName, loadedPath);
                float appliedScale = !Mathf.Approximately(recommendedScale, 1.0f)
                    ? recommendedScale
                    : (applyScaleTo3D && scale > 0.001f ? scale : 1.0f);
                if (!Mathf.Approximately(appliedScale, 1.0f))
                    inst.transform.localScale = Vector3.Scale(blenderPrefab.transform.localScale, Vector3.one * appliedScale);

                AAAVisualMaterialUpgrader.UpgradeInstantiatedModel(inst, loadedPath);

                // Alinha automaticamente a base da malha (Bounds.min.y) exatamente no piso da laje para prédios, cultivos, animais e recursos!
                if (objName.StartsWith("Struct_") || objName.StartsWith("Res_") || objName.StartsWith("Crop_") || objName.StartsWith("Animal_"))
                {
                    var rends = inst.GetComponentsInChildren<Renderer>(true);
                    if (rends.Length > 0)
                    {
                        Bounds b = rends[0].bounds;
                        for (int r = 1; r < rends.Length; r++) b.Encapsulate(rends[r].bounds);
                        float dy = groundPos.y - b.min.y;
                        if (Mathf.Abs(dy) > 0.005f && Mathf.Abs(dy) < 12f)
                            inst.transform.position += new Vector3(0f, dy, 0f);
                    }

                    if (objName.StartsWith("Struct_") || objName.StartsWith("Res_"))
                    {
                        var motion = inst.GetComponent<BaseBuildingMotionAndPileController>() ?? inst.AddComponent<BaseBuildingMotionAndPileController>();
                        motion.BuildingId = objName.Replace("Struct_", "").Replace("Res_", "");
                        motion.BindSubMeshes();
                    }
                }
                _dynamicObjects.Add(inst);
                return inst;
            }
            return SpawnBillboard(objName, fallbackTex, groundPos, scale);
        }

        private MaterialPropertyBlock _tileUvMpb;

        private static string GetTileModelResourcePath(GroundType ground)
        {
            switch (ground)
            {
                case GroundType.Grass: return TnTileGrassPath;
                case GroundType.Soil:
                case GroundType.IrrigatedSoil: return TnTileSoilPath;
                case GroundType.Sand: return TnTileSandPath;
                case GroundType.Stone: return TnTileRockPath;
                case GroundType.Water: return TnTileWaterPath;
                case GroundType.CrystalFloor: return TnTileMineralPath;
                case GroundType.LavaCrust: return TnTileLavaPath;
                default: return TnTileGrassPath;
            }
        }

        private TileMeshTemplate GetOrLoadTileMeshTemplate(GroundType ground)
        {
            if (_tileMeshCache.TryGetValue(ground, out var cached) && cached.Mesh != null)
                return cached;

            var prefab = Resources.Load<GameObject>(GetTileModelResourcePath(ground));
            Mesh mesh = null;
            if (prefab != null)
            {
                var mf = prefab.GetComponentInChildren<MeshFilter>(true);
                if (mf != null && mf.sharedMesh != null && mf.sharedMesh.vertexCount > 0)
                    mesh = mf.sharedMesh;
            }
            if (mesh == null)
                mesh = GetProceduralUnitBoxMesh();

            bool grounded = Mathf.Abs(mesh.bounds.min.y) < 0.08f;
            var tmpl = new TileMeshTemplate(mesh, grounded);
            _tileMeshCache[ground] = tmpl;
            return tmpl;
        }

        private Material[] GetTileSlotMaterials(GroundType ground, int subMeshCount)
        {
            int slots = Mathf.Max(1, subMeshCount);
            bool isGlacialGround = _activeBiome == PlanetBiome.Glacial
                                && ground != GroundType.Water
                                && ground != GroundType.LavaCrust;
            string key = ground == GroundType.Water
                ? $"Water_{_activeWaterPreset}_{slots}"
                : (isGlacialGround ? $"Glacial_{ground}_{slots}" : $"{ground}_{slots}");
            if (_tileSlotMaterials.TryGetValue(key, out var cached) && cached != null && cached.Length == slots)
                return cached;

            var topMat = GetGroundMaterial(ground);
            if (topMat != null) topMat.enableInstancing = true;
            var arr = new Material[slots];
            arr[0] = topMat;
            if (slots > 1)
            {
                var skirtMat = GetGroundMaterial(ground == GroundType.CrystalFloor ? GroundType.CrystalFloor : GroundType.Stone) ?? _baseLitTemplate;
                if (skirtMat != null) skirtMat.enableInstancing = true;
                for (int i = 1; i < slots; i++) arr[i] = skirtMat;
            }
            _tileSlotMaterials[key] = arr;
            return arr;
        }

        private Mesh GetTerraNovaPropMesh(string resourcePath, bool fallbackFlatQuad = false, bool fallbackRoundDais = false)
        {
            if (_terraNovaPropMeshCache.TryGetValue(resourcePath, out var cached) && cached != null)
                return cached;
            var prefab = Resources.Load<GameObject>(resourcePath);
            if (prefab != null)
            {
                var mf = prefab.GetComponentInChildren<MeshFilter>(true);
                if (mf != null && mf.sharedMesh != null && mf.sharedMesh.vertexCount > 0)
                {
                    _terraNovaPropMeshCache[resourcePath] = mf.sharedMesh;
                    return mf.sharedMesh;
                }
            }
            if (fallbackFlatQuad) return GetProceduralFlatQuadMesh();
            if (fallbackRoundDais) return GetProceduralRoundDaisMesh();
            return GetProceduralUnitBoxMesh();
        }

        private Mesh GetSharedUnitQuadMesh()
        {
            if (_proceduralUnitQuadMesh != null) return _proceduralUnitQuadMesh;
            var m = new Mesh { name = "TerraNovaUnitQuadMesh" };
            m.vertices = new[]
            {
                new Vector3(-0.5f, -0.5f, 0f),
                new Vector3(-0.5f,  0.5f, 0f),
                new Vector3( 0.5f,  0.5f, 0f),
                new Vector3( 0.5f, -0.5f, 0f)
            };
            m.uv = new[]
            {
                new Vector2(0f, 0f),
                new Vector2(0f, 1f),
                new Vector2(1f, 1f),
                new Vector2(1f, 0f)
            };
            m.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            m.RecalculateNormals();
            m.RecalculateBounds();
            _proceduralUnitQuadMesh = m;
            return m;
        }

        private Mesh GetProceduralFlatQuadMesh()
        {
            if (_proceduralFlatQuadMesh != null) return _proceduralFlatQuadMesh;
            var m = new Mesh { name = "TerraNovaFlatQuadMesh" };
            m.vertices = new[]
            {
                new Vector3(-0.5f, 0.01f, -0.5f),
                new Vector3(-0.5f, 0.01f,  0.5f),
                new Vector3( 0.5f, 0.01f,  0.5f),
                new Vector3( 0.5f, 0.01f, -0.5f)
            };
            m.uv = new[]
            {
                new Vector2(0f, 0f),
                new Vector2(0f, 1f),
                new Vector2(1f, 1f),
                new Vector2(1f, 0f)
            };
            m.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            m.RecalculateNormals();
            m.RecalculateBounds();
            _proceduralFlatQuadMesh = m;
            return m;
        }

        private Mesh GetProceduralUnitBoxMesh()
        {
            if (_proceduralUnitBoxMesh != null) return _proceduralUnitBoxMesh;
            var verts = new List<Vector3>(24);
            var uvs = new List<Vector2>(24);
            var tris = new List<int>(36);
            void AddFace(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
            {
                int s = verts.Count;
                verts.Add(a); verts.Add(b); verts.Add(c); verts.Add(d);
                uvs.Add(new Vector2(0f, 0f)); uvs.Add(new Vector2(0f, 1f));
                uvs.Add(new Vector2(1f, 1f)); uvs.Add(new Vector2(1f, 0f));
                tris.Add(s); tris.Add(s + 1); tris.Add(s + 2);
                tris.Add(s); tris.Add(s + 2); tris.Add(s + 3);
            }
            // Grounded unit box Y in [0, 1], X/Z in [-0.5, +0.5]
            AddFace(new Vector3(-0.5f, 1f, -0.5f), new Vector3(-0.5f, 1f, 0.5f), new Vector3(0.5f, 1f, 0.5f), new Vector3(0.5f, 1f, -0.5f));
            AddFace(new Vector3(-0.5f, 0f, 0.5f), new Vector3(-0.5f, 0f, -0.5f), new Vector3(0.5f, 0f, -0.5f), new Vector3(0.5f, 0f, 0.5f));
            AddFace(new Vector3(-0.5f, 0f, -0.5f), new Vector3(-0.5f, 1f, -0.5f), new Vector3(0.5f, 1f, -0.5f), new Vector3(0.5f, 0f, -0.5f));
            AddFace(new Vector3(0.5f, 0f, 0.5f), new Vector3(0.5f, 1f, 0.5f), new Vector3(-0.5f, 1f, 0.5f), new Vector3(-0.5f, 0f, 0.5f));
            AddFace(new Vector3(-0.5f, 0f, 0.5f), new Vector3(-0.5f, 1f, 0.5f), new Vector3(-0.5f, 1f, -0.5f), new Vector3(-0.5f, 0f, -0.5f));
            AddFace(new Vector3(0.5f, 0f, -0.5f), new Vector3(0.5f, 1f, -0.5f), new Vector3(0.5f, 1f, 0.5f), new Vector3(0.5f, 0f, 0.5f));
            var m = new Mesh { name = "TerraNovaGroundedUnitMesh" };
            m.SetVertices(verts);
            m.SetUVs(0, uvs);
            m.SetTriangles(tris, 0);
            m.RecalculateNormals();
            m.RecalculateBounds();
            _proceduralUnitBoxMesh = m;
            return m;
        }

        private Mesh GetProceduralRoundDaisMesh()
        {
            if (_proceduralRoundDaisMesh != null) return _proceduralRoundDaisMesh;
            const int segs = 16;
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            // Grounded 16-sided dais Y in [0, 1], diameter 1.0
            for (int i = 0; i < segs; i++)
            {
                float a0 = (i / (float)segs) * Mathf.PI * 2f;
                float a1 = ((i + 1) / (float)segs) * Mathf.PI * 2f;
                Vector3 b0 = new Vector3(Mathf.Cos(a0) * 0.5f, 0f, Mathf.Sin(a0) * 0.5f);
                Vector3 b1 = new Vector3(Mathf.Cos(a1) * 0.5f, 0f, Mathf.Sin(a1) * 0.5f);
                Vector3 t0 = new Vector3(b0.x, 1f, b0.z);
                Vector3 t1 = new Vector3(b1.x, 1f, b1.z);
                int s = verts.Count;
                verts.Add(b0); verts.Add(t0); verts.Add(t1); verts.Add(b1);
                uvs.Add(new Vector2(0f, 0f)); uvs.Add(new Vector2(0f, 1f));
                uvs.Add(new Vector2(1f, 1f)); uvs.Add(new Vector2(1f, 0f));
                tris.Add(s); tris.Add(s + 1); tris.Add(s + 2);
                tris.Add(s); tris.Add(s + 2); tris.Add(s + 3);
            }
            int tc = verts.Count;
            verts.Add(new Vector3(0f, 1f, 0f));
            uvs.Add(new Vector2(0.5f, 0.5f));
            for (int i = 0; i < segs; i++)
            {
                float a = (i / (float)segs) * Mathf.PI * 2f;
                verts.Add(new Vector3(Mathf.Cos(a) * 0.5f, 1f, Mathf.Sin(a) * 0.5f));
                uvs.Add(new Vector2(Mathf.Cos(a) * 0.5f + 0.5f, Mathf.Sin(a) * 0.5f + 0.5f));
            }
            for (int i = 0; i < segs; i++)
            {
                tris.Add(tc);
                tris.Add(tc + 1 + ((i + 1) % segs));
                tris.Add(tc + 1 + i);
            }
            var m = new Mesh { name = "TerraNovaRoundDaisMesh" };
            m.SetVertices(verts);
            m.SetUVs(0, uvs);
            m.SetTriangles(tris, 0);
            m.RecalculateNormals();
            m.RecalculateBounds();
            _proceduralRoundDaisMesh = m;
            return m;
        }

        private static GameObject CreateMeshObject(string name, Mesh mesh, Transform parent, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            int subCount = mesh != null ? Mathf.Max(1, mesh.subMeshCount) : 1;
            if (subCount == 1)
            {
                mr.sharedMaterial = mat;
            }
            else
            {
                var mats = new Material[subCount];
                for (int i = 0; i < subCount; i++) mats[i] = mat;
                mr.sharedMaterials = mats;
            }
            return go;
        }

        private static bool TryGetCombinedRendererBounds(GameObject root, out Bounds total)
        {
            total = default;
            if (root == null) return false;
            var renderers = root.GetComponentsInChildren<Renderer>(true);
            bool hasBounds = false;
            for (int i = 0; i < renderers.Length; i++)
            {
                var r = renderers[i];
                if (r == null || r is ParticleSystemRenderer || r is TrailRenderer) continue;
                if (!hasBounds) { total = r.bounds; hasBounds = true; }
                else total.Encapsulate(r.bounds);
            }
            return hasBounds;
        }

        private static void GroundObjectMinYToSurface(GameObject root, float targetMinY)
        {
            if (!TryGetCombinedRendererBounds(root, out Bounds total)) return;
            float dy = targetMinY - total.min.y;
            if (Mathf.Abs(dy) > 0.002f && Mathf.Abs(dy) < 12f)
                root.transform.position += new Vector3(0f, dy, 0f);
        }

        private float ComputeBridgeDeckSurfaceY(WorldGrid3D grid, TileCoord origin, StructureOccupancy st, float fallbackOriginY, out bool spansWater)
        {
            spansWater = false;
            if (grid == null || st == null) return fallbackOriginY;
            int w = Mathf.Max(1, st.Width);
            int h = Mathf.Max(1, st.Height);
            float maxFootprintY = fallbackOriginY;
            for (int dz = 0; dz < h; dz++)
            {
                for (int dx = 0; dx < w; dx++)
                {
                    int tx = origin.X + dx;
                    int tz = origin.Z + dz;
                    var cell = grid.PeekTile(tx, tz);
                    if (cell.Ground == GroundType.Water)
                        spansWater = true;
                    float y = GetWorldSurfaceY(grid, tx, tz);
                    if (y > maxFootprintY) maxFootprintY = y;
                }
            }
            if (!spansWater) return maxFootprintY;

            float maxBankY = HeightStep;
            for (int dz = -1; dz <= h; dz++)
            {
                for (int dx = -1; dx <= w; dx++)
                {
                    if (dx >= 0 && dx < w && dz >= 0 && dz < h) continue;
                    int tx = origin.X + dx;
                    int tz = origin.Z + dz;
                    var cell = grid.PeekTile(tx, tz);
                    if (cell.Ground == GroundType.Water || cell.Ground == GroundType.LavaCrust) continue;
                    float bankY = GetWorldSurfaceY(grid, tx, tz);
                    if (bankY > maxBankY) maxBankY = bankY;
                }
            }
            return Mathf.Max(maxFootprintY, maxBankY);
        }

        private GameObject SpawnColonialBridge(
            WorldGrid3D grid,
            TileCoord origin,
            StructureOccupancy st,
            float cx,
            float cz,
            float deckY,
            bool spansWater,
            string primaryPath,
            string fallbackPath,
            string objectName,
            bool isAnuBridge)
        {
            string loadedPath = primaryPath;
            var bridgePrefab = Resources.Load<GameObject>(primaryPath);
            if (bridgePrefab == null && !string.IsNullOrEmpty(fallbackPath))
            {
                bridgePrefab = Resources.Load<GameObject>(fallbackPath);
                if (bridgePrefab != null) loadedPath = fallbackPath;
            }

            float targetSpanX = TileGapOverlapFactor * TileScale * Mathf.Max(1, st.Width);
            float targetSpanZ = TileGapOverlapFactor * TileScale * Mathf.Max(1, st.Height);
            float sinkOffsetY = spansWater ? 0.04f : 0f;
            Vector3 targetCenterWorld = TileToWorldPos(cx, cz, deckY);

            GameObject deck;
            if (bridgePrefab != null)
            {
                deck = new GameObject(objectName);
                deck.transform.SetParent(_entitiesRoot, false);
                deck.transform.position = targetCenterWorld;
                deck.transform.localRotation = Quaternion.identity;
                deck.transform.localScale = Vector3.one;

                var model = Instantiate(bridgePrefab, deck.transform, false);
                model.name = "BridgeMesh";
                model.transform.localPosition = Vector3.zero;
                model.transform.localScale = bridgePrefab.transform.localScale;
                foreach (var col in model.GetComponentsInChildren<Collider>(true)) SafeDestroy(col);

                float yawDeg = 0f;
                if (st.RotationQuarterTurns != 0)
                {
                    yawDeg = 90f * st.RotationQuarterTurns;
                }
                else
                {
                    bool waterX = grid.PeekTile(origin.X - 1, origin.Z).Ground == GroundType.Water
                               && grid.PeekTile(origin.X + 1, origin.Z).Ground == GroundType.Water;
                    bool waterZ = grid.PeekTile(origin.X, origin.Z - 1).Ground == GroundType.Water
                               && grid.PeekTile(origin.X, origin.Z + 1).Ground == GroundType.Water;
                    if (waterX && !waterZ) yawDeg = 90f;
                    else if (st.Height > st.Width) yawDeg = 90f;
                }
                model.transform.localRotation = Quaternion.Euler(0f, yawDeg, 0f) * bridgePrefab.transform.localRotation;

                AAAVisualMaterialUpgrader.UpgradeInstantiatedModel(model, loadedPath);
                SanitizeRendererMaterials(deck);

                if (TryGetCombinedRendererBounds(model, out Bounds rawBounds)
                    && rawBounds.size.x > 0.01f
                    && rawBounds.size.z > 0.01f)
                {
                    float sx = targetSpanX / rawBounds.size.x;
                    float sz = targetSpanZ / rawBounds.size.z;
                    float sy = Mathf.Clamp(Mathf.Min(sx, sz), 0.05f, 3.0f);
                    deck.transform.localScale = new Vector3(sx, sy, sz);
                }
                else
                {
                    deck.transform.localScale = new Vector3(targetSpanX, 1f, targetSpanZ);
                }

                if (TryGetCombinedRendererBounds(deck, out Bounds alignedBounds))
                {
                    deck.transform.position += new Vector3(
                        targetCenterWorld.x - alignedBounds.center.x,
                        (deckY - sinkOffsetY) - alignedBounds.min.y,
                        targetCenterWorld.z - alignedBounds.center.z);
                }
            }
            else
            {
                var mat = isAnuBridge
                    ? (GetGroundMaterial(GroundType.CrystalFloor) ?? CreateTacticalObsidianMat("anu_bridge_deck", new Color(0.24f, 0.34f, 0.48f, 1f), 0.45f, 0.55f))
                    : (AAAVisualMaterialUpgrader.GetWoodenBridgePbrMaterial() ?? GetGroundMaterial(GroundType.Soil));
                deck = CreateMeshObject(objectName, GetProceduralUnitBoxMesh(), _entitiesRoot, mat);
                deck.transform.position = TileToWorldPos(cx, cz, deckY - sinkOffsetY + 0.01f);
                deck.transform.localScale = new Vector3(targetSpanX, 0.14f, targetSpanZ);
            }
            _dynamicObjects.Add(deck);
            return deck;
        }

        private void SanitizeRendererMaterials(GameObject root)
        {
            if (root == null) return;
            var fallback = _baseLitTemplate;
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null || r is ParticleSystemRenderer || r is TrailRenderer) continue;
                var shared = r.sharedMaterials;
                if (shared == null || shared.Length == 0)
                {
                    if (fallback != null) r.sharedMaterial = fallback;
                    continue;
                }
                bool dirty = false;
                for (int i = 0; i < shared.Length; i++)
                {
                    if (shared[i] == null || InteractableVisualGuard.IsErrorShader(shared[i].shader))
                    {
                        shared[i] = fallback;
                        dirty = true;
                    }
                }
                if (dirty) r.sharedMaterials = shared;
            }
        }

        private static bool ClampHorizontalBounds(GameObject root, float maxHorizontalMeters)
        {
            if (!TryGetCombinedRendererBounds(root, out Bounds total)) return false;
            float horiz = Mathf.Max(total.size.x, total.size.z);
            if (horiz > maxHorizontalMeters && horiz > 0.01f)
            {
                float ratio = maxHorizontalMeters / horiz;
                root.transform.localScale *= ratio;
                return true;
            }
            return false;
        }

        private void SpawnGridStructure(GameSession session, WorldGrid3D grid, StructureOccupancy structure, TileCoord origin)
        {
            if (structure == null) return;
            float cx = origin.X + (structure.Width - 1) * 0.5f;
            float cz = origin.Z + (structure.Height - 1) * 0.5f;
            float originY = GetWorldSurfaceY(grid, origin.X, origin.Z);

            bool isLegacyBridge = string.Equals(structure.BuildingId, "bridge", StringComparison.OrdinalIgnoreCase);
            bool isAnuBridge = string.Equals(structure.BuildingId, "anu_bridge", StringComparison.OrdinalIgnoreCase);
            if (isLegacyBridge || isAnuBridge)
            {
                float deckY = ComputeBridgeDeckSurfaceY(grid, origin, structure, originY, out bool spansWater);
                string primaryPath = TnBridgePath;
                string fallbackPath = null;
                if (isAnuBridge && BaseBuildingCatalog.TryGet(structure.BuildingId, out var bridgeDef) && !string.IsNullOrEmpty(bridgeDef.ModelResourcePath))
                {
                    primaryPath = bridgeDef.ModelResourcePath;
                    fallbackPath = TnBridgePath;
                }
                string bridgeName = isAnuBridge ? $"Bridge_Anu_{origin.X}_{origin.Z}" : $"Bridge_{origin.X}_{origin.Z}";
                var bridgeObj = SpawnColonialBridge(grid, origin, structure, cx, cz, deckY, spansWater, primaryPath, fallbackPath, bridgeName, isAnuBridge);
                if (isAnuBridge && bridgeObj != null)
                {
                    if (ClampHorizontalBounds(bridgeObj, 23.5f))
                        GroundObjectMinYToSurface(bridgeObj, deckY - (spansWater ? 0.04f : 0f));
                    var interactable = bridgeObj.GetComponent<TerraNovaBuildingInteractable>()
                                       ?? bridgeObj.AddComponent<TerraNovaBuildingInteractable>();
                    interactable.BuildingId = structure.BuildingId;
                    interactable.SearchRadiusMeters = 3.2f;
                }
                return;
            }

            // Prédios da base vêm do catálogo único do Modo Construção (modelo, escala e rotação salvos na grade)
            bool isBaseBuilding = BaseBuildingCatalog.TryGet(structure.BuildingId, out var baseDef);
            bool isInteractiveBuilding = isBaseBuilding
                || string.Equals(structure.BuildingId, "kitchen_building", StringComparison.OrdinalIgnoreCase);
            string fallbackStructPath = null;
            string modelResourcePath = isBaseBuilding
                ? baseDef.ModelResourcePath
                : ResolveStructureModelPath(structure.BuildingId, grid.Biome, origin.X, origin.Z, out fallbackStructPath);
            var tex = _art.GetStructureOrResourceTexture(structure.BuildingId);
            float scale = isBaseBuilding
                ? baseDef.ModelScale
                : Mathf.Max(structure.Width, structure.Height) * 1.45f;
            Vector3 structWorldPos = TileToWorldPos(cx, cz, originY + 0.015f);
            var spawned = SpawnModelOrBillboard($"Struct_{structure.BuildingId}", modelResourcePath, tex, structWorldPos, scale, fallbackStructPath);
            if (spawned != null && structure.RotationQuarterTurns != 0)
                spawned.transform.rotation = Quaternion.Euler(0f, 90f * structure.RotationQuarterTurns, 0f) * spawned.transform.rotation;
            if (spawned != null && isInteractiveBuilding)
            {
                SanitizeRendererMaterials(spawned);
                if (ClampHorizontalBounds(spawned, 23.5f))
                    GroundObjectMinYToSurface(spawned, structWorldPos.y);
                var interactable = spawned.GetComponent<TerraNovaBuildingInteractable>()
                                   ?? spawned.AddComponent<TerraNovaBuildingInteractable>();
                interactable.BuildingId = structure.BuildingId;
                interactable.SearchRadiusMeters = 3.2f;
            }
            if (string.Equals(structure.BuildingId, "hangar_building", StringComparison.OrdinalIgnoreCase) && spawned != null && _hangarController != null)
            {
                _hangarController.BindHangarInstance(spawned, structWorldPos);
            }
            else if (string.Equals(structure.BuildingId, "base_hub", StringComparison.OrdinalIgnoreCase) && spawned != null && _mothershipController != null)
            {
                _mothershipController.BindBaseHubInstance(spawned, TileToWorldPos(cx, cz, originY));
            }
            else if (string.Equals(structure.BuildingId, "planetary_mine", StringComparison.OrdinalIgnoreCase) && spawned != null && _mothershipController != null)
            {
                var mineMotion = spawned.GetComponent<BaseBuildingMotionAndPileController>();
                if (mineMotion != null)
                {
                    string planetKey = session?.ActivePlanet?.PlanetId ?? "unknown";
                    mineMotion.SetPersistenceKey($"{planetKey}:planetary_mine");
                    mineMotion.BindSubMeshes();
                }
                _mothershipController.BindMinePosition(TileToWorldPos(cx, cz, originY), mineMotion);
            }
            if (spawned != null && isBaseBuilding)
            {
                RegisterTrackedBaseBuildingVfx(session, structure, spawned);
            }
        }

        private void UpdateOrCreateBaseZonePickCollider(WorldGrid3D grid, TileCoord coord)
        {
            float h = GetWorldSurfaceY(grid, coord.X, coord.Z);
            if (!_baseZonePickColliders.TryGetValue(coord, out var pickGo) || pickGo == null)
            {
                pickGo = new GameObject($"BasePickTile_{coord.X}_{coord.Z}");
                pickGo.transform.SetParent(_worldRoot, false);
                var col = pickGo.AddComponent<BoxCollider>();
                col.isTrigger = false;
                var tag = pickGo.AddComponent<TileColliderTag>();
                tag.Tx = coord.X;
                tag.Tz = coord.Z;
                _baseZonePickColliders[coord] = pickGo;
            }

            pickGo.SetActive(true);
            pickGo.transform.position = TileToWorldPos(coord.X, coord.Z, 0f);
            pickGo.transform.localScale = Vector3.one;
            var boxCol = pickGo.GetComponent<BoxCollider>();
            if (boxCol != null)
            {
                boxCol.size = new Vector3(TileGapOverlapFactor * TileScale, h, TileGapOverlapFactor * TileScale);
                boxCol.center = new Vector3(0f, h * 0.5f, 0f);
            }
        }

        private void UpdateOrCreateTileBlock(WorldGrid3D grid, TileCoord coord)
        {
            var cell = grid.PeekTile(coord.X, coord.Z);
            float h = GetWorldSurfaceY(grid, coord.X, coord.Z);
            var tmpl = GetOrLoadTileMeshTemplate(cell.Ground);

            if (!_tileBlocks.TryGetValue(coord, out var block))
            {
                block = new GameObject($"GroundTile_{coord.X}_{coord.Z}");
                block.transform.SetParent(_worldRoot, false);
                block.AddComponent<MeshFilter>();
                block.AddComponent<MeshRenderer>();
                var col = block.AddComponent<BoxCollider>();
                col.size = Vector3.one;
                col.isTrigger = false;
                var tag = block.AddComponent<TileColliderTag>();
                tag.Tx = coord.X;
                tag.Tz = coord.Z;
                _tileBlocks[coord] = block;
            }

            block.SetActive(true);
            var mf = block.GetComponent<MeshFilter>();
            if (mf.sharedMesh != tmpl.Mesh)
                mf.sharedMesh = tmpl.Mesh;

            var boxCol = block.GetComponent<BoxCollider>();
            if (tmpl.IsGroundedY01)
            {
                block.transform.position = TileToWorldPos(coord.X, coord.Z, 0f);
                if (boxCol != null) boxCol.center = new Vector3(0f, 0.5f, 0f);
            }
            else
            {
                block.transform.position = TileToWorldPos(coord.X, coord.Z, h * 0.5f);
                if (boxCol != null) boxCol.center = Vector3.zero;
            }
            // TileGapOverlapFactor elimina frestas pretas entre tiles, criando terreno AAA contínuo e sem emendas!
            block.transform.localScale = new Vector3(TileGapOverlapFactor * TileScale, h, TileGapOverlapFactor * TileScale);

            var mr = block.GetComponent<MeshRenderer>();
            mr.enabled = true;
            var slotMats = GetTileSlotMaterials(cell.Ground, tmpl.Mesh != null ? tmpl.Mesh.subMeshCount : 1);
            if (slotMats.Length == 1) mr.sharedMaterial = slotMats[0];
            else mr.sharedMaterials = slotMats;
            mr.receiveShadows = true;
            mr.shadowCastingMode = ShadowCastingMode.Off;

            // Offset contínuo mundial de UV para que a textura 1024x1024 flua de um tile para o próximo sem repetir quadrados!
            if (_tileUvMpb == null) _tileUvMpb = new MaterialPropertyBlock();
            const float uvScale = 0.34f;
            _tileUvMpb.SetVector("_BaseMap_ST", new Vector4(uvScale, uvScale, coord.X * uvScale, coord.Z * uvScale));
            mr.SetPropertyBlock(_tileUvMpb);
        }

        private PlanetBiome _activeBiome = PlanetBiome.Temperate;
        private RealisticWaterPreset _activeWaterPreset = RealisticWaterPreset.RiverCrystalBlue;

        private Material GetGroundMaterial(GroundType ground)
        {
            if (ground == GroundType.Water)
            {
                string waterKey = $"Water_{_activeWaterPreset}";
                if (_groundMaterials.TryGetValue(waterKey, out var cachedWater) && cachedWater != null)
                    return cachedWater;
                var unifiedWater = RealisticWaterSurfaceLibrary.CreateWaterMaterial(_activeWaterPreset, $"Ground_{waterKey}");
                if (unifiedWater != null)
                {
                    unifiedWater.enableInstancing = true;
                    _ownedGroundMaterials.Add(unifiedWater);
                }
                _groundMaterials[waterKey] = unifiedWater;
                return unifiedWater;
            }

            if (_activeBiome == PlanetBiome.Glacial && ground != GroundType.LavaCrust)
            {
                string glacialKey = $"Glacial_{ground}";
                if (_groundMaterials.TryGetValue(glacialKey, out var cachedGlacial) && cachedGlacial != null)
                    return cachedGlacial;

                string albedoPath = "Textures/PBR/ground_snow";
                Color tint = new Color(0.88f, 0.94f, 1.00f, 1f);
                float smoothness = 0.38f;
                float metallic = 0.04f;
                bool emitCrystal = false;
                switch (ground)
                {
                    case GroundType.IrrigatedSoil:
                        albedoPath = "Textures/PBR/ground_ice";
                        tint = new Color(0.76f, 0.90f, 1.00f, 1f);
                        smoothness = 0.62f;
                        metallic = 0.08f;
                        break;
                    case GroundType.Sand:
                        albedoPath = "Textures/PBR/ground_snow";
                        tint = new Color(0.80f, 0.91f, 0.99f, 1f);
                        smoothness = 0.48f;
                        metallic = 0.06f;
                        break;
                    case GroundType.Stone:
                        albedoPath = "Textures/PBR/ground_ice";
                        tint = new Color(0.62f, 0.78f, 0.92f, 1f);
                        smoothness = 0.62f;
                        metallic = 0.08f;
                        break;
                    case GroundType.CrystalFloor:
                        albedoPath = "Textures/PBR/ground_ice";
                        tint = new Color(0.66f, 0.92f, 1.00f, 1f);
                        smoothness = 0.78f;
                        metallic = 0.16f;
                        emitCrystal = true;
                        break;
                }

                var glacialMat = new Material(_baseLitTemplate);
                var albedo = Resources.Load<Texture2D>(albedoPath) ?? _art.GetGroundTexture(ground);
                if (albedo != null && glacialMat.HasProperty("_BaseMap"))
                    glacialMat.SetTexture("_BaseMap", albedo);
                var normal = Resources.Load<Texture2D>(albedoPath + "_normal");
                if (normal != null && glacialMat.HasProperty("_BumpMap"))
                {
                    glacialMat.SetTexture("_BumpMap", normal);
                    if (glacialMat.HasProperty("_BumpScale")) glacialMat.SetFloat("_BumpScale", 0.85f);
                    glacialMat.EnableKeyword("_NORMALMAP");
                }
                if (glacialMat.HasProperty("_BaseColor")) glacialMat.SetColor("_BaseColor", tint);
                else glacialMat.color = tint;
                if (glacialMat.HasProperty("_Metallic")) glacialMat.SetFloat("_Metallic", metallic);
                if (glacialMat.HasProperty("_Smoothness")) glacialMat.SetFloat("_Smoothness", smoothness);
                if (emitCrystal)
                {
                    glacialMat.EnableKeyword("_EMISSION");
                    if (glacialMat.HasProperty("_EmissionColor"))
                        glacialMat.SetColor("_EmissionColor", new Color(0.06f, 0.24f, 0.36f));
                }
                glacialMat.enableInstancing = true;
                _ownedGroundMaterials.Add(glacialMat);
                _groundMaterials[glacialKey] = glacialMat;
                return glacialMat;
            }

            string key = ground.ToString();
            if (_groundMaterials.TryGetValue(key, out var mat) && mat != null) return mat;

            mat = AAAVisualMaterialUpgrader.TryGetGroundPbrMaterial(ground);
            if (mat != null)
            {
                mat.enableInstancing = true;
                _groundMaterials[key] = mat;
                return mat;
            }

            mat = new Material(_baseLitTemplate);
            var tex = _art.GetGroundTexture(ground);
            mat.SetTexture("_BaseMap", tex);
            mat.SetColor("_BaseColor", Color.white);
            mat.SetFloat("_Smoothness", ground == GroundType.CrystalFloor ? 0.65f : 0.15f);
            mat.enableInstancing = true;

            if (ground == GroundType.LavaCrust)
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", new Color(1.4f, 0.35f, 0.05f));
            }
            else if (ground == GroundType.CrystalFloor)
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", new Color(0.08f, 0.25f, 0.38f));
            }

            _ownedGroundMaterials.Add(mat);
            _groundMaterials[key] = mat;
            return mat;
        }

        private Material GetSpriteCutoutMaterial(Texture2D tex)
        {
            string key = Unity67IdCompat.LegacyInstanceId(tex).ToString();
            if (_spriteMaterials.TryGetValue(key, out var mat)) return mat;

            mat = new Material(_cutoutTemplate);
            mat.SetTexture("_BaseMap", tex);
            mat.SetColor("_BaseColor", Color.white);
            mat.SetFloat("_Smoothness", 0.1f);
            mat.SetFloat("_AlphaClip", 1f);
            mat.SetFloat("_Cutoff", 0.4f);
            mat.SetFloat("_Cull", 0f);
            mat.EnableKeyword("_ALPHATEST_ON");
            mat.SetOverrideTag("RenderType", "TransparentCutout");
            mat.renderQueue = (int)RenderQueue.AlphaTest;
            _spriteMaterials[key] = mat;
            return mat;
        }

        private GameObject SpawnBillboard(string objName, Texture2D tex, Vector3 groundPos, float scale)
        {
            var quad = CreateMeshObject(objName, GetSharedUnitQuadMesh(), _entitiesRoot, GetSpriteCutoutMaterial(tex));
            quad.transform.position = groundPos + new Vector3(0f, scale * 0.5f, 0f);
            quad.transform.localScale = new Vector3(scale, scale, 1f);

            var mr = quad.GetComponent<MeshRenderer>();
            mr.shadowCastingMode = ShadowCastingMode.TwoSided;
            mr.receiveShadows = true;

            _dynamicObjects.Add(quad);
            return quad;
        }

        private void AttachUnitBars(Transform parent, CombatUnitState unit)
        {
            float hpPct = Mathf.Clamp01((float)unit.CurrentHp / Mathf.Max(1, unit.MaxHp));
            float ctPct = Mathf.Clamp01(unit.ChargeTime / 100f);

            CreateMiniBar(parent, "HP", new Vector3(0f, 0.62f, -0.02f), hpPct,
                unit.IsPlayerTeam ? new Color(0.2f, 0.9f, 0.35f) : new Color(0.95f, 0.25f, 0.25f));
            CreateMiniBar(parent, "CT", new Vector3(0f, 0.54f, -0.02f), ctPct,
                new Color(0.25f, 0.85f, 1.0f));
        }

        private void CreateMiniBar(Transform parent, string label, Vector3 localOffset, float fill, Color color)
        {
            var quadMesh = GetSharedUnitQuadMesh();
            var bg = CreateMeshObject(label + "_BG", quadMesh, parent, GetHighlightMaterial("bar_bg", new Color(0.05f, 0.05f, 0.08f, 0.9f)));
            bg.transform.localPosition = localOffset;
            bg.transform.localScale = new Vector3(0.75f, 0.06f, 1f);

            var fg = CreateMeshObject(label + "_FG", quadMesh, parent, GetHighlightMaterial($"bar_{color}", color));
            float width = Mathf.Max(0.02f, 0.72f * fill);
            fg.transform.localPosition = localOffset + new Vector3(-(0.72f - width) * 0.5f, 0f, -0.01f);
            fg.transform.localScale = new Vector3(width, 0.045f, 1f);
        }

        private void CreateHoverCursor()
        {
            var frameMesh = GetTerraNovaPropMesh(TnTileHighlightFramePath, fallbackFlatQuad: true);
            _hoverCursor = CreateMeshObject("HoverCursor", frameMesh, _highlightsRoot, GetHighlightMaterial("cursor", new Color(1f, 0.95f, 0.4f, 0.45f)));
            _hoverCursor.transform.localRotation = Quaternion.identity;
            _hoverCursor.transform.localScale = new Vector3(0.96f * TileScale, 1f, 0.96f * TileScale);
            _hoverCursor.SetActive(false);
        }

        private void RebuildHighlights(
            WorldGrid3D grid,
            TileCoord hoverTile,
            List<TileCoord> moveTiles,
            List<TileCoord> attackTiles,
            List<TileCoord> aoeTiles,
            bool showHoverCursor = false)
        {
            foreach (var hq in _highlightQuads) SafeDestroy(hq);
            _highlightQuads.Clear();

            if (_hoverCursor != null)
            {
                _hoverCursor.SetActive(showHoverCursor);
                if (showHoverCursor)
                {
                    float hy = GetWorldSurfaceY(grid, hoverTile.X, hoverTile.Z);
                    _hoverCursor.transform.position = TileToWorldPos(hoverTile.X, hoverTile.Z, hy + 0.03f);
                }
            }

            SpawnHighlightSet(grid, moveTiles, "move", new Color(0.20f, 0.65f, 1.0f, 0.42f), 0.02f);
            SpawnHighlightSet(grid, attackTiles, "atk", new Color(1.0f, 0.28f, 0.28f, 0.42f), 0.025f);
            SpawnHighlightSet(grid, aoeTiles, "aoe", new Color(1.0f, 0.80f, 0.15f, 0.60f), 0.035f);
        }

        private void SpawnHighlightSet(WorldGrid3D grid, List<TileCoord> coords, string key, Color color, float yOff)
        {
            if (coords == null || coords.Count == 0) return;
            var mat = GetHighlightMaterial(key, color);
            var frameMesh = GetTerraNovaPropMesh(TnTileHighlightFramePath, fallbackFlatQuad: true);

            foreach (var c in coords)
            {
                var q = CreateMeshObject($"TacticalTile_{key}", frameMesh, _highlightsRoot, mat);
                q.transform.localRotation = Quaternion.identity;
                q.transform.position = TileToWorldPos(c.X, c.Z, GetWorldSurfaceY(grid, c.X, c.Z) + yOff);
                q.transform.localScale = new Vector3(0.90f * TileScale, 1f, 0.90f * TileScale);
                _highlightQuads.Add(q);
            }
        }

        private Material GetHighlightMaterial(string key, Color color)
        {
            if (_highlightMaterials.TryGetValue(key, out var mat)) return mat;
            mat = new Material(_transparentTemplate);
            mat.SetColor("_BaseColor", color);
            mat.SetFloat("_Surface", 1f);
            mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            mat.SetInt("_ZWrite", 0);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", color * 1.15f);
            mat.renderQueue = (int)RenderQueue.Transparent;
            _highlightMaterials[key] = mat;
            return mat;
        }

        // DEFERRED(arch): Moving enemy profile/stat assignment (AttackRange, MoveSpeed, Senses, Statuses) into Core
        // ArenaCombat setup requires modifying Core files outside this task's ownership; left intact to preserve EditMode tests.
        private static void SyncArenaEnemiesToActivePlanetNativeMonsters(GameSession session, bool isWhitebox)
        {
            if (isWhitebox || session?.ArenaCombat?.Combatants == null || session.ActivePlanet == null) return;
            var nativeProfiles = MonsterBattleCatalog.GetProfilesForPlanet(session.ActivePlanet.PlanetId, preferBossFirst: true);
            if (nativeProfiles == null || nativeProfiles.Count == 0) return;

            int enemyIdx = 0;
            for (int i = 0; i < session.ArenaCombat.Combatants.Count; i++)
            {
                var c = session.ArenaCombat.Combatants[i];
                if (c == null || c.IsPlayerTeam || !c.IsAlive) continue;

                var existing = MonsterBattleCatalog.Get(c.MonsterProfileId);
                if (existing != null && string.Equals(existing.PlanetId, session.ActivePlanet.PlanetId, StringComparison.OrdinalIgnoreCase))
                {
                    enemyIdx++;
                    continue;
                }

                // Substitui perfis genéricos de vitrine pelos monstros 3D nativos do Planeta atual
                var pick = nativeProfiles[enemyIdx % nativeProfiles.Count];
                c.MonsterProfileId = pick.MonsterId;
                c.Name = pick.DisplayName;
                c.IsRangedArchetype = pick.IsRanged;
                c.AttackRange = pick.AttackRange;
                c.JumpHeight = pick.JumpHeight;
                c.MoveSpeedMetersPerSec = pick.MoveSpeed;
                c.MonsterFamily = pick.Family;
                c.HasTailSpikeFlail = pick.HasTailSpikeFlail;
                c.MonsterSenses = pick.Senses;
                if (pick.StartsFloatingPermanent && !c.HasStatus(StatusEffectType.Float))
                    c.Statuses.Add(new ActiveStatusEffect { Type = StatusEffectType.Float, RemainingSeconds = 9999f });
                enemyIdx++;
            }
        }

        private string ResolveFreeRoamArenaModelPath(FFXICombatant c, string leaderId, GameSession session = null)
        {
            if (!c.IsPlayerTeam)
            {
                var prof = MonsterBattleCatalog.Get(c.MonsterProfileId);
                if (prof != null && !string.IsNullOrEmpty(prof.ModelResourcePath))
                    return prof.ModelResourcePath;
                return "Models/Monsters/monster_abyssal_paladin";
            }
            if (session != null)
            {
                var matched = FindSquadUnitById(session, c.UnitId, c.UnitId == leaderId);
                if (matched != null)
                {
                    ResolveLiveHeroModelAndProfile(session, matched, out string resolvedModel, out _);
                    if (!string.IsNullOrWhiteSpace(resolvedModel) && Resources.Load<GameObject>(resolvedModel) != null)
                        return resolvedModel;
                }
            }
            if (c.UnitId == leaderId) return GameSettingsManager.GetHeroModelResourcePath();
            if (!string.IsNullOrEmpty(c.VisualModelResourcePath)) return c.VisualModelResourcePath;
            if (c.UnitId.Contains("tank")) return "Models/Characters/Legendaries/Legendary_02_ValeriusKorr";
            if (c.UnitId.Contains("dd")) return "Models/Characters/Legendaries/Legendary_07_KieranAshvale";
            if (c.UnitId.Contains("healer")) return "Models/Characters/Legendaries/Legendary_01_AngelicaSolis";
            if (c.UnitId.Contains("burster")) return "Models/Characters/Classes/Class_17_TecelaNeon";
            return "Models/Characters/Hero_Male_Base";
        }

        private static string ResolveFreeRoamArenaProfileId(FFXICombatant c, string leaderId)
        {
            if (c == null) return "hero_prince_anu";
            if (c.UnitId == leaderId) return GameSettingsManager.GetActiveHeroProfileId();
            string uid = (c.UnitId ?? "").ToLowerInvariant();
            if (uid.Contains("tank")) return "grao_arquiteto_lamina";
            if (uid.Contains("dd")) return "mercenario_dimensional";
            if (uid.Contains("healer")) return "paladina_solar";
            if (uid.Contains("burster")) return "tecela_neon";
            if (!string.IsNullOrEmpty(c.VisualModelResourcePath))
            {
                string vp = c.VisualModelResourcePath.ToLowerInvariant();
                if (vp.Contains("angelica")) return "paladina_solar";
                if (vp.Contains("valerius")) return "grao_arquiteto_lamina";
                if (vp.Contains("dante")) return "engenheiro_balistico";
                if (vp.Contains("lucien")) return "inquisidor_psionico";
                if (vp.Contains("nyra")) return "hibrida_draconica";
                if (vp.Contains("rhea")) return "quebradora_sistemas";
                if (vp.Contains("kieran")) return "mercenario_dimensional";
                if (vp.Contains("selene") || vp.Contains("noxian")) return "gemeos_anomalia";
                if (vp.Contains("darian")) return "corsario_estelar";
                if (vp.Contains("tecela")) return "tecela_neon";
            }
            return uid;
        }

        private static CombatUnitState FindSquadUnitById(GameSession session, string unitId, bool fallbackLeader)
        {
            if (session?.PlayerSquad == null || session.PlayerSquad.Count == 0) return null;
            for (int i = 0; i < session.PlayerSquad.Count; i++)
            {
                var u = session.PlayerSquad[i];
                if (u != null && string.Equals(u.UnitId, unitId, StringComparison.OrdinalIgnoreCase))
                    return u;
            }
            return fallbackLeader ? session.PlayerSquad[0] : null;
        }

        private const float ArenaElevationVisualScale = 0.65f;

        private float ComputeArenaWorldY(WorldGrid3D grid, float wx, float wz, float elevationY)
        {
            float baseY = _isWhiteboxSandboxMode ? 0f : GetWorldSurfaceY(grid, Mathf.RoundToInt(wx), Mathf.RoundToInt(wz));
            return baseY + elevationY * ArenaElevationVisualScale;
        }

        private void EnsureWhiteboxMaterials()
        {
            if (_whiteboxFloorMat == null)
            {
                _whiteboxFloorMat = new Material(_baseLitTemplate);
                _whiteboxFloorMat.SetColor("_BaseColor", new Color(0.95f, 0.96f, 0.98f, 1f));
                _whiteboxFloorMat.SetFloat("_Smoothness", 0.14f);
            }
            if (_whiteboxCubeMat == null)
            {
                _whiteboxCubeMat = new Material(_baseLitTemplate);
                _whiteboxCubeMat.SetColor("_BaseColor", new Color(0.90f, 0.92f, 0.96f, 1f));
                _whiteboxCubeMat.SetFloat("_Smoothness", 0.22f);
            }
            if (_whiteboxRampMat == null)
            {
                _whiteboxRampMat = new Material(_baseLitTemplate);
                _whiteboxRampMat.SetColor("_BaseColor", new Color(0.82f, 0.86f, 0.92f, 1f));
                _whiteboxRampMat.SetFloat("_Smoothness", 0.18f);
            }
            if (_whiteboxGridLineMat == null)
            {
                _whiteboxGridLineMat = new Material(_baseLitTemplate);
                _whiteboxGridLineMat.SetColor("_BaseColor", new Color(0.76f, 0.81f, 0.88f, 1f));
                _whiteboxGridLineMat.SetFloat("_Smoothness", 0.10f);
            }
        }

        private void BuildWhiteboxFloorAndGrid(RealTimeTacticalCombatEngine arena)
        {
            EnsureWhiteboxMaterials();

            // Grande piso branco limpo AAA (Cenário Branco de Testes)
            float floorSpan = (arena.ArenaRadius * 2f + 16f) * TileScale;
            var floorMesh = GetTerraNovaPropMesh(TnWhiteboxPath);
            var floor = CreateMeshObject("Bridge_WhiteboxFloor", floorMesh, _worldRoot, _whiteboxFloorMat);
            floor.transform.position = TileToWorldPos(arena.ArenaCenterX, arena.ArenaCenterZ, -0.20f);
            floor.transform.localScale = new Vector3(floorSpan, 0.20f, floorSpan);
            var fmr = floor.GetComponent<MeshRenderer>();
            fmr.receiveShadows = true;
            _dynamicObjects.Add(floor);

            // Todas as linhas de grade métricas (a cada 2m) combinadas em 1 única malha batcheada (zero chamadas extras!)
            int halfGrid = Mathf.CeilToInt(arena.ArenaRadius);
            float lineLen = halfGrid * 2f * TileScale;
            float halfLen = lineLen * 0.5f;
            float halfW = 0.0225f;
            float yLine = 0.012f;
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            void AddStrip(float x0, float z0, float x1, float z1)
            {
                int b = verts.Count;
                verts.Add(new Vector3(x0, yLine, z0));
                verts.Add(new Vector3(x0, yLine, z1));
                verts.Add(new Vector3(x1, yLine, z1));
                verts.Add(new Vector3(x1, yLine, z0));
                uvs.Add(new Vector2(0f, 0f)); uvs.Add(new Vector2(0f, 1f));
                uvs.Add(new Vector2(1f, 1f)); uvs.Add(new Vector2(1f, 0f));
                tris.Add(b); tris.Add(b + 1); tris.Add(b + 2);
                tris.Add(b); tris.Add(b + 2); tris.Add(b + 3);
            }
            float cxWorld = arena.ArenaCenterX * TileScale;
            float czWorld = arena.ArenaCenterZ * TileScale;
            for (int g = -halfGrid; g <= halfGrid; g += 2)
            {
                float gz = (arena.ArenaCenterZ + g) * TileScale;
                AddStrip(cxWorld - halfLen, gz - halfW, cxWorld + halfLen, gz + halfW);
                float gx = (arena.ArenaCenterX + g) * TileScale;
                AddStrip(gx - halfW, czWorld - halfLen, gx + halfW, czWorld + halfLen);
            }
            if (_whiteboxGridMesh == null)
                _whiteboxGridMesh = new Mesh { name = "Bridge_WhiteboxMetricGridMesh", indexFormat = IndexFormat.UInt32 };
            else
                _whiteboxGridMesh.Clear();
            _whiteboxGridMesh.SetVertices(verts);
            _whiteboxGridMesh.SetUVs(0, uvs);
            _whiteboxGridMesh.SetTriangles(tris, 0);
            _whiteboxGridMesh.RecalculateNormals();
            _whiteboxGridMesh.RecalculateBounds();
            var gridGo = CreateMeshObject("Bridge_WhiteboxMetricGrid", _whiteboxGridMesh, _worldRoot, _whiteboxGridLineMat);
            _dynamicObjects.Add(gridGo);
        }

        private void BuildClosedArenaBoundaryRing(WorldGrid3D grid, RealTimeTacticalCombatEngine arena)
        {
            var ringMat = GetHighlightMaterial("arena_boundary", _isWhiteboxSandboxMode
                ? new Color(0.18f, 0.56f, 0.92f, 0.78f)
                : new Color(0.20f, 0.88f, 1.0f, 0.72f));
            var pylonMesh = GetTerraNovaPropMesh(TnArenaBorderPylonPath);
            const int segs = 36;
            float r = arena.ArenaRadius;
            for (int i = 0; i < segs; i++)
            {
                float a = (i / (float)segs) * Mathf.PI * 2f;
                float wx = arena.ArenaCenterX + Mathf.Sin(a) * r;
                float wz = arena.ArenaCenterZ + Mathf.Cos(a) * r;
                float wy = _isWhiteboxSandboxMode ? 0f : GetWorldSurfaceY(grid, Mathf.RoundToInt(wx), Mathf.RoundToInt(wz));

                var seg = CreateMeshObject($"Bridge_ArenaBorder_{i}", pylonMesh, _worldRoot, ringMat);
                seg.transform.position = TileToWorldPos(wx, wz, wy);
                seg.transform.rotation = Quaternion.Euler(0f, a * Mathf.Rad2Deg, 0f);
                seg.transform.localScale = new Vector3((2f * Mathf.PI * r / segs) * TileScale * 0.96f, 0.24f, 0.18f);
                _dynamicObjects.Add(seg);
            }

            if (arena.TerrainMap != null)
                BuildArenaTerrainFeatures(grid, arena.TerrainMap);

            // F13 — Limites naturais monumentais (árvores colossais e rochas transcendendo a altura da câmera)
            // Em mapas reais de monstros (fora da Arena Branca clean), cerca 360° o horizonte!
            if (!_isWhiteboxSandboxMode)
            {
                Vector3 arenaCenterWorld = TileToWorldPos(arena.ArenaCenterX, arena.ArenaCenterZ, 0f);
                float playableRadiusWorld = arena.ArenaRadius * TileScale;
                float camHeight = Camera.main != null ? Mathf.Max(14.5f, Camera.main.transform.position.y) : 14.5f;
                LastBoundaryReport = ScenarioMonumentalBoundaryBuilder.BuildPerimeter(
                    _worldRoot,
                    arenaCenterWorld,
                    playableRadiusWorld,
                    0f,
                    camHeight,
                    _dynamicObjects,
                    seed: 1337);
            }
        }

        private void BuildArenaTerrainFeatures(WorldGrid3D grid, ArenaTerrainMap terrainMap)
        {
            _waterController?.ResetZones();
            if (grid != null)
            {
                _activeBiome = grid.Biome;
                _activeWaterPreset = ResolveWaterPresetForBiome(grid.Biome);
                _waterController?.SetColorPreset(_activeWaterPreset);
            }
            RealisticWaterSurfaceLibrary.EnsureCameraWaterFeatures(Camera.main);
            if (terrainMap.IsWhiteboxSandbox)
                EnsureWhiteboxMaterials();

            bool isGlacialArena = _activeBiome == PlanetBiome.Glacial;
            var plateauMat = terrainMap.IsWhiteboxSandbox
                ? _whiteboxCubeMat
                : isGlacialArena
                    ? CreateTacticalObsidianMat("arena_plateau_glacial", new Color(0.16f, 0.30f, 0.44f, 0.96f), 0.32f, 0.62f)
                    : CreateTacticalObsidianMat("arena_plateau_obsidian", new Color(0.08f, 0.11f, 0.16f, 0.96f), 0.55f, 0.45f);
            var rampMat = terrainMap.IsWhiteboxSandbox
                ? _whiteboxRampMat
                : isGlacialArena
                    ? CreateTacticalObsidianMat("arena_ramp_glacial", new Color(0.22f, 0.40f, 0.56f, 0.94f), 0.28f, 0.58f)
                    : CreateTacticalObsidianMat("arena_ramp_obsidian", new Color(0.12f, 0.17f, 0.24f, 0.94f), 0.50f, 0.42f);
            Material waterMat = null;
            var pitMat = GetHighlightMaterial("arena_pit", terrainMap.IsWhiteboxSandbox
                ? new Color(0.45f, 0.48f, 0.56f, 0.88f)
                : new Color(0.10f, 0.12f, 0.20f, 0.85f));

            var blockMesh = GetTerraNovaPropMesh(TnWhiteboxPath);
            var padMesh = GetTerraNovaPropMesh(TnBasePadPath, fallbackFlatQuad: true);
            var roundDaisMesh = GetTerraNovaPropMesh(TnArenaPlateauRoundPath, fallbackRoundDais: true);
            var rampMesh = GetTerraNovaPropMesh(TnArenaRampPath);
            var waterTileMesh = GetTerraNovaPropMesh(TnTileWaterPath);

            foreach (var zne in terrainMap.Zones)
            {
                float baseY = _isWhiteboxSandboxMode ? 0f : GetWorldSurfaceY(grid, Mathf.RoundToInt(zne.CenterX), Mathf.RoundToInt(zne.CenterZ));
                if (zne.Kind == ArenaTerrainZoneKind.HighGroundPlateau)
                {
                    float visH = Mathf.Max(0.4f, zne.ElevationY * ArenaElevationVisualScale);
                    if (zne.IsBoxShape)
                    {
                        float sx = zne.HalfSizeX * 2f * TileScale;
                        float sz = zne.HalfSizeZ * 2f * TileScale;

                        var hill = CreateMeshObject($"Bridge_CubeHill_{zne.ZoneId}", blockMesh, _worldRoot, plateauMat);
                        hill.transform.position = TileToWorldPos(zne.CenterX, zne.CenterZ, baseY);
                        hill.transform.localScale = new Vector3(sx, visH, sz);
                        hill.GetComponent<MeshRenderer>().receiveShadows = true;
                        _dynamicObjects.Add(hill);

                        // Faixa superior clean codificada por altura (+1.2m verde, +1.8m azul, +3.0m dourado, +4.5m laranja!)
                        Color rimCol = zne.ElevationY >= 4.0f ? new Color(0.95f, 0.42f, 0.22f, 0.92f)
                            : zne.ElevationY >= 2.8f ? new Color(0.95f, 0.78f, 0.22f, 0.92f)
                            : zne.ElevationY >= 1.6f ? new Color(0.24f, 0.66f, 0.96f, 0.92f)
                            : new Color(0.26f, 0.82f, 0.62f, 0.92f);
                        var rim = CreateMeshObject($"Bridge_CubeHillRim_{zne.ZoneId}", padMesh, _worldRoot, GetHighlightMaterial($"cube_rim_{zne.ZoneId}", rimCol));
                        rim.transform.position = TileToWorldPos(zne.CenterX, zne.CenterZ, baseY + visH);
                        rim.transform.localScale = new Vector3(sx * 1.015f, 0.75f, sz * 1.015f);
                        _dynamicObjects.Add(rim);
                    }
                    else
                    {
                        float diam = zne.Radius * 2f * TileScale;
                        var dais = CreateMeshObject($"Bridge_Plateau_{zne.ZoneId}", roundDaisMesh, _worldRoot, plateauMat);
                        dais.transform.position = TileToWorldPos(zne.CenterX, zne.CenterZ, baseY);
                        dais.transform.localScale = new Vector3(diam, visH, diam);
                        dais.GetComponent<MeshRenderer>().receiveShadows = true;
                        _dynamicObjects.Add(dais);

                        // Borda holográfica VAZADA ciano ao redor do topo do platô (elimina o tampão amarelo chapado!)
                        var rimGo = CreateHollowRingObject(
                            $"Bridge_PlateauRim_{zne.ZoneId}",
                            zne.Radius * TileScale * 0.98f,
                            0.10f,
                            new Color(0.18f, 0.88f, 1.0f, 0.88f),
                            48);
                        rimGo.transform.SetParent(_worldRoot, false);
                        rimGo.transform.position = TileToWorldPos(zne.CenterX, zne.CenterZ, baseY + visH + 0.05f);
                        _dynamicObjects.Add(rimGo);
                    }
                }
                else if (zne.Kind == ArenaTerrainZoneKind.AccessRamp)
                {
                    Vector3 p0 = TileToWorldPos(zne.RampStartX, zne.RampStartZ, ComputeArenaWorldY(grid, zne.RampStartX, zne.RampStartZ, zne.RampStartY));
                    Vector3 p1 = TileToWorldPos(zne.RampEndX, zne.RampEndZ, ComputeArenaWorldY(grid, zne.RampEndX, zne.RampEndZ, zne.RampEndY));
                    Vector3 delta = p1 - p0;
                    float len = Mathf.Max(0.2f, delta.magnitude);

                    var ramp = CreateMeshObject($"Bridge_Ramp_{zne.ZoneId}", rampMesh, _worldRoot, rampMat);
                    ramp.transform.position = (p0 + p1) * 0.5f - new Vector3(0f, 0.16f, 0f);
                    if (delta.sqrMagnitude > 0.001f)
                        ramp.transform.rotation = Quaternion.LookRotation(delta.normalized, Vector3.up);
                    ramp.transform.localScale = new Vector3(zne.RampHalfWidth * 2f * TileScale, 0.16f, len);
                    _dynamicObjects.Add(ramp);
                }
                else if (zne.Kind == ArenaTerrainZoneKind.WaterPool)
                {
                    if (_waterController != null)
                    {
                        Vector3 waterCenter = TileToWorldPos(zne.CenterX, zne.CenterZ, baseY + 0.05f);
                        _waterController.BuildRealisticWaterPool(
                            _worldRoot,
                            zne.ZoneId,
                            waterCenter,
                            baseY + 0.05f,
                            zne.IsBoxShape,
                            zne.HalfSizeX * TileScale,
                            zne.HalfSizeZ * TileScale,
                            zne.Radius * TileScale,
                            _dynamicObjects);
                    }
                    else
                    {
                        if (waterMat == null)
                        {
                            waterMat = RealisticWaterSurfaceLibrary.LoadUnifiedShader() != null
                                ? RealisticWaterSurfaceLibrary.CreateWaterMaterial(_activeWaterPreset, "arena_water_unified", useUvEdgeFallback: true)
                                : GetHighlightMaterial("arena_water", new Color(0.10f, 0.68f, 0.98f, 0.58f));
                        }
                        var waterObj = CreateMeshObject(
                            $"Bridge_Water_{zne.ZoneId}",
                            zne.IsBoxShape ? waterTileMesh : roundDaisMesh,
                            _worldRoot,
                            waterMat);
                        waterObj.transform.position = TileToWorldPos(zne.CenterX, zne.CenterZ, baseY);
                        waterObj.transform.localScale = zne.IsBoxShape
                            ? new Vector3(zne.HalfSizeX * 2f * TileScale, 0.06f, zne.HalfSizeZ * 2f * TileScale)
                            : new Vector3(zne.Radius * 2f * TileScale, 0.06f, zne.Radius * 2f * TileScale);
                        _dynamicObjects.Add(waterObj);
                    }
                }
                else if (zne.Kind == ArenaTerrainZoneKind.LowGroundPit)
                {
                    var pit = CreateMeshObject(
                        $"Bridge_Pit_{zne.ZoneId}",
                        zne.IsBoxShape ? blockMesh : roundDaisMesh,
                        _worldRoot,
                        pitMat);
                    pit.transform.position = TileToWorldPos(zne.CenterX, zne.CenterZ, baseY);
                    pit.transform.localScale = zne.IsBoxShape
                        ? new Vector3(zne.HalfSizeX * 2f * TileScale, 0.04f, zne.HalfSizeZ * 2f * TileScale)
                        : new Vector3(zne.Radius * 2f * TileScale, 0.04f, zne.Radius * 2f * TileScale);
                    _dynamicObjects.Add(pit);
                }
            }
        }

        /// <summary>
        /// Sincroniza continuamente (60 FPS) posições 360° (incluindo elevação 3D real nos Platôs/Rampas!) na Arena Livre FFXI+FFT!
        /// </summary>
        public void UpdateFreeRoamArenaTransforms(GameSession session, float dt)
        {
            if (session == null || session.ArenaCombat == null || _arenaCombatantObjects.Count == 0) return;
            var grid = session.ActiveGrid;
            TickArenaDeferredActions();

            // Drena eventos de ações/habilidades dos monstros -> dispara animações 3D (Attack/Skill/Hit/Death) + VFX AAA!
            var evList = session.ArenaCombat.PendingMonsterActionEvents;
            for (int i = 0; i < evList.Count; i++)
            {
                var ev = evList[i];
                if (_arenaMonsterAnimators.TryGetValue(ev.MonsterUnitId, out var mAnim) && mAnim != null)
                {
                    // Morto por um golpe que ainda não conectou: a animação de morte espera o quadro do impacto
                    if (ev.AnimationClip == "Death")
                    {
                        if (ArenaHpDisplay.PendingOf(ev.MonsterUnitId) > 0)
                            _arenaHeldDeaths.Add(ev.MonsterUnitId);
                        else if (!string.IsNullOrEmpty(ev.MonsterUnitId) && _arenaDeathAnimTriggered.Add(ev.MonsterUnitId))
                            mAnim.TriggerAction(ev.AnimationClip);
                    }
                    else
                        mAnim.TriggerAction(ev.AnimationClip);
                }

                if (_combatUnitPositions.TryGetValue(ev.MonsterUnitId, out var srcPos))
                {
                    Vector3 srcForward = (_arenaCombatantObjects.TryGetValue(ev.MonsterUnitId, out var srcGo) && srcGo != null)
                        ? srcGo.transform.forward
                        : Vector3.forward;
                    Vector3 dstPos = (!string.IsNullOrEmpty(ev.TargetUnitId) && _combatUnitPositions.TryGetValue(ev.TargetUnitId, out var tPos))
                        ? tPos
                        : srcPos + srcForward * 2f;
                    MonsterSpellVfxAndTelegraphController.PlayMonsterCombatEvent(ev, srcPos, dstPos, this);
                }
            }
            evList.Clear();

            // Drena eventos de movimento & combate do Líder e de TODOS os Aliados da Party (1–5) na Arena 360°!
            var charEvents = session.ArenaCombat.PendingCharacterMotionEvents;
            for (int i = 0; i < charEvents.Count; i++)
            {
                var ce = charEvents[i];
                if (!_combatUnitAnimators.TryGetValue(ce.UnitId, out var uAnim) || uAnim == null) continue;
                Vector3 targetPos = (!string.IsNullOrEmpty(ce.TargetUnitId) && _combatUnitPositions.TryGetValue(ce.TargetUnitId, out var tp))
                    ? tp
                    : TileToWorldPos(ce.SourceX, ce.SourceZ, 0f);

                switch (ce.Kind)
                {
                    case CharacterMotionEventKind.AutoAttack:
                        PlayArenaCycleAutoAttack(session, ce.UnitId, uAnim, targetPos);
                        break;
                    case CharacterMotionEventKind.WeaponSkill:
                        uAnim.PlaySkillChoreography(!string.IsNullOrEmpty(ce.SkillOrActionId) ? ce.SkillOrActionId : "skill_basic_strike", targetPos);
                        break;
                    case CharacterMotionEventKind.MagicCast:
                        uAnim.PlaySkillChoreography(!string.IsNullOrEmpty(ce.SkillOrActionId) ? ce.SkillOrActionId : "arc_fire", targetPos);
                        break;
                    case CharacterMotionEventKind.Jump:
                        uAnim.TriggerJump(isRunning: true);
                        break;
                    case CharacterMotionEventKind.HitReceived:
                        uAnim.TriggerDirectionalHit(targetPos);
                        break;
                    case CharacterMotionEventKind.Dodge:
                        uAnim.TriggerDodge();
                        break;
                    case CharacterMotionEventKind.Block:
                        uAnim.TriggerActionAnimation(HeroMotionState.BlockReactLarge, 0.55f);
                        break;
                    case CharacterMotionEventKind.Death:
                        if (string.IsNullOrEmpty(ce.UnitId) || _arenaDeathAnimTriggered.Add(ce.UnitId))
                            uAnim.TriggerDeath();
                        break;
                }
            }
            charEvents.Clear();

            // Drena e exibe todos os números de dano/cura/esquiva coloridos por tipo de dano subindo na Arena 360°!
            DrainArenaDamagePopups(session);

            // Sincroniza Entidades Persistentes de Campo (GroundField, FloatingOrb), Raios Fractais e Luzes Dinâmicas!
            if (_fieldEntityController != null)
            {
                _fieldEntityController.SyncWithEngine(
                    session.ArenaCombat,
                    (ax, az, ay) => TileToWorldPos(ax, az, ComputeArenaWorldY(grid, ax, az, ay)),
                    uid =>
                    {
                        if (!string.IsNullOrEmpty(uid) && _combatUnitAnimators.TryGetValue(uid, out var anim) && anim != null)
                            return anim.GetSkillMuzzleWorldPosition();
                        return _combatUnitPositions.TryGetValue(uid ?? "", out var upos) ? upos + Vector3.up * 1.1f : (Vector3?)null;
                    },
                    dt);
            }

            foreach (var c in session.ArenaCombat.Combatants)
            {
                if (!_arenaCombatantObjects.TryGetValue(c.UnitId, out var go) || go == null) continue;
                if (!ArenaHpDisplay.IsDisplayedAlive(c)) // morte (anim/sangue/sumir) só no quadro do impacto do golpe
                {
                    if (!c.IsPlayerTeam && !string.IsNullOrEmpty(c.UnitId) && _arenaDeathFluidTriggered.Add(c.UnitId) && Application.isPlaying)
                    {
                        Vector3 deathPos = go.transform.position;
                        float floorY = ComputeArenaWorldY(grid, c.PositionX, c.PositionZ, 0f);
                        deathPos.y = floorY;
                        var mobProf = !string.IsNullOrEmpty(c.MonsterProfileId) ? MonsterBattleCatalog.Get(c.MonsterProfileId) : null;
                        var bestiary = !string.IsNullOrEmpty(c.MonsterProfileId) ? MonsterBestiaryCodex.GetMonster(c.MonsterProfileId) : null;
                        bool isBossMob = (mobProf != null && mobProf.IsPlanetBoss)
                            || (bestiary != null && (bestiary.IsBoss || bestiary.Rank == MonsterCombatRank.UniqueBoss));
                        bool isEliteMob = !isBossMob && bestiary != null && bestiary.Rank == MonsterCombatRank.General;
                        EnemyBloodFluidVfxController.EnsureForScene(gameObject.scene).TriggerDeathFluidExplosion(
                            deathPos,
                            isBossMob ? 3.2f : 1.95f,
                            c.MonsterProfileId,
                            c.Name,
                            isBoss: isBossMob,
                            isElite: isEliteMob,
                            hitDirection: Vector3.forward,
                            groundYSampler: (pt, defY) => ComputeArenaWorldY(grid, pt.x / TileScale, pt.z / TileScale, 0f),
                            assetHint: go.name);
                    }
                    if (_arenaMonsterAnimators.TryGetValue(c.UnitId, out var deadAnim) && deadAnim != null)
                    {
                        if (!string.IsNullOrEmpty(c.UnitId) && _arenaDeathAnimTriggered.Add(c.UnitId))
                            deadAnim.TriggerAction("Death");
                    }
                    else if (c.IsPlayerTeam && _combatUnitAnimators.TryGetValue(c.UnitId, out var deadHeroAnim) && deadHeroAnim != null)
                    {
                        if (!string.IsNullOrEmpty(c.UnitId) && _arenaDeathAnimTriggered.Add(c.UnitId))
                            deadHeroAnim.TriggerDeath();
                    }
                    else if (go.activeSelf)
                        go.SetActive(false);
                    continue;
                }

                float floatHover = c.HasStatus(StatusEffectType.Float) ? 1.0f : 0f;
                float cy = ComputeArenaWorldY(grid, c.PositionX, c.PositionZ, c.ElevationY + floatHover);
                Vector3 targetPos = TileToWorldPos(c.PositionX, c.PositionZ, cy);
                Vector3 prevPos = _arenaPrevPositions.TryGetValue(c.UnitId, out var pp) ? pp : go.transform.position;
                go.transform.position = Vector3.Lerp(go.transform.position, targetPos, Mathf.Clamp01(dt * 14f));
                Vector3 frameVel = dt > 0.0001f ? (go.transform.position - prevPos) / dt : Vector3.zero;
                _arenaPrevPositions[c.UnitId] = go.transform.position;

                if (go.name.StartsWith("Blender_", StringComparison.Ordinal))
                {
                    Quaternion desiredRot = Quaternion.Euler(0f, c.FacingYawDeg, 0f);
                    go.transform.rotation = Quaternion.Slerp(go.transform.rotation, desiredRot, Mathf.Clamp01(dt * 12f));
                }
                if (c.IsPlayerTeam && _combatUnitAnimators.TryGetValue(c.UnitId, out var heroAnim) && heroAnim != null)
                {
                    heroAnim.UpdateArenaCombatLocomotion(frameVel, c.FacingYawDeg, cy, dt);
                }
                else if (!c.IsPlayerTeam && _arenaMonsterAnimators.TryGetValue(c.UnitId, out var mobAnim) && mobAnim != null)
                {
                    // passada casada à velocidade real + Walk ao contrário quando recua (sem moonwalk)
                    mobAnim.SetLocomotion(c.MovedThisTick || frameVel.sqrMagnitude > 0.04f ? frameVel : Vector3.zero, go.transform.forward);
                }
                _combatUnitPositions[c.UnitId] = go.transform.position;
                if (c.UnitId == session.ArenaLeaderUnitId && _waterController != null)
                {
                    _waterController.TickWaterInteraction(go.transform.position, dt);
                }
            }

            UpdateArenaTargetSelectionRing(session, dt);
        }

        private GameObject _arenaTargetRing;
        private float _arenaTargetRingPulseClock;

        public GameObject GetArenaCombatantObject(string unitId)
        {
            if (string.IsNullOrEmpty(unitId)) return null;
            return _arenaCombatantObjects.TryGetValue(unitId, out var go) ? go : null;
        }

        public GameObject GetArenaTargetRing() => _arenaTargetRing;

        private static void GroundCombatantModelToSurface(GameObject go, float surfaceY, bool isMonster)
        {
            if (go == null) return;
            var renderers = go.GetComponentsInChildren<Renderer>(true);
            if (renderers == null || renderers.Length == 0) return;

            bool hasBounds = false;
            Bounds total = default;
            for (int i = 0; i < renderers.Length; i++)
            {
                var r = renderers[i];
                if (r == null || r is ParticleSystemRenderer || r is TrailRenderer) continue;
                if (!hasBounds) { total = r.bounds; hasBounds = true; }
                else total.Encapsulate(r.bounds);
            }
            if (!hasBounds) return;

            float deltaY = surfaceY - total.min.y;
            // Ajusta apenas desvios razoáveis de pivô (evita deslocar monstros voadores intencionais)
            if (Mathf.Abs(deltaY) > 0.02f && Mathf.Abs(deltaY) < (isMonster ? 2.8f : 1.5f))
            {
                Vector3 p = go.transform.position;
                p.y += deltaY;
                go.transform.position = p;
            }
        }

        private static void AttachArenaClickCollider(GameObject go, string unitId, bool isPlayerTeam)
        {
            if (go == null || string.IsNullOrEmpty(unitId)) return;
            var clickTag = go.GetComponent<ArenaCombatantClickTag>() ?? go.AddComponent<ArenaCombatantClickTag>();
            clickTag.UnitId = unitId;
            clickTag.IsPlayerTeam = isPlayerTeam;

            var col = go.GetComponent<CapsuleCollider>();
            if (col == null) col = go.AddComponent<CapsuleCollider>();

            float height = isPlayerTeam ? 2.1f : 2.8f;
            float radius = isPlayerTeam ? 0.65f : 1.15f;
            var renderers = go.GetComponentsInChildren<Renderer>(true);
            bool hasBounds = false;
            Bounds total = default;
            for (int i = 0; i < renderers.Length; i++)
            {
                var r = renderers[i];
                if (r == null || r is ParticleSystemRenderer || r is TrailRenderer) continue;
                if (!hasBounds) { total = r.bounds; hasBounds = true; }
                else total.Encapsulate(r.bounds);
            }
            if (hasBounds)
            {
                float invScale = Mathf.Max(0.15f, go.transform.lossyScale.y);
                height = Mathf.Clamp(total.size.y / invScale, 1.8f, 4.6f);
                radius = Mathf.Clamp(Mathf.Max(total.size.x, total.size.z) * 0.55f / invScale, isPlayerTeam ? 0.55f : 0.95f, 2.2f);
            }

            col.center = new Vector3(0f, height * 0.5f, 0f);
            col.height = height;
            col.radius = radius;
            col.isTrigger = false;
        }

        private readonly Dictionary<string, Material> _tacticalObsidianMats = new Dictionary<string, Material>();

        private Material CreateTacticalObsidianMat(string cacheKey, Color baseColor, float metallic, float smoothness)
        {
            if (_tacticalObsidianMats.TryGetValue(cacheKey, out var cached) && cached != null)
                return cached;
            Material mat;
            if (_baseLitTemplate != null && !InteractableVisualGuard.IsErrorShader(_baseLitTemplate.shader))
            {
                mat = new Material(_baseLitTemplate);
            }
            else
            {
                var shader = Shader.Find("Universal Render Pipeline/Lit")
                          ?? Shader.Find("Universal Render Pipeline/Unlit")
                          ?? Shader.Find("Sprites/Default");
                mat = new Material(shader);
            }
            mat.color = baseColor;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", baseColor);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            mat.enableInstancing = true;
            _tacticalObsidianMats[cacheKey] = mat;
            return mat;
        }

        private Material GetCachedRingMaterial(Color color)
        {
            string key = $"ring_{color.r:F2}_{color.g:F2}_{color.b:F2}_{color.a:F2}";
            if (_ringMaterials.TryGetValue(key, out var cached) && cached != null)
                return cached;
            Material mat;
            if (_transparentTemplate != null && !InteractableVisualGuard.IsErrorShader(_transparentTemplate.shader))
            {
                mat = new Material(_transparentTemplate);
            }
            else
            {
                var shader = Shader.Find("Universal Render Pipeline/Unlit")
                          ?? Shader.Find("Sprites/Default")
                          ?? Shader.Find("Unlit/Color");
                mat = new Material(shader);
            }
            mat.color = color;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            _ringMaterials[key] = mat;
            return mat;
        }

        private GameObject CreateHollowRingObject(string name, float radius, float lineWidth, Color color, int segments = 48)
        {
            var go = new GameObject(name);
            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = false;
            lr.loop = true;
            lr.positionCount = segments;
            lr.startWidth = lineWidth;
            lr.endWidth = lineWidth;
            lr.alignment = LineAlignment.TransformZ;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
            go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);

            lr.sharedMaterial = GetCachedRingMaterial(color);
            lr.startColor = color;
            lr.endColor = color;

            for (int i = 0; i < segments; i++)
            {
                float a = (i / (float)segments) * Mathf.PI * 2f;
                lr.SetPosition(i, new Vector3(Mathf.Cos(a) * radius, Mathf.Sin(a) * radius, 0f));
            }
            return go;
        }

        private void EnsureArenaTargetSelectionRing()
        {
            if (_arenaTargetRing != null) return;
            var root = new GameObject("Arena_TargetSelectionRing3D");
            root.transform.SetParent(_worldRoot, false);

            // Anel externo holográfico carmesim-dourado VAZADO (zero disco chapado!)
            var outer = CreateHollowRingObject("Arena_TargetRingOuter", 1.15f, 0.11f, new Color(1.0f, 0.30f, 0.16f, 0.96f), 48);
            outer.transform.SetParent(root.transform, false);

            // Anel interno fino dourado sci-fi
            var inner = CreateHollowRingObject("Arena_TargetRingInner", 0.92f, 0.055f, new Color(1.0f, 0.80f, 0.28f, 0.92f), 48);
            inner.transform.SetParent(root.transform, false);

            root.SetActive(false);
            _arenaTargetRing = root;
            _dynamicObjects.Add(root);
        }

        private void UpdateArenaTargetSelectionRing(GameSession session, float dt)
        {
            if (_arenaTargetRing == null) return;
            bool inArena = session != null &&
                           session.CurrentMode == GameModeState.FreeRoamArenaCombat &&
                           session.ArenaCombat != null;
            if (!inArena)
            {
                if (_arenaTargetRing.activeSelf) _arenaTargetRing.SetActive(false);
                PlanetDiscover.Presentation.UI.WorldOverheadVitalsAndTargetOverlay.ClearActiveSelectedTarget();
                return;
            }

            string tid = session.ArenaSelectedTargetId;
            var target = !string.IsNullOrEmpty(tid) ? session.ArenaCombat.Get(tid) : null;
            if (target == null || !ArenaHpDisplay.IsDisplayedAlive(target) || !_arenaCombatantObjects.TryGetValue(target.UnitId, out var tGo) || tGo == null)
            {
                if (_arenaTargetRing.activeSelf) _arenaTargetRing.SetActive(false);
                PlanetDiscover.Presentation.UI.WorldOverheadVitalsAndTargetOverlay.ClearActiveSelectedTarget();
                return;
            }

            // Ícone AAA de Alvo Selecionado acima do monstro selecionado na arena de Terra Nova
            float tHpPct = target.MaxHp > 0 ? Mathf.Clamp01((float)target.CurrentHp / target.MaxHp) : 0f;
            float tHeight = target.HasTailSpikeFlail ? 2.85f : 2.10f;
            float tDist = 0f;
            if (session.PlayerSquad != null && session.PlayerSquad.Count > 0 &&
                _arenaCombatantObjects.TryGetValue(session.PlayerSquad[0].UnitId, out var hGo) && hGo != null)
            {
                tDist = Vector3.Distance(hGo.transform.position, tGo.transform.position);
            }
            PlanetDiscover.Presentation.UI.WorldOverheadVitalsAndTargetOverlay.SetActiveSelectedTarget(
                tGo.transform,
                target.Name,
                Mathf.Max(1, target.Level),
                tHpPct,
                tHeight,
                tDist,
                isBossOrElite: target.HasTailSpikeFlail);

            bool showRing = CombatLogicSettings.Active == null || CombatLogicSettings.Active.ShowTargetGroundRing;
            if (!showRing)
            {
                if (_arenaTargetRing.activeSelf) _arenaTargetRing.SetActive(false);
                return;
            }

            if (!_arenaTargetRing.activeSelf) _arenaTargetRing.SetActive(true);
            _arenaTargetRingPulseClock += Mathf.Max(0.016f, dt);
            float pulse = 1.0f + Mathf.Sin(_arenaTargetRingPulseClock * 4.8f) * 0.07f;
            float baseScale = target.HasTailSpikeFlail ? 1.55f : 1.08f;
            _arenaTargetRing.transform.position = new Vector3(tGo.transform.position.x, tGo.transform.position.y + 0.08f, tGo.transform.position.z);
            _arenaTargetRing.transform.localScale = new Vector3(baseScale * pulse, 1f, baseScale * pulse);
            _arenaTargetRing.transform.rotation = Quaternion.Euler(0f, _arenaTargetRingPulseClock * 38f, 0f);
        }

        private static void SafeDestroy(UnityEngine.Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) Destroy(obj);
            else DestroyImmediate(obj);
        }

        private void OnDestroy()
        {
            SafeDestroy(_proceduralUnitQuadMesh);
            _proceduralUnitQuadMesh = null;
            SafeDestroy(_proceduralFlatQuadMesh);
            _proceduralFlatQuadMesh = null;
            SafeDestroy(_proceduralUnitBoxMesh);
            _proceduralUnitBoxMesh = null;
            SafeDestroy(_proceduralRoundDaisMesh);
            _proceduralRoundDaisMesh = null;
            SafeDestroy(_whiteboxGridMesh);
            _whiteboxGridMesh = null;

            foreach (var kv in _spriteMaterials) SafeDestroy(kv.Value);
            _spriteMaterials.Clear();
            foreach (var kv in _highlightMaterials) SafeDestroy(kv.Value);
            _highlightMaterials.Clear();
            foreach (var mat in _ownedGroundMaterials) SafeDestroy(mat);
            _ownedGroundMaterials.Clear();
            _groundMaterials.Clear();
            foreach (var kv in _tacticalObsidianMats) SafeDestroy(kv.Value);
            _tacticalObsidianMats.Clear();
            foreach (var kv in _ringMaterials) SafeDestroy(kv.Value);
            _ringMaterials.Clear();
            SafeDestroy(_whiteboxFloorMat); _whiteboxFloorMat = null;
            SafeDestroy(_whiteboxCubeMat); _whiteboxCubeMat = null;
            SafeDestroy(_whiteboxRampMat); _whiteboxRampMat = null;
            SafeDestroy(_whiteboxGridLineMat); _whiteboxGridLineMat = null;
            if (_ownsBaseLitTemplate) SafeDestroy(_baseLitTemplate);
            _baseLitTemplate = null;
            _tileSlotMaterials.Clear();
            _tileMeshCache.Clear();
            _terraNovaPropMeshCache.Clear();
            _arenaDeferredPopups.Clear();
            _arenaDeferredActions.Clear();
            _arenaHeldDeaths.Clear();
            _arenaImpactDeferFrame.Clear();
            _arenaImpactReleaseAt.Clear();
            _arenaDeathFluidTriggered.Clear();
            _arenaDeathAnimTriggered.Clear();
            ClearTrackedBaseBuildingVfx();
            BindSurfaceSession(null);
        }

        private void ClearDynamicObjects()
        {
            ClearTrackedBaseBuildingVfx();
            foreach (var go in _dynamicObjects) SafeDestroy(go);
            _dynamicObjects.Clear();
            _mothershipController?.ClearDynamicBuildingBindings();
            _hangarController?.ClearHangarBinding();
        }

        /// <summary>
        /// Drena eventos de dano/cura/esquiva da Arena Livre 360° e cria os números flutuantes coloridos por elemento!
        /// </summary>
        public int DrainArenaDamagePopups(GameSession session)
        {
            if (session == null || session.ArenaCombat == null) return 0;
            var popups = session.ArenaCombat.PendingDamagePopupEvents;
            if (CombatLogicSettings.Active != null && !CombatLogicSettings.Active.ShowDamagePopups)
            {
                popups.Clear();
                return 0;
            }
            int spawned = 0;
            // Golpe básico de ciclo cheio: o dano do motor sai no início do golpe; número, sangue e reação esperam o
            // quadro do impacto do clip do atacante (mesmo frame do evento AutoAttack).
            _arenaPopupWork.Clear();
            float nowT = Time.time;
            for (int k = 0; k < _arenaDeferredPopups.Count; )
            {
                if (_arenaDeferredPopups[k].At <= nowT)
                {
                    var de = _arenaDeferredPopups[k].Ev;
                    if (de != null && !de.IsHeal && !de.IsDodge && de.Amount > 0) ArenaHpDisplay.ReleasePending(de.TargetUnitId, de.Amount);
                    _arenaPopupWork.Add(de);
                    _arenaDeferredPopups.RemoveAt(k);
                }
                else k++;
            }
            for (int k = 0; k < popups.Count; k++)
            {
                var pe = popups[k];
                bool isBasicAttackPopup = pe != null
                    && !pe.IsHeal
                    && !pe.IsPoison
                    && string.IsNullOrEmpty(pe.SkillId)
                    && string.IsNullOrEmpty(pe.CustomLabel);
                if (isBasicAttackPopup
                    && !string.IsNullOrEmpty(pe.AttackerUnitId)
                    && _arenaImpactDeferFrame.TryGetValue(pe.AttackerUnitId, out var deferFrame) && deferFrame == Time.frameCount
                    && _arenaImpactReleaseAt.TryGetValue(pe.AttackerUnitId, out var releaseAt) && releaseAt > nowT)
                {
                    _arenaDeferredPopups.Add(new ArenaDeferredPopup { At = releaseAt, Ev = pe });
                    if (!pe.IsDodge && pe.Amount > 0) ArenaHpDisplay.AddPending(pe.TargetUnitId, pe.Amount); // barra cai no impacto
                }
                else
                    _arenaPopupWork.Add(pe);
            }
            popups.Clear();
            for (int i = 0; i < _arenaPopupWork.Count; i++)
            {
                var ev = _arenaPopupWork[i];
                if (ev == null) continue;
                Vector3 pos;
                if (!string.IsNullOrEmpty(ev.TargetUnitId) && _combatUnitPositions.TryGetValue(ev.TargetUnitId, out var trackedPos))
                {
                    pos = trackedPos;
                }
                else
                {
                    float y = ComputeArenaWorldY(session.ActiveGrid, ev.WorldX, ev.WorldZ, 0f);
                    pos = TileToWorldPos(ev.WorldX, ev.WorldZ, y);
                }
                var tgtC = !string.IsNullOrEmpty(ev.TargetUnitId) ? session.ArenaCombat.Get(ev.TargetUnitId) : null;
                bool targetIsPlayer = (tgtC != null && tgtC.IsPlayerTeam) || ev.TargetIsPlayerTeam;
                FloatingDamageNumberSystem.SpawnFromCombatEvent(pos, ev, targetIsPlayer);
                if (!ev.IsHeal && !ev.IsDodge && !ev.IsBlock && !ev.IsPoison && ev.Amount > 0)
                {
                    Vector3 attackerPos = (!string.IsNullOrEmpty(ev.AttackerUnitId) && _combatUnitPositions.TryGetValue(ev.AttackerUnitId, out var aPos))
                        ? aPos
                        : pos - Vector3.forward * 1.5f;
                    var bloodArch = (tgtC != null && !tgtC.IsPlayerTeam)
                        ? EnemyBloodFluidRules.ClassifyEnemy(tgtC.MonsterProfileId, tgtC.Name, tgtC.UnitId)
                        : EnemyBloodArchetype.HumanoidOrganic;
                    VisceralCombatImpactController.PlayStaggeredHitSequence(
                        pos, attackerPos, ev.Element,
                        isCritical: ev.IsCritical || ev.IsHeadshot,
                        spawnBlood: true,
                        intensity: (ev.IsCritical || ev.IsHeadshot) ? 1.25f : 0.95f,
                        bloodArchetype: bloodArch,
                        // hit-stop só nos golpes do líder controlado (ou nele): 5 aliados × 35 monstros não travam a tela
                        allowHitStop: !string.IsNullOrEmpty(session.ArenaLeaderUnitId)
                            && (ev.AttackerUnitId == session.ArenaLeaderUnitId || ev.TargetUnitId == session.ArenaLeaderUnitId));
                    if (tgtC != null && !tgtC.IsPlayerTeam && tgtC.IsAlive && Application.isPlaying)
                    {
                        EnemyBloodFluidVfxController.EnsureForScene(gameObject.scene).TriggerHitFluidSpray(
                            pos, 1.85f, tgtC.MonsterProfileId, tgtC.Name, pos - attackerPos,
                            isCritical: ev.IsCritical || ev.IsHeadshot,
                            targetKey: tgtC.UnitId != null ? tgtC.UnitId.GetHashCode() : 0,
                            groundYSampler: (pt, defY) => ComputeArenaWorldY(session.ActiveGrid, pt.x / TileScale, pt.z / TileScale, 0f),
                            assetHint: tgtC.UnitId);
                    }
                }
                spawned++;
            }
            popups.Clear();
            return spawned;
        }

        /// <summary>
        /// Drena eventos de dano/cura/esquiva do Combate Tático FFT / PvP e cria os números flutuantes coloridos por elemento!
        /// </summary>
        public int DrainTacticalCombatDamagePopups(GameSession session)
        {
            if (session == null || session.Combat == null) return 0;
            var popups = session.Combat.PendingDamagePopupEvents;
            int spawned = 0;
            for (int i = 0; i < popups.Count; i++)
            {
                var ev = popups[i];
                Vector3 pos;
                if (!string.IsNullOrEmpty(ev.TargetUnitId) && _combatUnitPositions.TryGetValue(ev.TargetUnitId, out var trackedPos))
                {
                    pos = trackedPos;
                }
                else
                {
                    float y = GetWorldSurfaceY(session.ActiveCombatOrSurfaceGrid, Mathf.RoundToInt(ev.WorldX), Mathf.RoundToInt(ev.WorldZ));
                    pos = TileToWorldPos(ev.WorldX, ev.WorldZ, y);
                }
                var tgtU = !string.IsNullOrEmpty(ev.TargetUnitId) ? session.Combat.Units.Find(u => u != null && u.UnitId == ev.TargetUnitId) : null;
                bool targetIsPlayer = (tgtU != null && tgtU.IsPlayerTeam) || ev.TargetIsPlayerTeam;
                FloatingDamageNumberSystem.SpawnFromCombatEvent(pos, ev, targetIsPlayer);
                if (!ev.IsHeal && !ev.IsDodge && !ev.IsBlock && !ev.IsPoison && ev.Amount > 0)
                {
                    Vector3 attackerPos = (!string.IsNullOrEmpty(ev.AttackerUnitId) && _combatUnitPositions.TryGetValue(ev.AttackerUnitId, out var aPos))
                        ? aPos
                        : pos - Vector3.forward * 1.5f;
                    var bloodArch = (tgtU != null && !tgtU.IsPlayerTeam)
                        ? EnemyBloodFluidRules.ClassifyEnemy(tgtU.MonsterSpeciesId, tgtU.Name, tgtU.UnitId)
                        : EnemyBloodArchetype.HumanoidOrganic;
                    VisceralCombatImpactController.PlayStaggeredHitSequence(
                        pos, attackerPos, ev.Element,
                        isCritical: ev.IsCritical || ev.IsHeadshot,
                        spawnBlood: true,
                        intensity: (ev.IsCritical || ev.IsHeadshot) ? 1.25f : 0.95f,
                        bloodArchetype: bloodArch);
                    if (tgtU != null && !tgtU.IsPlayerTeam && Application.isPlaying)
                    {
                        if (tgtU.CurrentHp <= 0 || tgtU.IsDowned)
                        {
                            var mobProf = !string.IsNullOrEmpty(tgtU.MonsterSpeciesId) ? MonsterBattleCatalog.Get(tgtU.MonsterSpeciesId) : null;
                            var bestiary = !string.IsNullOrEmpty(tgtU.MonsterSpeciesId) ? MonsterBestiaryCodex.GetMonster(tgtU.MonsterSpeciesId) : null;
                            bool isBoss = (bestiary != null && (bestiary.IsBoss || bestiary.Rank == MonsterCombatRank.UniqueBoss))
                                || (mobProf != null && mobProf.IsPlanetBoss);
                            bool isElite = !isBoss && bestiary != null && bestiary.Rank == MonsterCombatRank.General;
                            EnemyBloodFluidVfxController.EnsureForScene(gameObject.scene).TriggerDeathFluidExplosionByArchetype(
                                pos, isBoss ? 3.2f : 1.9f, bloodArch, isBoss: isBoss, isElite: isElite, hitDirection: pos - attackerPos,
                                groundYSampler: (pt, defY) => GetWorldSurfaceY(session.ActiveCombatOrSurfaceGrid, Mathf.RoundToInt(pt.x / TileScale), Mathf.RoundToInt(pt.z / TileScale)));
                        }
                        else
                        {
                            EnemyBloodFluidVfxController.EnsureForScene(gameObject.scene).TriggerHitFluidSpray(
                                pos, 1.85f, tgtU.MonsterSpeciesId, tgtU.Name, pos - attackerPos,
                                isCritical: ev.IsCritical || ev.IsHeadshot,
                                targetKey: tgtU.UnitId != null ? tgtU.UnitId.GetHashCode() : 0,
                                groundYSampler: (pt, defY) => GetWorldSurfaceY(session.ActiveCombatOrSurfaceGrid, Mathf.RoundToInt(pt.x / TileScale), Mathf.RoundToInt(pt.z / TileScale)));
                        }
                    }
                }
                spawned++;
            }
            popups.Clear();
            return spawned;
        }

        private void TickArenaDeferredActions()
        {
            for (int k = 0; k < _arenaHeldDeaths.Count; )
            {
                string id = _arenaHeldDeaths[k];
                if (ArenaHpDisplay.PendingOf(id) > 0) { k++; continue; }
                _arenaHeldDeaths.RemoveAt(k);
                if (_arenaMonsterAnimators.TryGetValue(id, out var dAnim) && dAnim != null
                    && !string.IsNullOrEmpty(id) && _arenaDeathAnimTriggered.Add(id))
                    dAnim.TriggerAction("Death");
            }
            float now = Time.time;
            for (int k = 0; k < _arenaDeferredActions.Count; )
            {
                if (_arenaDeferredActions[k].At <= now)
                {
                    var run = _arenaDeferredActions[k].Run;
                    _arenaDeferredActions.RemoveAt(k);
                    try { run?.Invoke(); } catch (System.Exception ex) { Debug.LogException(ex); }
                }
                else k++;
            }
        }

        /// <summary>Golpe básico de um herói da party na Arena 360° com as mesmas regras do herói do mapa (AttackTimingRules).</summary>
        private void PlayArenaCycleAutoAttack(GameSession session, string unitId, HeroAnimationController uAnim, Vector3 targetPos)
        {
            if (uAnim == null || string.IsNullOrEmpty(unitId)) return;
            float now = Time.time;
            float baseCycle = AttackSpeedRules.BaseIntervalSeconds / CombatTuning.BaseAttackSpeedMultiplier / CombatTuning.PlayerAttackSpeedMultiplier;
            float since = 99f;
            float cycle = baseCycle;
            if (_arenaLastAutoAttackAt.TryGetValue(unitId, out var last))
            {
                since = now - last;
                if (since < 3.0f) cycle = Mathf.Clamp(since, 0.45f, 2.6f); // ritmo real medido entre golpes (motor FFXI)
            }
            _arenaLastAutoAttackAt[unitId] = now;

            CombatUnitState unit = null;
            if (session?.PlayerSquad != null)
                for (int i = 0; i < session.PlayerSquad.Count; i++)
                    if (session.PlayerSquad[i] != null && session.PlayerSquad[i].UnitId == unitId) { unit = session.PlayerSquad[i]; break; }
            var wpnCtrl = uAnim.GetComponent<CharacterWeaponAttachmentController>() ?? uAnim.GetComponentInChildren<CharacterWeaponAttachmentController>();
            var profile = WeaponBasicAttackDynamics.ResolveForUnit(unit, wpnCtrl?.ActiveRightModelPath);

            int len = AttackTimingRules.BasicAttackChainLength;
            _arenaComboStep.TryGetValue(unitId, out var prevStep);
            int step = AttackTimingRules.NextComboStep(prevStep, since, cycle, len);
            _arenaComboStep[unitId] = step;
            bool finisher = AttackTimingRules.IsFinisher(step, len);
            uAnim.SyncBasicVisualComboStep(step - 1, len);
            string clip = KharDunWorldCombatController.ResolveWeaponAwareComboClip(uAnim, step, profile, out var st, unit?.EquippedWeaponId);
            var tempo = profile != null ? AttackTimingRules.TempoFor(profile.WeaponKind) : AttackTempoClass.Standard;
            float impact = AttackTimingRules.ImpactSecondsFor(cycle, baseCycle, tempo, finisher);
            float blend = since <= CombatFluidityRules.ComputeSafeComboWindowSeconds(cycle) ? HeroAnimationController.IntraComboBlendSeconds : 0.10f;
            var info = uAnim.PlayCycleAction(clip, st, impact, cycle, "arena_basic_" + (step + 1), targetPos, blend);
            if (unit != null && (profile == null || !profile.IsRanged) && SamuraiFlameBladeRules.ShouldUseSamuraiFlame(unit.ArcanaClassId))
                wpnCtrl?.TriggerVolumetricFlameSwing(SamuraiFlameBladeRules.ResolveForBasicStrike(step), Mathf.Max(0.36f, impact + 0.20f));
            if (!info.Valid)
            {
                uAnim.TriggerWeaponComboAttack(targetPos, CombatTuning.BaseAttackSpeedMultiplier * CombatTuning.PlayerAttackSpeedMultiplier);
                TrySpawnArenaRangedAutoAttackProjectile(session, unitId, uAnim, targetPos);
                return;
            }
            float releaseAt = now + info.ImpactSeconds;
            _arenaImpactDeferFrame[unitId] = Time.frameCount;
            _arenaImpactReleaseAt[unitId] = releaseAt;
            _arenaDeferredActions.Add(new ArenaDeferredAction
            {
                At = releaseAt,
                Run = () => { if (uAnim != null) TrySpawnArenaRangedAutoAttackProjectile(session, unitId, uAnim, targetPos); }
            });
        }

        private void TrySpawnArenaRangedAutoAttackProjectile(GameSession session, string unitId, HeroAnimationController uAnim, Vector3 targetPos)
        {
            if (session == null || uAnim == null || string.IsNullOrEmpty(unitId) || !Application.isPlaying) return;
            CombatUnitState unit = null;
            if (session.PlayerSquad != null)
            {
                for (int i = 0; i < session.PlayerSquad.Count; i++)
                {
                    if (session.PlayerSquad[i] != null && session.PlayerSquad[i].UnitId == unitId)
                    {
                        unit = session.PlayerSquad[i];
                        break;
                    }
                }
            }

            var wpnCtrl = uAnim.GetComponent<CharacterWeaponAttachmentController>() ?? uAnim.GetComponentInChildren<CharacterWeaponAttachmentController>();
            var profile = WeaponBasicAttackDynamics.ResolveForUnit(unit, wpnCtrl?.ActiveRightModelPath);
            if (profile == null || !profile.IsRanged) return;

            var runner = WeaponBasicProjectileRunner.EnsureFor(this);
            if (runner == null) return;

            Vector3 aimPoint = targetPos + Vector3.up * 1.15f;
            runner.LaunchWeaponBurst(
                profile,
                useOffHand => WeaponBasicProjectileRunner.ResolveWeaponLaunchOrigin(uAnim.transform, wpnCtrl, uAnim, profile, aimPoint, useOffHand),
                aimPoint,
                null,
                null);
        }

        private void RegisterTrackedBaseBuildingVfx(GameSession session, StructureOccupancy structure, GameObject spawned)
        {
            if (structure == null || spawned == null) return;
            bool isBaseHub = string.Equals(structure.BuildingId, BaseBuildingCatalog.HeadquartersId, StringComparison.OrdinalIgnoreCase);
            bool hasLinkedModule = BaseBuildingCatalog.TryGetUpgradeModuleForBuilding(structure.BuildingId, out var linkedModule);
            if (!isBaseHub && !hasLinkedModule) return;

            Bounds combined = new Bounds(spawned.transform.position, Vector3.zero);
            bool hasBounds = false;
            var renderers = spawned.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                var r = renderers[i];
                if (r == null) continue;
                if (!hasBounds) { combined = r.bounds; hasBounds = true; }
                else combined.Encapsulate(r.bounds);
            }

            float fallbackRadius = Mathf.Max(1.4f, Mathf.Max(structure.Width, structure.Height) * TileScale * 0.56f);
            float footprintRadius = hasBounds
                ? Mathf.Max(fallbackRadius, Mathf.Max(combined.extents.x, combined.extents.z) * 1.05f)
                : fallbackRadius;
            float height = hasBounds
                ? Mathf.Clamp(combined.size.y, 2.4f, 8.0f)
                : Mathf.Clamp(footprintRadius * 1.35f, 2.8f, 6.5f);
            Vector3 anchorPos = hasBounds
                ? new Vector3(combined.center.x, combined.min.y, combined.center.z)
                : spawned.transform.position;

            var rigHost = new GameObject($"BaseUpgradeVfxAnchor_{structure.BuildingId}");
            if (_entitiesRoot != null)
                rigHost.transform.SetParent(_entitiesRoot, true);
            rigHost.transform.position = anchorPos;
            rigHost.transform.rotation = Quaternion.identity;
            rigHost.transform.localScale = Vector3.one;
            rigHost.layer = spawned.layer;

            int initialLevel = 0;
            if (isBaseHub)
                initialLevel = session?.ActivePlanetConquestRecord?.ColonyLevel ?? 1;
            else if (hasLinkedModule)
                initialLevel = session?.Upgrades?.GetLevel(linkedModule) ?? 0;

            _trackedBaseBuildingVfx.Add(new TrackedBaseBuildingVfx
            {
                BuildingId = structure.BuildingId,
                Transform = spawned.transform,
                BaseLocalScale = spawned.transform.localScale,
                RigHost = rigHost,
                FootprintRadius = footprintRadius,
                Height = height,
                IsBaseHub = isBaseHub,
                HasLinkedModule = hasLinkedModule,
                LinkedModule = linkedModule,
                WasUpgrading = false,
                LastObservedLevel = initialLevel,
                PopAnimTimer = -1f,
                Rig = null
            });
        }

        private void ClearTrackedBaseBuildingVfx()
        {
            for (int i = 0; i < _trackedBaseBuildingVfx.Count; i++)
            {
                var entry = _trackedBaseBuildingVfx[i];
                if (entry == null) continue;
                if (entry.RigHost != null) SafeDestroy(entry.RigHost);
            }
            _trackedBaseBuildingVfx.Clear();
        }

        public void ForceRefreshBuildingUpgradeVfx()
        {
            _buildingVfxSyncTimer = BuildingVfxSyncIntervalSeconds;
            if (Application.isPlaying)
                SyncBaseBuildingUpgradeVfx();
        }

        private void Update()
        {
            if (_trackedBaseBuildingVfx.Count == 0 || _lastSurfaceSession == null) return;
            TickBaseBuildingPopAnimations(Time.unscaledDeltaTime);

            _buildingVfxSyncTimer += Time.unscaledDeltaTime;
            if (_buildingVfxSyncTimer < BuildingVfxSyncIntervalSeconds) return;
            _buildingVfxSyncTimer = 0f;
            SyncBaseBuildingUpgradeVfx();
        }

        private void TickBaseBuildingPopAnimations(float dt)
        {
            if (dt <= 0f) return;
            for (int i = _trackedBaseBuildingVfx.Count - 1; i >= 0; i--)
            {
                var entry = _trackedBaseBuildingVfx[i];
                if (entry == null || entry.Transform == null)
                {
                    if (entry?.RigHost != null) SafeDestroy(entry.RigHost);
                    _trackedBaseBuildingVfx.RemoveAt(i);
                    continue;
                }
                if (entry.PopAnimTimer < 0f) continue;

                entry.PopAnimTimer += dt;
                float u = entry.PopAnimTimer / BuildingPopAnimDurationSeconds;
                if (u >= 1f)
                {
                    entry.PopAnimTimer = -1f;
                    entry.Transform.localScale = entry.BaseLocalScale;
                }
                else
                {
                    float overshoot = 1f + 0.09f * Mathf.Sin(Mathf.PI * u);
                    entry.Transform.localScale = entry.BaseLocalScale * overshoot;
                }
            }
        }

        private void SyncBaseBuildingUpgradeVfx()
        {
            if (_lastSurfaceSession == null) return;
            bool isPaused = Time.timeScale <= 0.0001f;
            var activeRec = _lastSurfaceSession.ActivePlanetConquestRecord;
            var upgrades = _lastSurfaceSession.Upgrades;

            for (int i = _trackedBaseBuildingVfx.Count - 1; i >= 0; i--)
            {
                var entry = _trackedBaseBuildingVfx[i];
                if (entry == null || entry.Transform == null)
                {
                    if (entry?.RigHost != null) SafeDestroy(entry.RigHost);
                    _trackedBaseBuildingVfx.RemoveAt(i);
                    continue;
                }

                bool isUpgrading = false;
                float progress01 = 0f;
                int currentLevel = entry.LastObservedLevel;
                ConstructionVfxTheme theme = ConstructionVfxTheme.TerraNovaIndustrial;

                if (entry.IsBaseHub)
                {
                    theme = ConstructionVfxTheme.AnuGoldenCyan;
                    if (activeRec != null)
                    {
                        isUpgrading = activeRec.IsUpgrading;
                        progress01 = activeRec.UpgradeProgress01;
                        currentLevel = activeRec.ColonyLevel;
                    }
                }
                else if (entry.HasLinkedModule && upgrades != null)
                {
                    theme = ConstructionVfxTheme.TerraNovaIndustrial;
                    var order = upgrades.GetActiveUpgrade(entry.LinkedModule);
                    isUpgrading = order != null;
                    progress01 = order != null ? order.Progress01 : 0f;
                    currentLevel = upgrades.GetLevel(entry.LinkedModule);
                }

                if (isUpgrading)
                {
                    if (entry.RigHost == null)
                    {
                        entry.RigHost = new GameObject($"BaseUpgradeVfxAnchor_{entry.BuildingId}");
                        if (_entitiesRoot != null)
                            entry.RigHost.transform.SetParent(_entitiesRoot, true);
                        Bounds combined = new Bounds(entry.Transform.position, Vector3.zero);
                        bool hasBounds = false;
                        var renderers = entry.Transform.GetComponentsInChildren<Renderer>(true);
                        for (int ri = 0; ri < renderers.Length; ri++)
                        {
                            var r = renderers[ri];
                            if (r == null) continue;
                            if (!hasBounds) { combined = r.bounds; hasBounds = true; }
                            else combined.Encapsulate(r.bounds);
                        }
                        entry.RigHost.transform.position = hasBounds
                            ? new Vector3(combined.center.x, combined.min.y, combined.center.z)
                            : entry.Transform.position;
                        entry.RigHost.transform.rotation = Quaternion.identity;
                        entry.RigHost.transform.localScale = Vector3.one;
                        entry.RigHost.layer = entry.Transform.gameObject.layer;
                    }
                    if (entry.Rig == null)
                    {
                        entry.Rig = ConstructionUpgradeVfxRig.AttachOrGet(
                            entry.RigHost.transform,
                            entry.FootprintRadius,
                            entry.Height,
                            theme,
                            entry.Transform.gameObject.layer,
                            isUpgrade: true);
                    }
                    entry.Rig?.SetState(true, progress01, isUpgrade: true, isPaused: isPaused);
                }
                else if (entry.WasUpgrading)
                {
                    if (currentLevel > entry.LastObservedLevel)
                    {
                        if (entry.Rig == null && entry.RigHost != null)
                        {
                            entry.Rig = ConstructionUpgradeVfxRig.AttachOrGet(
                                entry.RigHost.transform,
                                entry.FootprintRadius,
                                entry.Height,
                                theme,
                                entry.Transform.gameObject.layer,
                                isUpgrade: true);
                        }
                        entry.Rig?.PlayCompletionBurst();
                        entry.PopAnimTimer = 0f;
                    }
                    else
                    {
                        entry.Rig?.SetState(false, 0f, isUpgrade: false, isPaused: false);
                    }
                }

                entry.WasUpgrading = isUpgrading;
                entry.LastObservedLevel = currentLevel;
            }
        }

        private void LateUpdate()
        {
            var cam = Camera.main;
            if (cam == null) return;
            Vector3 fwd = cam.transform.forward;
            fwd.y = 0f;
            if (fwd.sqrMagnitude < 0.001f) fwd = Vector3.forward;
            Quaternion faceCam = Quaternion.LookRotation(fwd.normalized, Vector3.up);

            foreach (var go in _dynamicObjects)
            {
                if (go != null
                    && !go.name.StartsWith("Bridge_")
                    && !go.name.StartsWith("Blender_")
                    && !go.name.StartsWith("Scenario_")
                    && !go.name.StartsWith("Arena_")
                    && !go.name.StartsWith("RealisticWater_"))
                {
                    go.transform.rotation = faceCam;
                }
            }
        }
    }

    public sealed class ArenaCombatantClickTag : MonoBehaviour
    {
        public string UnitId;
        public bool IsPlayerTeam;
    }
}
