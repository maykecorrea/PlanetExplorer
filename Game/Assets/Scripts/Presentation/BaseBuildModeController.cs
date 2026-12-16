using System;
using System.Collections.Generic;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Base;
using PlanetDiscover.Core.World;
using PlanetDiscover.Presentation.Audio;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Modo Construção da Base (estilo StarCraft): palete AAA com miniaturas -> fantasma do prédio seguindo o cursor
    /// na grade (verde = válido / vermelho = inválido), [Espaço]/botão do meio/botão UI gira 90° (sem conflito com Tab),
    /// botão direito cancela, clique esquerdo confirma (paga via <see cref="GameSession.PlaceBaseBuilding"/>) com SFX e VFX holográfico.
    /// Toda a regra mora em <see cref="BasePlacementRules"/>; aqui é só apresentação.
    /// </summary>
    public sealed class BaseBuildModeController : MonoBehaviour
    {
        public const Key RotateKey = Key.Space;
        public const string RotateKeyLabel = "Espaço";
        public const string ConfirmBuildSfxResource = "Audio/SFX/ui/sfx_base_build_confirm";
        public const string HoverSfxResource = "Audio/SFX/ui/sfx_ui_hover_01";
        public const string RotateSfxResource = "Audio/SFX/ui/sfx_ui_tab_01";
        public const string ErrorSfxResource = "Audio/SFX/ui/sfx_ui_error_01";

        private const float GroundY = 0.45f;
        private const float GhostLift = 0.03f;

        private GameSession _session;
        private PlanetSurfaceRenderer _surface;
        private Action<string, bool> _toast;
        private Action _onPlaced;

        private GameObject _host;
        private UIDocument _document;
        private VisualElement _root;
        private VisualElement _palette;
        private Label _status;
        private Label _hint;
        private Button _rotateBtn;
        private readonly List<(BaseBuildingDefinition def, VisualElement card, Label state)> _cards =
            new List<(BaseBuildingDefinition, VisualElement, Label)>();

        private Transform _ghostRoot;
        private GameObject _ghostModel;
        private readonly List<GameObject> _ghostTiles = new List<GameObject>();
        private GameObject _revealOverlay;
        private Material _validMat;
        private Material _invalidMat;
        private Material _ghostModelMat;
        private Material _revealMat;

        private BaseBuildingDefinition _selected;
        private int _rotation;
        private BaseFootprintGrid _footprint;
        private BasePlacementEvaluation _lastEval;
        private bool _pointerOverUi;

        public bool IsOpen { get; private set; }
        public BaseBuildingDefinition Selected => _selected;
        public int RotationQuarterTurns => _rotation;
        public BasePlacementEvaluation LastEvaluation => _lastEval;

        public void Initialize(GameSession session, PlanetSurfaceRenderer surface, Action<string, bool> toast, Action onPlaced)
        {
            _session = session;
            _surface = surface;
            _toast = toast;
            _onPlaced = onPlaced;
        }

        public void Open()
        {
            EnsureBuilt();
            IsOpen = true;
            _root.style.display = DisplayStyle.Flex;
            RefreshFootprint();
            RefreshCards();
            RefreshRotateButton();
            SetStatus("Escolha uma estrutura no palete para projetar na colônia.", true);
            GameAudioManager.PlaySfxGlobal(GameSfxKind.UiOpenModal, 0.72f);
        }

        public void Close()
        {
            bool wasOpen = IsOpen;
            IsOpen = false;
            CancelSelection(playSfx: false);
            if (_root != null) _root.style.display = DisplayStyle.None;
            if (_revealOverlay != null) _revealOverlay.SetActive(false);
            if (wasOpen) GameAudioManager.PlaySfxGlobal(GameSfxKind.UiCloseModal, 0.65f);
        }

        public void Select(string buildingId)
        {
            if (!BaseBuildingCatalog.TryGet(buildingId, out var def) || def.IsHeadquarters) return;
            _selected = def;
            _rotation = 0;
            RebuildGhostModel();
            RefreshCards();
            RefreshRotateButton();
            SetStatus($"{def.NamePt} ({def.Width}×{def.Depth}) selecionado — posicione na área revelada.", true);
            GameAudioManager.PlaySfxGlobal(GameSfxKind.UiClick, 0.78f);
        }

        public void CancelSelection() => CancelSelection(playSfx: true);

        private void CancelSelection(bool playSfx)
        {
            bool hadSelection = _selected != null;
            _selected = null;
            _lastEval = null;
            if (_ghostModel != null) Destroy(_ghostModel);
            _ghostModel = null;
            SetGhostTileCount(0);
            RefreshCards();
            RefreshRotateButton();
            if (playSfx && hadSelection) GameAudioManager.PlaySfxGlobal(GameSfxKind.UiCloseModal, 0.55f);
        }

        public void Rotate()
        {
            if (_selected == null) return;
            _rotation = BasePlacementRules.NormalizeRotation(_rotation + 1);
            if (_ghostModel != null)
                _ghostModel.transform.localRotation = Quaternion.Euler(0f, 90f * _rotation, 0f) * _ghostModelBaseRotation;
            RefreshRotateButton();
            GameAudioManager.PlaySfxResourceGlobal(RotateSfxResource, 0.72f);
        }

        /// <summary>Avalia o fantasma com o cursor neste tile (usado pelo Update e pelos testes).</summary>
        public BasePlacementEvaluation UpdateGhostAtTile(int cursorX, int cursorZ)
        {
            if (_selected == null || _session == null) return null;
            BasePlacementRules.RotatedSize(_selected, _rotation, out int w, out int d);
            var origin = BasePlacementRules.OriginFromCursor(cursorX, cursorZ, w, d);
            _lastEval = _session.EvaluateBaseBuildingPlacement(_selected.Id, origin.X, origin.Z, _rotation, _footprint);
            DrawGhost(_lastEval);
            SetStatus(_lastEval.Message, _lastEval.IsValid);
            return _lastEval;
        }

        public bool ConfirmPlacement()
        {
            if (_selected == null || _lastEval == null) return false;
            var placedEval = _lastEval;
            var res = _session.PlaceBaseBuilding(_selected.Id, placedEval.OriginX, placedEval.OriginZ, _rotation);
            _toast?.Invoke(res.Message, res.Ok);
            if (!res.Ok)
            {
                GameAudioManager.PlaySfxResourceGlobal(ErrorSfxResource, 0.80f);
                return false;
            }

            float s = PlanetSurfaceRenderer.TileScale;
            Vector3 worldCenter = new Vector3(
                (placedEval.OriginX + (placedEval.Width - 1) * 0.5f) * s,
                GroundY + 0.04f,
                (placedEval.OriginZ + (placedEval.Depth - 1) * 0.5f) * s);
            SpawnConstructionVfx(worldCenter, placedEval.Width, placedEval.Depth);
            GameAudioManager.PlaySfxResourceGlobal(ConfirmBuildSfxResource, 0.90f);

            CancelSelection(playSfx: false);
            RefreshFootprint();
            RefreshCards();
            _onPlaced?.Invoke();
            return true;
        }

        private void Update()
        {
            if (!IsOpen || _session == null) return;
            if (_session.CurrentMode != GameModeState.FarmAndExplore || !_session.IsActivePlanetConquered)
            {
                Close();
                return;
            }

            var mouse = Mouse.current;
            var kb = Keyboard.current;
            if (kb != null && kb[RotateKey].wasPressedThisFrame) Rotate();
            if (mouse == null) return;
            if (mouse.middleButton.wasPressedThisFrame) Rotate();
            if (mouse.rightButton.wasPressedThisFrame)
            {
                if (_selected != null) CancelSelection();
                else Close();
                return;
            }

            if (_selected == null || _pointerOverUi) return;
            var cam = Camera.main;
            if (cam == null) return;
            Ray ray = cam.ScreenPointToRay(mouse.position.ReadValue());
            var plane = new Plane(Vector3.up, new Vector3(0f, GroundY, 0f));
            if (!plane.Raycast(ray, out float dist)) return;
            Vector3 p = ray.GetPoint(dist);
            int tx = Mathf.RoundToInt(p.x / PlanetSurfaceRenderer.TileScale);
            int tz = Mathf.RoundToInt(p.z / PlanetSurfaceRenderer.TileScale);
            UpdateGhostAtTile(tx, tz);
            if (mouse.leftButton.wasPressedThisFrame) ConfirmPlacement();
        }

        private void OnDestroy()
        {
            if (_host != null) Destroy(_host);
        }

        // ------------------------------------------------------------------ VFX de confirmação AAA

        private static void SpawnConstructionVfx(Vector3 center, int widthTiles, int depthTiles)
        {
            if (!Application.isPlaying) return;
            var fxGo = new GameObject("BaseBuildConstructionVfx");
            fxGo.transform.position = center;
            var fx = fxGo.AddComponent<BaseBuildConstructionFx>();
            float radius = Mathf.Max(widthTiles, depthTiles) * PlanetSurfaceRenderer.TileScale * 0.56f;
            fx.Launch(radius);
        }

        private sealed class BaseBuildConstructionFx : MonoBehaviour
        {
            private const float Duration = 1.35f;
            private float _elapsed;
            private float _baseRadius;
            private LineRenderer _ring;
            private Transform _beam;
            private Material _beamMat;
            private Material _ringMat;
            private const int RingSegments = 48;

            public void Launch(float radius)
            {
                _baseRadius = Mathf.Max(1.4f, radius);

                // 1. Anel holográfico expansivo dourado-ciano no chão
                var ringGo = new GameObject("HoloRing");
                ringGo.transform.SetParent(transform, false);
                _ring = ringGo.AddComponent<LineRenderer>();
                _ring.useWorldSpace = false;
                _ring.loop = true;
                _ring.positionCount = RingSegments;
                _ring.startWidth = 0.22f;
                _ring.endWidth = 0.22f;
                _ring.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                _ring.receiveShadows = false;
                _ringMat = MakeTransparent(new Color(0.32f, 0.95f, 1.0f, 0.92f));
                _ring.sharedMaterial = _ringMat;
                UpdateRingRadius(_baseRadius * 0.55f);

                // 2. Coluna de projeção holográfica ascendente
                var beamGo = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                beamGo.name = "HoloScanBeam";
                Destroy(beamGo.GetComponent<Collider>());
                beamGo.transform.SetParent(transform, false);
                beamGo.transform.localPosition = new Vector3(0f, 1.4f, 0f);
                beamGo.transform.localScale = new Vector3(_baseRadius * 1.45f, 1.4f, _baseRadius * 1.45f);
                _beam = beamGo.transform;
                var bmr = beamGo.GetComponent<MeshRenderer>();
                bmr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                bmr.receiveShadows = false;
                _beamMat = MakeTransparent(new Color(1.0f, 0.84f, 0.38f, 0.34f));
                bmr.sharedMaterial = _beamMat;

                // 3. Partículas leves ascendentes (fagulhas de energia dourado-ciano)
                var psGo = new GameObject("HoloSparks");
                psGo.transform.SetParent(transform, false);
                var ps = psGo.AddComponent<ParticleSystem>();
                var main = ps.main;
                main.duration = 0.65f;
                main.loop = false;
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.55f, 1.05f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(1.4f, 3.6f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.10f, 0.24f);
                main.startColor = new ParticleSystem.MinMaxGradient(
                    new Color(0.35f, 0.96f, 1.0f, 0.95f),
                    new Color(1.0f, 0.85f, 0.38f, 0.95f));
                main.gravityModifier = -0.25f;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                main.maxParticles = 40;

                var emission = ps.emission;
                emission.rateOverTime = 0f;
                emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 28) });

                var shape = ps.shape;
                shape.shapeType = ParticleSystemShapeType.Circle;
                shape.radius = _baseRadius * 0.85f;
                shape.rotation = new Vector3(90f, 0f, 0f);

                var colOverLife = ps.colorOverLifetime;
                colOverLife.enabled = true;
                var grad = new Gradient();
                grad.SetKeys(
                    new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.45f, 0.95f, 1f), 1f) },
                    new[] { new GradientAlphaKey(0.95f, 0f), new GradientAlphaKey(0.85f, 0.45f), new GradientAlphaKey(0f, 1f) });
                colOverLife.color = new ParticleSystem.MinMaxGradient(grad);

                var psr = psGo.GetComponent<ParticleSystemRenderer>();
                var pSh = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                       ?? Shader.Find("Particles/Standard Unlit")
                       ?? Shader.Find("Sprites/Default");
                if (pSh != null)
                {
                    var pm = new Material(pSh);
                    pm.SetColor("_BaseColor", Color.white);
                    pm.color = Color.white;
                    psr.sharedMaterial = pm;
                }
                ps.Play();
            }

            private void UpdateRingRadius(float r)
            {
                if (_ring == null) return;
                for (int i = 0; i < RingSegments; i++)
                {
                    float a = (i / (float)RingSegments) * Mathf.PI * 2f;
                    _ring.SetPosition(i, new Vector3(Mathf.Cos(a) * r, 0.08f, Mathf.Sin(a) * r));
                }
            }

            private void Update()
            {
                _elapsed += Time.deltaTime;
                float u = Mathf.Clamp01(_elapsed / Duration);
                float easeOut = 1f - (1f - u) * (1f - u);

                if (_ring != null && _ringMat != null)
                {
                    UpdateRingRadius(Mathf.Lerp(_baseRadius * 0.55f, _baseRadius * 1.65f, easeOut));
                    float width = Mathf.Lerp(0.24f, 0.03f, u);
                    _ring.startWidth = width;
                    _ring.endWidth = width;
                    var rc = Color.Lerp(new Color(1.0f, 0.86f, 0.40f, 0.95f), new Color(0.28f, 0.94f, 1.0f, 0f), u);
                    _ringMat.SetColor("_BaseColor", rc);
                    _ringMat.color = rc;
                }

                if (_beam != null && _beamMat != null)
                {
                    float bu = Mathf.Clamp01(_elapsed / (Duration * 0.72f));
                    float h = Mathf.Lerp(0.5f, 3.2f, bu);
                    float w = Mathf.Lerp(_baseRadius * 1.45f, _baseRadius * 0.95f, bu);
                    _beam.localPosition = new Vector3(0f, h, 0f);
                    _beam.localScale = new Vector3(w, h, w);
                    var bc = new Color(0.45f, 0.92f, 1.0f, Mathf.Lerp(0.32f, 0f, bu * bu));
                    _beamMat.SetColor("_BaseColor", bc);
                    _beamMat.color = bc;
                }

                if (_elapsed >= Duration) Destroy(gameObject);
            }
        }

        // ------------------------------------------------------------------ fantasma

        private Quaternion _ghostModelBaseRotation = Quaternion.identity;

        private void RebuildGhostModel()
        {
            EnsureGhostRoot();
            if (_ghostModel != null) Destroy(_ghostModel);
            _ghostModel = null;
            var prefab = string.IsNullOrEmpty(_selected?.ModelResourcePath) ? null : Resources.Load<GameObject>(_selected.ModelResourcePath);
            if (prefab == null) return;
            _ghostModel = Instantiate(prefab, _ghostRoot);
            _ghostModel.name = "BuildGhost_" + _selected.Id;
            _ghostModelBaseRotation = prefab.transform.localRotation;
            _ghostModel.transform.localRotation = _ghostModelBaseRotation;
            _ghostModel.transform.localScale = prefab.transform.localScale * _selected.ModelScale;
            foreach (var col in _ghostModel.GetComponentsInChildren<Collider>(true)) Destroy(col);
            foreach (var r in _ghostModel.GetComponentsInChildren<Renderer>(true))
            {
                var mats = new Material[r.sharedMaterials.Length];
                for (int i = 0; i < mats.Length; i++) mats[i] = _ghostModelMat;
                r.sharedMaterials = mats;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        private void DrawGhost(BasePlacementEvaluation ev)
        {
            EnsureGhostRoot();
            SetGhostTileCount(ev.Tiles.Count);
            float s = PlanetSurfaceRenderer.TileScale;
            for (int i = 0; i < ev.Tiles.Count; i++)
            {
                var t = ev.Tiles[i];
                var q = _ghostTiles[i];
                q.transform.position = new Vector3(t.X * s, GroundY + GhostLift, t.Z * s);
                q.GetComponent<MeshRenderer>().sharedMaterial = ev.TileValid[i] && ev.IsValid ? _validMat : _invalidMat;
            }
            if (_ghostModel != null)
            {
                float cx = (ev.OriginX + (ev.Width - 1) * 0.5f) * s;
                float cz = (ev.OriginZ + (ev.Depth - 1) * 0.5f) * s;
                _ghostModel.transform.position = new Vector3(cx, GroundY + GhostLift, cz);
                var tint = ev.IsValid ? new Color(0.35f, 1f, 0.55f, 0.42f) : new Color(1f, 0.3f, 0.28f, 0.42f);
                _ghostModelMat.SetColor("_BaseColor", tint);
                _ghostModelMat.color = tint;
            }
        }

        private void SetGhostTileCount(int n)
        {
            EnsureGhostRoot();
            while (_ghostTiles.Count < n)
            {
                var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
                Destroy(q.GetComponent<Collider>());
                q.name = "BuildGhostTile";
                q.transform.SetParent(_ghostRoot, false);
                q.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
                q.transform.localScale = Vector3.one * (PlanetSurfaceRenderer.TileScale * 0.94f);
                q.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                _ghostTiles.Add(q);
            }
            for (int i = 0; i < _ghostTiles.Count; i++) _ghostTiles[i].SetActive(i < n);
        }

        /// <summary>Overlay ciano dos tiles construíveis e revelados (a "névoa" da base que o QG e os prédios abrem).</summary>
        private void RebuildRevealOverlay()
        {
            EnsureGhostRoot();
            if (_revealOverlay == null)
            {
                _revealOverlay = new GameObject("BuildRevealOverlay");
                _revealOverlay.transform.SetParent(_ghostRoot, false);
                _revealOverlay.AddComponent<MeshFilter>();
                var mr = _revealOverlay.AddComponent<MeshRenderer>();
                mr.sharedMaterial = _revealMat;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            var verts = new List<Vector3>();
            var tris = new List<int>();
            float s = PlanetSurfaceRenderer.TileScale, h = s * 0.46f, y = GroundY + 0.012f;
            var z0 = _footprint.Zone;
            for (int z = z0.MinZ; z <= z0.MaxZ; z++)
            {
                for (int x = z0.MinX; x <= z0.MaxX; x++)
                {
                    if (!_footprint.IsGroundBuildable(x, z) || _footprint.IsOccupied(x, z)) continue;
                    if (!BasePlacementRules.IsRevealed(_footprint, x, z)) continue;
                    int b = verts.Count;
                    float cx = x * s, cz = z * s;
                    verts.Add(new Vector3(cx - h, y, cz - h));
                    verts.Add(new Vector3(cx - h, y, cz + h));
                    verts.Add(new Vector3(cx + h, y, cz + h));
                    verts.Add(new Vector3(cx + h, y, cz - h));
                    tris.Add(b); tris.Add(b + 1); tris.Add(b + 2);
                    tris.Add(b); tris.Add(b + 2); tris.Add(b + 3);
                }
            }
            var mesh = new Mesh { name = "BuildRevealOverlayMesh", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            _revealOverlay.GetComponent<MeshFilter>().sharedMesh = mesh;
            _revealOverlay.SetActive(IsOpen);
        }

        private void RefreshFootprint()
        {
            _footprint = _session != null ? _session.GetActiveBaseFootprint() : new BaseFootprintGrid(BaseBuildZone.Default);
            RebuildRevealOverlay();
        }

        private void EnsureGhostRoot()
        {
            if (_ghostRoot != null) return;
            _ghostRoot = new GameObject("BaseBuildGhostRoot").transform;
            _validMat = MakeTransparent(new Color(0.22f, 0.95f, 0.45f, 0.45f));
            _invalidMat = MakeTransparent(new Color(1f, 0.22f, 0.2f, 0.5f));
            _ghostModelMat = MakeTransparent(new Color(0.35f, 1f, 0.55f, 0.42f));
            _revealMat = MakeTransparent(new Color(0.25f, 0.85f, 1f, 0.14f));
        }

        private static Material MakeTransparent(Color c)
        {
            var template = Resources.Load<Material>("HD2D_TransparentTemplate");
            Material m;
            if (template != null) m = new Material(template);
            else
            {
                var sh = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
                m = new Material(sh);
                m.SetFloat("_Surface", 1f);
                m.SetFloat("_Blend", 0f);
                m.SetFloat("_ZWrite", 0f);
                m.SetOverrideTag("RenderType", "Transparent");
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
                m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            }
            m.SetColor("_BaseColor", c);
            m.color = c;
            return m;
        }

        // ------------------------------------------------------------------ UI do palete AAA

        private void EnsureBuilt()
        {
            if (_host != null) return;
            _host = new GameObject("BaseBuildModeUI");
            _host.transform.SetParent(transform, false);
            _document = _host.AddComponent<UIDocument>();
            var ps = ScriptableObject.CreateInstance<PanelSettings>();
            ps.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            ps.referenceResolution = new Vector2Int(1920, 1080);
            ps.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
            ps.match = 0.5f;
            ps.sortingOrder = 260;
            _document.panelSettings = ps;

            _root = _document.rootVisualElement;
            _root.pickingMode = PickingMode.Ignore;
            _root.style.position = Position.Absolute;
            _root.style.left = 0; _root.style.right = 0; _root.style.top = 0; _root.style.bottom = 0;

            var dock = new VisualElement { name = "base_build_dock" };
            dock.style.position = Position.Absolute;
            dock.style.bottom = 148;
            dock.style.left = 0; dock.style.right = 0;
            dock.style.alignItems = Align.Center;
            dock.pickingMode = PickingMode.Ignore;
            _root.Add(dock);

            var panel = new VisualElement { name = "base_build_panel" };
            panel.style.paddingLeft = 18; panel.style.paddingRight = 18; panel.style.paddingTop = 12; panel.style.paddingBottom = 12;
            panel.style.backgroundColor = new Color(0.022f, 0.048f, 0.105f, 0.94f);
            SetBorder(panel, new Color(0.28f, 0.84f, 0.96f, 0.88f), 1.5f, 12);
            panel.RegisterCallback<PointerEnterEvent>(_ => _pointerOverUi = true);
            panel.RegisterCallback<PointerLeaveEvent>(_ => _pointerOverUi = false);
            dock.Add(panel);

            var header = new VisualElement();
            header.style.flexDirection = FlexDirection.Row;
            header.style.justifyContent = Justify.SpaceBetween;
            header.style.alignItems = Align.Center;
            header.style.paddingBottom = 8;
            header.style.borderBottomWidth = 1f;
            header.style.borderBottomColor = new Color(0.24f, 0.64f, 0.84f, 0.35f);

            var titleWrap = new VisualElement();
            titleWrap.style.flexDirection = FlexDirection.Column;
            var title = new Label("✦ MODO CONSTRUÇÃO · BASE TERRA NOVA");
            title.style.fontSize = 15;
            title.style.unityFontStyleAndWeight = FontStyle.Bold;
            title.style.color = new Color(1f, 0.86f, 0.44f);
            titleWrap.Add(title);
            header.Add(titleWrap);

            var headerBtns = new VisualElement();
            headerBtns.style.flexDirection = FlexDirection.Row;
            headerBtns.style.alignItems = Align.Center;

            _rotateBtn = new Button(Rotate) { name = "base_build_rotate_btn", text = $"↻ GIRAR 90° [{RotateKeyLabel}]" };
            _rotateBtn.style.marginRight = 8;
            _rotateBtn.style.paddingLeft = 10; _rotateBtn.style.paddingRight = 10;
            _rotateBtn.style.paddingTop = 4; _rotateBtn.style.paddingBottom = 4;
            _rotateBtn.style.fontSize = 11;
            _rotateBtn.style.unityFontStyleAndWeight = FontStyle.Bold;
            _rotateBtn.style.backgroundColor = new Color(0.07f, 0.24f, 0.36f, 0.95f);
            _rotateBtn.style.color = new Color(0.68f, 0.96f, 1f);
            SetBorder(_rotateBtn, new Color(0.28f, 0.82f, 0.96f, 0.8f), 1f, 6);
            headerBtns.Add(_rotateBtn);

            var close = new Button(Close) { name = "base_build_close_btn", text = "✕ FECHAR" };
            close.style.paddingLeft = 10; close.style.paddingRight = 10;
            close.style.paddingTop = 4; close.style.paddingBottom = 4;
            close.style.fontSize = 11;
            close.style.unityFontStyleAndWeight = FontStyle.Bold;
            close.style.backgroundColor = new Color(0.42f, 0.14f, 0.19f, 0.95f);
            close.style.color = Color.white;
            SetBorder(close, new Color(0.95f, 0.42f, 0.48f, 0.7f), 1f, 6);
            headerBtns.Add(close);
            header.Add(headerBtns);
            panel.Add(header);

            _palette = new VisualElement { name = "base_build_palette" };
            _palette.style.flexDirection = FlexDirection.Row;
            _palette.style.flexWrap = Wrap.Wrap;
            _palette.style.justifyContent = Justify.Center;
            _palette.style.marginTop = 10;
            panel.Add(_palette);

            foreach (var def in BaseBuildingCatalog.Palette())
                _palette.Add(BuildCard(def));

            _status = new Label();
            _status.style.marginTop = 8;
            _status.style.fontSize = 13;
            _status.style.unityFontStyleAndWeight = FontStyle.Bold;
            _status.style.unityTextAlign = TextAnchor.MiddleCenter;
            panel.Add(_status);

            _hint = new Label($"Clique esquerdo: construir  ·  [{RotateKeyLabel}] / botão do meio: girar 90°  ·  Botão direito: cancelar");
            _hint.style.marginTop = 2;
            _hint.style.fontSize = 11;
            _hint.style.color = new Color(0.64f, 0.80f, 0.92f);
            _hint.style.unityTextAlign = TextAnchor.MiddleCenter;
            panel.Add(_hint);
        }

        private VisualElement BuildCard(BaseBuildingDefinition def)
        {
            var card = new Button(() => Select(def.Id)) { name = "card_" + def.Id };
            card.text = string.Empty;
            card.style.width = 136;
            card.style.marginLeft = 5; card.style.marginRight = 5; card.style.marginBottom = 4;
            card.style.paddingLeft = 6; card.style.paddingRight = 6; card.style.paddingTop = 6; card.style.paddingBottom = 7;
            card.style.flexDirection = FlexDirection.Column;
            card.style.alignItems = Align.Center;
            card.style.backgroundColor = new Color(0.045f, 0.095f, 0.195f, 0.96f);
            SetBorder(card, new Color(0.24f, 0.56f, 0.80f, 0.85f), 1.2f, 9);

            card.RegisterCallback<PointerEnterEvent>(_ =>
            {
                if (!card.enabledSelf) return;
                card.style.backgroundColor = new Color(0.075f, 0.165f, 0.30f, 0.98f);
                if (_selected != def)
                    SetBorder(card, new Color(0.38f, 0.92f, 1.0f, 0.95f), 1.5f, 9);
                GameAudioManager.PlaySfxResourceGlobal(HoverSfxResource, 0.42f);
            });
            card.RegisterCallback<PointerLeaveEvent>(_ =>
            {
                card.style.backgroundColor = new Color(0.045f, 0.095f, 0.195f, 0.96f);
                bool sel = _selected == def;
                SetBorder(card, sel ? new Color(1f, 0.84f, 0.34f, 1f) : new Color(0.24f, 0.56f, 0.80f, 0.85f), sel ? 2f : 1.2f, 9);
            });

            var thumb = new VisualElement();
            thumb.style.width = 120; thumb.style.height = 76;
            thumb.style.justifyContent = Justify.Center;
            thumb.style.alignItems = Align.Center;
            thumb.style.overflow = Overflow.Hidden;
            SetBorder(thumb, new Color(0.30f, 0.72f, 0.95f, 0.65f), 1f, 6);
            var tex = Resources.Load<Texture2D>(def.ThumbnailResourcePath);
            if (tex != null)
            {
                thumb.style.backgroundImage = new StyleBackground(tex);
                thumb.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Cover);
            }
            else
            {
                thumb.style.backgroundColor = new Color(0.08f, 0.18f, 0.32f, 1f);
                var glyph = new Label(Initials(def.NamePt));
                glyph.style.fontSize = 26;
                glyph.style.unityFontStyleAndWeight = FontStyle.Bold;
                glyph.style.color = new Color(0.55f, 0.88f, 1f, 0.95f);
                thumb.Add(glyph);
            }

            var sizeBadge = new Label($"{def.Width}×{def.Depth}");
            sizeBadge.style.position = Position.Absolute;
            sizeBadge.style.right = 4; sizeBadge.style.bottom = 3;
            sizeBadge.style.paddingLeft = 4; sizeBadge.style.paddingRight = 4;
            sizeBadge.style.paddingTop = 1; sizeBadge.style.paddingBottom = 1;
            sizeBadge.style.fontSize = 9;
            sizeBadge.style.unityFontStyleAndWeight = FontStyle.Bold;
            sizeBadge.style.backgroundColor = new Color(0.02f, 0.06f, 0.14f, 0.82f);
            sizeBadge.style.color = new Color(0.72f, 0.95f, 1f);
            SetBorder(sizeBadge, new Color(0.30f, 0.75f, 0.95f, 0.55f), 1f, 4);
            thumb.Add(sizeBadge);
            card.Add(thumb);

            var name = new Label(def.NamePt);
            name.style.fontSize = 12;
            name.style.unityFontStyleAndWeight = FontStyle.Bold;
            name.style.color = Color.white;
            name.style.marginTop = 5;
            name.style.whiteSpace = WhiteSpace.Normal;
            name.style.unityTextAlign = TextAnchor.MiddleCenter;
            card.Add(name);

            var cost = new Label($"{def.Cost.Sovereigns:N0} SOB\n{def.Cost.Metals}M · {def.Cost.Minerals}Min · {def.Cost.Organic}Org");
            cost.style.fontSize = 10;
            cost.style.color = new Color(1f, 0.86f, 0.5f);
            cost.style.unityTextAlign = TextAnchor.MiddleCenter;
            card.Add(cost);

            var state = new Label();
            state.style.fontSize = 10;
            state.style.marginTop = 2;
            state.style.unityFontStyleAndWeight = FontStyle.Bold;
            state.style.unityTextAlign = TextAnchor.MiddleCenter;
            card.Add(state);

            card.tooltip = $"{def.NamePt} ({def.Width}×{def.Depth}) — {def.RolePt}";
            _cards.Add((def, card, state));
            return card;
        }

        private void RefreshRotateButton()
        {
            if (_rotateBtn == null) return;
            bool hasSel = _selected != null;
            _rotateBtn.SetEnabled(hasSel);
            int deg = BasePlacementRules.NormalizeRotation(_rotation) * 90;
            _rotateBtn.text = hasSel ? $"↻ GIRAR ({deg}°) [{RotateKeyLabel}]" : $"↻ GIRAR 90° [{RotateKeyLabel}]";
        }

        private void RefreshCards()
        {
            if (_session == null) return;
            for (int i = 0; i < _cards.Count; i++)
            {
                var (def, card, state) = _cards[i];
                bool built = _footprint != null && _footprint.CountOf(def.Id) >= def.MaxCount;
                bool afford = _session.CanAffordBaseBuilding(def);
                bool selected = _selected == def;
                state.text = built ? "✓ CONSTRUÍDO" : selected ? "▸ POSICIONANDO" : afford ? "DISPONÍVEL" : "SEM RECURSOS";
                state.style.color = built
                    ? new Color(0.45f, 0.96f, 0.68f)
                    : selected
                        ? new Color(1f, 0.88f, 0.36f)
                        : afford
                            ? new Color(0.54f, 0.92f, 1f)
                            : new Color(1f, 0.45f, 0.42f);
                card.SetEnabled(!built);
                SetBorder(card, selected ? new Color(1f, 0.84f, 0.34f, 1f) : new Color(0.24f, 0.56f, 0.80f, 0.85f), selected ? 2f : 1.2f, 9);
            }
        }

        private void SetStatus(string text, bool ok)
        {
            if (_status == null) return;
            _status.text = text ?? string.Empty;
            _status.style.color = ok ? new Color(0.55f, 1f, 0.72f) : new Color(1f, 0.52f, 0.45f);
        }

        private static string Initials(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return "?";
            var parts = name.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            string a = parts[0].Substring(0, 1);
            string b = parts.Length > 1 ? parts[parts.Length - 1].Substring(0, 1) : string.Empty;
            return (a + b).ToUpperInvariant();
        }

        private static void SetBorder(VisualElement e, Color c, float w, float radius)
        {
            e.style.borderTopColor = c; e.style.borderBottomColor = c; e.style.borderLeftColor = c; e.style.borderRightColor = c;
            e.style.borderTopWidth = w; e.style.borderBottomWidth = w; e.style.borderLeftWidth = w; e.style.borderRightWidth = w;
            e.style.borderTopLeftRadius = radius; e.style.borderTopRightRadius = radius;
            e.style.borderBottomLeftRadius = radius; e.style.borderBottomRightRadius = radius;
        }
    }
}
