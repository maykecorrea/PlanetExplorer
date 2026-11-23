using System;
using System.Collections.Generic;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Combat.FFXI;
using PlanetDiscover.Core.Farming;
using PlanetDiscover.Core.World;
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
        private HeroProtagonistGender _liveHeroGender = HeroProtagonistGender.Male;
        private float _liveHeroSmoothedY;
        private bool _hasLiveHeroSmoothedY;
        public HeroAnimationController LiveHeroAnimator { get; private set; }
        public GameObject LiveHeroObject => _liveHeroObject;
        private readonly Dictionary<string, HeroAnimationController> _combatUnitAnimators = new Dictionary<string, HeroAnimationController>();
        private readonly Dictionary<string, MonsterAnimationController> _arenaMonsterAnimators = new Dictionary<string, MonsterAnimationController>();
        private readonly Dictionary<string, Vector3> _combatUnitPositions = new Dictionary<string, Vector3>();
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
        private Stage01TerraNovaMapController _stage01MapController;
        public Stage01TerraNovaMapController Stage01MapController => _stage01MapController;
        private RealisticWaterInteractionController _waterController;
        public RealisticWaterInteractionController WaterController => _waterController;
        public ScenarioMonumentalBoundaryBuilder.BoundaryBuildReport LastBoundaryReport { get; private set; }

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

            _stage01MapController = gameObject.GetComponent<Stage01TerraNovaMapController>()
                                    ?? gameObject.AddComponent<Stage01TerraNovaMapController>();
            _stage01MapController.EnsureRoot(transform);

            _waterController = gameObject.GetComponent<RealisticWaterInteractionController>()
                               ?? gameObject.AddComponent<RealisticWaterInteractionController>();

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
            if (_stage01MapController != null) _stage01MapController.SetVisible(visible);
        }

        public void UpdateLiveWorldAnimations(GameSession session, float dt)
        {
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
        }

        public void UpdateFreeHeroTransform(GameSession session, float rawInputX = 0f, float rawInputZ = 0f, float dt = 0f, bool isWalkMode = false)
        {
            if (session == null || session.CurrentMode != GameModeState.FarmAndExplore) return;
            string desiredProfile = GameSettingsManager.GetActiveHeroProfileId();
            if (_liveHeroObject != null && _liveHeroProfileId != desiredProfile && session.PlayerSquad.Count > 0)
            {
                EnsureOrSwapLiveHeroModel(session, session.ActiveGrid);
            }
            if (_liveHeroObject == null) return;
            float hy = GetWorldSurfaceY(session.ActiveGrid, session.HeroMapTile.X, session.HeroMapTile.Z);
            float targetY = _liveHeroIs3D ? hy : (hy + 0.575f);
            if (!_hasLiveHeroSmoothedY || dt <= 0f || Mathf.Abs(targetY - _liveHeroSmoothedY) > 2.0f)
                _liveHeroSmoothedY = targetY;
            else
                _liveHeroSmoothedY = Mathf.MoveTowards(_liveHeroSmoothedY, targetY, 6.5f * dt);
            _hasLiveHeroSmoothedY = true;

            _liveHeroObject.transform.position = TileToWorldPos(session.HeroWorldX, session.HeroWorldZ, _liveHeroSmoothedY);
            _liveHeroObject.transform.rotation = Quaternion.Euler(0f, session.HeroYawDegrees, 0f);
            if (LiveHeroAnimator != null && dt > 0f)
                LiveHeroAnimator.UpdateLocomotion(rawInputX, rawInputZ, hy, dt, isWalkMode);
        }

        public void Rebuild(
            GameSession session,
            TileCoord centerTile,
            TileCoord hoverTile,
            List<TileCoord> moveTiles,
            List<TileCoord> attackTiles,
            List<TileCoord> aoeTiles)
        {
            if (_art == null) return;
            var grid = session.ActiveCombatOrSurfaceGrid;

            bool isWhitebox = session != null && session.IsWhiteboxSandboxArena;
            _isWhiteboxSandboxMode = isWhitebox;
            if (Camera.main != null && isWhitebox)
            {
                Camera.main.clearFlags = CameraClearFlags.SolidColor;
                Camera.main.backgroundColor = new Color(0.92f, 0.94f, 0.97f);
            }

            bool useStage01BaseMap = !isWhitebox
                                     && session != null
                                     && session.CurrentMode != GameModeState.PvPArena
                                     && session.ActivePlanet != null
                                     && session.ActivePlanet.PlanetId == "planet_terra_verde";
            if (_stage01MapController != null)
                _stage01MapController.SetActiveForStage01(useStage01BaseMap);

            if (isWhitebox)
            {
                foreach (var kv in _tileBlocks)
                    kv.Value.SetActive(false);
                if (_hangarController != null) _hangarController.SetVisible(false);
                if (_mothershipController != null) _mothershipController.SetVisible(false);
                if (_petController != null) _petController.SetVisible(false);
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
                                    var modelId = cell.Structure.BuildingId;
                                    if (modelId == "hangar_building" && session != null && session.Hangar != null)
                                    {
                                        if (session.Hangar.HangarLevel >= 3)
                                            modelId = "hangar_building_lv3";
                                        else if (session.Hangar.HangarLevel == 2)
                                            modelId = "hangar_building_lv2";
                                    }
                                    var tex = _art.GetStructureOrResourceTexture(cell.Structure.BuildingId);
                                    float scale = Mathf.Max(cell.Structure.Width, cell.Structure.Height) * 1.45f;
                                    // Quando o Mapa Base 3D da 1ª Fase está ativo, os prédios pousam exatamente sobre a laje Titânio-Pérola (+0.078f)
                                    float padOffsetY = (_stage01MapController != null && _stage01MapController.IsActiveForCurrentPlanet) ? 0.078f : 0.015f;
                                    Vector3 structWorldPos = TileToWorldPos(cx, cz, originY + padOffsetY);
                                    var spawned = SpawnModelOrBillboard($"Struct_{cell.Structure.BuildingId}", $"Models/{modelId}", tex, structWorldPos, scale);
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
                                        _mothershipController.BindMinePosition(TileToWorldPos(cx, cz, originY));
                                    }
                                }
                            }
                        }
                    }
                }

                if (session.CurrentMode != GameModeState.PvPArena && session.ActivePlanet.PlanetId == "planet_terra_verde")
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

                    // Atualiza imediatamente escotilha + até 10 naves vivas + VFX de turbinas no Hangar + Nave-Mãe & Coletores Gravitacionais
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
                foreach (var c in session.ArenaCombat.Combatants)
                {
                    if (!c.IsAlive) continue;
                    float floatHover = c.HasStatus(StatusEffectType.Float) ? 1.0f : 0f;
                    float cy = ComputeArenaWorldY(grid, c.PositionX, c.PositionZ, c.ElevationY + floatHover);
                    Vector3 worldPos = TileToWorldPos(c.PositionX, c.PositionZ, cy);

                    string resPath = ResolveFreeRoamArenaModelPath(c, session.ArenaLeaderUnitId);
                    var mobProf = !c.IsPlayerTeam ? MonsterBattleCatalog.Get(c.MonsterProfileId) : null;
                    float visualScale = mobProf != null ? mobProf.VisualScale : (c.HasTailSpikeFlail ? 1.55f : 1.15f);
                    var tex = _art.GetUnitTexture(c.IsPlayerTeam, c.IsRangedArchetype ? JobType.BioMage : JobType.Vanguard, c.IsPlayerTeam ? null : "void_beetle");
                    var go = SpawnModelOrBillboard($"Arena_{c.UnitId}", resPath, tex, worldPos, visualScale);
                    go.transform.rotation = Quaternion.Euler(0f, c.FacingYawDeg, 0f);
                    _arenaCombatantObjects[c.UnitId] = go;
                    _combatUnitPositions[c.UnitId] = worldPos;

                    if (c.IsPlayerTeam && go.name.StartsWith("Blender_", StringComparison.Ordinal))
                    {
                        var anim = go.GetComponent<HeroAnimationController>() ?? go.AddComponent<HeroAnimationController>();
                        anim.ApplyProfile(c.UnitId == session.ArenaLeaderUnitId ? "hero_prince_anu" : "grao_arconte_lamina", combatStance: true);
                        _combatUnitAnimators[c.UnitId] = anim;
                        if (go.GetComponent<ZeroGDreadlockPhysics>() == null)
                            go.AddComponent<ZeroGDreadlockPhysics>();
                    }
                    else if (!c.IsPlayerTeam && go.name.StartsWith("Blender_", StringComparison.Ordinal))
                    {
                        var mobAnim = go.GetComponent<MonsterAnimationController>() ?? go.AddComponent<MonsterAnimationController>();
                        mobAnim.Initialize();
                        _arenaMonsterAnimators[c.UnitId] = mobAnim;
                    }
                }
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
                    string profileId = CharacterActionProfileCatalog.ResolveProfileIdForUnit(unit, unit.UnitId == mainHeroId, heroIsFemale);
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
                        if (motionProfile != null && !string.IsNullOrEmpty(motionProfile.ModelResourcePath) &&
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
                            var unitAnim = go.GetComponent<HeroAnimationController>() ?? go.AddComponent<HeroAnimationController>();
                            unitAnim.ApplyProfile(profileId, combatStance: true);
                            _combatUnitAnimators[unit.UnitId] = unitAnim;

                            if (go.GetComponent<ZeroGDreadlockPhysics>() == null)
                                go.AddComponent<ZeroGDreadlockPhysics>();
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

            RebuildHighlights(grid, hoverTile, moveTiles, attackTiles, aoeTiles);
        }

        public void EnsureOrSwapLiveHeroModel(GameSession session, WorldGrid3D grid)
        {
            if (session == null || session.PlayerSquad.Count == 0 || grid == null) return;
            var hero = session.PlayerSquad[0];
            float hy = GetWorldSurfaceY(grid, session.HeroMapTile.X, session.HeroMapTile.Z);
            GameSettingsManager.EnsureLoaded();
            string desiredProfileId = GameSettingsManager.GetActiveHeroProfileId();

            if (_liveHeroObject == null || _liveHeroUnitId != hero.UnitId || _liveHeroGender != GameSettingsManager.HeroGender || _liveHeroProfileId != desiredProfileId)
            {
                if (_liveHeroObject != null) SafeDestroy(_liveHeroObject);
                var tex = _art != null ? _art.GetUnitTexture(true, hero.ActiveJob) : null;
                _liveHeroGender = GameSettingsManager.HeroGender;
                _liveHeroProfileId = desiredProfileId;
                string heroModelPath = GameSettingsManager.GetHeroModelResourcePath();
                _liveHeroObject = SpawnModelOrBillboard("HeroPlayer", heroModelPath, tex, TileToWorldPos(session.HeroWorldX, session.HeroWorldZ, hy), 1.15f);
                _dynamicObjects.Remove(_liveHeroObject); // Persiste durante Rebuild ao andar para nao reiniciar o PlayableGraph!
                _liveHeroUnitId = hero.UnitId;
                _liveHeroIs3D = _liveHeroObject.name.StartsWith("Blender_");
                _liveHeroSmoothedY = _liveHeroIs3D ? hy : (hy + 0.575f);
                _hasLiveHeroSmoothedY = true;
                _liveHeroObject.transform.position = TileToWorldPos(session.HeroWorldX, session.HeroWorldZ, _liveHeroSmoothedY);
                _liveHeroObject.transform.rotation = Quaternion.Euler(0f, session.HeroYawDegrees, 0f);
                LiveHeroAnimator = _liveHeroObject.GetComponent<HeroAnimationController>() ?? _liveHeroObject.AddComponent<HeroAnimationController>();
                LiveHeroAnimator.ApplyProfile(desiredProfileId, combatStance: false);
                if (_liveHeroIs3D && _liveHeroObject.GetComponent<ZeroGDreadlockPhysics>() == null)
                    _liveHeroObject.AddComponent<ZeroGDreadlockPhysics>();
                AttachClickCollider(_liveHeroObject, hero.UnitId);
            }
            var eqCtrl = _liveHeroObject.GetComponent<CharacterVisualEquipmentController>() ?? _liveHeroObject.AddComponent<CharacterVisualEquipmentController>();
            eqCtrl.ApplyVisualLoadout(hero, session.MedicalBackpack);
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
                var inst = Instantiate(blenderPrefab, groundPos, Quaternion.identity, _entitiesRoot);
                inst.name = "Blender_" + objName;
                float worldScale = AAAVisualMaterialUpgrader.GetRecommendedWorldScale(objName, resourceModelPath);
                if (!Mathf.Approximately(worldScale, 1.0f))
                    inst.transform.localScale = Vector3.one * worldScale;

                AAAVisualMaterialUpgrader.UpgradeInstantiatedModel(inst, resourceModelPath);

                if (objName.StartsWith("Struct_") || objName.StartsWith("Res_"))
                {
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
            bool hideCubeUnderStage01 = _stage01MapController != null
                                        && _stage01MapController.IsActiveForCurrentPlanet
                                        && Mathf.Abs(coord.X) <= 18
                                        && Mathf.Abs(coord.Z) <= 18
                                        && (cell.Crop == null || !cell.Crop.IsTilled);
            mr.enabled = !hideCubeUnderStage01;
            mr.sharedMaterial = GetGroundMaterial(cell.Ground);
            mr.receiveShadows = true;
            mr.shadowCastingMode = ShadowCastingMode.Off;

            // Offset contínuo mundial de UV para que a textura 1024x1024 flua de um tile para o próximo sem repetir quadrados!
            if (_tileUvMpb == null) _tileUvMpb = new MaterialPropertyBlock();
            const float uvScale = 0.34f;
            _tileUvMpb.SetVector("_BaseMap_ST", new Vector4(uvScale, uvScale, coord.X * uvScale, coord.Z * uvScale));
            mr.SetPropertyBlock(_tileUvMpb);
        }

        private Material GetGroundMaterial(GroundType ground)
        {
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
            mat.SetFloat("_Smoothness", ground == GroundType.Water ? 0.85f : ground == GroundType.CrystalFloor ? 0.65f : 0.15f);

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
        }

        private void RebuildHighlights(
            WorldGrid3D grid,
            TileCoord hoverTile,
            List<TileCoord> moveTiles,
            List<TileCoord> attackTiles,
            List<TileCoord> aoeTiles)
        {
            foreach (var hq in _highlightQuads) SafeDestroy(hq);
            _highlightQuads.Clear();

            if (_hoverCursor != null)
            {
                float hy = GetWorldSurfaceY(grid, hoverTile.X, hoverTile.Z);
                _hoverCursor.transform.position = TileToWorldPos(hoverTile.X, hoverTile.Z, hy + 0.03f);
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

        private string ResolveFreeRoamArenaModelPath(FFXICombatant c, string leaderId)
        {
            if (!c.IsPlayerTeam)
            {
                var prof = MonsterBattleCatalog.Get(c.MonsterProfileId);
                if (prof != null && !string.IsNullOrEmpty(prof.ModelResourcePath))
                    return prof.ModelResourcePath;
                return "Models/unit_boss";
            }
            if (c.UnitId == leaderId) return GameSettingsManager.GetHeroModelResourcePath();
            if (!string.IsNullOrEmpty(c.VisualModelResourcePath)) return c.VisualModelResourcePath;
            if (c.UnitId.Contains("tank")) return "Models/Characters/Legendaries/Legendary_02_ValeriusKorr";
            if (c.UnitId.Contains("dd")) return "Models/Characters/Legendaries/Legendary_07_KieranAshvale";
            if (c.UnitId.Contains("healer")) return "Models/Characters/Legendaries/Legendary_01_AngelicaSolis";
            if (c.UnitId.Contains("burster")) return "Models/Characters/Classes/Class_17_TecelaNeon";
            return "Models/Characters/Hero_Male_Base";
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
            if (terrainMap.IsWhiteboxSandbox)
                EnsureWhiteboxMaterials();

            var plateauMat = terrainMap.IsWhiteboxSandbox
                ? _whiteboxCubeMat
                : GetHighlightMaterial("arena_plateau", new Color(0.26f, 0.74f, 0.64f, 0.88f));
            var plateauRimMat = GetHighlightMaterial("arena_plateau_rim", new Color(0.95f, 0.84f, 0.36f, 0.78f));
            var rampMat = terrainMap.IsWhiteboxSandbox
                ? _whiteboxRampMat
                : GetHighlightMaterial("arena_ramp", new Color(0.76f, 0.66f, 0.36f, 0.86f));
            var waterMat = GetHighlightMaterial("arena_water", new Color(0.10f, 0.68f, 0.98f, 0.58f));
            var pitMat = GetHighlightMaterial("arena_pit", terrainMap.IsWhiteboxSandbox
                ? new Color(0.45f, 0.48f, 0.56f, 0.88f)
                : new Color(0.18f, 0.14f, 0.28f, 0.78f));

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
                        cyl.GetComponent<MeshRenderer>().sharedMaterial = plateauMat;
                        _dynamicObjects.Add(cyl);

                        var rim = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                        SafeDestroy(rim.GetComponent<Collider>());
                        rim.name = $"Bridge_PlateauRim_{zne.ZoneId}";
                        rim.transform.SetParent(_worldRoot, false);
                        rim.transform.position = TileToWorldPos(zne.CenterX, zne.CenterZ, baseY + visH + 0.02f);
                        rim.transform.localScale = new Vector3(diam * 1.02f, 0.03f, diam * 1.02f);
                        rim.GetComponent<MeshRenderer>().sharedMaterial = plateauRimMat;
                        _dynamicObjects.Add(rim);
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

            // Drena eventos de ações/habilidades dos monstros -> dispara animações 3D (Attack/Skill/Hit/Death) + VFX AAA!
            var evList = session.ArenaCombat.PendingMonsterActionEvents;
            for (int i = 0; i < evList.Count; i++)
            {
                var ev = evList[i];
                if (_arenaMonsterAnimators.TryGetValue(ev.MonsterUnitId, out var mAnim) && mAnim != null)
                    mAnim.TriggerAction(ev.AnimationClip);

                if (_combatUnitPositions.TryGetValue(ev.MonsterUnitId, out var srcPos))
                {
                    Vector3 dstPos = (!string.IsNullOrEmpty(ev.TargetUnitId) && _combatUnitPositions.TryGetValue(ev.TargetUnitId, out var tPos))
                        ? tPos
                        : srcPos + Vector3.forward * 2f;
                    if (ev.IsTelegraphStart)
                        AetherMagicArtEffect3DController.PlaySkillEffect("mon_aura", srcPos, srcPos + Vector3.up * 0.6f, this);
                    else if (!string.IsNullOrEmpty(ev.VfxCueId))
                        AetherMagicArtEffect3DController.PlaySkillEffect(ev.VfxCueId, srcPos, dstPos, this);
                }
            }
            evList.Clear();

            foreach (var c in session.ArenaCombat.Combatants)
            {
                if (!_arenaCombatantObjects.TryGetValue(c.UnitId, out var go) || go == null) continue;
                if (!c.IsAlive)
                {
                    if (_arenaMonsterAnimators.TryGetValue(c.UnitId, out var deadAnim) && deadAnim != null)
                        deadAnim.TriggerAction("Death");
                    else if (go.activeSelf)
                        go.SetActive(false);
                    continue;
                }

                float floatHover = c.HasStatus(StatusEffectType.Float) ? 1.0f : 0f;
                float cy = ComputeArenaWorldY(grid, c.PositionX, c.PositionZ, c.ElevationY + floatHover);
                Vector3 targetPos = TileToWorldPos(c.PositionX, c.PositionZ, cy);
                go.transform.position = Vector3.Lerp(go.transform.position, targetPos, Mathf.Clamp01(dt * 14f));
                if (go.name.StartsWith("Blender_", StringComparison.Ordinal))
                {
                    Quaternion desiredRot = Quaternion.Euler(0f, c.FacingYawDeg, 0f);
                    go.transform.rotation = Quaternion.Slerp(go.transform.rotation, desiredRot, Mathf.Clamp01(dt * 12f));
                }
                if (!c.IsPlayerTeam && _arenaMonsterAnimators.TryGetValue(c.UnitId, out var mobAnim) && mobAnim != null)
                {
                    mobAnim.SetMoving(c.MovedThisTick);
                }
                _combatUnitPositions[c.UnitId] = go.transform.position;
                if (c.UnitId == session.ArenaLeaderUnitId && _waterController != null)
                {
                    _waterController.TickWaterInteraction(go.transform.position, dt);
                }
            }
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
                    && !go.name.StartsWith("RealisticWater_"))
                {
                    go.transform.rotation = faceCam;
                }
            }
        }
    }
}
