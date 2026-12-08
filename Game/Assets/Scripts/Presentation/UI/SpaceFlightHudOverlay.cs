using System;
using System.Collections.Generic;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Cosmos;
using UnityEngine;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Cockpit HUD Aeroespacial Cósmico Neon para o Mapa Espacial 3D (`GameModeState.SpaceFlight3D`):
    /// - Telemetria Física em tempo real (Velocidade m/s, Força G, Gravidade m/s², V_orbital, V_escape, Boost, Assistido/Newtoniano Puro)
    /// - Radar dos 11 Planetas com distância ao vivo, status de conquista e botão Dobra Quântica [TAB]
    /// - Prompt dinâmico ao entrar em órbita planetária ([F] Descer/Conquistar · [O] Sincronizar Órbita)
    /// - Botão de retorno imediato para o interior da Nave-Mãe ([ESC]).
    /// </summary>
    public sealed class SpaceFlightHudOverlay : MonoBehaviour
    {
        private UIDocument _document;
        private VisualElement _root;
        private VisualElement _container;

        // Telemetria (Bottom-Left)
        private Label _speedLabel;
        private Label _gForceLabel;
        private Label _gravityLabel;
        private Label _dominantBodyLabel;
        private Label _orbitalSpeedLabel;
        private VisualElement _boostFill;
        private Button _flightAssistBtn;
        private Button _orbitMatchBtn;

        // Alerta & Prompt de Órbita (Bottom-Center)
        private Label _warningPill;
        private VisualElement _dockCard;
        private Label _dockTitle;
        private Label _dockSub;
        private Button _dockLandBtn;

        // Radar de Destinos (Right)
        private ScrollView _radarList;
        private Button _warpBtn;
        private readonly Dictionary<string, (Button RowBtn, Label DistLbl)> _radarRows =
            new Dictionary<string, (Button, Label)>();

        private GameSession _session;
        private SpaceFlightWorld3DController _flightCtrl;
        private Action _onReturnToMotherShip;
        private bool _isBuilt;
        private bool _isVisible;
        private float _radarRefreshAccum;

        public void Initialize(
            GameSession session,
            SpaceFlightWorld3DController flightCtrl,
            Action onReturnToMotherShip)
        {
            _session = session;
            _flightCtrl = flightCtrl;
            _onReturnToMotherShip = onReturnToMotherShip;
            EnsureBuilt();
            RebuildRadarList();
            SetVisible(false);
        }

        public void SetVisible(bool visible)
        {
            _isVisible = visible;
            EnsureBuilt();
            if (_container != null)
                _container.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
            if (visible)
            {
                RebuildRadarList();
                RefreshNow();
            }
        }

        public void RefreshNow()
        {
            if (!_isBuilt || !_isVisible || _flightCtrl?.PhysicsWorld == null) return;

            var pw = _flightCtrl.PhysicsWorld;
            var tel = pw.Telemetry;

            _speedLabel.text = $"{tel.SpeedMetersPerSec:0.0} m/s";
            _gForceLabel.text = $"FORÇA G: {tel.GForce:0.00} G";
            _gravityLabel.text = $"GRAVIDADE: {tel.GravityPullMetersPerSec2:0.00} m/s²";
            _dominantBodyLabel.text = $"CORPO DOMINANTE: {tel.DominantBodyName} ({tel.DistanceToDominantBody:0} m · Δv {tel.RelativeSpeedToDominantBody:0.0} m/s)";
            _orbitalSpeedLabel.text = $"V. ORBITAL: {tel.CircularOrbitalVelocity:0.0} m/s  |  ESCAPE: {tel.EscapeVelocity:0.0} m/s";

            _boostFill.style.width = Length.Percent(Mathf.Clamp01(tel.BoostEnergy01) * 100f);
            _boostFill.style.backgroundColor = tel.WarpActive
                ? new Color(1.00f, 0.80f, 0.24f)
                : new Color(0.18f, 0.90f, 1.00f);

            _flightAssistBtn.text = tel.FlightAssistOn
                ? "[Z] VOO ASSISTIDO (RCS)"
                : "[Z] NEWTONIANO PURO (0 ATRITO)";
            _flightAssistBtn.style.backgroundColor = tel.FlightAssistOn
                ? new Color(0.10f, 0.34f, 0.52f, 0.94f)
                : new Color(0.56f, 0.26f, 0.12f, 0.96f);

            _orbitMatchBtn.text = tel.OrbitMatchActive
                ? "[O] ÓRBITA SINCRONIZADA ✓"
                : "[O] SINCRONIZAR ÓRBITA";
            _orbitMatchBtn.style.backgroundColor = tel.OrbitMatchActive
                ? new Color(0.14f, 0.52f, 0.36f, 0.96f)
                : new Color(0.14f, 0.24f, 0.42f, 0.92f);

            _warpBtn.text = tel.WarpActive
                ? $"[TAB] CANCELAR DOBRA ({tel.DistanceToTargetPlanet:0} m)"
                : $"[TAB] DOBRA -> {tel.TargetPlanetName.ToUpperInvariant()}";
            _warpBtn.style.backgroundColor = tel.WarpActive
                ? new Color(0.62f, 0.22f, 0.22f, 0.96f)
                : new Color(0.74f, 0.52f, 0.10f, 0.96f);

            // Alerta de calor / atmosfera
            if (tel.IsInSolarHeatZone)
            {
                _warningPill.style.display = DisplayStyle.Flex;
                _warningPill.text = "ALERTA TÉRMICO: CORONA SOLAR — ESCUDO REPULSOR ATIVO!";
                _warningPill.style.color = new Color(1.00f, 0.42f, 0.26f);
            }
            else if (tel.IsInAtmosphereWarning)
            {
                _warningPill.style.display = DisplayStyle.Flex;
                _warningPill.text = $"LIMITE ATMOSFÉRICO DE {tel.DominantBodyName.ToUpperInvariant()} — REPULSOR ATIVO";
                _warningPill.style.color = new Color(1.00f, 0.82f, 0.32f);
            }
            else
            {
                _warningPill.style.display = DisplayStyle.None;
            }

            // Prompt de entrada no planeta ao se aproximar ([F] Entrar)
            bool canDock = !_flightCtrl.IsInsideMockPlanet && tel.IsInDockingOrbit && !string.IsNullOrEmpty(tel.DominantBodyId) &&
                           !string.Equals(tel.DominantBodyId, SpaceFlightPhysicsWorld.CentralSunId, StringComparison.OrdinalIgnoreCase);
            _dockCard.style.display = canDock ? DisplayStyle.Flex : DisplayStyle.None;
            if (canDock)
            {
                bool conquered = _flightCtrl.IsPlanetColonized(tel.DominantBodyId);
                int guards = _flightCtrl.CountAliveEnemiesNearPlanet(tel.DominantBodyId);
                _dockTitle.text = $"ÓRBITA DE {tel.DominantBodyName.ToUpperInvariant()}";
                _dockSub.text = conquered
                    ? $"Colônia ativa · Distância: {tel.DistanceToDominantBody:0} m"
                    : (guards > 0
                        ? $"Guardiãs inimigas na órbita: {guards} · Distância: {tel.DistanceToDominantBody:0} m"
                        : $"Órbita livre · Distância: {tel.DistanceToDominantBody:0} m");
                _dockLandBtn.text = $"[F] ENTRAR EM {tel.DominantBodyName.ToUpperInvariant()}";
            }

            // Atualiza distâncias no radar (~5x/s para zero GC desnecessário)
            _radarRefreshAccum += Time.unscaledDeltaTime;
            if (_radarRefreshAccum >= 0.18f)
            {
                _radarRefreshAccum = 0f;
                UpdateRadarDistances();
            }
        }

        private void Update()
        {
            if (_isBuilt && _isVisible)
                RefreshNow();
        }

        private void RebuildRadarList()
        {
            if (_radarList == null || _flightCtrl?.PhysicsWorld == null) return;
            _radarList.Clear();
            _radarRows.Clear();

            var pw = _flightCtrl.PhysicsWorld;
            var conquest = _session?.PlanetConquest;
            bool hasFirst = conquest != null && conquest.HasFirstBase;

            for (int i = 0; i < pw.Bodies.Count; i++)
            {
                var b = pw.Bodies[i];
                if (b == null || b.IsStar) continue;

                string bodyId = b.BodyId;
                var rec = conquest != null ? conquest.GetRecord(bodyId) : null;
                bool isFirst = !hasFirst && string.Equals(bodyId, PlanetConquestManager.RecommendedFirstBasePlanetId, StringComparison.OrdinalIgnoreCase);
                bool isConq = rec != null && rec.IsConquered;

                var rowBtn = new Button();
                rowBtn.style.flexDirection = FlexDirection.Row;
                rowBtn.style.justifyContent = Justify.SpaceBetween;
                rowBtn.style.alignItems = Align.Center;
                rowBtn.style.height = 36;
                rowBtn.style.marginBottom = 4;
                rowBtn.style.paddingLeft = 10;
                rowBtn.style.paddingRight = 10;
                rowBtn.style.borderTopLeftRadius = 6;
                rowBtn.style.borderTopRightRadius = 6;
                rowBtn.style.borderBottomLeftRadius = 6;
                rowBtn.style.borderBottomRightRadius = 6;
                rowBtn.style.backgroundColor = isFirst
                    ? new Color(0.28f, 0.20f, 0.05f, 0.92f)
                    : isConq
                        ? new Color(0.08f, 0.24f, 0.28f, 0.92f)
                        : new Color(0.06f, 0.10f, 0.18f, 0.88f);

                string tag = isFirst ? "★ 1ª BASE " : (isConq ? "[BASE] " : "");
                var nameLbl = new Label($"{tag}{b.Name}");
                nameLbl.pickingMode = PickingMode.Ignore;
                nameLbl.style.fontSize = 12;
                nameLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
                nameLbl.style.color = isFirst
                    ? new Color(1.00f, 0.88f, 0.42f)
                    : (isConq ? new Color(0.45f, 0.96f, 0.90f) : Color.white);
                rowBtn.Add(nameLbl);

                var distLbl = new Label("0 m");
                distLbl.pickingMode = PickingMode.Ignore;
                distLbl.style.fontSize = 11;
                distLbl.style.color = new Color(0.72f, 0.86f, 0.98f);
                rowBtn.Add(distLbl);

                rowBtn.clicked += () =>
                {
                    pw.SelectTargetBody(bodyId);
                    UpdateRadarDistances();
                    RefreshNow();
                };

                _radarList.Add(rowBtn);
                _radarRows[bodyId] = (rowBtn, distLbl);
            }

            UpdateRadarDistances();
        }

        private void UpdateRadarDistances()
        {
            if (_flightCtrl?.PhysicsWorld == null) return;
            var pw = _flightCtrl.PhysicsWorld;
            string selId = pw.SelectedTargetBodyId;

            for (int i = 0; i < pw.Bodies.Count; i++)
            {
                var b = pw.Bodies[i];
                if (b == null || b.IsStar) continue;
                if (!_radarRows.TryGetValue(b.BodyId, out var entry)) continue;

                float d = CosmicVec3.Distance(pw.Ship.Position, b.Position);
                entry.DistLbl.text = $"{d:0} m";

                bool selected = string.Equals(b.BodyId, selId, StringComparison.OrdinalIgnoreCase);
                Color borderCol = selected ? new Color(1.00f, 0.82f, 0.26f, 0.96f) : new Color(0.24f, 0.56f, 0.80f, 0.35f);
                float bw = selected ? 1.8f : 1.0f;
                entry.RowBtn.style.borderTopWidth = bw;
                entry.RowBtn.style.borderBottomWidth = bw;
                entry.RowBtn.style.borderLeftWidth = bw;
                entry.RowBtn.style.borderRightWidth = bw;
                entry.RowBtn.style.borderTopColor = borderCol;
                entry.RowBtn.style.borderBottomColor = borderCol;
                entry.RowBtn.style.borderLeftColor = borderCol;
                entry.RowBtn.style.borderRightColor = borderCol;
            }
        }

        private void EnsureBuilt()
        {
            if (_isBuilt) return;
            _isBuilt = true;

            // Cria GameObject filho dedicado para o UIDocument (nunca compartilhar o UIDocument do GameBootstrapController!)
            var docChild = transform.Find("SpaceFlightHud_UIDoc");
            GameObject docGo;
            if (docChild != null)
            {
                docGo = docChild.gameObject;
            }
            else
            {
                docGo = new GameObject("SpaceFlightHud_UIDoc");
                docGo.transform.SetParent(transform, false);
            }
            _document = docGo.GetComponent<UIDocument>() ?? docGo.AddComponent<UIDocument>();
            var sharedPs = Resources.Load<PanelSettings>("UI/RuntimePanelSettings");
            if (_document.panelSettings == null)
            {
                var ps = sharedPs != null ? Instantiate(sharedPs) : ScriptableObject.CreateInstance<PanelSettings>();
                ps.scaleMode = PanelScaleMode.ScaleWithScreenSize;
                ps.referenceResolution = new Vector2Int(1920, 1080);
                ps.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
                ps.match = 0.5f;
                ps.sortingOrder = 254;
                _document.panelSettings = ps;
            }
            else
            {
                _document.panelSettings.sortingOrder = 254;
            }

            _root = _document.rootVisualElement;
            _root.Clear();
            _root.pickingMode = PickingMode.Ignore;
            _root.style.position = Position.Absolute;
            _root.style.left = 0;
            _root.style.right = 0;
            _root.style.top = 0;
            _root.style.bottom = 0;

            _container = new VisualElement();
            _container.name = "space_flight_hud_root";
            _container.pickingMode = PickingMode.Ignore;
            _container.style.position = Position.Absolute;
            _container.style.left = 0;
            _container.style.right = 0;
            _container.style.top = 0;
            _container.style.bottom = 0;
            _container.style.display = DisplayStyle.None;
            _root.Add(_container);

            // --- TOP-LEFT: GUIA DE CONTROLES FÍSICOS 6-DOF ---
            var controlsCard = CreateGlassPanel();
            controlsCard.pickingMode = PickingMode.Ignore;
            controlsCard.style.position = Position.Absolute;
            controlsCard.style.top = 18;
            controlsCard.style.left = 20;
            controlsCard.style.paddingLeft = 14;
            controlsCard.style.paddingRight = 14;
            controlsCard.style.paddingTop = 10;
            controlsCard.style.paddingBottom = 10;
            _container.Add(controlsCard);

            var ctrlTitle = new Label("NAVEGAÇÃO ESPACIAL 3D · FÍSICA 6-DOF");
            ctrlTitle.pickingMode = PickingMode.Ignore;
            ctrlTitle.style.fontSize = 12;
            ctrlTitle.style.unityFontStyleAndWeight = FontStyle.Bold;
            ctrlTitle.style.color = new Color(0.32f, 0.92f, 1.00f);
            controlsCard.Add(ctrlTitle);

            var ctrlText = new Label(
                "WASD: Propulsão / Strafe  ·  Espaço/Ctrl: Subir/Descer  ·  Q/E: Roll\n" +
                "Botão Direito + Mouse (ou Setas): Mirar  ·  Shift: Pós-Combustão  ·  X: Freio\n" +
                "Z: Assistido / Newtoniano Puro  ·  O: Sincronizar Órbita  ·  TAB: Dobra  ·  F: Pousar");
            ctrlText.pickingMode = PickingMode.Ignore;
            ctrlText.style.fontSize = 11;
            ctrlText.style.marginTop = 4;
            ctrlText.style.color = new Color(0.84f, 0.92f, 0.98f);
            controlsCard.Add(ctrlText);

            // --- TOP-RIGHT: RETORNO À NAVE-MÃE ---
            var returnBtn = CreateHudButton("[ESC] INTERIOR DA NAVE-MÃE", new Color(0.14f, 0.24f, 0.42f, 0.95f));
            returnBtn.style.position = Position.Absolute;
            returnBtn.style.top = 18;
            returnBtn.style.right = 20;
            returnBtn.style.height = 36;
            returnBtn.clicked += () => _onReturnToMotherShip?.Invoke();
            _container.Add(returnBtn);

            // --- BOTTOM-LEFT: INSTRUMENTOS DE FÍSICA ---
            var telCard = CreateGlassPanel();
            telCard.style.position = Position.Absolute;
            telCard.style.bottom = 22;
            telCard.style.left = 20;
            telCard.style.width = 430;
            telCard.style.paddingLeft = 16;
            telCard.style.paddingRight = 16;
            telCard.style.paddingTop = 12;
            telCard.style.paddingBottom = 12;
            _container.Add(telCard);

            var topMetrics = new VisualElement();
            topMetrics.pickingMode = PickingMode.Ignore;
            topMetrics.style.flexDirection = FlexDirection.Row;
            topMetrics.style.justifyContent = Justify.SpaceBetween;
            topMetrics.style.alignItems = Align.FlexEnd;
            telCard.Add(topMetrics);

            _speedLabel = new Label("0.0 m/s");
            _speedLabel.pickingMode = PickingMode.Ignore;
            _speedLabel.style.fontSize = 26;
            _speedLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            _speedLabel.style.color = Color.white;
            topMetrics.Add(_speedLabel);

            var rightMetrics = new VisualElement();
            rightMetrics.pickingMode = PickingMode.Ignore;
            rightMetrics.style.alignItems = Align.FlexEnd;
            topMetrics.Add(rightMetrics);

            _gForceLabel = new Label("FORÇA G: 0.00 G");
            _gForceLabel.pickingMode = PickingMode.Ignore;
            _gForceLabel.style.fontSize = 12;
            _gForceLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            _gForceLabel.style.color = new Color(1.00f, 0.84f, 0.34f);
            rightMetrics.Add(_gForceLabel);

            _gravityLabel = new Label("GRAVIDADE: 0.00 m/s²");
            _gravityLabel.pickingMode = PickingMode.Ignore;
            _gravityLabel.style.fontSize = 11;
            _gravityLabel.style.color = new Color(0.56f, 0.90f, 1.00f);
            rightMetrics.Add(_gravityLabel);

            // Barra de energia de pós-combustão
            var boostBg = new VisualElement();
            boostBg.pickingMode = PickingMode.Ignore;
            boostBg.style.height = 8;
            boostBg.style.marginTop = 8;
            boostBg.style.backgroundColor = new Color(0.08f, 0.12f, 0.22f, 0.95f);
            boostBg.style.borderTopLeftRadius = 4;
            boostBg.style.borderTopRightRadius = 4;
            boostBg.style.borderBottomLeftRadius = 4;
            boostBg.style.borderBottomRightRadius = 4;
            telCard.Add(boostBg);

            _boostFill = new VisualElement();
            _boostFill.pickingMode = PickingMode.Ignore;
            _boostFill.style.height = 8;
            _boostFill.style.width = Length.Percent(100);
            _boostFill.style.backgroundColor = new Color(0.18f, 0.90f, 1.00f);
            _boostFill.style.borderTopLeftRadius = 4;
            _boostFill.style.borderTopRightRadius = 4;
            _boostFill.style.borderBottomLeftRadius = 4;
            _boostFill.style.borderBottomRightRadius = 4;
            boostBg.Add(_boostFill);

            _dominantBodyLabel = new Label("CORPO DOMINANTE: —");
            _dominantBodyLabel.pickingMode = PickingMode.Ignore;
            _dominantBodyLabel.style.fontSize = 12;
            _dominantBodyLabel.style.marginTop = 8;
            _dominantBodyLabel.style.color = new Color(0.88f, 0.94f, 1.00f);
            telCard.Add(_dominantBodyLabel);

            _orbitalSpeedLabel = new Label("V. ORBITAL: 0.0 m/s  |  ESCAPE: 0.0 m/s");
            _orbitalSpeedLabel.pickingMode = PickingMode.Ignore;
            _orbitalSpeedLabel.style.fontSize = 11;
            _orbitalSpeedLabel.style.marginTop = 2;
            _orbitalSpeedLabel.style.color = new Color(0.64f, 0.80f, 0.94f);
            telCard.Add(_orbitalSpeedLabel);

            var modeBtnRow = new VisualElement();
            modeBtnRow.style.flexDirection = FlexDirection.Row;
            modeBtnRow.style.marginTop = 10;
            telCard.Add(modeBtnRow);

            _flightAssistBtn = CreateHudButton("[Z] VOO ASSISTIDO (RCS)", new Color(0.10f, 0.34f, 0.52f, 0.94f));
            _flightAssistBtn.style.flexGrow = 1;
            _flightAssistBtn.style.marginRight = 6;
            _flightAssistBtn.clicked += () =>
            {
                _flightCtrl?.PhysicsWorld?.ToggleFlightAssist();
                RefreshNow();
            };
            modeBtnRow.Add(_flightAssistBtn);

            _orbitMatchBtn = CreateHudButton("[O] SINCRONIZAR ÓRBITA", new Color(0.14f, 0.24f, 0.42f, 0.92f));
            _orbitMatchBtn.style.flexGrow = 1;
            _orbitMatchBtn.clicked += () =>
            {
                if (_flightCtrl?.PhysicsWorld != null)
                {
                    _flightCtrl.PhysicsWorld.ToggleOrbitMatch(out _);
                    RefreshNow();
                }
            };
            modeBtnRow.Add(_orbitMatchBtn);

            // --- RIGHT: RADAR PLANETÁRIO + DOBRA QUÂNTICA ---
            var radarCard = CreateGlassPanel();
            radarCard.style.position = Position.Absolute;
            radarCard.style.top = 66;
            radarCard.style.right = 20;
            radarCard.style.width = 330;
            radarCard.style.height = 460;
            radarCard.style.paddingLeft = 12;
            radarCard.style.paddingRight = 12;
            radarCard.style.paddingTop = 10;
            radarCard.style.paddingBottom = 10;
            _container.Add(radarCard);

            var radarTitle = new Label("RADAR ESTELAR (11 PLANETAS)");
            radarTitle.pickingMode = PickingMode.Ignore;
            radarTitle.style.fontSize = 12;
            radarTitle.style.unityFontStyleAndWeight = FontStyle.Bold;
            radarTitle.style.color = new Color(0.32f, 0.92f, 1.00f);
            radarTitle.style.marginBottom = 6;
            radarCard.Add(radarTitle);

            _radarList = new ScrollView(ScrollViewMode.Vertical);
            _radarList.style.flexGrow = 1;
            radarCard.Add(_radarList);

            _warpBtn = CreateHudButton("[TAB] DOBRA QUÂNTICA", new Color(0.74f, 0.52f, 0.10f, 0.96f));
            _warpBtn.style.height = 36;
            _warpBtn.style.marginTop = 8;
            _warpBtn.clicked += () =>
            {
                if (_flightCtrl?.PhysicsWorld == null) return;
                if (_flightCtrl.PhysicsWorld.Ship.WarpActive)
                    _flightCtrl.PhysicsWorld.DisengageWarp();
                else
                    _flightCtrl.PhysicsWorld.TryEngageWarpToTarget(out _);
                RefreshNow();
            };
            radarCard.Add(_warpBtn);

            // --- BOTTOM-CENTER: ALERTA & PROMPT DE ÓRBITA ---
            var centerWrap = new VisualElement();
            centerWrap.pickingMode = PickingMode.Ignore;
            centerWrap.style.position = Position.Absolute;
            centerWrap.style.bottom = 26;
            centerWrap.style.left = 0;
            centerWrap.style.right = 0;
            centerWrap.style.alignItems = Align.Center;
            _container.Add(centerWrap);

            _warningPill = new Label();
            _warningPill.pickingMode = PickingMode.Ignore;
            _warningPill.style.fontSize = 13;
            _warningPill.style.unityFontStyleAndWeight = FontStyle.Bold;
            _warningPill.style.backgroundColor = new Color(0.22f, 0.05f, 0.06f, 0.92f);
            _warningPill.style.paddingLeft = 16;
            _warningPill.style.paddingRight = 16;
            _warningPill.style.paddingTop = 6;
            _warningPill.style.paddingBottom = 6;
            _warningPill.style.marginBottom = 8;
            _warningPill.style.borderTopLeftRadius = 8;
            _warningPill.style.borderTopRightRadius = 8;
            _warningPill.style.borderBottomLeftRadius = 8;
            _warningPill.style.borderBottomRightRadius = 8;
            _warningPill.style.display = DisplayStyle.None;
            centerWrap.Add(_warningPill);

            _dockCard = CreateGlassPanel();
            _dockCard.style.minWidth = 380;
            _dockCard.style.paddingLeft = 20;
            _dockCard.style.paddingRight = 20;
            _dockCard.style.paddingTop = 12;
            _dockCard.style.paddingBottom = 12;
            _dockCard.style.alignItems = Align.Center;
            Color gold = new Color(1.00f, 0.80f, 0.26f, 0.96f);
            _dockCard.style.borderTopColor = gold;
            _dockCard.style.borderBottomColor = gold;
            _dockCard.style.borderLeftColor = gold;
            _dockCard.style.borderRightColor = gold;
            _dockCard.style.display = DisplayStyle.None;
            centerWrap.Add(_dockCard);

            _dockTitle = new Label("ÓRBITA PLANETÁRIA");
            _dockTitle.pickingMode = PickingMode.Ignore;
            _dockTitle.style.fontSize = 15;
            _dockTitle.style.unityFontStyleAndWeight = FontStyle.Bold;
            _dockTitle.style.color = new Color(1.00f, 0.88f, 0.42f);
            _dockCard.Add(_dockTitle);

            _dockSub = new Label();
            _dockSub.pickingMode = PickingMode.Ignore;
            _dockSub.style.fontSize = 12;
            _dockSub.style.marginTop = 2;
            _dockSub.style.color = new Color(0.82f, 0.94f, 1.00f);
            _dockCard.Add(_dockSub);

            _dockLandBtn = CreateHudButton("[F] INICIAR CONQUISTA / POUSO", new Color(0.76f, 0.54f, 0.10f, 0.96f));
            _dockLandBtn.style.height = 34;
            _dockLandBtn.style.marginTop = 8;
            _dockLandBtn.clicked += () => _flightCtrl?.TryRequestDockOrConquer();
            _dockCard.Add(_dockLandBtn);
        }

        private static VisualElement CreateGlassPanel()
        {
            var el = new VisualElement();
            el.style.backgroundColor = new Color(0.03f, 0.06f, 0.13f, 0.88f);
            el.style.borderTopWidth = 1.5f;
            el.style.borderBottomWidth = 1.5f;
            el.style.borderLeftWidth = 1.5f;
            el.style.borderRightWidth = 1.5f;
            Color rim = new Color(0.24f, 0.76f, 0.96f, 0.78f);
            el.style.borderTopColor = rim;
            el.style.borderBottomColor = rim;
            el.style.borderLeftColor = rim;
            el.style.borderRightColor = rim;
            el.style.borderTopLeftRadius = 10;
            el.style.borderTopRightRadius = 10;
            el.style.borderBottomLeftRadius = 10;
            el.style.borderBottomRightRadius = 10;
            return el;
        }

        private static Button CreateHudButton(string text, Color bg)
        {
            var btn = new Button { text = text };
            btn.style.height = 30;
            btn.style.paddingLeft = 12;
            btn.style.paddingRight = 12;
            btn.style.fontSize = 11;
            btn.style.unityFontStyleAndWeight = FontStyle.Bold;
            btn.style.color = Color.white;
            btn.style.backgroundColor = bg;
            btn.style.borderTopLeftRadius = 6;
            btn.style.borderTopRightRadius = 6;
            btn.style.borderBottomLeftRadius = 6;
            btn.style.borderBottomRightRadius = 6;
            btn.style.borderTopWidth = 1f;
            btn.style.borderBottomWidth = 1f;
            btn.style.borderLeftWidth = 1f;
            btn.style.borderRightWidth = 1f;
            Color bCol = new Color(0.42f, 0.86f, 1.00f, 0.72f);
            btn.style.borderTopColor = bCol;
            btn.style.borderBottomColor = bCol;
            btn.style.borderLeftColor = bCol;
            btn.style.borderRightColor = bCol;
            return btn;
        }
    }
}
