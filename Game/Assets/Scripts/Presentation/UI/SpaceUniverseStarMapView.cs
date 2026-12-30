using System;
using System.Collections.Generic;
using PlanetDiscover.Backend;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Core.SquadBattle;
using PlanetDiscover.Core.World;
using PlanetDiscover.Presentation.Input;
using UnityEngine;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>Filtro do Atlas Estelar (chips da lateral do mapa expandido).</summary>
    public enum StarMapFilter
    {
        All = 0,
        Story = 1,
        Exploration = 2,
        MyBases = 3
    }

    /// <summary>
    /// Atlas Estelar AAA do Voo Espacial 3D (UI Toolkit):
    /// - vista ESQUEMÁTICA padrão (StarMapAtlasRules): Sol no centro, anel da história em ordem de capítulo, 2 anéis de exploração,
    ///   anel tracejado dos planetas secretos e as 4 anomalias nas diagonais — nada se sobrepõe; vista REAL opcional (posições orbitais vivas);
    /// - planetas texturizados (mesmo albedo do mundo 3D) recortados em esfera, com sombreamento do lado noturno, luz de borda e atmosfera fina;
    /// - campo estelar animado com parallax + nebulosa suave; rota pontilhada da Nave-Mãe; corsários do setor;
    /// - rótulos com sombra/contorno e anticolisão (prioridade: alvo/hover > história > exploração), selo de capítulo e ícones de status
    ///   (capital/1ª base, conquistado, hostil com contagem, bloqueado);
    /// - zoom ancorado no cursor, arrastar para mover, clique = focar com câmera suave (expandido) ou piloto automático (compacto),
    ///   duplo clique = viajar, botão direito = só selecionar, tooltip de hover, busca e filtros.
    /// Planetas secretos só aparecem depois de descobertos (passar perto ou conquistar).
    /// </summary>
    public sealed partial class SpaceUniverseStarMapView : IDisposable
    {
        private const int KindSun = 0, KindPlanet = 1, KindHub = 2, KindBlackHole = 3;

        private sealed class Marker
        {
            public string Id;
            public int Kind;
            public float Rx, Ry, Rz; // posição real (m)
            public float Wx, Wz;     // posição exibida (esquema ou real)
            public float SurfaceR;
            public float DockOrbitR;
            public float OrbitR;
            public float SemiMajorAxis;
            public float Eccentricity;
            public float InclinationDeg;
            public float LonAscNodeDeg;
            public float ArgPeriapsisDeg;
            public float OrbitPeriodDays;
            public float RealOrbitalVelKmS;
            public float GameOrbitalVelMS;
            public float MassEarthUnits;
            public float BulkDensityGPerCm3;
            public float SurfaceGravityG;
            public float EscapeVelocityKmS;
            public float RotationPeriodHours;
            public float AxialTiltDeg;
            public bool IsRetrograde;
            public CosmicVec3 Velocity;
            public float Rpx;
            public Color Col;
            public string Name;
            public string Subtitle;
            public string Chapter;
            public StarMapSection Section;
            public int Enemies;
            public bool Conquered;
            public bool FirstBase;
            public bool IsFoundedFirstBase;
            public bool OrbitCleared;
            public bool UnderSiege;
            public PlanetConquestStage ConquestStage;
            public PlanetConquestRecord ConquestRecord;
            public bool Locked;
            public bool Dim;
            public bool IsPlanetHub;
            public int VisualIdx;
            public StarMapPoint P;
        }

        private sealed class LabelSlot
        {
            public VisualElement Box;
            public Label Name;
            public Label Badge;
        }

        private struct StarDot { public float X, Y, Size, Phase, Depth; }
        private struct NebulaBlob { public float X, Y, R; public Color C; }

        public VisualElement Root { get; }
        public bool IsExpanded { get; }
        public bool RealScale { get; private set; }
        public StarMapFilter Filter { get; private set; } = StarMapFilter.All;
        public string SearchQuery { get; private set; } = "";

        /// <summary>Clique esquerdo (compacto) ou duplo clique (expandido) num planeta/hub: viajar (piloto automático + pouso).</summary>
        public event Action<string> OnBodyActivated;
        /// <summary>Clique direito, ou clique esquerdo no expandido: apenas seleciona o alvo.</summary>
        public event Action<string> OnBodySelected;
        /// <summary>Clique num buraco negro (Dobra até a borda segura de observação).</summary>
        public event Action<string> OnBlackHoleActivated;
        /// <summary>Um planeta secreto acabou de ser revelado (a lista de destinos precisa ser refeita).</summary>
        public event Action<string> OnSecretDiscovered;

        private readonly Func<SpaceFlightWorld3DController> _ctrl;
        private readonly Func<GameSession> _session;
        private readonly VisualElement _canvas;
        private readonly VisualElement _planetLayer;
        private readonly VisualElement _overlay;
        private readonly VisualElement _labelLayer;
        private readonly VisualElement _tooltip;
        private readonly Label _tooltipTitle;
        private readonly Label _tooltipBody;
        private readonly Label _secretRingCaption;
        private readonly VisualElement _legend;
        private readonly List<Marker> _markers = new List<Marker>(40);
        private readonly List<Marker> _markerPool = new List<Marker>(40);
        private readonly List<StarMapPoint> _hitPoints = new List<StarMapPoint>(40);
        private readonly List<float> _hitRadii = new List<float>(40);
        private readonly List<SpaceFlightWorld3DController.StarMapEnemyBlip> _blips = new List<SpaceFlightWorld3DController.StarMapEnemyBlip>(64);
        private readonly List<CosmicVec3> _extentPts = new List<CosmicVec3>(40);
        private readonly List<LabelSlot> _labels = new List<LabelSlot>(40);
        private readonly List<Label> _countLabels = new List<Label>(16);
        private readonly Dictionary<string, VisualElement> _discs = new Dictionary<string, VisualElement>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, StarMapPoint> _schematic = new Dictionary<string, StarMapPoint>(StringComparer.OrdinalIgnoreCase);
        private readonly List<StarMapPoint> _anchorsReal = new List<StarMapPoint>(40);
        private readonly List<StarMapPoint> _anchorsSchem = new List<StarMapPoint>(40);
        private readonly List<float> _occupied = new List<float>(160);
        private readonly StarDot[] _stars;
        private readonly NebulaBlob[] _nebula;

        private int _schematicBodyCount = -1;
        private int _hiddenSecrets;
        private float _zoom = 1f;
        private float _panX, _panZ;
        private bool _viewInitialized;
        private float _extentAll = 1f;
        private float _fitScale = 1f;
        private float _w, _h;
        private int _hoverIdx = -1;
        private Vector2 _cursor;
        private bool _cursorInside;
        private bool _dragging;
        private bool _pointerDown;
        private int _downButton;
        private int _pointerDownClickCount;
        private Vector2 _downPos;
        private float _downPanX, _downPanZ;
        private float _lastLeftClickTime = -10f;
        private Vector2 _lastLeftClickPos;
        private string _lastLeftClickBodyId;
        private string _pendingFocusBodyId;
        private float _pendingFocusAtTime = -1f;
        private float _tickAccum;
        private string _selectedId;
        private string _autopilotId;
        private float _shipX, _shipZ, _shipHeading;
        private float _shipRx, _shipRy, _shipRz;
        private CosmicVec3 _shipVel;
        private bool _hasShip;
        private bool _tweenActive;
        private float _tweenPanX, _tweenPanZ, _tweenZoom;

        private static readonly Color Cyan = new Color(0.32f, 0.92f, 1.00f, 1f);
        private static readonly Color Gold = new Color(1.00f, 0.80f, 0.26f, 1f);
        private static readonly Color Danger = new Color(1.00f, 0.28f, 0.34f, 1f);
        private static readonly Color Magenta = new Color(1.00f, 0.42f, 0.78f, 1f);
        private static readonly Color Violet = new Color(0.74f, 0.50f, 1.00f, 1f);
        private static readonly Color StoryRingCol = new Color(1.00f, 0.78f, 0.34f, 1f);

        private const float SchematicMetersPerUnit = 3500f;

        public SpaceUniverseStarMapView(
            Func<SpaceFlightWorld3DController> ctrl,
            Func<GameSession> session,
            bool expanded,
            SpaceStarMapSun3DStage sharedSunStage = null)
        {
            _ctrl = ctrl;
            _session = session;
            IsExpanded = expanded;

            Root = new VisualElement { name = expanded ? "SpaceUniverseMapExpanded" : "SpaceUniverseMapCompact" };
            Root.style.flexGrow = 1;
            Root.style.flexShrink = 1;
            Root.style.minHeight = 0;
            Root.style.overflow = Overflow.Hidden;
            SetRadius(Root, 8);
            Root.style.backgroundColor = new Color(0f, 0f, 0f, 0.97f);
            SetBorder(Root, 1, new Color(0.24f, 0.76f, 0.96f, 0.50f));

            _canvas = Layer("StarMapCanvas");
            _canvas.pickingMode = PickingMode.Position;
            _canvas.generateVisualContent += DrawBackground;
            Root.Add(_canvas);

            BuildSun3DAndCssLayer(sharedSunStage);

            _planetLayer = Layer("StarMapPlanets");
            Root.Add(_planetLayer);

            _overlay = Layer("StarMapOverlay");
            _overlay.generateVisualContent += DrawOverlay;
            Root.Add(_overlay);

            _labelLayer = Layer("StarMapLabels");
            Root.Add(_labelLayer);

            _secretRingCaption = new Label();
            _secretRingCaption.pickingMode = PickingMode.Ignore;
            _secretRingCaption.style.position = Position.Absolute;
            _secretRingCaption.style.fontSize = 11;
            _secretRingCaption.style.unityFontStyleAndWeight = FontStyle.Bold;
            _secretRingCaption.style.color = new Color(0.86f, 0.72f, 1.00f, 0.96f);
            _secretRingCaption.style.backgroundColor = new Color(0.06f, 0.02f, 0.14f, 0.78f);
            SetBorder(_secretRingCaption, 1, new Color(0.74f, 0.50f, 1.00f, 0.45f));
            SetRadius(_secretRingCaption, 9);
            _secretRingCaption.style.paddingLeft = 10; _secretRingCaption.style.paddingRight = 10;
            _secretRingCaption.style.paddingTop = 2; _secretRingCaption.style.paddingBottom = 2;
            _secretRingCaption.style.unityTextAlign = TextAnchor.MiddleCenter;
            _secretRingCaption.style.translate = new Translate(Length.Percent(-50f), Length.Percent(-50f));
            _secretRingCaption.style.whiteSpace = WhiteSpace.NoWrap;
            _secretRingCaption.style.flexShrink = 0;
            ApplyTextShadow(_secretRingCaption);
            _secretRingCaption.style.display = DisplayStyle.None;
            _labelLayer.Add(_secretRingCaption);

            if (expanded)
            {
                _legend = BuildLegend();
                Root.Add(_legend);
            }

            _tooltip = new VisualElement { name = "StarMapTooltip" };
            _tooltip.pickingMode = PickingMode.Ignore;
            _tooltip.style.position = Position.Absolute;
            _tooltip.style.display = DisplayStyle.None;
            _tooltip.style.backgroundColor = new Color(0.020f, 0.020f, 0.020f, 0.96f);
            _tooltip.style.paddingLeft = 14; _tooltip.style.paddingRight = 14; _tooltip.style.paddingTop = 10; _tooltip.style.paddingBottom = 11;
            SetRadius(_tooltip, 7);
            SetBorder(_tooltip, 1, new Color(0.84f, 0.68f, 0.34f, 0.68f));
            _tooltip.style.borderLeftWidth = 3;
            _tooltip.style.borderLeftColor = Cyan;
            _tooltip.style.maxWidth = expanded ? 340 : 256;
            _tooltipTitle = new Label();
            _tooltipTitle.pickingMode = PickingMode.Ignore;
            _tooltipTitle.enableRichText = true;
            _tooltipTitle.style.fontSize = expanded ? 15 : 11.5f;
            _tooltipTitle.style.unityFontStyleAndWeight = FontStyle.Bold;
            _tooltipTitle.style.color = new Color(1.00f, 0.90f, 0.52f);
            _tooltipTitle.style.whiteSpace = WhiteSpace.NoWrap;
            _tooltipTitle.style.overflow = Overflow.Hidden;
            _tooltipTitle.style.textOverflow = TextOverflow.Ellipsis;
            _tooltip.Add(_tooltipTitle);
            _tooltipBody = new Label();
            _tooltipBody.pickingMode = PickingMode.Ignore;
            _tooltipBody.enableRichText = true;
            _tooltipBody.style.fontSize = expanded ? 11.5f : 10;
            _tooltipBody.style.unityFontStyleAndWeight = FontStyle.Normal;
            _tooltipBody.style.whiteSpace = WhiteSpace.Normal;
            _tooltipBody.style.color = new Color(0.84f, 0.93f, 1.00f);
            _tooltipBody.style.marginTop = 4;
            _tooltip.Add(_tooltipBody);
            Root.Add(_tooltip);

            var rng = new System.Random(expanded ? 7177 : 3311);
            _stars = new StarDot[expanded ? 320 : 150];
            for (int i = 0; i < _stars.Length; i++)
            {
                float s = (float)rng.NextDouble();
                _stars[i] = new StarDot
                {
                    X = (float)rng.NextDouble(), Y = (float)rng.NextDouble(),
                    Size = s > 0.94f ? 2.2f : (s > 0.7f ? 1.5f : 1.0f),
                    Phase = (float)rng.NextDouble() * 6.28f,
                    Depth = 0.02f + (float)rng.NextDouble() * 0.06f
                };
            }
            _nebula = new[]
            {
                new NebulaBlob { X = 0.22f, Y = 0.30f, R = 0.42f, C = new Color(0.36f, 0.16f, 0.62f, 1f) },
                new NebulaBlob { X = 0.78f, Y = 0.72f, R = 0.48f, C = new Color(0.08f, 0.34f, 0.60f, 1f) },
                new NebulaBlob { X = 0.86f, Y = 0.18f, R = 0.30f, C = new Color(0.56f, 0.14f, 0.36f, 1f) },
                new NebulaBlob { X = 0.36f, Y = 0.86f, R = 0.36f, C = new Color(0.10f, 0.22f, 0.54f, 1f) }
            };

            _canvas.RegisterCallback<PointerMoveEvent>(OnPointerMove);
            _canvas.RegisterCallback<PointerDownEvent>(OnPointerDown);
            _canvas.RegisterCallback<PointerUpEvent>(OnPointerUp);
            _canvas.RegisterCallback<PointerLeaveEvent>(_ => { _cursorInside = false; _hoverIdx = -1; _tooltip.style.display = DisplayStyle.None; });
            _canvas.RegisterCallback<WheelEvent>(OnWheel);
            _canvas.RegisterCallback<GeometryChangedEvent>(_ => { _tickAccum = 1f; Repaint(); TickSun3DVisuals(0f, Time.unscaledTime); });
        }

        private static VisualElement Layer(string name)
        {
            var e = new VisualElement { name = name };
            e.pickingMode = PickingMode.Ignore;
            e.style.position = Position.Absolute;
            e.style.left = 0; e.style.top = 0; e.style.right = 0; e.style.bottom = 0;
            return e;
        }

        private void Repaint()
        {
            _canvas.MarkDirtyRepaint();
            _overlay.MarkDirtyRepaint();
        }

        // ============================ API ============================

        public void ZoomBy(float factor)
        {
            _tweenActive = false;
            float px = _cursorInside ? _cursor.x : _w * 0.5f;
            float py = _cursorInside ? _cursor.y : _h * 0.5f;
            _zoom = UniverseStarMapRules.ZoomAroundCursor(_zoom, factor, _fitScale, px, py, _w, _h, ref _panX, ref _panZ);
            UniverseStarMapRules.ClampPan(ref _panX, ref _panZ, _extentAll, _zoom);
            _tickAccum = 1f;
        }

        public void ResetView()
        {
            _tweenActive = false;
            _pendingFocusBodyId = null;
            _lastLeftClickBodyId = null;
            _zoom = 1f;
            _panX = 0f;
            _panZ = 0f;
            _tickAccum = 1f;
        }

        public void CenterOnShip()
        {
            if (!_hasShip) return;
            _pendingFocusBodyId = null;
            StartTween(_shipX, _shipZ, Math.Max(_zoom, RealScale ? 2.6f : 2.0f));
        }

        /// <summary>Alterna vista esquemática (legível) e escala real (posições orbitais vivas).</summary>
        public void ToggleRealScale()
        {
            RealScale = !RealScale;
            _viewInitialized = false;
            _tweenActive = false;
            _pendingFocusBodyId = null;
            _lastLeftClickBodyId = null;
            _tickAccum = 1f;
        }

        public void SetFilter(StarMapFilter filter)
        {
            Filter = filter;
            _tickAccum = 1f;
        }

        public void SetSearch(string query)
        {
            SearchQuery = query ?? "";
            _tickAccum = 1f;
        }

        /// <summary>Câmera suave até o corpo (e aproxima um pouco).</summary>
        public void FocusBody(string bodyId)
        {
            _pendingFocusBodyId = null;
            var m = FindMarker(bodyId);
            if (m == null) return;
            float targetZoom = Math.Max(_zoom, RealScale ? 3.2f : 1.9f);
            StartTween(m.Wx, m.Wz, targetZoom);
        }

        /// <summary>Primeiro planeta visível que bate com a busca (ou null).</summary>
        public string FirstSearchMatchId()
        {
            if (string.IsNullOrWhiteSpace(SearchQuery)) return null;
            for (int i = 0; i < _markers.Count; i++)
            {
                var m = _markers[i];
                if ((m.Kind == KindPlanet || m.Kind == KindHub) && !m.Dim) return m.Id;
            }
            return null;
        }

        private void StartTween(float panX, float panZ, float zoom)
        {
            _tweenZoom = UniverseStarMapRules.ClampZoom(zoom);
            _tweenPanX = panX;
            _tweenPanZ = panZ;
            UniverseStarMapRules.ClampPan(ref _tweenPanX, ref _tweenPanZ, _extentAll, _tweenZoom);
            _tweenActive = true;
            _tickAccum = 1f;
        }

        /// <summary>Atualiza Sol 3D + partículas CSS a 60 FPS e dados/rótulos (~30 Hz). Chamar todo frame enquanto visível.</summary>
        public void Tick(float unscaledDt)
        {
            if (Root.resolvedStyle.display == DisplayStyle.None) return;
            if (!string.IsNullOrEmpty(_pendingFocusBodyId) && Time.unscaledTime >= _pendingFocusAtTime)
            {
                string focusId = _pendingFocusBodyId;
                _pendingFocusBodyId = null;
                FocusBody(focusId);
            }
            _tickAccum += unscaledDt;
            if (_tickAccum < 1f / 30f)
            {
                TickSun3DVisuals(unscaledDt, Time.unscaledTime);
                return;
            }
            float dt = Math.Min(0.25f, _tickAccum);
            _tickAccum = 0f;
            if (_tweenActive)
            {
                float k = 1f - Mathf.Exp(-dt * 7.5f);
                _panX += (_tweenPanX - _panX) * k;
                _panZ += (_tweenPanZ - _panZ) * k;
                _zoom += (_tweenZoom - _zoom) * k;
                if (Math.Abs(_tweenZoom - _zoom) < 0.004f && Math.Abs(_tweenPanX - _panX) * _fitScale * _zoom < 0.5f && Math.Abs(_tweenPanZ - _panZ) * _fitScale * _zoom < 0.5f)
                {
                    _panX = _tweenPanX; _panZ = _tweenPanZ; _zoom = _tweenZoom;
                    _tweenActive = false;
                }
            }
            RefreshData();
            Repaint();
            TickSun3DVisuals(unscaledDt, Time.unscaledTime);
        }

        // ============================ DADOS ============================

        private Marker NewMarker(int idx)
        {
            while (_markerPool.Count <= idx) _markerPool.Add(new Marker());
            var m = _markerPool[idx];
            m.Id = null; m.Kind = KindPlanet; m.Rx = m.Ry = m.Rz = m.Wx = m.Wz = 0f;
            m.SurfaceR = m.DockOrbitR = m.OrbitR = m.Rpx = 0f;
            m.SemiMajorAxis = m.Eccentricity = m.InclinationDeg = m.LonAscNodeDeg = m.ArgPeriapsisDeg = 0f;
            m.OrbitPeriodDays = m.RealOrbitalVelKmS = m.GameOrbitalVelMS = 0f;
            m.MassEarthUnits = m.BulkDensityGPerCm3 = m.SurfaceGravityG = m.EscapeVelocityKmS = 0f;
            m.RotationPeriodHours = m.AxialTiltDeg = 0f;
            m.IsRetrograde = false;
            m.Velocity = CosmicVec3.Zero;
            m.Name = ""; m.Subtitle = ""; m.Chapter = ""; m.Section = StarMapSection.Exploration;
            m.Enemies = 0; m.Conquered = m.FirstBase = m.IsFoundedFirstBase = m.OrbitCleared = m.UnderSiege = m.Locked = m.Dim = m.IsPlanetHub = false;
            m.ConquestStage = PlanetConquestStage.Unexplored; m.ConquestRecord = null; m.VisualIdx = 0;
            return m;
        }

        private static void CopyBodyPhysicsToMarker(Marker m, CelestialBodyPhysicsState b)
        {
            m.Rx = b.Position.X;
            m.Ry = b.Position.Y;
            m.Rz = b.Position.Z;
            m.Velocity = b.Velocity;
            m.SurfaceR = b.SurfaceRadius;
            m.DockOrbitR = b.DockingOrbitRadius;
            m.OrbitR = (float)Math.Sqrt(m.Rx * m.Rx + m.Rz * m.Rz);
            m.SemiMajorAxis = b.SemiMajorAxis;
            m.Eccentricity = b.Eccentricity;
            m.InclinationDeg = b.InclinationDeg;
            m.LonAscNodeDeg = b.LongitudeOfAscendingNodeDeg;
            m.ArgPeriapsisDeg = b.ArgumentOfPeriapsisDeg;
            m.OrbitPeriodDays = (float)b.RealOrbitPeriodDays;
            m.RealOrbitalVelKmS = (float)b.RealOrbitalVelocityKmPerSec;
            m.GameOrbitalVelMS = b.Velocity.Magnitude;
            m.MassEarthUnits = b.MassEarthUnits;
            m.BulkDensityGPerCm3 = b.BulkDensityGPerCm3;
            m.SurfaceGravityG = b.SurfaceGravityG;
            m.EscapeVelocityKmS = b.EscapeVelocityKmPerSec;
            m.RotationPeriodHours = b.RotationPeriodHours;
            m.AxialTiltDeg = b.AxialTiltDeg;
            m.IsRetrograde = b.IsRetrograde;
            m.VisualIdx = b.VisualPlanetIndex;
        }

        private void EnsureSchematicLayout(SpaceFlightPhysicsWorld pw)
        {
            if (_schematicBodyCount == pw.Bodies.Count + pw.OrbitalHubs.Count + pw.BlackHoles.Count) return;
            _schematicBodyCount = pw.Bodies.Count + pw.OrbitalHubs.Count + pw.BlackHoles.Count;
            _schematic.Clear();
            var inputs = new List<StarMapLayoutInput>(pw.Bodies.Count);
            for (int i = 0; i < pw.Bodies.Count; i++)
            {
                var b = pw.Bodies[i];
                if (b == null || b.IsStar) continue;
                inputs.Add(new StarMapLayoutInput
                {
                    BodyId = b.BodyId,
                    Section = StarMapAtlasRules.SectionOf(b.BodyId),
                    ChapterOrder = StarMapAtlasRules.Describe(b.BodyId, b.Name, false).ChapterOrder,
                    RealX = b.Position.X,
                    RealZ = b.Position.Z,
                    RealOrbitRadius = b.SemiMajorAxis > 1f ? b.SemiMajorAxis : (float)Math.Sqrt(b.Position.X * b.Position.X + b.Position.Z * b.Position.Z)
                });
            }
            var pos = StarMapAtlasRules.ComputeSchematicLayout(inputs);
            for (int i = 0; i < inputs.Count; i++) _schematic[inputs[i].BodyId] = pos[i];
            for (int i = 0; i < pw.OrbitalHubs.Count; i++)
            {
                var h = pw.OrbitalHubs[i];
                if (h != null) _schematic[h.BodyId] = StarMapAtlasRules.SchematicHub(h.Position.X, h.Position.Z);
            }
            var bhPos = new List<CosmicVec3>(pw.BlackHoles.Count);
            for (int i = 0; i < pw.BlackHoles.Count; i++) bhPos.Add(pw.BlackHoles[i] != null ? pw.BlackHoles[i].Position : CosmicVec3.Zero);
            var bh = StarMapAtlasRules.SchematicAnomalies(bhPos);
            for (int i = 0; i < pw.BlackHoles.Count; i++)
                if (pw.BlackHoles[i] != null) _schematic[pw.BlackHoles[i].BodyId] = bh[i];
        }

        private StarMapPoint SchemOf(string id)
        {
            return id != null && _schematic.TryGetValue(id, out var p) ? p : new StarMapPoint(0f, 0f);
        }

        private void RefreshData()
        {
            var ctrl = _ctrl?.Invoke();
            var pw = ctrl?.PhysicsWorld;
            _w = _canvas.contentRect.width;
            _h = _canvas.contentRect.height;
            if (pw == null || float.IsNaN(_w) || _w < 8f || _h < 8f) return;

            bool en = !LocalizationCatalog.IsPortuguese(GameSettingsManager.CurrentLanguage);
            var session = _session?.Invoke();
            var conquest = session?.PlanetConquest;
            bool hasFirst = conquest != null && conquest.HasFirstBase;
            string firstBaseId = hasFirst ? conquest.FirstBasePlanetId : PlanetConquestManager.RecommendedFirstBasePlanetId;
            EnsureSchematicLayout(pw);

            var ship = pw.Ship;
            _shipRx = ship.Position.X;
            _shipRy = ship.Position.Y;
            _shipRz = ship.Position.Z;
            _shipVel = ship.Velocity;

            _markers.Clear();
            _extentPts.Clear();
            _anchorsReal.Clear();
            _anchorsSchem.Clear();
            _anchorsReal.Add(new StarMapPoint(0f, 0f));
            _anchorsSchem.Add(new StarMapPoint(0f, 0f));
            _hiddenSecrets = 0;
            int mi = 0;
            string q = SearchQuery;
            bool hasQuery = !string.IsNullOrWhiteSpace(q);

            for (int i = 0; i < pw.Bodies.Count; i++)
            {
                var b = pw.Bodies[i];
                if (b == null) continue;
                var m = NewMarker(mi);
                m.Id = b.BodyId;
                m.Kind = b.IsStar ? KindSun : KindPlanet;
                CopyBodyPhysicsToMarker(m, b);
                _extentPts.Add(b.Position);
                if (b.IsStar)
                {
                    m.Name = UniverseStarMapRules.SplitChapterLabel(b.Name, out _);
                    m.Col = new Color(1.00f, 0.74f, 0.30f, 1f);
                }
                else
                {
                    var recPre = conquest?.GetRecord(b.BodyId);
                    bool conqPre = recPre != null && recPre.IsConquered;
                    if (session?.Journey != null && !session.Journey.IsBodyDiscoveredOnRadar(b.BodyId, conqPre, DevModeController.IsDevModeEnabled))
                        continue;
                    var entry = StarMapAtlasRules.Describe(b.BodyId, b.Name, en);
                    m.Name = entry.DisplayName;
                    m.Subtitle = entry.Subtitle;
                    m.Chapter = entry.ChapterLabel;
                    m.Section = entry.Section;
                    var rec = conquest?.GetRecord(b.BodyId);
                    m.ConquestRecord = rec;
                    m.ConquestStage = rec != null ? rec.Stage : PlanetConquestStage.Unexplored;
                    m.OrbitCleared = rec != null && rec.OrbitCleared;
                    m.IsFoundedFirstBase = rec != null && rec.IsFirstBase;
                    m.UnderSiege = conquest != null && conquest.IsPlanetUnderSiege(b.BodyId);
                    m.Conquered = rec != null && rec.IsConquered;
                    m.FirstBase = string.Equals(b.BodyId, firstBaseId, StringComparison.OrdinalIgnoreCase);
                    m.Enemies = ctrl.CountAliveEnemiesNearPlanet(b.BodyId);
                    m.Locked = !ctrl.CanEnterPlanetNow(b.BodyId, out _);
                    m.Col = ResolvePlanetColor(session, b.BodyId);
                    var sp = SchemOf(b.BodyId);
                    _anchorsReal.Add(new StarMapPoint(m.Rx, m.Rz));
                    _anchorsSchem.Add(sp);

                    if (m.Section == StarMapSection.Secret && !StarMapSecretDiscovery.IsDiscovered(b.BodyId, m.Conquered, session))
                    {
                        float dx = m.Rx - _shipRx, dy = m.Ry - _shipRy, dz = m.Rz - _shipRz;
                        float d = (float)Math.Sqrt(dx * dx + dy * dy + dz * dz);
                        if (StarMapAtlasRules.ShouldRevealSecret(d, b.SurfaceRadius))
                        {
                            StarMapSecretDiscovery.MarkDiscovered(b.BodyId, session);
                            OnSecretDiscovered?.Invoke(b.BodyId);
                        }
                        else
                        {
                            _hiddenSecrets++;
                            continue; // ainda secreto: sem nome, sem posição
                        }
                    }
                    m.Dim = !PassesFilter(m) || (hasQuery && !StarMapAtlasRules.MatchesSearch(q, m.Name, m.Subtitle, m.Chapter));
                }
                _markers.Add(m);
                mi++;
            }
            for (int i = 0; i < pw.OrbitalHubs.Count; i++)
            {
                var h = pw.OrbitalHubs[i];
                if (h == null) continue;
                if (session?.Journey != null && !session.Journey.IsBodyDiscoveredOnRadar(h.BodyId, isConquered: false, devOverride: DevModeController.IsDevModeEnabled))
                    continue;
                bool isCentralMothership = string.Equals(h.BodyId, SpaceFlightPhysicsWorld.PlanetaryMothershipHubId, StringComparison.OrdinalIgnoreCase);
                bool isConfedCapital = StarMapAtlasRules.IsConfederatedCapitalPlanet(h.BodyId);
                // Atualiza posição esquemática ao vivo para hubs móveis (ex.: Nave-Mãe Planetária vagando no espaço!)
                var liveSchem = StarMapAtlasRules.SchematicHub(h.Position.X, h.Position.Z);
                _schematic[h.BodyId] = liveSchem;

                var m = NewMarker(mi++);
                m.Id = h.BodyId; m.Kind = KindHub; m.IsPlanetHub = isConfedCapital;
                CopyBodyPhysicsToMarker(m, h);
                m.VisualIdx = isConfedCapital ? 27 : h.VisualPlanetIndex;
                m.Col = isCentralMothership
                    ? new Color(0.24f, 0.96f, 0.88f, 1f)
                    : (isConfedCapital ? new Color(0.32f, 0.88f, 1.00f, 1f) : Gold);
                m.Name = isCentralMothership
                    ? (en ? "Planetary Mothership" : "Nave-Mãe Planetária")
                    : (isConfedCapital
                        ? (en ? PlanetDiscover.Core.World.AureaNexoWorldData.ConfederatedPlanetNameEn : PlanetDiscover.Core.World.AureaNexoWorldData.ConfederatedPlanetNamePt)
                        : StripParens(h.Name));
                m.Subtitle = isCentralMothership
                    ? (en ? "Central Base · Consolidate & Save XP" : "Base Central · Consolida e Salva XP")
                    : (isConfedCapital
                        ? (en ? PlanetDiscover.Core.World.AureaNexoWorldData.ConfederatedPlanetSubtitleEn : PlanetDiscover.Core.World.AureaNexoWorldData.ConfederatedPlanetSubtitlePt)
                        : (en ? "Orbital capital" : "Capital orbital"));
                m.Chapter = isCentralMothership ? "BASE" : (isConfedCapital ? "CAPITAL" : "");
                m.FirstBase = isCentralMothership || isConfedCapital;
                m.Conquered = isCentralMothership || isConfedCapital;
                m.Section = isConfedCapital ? StarMapSection.Story : StarMapSection.Exploration;
                m.Dim = (Filter != StarMapFilter.All
                         && !(Filter == StarMapFilter.Story && (isConfedCapital || isCentralMothership))
                         && !(Filter == StarMapFilter.Exploration && !isConfedCapital)
                         && !(Filter == StarMapFilter.MyBases && (isCentralMothership || isConfedCapital)))
                    || (hasQuery && !StarMapAtlasRules.MatchesSearch(q, m.Name, m.Subtitle, m.Chapter));
                _anchorsReal.Add(new StarMapPoint(m.Rx, m.Rz));
                _anchorsSchem.Add(liveSchem);
                _markers.Add(m);
                _extentPts.Add(h.Position);
            }
            for (int i = 0; i < pw.BlackHoles.Count; i++)
            {
                var bh = pw.BlackHoles[i];
                if (bh == null) continue;
                var m = NewMarker(mi++);
                m.Id = bh.BodyId; m.Kind = KindBlackHole; m.Rx = bh.Position.X; m.Ry = bh.Position.Y; m.Rz = bh.Position.Z;
                m.Velocity = bh.Velocity;
                m.SurfaceR = Math.Max(bh.AccretionOuterRadius, bh.EventHorizonRadius * 3f);
                m.OrbitR = bh.NoEscapeCaptureRadius;
                m.Name = StripParens(bh.Name);
                m.Subtitle = en ? "ANOMALY" : "ANOMALIA";
                m.Col = Magenta;
                m.Dim = Filter != StarMapFilter.All || (hasQuery && !StarMapAtlasRules.MatchesSearch(q, m.Name, bh.Name, ""));
                _markers.Add(m);
                _extentPts.Add(bh.Position);
            }

            // Posições exibidas
            for (int i = 0; i < _markers.Count; i++)
            {
                var m = _markers[i];
                if (RealScale || m.Kind == KindSun) { m.Wx = m.Rx; m.Wz = m.Rz; if (!RealScale) { m.Wx = 0f; m.Wz = 0f; } }
                else { var sp = SchemOf(m.Id); m.Wx = sp.X; m.Wz = sp.Y; }
            }
            if (RealScale)
            {
                _shipX = _shipRx; _shipZ = _shipRz;
                _extentAll = UniverseStarMapRules.ComputeSystemExtent(_extentPts, 0.06f);
            }
            else
            {
                var sp = StarMapAtlasRules.RealToSchematic(_shipRx, _shipRz, _anchorsReal, _anchorsSchem, SchematicMetersPerUnit);
                _shipX = sp.X; _shipZ = sp.Y;
                _extentAll = StarMapAtlasRules.LayoutExtent;
            }
            _fitScale = UniverseStarMapRules.ComputeFitScale(_extentAll, _w, _h, IsExpanded ? 16f : 8f);
            if (!_viewInitialized)
            {
                _viewInitialized = true;
                _zoom = 1f; _panX = 0f; _panZ = 0f;
            }
            UniverseStarMapRules.ClampPan(ref _panX, ref _panZ, _extentAll, _zoom);

            _hasShip = true;
            _shipHeading = UniverseStarMapRules.HeadingDegreesXZ(ship.Orientation.Forward);
            _selectedId = pw.SelectedTargetBodyId;
            _autopilotId = ctrl.IsAutopilotEngaged ? ctrl.AutopilotTargetBodyId : null;
            ctrl.CollectStarMapEnemyBlips(_blips);

            float scale = _fitScale * _zoom;
            _hitPoints.Clear();
            _hitRadii.Clear();
            for (int i = 0; i < _markers.Count; i++)
            {
                var m = _markers[i];
                m.P = UniverseStarMapRules.WorldToMap(m.Wx, m.Wz, _panX, _panZ, scale, _w, _h);
                m.Rpx = ComputeMarkerRadius(m, scale);
                _hitPoints.Add(m.P);
                _hitRadii.Add(m.Kind == KindSun ? 0f : m.Rpx);
            }

            RefreshPlanetDiscs();
            RefreshLabels(en);
            RefreshTooltip(ctrl, pw, en);
        }

        private bool PassesFilter(Marker m)
        {
            switch (Filter)
            {
                case StarMapFilter.Story: return m.Section == StarMapSection.Story;
                case StarMapFilter.Exploration: return m.Section != StarMapSection.Story;
                case StarMapFilter.MyBases: return m.Conquered || m.FirstBase;
                default: return true;
            }
        }

        private float ComputeMarkerRadius(Marker m, float scale)
        {
            if (RealScale)
            {
                switch (m.Kind)
                {
                    case KindSun: return UniverseStarMapRules.ComputeBodyMarkerRadius(m.SurfaceR, scale, IsExpanded ? 12f : 6.5f, IsExpanded ? 56f : 26f);
                    case KindBlackHole: return UniverseStarMapRules.ComputeBodyMarkerRadius(m.SurfaceR * 0.35f, scale, IsExpanded ? 6f : 4.5f, 22f);
                    case KindHub:
                        return m.IsPlanetHub
                            ? UniverseStarMapRules.ComputeBodyMarkerRadius(m.SurfaceR, scale, IsExpanded ? 8f : 5f, 34f)
                            : (IsExpanded ? 7f : 4.5f);
                    default: return UniverseStarMapRules.ComputeBodyMarkerRadius(m.SurfaceR, scale, IsExpanded ? 6f : 3.5f, 30f);
                }
            }
            float u;
            switch (m.Kind)
            {
                case KindSun: u = 0.20f; break;
                case KindBlackHole: u = 0.075f; break;
                case KindHub: u = m.IsPlanetHub ? 0.140f : 0.075f; break;
                default:
                    u = m.Section == StarMapSection.Story ? 0.125f : 0.092f;
                    if (m.SurfaceR > 1000f) u += 0.03f; // gigantes (Júpiter Titã)
                    break;
            }
            float r = u * scale;
            float min = IsExpanded ? 6f : 3.2f;
            if ((m.Kind == KindPlanet && m.Section == StarMapSection.Story) || m.IsPlanetHub) min = IsExpanded ? 9f : 4.4f;
            float max = m.Kind == KindSun ? (IsExpanded ? 88f : 32f) : (IsExpanded ? 56f : 26f);
            return Mathf.Clamp(r, min, max);
        }

        private static string StripParens(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            int i = s.IndexOf('(');
            return i > 0 ? s.Substring(0, i).Trim() : s;
        }

        private static readonly Dictionary<string, Color> PlanetColorCache = new Dictionary<string, Color>(StringComparer.OrdinalIgnoreCase);

        private static Color ResolvePlanetColor(GameSession session, string bodyId)
        {
            if (PlanetColorCache.TryGetValue(bodyId, out var cached)) return cached;
            Color c;
            var node = session?.Galaxy?.GetPlanet(bodyId);
            string id = bodyId.ToLowerInvariant();
            if (id.Contains("terra")) c = new Color(0.40f, 0.90f, 0.52f);
            else if (id.Contains("khardun") || id.Contains("duna") || id.Contains("kharak")) c = new Color(0.98f, 0.74f, 0.40f);
            else if (id.Contains("ocean")) c = new Color(0.30f, 0.64f, 1.00f);
            else if (id.Contains("pyros") || id.Contains("ferrum") || id.Contains("vulc")) c = new Color(1.00f, 0.44f, 0.22f);
            else if (id.Contains("vyr")) c = new Color(0.36f, 0.86f, 0.40f);
            else if (id.Contains("eclipse")) c = new Color(0.66f, 0.50f, 1.00f);
            else if (node != null)
            {
                switch (node.Biome)
                {
                    case PlanetBiome.Oceanic: c = new Color(0.30f, 0.64f, 1.00f); break;
                    case PlanetBiome.Volcanic: c = new Color(1.00f, 0.44f, 0.22f); break;
                    case PlanetBiome.Crystalline: c = new Color(0.72f, 0.54f, 1.00f); break;
                    case PlanetBiome.Arid: c = new Color(0.96f, 0.78f, 0.44f); break;
                    default: c = new Color(0.44f, 0.90f, 0.62f); break;
                }
            }
            else
            {
                int h = 0;
                for (int i = 0; i < bodyId.Length; i++) h = h * 31 + bodyId[i];
                c = Color.HSVToRGB(((h & 0x7fffffff) % 360) / 360f, 0.45f, 1f);
            }
            PlanetColorCache[bodyId] = c;
            return c;
        }

        // ============================ PLANETAS TEXTURIZADOS ============================

        private static readonly Dictionary<int, Texture2D> TexCache = new Dictionary<int, Texture2D>();
        private static Texture2D _confederatedPlanetTexCache;
        private static bool _confederatedPlanetTexLoaded;

        /// <summary>Textura RGB opaca exclusiva do Planeta Confederado Galáctico (Áurea-Nexo) para o Atlas Estelar.</summary>
        public static Texture2D LoadConfederatedPlanetTexture()
        {
            if (_confederatedPlanetTexLoaded) return _confederatedPlanetTexCache;
            _confederatedPlanetTexLoaded = true;
            string prefix = PlanetDiscover.Core.World.AureaNexoWorldData.ConfederatedPlanetTexturePrefix;
            _confederatedPlanetTexCache = Resources.Load<Texture2D>($"{prefix}_tex")
                                        ?? Resources.Load<Texture2D>($"{prefix}_albedo");
            return _confederatedPlanetTexCache;
        }

        /// <summary>Mesmo visual 4K do planeta no mundo 3D (prefere _tex RGB opaco para o disco 2D do Atlas Estelar, sem transparência do canal Smoothness).</summary>
        public static Texture2D LoadPlanetTexture(int visualIdx)
        {
            if (visualIdx == 27)
                return LoadConfederatedPlanetTexture() ?? LoadPlanetTexture(3);

            int idx = Mathf.Clamp(visualIdx, 1, 26);
            if (TexCache.TryGetValue(idx, out var t)) return t;
            int legacy = ((idx - 1) % 11) + 1;
            if (idx <= 11)
            {
                t = Resources.Load<Texture2D>($"Textures/Planets/planet_{idx}_tex")
                    ?? Resources.Load<Texture2D>($"Textures/Planets/planet_{idx}_albedo");
            }
            else
            {
                string cosmos = idx == 26 ? "Textures/Planets/Cosmos/planet_cosmos_jupiter" : $"Textures/Planets/Cosmos/planet_cosmos_{idx:00}";
                t = Resources.Load<Texture2D>(cosmos + "_tex")
                    ?? Resources.Load<Texture2D>(cosmos + "_albedo")
                    ?? Resources.Load<Texture2D>($"Textures/Planets/planet_{legacy}_tex")
                    ?? Resources.Load<Texture2D>($"Textures/Planets/planet_{legacy}_albedo");
            }
            TexCache[idx] = t;
            return t;
        }

        private void RefreshPlanetDiscs()
        {
            foreach (var kv in _discs) kv.Value.style.display = DisplayStyle.None;
            for (int i = 0; i < _markers.Count; i++)
            {
                var m = _markers[i];
                if (m.Kind != KindPlanet && !m.IsPlanetHub) continue;
                if (m.P.X < -m.Rpx * 2f || m.P.X > _w + m.Rpx * 2f || m.P.Y < -m.Rpx * 2f || m.P.Y > _h + m.Rpx * 2f) continue;
                if (!_discs.TryGetValue(m.Id, out var disc))
                {
                    disc = new VisualElement { name = "StarMapPlanet_" + m.Id };
                    disc.pickingMode = PickingMode.Ignore;
                    disc.style.position = Position.Absolute;
                    disc.style.borderTopLeftRadius = Length.Percent(50); disc.style.borderTopRightRadius = Length.Percent(50);
                    disc.style.borderBottomLeftRadius = Length.Percent(50); disc.style.borderBottomRightRadius = Length.Percent(50);
                    disc.style.overflow = Overflow.Hidden;
                    var tex = m.IsPlanetHub ? LoadConfederatedPlanetTexture() : LoadPlanetTexture(m.VisualIdx);
                    if (tex != null)
                    {
                        disc.style.backgroundImage = new StyleBackground(tex);
                        disc.style.backgroundSize = new StyleBackgroundSize(new BackgroundSize(BackgroundSizeType.Cover));
                    }
                    disc.style.backgroundColor = new Color(m.Col.r * 0.5f, m.Col.g * 0.5f, m.Col.b * 0.5f, 1f);
                    _planetLayer.Add(disc);
                    _discs[m.Id] = disc;
                }
                float d = m.Rpx * 2f;
                disc.style.left = m.P.X - m.Rpx;
                disc.style.top = m.P.Y - m.Rpx;
                disc.style.width = d;
                disc.style.height = d;
                disc.style.opacity = m.Dim ? 0.22f : 1f;
                disc.style.display = DisplayStyle.Flex;
            }
        }

        // ============================ RÓTULOS ============================

        private LabelSlot GetLabel(int i)
        {
            while (_labels.Count <= i)
            {
                var slot = new LabelSlot();
                slot.Box = new VisualElement();
                slot.Box.pickingMode = PickingMode.Ignore;
                slot.Box.style.position = Position.Absolute;
                slot.Box.style.alignItems = Align.Center;
                slot.Name = new Label();
                slot.Name.pickingMode = PickingMode.Ignore;
                slot.Name.style.unityTextAlign = TextAnchor.MiddleCenter;
                slot.Name.style.paddingLeft = 0; slot.Name.style.paddingRight = 0; slot.Name.style.paddingTop = 0; slot.Name.style.paddingBottom = 0;
                slot.Name.style.marginLeft = 0; slot.Name.style.marginRight = 0; slot.Name.style.marginTop = 0; slot.Name.style.marginBottom = 0;
                slot.Name.style.whiteSpace = WhiteSpace.NoWrap;
                ApplyTextShadow(slot.Name);
                slot.Box.Add(slot.Name);
                slot.Badge = new Label();
                slot.Badge.pickingMode = PickingMode.Ignore;
                slot.Badge.style.fontSize = IsExpanded ? 9.5f : 8f;
                slot.Badge.style.unityFontStyleAndWeight = FontStyle.Bold;
                slot.Badge.style.unityTextAlign = TextAnchor.MiddleCenter;
                int badgePadX = IsExpanded ? 6 : 4;
                slot.Badge.style.paddingLeft = badgePadX; slot.Badge.style.paddingRight = badgePadX; slot.Badge.style.paddingTop = 0; slot.Badge.style.paddingBottom = 0;
                slot.Badge.style.marginTop = 1; slot.Badge.style.marginBottom = 0; slot.Badge.style.marginLeft = 0; slot.Badge.style.marginRight = 0;
                slot.Badge.style.height = IsExpanded ? 16 : 12;
                slot.Badge.style.whiteSpace = WhiteSpace.NoWrap;
                slot.Badge.style.flexShrink = 0;
                SetRadius(slot.Badge, 4);
                slot.Box.Add(slot.Badge);
                _labelLayer.Add(slot.Box);
                _labels.Add(slot);
            }
            return _labels[i];
        }

        private Label GetCountLabel(int i)
        {
            while (_countLabels.Count <= i)
            {
                var l = new Label();
                l.pickingMode = PickingMode.Ignore;
                l.style.position = Position.Absolute;
                l.style.fontSize = 10.5f;
                l.style.unityFontStyleAndWeight = FontStyle.Bold;
                l.style.unityTextAlign = TextAnchor.MiddleCenter;
                l.style.color = new Color(1.00f, 0.82f, 0.84f);
                l.style.backgroundColor = new Color(0.32f, 0.04f, 0.08f, 0.92f);
                SetBorder(l, 1, new Color(1.00f, 0.36f, 0.42f, 0.85f));
                SetRadius(l, 8);
                l.style.paddingLeft = 5; l.style.paddingRight = 5; l.style.paddingTop = 0; l.style.paddingBottom = 0;
                l.style.height = 16;
                l.style.minWidth = 16;
                l.style.translate = new Translate(Length.Percent(0f), Length.Percent(-50f));
                l.style.whiteSpace = WhiteSpace.NoWrap;
                l.style.flexShrink = 0;
                ApplyTextShadow(l);
                _labelLayer.Add(l);
                _countLabels.Add(l);
            }
            return _countLabels[i];
        }

        private static void ApplyTextShadow(Label l)
        {
            l.style.unityTextOutlineWidth = 0.35f;
            l.style.unityTextOutlineColor = new Color(0f, 0f, 0f, 0.9f);
            l.style.textShadow = new StyleTextShadow(new TextShadow { offset = new Vector2(1f, 1.4f), blurRadius = 2.5f, color = new Color(0f, 0f, 0f, 0.95f) });
        }

        private static readonly int[] Order = new int[64];
        private static readonly int[] Prio = new int[64];

        private int LabelPriority(Marker m, int idx)
        {
            bool important = string.Equals(m.Id, _selectedId, StringComparison.OrdinalIgnoreCase)
                || string.Equals(m.Id, _autopilotId, StringComparison.OrdinalIgnoreCase) || idx == _hoverIdx;
            if (important) return 10;
            if (m.Dim) return -1;
            float upx = _fitScale * _zoom; // px por unidade do esquema
            switch (m.Kind)
            {
                case KindSun: return IsExpanded && !RealScale ? 1 : -1;
                case KindBlackHole: return IsExpanded || upx > 70f ? 3 : -1;
                case KindHub:
                    if (m.IsPlanetHub) return 8;
                    return (IsExpanded && upx > 52f) || upx > 140f ? 2 : -1;
            }
            if (m.UnderSiege) return 9;
            if (m.FirstBase) return 8;
            if (RealScale)
                return IsExpanded || _zoom >= 2.4f ? (m.Section == StarMapSection.Story ? 6 : 4) : -1;
            if (m.Section == StarMapSection.Story || m.Section == StarMapSection.Secret)
                return upx >= (IsExpanded ? 40f : 64f) ? 6 : -1;
            return upx >= (IsExpanded ? 60f : 90f) ? 4 : -1;
        }

        private void RefreshLabels(bool en)
        {
            int n = Math.Min(_markers.Count, Order.Length);
            int cnt = 0;
            for (int i = 0; i < n; i++)
            {
                int p = LabelPriority(_markers[i], i);
                if (p < 0) continue;
                Order[cnt] = i; Prio[cnt] = p; cnt++;
            }
            // ordena por prioridade desc (inserção — n pequeno)
            for (int a = 1; a < cnt; a++)
            {
                int oi = Order[a], op = Prio[a], b = a - 1;
                while (b >= 0 && Prio[b] < op) { Order[b + 1] = Order[b]; Prio[b + 1] = Prio[b]; b--; }
                Order[b + 1] = oi; Prio[b + 1] = op;
            }

            _occupied.Clear();
            for (int i = 0; i < _markers.Count; i++)
            {
                var m = _markers[i];
                float r = m.Kind == KindSun ? m.Rpx * 1.4f : m.Rpx + 2f;
                AddOcc(m.P.X - r, m.P.Y - r, m.P.X + r, m.P.Y + r);
            }
            if (_hasShip)
            {
                var sp = ShipScreen();
                AddOcc(sp.x - 9f, sp.y - 9f, sp.x + 9f, sp.y + 9f);
            }
            if (_legend != null && _legend.style.display != DisplayStyle.None)
            {
                float rlw = _legend.resolvedStyle.width;
                float rlh = _legend.resolvedStyle.height;
                float lw = !float.IsNaN(rlw) && !float.IsInfinity(rlw) && rlw > 16f ? rlw : (IsExpanded ? 473f : 0f);
                float lh = !float.IsNaN(rlh) && !float.IsInfinity(rlh) && rlh > 16f ? rlh : (IsExpanded ? 54f : 0f);
                if (lw > 0f && lh > 0f)
                {
                    float lx0 = 16f;
                    float ly0 = _h - 12f - lh;
                    AddOcc(lx0, ly0, lx0 + lw, ly0 + lh);
                }
            }

            var sunPt = UniverseStarMapRules.WorldToMap(0f, 0f, _panX, _panZ, _fitScale * _zoom, _w, _h);

            // Contagem de naves hostis ao lado do ícone (registrada antes dos rótulos para evitar colisão)
            int ci = 0;
            for (int i = 0; i < _markers.Count; i++)
            {
                var m = _markers[i];
                if (m.Kind != KindPlanet || m.Enemies <= 0 || m.Dim) continue;
                if (!Inside(new Vector2(m.P.X, m.P.Y), _w, _h, 0f)) continue;
                if (!IsExpanded && m.Rpx < 5f) continue;
                var l = GetCountLabel(ci++);
                string countTxt = m.Enemies.ToString();
                l.text = countTxt;
                float iconS = IsExpanded ? Mathf.Clamp(m.Rpx * 0.42f, 5f, 8f) : 4f;
                float clx = m.P.X + m.Rpx * 0.78f + (IsExpanded ? iconS * 1.6f + 3f : 9f);
                float cly = m.P.Y - m.Rpx * 0.78f - (IsExpanded ? iconS * 0.6f : 3f);
                l.style.left = clx;
                l.style.top = cly;
                l.style.display = DisplayStyle.Flex;
                float cw = Math.Max(16f, countTxt.Length * 10.5f * 0.65f + 12f);
                const float ch = 16f;
                AddOcc(clx - 2f, cly - ch * 0.5f - 2f, clx + cw + 2f, cly + ch * 0.5f + 2f);
            }
            for (int i = ci; i < _countLabels.Count; i++) _countLabels[i].style.display = DisplayStyle.None;

            // Ícone de cadeado (planetas bloqueados desenhados em DrawOverlay) registrado em _occupied
            for (int i = 0; i < _markers.Count; i++)
            {
                var m = _markers[i];
                if ((m.Kind != KindPlanet && m.Kind != KindHub) || !m.Locked || m.Dim) continue;
                if (!Inside(new Vector2(m.P.X, m.P.Y), _w, _h, m.Rpx * 3f)) continue;
                if (!IsExpanded && m.Rpx < 5f) continue;
                float iconS = IsExpanded ? Mathf.Clamp(m.Rpx * 0.42f, 5f, 8f) : 4f;
                float padS = iconS * 0.85f;
                float px = m.P.X + m.Rpx * 0.8f + iconS * 0.5f;
                float py = m.P.Y + m.Rpx * 0.8f + iconS * 0.4f;
                AddOcc(px - padS - 2f, py - padS - 2f, px + padS + 2f, py + padS + 2f);
            }

            // Legenda do anel tracejado (planetas secretos não descobertos — registrada antes dos rótulos)
            if (!RealScale && _hiddenSecrets > 0 && IsExpanded)
            {
                float rr = StarMapAtlasRules.SecretRing * _fitScale * _zoom;
                Vector2 top = new Vector2(sunPt.X, sunPt.Y - rr);
                if (Inside(top, _w, _h, -10f))
                {
                    string captionTxt = en
                        ? $"UNKNOWN ORBIT · {_hiddenSecrets} SECRET PLANET{(_hiddenSecrets > 1 ? "S" : "")}"
                        : $"ÓRBITA DESCONHECIDA · {_hiddenSecrets} PLANETA{(_hiddenSecrets > 1 ? "S" : "")} SECRETO{(_hiddenSecrets > 1 ? "S" : "")}";
                    _secretRingCaption.text = captionTxt;
                    _secretRingCaption.style.left = top.x;
                    _secretRingCaption.style.top = top.y;
                    _secretRingCaption.style.display = DisplayStyle.Flex;
                    float capW = captionTxt.Length * 11f * 0.62f + 22f;
                    const float capH = 20f;
                    AddOcc(top.x - capW * 0.5f - 2f, top.y - capH * 0.5f - 2f, top.x + capW * 0.5f + 2f, top.y + capH * 0.5f + 2f);
                }
                else _secretRingCaption.style.display = DisplayStyle.None;
            }
            else _secretRingCaption.style.display = DisplayStyle.None;

            float pulseTime = Time.unscaledTime;
            int used = 0;
            for (int k = 0; k < cnt; k++)
            {
                var m = _markers[Order[k]];
                bool big = Prio[k] >= 6;
                float fs = IsExpanded ? (Prio[k] >= 10 ? 15f : big ? 13f : 11.5f) : (Prio[k] >= 10 ? 11f : 9f);
                float bfs = IsExpanded ? 9.5f : 8f;
                string badge = (m.Kind == KindPlanet || m.Kind == KindHub) ? m.Chapter : (m.Kind == KindBlackHole ? m.Subtitle : "");
                Color conquestBadgeCol = Gold;
                bool hasConquestOverride = false;
                if (m.Kind == KindPlanet)
                {
                    bool showConquestBadge = m.UnderSiege
                        || m.IsFoundedFirstBase
                        || m.Conquered
                        || m.ConquestStage == PlanetConquestStage.GroundConquestBattle
                        || m.ConquestStage == PlanetConquestStage.ReadyForMothershipLanding
                        || (m.OrbitCleared && m.Section != StarMapSection.Story)
                        || (m.ConquestStage == PlanetConquestStage.OrbitalContested && Prio[k] >= 10 && string.IsNullOrEmpty(badge));
                    if (showConquestBadge && SpaceFlightHudOverlay.TryResolveConquestBadge(
                        m.ConquestRecord, m.UnderSiege, m.FirstBase && !m.Conquered, compact: true, out string cBadge, out Color cCol))
                    {
                        badge = cBadge;
                        conquestBadgeCol = cCol;
                        hasConquestOverride = true;
                    }
                    else if (m.Section == StarMapSection.Secret)
                    {
                        badge = en ? "SECRET" : "SECRETO";
                    }
                }
                if (!IsExpanded && Prio[k] < 10 && !m.UnderSiege) badge = "";
                float tw = m.Name.Length * fs * 0.63f + 8f;
                float bw = string.IsNullOrEmpty(badge) ? 0f : badge.Length * bfs * 0.68f + 14f;
                float boxW = Math.Max(tw, bw);
                float boxH = fs + 5f + (bw > 0f ? (IsExpanded ? 18f : 13f) : 0f);

                Vector2 c = new Vector2(m.P.X, m.P.Y);
                Vector2 outward = c - new Vector2(sunPt.X, sunPt.Y);
                outward = outward.sqrMagnitude > 1f ? outward.normalized : new Vector2(0f, 1f);
                float gap = m.Rpx + (m.Kind == KindSun ? 10f : 4f);
                bool placed = false;
                float lx = 0f, ly = 0f;
                for (int cand = 0; cand < 9 && !placed; cand++)
                {
                    Vector2 d;
                    switch (cand)
                    {
                        case 0: d = m.Kind == KindSun ? new Vector2(0f, 1f) : outward; break;
                        case 1: d = new Vector2(0f, 1f); break;
                        case 2: d = new Vector2(0f, -1f); break;
                        case 3: d = new Vector2(1f, 0f); break;
                        case 4: d = new Vector2(-1f, 0f); break;
                        case 5: d = new Vector2(0.71f, 0.71f); break;
                        case 6: d = new Vector2(-0.71f, 0.71f); break;
                        case 7: d = new Vector2(0.71f, -0.71f); break;
                        default: d = new Vector2(-0.71f, -0.71f); break;
                    }
                    float ax = c.x + d.x * gap, ay = c.y + d.y * gap;
                    float x0 = Math.Abs(d.x) < 0.35f ? ax - boxW * 0.5f : (d.x > 0f ? ax : ax - boxW);
                    float y0 = Math.Abs(d.y) < 0.35f ? ay - boxH * 0.5f : (d.y > 0f ? ay : ay - boxH);
                    if (x0 < 2f || y0 < 2f || x0 + boxW > _w - 2f || y0 + boxH > _h - 2f) continue;
                    if (Overlaps(x0, y0, x0 + boxW, y0 + boxH)) continue;
                    lx = x0; ly = y0; placed = true;
                }
                if (!placed && Prio[k] >= 10)
                {
                    lx = Mathf.Clamp(c.x - boxW * 0.5f, 2f, Math.Max(2f, _w - boxW - 2f));
                    ly = Mathf.Clamp(c.y + gap, 2f, Math.Max(2f, _h - boxH - 2f));
                    placed = true;
                }
                if (!placed) continue;
                AddOcc(lx, ly, lx + boxW, ly + boxH);

                var slot = GetLabel(used++);
                slot.Box.style.display = DisplayStyle.Flex;
                slot.Box.style.left = lx;
                slot.Box.style.top = ly;
                slot.Box.style.width = boxW;
                slot.Name.text = m.Name;
                slot.Name.style.fontSize = fs;
                slot.Name.style.unityFontStyleAndWeight = big || Prio[k] >= 10 ? FontStyle.Bold : FontStyle.Normal;
                Color nc;
                if (m.Kind == KindBlackHole) nc = new Color(1.00f, 0.66f, 0.86f);
                else if (m.Kind == KindHub) nc = new Color(1.00f, 0.86f, 0.46f);
                else if (m.Kind == KindSun) nc = new Color(1.00f, 0.86f, 0.60f, 0.85f);
                else if (m.UnderSiege) nc = new Color(1.00f, 0.46f, 0.48f);
                else if (m.IsFoundedFirstBase) nc = new Color(0.46f, 0.94f, 1.00f);
                else if (m.FirstBase) nc = new Color(1.00f, 0.90f, 0.50f);
                else if (m.Conquered) nc = new Color(0.44f, 0.94f, 0.66f);
                else if (m.Section == StarMapSection.Secret) nc = new Color(0.84f, 0.70f, 1.00f);
                else if (m.Section == StarMapSection.Story) nc = Color.white;
                else nc = new Color(0.80f, 0.90f, 1.00f);
                slot.Name.style.color = nc;
                if (bw > 0f)
                {
                    Color bc = hasConquestOverride
                        ? conquestBadgeCol
                        : (m.Kind == KindBlackHole
                            ? new Color(0.94f, 0.36f, 0.70f)
                            : (m.Kind == KindHub ? m.Col : (m.Section == StarMapSection.Secret ? Violet : Gold)));
                    if (m.UnderSiege)
                    {
                        float p01 = 0.5f + 0.5f * Mathf.Sin(pulseTime * 6.5f);
                        slot.Badge.style.color = Color.Lerp(new Color(1.00f, 0.78f, 0.80f), Color.white, p01);
                        slot.Badge.style.backgroundColor = Color.Lerp(new Color(0.40f, 0.04f, 0.06f, 0.94f), new Color(0.68f, 0.07f, 0.10f, 0.98f), p01);
                        SetBorder(slot.Badge, 1, Color.Lerp(new Color(0.92f, 0.22f, 0.24f, 0.85f), new Color(1.00f, 0.38f, 0.40f, 1.00f), p01));
                    }
                    else
                    {
                        slot.Badge.style.color = bc;
                        slot.Badge.style.backgroundColor = new Color(bc.r * 0.25f, bc.g * 0.2f, bc.b * 0.12f, 0.85f);
                        SetBorder(slot.Badge, 1, new Color(bc.r, bc.g, bc.b, 0.85f));
                    }
                    slot.Badge.text = badge;
                    slot.Badge.style.display = DisplayStyle.Flex;
                }
                else slot.Badge.style.display = DisplayStyle.None;
            }
            for (int i = used; i < _labels.Count; i++) _labels[i].Box.style.display = DisplayStyle.None;
        }

        private void AddOcc(float x0, float y0, float x1, float y1)
        {
            _occupied.Add(x0); _occupied.Add(y0); _occupied.Add(x1); _occupied.Add(y1);
        }

        private bool Overlaps(float x0, float y0, float x1, float y1)
        {
            for (int i = 0; i + 3 < _occupied.Count; i += 4)
                if (StarMapAtlasRules.RectsOverlap(x0, y0, x1, y1, _occupied[i], _occupied[i + 1], _occupied[i + 2], _occupied[i + 3])) return true;
            return false;
        }

        private Vector2 ShipScreen()
        {
            var sp = UniverseStarMapRules.WorldToMap(_shipX, _shipZ, _panX, _panZ, _fitScale * _zoom, _w, _h);
            return new Vector2(sp.X, sp.Y);
        }

        private Vector2 ToScreen(float realX, float realZ)
        {
            float x = realX, z = realZ;
            if (!RealScale)
            {
                var sp = StarMapAtlasRules.RealToSchematic(realX, realZ, _anchorsReal, _anchorsSchem, SchematicMetersPerUnit);
                x = sp.X; z = sp.Y;
            }
            var p = UniverseStarMapRules.WorldToMap(x, z, _panX, _panZ, _fitScale * _zoom, _w, _h);
            return new Vector2(p.X, p.Y);
        }

        // ============================ TOOLTIP ============================

        private static string FormatMapNum(double value, string fmt, bool en)
        {
            string s = value.ToString(fmt, System.Globalization.CultureInfo.InvariantCulture);
            return en ? s : s.Replace('.', ',');
        }

        /// <summary>Formata inteiro longo respeitando o separador de milhar de <paramref name="lang"/> sem depender da culture do SO (evita NBSP em fontes TTF).</summary>
        internal static string FormatLocaleInteger(long value, GameLanguage lang)
        {
            string raw = value.ToString("N0", System.Globalization.CultureInfo.InvariantCulture);
            switch (lang)
            {
                case GameLanguage.BR:
                case GameLanguage.PT:
                case GameLanguage.AL:
                    return raw.Replace(',', '.');
                case GameLanguage.FR:
                    return raw.Replace(',', ' ');
                default:
                    return raw;
            }
        }

        private float ComputeMarkerEtaSeconds(Marker m, float dist3D, float cruiseSpeed)
        {
            float arrR = m.Kind == KindBlackHole
                ? Math.Max(m.OrbitR, m.SurfaceR) * 1.15f
                : SpaceAutopilotRules.ComputeArrivalRadius(m.DockOrbitR, m.SurfaceR);
            CosmicVec3 shipPos = new CosmicVec3(_shipRx, _shipRy, _shipRz);
            CosmicVec3 targetPos = new CosmicVec3(m.Rx, m.Ry, m.Rz);
            float effectiveSpeed = cruiseSpeed;
            if (dist3D > 1e-3f)
            {
                float shipRadial = CosmicQuat.Dot(_shipVel, (targetPos - shipPos) * (1f / dist3D));
                if (shipRadial > effectiveSpeed) effectiveSpeed = shipRadial;
            }
            return SpaceAutopilotRules.ComputeRelativeClosingEtaSeconds(shipPos, targetPos, m.Velocity, arrR, effectiveSpeed);
        }

        private static string FormatEtaSafe(float eta)
        {
            return float.IsInfinity(eta) || float.IsNaN(eta) ? "--" : UniverseStarMapRules.FormatEta(eta);
        }

        private static string FormatMarkerPhysicsBlock(Marker m, bool en, bool expanded)
        {
            string massUnit = en ? "M Earth" : "M Terra";
            string massStr = FormatMapNum(m.MassEarthUnits, m.MassEarthUnits >= 10f ? "0" : "0.00", en);
            string densStr = FormatMapNum(m.BulkDensityGPerCm3, "0.00", en);
            string gravStr = FormatMapNum(m.SurfaceGravityG, "0.00", en);
            string escStr = FormatMapNum(m.EscapeVelocityKmS, "0.0", en);
            string periodStr = FormatMapNum(m.OrbitPeriodDays, m.OrbitPeriodDays >= 100f ? "0" : "0.0", en);
            string orbKmS = FormatMapNum(m.RealOrbitalVelKmS, "0.0", en);
            string gameMS = FormatMapNum(m.GameOrbitalVelMS, "0.0", en);
            string dayStr = FormatMapNum(Math.Abs((double)m.RotationPeriodHours), "0.0", en);
            string retroTag = m.IsRetrograde ? (en ? " (Retrograde)" : " (Retrógrado)") : "";
            string tiltStr = FormatMapNum(m.AxialTiltDeg, "0.0", en);
            string eccStr = FormatMapNum(m.Eccentricity, "0.00", en);
            string incStr = FormatMapNum(m.InclinationDeg, "0.0", en);

            if (!expanded)
                return $"<color=#C9DCF2>{massStr} {massUnit} · {gravStr} g · {periodStr} d · {dayStr} h{retroTag}</color>";

            if (en)
            {
                return $"<color=#C9DCF2>{massStr} {massUnit} · {densStr} g/cm³ · {gravStr} g · Esc {escStr} km/s</color>\n"
                     + $"<color=#B4CCE8>Orbit: {periodStr} d · {orbKmS} km/s ({gameMS} m/s) · e {eccStr} · i {incStr}°</color>\n"
                     + $"<color=#B4CCE8>Day: {dayStr} h{retroTag} · Tilt: {tiltStr}°</color>";
            }
            return $"<color=#C9DCF2>{massStr} {massUnit} · {densStr} g/cm³ · {gravStr} g · Esc {escStr} km/s</color>\n"
                 + $"<color=#B4CCE8>Órbita: {periodStr} d · {orbKmS} km/s ({gameMS} m/s) · e {eccStr} · i {incStr}°</color>\n"
                 + $"<color=#B4CCE8>Dia: {dayStr} h{retroTag} · Incl.: {tiltStr}°</color>";
        }

        private void RefreshTooltip(SpaceFlightWorld3DController ctrl, SpaceFlightPhysicsWorld pw, bool en)
        {
            if (!_cursorInside || _dragging)
            {
                _hoverIdx = -1;
                _tooltip.style.display = DisplayStyle.None;
                return;
            }
            _hoverIdx = UniverseStarMapRules.HitTest(_hitPoints, _hitRadii, _cursor.x, _cursor.y, IsExpanded ? 11f : 9f);
            if (_hoverIdx < 0 || _markers[_hoverIdx].Kind == KindSun)
            {
                _tooltip.style.display = DisplayStyle.None;
                return;
            }

            var m = _markers[_hoverIdx];
            float dx = m.Rx - _shipRx, dy = m.Ry - _shipRy, dz = m.Rz - _shipRz;
            float dist = (float)Math.Sqrt(dx * dx + dy * dy + dz * dz);
            float cruise = Math.Max(1f, pw.Ship.MaxNormalSpeed * Math.Max(0.15f, pw.Ship.SpeedLimiterRatio));
            // Planetas/hubs: altitude acima da superfície (PlanetOrbitZoneRules.Altitude), não distância ao centro.
            float shownDist = (m.Kind == KindPlanet || m.Kind == KindHub) ? Math.Max(0f, PlanetOrbitZoneRules.Altitude(dist, m.SurfaceR)) : dist;
            string distTxt = UniverseStarMapRules.FormatDistance(shownDist, en);
            _tooltipTitle.text = string.IsNullOrEmpty(m.Chapter)
                ? m.Name.ToUpperInvariant()
                : $"{m.Name.ToUpperInvariant()}  <color=#FFCC55><size=80%>{m.Chapter}</size></color>";

            string body;
            if (m.Kind == KindBlackHole)
            {
                string bhEta = FormatEtaSafe(ComputeMarkerEtaSeconds(m, dist, cruise));
                body = en
                    ? $"Black hole · {distTxt} · ETA {bhEta}\nNo-escape zone: conventional engines can't leave.\n<color=#9FD8FF>Click: warp to the safe observation rim.</color>"
                    : $"Buraco negro · {distTxt} · ETA {bhEta}\nZona sem retorno: o motor convencional não escapa.\n<color=#9FD8FF>Clique: dobra até a borda segura.</color>";
            }
            else if (string.Equals(m.Id, SpaceFlightPhysicsWorld.PlanetaryMothershipHubId, StringComparison.OrdinalIgnoreCase))
            {
                string eta = FormatEtaSafe(ComputeMarkerEtaSeconds(m, dist, cruise));
                string physBlock = FormatMarkerPhysicsBlock(m, en, IsExpanded);
                var session = _session?.Invoke();
                long pendingXp = (session?.PlayerSquad != null && session.PlayerSquad.Count > 0)
                    ? PlanetDiscover.Core.Combat.SessionUnconsolidatedXpRules.GetUnconsolidatedXp(session.PlayerSquad[0])
                    : 0L;
                string xpFormatted = FormatLocaleInteger(pendingXp, GameSettingsManager.CurrentLanguage);
                string xpLine = pendingXp > 0L
                    ? (en
                        ? $"<color=#FFD866>Unsaved session XP at risk: +{xpFormatted} XP</color>\nReturn & dock to consolidate and save (Checkpoint)!"
                        : $"<color=#FFD866>XP pendente em risco: +{xpFormatted} XP</color>\nRetorne e acople para consolidar e salvar (Checkpoint)!")
                    : (en
                        ? "<color=#7CF0C8>All XP safely consolidated · Mobile Central Base</color>"
                        : "<color=#7CF0C8>Todo XP salvo · Base Central móvel em órbita</color>");
                string hint = IsExpanded
                    ? (en ? "Click: focus · Double-click: return & save XP" : "Clique: focar · Duplo clique: retornar e salvar XP")
                    : (en ? "Click: fly back to Central Base & save XP" : "Clique: voar para a Base Central e salvar XP");
                body = $"<color=#7CF0E0>{m.Subtitle}</color>\n{distTxt} · ETA {eta}\n{xpLine}\n{physBlock}\n<color=#9FD8FF>{hint}</color>";
            }
            else if (m.IsPlanetHub)
            {
                string eta = FormatEtaSafe(ComputeMarkerEtaSeconds(m, dist, cruise));
                string physBlock = FormatMarkerPhysicsBlock(m, en, IsExpanded);
                string servicesLine = en
                    ? "<color=#FFD866>Capital Ecumenopolis · Safe Harbor (9 Districts)</color>\nForge · Exchange · Bank · Apothecary · Clans · Shipyard"
                    : "<color=#FFD866>Capital Ecumenópole · Porto Seguro (9 Distritos)</color>\nForja · Bolsa · Banco · Botica · Clãs · Estaleiro";
                string hint = IsExpanded
                    ? (en ? "Click: focus · Double-click: travel to Capital" : "Clique: focar · Duplo clique: viajar à Capital")
                    : (en ? "Click: travel & land in Aurea-Nexo" : "Clique: viajar e pousar em Áurea-Nexo");
                body = $"<color=#9FC8F0>{m.Subtitle}</color>\n{distTxt} · ETA {eta}\n{servicesLine}\n{physBlock}\n<color=#9FD8FF>{hint}</color>";
            }
            else
            {
                string eta = FormatEtaSafe(ComputeMarkerEtaSeconds(m, dist, cruise));
                string physBlock = FormatMarkerPhysicsBlock(m, en, IsExpanded);
                string sub = string.IsNullOrEmpty(m.Subtitle) ? "" : $"<color=#9FC8F0>{m.Subtitle}</color>\n";
                string status = SpaceFlightHudOverlay.FormatConquestStageDetails(m.ConquestRecord, m.UnderSiege, m.FirstBase && !m.Conquered);
                if (string.IsNullOrEmpty(status))
                {
                    status = m.FirstBase
                        ? (en ? "Your 1st base" : "Sua 1ª base")
                        : (m.Conquered ? (en ? "Conquered colony" : "Colônia conquistada") : (en ? "Unexplored" : "Inexplorado"));
                }
                string enemies = m.Enemies > 0
                    ? (en
                        ? (m.Enemies == 1 ? "<color=#FF7A82>1 ship in orbit</color>" : $"<color=#FF7A82>{m.Enemies} ships in orbit</color>")
                        : (m.Enemies == 1 ? "<color=#FF7A82>1 nave em órbita</color>" : $"<color=#FF7A82>{m.Enemies} naves em órbita</color>"))
                    : (en ? "<color=#7CF0C8>Orbit clear</color>" : "<color=#7CF0C8>Órbita limpa</color>");
                string lockTxt = m.Locked ? (en ? "\n<color=#FF9A9A>Locked: clear the orbit to land</color>" : "\n<color=#FF9A9A>Bloqueado: limpe a órbita para pousar</color>") : "";
                string hint = IsExpanded
                    ? (en ? "Click: focus · Double-click: travel · Right-click: select" : "Clique: focar · Duplo clique: viajar · Botão direito: selecionar")
                    : (en ? "Click: travel (autopilot + landing) · Right-click: select" : "Clique: viajar (piloto automático + pouso) · Botão direito: selecionar");
                body = $"{sub}{status} · {distTxt} · ETA {eta}\n{enemies}{lockTxt}\n{physBlock}\n<color=#9FD8FF>{hint}</color>";
            }
            _tooltipBody.text = body;
            _tooltip.style.display = DisplayStyle.Flex;
            float tipW = IsExpanded ? 340f : 256f;
            float resolvedH = _tooltip.resolvedStyle.height;
            float tipH = !float.IsNaN(resolvedH) && resolvedH > 16f ? resolvedH : (IsExpanded ? 216f : 176f);
            float left = m.P.X + m.Rpx + 12f;
            if (left + tipW > _w - 4f) left = Math.Max(4f, m.P.X - m.Rpx - 12f - tipW);
            float top = Math.Max(4f, Math.Min(Math.Max(4f, _h - tipH - 8f), m.P.Y - 20f));
            _tooltip.style.left = left;
            _tooltip.style.top = top;
        }

        // ============================ INPUT ============================

        private void OnPointerMove(PointerMoveEvent evt)
        {
            _cursor = new Vector2(evt.localPosition.x, evt.localPosition.y);
            _cursorInside = true;
            if (_pointerDown && _downButton == 0)
            {
                Vector2 d = _cursor - _downPos;
                if (!_dragging && d.sqrMagnitude > 36f)
                {
                    _dragging = true;
                    _tweenActive = false;
                    _pendingFocusBodyId = null;
                    _lastLeftClickBodyId = null;
                }
                if (_dragging)
                {
                    float scale = Math.Max(1e-6f, _fitScale * _zoom);
                    _panX = _downPanX - d.x / scale;
                    _panZ = _downPanZ + d.y / scale;
                    UniverseStarMapRules.ClampPan(ref _panX, ref _panZ, _extentAll, _zoom);
                    _tickAccum = 1f;
                }
            }
        }

        private void OnPointerDown(PointerDownEvent evt)
        {
            UIInputBlocker.SwallowPointer();
            _pointerDown = true;
            _downButton = evt.button;
            _pointerDownClickCount = evt.clickCount;
            _dragging = false;
            _downPos = new Vector2(evt.localPosition.x, evt.localPosition.y);
            _downPanX = _panX;
            _downPanZ = _panZ;
            _canvas.CapturePointer(evt.pointerId);
            evt.StopPropagation();
        }

        private void OnPointerUp(PointerUpEvent evt)
        {
            UIInputBlocker.SwallowPointer();
            if (_canvas.HasPointerCapture(evt.pointerId))
                _canvas.ReleasePointer(evt.pointerId);
            bool wasDrag = _dragging;
            int clickCount = Math.Max(evt.clickCount, _pointerDownClickCount);
            _pointerDown = false;
            _pointerDownClickCount = 0;
            _dragging = false;
            evt.StopPropagation();
            if (wasDrag) return;

            Vector2 p = new Vector2(evt.localPosition.x, evt.localPosition.y);
            float now = Time.unscaledTime;
            int idx = UniverseStarMapRules.HitTest(_hitPoints, _hitRadii, p.x, p.y, IsExpanded ? 14f : 10f);
            Marker hitMarker = idx >= 0 ? _markers[idx] : null;
            string hitTravelId = (hitMarker != null && (hitMarker.Kind == KindPlanet || hitMarker.Kind == KindHub))
                ? hitMarker.Id
                : null;

            // Mapa expandido + botão esquerdo: resolve duplo clique mesmo se o foco tiver movido o planeta ou clickCount voltar 1.
            if (IsExpanded && evt.button == 0)
            {
                string doubleClickTarget = UniverseStarMapRules.ResolveExpandedLeftClickDoubleClickTarget(
                    hitTravelId,
                    clickCount,
                    p.x, p.y,
                    now,
                    _lastLeftClickBodyId,
                    _lastLeftClickPos.x, _lastLeftClickPos.y,
                    _lastLeftClickTime);
                if (!string.IsNullOrEmpty(doubleClickTarget))
                {
                    _pendingFocusBodyId = null;
                    _lastLeftClickBodyId = null;
                    _tweenActive = false;
                    OnBodyActivated?.Invoke(doubleClickTarget);
                    _tickAccum = 1f;
                    return;
                }
            }

            if (hitMarker == null)
            {
                _pendingFocusBodyId = null;
                _lastLeftClickBodyId = null;
                if (clickCount >= 2) ResetView();
                return;
            }
            if (hitMarker.Kind == KindSun)
            {
                _pendingFocusBodyId = null;
                _lastLeftClickBodyId = null;
                return;
            }
            if (hitMarker.Kind == KindBlackHole)
            {
                _pendingFocusBodyId = null;
                _lastLeftClickBodyId = null;
                if (evt.button == 0) OnBlackHoleActivated?.Invoke(hitMarker.Id);
                return;
            }
            if (evt.button == 1)
            {
                _pendingFocusBodyId = null;
                _lastLeftClickBodyId = null;
                OnBodySelected?.Invoke(hitMarker.Id);
            }
            else if (evt.button == 0)
            {
                if (!IsExpanded)
                {
                    _pendingFocusBodyId = null;
                    _lastLeftClickBodyId = null;
                    OnBodyActivated?.Invoke(hitMarker.Id);
                }
                else
                {
                    _lastLeftClickBodyId = hitMarker.Id;
                    _lastLeftClickPos = p;
                    _lastLeftClickTime = now;
                    OnBodySelected?.Invoke(hitMarker.Id);
                    // Adia levemente o tween de foco para o 2º clique do duplo clique cair exatamente no mesmo planeta.
                    _pendingFocusBodyId = hitMarker.Id;
                    _pendingFocusAtTime = now + UniverseStarMapRules.ExpandedFocusDelaySeconds;
                }
            }
            _tickAccum = 1f;
        }

        private void OnWheel(WheelEvent evt)
        {
            UIInputBlocker.SwallowPointer();
            _tweenActive = false;
            _cursor = evt.localMousePosition;
            _cursorInside = true;
            float notches = -evt.delta.y;
            if (Math.Abs(notches) < 0.01f) return;
            float factor = (float)Math.Pow(UniverseStarMapRules.ZoomStepPerNotch, Math.Max(-4f, Math.Min(4f, notches / 3f)));
            _zoom = UniverseStarMapRules.ZoomAroundCursor(_zoom, factor, _fitScale, _cursor.x, _cursor.y, _w, _h, ref _panX, ref _panZ);
            UniverseStarMapRules.ClampPan(ref _panX, ref _panZ, _extentAll, _zoom);
            _tickAccum = 1f;
            evt.StopPropagation();
        }

        // ============================ DESENHO: FUNDO ============================

        private void DrawBackground(MeshGenerationContext mgc)
        {
            float w = _canvas.contentRect.width, h = _canvas.contentRect.height;
            if (float.IsNaN(w) || w < 8f || h < 8f) return;
            var p = mgc.painter2D;
            p.lineCap = LineCap.Round;
            p.lineJoin = LineJoin.Round;
            float t = Time.unscaledTime;
            float scale = _fitScale * _zoom;
            var sunPt = UniverseStarMapRules.WorldToMap(0f, 0f, _panX, _panZ, scale, w, h);
            Vector2 sun = new Vector2(sunPt.X, sunPt.Y);
            float diag = Mathf.Sqrt(w * w + h * h);

            // 1. Nebulosa suave (camadas concêntricas de baixa opacidade = gradiente) com parallax leve
            float parX = -_panX * scale * 0.04f, parY = _panZ * scale * 0.04f;
            for (int i = 0; i < _nebula.Length; i++)
            {
                var nb = _nebula[i];
                Vector2 c = new Vector2(nb.X * w + parX, nb.Y * h + parY);
                float R = nb.R * diag * 0.6f;
                for (int k = 0; k < 7; k++)
                {
                    float rr = R * (1f - k * 0.13f);
                    Disc(p, c, rr, new Color(nb.C.r, nb.C.g, nb.C.b, 0.018f + k * 0.004f));
                }
            }

            // 2. Campo estelar com cintilação + parallax por profundidade
            for (int i = 0; i < _stars.Length; i++)
            {
                var s = _stars[i];
                float sx = Repeat(s.X * w - _panX * scale * s.Depth, w);
                float sy = Repeat(s.Y * h + _panZ * scale * s.Depth, h);
                float a = (s.Size > 2f ? 0.85f : 0.45f) * (0.65f + 0.35f * Mathf.Sin(t * (0.8f + s.Phase * 0.3f) + s.Phase));
                Rect(p, new Vector2(sx, sy), s.Size, s.Size, new Color(0.82f, 0.90f, 1.00f, a));
                if (s.Size > 2f)
                {
                    Rect(p, new Vector2(sx, sy), s.Size * 3.2f, 0.6f, new Color(0.82f, 0.90f, 1.00f, a * 0.35f));
                    Rect(p, new Vector2(sx, sy), 0.6f, s.Size * 3.2f, new Color(0.82f, 0.90f, 1.00f, a * 0.35f));
                }
            }

            // 3. Órbitas
            if (!RealScale)
            {
                for (int k = 0; k < 12; k++)
                {
                    float a = k * Mathf.PI / 6f;
                    Vector2 dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                    Line(p, sun + dir * StarMapAtlasRules.HubRing * 0.6f * scale, sun + dir * StarMapAtlasRules.LayoutExtent * scale, new Color(0.30f, 0.80f, 1.00f, 0.035f), 1f);
                }
                Circle(p, sun, StarMapAtlasRules.HubRing * scale, new Color(1.00f, 0.80f, 0.36f, 0.16f), 1f);
                float sr = StarMapAtlasRules.StoryRing * scale;
                Circle(p, sun, sr, new Color(StoryRingCol.r, StoryRingCol.g, StoryRingCol.b, 0.06f), 6f);
                Circle(p, sun, sr, new Color(StoryRingCol.r, StoryRingCol.g, StoryRingCol.b, 0.42f), 1.3f);
                Circle(p, sun, StarMapAtlasRules.ExplorationInnerRing * scale, new Color(0.36f, 0.82f, 1.00f, 0.24f), 1f);
                Circle(p, sun, StarMapAtlasRules.ExplorationOuterRing * scale, new Color(0.36f, 0.82f, 1.00f, 0.17f), 1f);
                DashedCircle(p, sun, StarMapAtlasRules.SecretRing * scale, new Color(Violet.r, Violet.g, Violet.b, 0.40f), 1.2f, 96);
                // marcadores de progresso no anel da história (pequenos ticks entre capítulos)
                for (int i = 0; i < _markers.Count; i++)
                {
                    var m = _markers[i];
                    if (m.Kind != KindPlanet || m.Section != StarMapSection.Story) continue;
                    Vector2 c = new Vector2(m.P.X, m.P.Y);
                    Vector2 d = (c - sun).sqrMagnitude > 1f ? (c - sun).normalized : Vector2.up;
                    Line(p, c + d * (m.Rpx + 3f), c + d * (m.Rpx + 7f), new Color(StoryRingCol.r, StoryRingCol.g, StoryRingCol.b, 0.5f), 1f);
                }
            }
            else
            {
                float ringStep = 2500f;
                int rings = (int)Math.Ceiling(_extentAll / ringStep);
                for (int i = 1; i <= rings; i++)
                {
                    float rr = i * ringStep * scale;
                    if (rr < 6f) continue;
                    Circle(p, sun, rr, new Color(0.30f, 0.80f, 1.00f, i % 2 == 0 ? 0.09f : 0.05f), 1f);
                }
                for (int i = 0; i < _markers.Count; i++)
                {
                    var m = _markers[i];
                    if (m.Kind != KindPlanet && m.Kind != KindHub) continue;
                    bool isTarget = string.Equals(m.Id, _selectedId, StringComparison.OrdinalIgnoreCase);
                    Color oc = isTarget ? new Color(1.00f, 0.80f, 0.26f, 0.36f) : new Color(m.Col.r, m.Col.g, m.Col.b, m.Section == StarMapSection.Story ? 0.18f : 0.09f);
                    DrawKeplerOrbitEllipse(p, m, sun, scale, w, h, oc, isTarget ? 1.4f : 1f, 72);
                }
            }

            // 4. Varredura de radar sutil
            float sweep = (t * 0.45f) % (Mathf.PI * 2f);
            float maxR = (RealScale ? _extentAll : StarMapAtlasRules.LayoutExtent) * scale;
            for (int k = 0; k < 5; k++)
            {
                float a = sweep - k * 0.045f;
                Line(p, sun, sun + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * maxR, new Color(0.40f, 0.95f, 1.00f, 0.045f * (1f - k / 5f)), 2f);
            }

            // 5. Sol: irradiação cósmica suave + filamentos magnéticos orgânicos (a esfera 3D + coroa + partículas CSS ficam em _sunLayer)
            var sunM = _markers.Count > 0 && _markers[0].Kind == KindSun ? _markers[0] : null;
            float sR = Math.Max(5f, sunM != null ? sunM.Rpx : 8f);
            DrawSunOrganicBackgroundAccent(p, sun, sR, t);

            // 6. Rota da Nave-Mãe até o alvo
            if (_hasShip)
            {
                Vector2 shipPt = ShipScreen();
                Marker routeTarget = FindMarker(_autopilotId) ?? FindMarker(_selectedId);
                if (routeTarget != null)
                {
                    bool ap = _autopilotId != null;
                    Vector2 tp = new Vector2(routeTarget.P.X, routeTarget.P.Y);
                    Vector2 dir = tp - shipPt;
                    float len = dir.magnitude;
                    if (len > routeTarget.Rpx + 4f)
                    {
                        Vector2 end = tp - dir / len * (routeTarget.Rpx + 5f);
                        if (ap) Line(p, shipPt, end, new Color(1.00f, 0.82f, 0.30f, 0.12f), 6f);
                        DashedLine(p, shipPt, end, ap ? new Color(1.00f, 0.84f, 0.34f, 0.95f) : new Color(0.46f, 0.92f, 1.00f, 0.60f),
                            ap ? 2.2f : 1.4f, ap ? 5f : 6f, 5f, ap ? t * 26f : t * 6f);
                    }
                }
            }

            // 7. Anomalias (buracos negros)
            for (int i = 0; i < _markers.Count; i++)
            {
                var m = _markers[i];
                if (m.Kind != KindBlackHole) continue;
                Vector2 c = new Vector2(m.P.X, m.P.Y);
                if (!Inside(c, w, h, m.Rpx * 3f)) continue;
                float dimA = m.Dim ? 0.3f : 1f;
                if (RealScale)
                {
                    float capture = m.OrbitR * scale;
                    if (capture > 4f) DashedCircle(p, c, capture, new Color(1.00f, 0.25f, 0.40f, 0.30f * dimA), 1.2f, 22);
                }
                for (int k = 0; k < 5; k++)
                    Disc(p, c, m.Rpx * (3.2f - k * 0.4f), new Color(0.62f, 0.12f, 0.52f, 0.035f * dimA));
                float spin = t * 1.6f + i;
                Arc(p, c, m.Rpx * 1.65f, spin, spin + 4.2f, new Color(1.00f, 0.52f, 0.80f, 0.85f * dimA), 2.2f);
                Arc(p, c, m.Rpx * 1.3f, -spin * 1.3f, -spin * 1.3f + 3.6f, new Color(1.00f, 0.80f, 0.40f, 0.70f * dimA), 1.4f);
                Disc(p, c, m.Rpx, new Color(0.0f, 0.0f, 0.0f, 1f));
                Circle(p, c, m.Rpx, new Color(1.00f, 0.66f, 0.86f, 0.9f * dimA), 1f);
            }

            // 8. Corsários do setor fora de órbita e Monstros Espaciais Cósmicos (beacons bioluminescentes)
            for (int i = 0; i < _blips.Count; i++)
            {
                var b = _blips[i];
                if (b.IsSpaceMonster)
                {
                    Vector2 c = ToScreen(b.X, b.Z);
                    if (!Inside(c, w, h, 16f)) continue;
                    Color acc = new Color(0.00f, 0.94f, 1.00f);
                    if (!string.IsNullOrEmpty(b.AccentHex) && ColorUtility.TryParseHtmlString(b.AccentHex, out Color parsed))
                        acc = parsed;
                    float phase = t * (b.IsBoss ? 3.2f : 2.2f) + i * 0.73f;
                    float pulse = 0.5f + 0.5f * Mathf.Sin(phase);
                    float coreR = b.IsBoss ? 5.2f : 3.4f;
                    float ringR = (b.IsBoss ? 10.5f : 6.2f) + pulse * (b.IsBoss ? 5.5f : 3.2f);
                    // Halo bioluminescente externo
                    Disc(p, c, ringR, new Color(acc.r, acc.g, acc.b, b.IsBoss ? 0.14f : 0.10f));
                    Circle(p, c, ringR, new Color(acc.r, acc.g, acc.b, (b.IsBoss ? 0.72f : 0.48f) * (1.0f - pulse * 0.35f)), b.IsBoss ? 1.5f : 1.0f);
                    if (b.IsBoss)
                        Circle(p, c, coreR + 3.8f, new Color(1.00f, 0.86f, 0.45f, 0.72f), 1.2f);
                    // Estrela-guia de 4 pontas + núcleo luminoso
                    float spike = b.IsBoss ? 9.5f : 5.5f;
                    Line(p, new Vector2(c.x - spike, c.y), new Vector2(c.x + spike, c.y), new Color(acc.r, acc.g, acc.b, 0.85f), b.IsBoss ? 1.6f : 1.1f);
                    Line(p, new Vector2(c.x, c.y - spike), new Vector2(c.x, c.y + spike), new Color(acc.r, acc.g, acc.b, 0.85f), b.IsBoss ? 1.6f : 1.1f);
                    Diamond(p, c, coreR, acc);
                    Disc(p, c, coreR * 0.42f, new Color(1f, 1f, 1f, 0.92f));
                    continue;
                }
                if (!b.IsRoamer) continue;
                Vector2 rc = ToScreen(b.X, b.Z);
                if (!Inside(rc, w, h, 0f)) continue;
                Diamond(p, rc, b.IsBoss ? 3.8f : 2.8f, Danger);
            }
        }

        // ============================ DESENHO: SOBRE OS PLANETAS ============================

        private void DrawOverlay(MeshGenerationContext mgc)
        {
            float w = _overlay.contentRect.width, h = _overlay.contentRect.height;
            if (float.IsNaN(w) || w < 8f || h < 8f || _markers.Count == 0) return;
            var p = mgc.painter2D;
            p.lineCap = LineCap.Round;
            p.lineJoin = LineJoin.Round;
            float t = Time.unscaledTime;
            float scale = _fitScale * _zoom;
            var sunPt = UniverseStarMapRules.WorldToMap(0f, 0f, _panX, _panZ, scale, w, h);
            Vector2 sun = new Vector2(sunPt.X, sunPt.Y);

            for (int i = 0; i < _markers.Count; i++)
            {
                var m = _markers[i];
                if (m.Kind != KindPlanet && m.Kind != KindHub) continue;
                Vector2 c = new Vector2(m.P.X, m.P.Y);
                if (!Inside(c, w, h, m.Rpx * 3f)) continue;
                float r = m.Rpx;
                if (m.Kind == KindHub && !m.IsPlanetHub)
                {
                    float a0 = m.Dim ? 0.3f : 1f;
                    Hexagon(p, c, r * 1.3f, new Color(m.Col.r, m.Col.g, m.Col.b, 0.22f * a0), true);
                    Hexagon(p, c, r * 1.3f, new Color(m.Col.r, m.Col.g, m.Col.b, a0), false);
                    Hexagon(p, c, r * 0.6f, new Color(0.75f, 1.00f, 0.96f, 0.9f * a0), true);
                    continue;
                }
                float dimA = m.Dim ? 0.25f : 1f;
                Vector2 away = (c - sun).sqrMagnitude > 1f ? (c - sun).normalized : new Vector2(0.7f, 0.7f);

                // lado noturno: 3 crescentes sobrepostos = degradê suave
                Crescent(p, c, r, away, -0.55f, new Color(0f, 0f, 0.02f, m.IsPlanetHub ? 0.22f : 0.30f));
                Crescent(p, c, r, away, 0.05f, new Color(0f, 0f, 0.02f, m.IsPlanetHub ? 0.20f : 0.28f));
                Crescent(p, c, r, away, 0.55f, new Color(0f, 0f, 0.02f, m.IsPlanetHub ? 0.14f : 0.20f));
                // atmosfera fina + luz de borda do lado do Sol
                Color atm = m.Section == StarMapSection.Secret ? Violet : m.Col;
                Circle(p, c, r + 1.2f, new Color(atm.r, atm.g, atm.b, 0.55f * dimA), 1.2f);
                Circle(p, c, r + 3f, new Color(atm.r, atm.g, atm.b, 0.16f * dimA), 2.6f);
                Circle(p, c, r + 6f, new Color(atm.r, atm.g, atm.b, 0.06f * dimA), 4f);
                float la = Mathf.Atan2(-away.y, -away.x);
                Arc(p, c, r - 0.6f, la - 1.05f, la + 1.05f, new Color(1.00f, 0.95f, 0.84f, 0.55f * dimA), 1.4f);

                if (m.IsPlanetHub)
                {
                    // Anel orbital imperial dourado-ciano exclusivo do Planeta Confederado Galáctico
                    Circle(p, c, r + 4.8f, new Color(Gold.r, Gold.g, Gold.b, 0.72f * dimA), 1.35f);
                    float spinRing = t * 0.65f;
                    Arc(p, c, r + 7.4f, spinRing, spinRing + 1.7f, new Color(0.36f, 0.92f, 1.00f, 0.68f * dimA), 1.2f);
                    Arc(p, c, r + 7.4f, spinRing + Mathf.PI, spinRing + Mathf.PI + 1.7f, new Color(Gold.r, Gold.g, Gold.b, 0.68f * dimA), 1.2f);
                }

                if (m.Section == StarMapSection.Secret)
                    DashedCircle(p, c, r + 9f, new Color(Violet.r, Violet.g, Violet.b, 0.6f * dimA), 1.2f, 18);

                if (m.Dim) continue;
                if (m.Kind == KindPlanet)
                {
                    if (m.UnderSiege)
                    {
                        float sp01 = 0.5f + 0.5f * Mathf.Sin(t * 6.5f + i);
                        Color sc = Color.Lerp(new Color(0.76f, 0.08f, 0.14f, 0.72f), new Color(1.00f, 0.22f, 0.26f, 1.00f), sp01);
                        Circle(p, c, r + 5.2f + sp01 * 2.2f, sc, IsExpanded ? 2.2f : 1.5f);
                        float sRot = -t * 2.6f;
                        Arc(p, c, r + 8.5f, sRot, sRot + 1.4f, sc, IsExpanded ? 1.8f : 1.2f);
                        Arc(p, c, r + 8.5f, sRot + Mathf.PI, sRot + Mathf.PI + 1.4f, sc, IsExpanded ? 1.8f : 1.2f);
                    }
                    else if (m.IsFoundedFirstBase)
                    {
                        Circle(p, c, r + 4.4f, new Color(0.18f, 0.88f, 1.00f, 0.92f), IsExpanded ? 1.8f : 1.2f);
                    }
                    else if (m.Conquered)
                    {
                        Circle(p, c, r + 4.2f, new Color(0.20f, 0.92f, 0.56f, 0.86f), IsExpanded ? 1.6f : 1.1f);
                        Arc(p, c, r + 6.0f, t * 0.4f, t * 0.4f + 2.2f, new Color(0.98f, 0.82f, 0.30f, 0.72f), IsExpanded ? 1.2f : 0.9f);
                    }
                    else if (m.ConquestStage == PlanetConquestStage.GroundConquestBattle)
                    {
                        Circle(p, c, r + 4.4f, new Color(1.00f, 0.64f, 0.16f, 0.88f), IsExpanded ? 1.7f : 1.1f);
                    }
                    else if (m.ConquestStage == PlanetConquestStage.ReadyForMothershipLanding)
                    {
                        Circle(p, c, r + 4.2f, new Color(0.14f, 0.98f, 0.84f, 0.88f), IsExpanded ? 1.6f : 1.1f);
                    }
                    else if (m.FirstBase)
                    {
                        Circle(p, c, r + 4.2f, new Color(0.18f, 0.88f, 1.00f, 0.86f), IsExpanded ? 1.6f : 1.1f);
                    }
                    else if (m.OrbitCleared)
                    {
                        Circle(p, c, r + 3.8f, new Color(0.46f, 0.74f, 1.00f, 0.68f), IsExpanded ? 1.3f : 0.9f);
                    }
                    else if (m.ConquestStage == PlanetConquestStage.OrbitalContested)
                    {
                        Circle(p, c, r + 3.4f, new Color(0.46f, 0.54f, 0.64f, 0.46f), IsExpanded ? 1.0f : 0.8f);
                    }
                }
                float iconS = IsExpanded ? Mathf.Clamp(r * 0.42f, 5f, 8f) : 4f;
                Vector2 tr = c + new Vector2(r * 0.78f, -r * 0.78f) + new Vector2(iconS * 0.6f, -iconS * 0.6f);
                Vector2 tl = c + new Vector2(-r * 0.78f, -r * 0.78f) + new Vector2(-iconS * 0.6f, -iconS * 0.6f);
                if (m.UnderSiege && (IsExpanded || r >= 5f)) Triangle(p, tl, iconS, new Color(1.00f, 0.24f, 0.28f, 1f));
                else if (m.FirstBase) Crown(p, tl, iconS, m.IsFoundedFirstBase ? new Color(0.18f, 0.88f, 1.00f, 1f) : Gold);
                else if (m.Conquered) Shield(p, tl, iconS, new Color(0.32f, 0.92f, 0.56f, 1f));
                if (m.Enemies > 0)
                {
                    float pulse = 0.55f + 0.35f * Mathf.Sin(t * 4f + i);
                    Arc(p, c, r + 4.5f, t * 1.4f, t * 1.4f + 1.6f, new Color(1.00f, 0.30f, 0.34f, pulse), 1.6f);
                    Arc(p, c, r + 4.5f, t * 1.4f + Mathf.PI, t * 1.4f + Mathf.PI + 1.6f, new Color(1.00f, 0.30f, 0.34f, pulse), 1.6f);
                    if (IsExpanded || r >= 5f) Triangle(p, tr, iconS, Danger);
                }
                if (m.Locked && (IsExpanded || r >= 5f))
                    Padlock(p, c + new Vector2(r * 0.8f + iconS * 0.5f, r * 0.8f + iconS * 0.4f), iconS * 0.85f, new Color(1.00f, 0.50f, 0.50f, 1f));
            }

            // Alvo selecionado: colchetes dourados giratórios · hover: anel branco
            var sel = FindMarker(_selectedId);
            if (sel != null && sel.Kind != KindSun)
            {
                Vector2 c = new Vector2(sel.P.X, sel.P.Y);
                float br = sel.Rpx + 9f + 1.5f * Mathf.Sin(t * 3f);
                float rot = t * 0.8f;
                for (int k = 0; k < 4; k++)
                {
                    float a0 = rot + k * Mathf.PI * 0.5f;
                    Arc(p, c, br, a0, a0 + 0.62f, Gold, 2f);
                }
            }
            if (_hoverIdx >= 0 && _hoverIdx < _markers.Count && _markers[_hoverIdx].Kind != KindSun)
            {
                var hm = _markers[_hoverIdx];
                Circle(p, new Vector2(hm.P.X, hm.P.Y), hm.Rpx + 6f, new Color(1f, 1f, 1f, 0.85f), 1.2f);
            }

            // Nave-Mãe
            if (_hasShip)
            {
                Vector2 shipPt = ShipScreen();
                bool shipInside = Inside(shipPt, w, h, 0f);
                Vector2 drawPt = shipInside ? shipPt : ClampToEdge(shipPt, w, h, 10f);
                float hd = _shipHeading * Mathf.Deg2Rad;
                Vector2 fwd = new Vector2(Mathf.Sin(hd), -Mathf.Cos(hd));
                Vector2 rgt = new Vector2(-fwd.y, fwd.x);
                float s = IsExpanded ? 9f : 6.5f;
                if (shipInside)
                {
                    float cone = s * 5f;
                    p.fillColor = new Color(0.40f, 0.95f, 1.00f, 0.10f);
                    p.BeginPath();
                    p.MoveTo(drawPt);
                    p.LineTo(drawPt + (fwd + rgt * 0.45f).normalized * cone);
                    p.LineTo(drawPt + (fwd - rgt * 0.45f).normalized * cone);
                    p.ClosePath();
                    p.Fill();
                    float pr = s + 4f + ((t * 14f) % 12f);
                    Circle(p, drawPt, pr, new Color(0.40f, 0.95f, 1.00f, Mathf.Clamp01(0.7f - (pr - s) / 18f)), 1.2f);
                }
                p.fillColor = new Color(0.86f, 1.00f, 1.00f, 1f);
                p.strokeColor = new Color(0.10f, 0.70f, 0.95f, 1f);
                p.lineWidth = 1.4f;
                p.BeginPath();
                p.MoveTo(drawPt + fwd * s * 1.25f);
                p.LineTo(drawPt - fwd * s * 0.8f + rgt * s * 0.85f);
                p.LineTo(drawPt - fwd * s * 0.35f);
                p.LineTo(drawPt - fwd * s * 0.8f - rgt * s * 0.85f);
                p.ClosePath();
                p.Fill();
                p.Stroke();
            }

            // Indicadores de borda (alvo fora do quadro)
            for (int i = 0; i < _markers.Count; i++)
            {
                var m = _markers[i];
                bool isTarget = string.Equals(m.Id, _selectedId, StringComparison.OrdinalIgnoreCase) || string.Equals(m.Id, _autopilotId, StringComparison.OrdinalIgnoreCase);
                if (m.Kind != KindBlackHole && !isTarget) continue;
                Vector2 c = new Vector2(m.P.X, m.P.Y);
                if (Inside(c, w, h, 0f)) continue;
                Vector2 e = ClampToEdge(c, w, h, 9f);
                Vector2 dir = (c - new Vector2(w * 0.5f, h * 0.5f)).normalized;
                Vector2 n = new Vector2(-dir.y, dir.x);
                p.fillColor = isTarget ? Gold : new Color(1.00f, 0.50f, 0.78f, 0.9f);
                p.BeginPath();
                p.MoveTo(e + dir * 6f);
                p.LineTo(e - dir * 3f + n * 5f);
                p.LineTo(e - dir * 3f - n * 5f);
                p.ClosePath();
                p.Fill();
            }

            // Moldura: cantos dourados (+ escala só na vista real)
            float cl = IsExpanded ? 22f : 14f;
            Color fc = new Color(1.00f, 0.80f, 0.26f, 0.85f);
            Line(p, new Vector2(3, 3), new Vector2(3 + cl, 3), fc, 2f); Line(p, new Vector2(3, 3), new Vector2(3, 3 + cl), fc, 2f);
            Line(p, new Vector2(w - 3, 3), new Vector2(w - 3 - cl, 3), fc, 2f); Line(p, new Vector2(w - 3, 3), new Vector2(w - 3, 3 + cl), fc, 2f);
            Line(p, new Vector2(3, h - 3), new Vector2(3 + cl, h - 3), fc, 2f); Line(p, new Vector2(3, h - 3), new Vector2(3, h - 3 - cl), fc, 2f);
            Line(p, new Vector2(w - 3, h - 3), new Vector2(w - 3 - cl, h - 3), fc, 2f); Line(p, new Vector2(w - 3, h - 3), new Vector2(w - 3, h - 3 - cl), fc, 2f);
            if (RealScale && !IsExpanded)
            {
                float barPx = 1000f * scale;
                Vector2 b0 = new Vector2(10f, h - 12f);
                if (barPx > 8f && barPx < w * 0.5f)
                {
                    Line(p, b0, b0 + new Vector2(barPx, 0f), new Color(0.60f, 0.92f, 1.00f, 0.8f), 1.4f);
                    Line(p, b0 + new Vector2(0f, -3f), b0 + new Vector2(0f, 3f), new Color(0.60f, 0.92f, 1.00f, 0.8f), 1.4f);
                    Line(p, b0 + new Vector2(barPx, -3f), b0 + new Vector2(barPx, 3f), new Color(0.60f, 0.92f, 1.00f, 0.8f), 1.4f);
                }
            }
        }

        // ============================ LEGENDA ============================

        private VisualElement BuildLegend()
        {
            var box = new VisualElement { name = "StarMapLegend" };
            box.pickingMode = PickingMode.Ignore;
            box.style.position = Position.Absolute;
            box.style.left = 16;
            box.style.bottom = 12;
            box.style.maxWidth = Length.Percent(96f);
            box.style.flexDirection = FlexDirection.Column;
            box.style.backgroundColor = new Color(0.020f, 0.020f, 0.020f, 0.92f);
            box.style.paddingLeft = 12; box.style.paddingRight = 12; box.style.paddingTop = 6; box.style.paddingBottom = 6;
            SetRadius(box, 7);
            SetBorder(box, 1, new Color(0.84f, 0.68f, 0.34f, 0.56f));
            var r1 = LegendRow(); var r2 = LegendRow();
            box.Add(r1); box.Add(r2);
            bool exp = IsExpanded;
            LegendItem(r1, 0, new Color(0.18f, 0.88f, 1.00f), ConquestLocalization.T("conquest.first_base", "1ª base", "1st base"), exp);
            LegendItem(r1, 1, new Color(0.32f, 0.92f, 0.56f), ConquestLocalization.T("modal.conquered", "Conquistado", "Conquered"), exp);
            LegendItem(r1, 2, new Color(1.00f, 0.24f, 0.28f), ConquestLocalization.T("modal.under_siege", "Sob cerco", "Under siege"), exp);
            LegendItem(r1, 4, new Color(1.00f, 0.64f, 0.16f), ConquestLocalization.T("modal.ground_battle", "Batalha terrestre", "Ground battle"), exp);
            LegendItem(r1, 4, new Color(0.14f, 0.98f, 0.84f), ConquestLocalization.T("modal.ready_landing", "Pronto p/ pouso", "Ready landing"), exp);
            LegendItem(r1, 4, new Color(0.46f, 0.74f, 1.00f), LocalizationCatalog.T("Órbita limpa", "Orbit clear"), exp);
            LegendItem(r1, 4, new Color(0.46f, 0.54f, 0.64f), LocalizationCatalog.T("Contestada", "Contested"), exp);
            LegendItem(r1, 3, new Color(1.00f, 0.50f, 0.50f), LocalizationCatalog.T("Bloqueado", "Locked"), exp);
            LegendItem(r2, 2, Danger, LocalizationCatalog.T("Hostil (naves)", "Hostile (ships)"), exp);
            LegendItem(r2, 4, StoryRingCol, LocalizationCatalog.T("História", "Story"), exp);
            LegendItem(r2, 4, new Color(0.36f, 0.82f, 1.00f), LocalizationCatalog.T("Exploração", "Exploration"), exp);
            LegendItem(r2, 5, Violet, LocalizationCatalog.T("Secreto", "Secret"), exp);
            LegendItem(r2, 6, Magenta, LocalizationCatalog.T("Anomalia", "Anomaly"), exp);
            LegendItem(r2, 7, new Color(0.00f, 0.94f, 1.00f), LocalizationCatalog.T("Monstro espacial", "Space monster"), exp);
            return box;
        }

        private static VisualElement LegendRow()
        {
            var r = new VisualElement();
            r.pickingMode = PickingMode.Ignore;
            r.style.flexDirection = FlexDirection.Row;
            r.style.flexWrap = Wrap.Wrap;
            r.style.alignItems = Align.Center;
            r.style.marginTop = 1; r.style.marginBottom = 1;
            return r;
        }

        private static void LegendItem(VisualElement row, int shape, Color c, string text, bool expanded)
        {
            var item = new VisualElement();
            item.pickingMode = PickingMode.Ignore;
            item.style.flexDirection = FlexDirection.Row;
            item.style.alignItems = Align.Center;
            item.style.flexShrink = 0;
            item.style.marginRight = 10;
            item.style.marginTop = 1;
            item.style.marginBottom = 1;
            var icon = new VisualElement();
            icon.pickingMode = PickingMode.Ignore;
            icon.style.width = 16; icon.style.height = 12;
            icon.style.flexShrink = 0;
            icon.generateVisualContent += mgc =>
            {
                var p = mgc.painter2D;
                Vector2 ctr = new Vector2(8f, 6f);
                switch (shape)
                {
                    case 0: Crown(p, ctr, 6f, c); break;
                    case 1: Shield(p, ctr, 6f, c); break;
                    case 2: Triangle(p, ctr, 6f, c); break;
                    case 3: Padlock(p, ctr, 5.5f, c); break;
                    case 4: Line(p, new Vector2(1f, 6f), new Vector2(15f, 6f), c, 2f); break;
                    case 5: DashedLine(p, new Vector2(1f, 6f), new Vector2(15f, 6f), c, 2f, 3f, 2f, 0f); break;
                    case 7:
                        Circle(p, ctr, 5.0f, new Color(c.r, c.g, c.b, 0.65f), 1.0f);
                        Line(p, new Vector2(ctr.x - 5.2f, ctr.y), new Vector2(ctr.x + 5.2f, ctr.y), c, 1.2f);
                        Line(p, new Vector2(ctr.x, ctr.y - 5.2f), new Vector2(ctr.x, ctr.y + 5.2f), c, 1.2f);
                        Diamond(p, ctr, 2.8f, c);
                        Disc(p, ctr, 1.2f, Color.white);
                        break;
                    default: Disc(p, ctr, 4.5f, Color.black); Circle(p, ctr, 4.5f, c, 1.5f); break;
                }
            };
            item.Add(icon);
            var l = new Label(text);
            l.pickingMode = PickingMode.Ignore;
            l.style.fontSize = expanded ? 11 : 10;
            l.style.color = new Color(0.84f, 0.92f, 1.00f);
            l.style.marginLeft = 3; l.style.marginRight = 0;
            l.style.paddingLeft = 0; l.style.paddingRight = 0;
            l.style.whiteSpace = WhiteSpace.NoWrap;
            l.style.flexShrink = 0;
            item.Add(l);
            row.Add(item);
        }

        // ============================ HELPERS ============================

        private Marker FindMarker(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            for (int i = 0; i < _markers.Count; i++)
                if (string.Equals(_markers[i].Id, id, StringComparison.OrdinalIgnoreCase)) return _markers[i];
            return null;
        }

        private static float Repeat(float v, float len)
        {
            if (len <= 0f) return v;
            v %= len;
            return v < 0f ? v + len : v;
        }

        private static void SetRadius(VisualElement e, float r)
        {
            e.style.borderTopLeftRadius = r; e.style.borderTopRightRadius = r;
            e.style.borderBottomLeftRadius = r; e.style.borderBottomRightRadius = r;
        }

        private static void SetBorder(VisualElement e, float w, Color c)
        {
            e.style.borderTopWidth = w; e.style.borderBottomWidth = w; e.style.borderLeftWidth = w; e.style.borderRightWidth = w;
            e.style.borderTopColor = c; e.style.borderBottomColor = c; e.style.borderLeftColor = c; e.style.borderRightColor = c;
        }

        private static bool Inside(Vector2 c, float w, float h, float margin)
        {
            return c.x >= -margin && c.x <= w + margin && c.y >= -margin && c.y <= h + margin;
        }

        private static Vector2 ClampToEdge(Vector2 c, float w, float h, float inset)
        {
            Vector2 center = new Vector2(w * 0.5f, h * 0.5f);
            Vector2 d = c - center;
            if (d.sqrMagnitude < 1e-4f) return center;
            float sx = (w * 0.5f - inset) / Math.Max(1e-4f, Math.Abs(d.x));
            float sy = (h * 0.5f - inset) / Math.Max(1e-4f, Math.Abs(d.y));
            return center + d * Math.Min(sx, sy);
        }

        /// <summary>Crescente de sombra: semicírculo do lado oposto ao Sol + terminador elíptico (k&gt;0 = sombra maior que a metade).</summary>
        private static void Crescent(Painter2D p, Vector2 c, float r, Vector2 away, float k, Color col)
        {
            if (r < 2f) return;
            Vector2 perp = new Vector2(-away.y, away.x);
            const int Steps = 14;
            p.fillColor = col;
            p.BeginPath();
            for (int i = 0; i <= Steps; i++)
            {
                float a = -Mathf.PI * 0.5f + Mathf.PI * i / Steps;
                Vector2 v = c + (away * Mathf.Cos(a) + perp * Mathf.Sin(a)) * r;
                if (i == 0) p.MoveTo(v); else p.LineTo(v);
            }
            for (int i = Steps; i >= 0; i--)
            {
                float a = -Mathf.PI * 0.5f + Mathf.PI * i / Steps;
                Vector2 v = c + (perp * Mathf.Sin(a) - away * (k * Mathf.Cos(a))) * r;
                p.LineTo(v);
            }
            p.ClosePath();
            p.Fill();
        }

        private static void Crown(Painter2D p, Vector2 c, float s, Color col)
        {
            p.fillColor = col;
            p.BeginPath();
            p.MoveTo(c + new Vector2(-s, s * 0.55f));
            p.LineTo(c + new Vector2(-s, -s * 0.45f));
            p.LineTo(c + new Vector2(-s * 0.5f, s * 0.05f));
            p.LineTo(c + new Vector2(0f, -s * 0.85f));
            p.LineTo(c + new Vector2(s * 0.5f, s * 0.05f));
            p.LineTo(c + new Vector2(s, -s * 0.45f));
            p.LineTo(c + new Vector2(s, s * 0.55f));
            p.ClosePath();
            p.Fill();
        }

        private static void Shield(Painter2D p, Vector2 c, float s, Color col)
        {
            p.fillColor = col;
            p.BeginPath();
            p.MoveTo(c + new Vector2(-s * 0.8f, -s * 0.8f));
            p.LineTo(c + new Vector2(s * 0.8f, -s * 0.8f));
            p.LineTo(c + new Vector2(s * 0.8f, 0f));
            p.LineTo(c + new Vector2(0f, s));
            p.LineTo(c + new Vector2(-s * 0.8f, 0f));
            p.ClosePath();
            p.Fill();
        }

        private static void Triangle(Painter2D p, Vector2 c, float s, Color col)
        {
            p.fillColor = col;
            p.BeginPath();
            p.MoveTo(c + new Vector2(0f, -s));
            p.LineTo(c + new Vector2(s, s * 0.8f));
            p.LineTo(c + new Vector2(-s, s * 0.8f));
            p.ClosePath();
            p.Fill();
            p.fillColor = new Color(0.10f, 0.0f, 0.0f, 0.9f);
            Rect(p, c + new Vector2(0f, -s * 0.05f), s * 0.18f, s * 0.7f, new Color(0.15f, 0f, 0f, 0.9f));
        }

        private static void Padlock(Painter2D p, Vector2 c, float s, Color col)
        {
            Rect(p, c + new Vector2(0f, s * 0.35f), s * 1.5f, s * 1.1f, col);
            Arc(p, c + new Vector2(0f, -s * 0.15f), s * 0.5f, Mathf.PI, Mathf.PI * 2f, col, Math.Max(1.2f, s * 0.28f));
        }

        private static void Disc(Painter2D p, Vector2 c, float r, Color col)
        {
            if (r <= 0.2f) return;
            p.fillColor = col;
            p.BeginPath();
            p.Arc(c, r, Angle.Degrees(0f), Angle.Degrees(360f));
            p.Fill();
        }

        private static void Circle(Painter2D p, Vector2 c, float r, Color col, float width)
        {
            if (r <= 0.5f) return;
            p.strokeColor = col;
            p.lineWidth = width;
            p.BeginPath();
            p.Arc(c, r, Angle.Degrees(0f), Angle.Degrees(360f));
            p.Stroke();
        }

        private void DrawKeplerOrbitEllipse(Painter2D p, Marker m, Vector2 sunFallback, float scale, float w, float h, Color col, float width, int segments)
        {
            if (m.SemiMajorAxis <= 1f)
            {
                Circle(p, sunFallback, m.OrbitR * scale, col, width);
                return;
            }
            int segs = Math.Max(24, segments);
            float step = Mathf.PI * 2f / segs;
            p.strokeColor = col;
            p.lineWidth = width;
            p.BeginPath();
            for (int k = 0; k < segs; k++)
            {
                CosmicVec3 wp = PlanetOrbitalPhysicsCatalog.SampleKeplerOrbitPoint3D(
                    m.SemiMajorAxis, m.Eccentricity, m.InclinationDeg,
                    m.LonAscNodeDeg, m.ArgPeriapsisDeg, k * step);
                StarMapPoint sp = UniverseStarMapRules.WorldToMap(wp.X, wp.Z, _panX, _panZ, scale, w, h);
                if (k == 0) p.MoveTo(new Vector2(sp.X, sp.Y));
                else p.LineTo(new Vector2(sp.X, sp.Y));
            }
            p.ClosePath();
            p.Stroke();
        }

        private static void Arc(Painter2D p, Vector2 c, float r, float a0, float a1, Color col, float width)
        {
            if (r <= 0.5f) return;
            p.strokeColor = col;
            p.lineWidth = width;
            p.BeginPath();
            p.Arc(c, r, Angle.Radians(a0), Angle.Radians(a1));
            p.Stroke();
        }

        private static void DashedCircle(Painter2D p, Vector2 c, float r, Color col, float width, int segments)
        {
            if (r <= 2f) return;
            p.strokeColor = col;
            p.lineWidth = width;
            float step = Mathf.PI * 2f / segments;
            for (int i = 0; i < segments; i++)
            {
                float a0 = i * step;
                p.BeginPath();
                p.Arc(c, r, Angle.Radians(a0), Angle.Radians(a0 + step * 0.5f));
                p.Stroke();
            }
        }

        private static void Line(Painter2D p, Vector2 a, Vector2 b, Color col, float width)
        {
            p.strokeColor = col;
            p.lineWidth = width;
            p.BeginPath();
            p.MoveTo(a);
            p.LineTo(b);
            p.Stroke();
        }

        private static void DashedLine(Painter2D p, Vector2 a, Vector2 b, Color col, float width, float dash, float gap, float offset)
        {
            Vector2 d = b - a;
            float len = d.magnitude;
            if (len < 1f) return;
            Vector2 u = d / len;
            float period = dash + gap;
            float start = -(offset % period);
            p.strokeColor = col;
            p.lineWidth = width;
            p.BeginPath();
            int guard = 0;
            for (float s = start; s < len && guard < 600; s += period, guard++)
            {
                float s0 = Math.Max(0f, s);
                float s1 = Math.Min(len, s + dash);
                if (s1 <= s0) continue;
                p.MoveTo(a + u * s0);
                p.LineTo(a + u * s1);
            }
            p.Stroke();
        }

        private static void Diamond(Painter2D p, Vector2 c, float r, Color col)
        {
            p.fillColor = col;
            p.BeginPath();
            p.MoveTo(c + new Vector2(0, -r));
            p.LineTo(c + new Vector2(r, 0));
            p.LineTo(c + new Vector2(0, r));
            p.LineTo(c + new Vector2(-r, 0));
            p.ClosePath();
            p.Fill();
        }

        private static void Rect(Painter2D p, Vector2 c, float w, float h, Color col)
        {
            p.fillColor = col;
            p.BeginPath();
            p.MoveTo(c + new Vector2(-w * 0.5f, -h * 0.5f));
            p.LineTo(c + new Vector2(w * 0.5f, -h * 0.5f));
            p.LineTo(c + new Vector2(w * 0.5f, h * 0.5f));
            p.LineTo(c + new Vector2(-w * 0.5f, h * 0.5f));
            p.ClosePath();
            p.Fill();
        }

        private static void Hexagon(Painter2D p, Vector2 c, float r, Color col, bool fill)
        {
            p.BeginPath();
            for (int i = 0; i < 6; i++)
            {
                float a = Mathf.PI / 6f + i * Mathf.PI / 3f;
                Vector2 v = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
                if (i == 0) p.MoveTo(v); else p.LineTo(v);
            }
            p.ClosePath();
            if (fill) { p.fillColor = col; p.Fill(); }
            else { p.strokeColor = col; p.lineWidth = 1.4f; p.Stroke(); }
        }
    }

    /// <summary>Descoberta persistente dos planetas secretos do Atlas por conta/campanha via GameSession (sem PlayerPrefs global).</summary>
    public static class StarMapSecretDiscovery
    {
        private static readonly HashSet<string> EphemeralCache = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        private static GameSession ResolveSession(GameSession explicitSession)
        {
            if (explicitSession != null) return explicitSession;
            return PlanetDiscover.Presentation.KharDunSceneRuntimeController.SharedPhase1Session;
        }

        public static bool IsDiscovered(string bodyId, bool conquered = false)
            => IsDiscovered(bodyId, conquered, null);

        public static bool IsDiscovered(string bodyId, bool conquered, GameSession session)
        {
            if (string.IsNullOrEmpty(bodyId)) return false;
            if (conquered) return true;
            var s = ResolveSession(session);
            if (s != null)
                return s.HasDiscoveredStarMapSecret(bodyId);
            return EphemeralCache.Contains(bodyId);
        }

        public static void MarkDiscovered(string bodyId)
            => MarkDiscovered(bodyId, null);

        public static void MarkDiscovered(string bodyId, GameSession session)
        {
            if (string.IsNullOrEmpty(bodyId)) return;
            var s = ResolveSession(session);
            if (s != null)
            {
                s.MarkStarMapSecretDiscovered(bodyId);
                return;
            }
            EphemeralCache.Add(bodyId);
        }
    }
}
