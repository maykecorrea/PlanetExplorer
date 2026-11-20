using System;
using System.Collections.Generic;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Combat;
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
        private HeroProtagonistGender _liveHeroGender = HeroProtagonistGender.Male;
        private float _liveHeroSmoothedY;
        private bool _hasLiveHeroSmoothedY;
        public HeroAnimationController LiveHeroAnimator { get; private set; }
        public GameObject LiveHeroObject => _liveHeroObject;

        private Transform _worldRoot;
        private Transform _entitiesRoot;
        private Transform _highlightsRoot;
        private HangarLaunchAndThrusterController _hangarController;
        private MothershipLandingAndGravityCollectorController _mothershipController;
        public MothershipLandingAndGravityCollectorController MothershipController => _mothershipController;
        private PetCompanionController _petController;
        public PetCompanionController PetController => _petController;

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
        }

        public void UpdateLiveWorldAnimations(GameSession session, float dt)
        {
            if (_hangarController != null)
                _hangarController.UpdateLive(session, this, dt);
            if (_mothershipController != null)
                _mothershipController.UpdateLive(session, this, dt);
            if (_petController != null)
                _petController.UpdateLive(session, this, dt);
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

        public void UpdateFreeHeroTransform(GameSession session, float rawInputX = 0f, float rawInputZ = 0f, float dt = 0f)
        {
            if (session == null || session.CurrentMode != GameModeState.FarmAndExplore) return;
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
                LiveHeroAnimator.UpdateLocomotion(rawInputX, rawInputZ, hy, dt);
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
                                // +0.015f acima do plano do tile elimina 100% do Z-fighting / flicker na base das construções
                                Vector3 structWorldPos = TileToWorldPos(cx, cz, originY + 0.015f);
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

            if (session.CurrentMode == GameModeState.TacticalCombat || session.CurrentMode == GameModeState.PvPArena)
            {
                if (_liveHeroObject != null)
                {
                    SafeDestroy(_liveHeroObject);
                    _liveHeroObject = null;
                    _liveHeroUnitId = null;
                    _hasLiveHeroSmoothedY = false;
                    LiveHeroAnimator = null;
                }
                string mainHeroId = session.PlayerSquad.Count > 0 ? session.PlayerSquad[0].UnitId : null;
                foreach (var unit in session.Combat.Units)
                {
                    if (!unit.IsAlive) continue;
                    float uy = GetWorldSurfaceY(grid, unit.Position.X, unit.Position.Z);
                    var tex = _art.GetUnitTexture(unit.IsPlayerTeam, unit.ActiveJob, unit.MonsterSpeciesId);
                    string resPath = $"Models/unit_{unit.UnitId}";
                    if (unit.IsPlayerTeam && Resources.Load<GameObject>(resPath) == null)
                        resPath = unit.UnitId == mainHeroId
                            ? GameSettingsManager.GetHeroModelResourcePath()
                            : "Models/Characters/Hero_Male_Base";
                    var go = SpawnModelOrBillboard($"Unit_{unit.UnitId}", resPath, tex, TileToWorldPos(unit.Position.X, unit.Position.Z, uy), 1.15f);
                    if (unit.IsPlayerTeam)
                    {
                        var eqCtrl = go.GetComponent<CharacterVisualEquipmentController>() ?? go.AddComponent<CharacterVisualEquipmentController>();
                        eqCtrl.ApplyVisualLoadout(unit, unit.UnitId == mainHeroId ? session.MedicalBackpack : null);
                        AttachClickCollider(go, unit.UnitId);
                    }
                    AttachUnitBars(go.transform, unit);
                    var vfxCtrl = go.GetComponent<AetherStatusVfx3DController>() ?? go.AddComponent<AetherStatusVfx3DController>();
                    vfxCtrl.BindUnit(unit);
                }
            }
            else if (session.PlayerSquad.Count > 0)
            {
                var hero = session.PlayerSquad[0];
                float hy = GetWorldSurfaceY(grid, session.HeroMapTile.X, session.HeroMapTile.Z);
                GameSettingsManager.EnsureLoaded();
                if (_liveHeroObject == null || _liveHeroUnitId != hero.UnitId || _liveHeroGender != GameSettingsManager.HeroGender)
                {
                    if (_liveHeroObject != null) SafeDestroy(_liveHeroObject);
                    var tex = _art.GetUnitTexture(true, hero.ActiveJob);
                    _liveHeroGender = GameSettingsManager.HeroGender;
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
                    AttachClickCollider(_liveHeroObject, hero.UnitId);
                }
                var eqCtrl = _liveHeroObject.GetComponent<CharacterVisualEquipmentController>() ?? _liveHeroObject.AddComponent<CharacterVisualEquipmentController>();
                eqCtrl.ApplyVisualLoadout(hero, session.MedicalBackpack);
            }

            // Pets (24h no Mapa Mundo seguindo o herói; ocultos em combate/PvP)
            if (_petController != null)
                _petController.UpdateLive(session, this, 0f);

            RebuildHighlights(grid, hoverTile, moveTiles, attackTiles, aoeTiles);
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
                if (go != null && !go.name.StartsWith("Bridge_") && !go.name.StartsWith("Blender_"))
                    go.transform.rotation = faceCam;
            }
        }
    }
}
