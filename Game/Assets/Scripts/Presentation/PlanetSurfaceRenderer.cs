using System;
using System.Collections.Generic;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Combat.FFXI;
using PlanetDiscover.Core.Farming;
using PlanetDiscover.Core.Monsters;
using PlanetDiscover.Core.Base;
using PlanetDiscover.Core.World;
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

        private PixelArtGenerator _art;
        private Material _baseLitTemplate;
        private Material _cutoutTemplate;
        private Material _transparentTemplate;
        private readonly Dictionary<string, Material> _groundMaterials = new Dictionary<string, Material>();
        private readonly Dictionary<string, Material> _spriteMaterials = new Dictionary<string, Material>();
        private readonly Dictionary<string, Material> _highlightMaterials = new Dictionary<string, Material>();

        private readonly Dictionary<TileCoord, GameObject> _tileBlocks = new Dictionary<TileCoord, GameObject>();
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
        private readonly HashSet<string> _arenaDeathFluidTriggered = new HashSet<string>(StringComparer.Ordinal);

        private void OnEnable()
        {
            LevelUpCelestialVfxController.RegisterTargetResolver(ResolveLevelUpTarget);
        }

        private void OnDisable()
        {
            LevelUpCelestialVfxController.UnregisterTargetResolver(ResolveLevelUpTarget);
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
                unitAnim.PlaySkillChoreography(skillId, targetWorldPos);
                return;
            }
            if (LiveHeroAnimator != null)
            {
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
            _baseLitTemplate = Resources.Load<Material>("HD2D_LitTemplate");
            _cutoutTemplate = Resources.Load<Material>("HD2D_SpriteCutoutTemplate");
            _transparentTemplate = Resources.Load<Material>("HD2D_TransparentTemplate");
            if (_baseLitTemplate == null)
            {
                var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                _baseLitTemplate = new Material(shader);
            }
            if (_cutoutTemplate == null) _cutoutTemplate = _baseLitTemplate;
            if (_transparentTemplate == null) _transparentTemplate = _baseLitTemplate;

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
            var eqCtrl = _liveHeroObject.GetComponent<CharacterVisualEquipmentController>() ?? _liveHeroObject.AddComponent<CharacterVisualEquipmentController>();
            eqCtrl.ApplyVisualLoadout(hero, session.MedicalBackpack);
            if (_liveHeroIs3D)
            {
                HeroRuntimeSpawnAndLocomotion.SyncModularAvatarEquipment(_liveHeroObject, hero, session.Avatar);
                string activeProfile = !string.IsNullOrEmpty(_liveHeroProfileId)
                    ? _liveHeroProfileId
                    : GameSettingsManager.GetActiveHeroProfileId();
                var wpnCtrl = _liveHeroObject.GetComponent<CharacterWeaponAttachmentController>() ?? _liveHeroObject.AddComponent<CharacterWeaponAttachmentController>();
                wpnCtrl.ApplyLoadoutForUnit(hero, activeProfile, session.WeaponEnchants);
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

                if (Application.isPlaying && _liveHeroIs3D && clampedJumpY <= 0.02f)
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
                _treasureChestController.SyncWithSession(session, !isWhitebox && session != null && session.CurrentMode == GameModeState.FarmAndExplore);

            if (grid != null)
            {
                _activeWaterPreset = RealisticWaterSurfaceLibrary.PresetForBiome(grid.Biome);
                _waterController?.SetColorPreset(_activeWaterPreset);
            }
            RealisticWaterSurfaceLibrary.EnsureCameraWaterFeatures(Camera.main);

            if (isWhitebox || isChapter01Explore)
            {
                foreach (var kv in _tileBlocks)
                    kv.Value.SetActive(false);
                if (_hangarController != null) _hangarController.SetVisible(false);
                if (_mothershipController != null) _mothershipController.SetVisible(false);
                if (isWhitebox && _petController != null) _petController.SetVisible(false);
                ClearDynamicObjects();
            }
            else
            {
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
                            SpawnModelOrBillboard($"Crop_{coord.X}_{coord.Z}", $"Models/crop_{cell.Crop.CropId}_{cell.Crop.VisualStage}", tex, TileToWorldPos(coord.X, coord.Z, surfY), 0.95f);
                        }
                        else if (cell.ResourceNode != ResourceNodeType.None && cell.ResourceUses > 0)
                        {
                            var tex = _art.GetStructureOrResourceTexture(cell.ResourceNode.ToString());
                            SpawnModelOrBillboard($"Res_{coord.X}_{coord.Z}", $"Models/{cell.ResourceNode}", tex, TileToWorldPos(coord.X, coord.Z, surfY), 1.05f);
                        }
                        else if (cell.Structure != null)
                        {
                            var origin = new TileCoord(cell.Structure.OriginX, cell.Structure.OriginZ);
                            if (!drawnStructures.Contains(origin))
                            {
                                drawnStructures.Add(origin);
                                float cx = origin.X + (cell.Structure.Width - 1) * 0.5f;
                                float cz = origin.Z + (cell.Structure.Height - 1) * 0.5f;
                                float originY = GetWorldSurfaceY(grid, origin.X, origin.Z);

                                if (cell.Structure.BuildingId == "bridge")
                                {
                                    var deck = GameObject.CreatePrimitive(PrimitiveType.Cube);
                                    deck.name = $"Bridge_{origin.X}_{origin.Z}";
                                    SafeDestroy(deck.GetComponent<Collider>());
                                    deck.transform.SetParent(_entitiesRoot, false);
                                    deck.transform.position = TileToWorldPos(cx, cz, originY + 0.08f);
                                    deck.transform.localScale = new Vector3(1.004f * TileScale, 0.14f, 1.004f * TileScale);
                                    deck.GetComponent<MeshRenderer>().sharedMaterial =
                                        AAAVisualMaterialUpgrader.GetWoodenBridgePbrMaterial() ?? GetGroundMaterial(GroundType.Soil);
                                    _dynamicObjects.Add(deck);
                                }
                                else
                                {
                                    // Prédios da base vêm do catálogo único do Modo Construção (modelo, escala e rotação salvos na grade)
                                    bool isBaseBuilding = BaseBuildingCatalog.TryGet(cell.Structure.BuildingId, out var baseDef);
                                    string modelResourcePath = isBaseBuilding ? baseDef.ModelResourcePath : $"Models/{cell.Structure.BuildingId}";
                                    var tex = _art.GetStructureOrResourceTexture(cell.Structure.BuildingId);
                                    float scale = isBaseBuilding
                                        ? baseDef.ModelScale
                                        : Mathf.Max(cell.Structure.Width, cell.Structure.Height) * 1.45f;
                                    Vector3 structWorldPos = TileToWorldPos(cx, cz, originY + 0.015f);
                                    var spawned = SpawnModelOrBillboard($"Struct_{cell.Structure.BuildingId}", modelResourcePath, tex, structWorldPos, scale);
                                    if (spawned != null && cell.Structure.RotationQuarterTurns != 0)
                                        spawned.transform.rotation = Quaternion.Euler(0f, 90f * cell.Structure.RotationQuarterTurns, 0f) * spawned.transform.rotation;
                                    if (cell.Structure.BuildingId == "hangar_building" && spawned != null && _hangarController != null)
                                    {
                                        _hangarController.BindHangarInstance(spawned, structWorldPos);
                                    }
                                    else if (cell.Structure.BuildingId == "base_hub" && spawned != null && _mothershipController != null)
                                    {
                                        _mothershipController.BindBaseHubInstance(spawned, TileToWorldPos(cx, cz, originY));
                                    }
                                    else if (cell.Structure.BuildingId == "planetary_mine" && spawned != null && _mothershipController != null)
                                    {
                                        var mineMotion = spawned.GetComponent<BaseBuildingMotionAndPileController>();
                                        if (mineMotion != null)
                                        {
                                            mineMotion.PersistenceKey = $"{session.ActivePlanet.PlanetId}:planetary_mine";
                                            mineMotion.BindSubMeshes();
                                        }
                                        _mothershipController.BindMinePosition(TileToWorldPos(cx, cz, originY), mineMotion);
                                    }
                                }
                            }
                        }
                    }
                }

                bool isColonySurface = session.CurrentMode != GameModeState.PvPArena
                                    && session.ActivePlanet != null
                                    && !string.Equals(session.ActivePlanet.PlanetId, PlanetDiscover.Core.Cosmos.PlanetConquestManager.Chapter01OriginPlanetId, StringComparison.OrdinalIgnoreCase);

                if (isColonySurface && session.ActivePlanet.PlanetId == "planet_terra_verde")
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
                            SpawnModelOrBillboard($"Animal_{animal.Name}", $"Models/animal_{animal.Species}", tex, TileToWorldPos(ax, az, ay), 0.95f);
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
                    var go = SpawnModelOrBillboard($"Arena_{c.UnitId}", resPath, tex, worldPos, visualScale);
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

                    var go = SpawnModelOrBillboard($"Unit_{unit.UnitId}", resPath, tex, unitWorldPos, 1.15f);
                    _combatUnitPositions[unit.UnitId] = unitWorldPos;

                    if (unit.IsPlayerTeam)
                    {
                        var eqCtrl = go.GetComponent<CharacterVisualEquipmentController>() ?? go.AddComponent<CharacterVisualEquipmentController>();
                        eqCtrl.ApplyVisualLoadout(unit, unit.UnitId == mainHeroId ? session.MedicalBackpack : null);
                        AttachClickCollider(go, unit.UnitId);

                        if (go.name.StartsWith("Blender_", StringComparison.Ordinal))
                        {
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

            // Mundo autoral da base de Terra Nova (terreno texturizado + cenário): substitui visualmente os cubos de tile,
            // mantendo os colisores dos tiles para clique/hover.
            UpdateTerraNovaBaseWorld(session, grid, isWhitebox || isChapter01Explore);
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
                _liveHeroObject = SpawnModelOrBillboard("HeroPlayer", heroModelPath, tex, TileToWorldPos(session.HeroWorldX, session.HeroWorldZ, hy), 1.15f);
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
            var eqCtrl = _liveHeroObject.GetComponent<CharacterVisualEquipmentController>() ?? _liveHeroObject.AddComponent<CharacterVisualEquipmentController>();
            eqCtrl.ApplyVisualLoadout(hero, session.MedicalBackpack);
            if (_liveHeroIs3D)
            {
                HeroRuntimeSpawnAndLocomotion.SyncModularAvatarEquipment(_liveHeroObject, hero, session.Avatar);
                var wpnCtrl = _liveHeroObject.GetComponent<CharacterWeaponAttachmentController>() ?? _liveHeroObject.AddComponent<CharacterWeaponAttachmentController>();
                wpnCtrl.ApplyLoadoutForUnit(hero, desiredProfileId, session.WeaponEnchants);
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

        private GameObject SpawnModelOrBillboard(string objName, string resourceModelPath, Texture2D fallbackTex, Vector3 groundPos, float scale)
        {
            var blenderPrefab = Resources.Load<GameObject>(resourceModelPath)
                                ?? Resources.Load<GameObject>(resourceModelPath.Replace("Models/", "Models/Buildings/"))
                                ?? Resources.Load<GameObject>(resourceModelPath.Replace("Models/", "Models/Props/"));
            if (blenderPrefab != null)
            {
                // Preserva a rotação nativa do Prefab FBX (evita derrubar modelos 1-mesh do Blender a 90° no chão!)
                Quaternion nativeRot = blenderPrefab.transform.localRotation;
                var inst = Instantiate(blenderPrefab, groundPos, nativeRot, _entitiesRoot);
                inst.name = "Blender_" + objName;
                float worldScale = AAAVisualMaterialUpgrader.GetRecommendedWorldScale(objName, resourceModelPath);
                if (!Mathf.Approximately(worldScale, 1.0f))
                    inst.transform.localScale = Vector3.Scale(blenderPrefab.transform.localScale, Vector3.one * worldScale);

                AAAVisualMaterialUpgrader.UpgradeInstantiatedModel(inst, resourceModelPath);

                // Alinha automaticamente a base da malha (Bounds.min.y) exatamente no piso da laje para prédios e recursos!
                if (objName.StartsWith("Struct_") || objName.StartsWith("Res_"))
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

                    var motion = inst.GetComponent<BaseBuildingMotionAndPileController>() ?? inst.AddComponent<BaseBuildingMotionAndPileController>();
                    motion.BuildingId = objName.Replace("Struct_", "").Replace("Res_", "");
                    motion.BindSubMeshes();
                }
                _dynamicObjects.Add(inst);
                return inst;
            }
            return SpawnBillboard(objName, fallbackTex, groundPos, scale);
        }

        private MaterialPropertyBlock _tileUvMpb;

        private void UpdateOrCreateTileBlock(WorldGrid3D grid, TileCoord coord)
        {
            var cell = grid.PeekTile(coord.X, coord.Z);
            float h = GetWorldSurfaceY(grid, coord.X, coord.Z);

            if (!_tileBlocks.TryGetValue(coord, out var block))
            {
                block = GameObject.CreatePrimitive(PrimitiveType.Cube);
                block.name = $"Tile_{coord.X}_{coord.Z}";
                block.transform.SetParent(_worldRoot, false);
                var tag = block.AddComponent<TileColliderTag>();
                tag.Tx = coord.X;
                tag.Tz = coord.Z;
                _tileBlocks[coord] = block;
            }

            block.SetActive(true);
            block.transform.position = TileToWorldPos(coord.X, coord.Z, h * 0.5f);
            // 1.004f elimina 100% as frestas pretas entre tiles, criando terreno AAA contínuo e sem emendas!
            block.transform.localScale = new Vector3(1.004f * TileScale, h, 1.004f * TileScale);

            var mr = block.GetComponent<MeshRenderer>();
            mr.enabled = true;
            mr.sharedMaterial = GetGroundMaterial(cell.Ground);
            mr.receiveShadows = true;
            mr.shadowCastingMode = ShadowCastingMode.Off;

            // Offset contínuo mundial de UV para que a textura 1024x1024 flua de um tile para o próximo sem repetir quadrados!
            if (_tileUvMpb == null) _tileUvMpb = new MaterialPropertyBlock();
            const float uvScale = 0.34f;
            _tileUvMpb.SetVector("_BaseMap_ST", new Vector4(uvScale, uvScale, coord.X * uvScale, coord.Z * uvScale));
            mr.SetPropertyBlock(_tileUvMpb);
        }

        private RealisticWaterPreset _activeWaterPreset = RealisticWaterPreset.RiverCrystalBlue;

        private Material GetGroundMaterial(GroundType ground)
        {
            if (ground == GroundType.Water)
            {
                string waterKey = $"Water_{_activeWaterPreset}";
                if (_groundMaterials.TryGetValue(waterKey, out var cachedWater) && cachedWater != null)
                    return cachedWater;
                var unifiedWater = RealisticWaterSurfaceLibrary.CreateWaterMaterial(_activeWaterPreset, $"Ground_{waterKey}");
                _groundMaterials[waterKey] = unifiedWater;
                return unifiedWater;
            }

            string key = ground.ToString();
            if (_groundMaterials.TryGetValue(key, out var mat)) return mat;

            mat = AAAVisualMaterialUpgrader.TryGetGroundPbrMaterial(ground);
            if (mat != null)
            {
                _groundMaterials[key] = mat;
                return mat;
            }

            mat = new Material(_baseLitTemplate);
            var tex = _art.GetGroundTexture(ground);
            mat.SetTexture("_BaseMap", tex);
            mat.SetColor("_BaseColor", Color.white);
            mat.SetFloat("_Smoothness", ground == GroundType.CrystalFloor ? 0.65f : 0.15f);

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

            _groundMaterials[key] = mat;
            return mat;
        }

        private Material GetSpriteCutoutMaterial(Texture2D tex)
        {
            string key = tex.GetInstanceID().ToString();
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
            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = objName;
            SafeDestroy(quad.GetComponent<Collider>());
            quad.transform.SetParent(_entitiesRoot, false);
            quad.transform.position = groundPos + new Vector3(0f, scale * 0.5f, 0f);
            quad.transform.localScale = new Vector3(scale, scale, 1f);

            var mr = quad.GetComponent<MeshRenderer>();
            mr.sharedMaterial = GetSpriteCutoutMaterial(tex);
            mr.shadowCastingMode = ShadowCastingMode.TwoSided;
            mr.receiveShadows = true;

            _dynamicObjects.Add(quad);
            return quad;
        }

        private void AttachUnitBars(Transform parent, CombatUnitState unit)
        {
            float hpPct = Mathf.Clamp01((float)unit.CurrentHp / unit.MaxHp);
            float ctPct = Mathf.Clamp01(unit.ChargeTime / 100f);

            CreateMiniBar(parent, "HP", new Vector3(0f, 0.62f, -0.02f), hpPct,
                unit.IsPlayerTeam ? new Color(0.2f, 0.9f, 0.35f) : new Color(0.95f, 0.25f, 0.25f));
            CreateMiniBar(parent, "CT", new Vector3(0f, 0.54f, -0.02f), ctPct,
                new Color(0.25f, 0.85f, 1.0f));
        }

        private void CreateMiniBar(Transform parent, string label, Vector3 localOffset, float fill, Color color)
        {
            var bg = GameObject.CreatePrimitive(PrimitiveType.Quad);
            bg.name = label + "_BG";
            SafeDestroy(bg.GetComponent<Collider>());
            bg.transform.SetParent(parent, false);
            bg.transform.localPosition = localOffset;
            bg.transform.localScale = new Vector3(0.75f, 0.06f, 1f);
            bg.GetComponent<MeshRenderer>().sharedMaterial = GetHighlightMaterial("bar_bg", new Color(0.05f, 0.05f, 0.08f, 0.9f));

            var fg = GameObject.CreatePrimitive(PrimitiveType.Quad);
            fg.name = label + "_FG";
            SafeDestroy(fg.GetComponent<Collider>());
            fg.transform.SetParent(parent, false);
            float width = Mathf.Max(0.02f, 0.72f * fill);
            fg.transform.localPosition = localOffset + new Vector3(-(0.72f - width) * 0.5f, 0f, -0.01f);
            fg.transform.localScale = new Vector3(width, 0.045f, 1f);
            fg.GetComponent<MeshRenderer>().sharedMaterial = GetHighlightMaterial($"bar_{color}", color);
        }

        private void CreateHoverCursor()
        {
            _hoverCursor = GameObject.CreatePrimitive(PrimitiveType.Quad);
            _hoverCursor.name = "HoverCursor";
            SafeDestroy(_hoverCursor.GetComponent<Collider>());
            _hoverCursor.transform.SetParent(_highlightsRoot, false);
            _hoverCursor.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            _hoverCursor.transform.localScale = new Vector3(0.96f * TileScale, 0.96f * TileScale, 1f);
            _hoverCursor.GetComponent<MeshRenderer>().sharedMaterial =
                GetHighlightMaterial("cursor", new Color(1f, 0.95f, 0.4f, 0.45f));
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

            foreach (var c in coords)
            {
                var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
                SafeDestroy(q.GetComponent<Collider>());
                q.transform.SetParent(_highlightsRoot, false);
                q.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
                q.transform.position = TileToWorldPos(c.X, c.Z, GetWorldSurfaceY(grid, c.X, c.Z) + yOff);
                q.transform.localScale = new Vector3(0.90f * TileScale, 0.90f * TileScale, 1f);
                q.GetComponent<MeshRenderer>().sharedMaterial = mat;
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
                return "Models/unit_boss";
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

            // Grande piso branco limpo (Cenário Branco de Testes)
            float floorSpan = (arena.ArenaRadius * 2f + 16f) * TileScale;
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            SafeDestroy(floor.GetComponent<Collider>());
            floor.name = "Bridge_WhiteboxFloor";
            floor.transform.SetParent(_worldRoot, false);
            floor.transform.position = TileToWorldPos(arena.ArenaCenterX, arena.ArenaCenterZ, -0.10f);
            floor.transform.localScale = new Vector3(floorSpan, 0.20f, floorSpan);
            var fmr = floor.GetComponent<MeshRenderer>();
            fmr.sharedMaterial = _whiteboxFloorMat;
            fmr.receiveShadows = true;
            _dynamicObjects.Add(floor);

            // Linhas de grade métricas sutis (a cada 2m) para visualizar distâncias (1.5m Crítico / 3.5m+ Monk / 12m Magia)!
            int halfGrid = Mathf.CeilToInt(arena.ArenaRadius);
            float lineLen = halfGrid * 2f * TileScale;
            for (int g = -halfGrid; g <= halfGrid; g += 2)
            {
                var lx = GameObject.CreatePrimitive(PrimitiveType.Cube);
                SafeDestroy(lx.GetComponent<Collider>());
                lx.name = $"Bridge_WhiteboxGridX_{g}";
                lx.transform.SetParent(_worldRoot, false);
                lx.transform.position = TileToWorldPos(arena.ArenaCenterX, arena.ArenaCenterZ + g, 0.008f);
                lx.transform.localScale = new Vector3(lineLen, 0.012f, 0.045f);
                lx.GetComponent<MeshRenderer>().sharedMaterial = _whiteboxGridLineMat;
                _dynamicObjects.Add(lx);

                var lz = GameObject.CreatePrimitive(PrimitiveType.Cube);
                SafeDestroy(lz.GetComponent<Collider>());
                lz.name = $"Bridge_WhiteboxGridZ_{g}";
                lz.transform.SetParent(_worldRoot, false);
                lz.transform.position = TileToWorldPos(arena.ArenaCenterX + g, arena.ArenaCenterZ, 0.008f);
                lz.transform.localScale = new Vector3(0.045f, 0.012f, lineLen);
                lz.GetComponent<MeshRenderer>().sharedMaterial = _whiteboxGridLineMat;
                _dynamicObjects.Add(lz);
            }
        }

        private void BuildClosedArenaBoundaryRing(WorldGrid3D grid, RealTimeTacticalCombatEngine arena)
        {
            var ringMat = GetHighlightMaterial("arena_boundary", _isWhiteboxSandboxMode
                ? new Color(0.18f, 0.56f, 0.92f, 0.78f)
                : new Color(0.20f, 0.88f, 1.0f, 0.72f));
            const int segs = 36;
            float r = arena.ArenaRadius;
            for (int i = 0; i < segs; i++)
            {
                float a = (i / (float)segs) * Mathf.PI * 2f;
                float wx = arena.ArenaCenterX + Mathf.Sin(a) * r;
                float wz = arena.ArenaCenterZ + Mathf.Cos(a) * r;
                float wy = (_isWhiteboxSandboxMode ? 0f : GetWorldSurfaceY(grid, Mathf.RoundToInt(wx), Mathf.RoundToInt(wz))) + 0.14f;

                var seg = GameObject.CreatePrimitive(PrimitiveType.Cube);
                SafeDestroy(seg.GetComponent<Collider>());
                seg.name = $"Bridge_ArenaBorder_{i}";
                seg.transform.SetParent(_worldRoot, false);
                seg.transform.position = TileToWorldPos(wx, wz, wy);
                seg.transform.rotation = Quaternion.Euler(0f, a * Mathf.Rad2Deg, 0f);
                seg.transform.localScale = new Vector3((2f * Mathf.PI * r / segs) * TileScale * 0.96f, 0.10f, 0.16f);
                seg.GetComponent<MeshRenderer>().sharedMaterial = ringMat;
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
                _activeWaterPreset = RealisticWaterSurfaceLibrary.PresetForBiome(grid.Biome);
                _waterController?.SetColorPreset(_activeWaterPreset);
            }
            RealisticWaterSurfaceLibrary.EnsureCameraWaterFeatures(Camera.main);
            if (terrainMap.IsWhiteboxSandbox)
                EnsureWhiteboxMaterials();

            var plateauMat = terrainMap.IsWhiteboxSandbox
                ? _whiteboxCubeMat
                : CreateTacticalObsidianMat("arena_plateau_obsidian", new Color(0.08f, 0.11f, 0.16f, 0.96f), 0.55f, 0.45f);
            var rampMat = terrainMap.IsWhiteboxSandbox
                ? _whiteboxRampMat
                : CreateTacticalObsidianMat("arena_ramp_obsidian", new Color(0.12f, 0.17f, 0.24f, 0.94f), 0.50f, 0.42f);
            var waterMat = RealisticWaterSurfaceLibrary.LoadUnifiedShader() != null
                ? RealisticWaterSurfaceLibrary.CreateWaterMaterial(_activeWaterPreset, "arena_water_unified", useUvEdgeFallback: true)
                : GetHighlightMaterial("arena_water", new Color(0.10f, 0.68f, 0.98f, 0.58f));
            var pitMat = GetHighlightMaterial("arena_pit", terrainMap.IsWhiteboxSandbox
                ? new Color(0.45f, 0.48f, 0.56f, 0.88f)
                : new Color(0.10f, 0.12f, 0.20f, 0.85f));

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

                        var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
                        SafeDestroy(cube.GetComponent<Collider>());
                        cube.name = $"Bridge_CubeHill_{zne.ZoneId}";
                        cube.transform.SetParent(_worldRoot, false);
                        cube.transform.position = TileToWorldPos(zne.CenterX, zne.CenterZ, baseY + visH * 0.5f);
                        cube.transform.localScale = new Vector3(sx, visH, sz);
                        var cmr = cube.GetComponent<MeshRenderer>();
                        cmr.sharedMaterial = plateauMat;
                        cmr.receiveShadows = true;
                        _dynamicObjects.Add(cube);

                        // Faixa superior clean codificada por altura (+1.2m verde, +1.8m azul, +3.0m dourado, +4.5m laranja!)
                        Color rimCol = zne.ElevationY >= 4.0f ? new Color(0.95f, 0.42f, 0.22f, 0.92f)
                            : zne.ElevationY >= 2.8f ? new Color(0.95f, 0.78f, 0.22f, 0.92f)
                            : zne.ElevationY >= 1.6f ? new Color(0.24f, 0.66f, 0.96f, 0.92f)
                            : new Color(0.26f, 0.82f, 0.62f, 0.92f);
                        var rim = GameObject.CreatePrimitive(PrimitiveType.Cube);
                        SafeDestroy(rim.GetComponent<Collider>());
                        rim.name = $"Bridge_CubeHillRim_{zne.ZoneId}";
                        rim.transform.SetParent(_worldRoot, false);
                        rim.transform.position = TileToWorldPos(zne.CenterX, zne.CenterZ, baseY + visH + 0.025f);
                        rim.transform.localScale = new Vector3(sx * 1.015f, 0.05f, sz * 1.015f);
                        rim.GetComponent<MeshRenderer>().sharedMaterial = GetHighlightMaterial($"cube_rim_{zne.ZoneId}", rimCol);
                        _dynamicObjects.Add(rim);
                    }
                    else
                    {
                        float diam = zne.Radius * 2f * TileScale;
                        var cyl = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                        SafeDestroy(cyl.GetComponent<Collider>());
                        cyl.name = $"Bridge_Plateau_{zne.ZoneId}";
                        cyl.transform.SetParent(_worldRoot, false);
                        cyl.transform.position = TileToWorldPos(zne.CenterX, zne.CenterZ, baseY + visH * 0.5f);
                        cyl.transform.localScale = new Vector3(diam, visH * 0.5f, diam);
                        var cmr = cyl.GetComponent<MeshRenderer>();
                        cmr.sharedMaterial = plateauMat;
                        cmr.receiveShadows = true;
                        _dynamicObjects.Add(cyl);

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

                    var ramp = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    SafeDestroy(ramp.GetComponent<Collider>());
                    ramp.name = $"Bridge_Ramp_{zne.ZoneId}";
                    ramp.transform.SetParent(_worldRoot, false);
                    ramp.transform.position = (p0 + p1) * 0.5f - new Vector3(0f, 0.08f, 0f);
                    if (delta.sqrMagnitude > 0.001f)
                        ramp.transform.rotation = Quaternion.LookRotation(delta.normalized, Vector3.up);
                    ramp.transform.localScale = new Vector3(zne.RampHalfWidth * 2f * TileScale, 0.16f, len);
                    ramp.GetComponent<MeshRenderer>().sharedMaterial = rampMat;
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
                        var waterObj = GameObject.CreatePrimitive(zne.IsBoxShape ? PrimitiveType.Cube : PrimitiveType.Cylinder);
                        SafeDestroy(waterObj.GetComponent<Collider>());
                        waterObj.name = $"Bridge_Water_{zne.ZoneId}";
                        waterObj.transform.SetParent(_worldRoot, false);
                        waterObj.transform.position = TileToWorldPos(zne.CenterX, zne.CenterZ, baseY + 0.03f);
                        waterObj.transform.localScale = zne.IsBoxShape
                            ? new Vector3(zne.HalfSizeX * 2f * TileScale, 0.06f, zne.HalfSizeZ * 2f * TileScale)
                            : new Vector3(zne.Radius * 2f * TileScale, 0.03f, zne.Radius * 2f * TileScale);
                        waterObj.GetComponent<MeshRenderer>().sharedMaterial = waterMat;
                        _dynamicObjects.Add(waterObj);
                    }
                }
                else if (zne.Kind == ArenaTerrainZoneKind.LowGroundPit)
                {
                    var pit = GameObject.CreatePrimitive(zne.IsBoxShape ? PrimitiveType.Cube : PrimitiveType.Cylinder);
                    SafeDestroy(pit.GetComponent<Collider>());
                    pit.name = $"Bridge_Pit_{zne.ZoneId}";
                    pit.transform.SetParent(_worldRoot, false);
                    pit.transform.position = TileToWorldPos(zne.CenterX, zne.CenterZ, baseY + 0.02f);
                    pit.transform.localScale = zne.IsBoxShape
                        ? new Vector3(zne.HalfSizeX * 2f * TileScale, 0.04f, zne.HalfSizeZ * 2f * TileScale)
                        : new Vector3(zne.Radius * 2f * TileScale, 0.02f, zne.Radius * 2f * TileScale);
                    pit.GetComponent<MeshRenderer>().sharedMaterial = pitMat;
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
                    if (ev.AnimationClip == "Death" && ArenaHpDisplay.PendingOf(ev.MonsterUnitId) > 0)
                        _arenaHeldDeaths.Add(ev.MonsterUnitId);
                    else
                        mAnim.TriggerAction(ev.AnimationClip);
                }

                if (_combatUnitPositions.TryGetValue(ev.MonsterUnitId, out var srcPos))
                {
                    Vector3 dstPos = (!string.IsNullOrEmpty(ev.TargetUnitId) && _combatUnitPositions.TryGetValue(ev.TargetUnitId, out var tPos))
                        ? tPos
                        : srcPos + Vector3.forward * 2f;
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
                        bool isBossMob = c.MaxHp >= 4500 || (c.Name != null && (c.Name.IndexOf("Chefe", StringComparison.OrdinalIgnoreCase) >= 0 || c.Name.IndexOf("Soberan", StringComparison.OrdinalIgnoreCase) >= 0 || c.Name.IndexOf("Hidra", StringComparison.OrdinalIgnoreCase) >= 0 || c.Name.IndexOf("Leviat", StringComparison.OrdinalIgnoreCase) >= 0));
                        EnemyBloodFluidVfxController.EnsureForScene(gameObject.scene).TriggerDeathFluidExplosion(
                            deathPos,
                            isBossMob ? 3.2f : 1.95f,
                            c.MonsterProfileId,
                            c.Name,
                            isBoss: isBossMob,
                            isElite: c.MaxHp >= 2600,
                            hitDirection: Vector3.forward,
                            groundYSampler: (pt, defY) => ComputeArenaWorldY(grid, pt.x / TileScale, pt.z / TileScale, 0f),
                            assetHint: go.name);
                    }
                    if (_arenaMonsterAnimators.TryGetValue(c.UnitId, out var deadAnim) && deadAnim != null)
                        deadAnim.TriggerAction("Death");
                    else if (c.IsPlayerTeam && _combatUnitAnimators.TryGetValue(c.UnitId, out var deadHeroAnim) && deadHeroAnim != null)
                        deadHeroAnim.TriggerDeath();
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
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard") ?? Shader.Find("Universal Render Pipeline/Unlit");
            var mat = new Material(shader);
            mat.color = baseColor;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", baseColor);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            _tacticalObsidianMats[cacheKey] = mat;
            return mat;
        }

        private static GameObject CreateHollowRingObject(string name, float radius, float lineWidth, Color color, int segments = 48)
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

            var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default") ?? Shader.Find("Unlit/Color");
            var mat = new Material(shader);
            mat.color = color;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            lr.sharedMaterial = mat;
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
            bool showRing = session != null &&
                            session.CurrentMode == GameModeState.FreeRoamArenaCombat &&
                            session.ArenaCombat != null &&
                            (CombatLogicSettings.Active == null || CombatLogicSettings.Active.ShowTargetGroundRing);
            if (!showRing)
            {
                if (_arenaTargetRing.activeSelf) _arenaTargetRing.SetActive(false);
                return;
            }

            string tid = session.ArenaSelectedTargetId;
            var target = !string.IsNullOrEmpty(tid) ? session.ArenaCombat.Get(tid) : null;
            if (target == null || !ArenaHpDisplay.IsDisplayedAlive(target) || !_arenaCombatantObjects.TryGetValue(target.UnitId, out var tGo) || tGo == null)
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

        private void ClearDynamicObjects()
        {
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
                if (pe != null && !string.IsNullOrEmpty(pe.AttackerUnitId)
                    && _arenaImpactDeferFrame.TryGetValue(pe.AttackerUnitId, out var deferFrame) && deferFrame == Time.frameCount
                    && _arenaImpactReleaseAt.TryGetValue(pe.AttackerUnitId, out var releaseAt) && releaseAt > nowT)
                {
                    _arenaDeferredPopups.Add(new ArenaDeferredPopup { At = releaseAt, Ev = pe });
                    if (!pe.IsHeal && !pe.IsDodge && pe.Amount > 0) ArenaHpDisplay.AddPending(pe.TargetUnitId, pe.Amount); // barra cai no impacto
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
                FloatingDamageNumberSystem.SpawnFromCombatEvent(pos, ev);
                if (!ev.IsHeal && !ev.IsDodge && !ev.IsBlock && !ev.IsPoison && ev.Amount > 0)
                {
                    Vector3 attackerPos = (!string.IsNullOrEmpty(ev.AttackerUnitId) && _combatUnitPositions.TryGetValue(ev.AttackerUnitId, out var aPos))
                        ? aPos
                        : pos - Vector3.forward * 1.5f;
                    var tgtC = !string.IsNullOrEmpty(ev.TargetUnitId) ? session.ArenaCombat.Get(ev.TargetUnitId) : null;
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
                FloatingDamageNumberSystem.SpawnFromCombatEvent(pos, ev);
                if (!ev.IsHeal && !ev.IsDodge && !ev.IsBlock && !ev.IsPoison && ev.Amount > 0)
                {
                    Vector3 attackerPos = (!string.IsNullOrEmpty(ev.AttackerUnitId) && _combatUnitPositions.TryGetValue(ev.AttackerUnitId, out var aPos))
                        ? aPos
                        : pos - Vector3.forward * 1.5f;
                    var tgtU = !string.IsNullOrEmpty(ev.TargetUnitId) ? session.Combat.Units.Find(u => u != null && u.UnitId == ev.TargetUnitId) : null;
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
                            EnemyBloodFluidVfxController.EnsureForScene(gameObject.scene).TriggerDeathFluidExplosionByArchetype(
                                pos, 1.9f, bloodArch, isBoss: false, isElite: false, hitDirection: pos - attackerPos,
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
                if (_arenaMonsterAnimators.TryGetValue(id, out var dAnim) && dAnim != null) dAnim.TriggerAction("Death");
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
            float baseCycle = AttackSpeedRules.BaseIntervalSeconds / CombatTuning.BaseAttackSpeedMultiplier;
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

            int len = AttackTimingRules.ComboLength(AttackTimingRules.RawSpeedFactor(cycle, baseCycle));
            _arenaComboStep.TryGetValue(unitId, out var prevStep);
            int step = AttackTimingRules.NextComboStep(prevStep, since, cycle, len);
            _arenaComboStep[unitId] = step;
            bool finisher = AttackTimingRules.IsFinisher(step, len);
            string clip = KharDunWorldCombatController.ResolveWeaponAwareComboClip(uAnim, step, profile, out var st);
            var tempo = profile != null ? AttackTimingRules.TempoFor(profile.WeaponKind) : AttackTempoClass.Standard;
            float impact = AttackTimingRules.ImpactSecondsFor(cycle, baseCycle, tempo, finisher);
            var info = uAnim.PlayCycleAction(clip, st, impact, cycle, "arena_basic_" + (step + 1), targetPos, 0.10f);
            if (!info.Valid)
            {
                uAnim.TriggerWeaponComboAttack(targetPos, CombatTuning.BaseAttackSpeedMultiplier);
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
