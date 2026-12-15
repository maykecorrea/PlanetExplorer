using System;
using System.Collections.Generic;
using PlanetDiscover.Backend;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Core.World;
using PlanetDiscover.Presentation.Input;
using UnityEngine;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Mapa do Universo holográfico (top-down XZ) do Voo Espacial 3D, desenhado em UI Toolkit Painter2D:
    /// Sol, 26 planetas nas posições orbitais reais (orbitam ao vivo), hub Áurea-Nexo, 4 buracos negros,
    /// Nave-Mãe com rumo, presença inimiga por planeta, alvo selecionado com colchetes animados, rota pontilhada do
    /// piloto automático, rótulos de capítulo, zoom no cursor (roda), pan (arrastar), tooltip de hover e indicadores de borda.
    /// Clique esquerdo num planeta = piloto automático + entrada ao chegar · Clique direito = só selecionar (alvo da Dobra).
    /// Mesma classe serve o cartão compacto sempre ligado e a vista expandida ([M]).
    /// </summary>
    public sealed class SpaceUniverseStarMapView
    {
        private const int KindSun = 0, KindPlanet = 1, KindHub = 2, KindBlackHole = 3;

        private sealed class Marker
        {
            public string Id;
            public int Kind;
            public float Wx, Wz;
            public float SurfaceR;
            public float OrbitR;
            public float Rpx;
            public Color Col;
            public string Name;
            public string Chapter;
            public int Enemies;
            public bool Conquered;
            public bool FirstBase;
            public bool Locked;
            public StarMapPoint P;
        }

        public VisualElement Root { get; }
        public bool IsExpanded { get; }

        /// <summary>Clique esquerdo num planeta/hub (id do corpo).</summary>
        public event Action<string> OnBodyActivated;
        /// <summary>Clique direito num planeta/hub: apenas seleciona o alvo.</summary>
        public event Action<string> OnBodySelected;
        /// <summary>Clique num buraco negro (Dobra até a borda segura de observação).</summary>
        public event Action<string> OnBlackHoleActivated;

        private readonly Func<SpaceFlightWorld3DController> _ctrl;
        private readonly Func<GameSession> _session;
        private readonly VisualElement _canvas;
        private readonly VisualElement _labelLayer;
        private readonly VisualElement _tooltip;
        private readonly Label _tooltipTitle;
        private readonly Label _tooltipBody;
        private readonly List<Marker> _markers = new List<Marker>(40);
        private readonly List<StarMapPoint> _hitPoints = new List<StarMapPoint>(40);
        private readonly List<float> _hitRadii = new List<float>(40);
        private readonly List<SpaceFlightWorld3DController.StarMapEnemyBlip> _blips = new List<SpaceFlightWorld3DController.StarMapEnemyBlip>(64);
        private readonly List<CosmicVec3> _extentPts = new List<CosmicVec3>(40);
        private readonly List<Label> _nameLabels = new List<Label>(40);

        private float _zoom = 1f;
        private float _panX, _panZ;
        private bool _viewInitialized;
        private float _extentAll = 1f;
        private float _extentPlanets = 1f;
        private float _fitScale = 1f;
        private float _w, _h;
        private int _hoverIdx = -1;
        private Vector2 _cursor;
        private bool _cursorInside;
        private bool _dragging;
        private bool _pointerDown;
        private int _downButton;
        private Vector2 _downPos;
        private float _downPanX, _downPanZ;
        private float _tickAccum;
        private string _selectedId;
        private string _autopilotId;
        private float _shipX, _shipZ, _shipHeading;
        private bool _hasShip;

        private static readonly Color Cyan = new Color(0.32f, 0.92f, 1.00f, 1f);
        private static readonly Color Gold = new Color(1.00f, 0.80f, 0.26f, 1f);
        private static readonly Color Danger = new Color(1.00f, 0.28f, 0.34f, 1f);
        private static readonly Color Magenta = new Color(0.92f, 0.30f, 0.66f, 1f);

        public SpaceUniverseStarMapView(Func<SpaceFlightWorld3DController> ctrl, Func<GameSession> session, bool expanded)
        {
            _ctrl = ctrl;
            _session = session;
            IsExpanded = expanded;

            Root = new VisualElement { name = expanded ? "SpaceUniverseMapExpanded" : "SpaceUniverseMapCompact" };
            Root.style.flexGrow = 1;
            Root.style.flexShrink = 1;
            Root.style.minHeight = 0;
            Root.style.overflow = Overflow.Hidden;
            Root.style.borderTopLeftRadius = 8; Root.style.borderTopRightRadius = 8;
            Root.style.borderBottomLeftRadius = 8; Root.style.borderBottomRightRadius = 8;
            Root.style.backgroundColor = new Color(0.010f, 0.022f, 0.060f, 0.94f);
            Color rim = new Color(0.24f, 0.76f, 0.96f, 0.55f);
            Root.style.borderTopWidth = 1; Root.style.borderBottomWidth = 1; Root.style.borderLeftWidth = 1; Root.style.borderRightWidth = 1;
            Root.style.borderTopColor = rim; Root.style.borderBottomColor = rim; Root.style.borderLeftColor = rim; Root.style.borderRightColor = rim;

            _canvas = new VisualElement { name = "StarMapCanvas" };
            _canvas.style.position = Position.Absolute;
            _canvas.style.left = 0; _canvas.style.top = 0; _canvas.style.right = 0; _canvas.style.bottom = 0;
            _canvas.pickingMode = PickingMode.Position;
            _canvas.generateVisualContent += Draw;
            Root.Add(_canvas);

            _labelLayer = new VisualElement { name = "StarMapLabels" };
            _labelLayer.pickingMode = PickingMode.Ignore;
            _labelLayer.style.position = Position.Absolute;
            _labelLayer.style.left = 0; _labelLayer.style.top = 0; _labelLayer.style.right = 0; _labelLayer.style.bottom = 0;
            Root.Add(_labelLayer);

            _tooltip = new VisualElement { name = "StarMapTooltip" };
            _tooltip.pickingMode = PickingMode.Ignore;
            _tooltip.style.position = Position.Absolute;
            _tooltip.style.display = DisplayStyle.None;
            _tooltip.style.backgroundColor = new Color(0.02f, 0.05f, 0.12f, 0.96f);
            _tooltip.style.paddingLeft = 8; _tooltip.style.paddingRight = 8; _tooltip.style.paddingTop = 5; _tooltip.style.paddingBottom = 6;
            _tooltip.style.borderTopLeftRadius = 6; _tooltip.style.borderTopRightRadius = 6;
            _tooltip.style.borderBottomLeftRadius = 6; _tooltip.style.borderBottomRightRadius = 6;
            _tooltip.style.borderTopWidth = 1; _tooltip.style.borderBottomWidth = 1; _tooltip.style.borderLeftWidth = 3; _tooltip.style.borderRightWidth = 1;
            Color tRim = new Color(1.00f, 0.80f, 0.26f, 0.85f);
            _tooltip.style.borderTopColor = tRim; _tooltip.style.borderBottomColor = tRim; _tooltip.style.borderLeftColor = tRim; _tooltip.style.borderRightColor = tRim;
            _tooltip.style.maxWidth = expanded ? 300 : 230;
            _tooltipTitle = new Label();
            _tooltipTitle.pickingMode = PickingMode.Ignore;
            _tooltipTitle.style.fontSize = expanded ? 13 : 11;
            _tooltipTitle.style.unityFontStyleAndWeight = FontStyle.Bold;
            _tooltipTitle.style.color = new Color(1.00f, 0.88f, 0.46f);
            _tooltip.Add(_tooltipTitle);
            _tooltipBody = new Label();
            _tooltipBody.pickingMode = PickingMode.Ignore;
            _tooltipBody.style.fontSize = expanded ? 11 : 10;
            _tooltipBody.style.whiteSpace = WhiteSpace.Normal;
            _tooltipBody.style.color = new Color(0.84f, 0.93f, 1.00f);
            _tooltipBody.style.marginTop = 2;
            _tooltip.Add(_tooltipBody);
            Root.Add(_tooltip);

            _canvas.RegisterCallback<PointerMoveEvent>(OnPointerMove);
            _canvas.RegisterCallback<PointerDownEvent>(OnPointerDown);
            _canvas.RegisterCallback<PointerUpEvent>(OnPointerUp);
            _canvas.RegisterCallback<PointerLeaveEvent>(_ => { _cursorInside = false; _hoverIdx = -1; _tooltip.style.display = DisplayStyle.None; });
            _canvas.RegisterCallback<WheelEvent>(OnWheel);
            _canvas.RegisterCallback<GeometryChangedEvent>(_ => _canvas.MarkDirtyRepaint());
        }

        // ============================ API ============================

        public void ZoomBy(float factor)
        {
            float px = _cursorInside ? _cursor.x : _w * 0.5f;
            float py = _cursorInside ? _cursor.y : _h * 0.5f;
            _zoom = UniverseStarMapRules.ZoomAroundCursor(_zoom, factor, _fitScale, px, py, _w, _h, ref _panX, ref _panZ);
            UniverseStarMapRules.ClampPan(ref _panX, ref _panZ, _extentAll, _zoom);
            _canvas.MarkDirtyRepaint();
        }

        public void ResetView()
        {
            _zoom = DefaultZoom();
            _panX = 0f;
            _panZ = 0f;
            _canvas.MarkDirtyRepaint();
        }

        public void CenterOnShip()
        {
            if (!_hasShip) return;
            if (_zoom < 2.2f) _zoom = UniverseStarMapRules.ClampZoom(Math.Max(_zoom, 2.6f));
            _panX = _shipX;
            _panZ = _shipZ;
            UniverseStarMapRules.ClampPan(ref _panX, ref _panZ, _extentAll, _zoom);
            _canvas.MarkDirtyRepaint();
        }

        private float DefaultZoom()
        {
            if (IsExpanded) return 1f;
            // Compacto: enquadra os planetas (os buracos negros ficam como setas na borda)
            return UniverseStarMapRules.ClampZoom(_extentAll / Math.Max(1f, _extentPlanets * 1.04f));
        }

        /// <summary>Atualiza dados (~30 Hz) e redesenha. Chamar todo frame enquanto visível.</summary>
        public void Tick(float unscaledDt)
        {
            _tickAccum += unscaledDt;
            if (_tickAccum < 1f / 30f) return;
            _tickAccum = 0f;
            if (Root.resolvedStyle.display == DisplayStyle.None) return;
            RefreshData();
            _canvas.MarkDirtyRepaint();
        }

        // ============================ DADOS ============================

        private void RefreshData()
        {
            var ctrl = _ctrl?.Invoke();
            var pw = ctrl?.PhysicsWorld;
            _w = _canvas.contentRect.width;
            _h = _canvas.contentRect.height;
            if (pw == null || float.IsNaN(_w) || _w < 8f || _h < 8f) return;

            var session = _session?.Invoke();
            var conquest = session?.PlanetConquest;
            bool hasFirst = conquest != null && conquest.HasFirstBase;
            string firstBaseId = hasFirst ? conquest.FirstBasePlanetId : PlanetConquestManager.RecommendedFirstBasePlanetId;

            _markers.Clear();
            _extentPts.Clear();
            float planetMax = 1f;
            for (int i = 0; i < pw.Bodies.Count; i++)
            {
                var b = pw.Bodies[i];
                if (b == null) continue;
                var m = new Marker
                {
                    Id = b.BodyId,
                    Kind = b.IsStar ? KindSun : KindPlanet,
                    Wx = b.Position.X,
                    Wz = b.Position.Z,
                    SurfaceR = b.SurfaceRadius,
                    OrbitR = (float)Math.Sqrt(b.Position.X * b.Position.X + b.Position.Z * b.Position.Z)
                };
                m.Name = UniverseStarMapRules.SplitChapterLabel(b.Name, out string ch);
                m.Chapter = ch;
                if (!b.IsStar)
                {
                    var rec = conquest?.GetRecord(b.BodyId);
                    m.Conquered = rec != null && rec.IsConquered;
                    m.FirstBase = string.Equals(b.BodyId, firstBaseId, StringComparison.OrdinalIgnoreCase);
                    m.Enemies = ctrl.CountAliveEnemiesNearPlanet(b.BodyId);
                    m.Locked = !ctrl.CanEnterPlanetNow(b.BodyId, out _);
                    m.Col = ResolvePlanetColor(session, b.BodyId);
                    planetMax = Math.Max(planetMax, m.OrbitR + b.SurfaceRadius);
                }
                else
                {
                    m.Col = new Color(1.00f, 0.74f, 0.30f, 1f);
                }
                _markers.Add(m);
                _extentPts.Add(b.Position);
            }
            for (int i = 0; i < pw.OrbitalHubs.Count; i++)
            {
                var h = pw.OrbitalHubs[i];
                if (h == null) continue;
                var m = new Marker
                {
                    Id = h.BodyId, Kind = KindHub, Wx = h.Position.X, Wz = h.Position.Z, SurfaceR = h.SurfaceRadius,
                    OrbitR = (float)Math.Sqrt(h.Position.X * h.Position.X + h.Position.Z * h.Position.Z),
                    Col = Gold
                };
                m.Name = UniverseStarMapRules.SplitChapterLabel(h.Name, out string ch);
                m.Chapter = ch;
                _markers.Add(m);
                _extentPts.Add(h.Position);
            }
            for (int i = 0; i < pw.BlackHoles.Count; i++)
            {
                var bh = pw.BlackHoles[i];
                if (bh == null) continue;
                _markers.Add(new Marker
                {
                    Id = bh.BodyId, Kind = KindBlackHole, Wx = bh.Position.X, Wz = bh.Position.Z,
                    SurfaceR = Math.Max(bh.AccretionOuterRadius, bh.EventHorizonRadius * 3f),
                    OrbitR = bh.NoEscapeCaptureRadius,
                    Name = bh.Name, Chapter = "", Col = Magenta
                });
                _extentPts.Add(bh.Position);
            }

            _extentAll = UniverseStarMapRules.ComputeSystemExtent(_extentPts, 0.06f);
            _extentPlanets = Math.Min(_extentAll, planetMax * 1.06f);
            _fitScale = UniverseStarMapRules.ComputeFitScale(_extentAll, _w, _h, IsExpanded ? 26f : 12f);
            if (!_viewInitialized)
            {
                _viewInitialized = true;
                ResetView();
            }
            UniverseStarMapRules.ClampPan(ref _panX, ref _panZ, _extentAll, _zoom);

            var ship = pw.Ship;
            _hasShip = true;
            _shipX = ship.Position.X;
            _shipZ = ship.Position.Z;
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
                switch (m.Kind)
                {
                    case KindSun: m.Rpx = UniverseStarMapRules.ComputeBodyMarkerRadius(m.SurfaceR, scale, IsExpanded ? 7f : 5f, 26f); break;
                    case KindBlackHole: m.Rpx = UniverseStarMapRules.ComputeBodyMarkerRadius(m.SurfaceR * 0.35f, scale, IsExpanded ? 6f : 4.5f, 22f); break;
                    case KindHub: m.Rpx = IsExpanded ? 5.5f : 4f; break;
                    default: m.Rpx = UniverseStarMapRules.ComputeBodyMarkerRadius(m.SurfaceR, scale, IsExpanded ? 4.2f : 3.0f, 16f); break;
                }
                _hitPoints.Add(m.P);
                _hitRadii.Add(m.Kind == KindSun ? 0f : m.Rpx);
            }

            RefreshLabels();
            RefreshTooltip(ctrl, pw);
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
                c = Color.HSVToRGB(((h & 0x7fffffff) % 360) / 360f, 0.55f, 1f);
            }
            PlanetColorCache[bodyId] = c;
            return c;
        }

        private void RefreshLabels()
        {
            int used = 0;
            bool showAll = IsExpanded || _zoom >= 2.4f;
            for (int i = 0; i < _markers.Count; i++)
            {
                var m = _markers[i];
                bool important = m.FirstBase || string.Equals(m.Id, _selectedId, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(m.Id, _autopilotId, StringComparison.OrdinalIgnoreCase) || i == _hoverIdx;
                if (m.Kind == KindSun && !IsExpanded) continue;
                if (!showAll && !important) continue;
                if (m.P.X < -40f || m.P.X > _w + 40f || m.P.Y < -20f || m.P.Y > _h + 20f) continue;

                Label lbl;
                if (used < _nameLabels.Count) lbl = _nameLabels[used];
                else
                {
                    lbl = new Label();
                    lbl.pickingMode = PickingMode.Ignore;
                    lbl.style.position = Position.Absolute;
                    lbl.style.unityTextAlign = TextAnchor.UpperCenter;
                    lbl.style.translate = new Translate(Length.Percent(-50f), Length.Percent(0f));
                    lbl.style.paddingLeft = 0; lbl.style.paddingRight = 0; lbl.style.paddingTop = 0; lbl.style.paddingBottom = 0;
                    lbl.style.marginLeft = 0; lbl.style.marginTop = 0;
                    lbl.style.unityTextOutlineWidth = 0.6f;
                    lbl.style.unityTextOutlineColor = new Color(0f, 0f, 0f, 0.85f);
                    _labelLayer.Add(lbl);
                    _nameLabels.Add(lbl);
                }
                used++;
                bool chapterLine = IsExpanded && !string.IsNullOrEmpty(m.Chapter);
                lbl.text = chapterLine ? m.Name + "\n<size=80%><color=#FFCC55>" + m.Chapter + "</color></size>" : m.Name;
                lbl.enableRichText = true;
                lbl.style.fontSize = IsExpanded ? (important ? 12 : 10) : 9;
                lbl.style.unityFontStyleAndWeight = important ? FontStyle.Bold : FontStyle.Normal;
                lbl.style.color = m.Kind == KindBlackHole ? new Color(1.00f, 0.66f, 0.84f)
                    : (m.FirstBase ? new Color(1.00f, 0.88f, 0.46f)
                    : (m.Conquered ? new Color(0.50f, 0.98f, 0.92f) : new Color(0.86f, 0.94f, 1.00f, important ? 1f : 0.82f)));
                lbl.style.left = m.P.X;
                lbl.style.top = m.P.Y + m.Rpx + 3f;
                lbl.style.display = DisplayStyle.Flex;
            }
            for (int i = used; i < _nameLabels.Count; i++)
                _nameLabels[i].style.display = DisplayStyle.None;
        }

        private void RefreshTooltip(SpaceFlightWorld3DController ctrl, SpaceFlightPhysicsWorld pw)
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
            bool en = !LocalizationCatalog.IsPortuguese(GameSettingsManager.CurrentLanguage);
            float dist = (float)Math.Sqrt((m.Wx - _shipX) * (m.Wx - _shipX) + (m.Wz - _shipZ) * (m.Wz - _shipZ));
            float cruise = Math.Max(1f, pw.Ship.MaxNormalSpeed * Math.Max(0.15f, pw.Ship.SpeedLimiterRatio));
            // Planetas/hubs: mostra altitude acima da superficie (PlanetOrbitZoneRules.Altitude), nao distancia ao centro.
            float shownDist = (m.Kind == KindPlanet || m.Kind == KindHub) ? Math.Max(0f, PlanetDiscover.Core.Cosmos.PlanetOrbitZoneRules.Altitude(dist, m.SurfaceR)) : dist;
            string distTxt = UniverseStarMapRules.FormatDistance(shownDist, en);
            _tooltipTitle.text = string.IsNullOrEmpty(m.Chapter) ? m.Name.ToUpperInvariant() : $"{m.Name.ToUpperInvariant()} · {m.Chapter}";

            string body;
            if (m.Kind == KindBlackHole)
            {
                body = en
                    ? $"Black hole · {distTxt}\nNo-escape zone: conventional engines can't leave.\nClick: warp to the safe observation rim."
                    : $"Buraco negro · {distTxt}\nZona sem retorno: motor convencional não escapa.\nClique: dobra até a borda segura.";
            }
            else
            {
                string eta = UniverseStarMapRules.FormatEta(dist / cruise);
                string status = m.FirstBase
                    ? (en ? "Your 1st Base" : "Sua 1ª Base")
                    : (m.Conquered ? (en ? "Colony conquered" : "Colônia conquistada") : (en ? "Unexplored" : "Inexplorado"));
                string enemies = m.Enemies > 0
                    ? (en ? $"{m.Enemies} enemy ships in orbit!" : $"{m.Enemies} naves inimigas em órbita!")
                    : (en ? "Orbit clear" : "Órbita limpa");
                string lockTxt = m.Locked ? (en ? "\n[LOCKED] Clear the orbit to land" : "\n[BLOQUEADO] Limpe a órbita para pousar") : "";
                string hint = en
                    ? "Click: autopilot + land · Right-click: select (TAB warp)"
                    : "Clique: piloto automático + pouso · Botão direito: selecionar (Dobra TAB)";
                body = $"{status} · {distTxt} · ETA {eta}\n{enemies}{lockTxt}\n{hint}";
            }
            _tooltipBody.text = body;
            _tooltip.style.display = DisplayStyle.Flex;
            float tipW = IsExpanded ? 300f : 230f;
            float left = m.P.X + m.Rpx + 10f;
            if (left + tipW > _w - 4f) left = Math.Max(4f, m.P.X - m.Rpx - 10f - tipW);
            float top = Math.Max(4f, Math.Min(_h - 92f, m.P.Y - 18f));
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
                if (!_dragging && d.sqrMagnitude > 25f) _dragging = true;
                if (_dragging)
                {
                    float scale = Math.Max(1e-6f, _fitScale * _zoom);
                    _panX = _downPanX - d.x / scale;
                    _panZ = _downPanZ + d.y / scale;
                    UniverseStarMapRules.ClampPan(ref _panX, ref _panZ, _extentAll, _zoom);
                    _canvas.MarkDirtyRepaint();
                }
            }
        }

        private void OnPointerDown(PointerDownEvent evt)
        {
            UIInputBlocker.SwallowPointer();
            _pointerDown = true;
            _downButton = evt.button;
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
            _pointerDown = false;
            _dragging = false;
            evt.StopPropagation();
            if (wasDrag) return;

            Vector2 p = new Vector2(evt.localPosition.x, evt.localPosition.y);
            int idx = UniverseStarMapRules.HitTest(_hitPoints, _hitRadii, p.x, p.y, IsExpanded ? 11f : 9f);
            if (idx < 0)
            {
                if (evt.clickCount >= 2) ResetView();
                return;
            }
            var m = _markers[idx];
            if (m.Kind == KindSun) return;
            if (m.Kind == KindBlackHole)
            {
                if (evt.button == 0) OnBlackHoleActivated?.Invoke(m.Id);
                return;
            }
            if (evt.button == 1) OnBodySelected?.Invoke(m.Id);
            else if (evt.button == 0) OnBodyActivated?.Invoke(m.Id);
            _tickAccum = 1f;
        }

        private void OnWheel(WheelEvent evt)
        {
            UIInputBlocker.SwallowPointer();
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

        // ============================ DESENHO ============================

        private void Draw(MeshGenerationContext mgc)
        {
            float w = _canvas.contentRect.width, h = _canvas.contentRect.height;
            if (float.IsNaN(w) || w < 8f || h < 8f || _markers.Count == 0) return;
            var p = mgc.painter2D;
            p.lineCap = LineCap.Round;
            p.lineJoin = LineJoin.Round;
            float t = Time.unscaledTime;
            float scale = _fitScale * _zoom;
            var sunPt = UniverseStarMapRules.WorldToMap(0f, 0f, _panX, _panZ, scale, w, h);
            Vector2 sun = new Vector2(sunPt.X, sunPt.Y);

            // 1. Grade holográfica: anéis de alcance a cada 2,5 km + raios a cada 30°
            float ringStep = 2500f;
            int rings = (int)Math.Ceiling(_extentAll / ringStep);
            for (int i = 1; i <= rings; i++)
            {
                float rr = i * ringStep * scale;
                if (rr < 6f) continue;
                Circle(p, sun, rr, new Color(0.30f, 0.80f, 1.00f, i % 2 == 0 ? 0.10f : 0.055f), 1f);
            }
            float maxR = rings * ringStep * scale;
            for (int k = 0; k < 12; k++)
            {
                float a = k * Mathf.PI / 6f;
                Line(p, sun, sun + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * maxR, new Color(0.30f, 0.80f, 1.00f, 0.035f), 1f);
            }

            // 2. Varredura do radar (cunha suave girando em torno do Sol)
            float sweep = (t * 0.55f) % (Mathf.PI * 2f);
            for (int k = 0; k < 6; k++)
            {
                float a = sweep - k * 0.05f;
                Line(p, sun, sun + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * maxR, new Color(0.40f, 0.95f, 1.00f, 0.07f * (1f - k / 6f)), 2f);
            }

            // 3. Órbitas
            for (int i = 0; i < _markers.Count; i++)
            {
                var m = _markers[i];
                if (m.Kind != KindPlanet && m.Kind != KindHub) continue;
                bool isTarget = string.Equals(m.Id, _selectedId, StringComparison.OrdinalIgnoreCase);
                Color oc = isTarget ? new Color(1.00f, 0.80f, 0.26f, 0.30f) : new Color(m.Col.r, m.Col.g, m.Col.b, 0.10f);
                Circle(p, sun, m.OrbitR * scale, oc, isTarget ? 1.4f : 1f);
            }

            // 4. Sol
            {
                float sr = Math.Max(5f, _markers[0].Kind == KindSun ? _markers[0].Rpx : 6f);
                float pulse = 1f + 0.06f * Mathf.Sin(t * 2.1f);
                Disc(p, sun, sr * 3.0f * pulse, new Color(1.00f, 0.55f, 0.15f, 0.08f));
                Disc(p, sun, sr * 2.0f * pulse, new Color(1.00f, 0.62f, 0.18f, 0.16f));
                Disc(p, sun, sr * 1.3f, new Color(1.00f, 0.78f, 0.30f, 0.55f));
                Disc(p, sun, sr, new Color(1.00f, 0.95f, 0.72f, 1f));
            }

            // 5. Rota (piloto automático = pontilhado dourado animado; só selecionado = tracejado ciano)
            Vector2 shipPt = Vector2.zero;
            if (_hasShip)
            {
                var sp = UniverseStarMapRules.WorldToMap(_shipX, _shipZ, _panX, _panZ, scale, w, h);
                shipPt = new Vector2(sp.X, sp.Y);
                Marker routeTarget = FindMarker(_autopilotId) ?? FindMarker(_selectedId);
                if (routeTarget != null)
                {
                    bool ap = _autopilotId != null;
                    Vector2 tp = new Vector2(routeTarget.P.X, routeTarget.P.Y);
                    DashedLine(p, shipPt, tp, ap ? new Color(1.00f, 0.82f, 0.30f, 0.95f) : new Color(0.40f, 0.92f, 1.00f, 0.55f),
                        ap ? 2.2f : 1.3f, ap ? 3f : 7f, ap ? 6f : 6f, ap ? t * 26f : 0f);
                }
            }

            // 6. Buracos negros
            for (int i = 0; i < _markers.Count; i++)
            {
                var m = _markers[i];
                if (m.Kind != KindBlackHole) continue;
                Vector2 c = new Vector2(m.P.X, m.P.Y);
                if (!Inside(c, w, h, m.Rpx * 3f)) continue;
                float capture = m.OrbitR * scale;
                if (capture > 4f) DashedCircle(p, c, capture, new Color(1.00f, 0.25f, 0.40f, 0.35f), 1.2f, 22);
                Disc(p, c, m.Rpx * 2.4f, new Color(0.62f, 0.12f, 0.52f, 0.14f));
                float spin = t * 1.6f + i;
                Arc(p, c, m.Rpx * 1.6f, spin, spin + 4.2f, new Color(1.00f, 0.52f, 0.80f, 0.85f), 2.2f);
                Arc(p, c, m.Rpx * 1.25f, -spin * 1.3f, -spin * 1.3f + 3.6f, new Color(1.00f, 0.80f, 0.40f, 0.70f), 1.4f);
                Disc(p, c, m.Rpx, new Color(0.0f, 0.0f, 0.0f, 1f));
                Circle(p, c, m.Rpx, new Color(1.00f, 0.66f, 0.86f, 0.9f), 1f);
            }

            // 7. Planetas + hub
            for (int i = 0; i < _markers.Count; i++)
            {
                var m = _markers[i];
                if (m.Kind != KindPlanet && m.Kind != KindHub) continue;
                Vector2 c = new Vector2(m.P.X, m.P.Y);
                if (!Inside(c, w, h, m.Rpx * 4f)) continue;
                float r = m.Rpx;
                if (m.Kind == KindHub)
                {
                    Hexagon(p, c, r * 1.25f, new Color(1.00f, 0.82f, 0.30f, 0.25f), true);
                    Hexagon(p, c, r * 1.25f, Gold, false);
                    continue;
                }
                Disc(p, c, r * 2.1f, new Color(m.Col.r, m.Col.g, m.Col.b, 0.13f));
                Disc(p, c, r, new Color(m.Col.r * 0.55f, m.Col.g * 0.55f, m.Col.b * 0.55f, 1f));
                Disc(p, new Vector2(c.x - r * 0.28f, c.y - r * 0.28f), r * 0.62f, new Color(m.Col.r, m.Col.g, m.Col.b, 0.95f));
                Circle(p, c, r, new Color(m.Col.r, m.Col.g, m.Col.b, 0.9f), 1f);
                if (m.FirstBase) Circle(p, c, r + 3.2f, new Color(1.00f, 0.82f, 0.26f, 0.95f), 1.6f);
                else if (m.Conquered) Circle(p, c, r + 3.2f, new Color(0.30f, 1.00f, 0.90f, 0.90f), 1.4f);

                if (m.Enemies > 0)
                {
                    float pr = r + (m.FirstBase || m.Conquered ? 6.5f : 4.5f);
                    float pulse = 0.45f + 0.35f * Mathf.Sin(t * 4f + i);
                    Circle(p, c, pr, new Color(1.00f, 0.25f, 0.30f, pulse), 1.2f);
                    int pips = Math.Min(8, m.Enemies);
                    for (int k = 0; k < pips; k++)
                    {
                        float a = t * 0.9f + k * (Mathf.PI * 2f / pips);
                        Disc(p, c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * pr, IsExpanded ? 1.9f : 1.5f, Danger);
                    }
                }
                if (m.Locked)
                {
                    // cadeado mínimo: pequeno quadrado vermelho no canto
                    Rect(p, new Vector2(c.x + r * 0.7f, c.y - r * 1.2f - 3f), 4.5f, 4f, Danger);
                }
            }

            // 8. Naves inimigas fora de órbita (corsários do setor) — losangos vermelhos
            for (int i = 0; i < _blips.Count; i++)
            {
                if (!_blips[i].IsRoamer) continue;
                var bp = UniverseStarMapRules.WorldToMap(_blips[i].X, _blips[i].Z, _panX, _panZ, scale, w, h);
                Vector2 c = new Vector2(bp.X, bp.Y);
                if (!Inside(c, w, h, 0f)) continue;
                Diamond(p, c, _blips[i].IsBoss ? 3.6f : 2.6f, Danger);
            }

            // 9. Alvo selecionado: colchetes giratórios dourados + hover branco
            var sel = FindMarker(_selectedId);
            if (sel != null && sel.Kind != KindSun)
            {
                Vector2 c = new Vector2(sel.P.X, sel.P.Y);
                float br = sel.Rpx + 7f + 1.5f * Mathf.Sin(t * 3f);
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
                Circle(p, new Vector2(hm.P.X, hm.P.Y), hm.Rpx + 5f, new Color(1f, 1f, 1f, 0.85f), 1.2f);
            }

            // 10. Nave-Mãe: chevron com rumo + cone de visão + pulso
            if (_hasShip)
            {
                bool shipInside = Inside(shipPt, w, h, 0f);
                Vector2 drawPt = shipInside ? shipPt : ClampToEdge(shipPt, w, h, 10f);
                float hd = _shipHeading * Mathf.Deg2Rad;
                Vector2 fwd = new Vector2(Mathf.Sin(hd), -Mathf.Cos(hd));
                Vector2 rgt = new Vector2(-fwd.y, fwd.x);
                float s = IsExpanded ? 8f : 6.5f;
                if (shipInside)
                {
                    float cone = s * 5f;
                    p.fillColor = new Color(0.40f, 0.95f, 1.00f, 0.10f);
                    p.BeginPath();
                    p.MoveTo(drawPt);
                    p.LineTo(drawPt + (fwd * 1f + rgt * 0.45f).normalized * cone);
                    p.LineTo(drawPt + (fwd * 1f - rgt * 0.45f).normalized * cone);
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

            // 11. Indicadores de borda para alvo/buracos negros fora do quadro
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

            // 12. Moldura sci-fi: cantos dourados + escala
            float cl = IsExpanded ? 22f : 14f;
            Color fc = new Color(1.00f, 0.80f, 0.26f, 0.85f);
            Line(p, new Vector2(3, 3), new Vector2(3 + cl, 3), fc, 2f); Line(p, new Vector2(3, 3), new Vector2(3, 3 + cl), fc, 2f);
            Line(p, new Vector2(w - 3, 3), new Vector2(w - 3 - cl, 3), fc, 2f); Line(p, new Vector2(w - 3, 3), new Vector2(w - 3, 3 + cl), fc, 2f);
            Line(p, new Vector2(3, h - 3), new Vector2(3 + cl, h - 3), fc, 2f); Line(p, new Vector2(3, h - 3), new Vector2(3, h - 3 - cl), fc, 2f);
            Line(p, new Vector2(w - 3, h - 3), new Vector2(w - 3 - cl, h - 3), fc, 2f); Line(p, new Vector2(w - 3, h - 3), new Vector2(w - 3, h - 3 - cl), fc, 2f);

            // Barra de escala (1 km) no canto inferior esquerdo
            float kmPx = 1000f * scale;
            float barM = kmPx < 18f ? 5000f : (kmPx > 140f ? 250f : 1000f);
            float barPx = barM * scale;
            Vector2 b0 = new Vector2(10f, h - 12f);
            Line(p, b0, b0 + new Vector2(barPx, 0f), new Color(0.60f, 0.92f, 1.00f, 0.8f), 1.4f);
            Line(p, b0 + new Vector2(0f, -3f), b0 + new Vector2(0f, 3f), new Color(0.60f, 0.92f, 1.00f, 0.8f), 1.4f);
            Line(p, b0 + new Vector2(barPx, -3f), b0 + new Vector2(barPx, 3f), new Color(0.60f, 0.92f, 1.00f, 0.8f), 1.4f);
        }

        private Marker FindMarker(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            for (int i = 0; i < _markers.Count; i++)
                if (string.Equals(_markers[i].Id, id, StringComparison.OrdinalIgnoreCase)) return _markers[i];
            return null;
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

        private static void Arc(Painter2D p, Vector2 c, float r, float a0Rad, float a1Rad, Color col, float width)
        {
            p.strokeColor = col;
            p.lineWidth = width;
            p.BeginPath();
            p.Arc(c, r, Angle.Radians(a0Rad), Angle.Radians(a1Rad));
            p.Stroke();
        }

        private static void DashedCircle(Painter2D p, Vector2 c, float r, Color col, float width, int segments)
        {
            float step = Mathf.PI * 2f / segments;
            for (int i = 0; i < segments; i++)
                Arc(p, c, r, i * step, i * step + step * 0.55f, col, width);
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
}
