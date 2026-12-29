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
    /// Atlas Estelar AAA (lista de destinos + painel do planeta selecionado + busca/filtros) do HUD do Voo Espacial 3D.
    /// Lista em 3 seções: PLANETAS DA HISTÓRIA (Cap. I, II, III… Endgame), PLANETAS DE EXPLORAÇÃO e PLANETAS SECRETOS
    /// (não descobertos aparecem como "??? — Planeta Secreto", sem nome, posição ou detalhes).
    /// </summary>
    public sealed partial class SpaceFlightHudOverlay
    {
        private sealed class AtlasListRow
        {
            public VisualElement Element;
            public bool IsHeader;
            public StarMapSection Section;
            public string Name, Sub, Chapter;
            public bool IsBase;
            public bool IsCentralBase;
            public bool Searchable;
        }

        private readonly Dictionary<string, Label> _radarEnemyLbls = new Dictionary<string, Label>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, Label> _radarEtaLbls = new Dictionary<string, Label>(StringComparer.OrdinalIgnoreCase);
        private readonly List<AtlasListRow> _atlasRows = new List<AtlasListRow>(48);
        private readonly List<Button> _atlasChips = new List<Button>(4);
        private StarMapFilter _atlasFilter = StarMapFilter.All;
        private string _atlasSearch = "";
        private TextField _atlasSearchField;
        private Button _atlasScaleBtn;
        private VisualElement _atlasDetails;
        private VisualElement _atlasDetailsImg;
        private Label _atlasDetailsBadge;
        private Label _atlasDetailsName;
        private Label _atlasDetailsSub;
        private Label _atlasDetailsEmpty;
        private VisualElement _atlasDetailsBody;
        private readonly List<(VisualElement Row, Label Key, Label Val)> _atlasDetailRows = new List<(VisualElement, Label, Label)>(6);
        private Button _atlasTravelBtn;
        private string _atlasDetailsId;
        private float _atlasDetailsTick;

        private static readonly Color AtlasGold = new Color(1.00f, 0.80f, 0.30f, 1f);
        private static readonly Color AtlasViolet = new Color(0.74f, 0.50f, 1.00f, 1f);
        private static readonly Color AtlasCyan = new Color(0.36f, 0.86f, 1.00f, 1f);

        private static bool AtlasEnglish => !LocalizationCatalog.IsPortuguese(GameSettingsManager.CurrentLanguage);

        /// <summary>Nome de exibição do Atlas (ex.: planet_oceania -> "Vael-Mora" + "CAP. II").</summary>
        private static string AtlasDisplayName(CelestialBodyPhysicsState body, bool en, out string chapter)
        {
            chapter = "";
            if (body == null) return "";
            if (body.IsStar) return UniverseStarMapRules.SplitChapterLabel(body.Name, out chapter);
            var e = StarMapAtlasRules.Describe(body.BodyId, body.Name, en);
            chapter = e.ChapterLabel;
            return e.DisplayName;
        }

        // ============================ LISTA DE DESTINOS ============================

        private void RebuildRadarList()
        {
            if (_radarList == null || _flightCtrl?.PhysicsWorld == null) return;
            _radarList.Clear();
            _radarRows.Clear();
            _blackHoleRadarRows.Clear();
            _radarEnemyLbls.Clear();
            _radarEtaLbls.Clear();
            _atlasRows.Clear();

            bool en = AtlasEnglish;
            var pw = _flightCtrl.PhysicsWorld;
            var conquest = _session?.PlanetConquest;
            bool hasFirst = conquest != null && conquest.HasFirstBase;
            int planetCount = 0;

            var journey = _session?.Journey;
            bool devRadarAll = DevModeController.IsDevModeEnabled;

            // 0. Base Central Móvel (Nave-Mãe Planetária) + Hubs Orbitais filtrados pela descoberta progressiva do Radar!
            var visibleHubs = new List<CelestialBodyPhysicsState>();
            if (pw.OrbitalHubs != null)
            {
                for (int hi = 0; hi < pw.OrbitalHubs.Count; hi++)
                {
                    var h = pw.OrbitalHubs[hi];
                    if (h == null) continue;
                    if (journey == null || journey.IsBodyDiscoveredOnRadar(h.BodyId, isConquered: false, devOverride: devRadarAll))
                        visibleHubs.Add(h);
                }
            }
            if (visibleHubs.Count > 0)
            {
                var hubHdr = BuildAtlasSectionHeader(
                    en ? "CENTRAL BASE & ORBITAL HUBS" : "BASE CENTRAL & HUBS ORBITAIS",
                    visibleHubs.Count.ToString(),
                    new Color(0.24f, 0.96f, 0.88f));
                _radarList.Add(hubHdr);
                _atlasRows.Add(new AtlasListRow { Element = hubHdr, IsHeader = true, Section = StarMapSection.Exploration });

                // Garante a Nave-Mãe Planetária sempre em 1º lugar
                var sortedHubs = visibleHubs;
                sortedHubs.Sort((a, b) =>
                {
                    bool aBase = a != null && string.Equals(a.BodyId, SpaceFlightPhysicsWorld.PlanetaryMothershipHubId, StringComparison.OrdinalIgnoreCase);
                    bool bBase = b != null && string.Equals(b.BodyId, SpaceFlightPhysicsWorld.PlanetaryMothershipHubId, StringComparison.OrdinalIgnoreCase);
                    if (aBase != bBase) return aBase ? -1 : 1;
                    return string.CompareOrdinal(a?.BodyId, b?.BodyId);
                });

                for (int hi = 0; hi < sortedHubs.Count; hi++)
                {
                    var hub = sortedHubs[hi];
                    if (hub == null) continue;
                    string hubId = hub.BodyId;
                    bool isCentralBase = string.Equals(hubId, SpaceFlightPhysicsWorld.PlanetaryMothershipHubId, StringComparison.OrdinalIgnoreCase);
                    bool isConfedPlanet = StarMapAtlasRules.IsConfederatedCapitalPlanet(hubId);
                    Color accent = isCentralBase ? new Color(0.24f, 0.96f, 0.88f) : AtlasGold;
                    Color rowBg = isCentralBase ? new Color(0.04f, 0.22f, 0.24f, 0.96f) : new Color(0.18f, 0.14f, 0.04f, 0.96f);
                    var rowBtn = AtlasRowButton(rowBg, new Color(accent.r, accent.g, accent.b, 0.72f));
                    rowBtn.name = "SpaceRadarHub_" + hubId;

                    string badgeLabel = isCentralBase ? "BASE" : (isConfedPlanet ? "CAPITAL" : "HUB");
                    rowBtn.Add(AtlasBadge(badgeLabel, accent, isConfedPlanet ? 54 : 48));
                    string facIconPath = isCentralBase
                        ? "Textures/UI/SpaceCombat/Icons/icon_faction_anu"
                        : "Textures/UI/SpaceCombat/Icons/icon_faction_confederated";
                    var facIcon = CosmicUi.CreateInlineImageIcon(facIconPath, 14f, "atlas_hub_fac_icon");
                    if (facIcon != null) { facIcon.style.marginRight = 4; rowBtn.Add(facIcon); }

                    var thumb = new VisualElement();
                    thumb.pickingMode = PickingMode.Ignore;
                    thumb.style.width = 22; thumb.style.height = 22; thumb.style.flexShrink = 0; thumb.style.marginRight = 7;
                    SetRadius(thumb, 11);
                    SetBorder(thumb, 1.4f, accent);
                    thumb.style.overflow = Overflow.Hidden;
                    int hubPlanetIdx = (Mathf.Abs(hi) % 6) + 1;
                    Texture2D hubPortrait = isCentralBase
                        ? LoadSpaceArt("Textures/UI/Ships/ship_anu_ark_planetary")
                        : (isConfedPlanet
                            ? (SpaceUniverseStarMapView.LoadConfederatedPlanetTexture() ?? LoadSpaceArt($"Textures/UI/SpaceCombat/hud_cosmic_planet_{hubPlanetIdx}"))
                            : LoadSpaceArt($"Textures/UI/SpaceCombat/hud_cosmic_planet_{hubPlanetIdx}"));
                    if (hubPortrait != null)
                    {
                        thumb.style.backgroundImage = new StyleBackground(hubPortrait);
                        thumb.style.backgroundSize = new StyleBackgroundSize(new BackgroundSize(BackgroundSizeType.Cover));
                    }
                    else thumb.style.backgroundColor = new Color(accent.r * 0.35f, accent.g * 0.35f, accent.b * 0.35f, 1f);
                    rowBtn.Add(thumb);

                    string hubTitle = isCentralBase
                        ? (en ? "Planetary Mothership" : "Nave-Mãe Planetária")
                        : (isConfedPlanet
                            ? (en ? AureaNexoWorldData.ConfederatedPlanetNameEn : AureaNexoWorldData.ConfederatedPlanetNamePt)
                            : hub.Name);
                    string hubSub = isCentralBase
                        ? (en ? "Central Base · Consolidate & Save XP" : "Base Central · Salva e Consolida XP")
                        : (isConfedPlanet
                            ? (en ? "Aurea-Nexo · Main City · Safe Harbor" : "Áurea-Nexo · Cidade Principal · Porto Seguro")
                            : (en ? "Orbital Capital · Safe Harbor" : "Capital Orbital · Porto Seguro"));

                    var col = new VisualElement();
                    col.pickingMode = PickingMode.Ignore;
                    col.style.flexGrow = 1; col.style.flexShrink = 1; col.style.minWidth = 0;
                    col.style.flexDirection = FlexDirection.Column;
                    var nameLbl = AtlasNameLabel(hubTitle, isCentralBase ? new Color(0.68f, 1.00f, 0.94f) : new Color(1.00f, 0.90f, 0.56f));
                    col.Add(nameLbl);
                    col.Add(AtlasSubLabel(hubSub, new Color(0.70f, 0.88f, 0.96f)));
                    rowBtn.Add(col);

                    var statusBadge = new Label("");
                    statusBadge.pickingMode = PickingMode.Ignore;
                    statusBadge.style.fontSize = 9;
                    statusBadge.style.unityFontStyleAndWeight = FontStyle.Bold;
                    statusBadge.style.color = new Color(1.00f, 0.88f, 0.42f);
                    statusBadge.style.backgroundColor = new Color(0.28f, 0.18f, 0.03f, 0.92f);
                    statusBadge.style.paddingLeft = 5; statusBadge.style.paddingRight = 5;
                    statusBadge.style.marginLeft = 4; statusBadge.style.height = 14; statusBadge.style.flexShrink = 0;
                    statusBadge.style.whiteSpace = WhiteSpace.NoWrap;
                    statusBadge.style.unityTextAlign = TextAnchor.MiddleCenter;
                    SetRadius(statusBadge, 7);
                    statusBadge.style.display = DisplayStyle.None;
                    rowBtn.Add(statusBadge);

                    var distCol = new VisualElement();
                    distCol.pickingMode = PickingMode.Ignore;
                    distCol.style.flexShrink = 0; distCol.style.alignItems = Align.FlexEnd;
                    var distLbl = AtlasDistLabel(new Color(0.76f, 0.98f, 0.94f));
                    var etaLbl = AtlasDistLabel(new Color(0.56f, 0.78f, 0.86f));
                    etaLbl.style.fontSize = 9; etaLbl.style.unityFontStyleAndWeight = FontStyle.Normal;
                    distCol.Add(distLbl);
                    distCol.Add(etaLbl);
                    rowBtn.Add(distCol);

                    rowBtn.tooltip = isCentralBase
                        ? (en ? "Click: fly back to Planetary Mothership & save XP (Checkpoint)" : "Clique: retornar à Nave-Mãe Planetária e salvar XP (Checkpoint)")
                        : (isConfedPlanet
                            ? (en ? "Click: travel to Galactic Confederated Planet (Aurea-Nexo Main City)" : "Clique: viajar para o Planeta Confederado Galáctico (Áurea-Nexo · Cidade Principal)")
                            : (en ? "Click: travel to orbital hub" : "Clique: viajar para o hub orbital"));
                    rowBtn.clicked += () =>
                    {
                        UIInputBlocker.SwallowPointer();
                        ActivateStarMapBody(hubId);
                        _expandedMap?.FocusBody(hubId);
                    };

                    _radarList.Add(rowBtn);
                    _radarRows[hubId] = (rowBtn, nameLbl, distLbl);
                    _radarEnemyLbls[hubId] = statusBadge;
                    _radarEtaLbls[hubId] = etaLbl;
                    _atlasRows.Add(new AtlasListRow
                    {
                        Element = rowBtn,
                        Section = isConfedPlanet ? StarMapSection.Story : StarMapSection.Exploration,
                        Name = hubTitle,
                        Sub = hubSub,
                        Chapter = badgeLabel,
                        IsBase = true,
                        IsCentralBase = isCentralBase,
                        Searchable = true
                    });
                }
            }

            var entries = new List<(StarMapPlanetEntry E, CelestialBodyPhysicsState B, bool Discovered, bool Conq, bool First)>(32);
            for (int i = 0; i < pw.Bodies.Count; i++)
            {
                var b = pw.Bodies[i];
                if (b == null || b.IsStar) continue;
                var rec = conquest != null ? conquest.GetRecord(b.BodyId) : null;
                bool conq = rec != null && rec.IsConquered;
                if (journey != null && !journey.IsBodyDiscoveredOnRadar(b.BodyId, conq, devRadarAll))
                    continue;
                planetCount++;
                var e = StarMapAtlasRules.Describe(b.BodyId, b.Name, en);
                bool first = hasFirst
                    ? string.Equals(b.BodyId, conquest.FirstBasePlanetId, StringComparison.OrdinalIgnoreCase)
                    : string.Equals(b.BodyId, PlanetConquestManager.RecommendedFirstBasePlanetId, StringComparison.OrdinalIgnoreCase);
                bool discovered = e.Section != StarMapSection.Secret || StarMapSecretDiscovery.IsDiscovered(b.BodyId, conq);
                entries.Add((e, b, discovered, conq, first));
            }
            entries.Sort((a, b) =>
            {
                // secretos não descobertos sempre por último na seção
                if (a.E.Section == b.E.Section && a.Discovered != b.Discovered) return a.Discovered ? -1 : 1;
                return StarMapAtlasRules.CompareForList(a.E, b.E);
            });

            int secretTotal = 0, secretFound = 0;
            for (int i = 0; i < entries.Count; i++)
                if (entries[i].E.Section == StarMapSection.Secret) { secretTotal++; if (entries[i].Discovered) secretFound++; }

            StarMapSection? current = null;
            for (int i = 0; i < entries.Count; i++)
            {
                var it = entries[i];
                if (current != it.E.Section)
                {
                    current = it.E.Section;
                    int count = 0;
                    for (int k = 0; k < entries.Count; k++) if (entries[k].E.Section == current) count++;
                    string title = StarMapAtlasRules.SectionTitle(it.E.Section, en);
                    string countTxt = it.E.Section == StarMapSection.Secret ? $"{secretFound}/{secretTotal}" : count.ToString();
                    var hdr = BuildAtlasSectionHeader(title, countTxt, SectionColor(it.E.Section));
                    _radarList.Add(hdr);
                    _atlasRows.Add(new AtlasListRow { Element = hdr, IsHeader = true, Section = it.E.Section });
                }

                if (!it.Discovered)
                {
                    var secretRow = BuildSecretPlaceholderRow(en);
                    _radarList.Add(secretRow);
                    _atlasRows.Add(new AtlasListRow { Element = secretRow, Section = StarMapSection.Secret, Searchable = false });
                    continue;
                }

                var row = BuildAtlasPlanetRow(it.E, it.B, it.Conq, it.First && !hasFirst, it.First && hasFirst, en);
                _radarList.Add(row);
                _atlasRows.Add(new AtlasListRow
                {
                    Element = row, Section = it.E.Section, Name = it.E.DisplayName, Sub = it.E.Subtitle, Chapter = it.E.ChapterLabel,
                    IsBase = it.Conq || (it.First && hasFirst), Searchable = true
                });
            }

            // Waypoints Orbitais de Campanha (Cap. IX Mar de Névoa Ômega & Epílogo Porto Livre de ANU)
            var waypoints = StarMapAtlasRules.GetCampaignWaypoints();
            if (waypoints != null && waypoints.Count > 0)
            {
                var visibleWaypoints = new List<OrbitalCampaignWaypoint>();
                for (int wi = 0; wi < waypoints.Count; wi++)
                {
                    var wp = waypoints[wi];
                    bool unlocked = StarMapAtlasRules.IsCampaignWaypointUnlocked(wp.WaypointId, _session?.CosmicStory, _session?.Journey) || devRadarAll;
                    if (unlocked) visibleWaypoints.Add(wp);
                }

                if (visibleWaypoints.Count > 0)
                {
                    var wpHdr = BuildAtlasSectionHeader(
                        en ? "CAMPAIGN WAYPOINTS" : "WAYPOINTS DA CAMPANHA",
                        visibleWaypoints.Count.ToString(),
                        AtlasGold);
                    _radarList.Add(wpHdr);
                    _atlasRows.Add(new AtlasListRow { Element = wpHdr, IsHeader = true, Section = StarMapSection.Story });

                    for (int wi = 0; wi < visibleWaypoints.Count; wi++)
                    {
                        var wp = visibleWaypoints[wi];
                        string wpId = wp.WaypointId;
                        string anchorId = wp.AnchorBodyId;
                        string wpName = en ? wp.DisplayNameEn : wp.DisplayNamePt;
                        string wpSub = en ? wp.SubtitleEn : wp.SubtitlePt;
                        string wpBadge = en ? wp.ChapterLabelEn : wp.ChapterLabelPt;
                        var rowBtn = AtlasRowButton(new Color(0.16f, 0.12f, 0.04f, 0.94f), new Color(AtlasGold.r, AtlasGold.g, AtlasGold.b, 0.68f));
                        rowBtn.name = "SpaceRadarWaypoint_" + wpId;
                        rowBtn.Add(AtlasBadge(wpBadge, AtlasGold, 58));

                        var col = new VisualElement();
                        col.pickingMode = PickingMode.Ignore;
                        col.style.flexGrow = 1; col.style.flexShrink = 1; col.style.minWidth = 0;
                        col.style.flexDirection = FlexDirection.Column;
                        var nameLbl = AtlasNameLabel(wpName, new Color(1.00f, 0.90f, 0.52f));
                        col.Add(nameLbl);
                        if (!string.IsNullOrEmpty(wpSub))
                            col.Add(AtlasSubLabel(wpSub, new Color(0.72f, 0.86f, 0.96f)));
                        rowBtn.Add(col);

                        var distCol = new VisualElement();
                        distCol.pickingMode = PickingMode.Ignore;
                        distCol.style.flexShrink = 0;
                        distCol.style.alignItems = Align.FlexEnd;
                        var distLbl = AtlasDistLabel(new Color(1.00f, 0.88f, 0.52f));
                        var etaLbl = AtlasDistLabel(new Color(0.68f, 0.78f, 0.88f));
                        etaLbl.style.fontSize = 9;
                        etaLbl.style.unityFontStyleAndWeight = FontStyle.Normal;
                        distCol.Add(distLbl);
                        distCol.Add(etaLbl);
                        rowBtn.Add(distCol);

                        rowBtn.tooltip = en
                            ? $"Click: route to {wpName} via anchor ({anchorId})"
                            : $"Clique: traçar rota até {wpName} via âncora ({anchorId})";
                        rowBtn.clicked += () =>
                        {
                            UIInputBlocker.SwallowPointer();
                            if (_flightCtrl == null) return;
                            bool canLand = _flightCtrl.CanLandOnMappedPlanetNow(wpId, out string blockPt, out string blockEn);
                            if (!canLand && !devRadarAll)
                            {
                                _flightCtrl.PushCommanderRadio(
                                    en ? "CAMPAIGN WAYPOINT" : "WAYPOINT DA CAMPANHA",
                                    en ? blockEn : blockPt,
                                    "#FFB838",
                                    6.5f);
                                if (!string.IsNullOrEmpty(anchorId))
                                    _expandedMap?.FocusBody(anchorId);
                                return;
                            }

                            var anchorBody = !string.IsNullOrEmpty(anchorId) ? _flightCtrl.PhysicsWorld?.GetBody(anchorId) : null;
                            string anchorName = anchorBody != null ? anchorBody.Name : anchorId;
                            _flightCtrl.PushCommanderRadio(
                                en ? "CAMPAIGN WAYPOINT" : "WAYPOINT DA CAMPANHA",
                                en
                                    ? $"Campaign waypoint locked: {wpName} via {anchorName}. Landing clears on arrival."
                                    : $"Waypoint da campanha fixado: {wpName} via {anchorName}. Pouso liberado na chegada.",
                                "#FFD858",
                                6.5f);

                            if (_flightCtrl.PhysicsWorld?.GetBody(wpId) != null)
                            {
                                ActivateStarMapBody(wpId);
                                _expandedMap?.FocusBody(wpId);
                            }
                            else if (!string.IsNullOrEmpty(anchorId))
                            {
                                if (anchorBody != null && _flightCtrl.PhysicsWorld?.Ship != null)
                                {
                                    float dist = CosmicVec3.Distance(_flightCtrl.PhysicsWorld.Ship.Position, anchorBody.Position);
                                    float arrive = SpaceAutopilotRules.ComputeArrivalRadius(anchorBody.DockingOrbitRadius, anchorBody.SurfaceRadius);
                                    if (!_flightCtrl.PhysicsWorld.Ship.WarpActive && SpaceAutopilotRules.HasArrived(dist, arrive))
                                    {
                                        if (_flightCtrl.TryEnterPlanetFromRadarOrOrbit(anchorId))
                                        {
                                            if (_starMapExpandedOpen) SetStarMapExpanded(false);
                                            RefreshNow();
                                            return;
                                        }
                                    }
                                }
                                ActivateStarMapBody(anchorId);
                                _expandedMap?.FocusBody(anchorId);
                            }
                        };

                        _radarList.Add(rowBtn);
                        _radarRows[wpId] = (rowBtn, nameLbl, distLbl);
                        _radarEtaLbls[wpId] = etaLbl;
                        _atlasRows.Add(new AtlasListRow
                        {
                            Element = rowBtn,
                            Section = StarMapSection.Story,
                            Name = wpName,
                            Sub = wpSub,
                            Chapter = wpBadge,
                            Searchable = true
                        });
                    }
                }
            }

            // Anomalias (4 buracos negros — clique dobra até a borda segura de observação)
            if (pw.BlackHoles != null && pw.BlackHoles.Count > 0)
            {
                var bhHdr = BuildAtlasSectionHeader(en ? "ANOMALIES · BLACK HOLES" : "ANOMALIAS · BURACOS NEGROS", pw.BlackHoles.Count.ToString(), new Color(1.00f, 0.42f, 0.70f));
                _radarList.Add(bhHdr);
                _atlasRows.Add(new AtlasListRow { Element = bhHdr, IsHeader = true, Section = (StarMapSection)99 });
                for (int k = 0; k < pw.BlackHoles.Count; k++)
                {
                    var bh = pw.BlackHoles[k];
                    if (bh == null) continue;
                    string bhId = bh.BodyId;
                    var rowBtn = AtlasRowButton(new Color(0.13f, 0.035f, 0.18f, 0.94f), new Color(0.86f, 0.24f, 0.56f, 0.55f));
                    rowBtn.name = $"SpaceRadarBlackHole_{bhId}";
                    rowBtn.Add(AtlasDot(new Color(0f, 0f, 0f, 1f), new Color(1.00f, 0.55f, 0.82f, 1f)));
                    var nameLbl = AtlasNameLabel(bh.Name.Replace(" (Singularidade)", "").Replace(" (Quasar)", ""), new Color(1.00f, 0.72f, 0.88f));
                    var col = new VisualElement();
                    col.pickingMode = PickingMode.Ignore;
                    col.style.flexGrow = 1; col.style.flexShrink = 1; col.style.minWidth = 0;
                    col.Add(nameLbl);
                    rowBtn.Add(col);
                    var distLbl = AtlasDistLabel(new Color(1.00f, 0.82f, 0.48f));
                    rowBtn.Add(distLbl);
                    rowBtn.clicked += () =>
                    {
                        UIInputBlocker.SwallowPointer();
                        _flightCtrl?.TryWarpToBlackHoleFromRadar(bhId);
                        if (_starMapExpandedOpen) SetStarMapExpanded(false);
                        RefreshNow();
                    };
                    _radarList.Add(rowBtn);
                    _blackHoleRadarRows[bhId] = (rowBtn, distLbl);
                    _atlasRows.Add(new AtlasListRow { Element = rowBtn, Section = (StarMapSection)99, Name = bh.Name, Sub = "", Chapter = "", Searchable = true });
                }
            }

            if (_radarTitle != null)
            {
                int visiblePlanets = planetCount - (secretTotal - secretFound);
                int anomalyCount = pw.BlackHoles != null ? pw.BlackHoles.Count : 0;
                _radarTitle.style.paddingLeft = 16;
                _radarTitle.text = LocalizationCatalog.T(
                    $"ATLAS · {visiblePlanets}P · {anomalyCount} ANOM.",
                    $"ATLAS · {visiblePlanets}P · {anomalyCount} ANOM.");
            }

            ApplyAtlasListFilter();
            UpdateRadarDistances();
        }

        private static Color SectionColor(StarMapSection s)
        {
            switch (s)
            {
                case StarMapSection.Story: return AtlasGold;
                case StarMapSection.Secret: return AtlasViolet;
                default: return AtlasCyan;
            }
        }

        private static VisualElement BuildAtlasSectionHeader(string title, string count, Color c)
        {
            var row = new VisualElement();
            row.pickingMode = PickingMode.Ignore;
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;
            row.style.flexShrink = 0;
            row.style.marginTop = 8;
            row.style.marginBottom = 5;
            var l = new Label(title);
            l.pickingMode = PickingMode.Ignore;
            l.style.fontSize = 10;
            l.style.unityFontStyleAndWeight = FontStyle.Bold;
            l.style.color = c;
            l.style.whiteSpace = WhiteSpace.NoWrap;
            l.style.flexShrink = 0;
            l.style.paddingLeft = 2; l.style.paddingRight = 0; l.style.marginLeft = 0; l.style.marginRight = 0;
            row.Add(l);
            var line = new VisualElement();
            line.pickingMode = PickingMode.Ignore;
            line.style.flexGrow = 1;
            line.style.height = 1;
            line.style.marginLeft = 8; line.style.marginRight = 8;
            line.style.backgroundColor = new Color(c.r, c.g, c.b, 0.30f);
            row.Add(line);
            var n = new Label(count);
            n.pickingMode = PickingMode.Ignore;
            n.style.fontSize = 9;
            n.style.unityFontStyleAndWeight = FontStyle.Bold;
            n.style.color = new Color(c.r, c.g, c.b, 0.85f);
            n.style.whiteSpace = WhiteSpace.NoWrap;
            n.style.flexShrink = 0;
            n.style.paddingLeft = 0; n.style.paddingRight = 2;
            row.Add(n);
            return row;
        }

        private static Button AtlasRowButton(Color bg, Color rim)
        {
            var rowBtn = new Button();
            rowBtn.focusable = false;
            UIInputBlocker.AllowFreeCursorModifierClicks(rowBtn);
            rowBtn.style.flexDirection = FlexDirection.Row;
            rowBtn.style.alignItems = Align.Center;
            rowBtn.style.minHeight = 34;
            rowBtn.style.flexShrink = 0;
            rowBtn.style.marginTop = 0; rowBtn.style.marginLeft = 0; rowBtn.style.marginRight = 0; rowBtn.style.marginBottom = 4;
            rowBtn.style.paddingLeft = 7; rowBtn.style.paddingRight = 8; rowBtn.style.paddingTop = 3; rowBtn.style.paddingBottom = 3;
            SetRadius(rowBtn, 6);
            rowBtn.style.backgroundColor = bg;
            SetBorder(rowBtn, 1f, rim);
            return rowBtn;
        }

        private static Label AtlasNameLabel(string text, Color c)
        {
            var l = new Label(text);
            l.pickingMode = PickingMode.Ignore;
            l.style.fontSize = 11;
            l.style.unityFontStyleAndWeight = FontStyle.Bold;
            l.style.color = c;
            l.style.whiteSpace = WhiteSpace.Normal; // nomes longos quebram linha em vez de cortar
            l.style.paddingLeft = 0; l.style.paddingRight = 0; l.style.paddingTop = 0; l.style.paddingBottom = 0;
            l.style.marginLeft = 0; l.style.marginRight = 0; l.style.marginTop = 0; l.style.marginBottom = 0;
            return l;
        }

        private static Label AtlasSubLabel(string text, Color c)
        {
            var l = AtlasNameLabel(text, c);
            l.style.fontSize = 9;
            l.style.unityFontStyleAndWeight = FontStyle.Normal;
            l.style.marginTop = 1;
            return l;
        }

        private static Label AtlasDistLabel(Color c)
        {
            var l = new Label("--");
            l.pickingMode = PickingMode.Ignore;
            l.style.fontSize = 10;
            l.style.unityFontStyleAndWeight = FontStyle.Bold;
            l.style.color = c;
            l.style.width = 62;
            l.style.flexShrink = 0;
            l.style.unityTextAlign = TextAnchor.MiddleRight;
            l.style.paddingLeft = 0; l.style.paddingRight = 0; l.style.marginLeft = 4; l.style.marginRight = 0;
            return l;
        }

        private static Label AtlasBadge(string text, Color c, float width)
        {
            var b = new Label(text);
            b.pickingMode = PickingMode.Ignore;
            b.style.fontSize = 8;
            b.style.unityFontStyleAndWeight = FontStyle.Bold;
            b.style.color = c;
            b.style.unityTextAlign = TextAnchor.MiddleCenter;
            b.style.width = width;
            b.style.height = 14;
            b.style.flexShrink = 0;
            b.style.whiteSpace = WhiteSpace.NoWrap;
            b.style.marginLeft = 0; b.style.marginRight = 7; b.style.marginTop = 0; b.style.marginBottom = 0;
            b.style.paddingLeft = 0; b.style.paddingRight = 0; b.style.paddingTop = 0; b.style.paddingBottom = 0;
            b.style.backgroundColor = new Color(c.r * 0.22f, c.g * 0.18f, c.b * 0.10f, 0.9f);
            SetRadius(b, 3);
            SetBorder(b, 1f, new Color(c.r, c.g, c.b, 0.85f));
            return b;
        }

        private static VisualElement AtlasDot(Color fill, Color rim)
        {
            var d = new VisualElement();
            d.pickingMode = PickingMode.Ignore;
            d.style.width = 14; d.style.height = 14; d.style.flexShrink = 0;
            d.style.marginRight = 8;
            d.style.backgroundColor = fill;
            SetRadius(d, 7);
            SetBorder(d, 1.5f, rim);
            return d;
        }

        private static VisualElement AtlasPlanetThumb(int visualIdx, Color rim, float size)
        {
            var d = new VisualElement();
            d.pickingMode = PickingMode.Ignore;
            d.style.width = size; d.style.height = size; d.style.flexShrink = 0;
            d.style.marginRight = 7;
            SetRadius(d, size * 0.5f);
            SetBorder(d, 1f, new Color(rim.r, rim.g, rim.b, 0.8f));
            d.style.overflow = Overflow.Hidden;
            var tex = SpaceUniverseStarMapView.LoadPlanetTexture(visualIdx);
            if (tex != null)
            {
                d.style.backgroundImage = new StyleBackground(tex);
                d.style.backgroundSize = new StyleBackgroundSize(new BackgroundSize(BackgroundSizeType.Cover));
            }
            else d.style.backgroundColor = new Color(rim.r * 0.4f, rim.g * 0.4f, rim.b * 0.4f, 1f);
            return d;
        }

        private Button BuildAtlasPlanetRow(StarMapPlanetEntry e, CelestialBodyPhysicsState b, bool conquered, bool recommendedFirst, bool isFirstBase, bool en)
        {
            string bodyId = b.BodyId;
            Color secCol = SectionColor(e.Section);
            Color bg = isFirstBase || recommendedFirst ? new Color(0.22f, 0.16f, 0.05f, 0.92f)
                : conquered ? new Color(0.06f, 0.20f, 0.24f, 0.92f)
                : e.Section == StarMapSection.Secret ? new Color(0.12f, 0.06f, 0.20f, 0.92f)
                : new Color(0.05f, 0.09f, 0.17f, 0.92f);
            var rowBtn = AtlasRowButton(bg, new Color(0.24f, 0.56f, 0.80f, 0.35f));
            rowBtn.name = "SpaceRadarPlanet_" + bodyId;

            if (e.Section == StarMapSection.Story)
                rowBtn.Add(AtlasBadge(e.ChapterLabel, AtlasGold, 56));
            else if (e.Section == StarMapSection.Secret)
                rowBtn.Add(AtlasBadge(en ? "SECRET" : "SECRETO", AtlasViolet, 56));
            rowBtn.Add(AtlasPlanetThumb(b.VisualPlanetIndex, secCol, 18));

            var col = new VisualElement();
            col.pickingMode = PickingMode.Ignore;
            col.style.flexGrow = 1; col.style.flexShrink = 1; col.style.minWidth = 0;
            col.style.flexDirection = FlexDirection.Column;
            var nameLbl = AtlasNameLabel(e.DisplayName, isFirstBase || recommendedFirst ? new Color(1.00f, 0.88f, 0.46f) : (conquered ? new Color(0.50f, 0.98f, 0.90f) : Color.white));
            col.Add(nameLbl);
            string sub = e.Subtitle;
            if (isFirstBase) sub = string.IsNullOrEmpty(sub) ? (en ? "Your 1st base" : "Sua 1ª base") : sub + (en ? " · 1st base" : " · 1ª base");
            else if (recommendedFirst) sub = string.IsNullOrEmpty(sub) ? (en ? "Recommended 1st base" : "1ª base recomendada") : sub + (en ? " · 1st base" : " · 1ª base");
            else if (conquered) sub = string.IsNullOrEmpty(sub) ? (en ? "Your colony" : "Sua colônia") : sub + (en ? " · colony" : " · colônia");
            if (!string.IsNullOrEmpty(sub)) col.Add(AtlasSubLabel(sub, new Color(0.62f, 0.78f, 0.95f)));
            rowBtn.Add(col);

            var enemy = new Label("");
            enemy.pickingMode = PickingMode.Ignore;
            enemy.style.fontSize = 9;
            enemy.style.unityFontStyleAndWeight = FontStyle.Bold;
            enemy.style.color = new Color(1.00f, 0.52f, 0.56f);
            enemy.style.backgroundColor = new Color(0.32f, 0.04f, 0.07f, 0.85f);
            enemy.style.paddingLeft = 4; enemy.style.paddingRight = 4; enemy.style.paddingTop = 0; enemy.style.paddingBottom = 0;
            enemy.style.marginLeft = 4; enemy.style.height = 14; enemy.style.flexShrink = 0;
            enemy.style.whiteSpace = WhiteSpace.NoWrap;
            enemy.style.unityTextAlign = TextAnchor.MiddleCenter;
            SetRadius(enemy, 7);
            enemy.style.display = DisplayStyle.None;
            rowBtn.Add(enemy);

            var distCol = new VisualElement();
            distCol.pickingMode = PickingMode.Ignore;
            distCol.style.flexShrink = 0;
            distCol.style.alignItems = Align.FlexEnd;
            var distLbl = AtlasDistLabel(new Color(0.78f, 0.90f, 1.00f));
            var etaLbl = AtlasDistLabel(new Color(0.56f, 0.72f, 0.90f));
            etaLbl.style.fontSize = 9;
            etaLbl.style.unityFontStyleAndWeight = FontStyle.Normal;
            distCol.Add(distLbl);
            distCol.Add(etaLbl);
            rowBtn.Add(distCol);

            rowBtn.tooltip = en ? "Click: travel (autopilot + landing)" : "Clique: viajar (piloto automático + pouso)";
            rowBtn.clicked += () =>
            {
                UIInputBlocker.SwallowPointer();
                ActivateStarMapBody(bodyId);
                _expandedMap?.FocusBody(bodyId);
            };

            _radarRows[bodyId] = (rowBtn, nameLbl, distLbl);
            _radarEnemyLbls[bodyId] = enemy;
            _radarEtaLbls[bodyId] = etaLbl;
            return rowBtn;
        }

        private static VisualElement BuildSecretPlaceholderRow(bool en)
        {
            var row = new VisualElement();
            row.pickingMode = PickingMode.Position;
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;
            row.style.minHeight = 38;
            row.style.flexShrink = 0;
            row.style.marginBottom = 4;
            row.style.paddingLeft = 7; row.style.paddingRight = 8; row.style.paddingTop = 4; row.style.paddingBottom = 4;
            SetRadius(row, 6);
            row.style.backgroundColor = new Color(0.08f, 0.04f, 0.14f, 0.88f);
            SetBorder(row, 1f, new Color(AtlasViolet.r, AtlasViolet.g, AtlasViolet.b, 0.40f));
            row.tooltip = StarMapAtlasRules.SecretHint(en);

            var sil = new VisualElement();
            sil.pickingMode = PickingMode.Ignore;
            sil.style.width = 22; sil.style.height = 22; sil.style.flexShrink = 0; sil.style.marginRight = 8;
            sil.style.backgroundColor = new Color(0.03f, 0.01f, 0.07f, 1f);
            SetRadius(sil, 11);
            SetBorder(sil, 1.5f, new Color(AtlasViolet.r, AtlasViolet.g, AtlasViolet.b, 0.75f));
            sil.style.alignItems = Align.Center; sil.style.justifyContent = Justify.Center;
            var q = new Label("?");
            q.pickingMode = PickingMode.Ignore;
            q.style.fontSize = 12; q.style.unityFontStyleAndWeight = FontStyle.Bold;
            q.style.color = new Color(0.84f, 0.70f, 1.00f);
            q.style.paddingLeft = 0; q.style.paddingRight = 0; q.style.paddingTop = 0; q.style.paddingBottom = 0;
            q.style.marginLeft = 0; q.style.marginRight = 0; q.style.marginTop = 0; q.style.marginBottom = 0;
            sil.Add(q);
            row.Add(sil);

            var col = new VisualElement();
            col.pickingMode = PickingMode.Ignore;
            col.style.flexGrow = 1; col.style.flexShrink = 1; col.style.minWidth = 0;
            col.Add(AtlasNameLabel(StarMapAtlasRules.SecretPlaceholderName(en), new Color(0.82f, 0.68f, 1.00f)));
            col.Add(AtlasSubLabel(StarMapAtlasRules.SecretHint(en), new Color(0.62f, 0.52f, 0.82f)));
            row.Add(col);
            return row;
        }

        private void ApplyAtlasListFilter()
        {
            string q = _atlasSearch ?? "";
            bool hasQuery = !string.IsNullOrWhiteSpace(q);
            // 1) linhas
            for (int i = 0; i < _atlasRows.Count; i++)
            {
                var r = _atlasRows[i];
                if (r.IsHeader) continue;
                bool show;
                bool isAnomaly = (int)r.Section == 99;
                switch (_atlasFilter)
                {
                    case StarMapFilter.Story: show = r.Section == StarMapSection.Story || r.IsCentralBase; break;
                    case StarMapFilter.Exploration: show = !isAnomaly && r.Section != StarMapSection.Story; break;
                    case StarMapFilter.MyBases: show = r.IsBase; break;
                    default: show = true; break;
                }
                if (show && hasQuery) show = r.Searchable && StarMapAtlasRules.MatchesSearch(q, r.Name, r.Sub, r.Chapter);
                r.Element.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
            }
            // 2) cabeçalhos só aparecem se tiverem alguma linha visível
            for (int i = 0; i < _atlasRows.Count; i++)
            {
                var r = _atlasRows[i];
                if (!r.IsHeader) continue;
                bool any = false;
                for (int k = i + 1; k < _atlasRows.Count && !_atlasRows[k].IsHeader; k++)
                    if (_atlasRows[k].Element.style.display != DisplayStyle.None) { any = true; break; }
                r.Element.style.display = any ? DisplayStyle.Flex : DisplayStyle.None;
            }
        }

        private void UpdateRadarDistances()
        {
            if (_flightCtrl?.PhysicsWorld == null) return;
            var pw = _flightCtrl.PhysicsWorld;
            string selId = pw.SelectedTargetBodyId;
            bool en = AtlasEnglish;
            float cruiseV = Mathf.Max(1f, pw.Ship.MaxNormalSpeed * Mathf.Max(0.15f, pw.Ship.SpeedLimiterRatio));

            for (int i = 0; i < pw.Bodies.Count; i++)
            {
                var b = pw.Bodies[i];
                if (b == null || b.IsStar) continue;
                if (!_radarRows.TryGetValue(b.BodyId, out var entry)) continue;

                float d = CosmicVec3.Distance(pw.Ship.Position, b.Position);
                float alt = Mathf.Max(0f, PlanetOrbitZoneRules.Altitude(d, b.SurfaceRadius));
                entry.DistLbl.text = UniverseStarMapRules.FormatDistance(alt, en);
                if (_radarEtaLbls.TryGetValue(b.BodyId, out var etaLbl))
                    etaLbl.text = "ETA " + UniverseStarMapRules.FormatEta(d / cruiseV);
                if (_radarEnemyLbls.TryGetValue(b.BodyId, out var enemyLbl))
                {
                    int n = _flightCtrl.CountAliveEnemiesNearPlanet(b.BodyId);
                    enemyLbl.style.display = n > 0 ? DisplayStyle.Flex : DisplayStyle.None;
                    if (n > 0) enemyLbl.text = en ? $"{n} hostile" : $"{n} hostis";
                }

                bool selected = string.Equals(b.BodyId, selId, StringComparison.OrdinalIgnoreCase);
                Color borderCol = selected ? new Color(1.00f, 0.82f, 0.26f, 0.96f) : new Color(0.24f, 0.56f, 0.80f, 0.35f);
                SetBorder(entry.RowBtn, selected ? 1.8f : 1.0f, borderCol);

                if (TerraNovaOrbitalEntryRules.IsTerraNovaPlanetId(b.BodyId))
                    ApplyTerraNovaRadarGate(entry.RowBtn, entry.NameLbl, b.BodyId, b.Name, selected);
            }

            if (pw.OrbitalHubs != null)
            {
                long pendingXp = (_session?.PlayerSquad != null && _session.PlayerSquad.Count > 0)
                    ? PlanetDiscover.Core.Combat.SessionUnconsolidatedXpRules.GetUnconsolidatedXp(_session.PlayerSquad[0])
                    : 0L;
                for (int i = 0; i < pw.OrbitalHubs.Count; i++)
                {
                    var h = pw.OrbitalHubs[i];
                    if (h == null) continue;
                    if (!_radarRows.TryGetValue(h.BodyId, out var entry)) continue;
                    float d = CosmicVec3.Distance(pw.Ship.Position, h.Position);
                    float alt = Mathf.Max(0f, PlanetOrbitZoneRules.Altitude(d, h.SurfaceRadius));
                    entry.DistLbl.text = UniverseStarMapRules.FormatDistance(alt, en);
                    if (_radarEtaLbls.TryGetValue(h.BodyId, out var etaLbl))
                        etaLbl.text = "ETA " + UniverseStarMapRules.FormatEta(d / cruiseV);
                    if (_radarEnemyLbls.TryGetValue(h.BodyId, out var statusLbl))
                    {
                        bool isCentralBase = string.Equals(h.BodyId, SpaceFlightPhysicsWorld.PlanetaryMothershipHubId, StringComparison.OrdinalIgnoreCase);
                        bool showPending = isCentralBase && pendingXp > 0L;
                        statusLbl.style.display = showPending ? DisplayStyle.Flex : DisplayStyle.None;
                        if (showPending)
                            statusLbl.text = en ? $"+{pendingXp:N0} XP" : $"+{pendingXp:N0} XP";
                    }

                    bool selected = string.Equals(h.BodyId, selId, StringComparison.OrdinalIgnoreCase);
                    bool isCentral = string.Equals(h.BodyId, SpaceFlightPhysicsWorld.PlanetaryMothershipHubId, StringComparison.OrdinalIgnoreCase);
                    Color baseBorder = isCentral ? new Color(0.24f, 0.96f, 0.88f, 0.72f) : new Color(1.00f, 0.80f, 0.30f, 0.55f);
                    SetBorder(entry.RowBtn, selected ? 2.0f : 1.1f, selected ? new Color(1.00f, 0.88f, 0.36f, 0.98f) : baseBorder);
                }
            }

            for (int i = 0; i < pw.BlackHoles.Count; i++)
            {
                var bh = pw.BlackHoles[i];
                if (bh == null) continue;
                if (!_blackHoleRadarRows.TryGetValue(bh.BodyId, out var entry)) continue;
                float d = CosmicVec3.Distance(pw.Ship.Position, bh.Position);
                entry.DistLbl.text = FormatSpaceDistance(d);
            }

            var wps = StarMapAtlasRules.GetCampaignWaypoints();
            if (wps != null)
            {
                for (int i = 0; i < wps.Count; i++)
                {
                    var wp = wps[i];
                    if (!_radarRows.TryGetValue(wp.WaypointId, out var entry)) continue;
                    var anchor = pw.GetBody(wp.AnchorBodyId);
                    if (anchor == null) continue;
                    float d = CosmicVec3.Distance(pw.Ship.Position, anchor.Position);
                    float alt = Mathf.Max(0f, PlanetOrbitZoneRules.Altitude(d, anchor.SurfaceRadius));
                    entry.DistLbl.text = UniverseStarMapRules.FormatDistance(alt, en);
                    if (_radarEtaLbls.TryGetValue(wp.WaypointId, out var etaLbl))
                        etaLbl.text = "ETA " + UniverseStarMapRules.FormatEta(d / cruiseV);
                }
            }
        }

        // ============================ BUSCA · FILTROS · PAINEL DO PLANETA ============================

        /// <summary>Monta a coluna lateral do mapa expandido: busca, filtros e painel do planeta selecionado.</summary>
        private void BuildAtlasSideControls(VisualElement side)
        {
            bool en = AtlasEnglish;
            _atlasSearchField = new TextField { name = "StarAtlasSearch" };
            _atlasSearchField.style.flexShrink = 0;
            _atlasSearchField.style.marginLeft = 0; _atlasSearchField.style.marginRight = 0; _atlasSearchField.style.marginTop = 0; _atlasSearchField.style.marginBottom = 6;
            _atlasSearchField.style.height = 28;
            _atlasSearchField.textEdition.placeholder = en ? "Search planet (name, chapter)..." : "Buscar planeta (nome, capítulo)...";
            var input = _atlasSearchField.Q(className: TextField.inputUssClassName);
            if (input != null)
            {
                input.style.backgroundColor = new Color(0.03f, 0.07f, 0.15f, 0.96f);
                SetBorder(input, 1f, new Color(0.30f, 0.74f, 0.96f, 0.55f));
                SetRadius(input, 6);
                input.style.color = new Color(0.90f, 0.96f, 1.00f);
                input.style.fontSize = 12;
                input.style.paddingLeft = 8;
            }
            _atlasSearchField.RegisterValueChangedCallback(evt =>
            {
                _atlasSearch = evt.newValue ?? "";
                _expandedMap?.SetSearch(_atlasSearch);
                _compactMap?.SetSearch("");
                ApplyAtlasListFilter();
            });
            _atlasSearchField.RegisterCallback<KeyDownEvent>(evt =>
            {
                if (evt.keyCode != KeyCode.Return && evt.keyCode != KeyCode.KeypadEnter) return;
                string id = _expandedMap?.FirstSearchMatchId();
                if (string.IsNullOrEmpty(id)) return;
                _flightCtrl?.SelectStarMapTarget(id);
                _expandedMap.FocusBody(id);
                UpdateRadarDistances();
                evt.StopPropagation();
            }, TrickleDown.TrickleDown);
            side.Add(_atlasSearchField);

            var chips = new VisualElement();
            chips.style.flexDirection = FlexDirection.Row;
            chips.style.flexWrap = Wrap.Wrap;
            chips.style.flexShrink = 0;
            chips.style.marginBottom = 6;
            side.Add(chips);
            _atlasChips.Clear();
            AddAtlasChip(chips, en ? "ALL" : "TODOS", StarMapFilter.All);
            AddAtlasChip(chips, en ? "STORY" : "HISTÓRIA", StarMapFilter.Story);
            AddAtlasChip(chips, en ? "EXPLORE" : "EXPLORAÇÃO", StarMapFilter.Exploration);
            AddAtlasChip(chips, en ? "MY BASES" : "MINHAS BASES", StarMapFilter.MyBases);
            RefreshAtlasChips();

            // Painel do planeta selecionado com moldura AAA cósmica 9-slice
            _atlasDetails = new VisualElement { name = "StarAtlasDetails" };
            _atlasDetails.style.flexShrink = 0;
            _atlasDetails.style.position = Position.Relative;
            _atlasDetails.style.backgroundColor = new Color(0.02f, 0.045f, 0.11f, 0.94f);
            _atlasDetails.style.paddingLeft = 14; _atlasDetails.style.paddingRight = 14; _atlasDetails.style.paddingTop = 12; _atlasDetails.style.paddingBottom = 13;
            SetRadius(_atlasDetails, 8);
            var detailsFrame = ApplyStarAtlasPanelFrame(_atlasDetails, sliceScale: 0.15f, outsetPx: 3f);
            if (detailsFrame == null)
                SetBorder(_atlasDetails, 1.2f, new Color(1.00f, 0.80f, 0.30f, 0.72f));
            side.Add(_atlasDetails);

            _atlasDetailsEmpty = new Label(en ? "Select a planet on the map or in the list." : "Selecione um planeta no mapa ou na lista.");
            _atlasDetailsEmpty.style.fontSize = 11;
            _atlasDetailsEmpty.style.whiteSpace = WhiteSpace.Normal;
            _atlasDetailsEmpty.style.color = new Color(0.62f, 0.78f, 0.95f);
            _atlasDetails.Add(_atlasDetailsEmpty);

            _atlasDetailsBody = new VisualElement();
            _atlasDetails.Add(_atlasDetailsBody);
            var top = new VisualElement();
            top.style.flexDirection = FlexDirection.Row;
            top.style.alignItems = Align.Center;
            _atlasDetailsBody.Add(top);
            _atlasDetailsImg = new VisualElement();
            _atlasDetailsImg.style.width = 58; _atlasDetailsImg.style.height = 58; _atlasDetailsImg.style.flexShrink = 0;
            _atlasDetailsImg.style.marginRight = 10;
            SetRadius(_atlasDetailsImg, 29);
            SetBorder(_atlasDetailsImg, 2f, new Color(0.46f, 0.74f, 1.00f, 0.85f));
            _atlasDetailsImg.style.overflow = Overflow.Hidden;
            top.Add(_atlasDetailsImg);
            var titleCol = new VisualElement();
            titleCol.style.flexGrow = 1; titleCol.style.flexShrink = 1; titleCol.style.minWidth = 0;
            top.Add(titleCol);
            _atlasDetailsBadge = AtlasBadge("", AtlasGold, 64);
            _atlasDetailsBadge.style.marginBottom = 3;
            titleCol.Add(_atlasDetailsBadge);
            _atlasDetailsName = AtlasNameLabel("", Color.white);
            _atlasDetailsName.style.fontSize = 17;
            titleCol.Add(_atlasDetailsName);
            _atlasDetailsSub = AtlasSubLabel("", new Color(0.60f, 0.80f, 0.98f));
            _atlasDetailsSub.style.fontSize = 10;
            titleCol.Add(_atlasDetailsSub);

            _atlasDetailRows.Clear();
            for (int i = 0; i < 6; i++)
            {
                var r = new VisualElement();
                r.style.flexDirection = FlexDirection.Row;
                r.style.justifyContent = Justify.SpaceBetween;
                r.style.alignItems = Align.FlexStart;
                r.style.marginTop = i == 0 ? 8 : 3;
                var k = new Label();
                k.style.fontSize = 10;
                k.style.color = new Color(0.52f, 0.68f, 0.86f);
                k.style.flexShrink = 0;
                k.style.whiteSpace = WhiteSpace.NoWrap;
                k.style.paddingLeft = 0; k.style.marginLeft = 0;
                var v = new Label();
                v.style.fontSize = 10;
                v.style.unityFontStyleAndWeight = FontStyle.Bold;
                v.style.color = new Color(0.90f, 0.95f, 1.00f);
                v.style.whiteSpace = WhiteSpace.Normal;
                v.style.unityTextAlign = TextAnchor.UpperRight;
                v.style.flexShrink = 1;
                v.style.minWidth = 0;
                v.style.marginLeft = 8; v.style.paddingRight = 0; v.style.marginRight = 0;
                v.enableRichText = true;
                r.Add(k); r.Add(v);
                _atlasDetailsBody.Add(r);
                _atlasDetailRows.Add((r, k, v));
            }

            _atlasTravelBtn = CreateHudButton(en ? "TRAVEL" : "VIAJAR", new Color(0.08f, 0.42f, 0.58f, 0.98f));
            _atlasTravelBtn.style.height = 38;
            _atlasTravelBtn.style.marginTop = 10;
            _atlasTravelBtn.style.fontSize = 13;
            ApplyCosmicButtonArt(_atlasTravelBtn, CosmicBtnGoldArtResource, new Color(1.00f, 0.95f, 0.78f));
            _atlasTravelBtn.clicked += () =>
            {
                UIInputBlocker.SwallowPointer();
                if (!string.IsNullOrEmpty(_atlasDetailsId)) ActivateStarMapBody(_atlasDetailsId);
            };
            _atlasDetailsBody.Add(_atlasTravelBtn);
            _atlasDetailsBody.style.display = DisplayStyle.None;
            detailsFrame?.BringToFront();
        }

        internal static VisualElement ApplyStarAtlasPanelFrame(VisualElement host, float sliceScale, float outsetPx)
        {
            if (host == null) return null;
            var tex = LoadSpaceArt(CosmicStarAtlasPanelFrameResource);
            if (tex == null) return null;
            var frame = new VisualElement { name = "StarAtlasBevelFrame" };
            frame.pickingMode = PickingMode.Ignore;
            frame.style.position = Position.Absolute;
            frame.style.left = -outsetPx;
            frame.style.right = -outsetPx;
            frame.style.top = -outsetPx;
            frame.style.bottom = -outsetPx;
            frame.style.backgroundImage = new StyleBackground(tex);
            frame.style.unityBackgroundScaleMode = ScaleMode.StretchToFill;
            frame.style.unitySliceLeft = 235;
            frame.style.unitySliceRight = 235;
            frame.style.unitySliceTop = 245;
            frame.style.unitySliceBottom = 245;
            frame.style.unitySliceScale = sliceScale;
            host.Add(frame);
            return frame;
        }

        private static void ApplyCosmicButtonArt(Button btn, string resourcePath, Color textColor)
        {
            if (btn == null) return;
            var tex = LoadSpaceArt(resourcePath);
            if (tex == null) return;
            btn.style.backgroundColor = Color.clear;
            btn.style.backgroundImage = new StyleBackground(tex);
            btn.style.unityBackgroundScaleMode = ScaleMode.StretchToFill;
            SetBorder(btn, 0f, Color.clear);
            btn.style.color = textColor;
            btn.style.unityFontStyleAndWeight = FontStyle.Bold;
        }

        private void AddAtlasChip(VisualElement parent, string text, StarMapFilter filter)
        {
            var b = new Button { text = text, focusable = false };
            UIInputBlocker.AllowFreeCursorModifierClicks(b);
            b.style.height = 22;
            b.style.fontSize = 9;
            b.style.unityFontStyleAndWeight = FontStyle.Bold;
            b.style.paddingLeft = 9; b.style.paddingRight = 9;
            b.style.marginLeft = 0; b.style.marginRight = 5; b.style.marginTop = 0; b.style.marginBottom = 4;
            SetRadius(b, 11);
            b.userData = filter;
            b.clicked += () =>
            {
                UIInputBlocker.SwallowPointer();
                _atlasFilter = filter;
                _expandedMap?.SetFilter(filter);
                RefreshAtlasChips();
                ApplyAtlasListFilter();
            };
            parent.Add(b);
            _atlasChips.Add(b);
        }

        private void RefreshAtlasChips()
        {
            for (int i = 0; i < _atlasChips.Count; i++)
            {
                var b = _atlasChips[i];
                bool on = b.userData is StarMapFilter f && f == _atlasFilter;
                b.style.backgroundColor = on ? new Color(0.40f, 0.30f, 0.06f, 0.95f) : new Color(0.04f, 0.10f, 0.20f, 0.92f);
                b.style.color = on ? new Color(1.00f, 0.90f, 0.56f) : new Color(0.74f, 0.88f, 1.00f);
                SetBorder(b, 1f, on ? AtlasGold : new Color(0.30f, 0.66f, 0.90f, 0.45f));
            }
        }

        private void OnAtlasScaleToggle()
        {
            if (_expandedMap == null) return;
            _expandedMap.ToggleRealScale();
            if (_atlasScaleBtn != null)
                _atlasScaleBtn.text = _expandedMap.RealScale ? LocalizationCatalog.T("ESQUEMA", "SCHEMA") : LocalizationCatalog.T("REAL", "REAL");
        }

        private static string BiomeText(PlanetBiome b, bool en)
        {
            switch (b)
            {
                case PlanetBiome.Oceanic: return en ? "Oceanic" : "Oceânico";
                case PlanetBiome.Volcanic: return en ? "Volcanic" : "Vulcânico";
                case PlanetBiome.Crystalline: return en ? "Crystalline" : "Cristalino";
                case PlanetBiome.Arid: return en ? "Arid" : "Árido";
                default: return en ? "Temperate" : "Temperado";
            }
        }

        private static string GravityClassText(CelestialGravityClass g, bool en)
        {
            switch (g)
            {
                case CelestialGravityClass.LowMassDwarf: return en ? "Dwarf planet" : "Planeta anão";
                case CelestialGravityClass.SuperEarth: return en ? "Super-Earth" : "Super-Terra";
                case CelestialGravityClass.IceGiant: return en ? "Ice giant" : "Gigante de gelo";
                case CelestialGravityClass.GasGiant: return en ? "Gas giant" : "Gigante gasoso";
                case CelestialGravityClass.TitanicGasGiant: return en ? "Titanic gas giant" : "Gigante gasoso titânico";
                default: return en ? "Terrestrial" : "Terrestre";
            }
        }

        private static string FactionText(FactionId f, bool en)
        {
            switch (f)
            {
                case FactionId.AquaGuild: return en ? "Aqua Guild" : "Guilda Aquática";
                case FactionId.PyroForge: return en ? "Pyro Forge" : "Forja Pyro";
                case FactionId.CrystalConclave: return en ? "Crystal Conclave" : "Conclave de Cristal";
                case FactionId.NomadFreefolk: return en ? "Nomad Freefolk" : "Povo Nômade Livre";
                default: return en ? "Terran Union" : "União Terrana";
            }
        }

        private void SetDetailRow(ref int idx, string key, string value)
        {
            if (idx >= _atlasDetailRows.Count) return;
            var r = _atlasDetailRows[idx++];
            r.Key.text = key;
            r.Val.text = value;
            r.Row.style.display = DisplayStyle.Flex;
        }

        /// <summary>Atualiza o painel do planeta selecionado (~6 Hz).</summary>
        private void RefreshAtlasDetails(SpaceFlightPhysicsWorld pw)
        {
            if (_atlasDetails == null || pw == null) return;
            _atlasDetailsTick += Time.unscaledDeltaTime;
            string selId = pw.SelectedTargetBodyId;
            if (_atlasDetailsTick < 0.16f && string.Equals(selId, _atlasDetailsId, StringComparison.OrdinalIgnoreCase)) return;
            _atlasDetailsTick = 0f;

            var body = pw.GetBody(selId);
            bool en = AtlasEnglish;
            if (body == null || body.IsStar
                || (StarMapAtlasRules.IsSecretPlanet(body.BodyId) && !StarMapSecretDiscovery.IsDiscovered(body.BodyId, _session?.PlanetConquest?.GetRecord(body.BodyId)?.IsConquered ?? false)))
            {
                _atlasDetailsId = null;
                _atlasDetailsBody.style.display = DisplayStyle.None;
                _atlasDetailsEmpty.style.display = DisplayStyle.Flex;
                return;
            }

            bool changed = !string.Equals(_atlasDetailsId, body.BodyId, StringComparison.OrdinalIgnoreCase);
            _atlasDetailsId = body.BodyId;
            _atlasDetailsBody.style.display = DisplayStyle.Flex;
            _atlasDetailsEmpty.style.display = DisplayStyle.None;

            float d = CosmicVec3.Distance(pw.Ship.Position, body.Position);
            float alt = Mathf.Max(0f, PlanetOrbitZoneRules.Altitude(d, body.SurfaceRadius));
            float cruise = Mathf.Max(1f, pw.Ship.MaxNormalSpeed * Mathf.Max(0.15f, pw.Ship.SpeedLimiterRatio));
            bool engagedHere = _flightCtrl != null && _flightCtrl.IsAutopilotEngaged
                && string.Equals(_flightCtrl.AutopilotTargetBodyId, body.BodyId, StringComparison.OrdinalIgnoreCase);

            if (string.Equals(body.BodyId, SpaceFlightPhysicsWorld.PlanetaryMothershipHubId, StringComparison.OrdinalIgnoreCase))
            {
                Color baseAccent = new Color(0.24f, 0.96f, 0.88f);
                if (changed)
                {
                    var shipTex = LoadSpaceArt("Textures/UI/Ships/ship_anu_ark_planetary");
                    if (shipTex != null)
                    {
                        _atlasDetailsImg.style.backgroundImage = new StyleBackground(shipTex);
                        _atlasDetailsImg.style.backgroundSize = new StyleBackgroundSize(new BackgroundSize(BackgroundSizeType.Cover));
                    }
                    SetBorder(_atlasDetailsImg, 2f, baseAccent);
                }

                string baseBadge = en ? "CENTRAL BASE" : "BASE CENTRAL";
                _atlasDetailsBadge.text = baseBadge;
                _atlasDetailsBadge.style.width = Mathf.Max(78f, baseBadge.Length * 6.2f + 12f);
                _atlasDetailsBadge.style.color = baseAccent;
                _atlasDetailsBadge.style.backgroundColor = new Color(0.05f, 0.24f, 0.26f, 0.92f);
                SetBorder(_atlasDetailsBadge, 1f, baseAccent);
                _atlasDetailsName.text = en ? "Planetary Mothership" : "Nave-Mãe Planetária";
                _atlasDetailsSub.text = en ? "Mobile Ark · Consolidate & Save XP" : "Arca Móvel · Consolida e Salva XP";

                long pendingXp = (_session?.PlayerSquad != null && _session.PlayerSquad.Count > 0)
                    ? PlanetDiscover.Core.Combat.SessionUnconsolidatedXpRules.GetUnconsolidatedXp(_session.PlayerSquad[0])
                    : 0L;
                int idxBase = 0;
                SetDetailRow(ref idxBase, en ? "Role" : "Função",
                    en ? "<color=#7CF0E0>Central Base & Checkpoint</color>" : "<color=#7CF0E0>Base Central & Checkpoint</color>");
                SetDetailRow(ref idxBase, en ? "Session XP" : "XP da sessão",
                    pendingXp > 0L
                        ? (en ? $"<color=#FFD866>+{pendingXp:N0} XP at risk (unsaved)</color>" : $"<color=#FFD866>+{pendingXp:N0} XP em risco (não salvo)</color>")
                        : (en ? "<color=#7CF0C8>All XP consolidated</color>" : "<color=#7CF0C8>Todo XP consolidado</color>"));
                SetDetailRow(ref idxBase, en ? "Status" : "Estado",
                    en ? "Roaming in orbital cruise" : "Vagando em órbita espacial");
                SetDetailRow(ref idxBase, en ? "Distance" : "Distância",
                    $"{UniverseStarMapRules.FormatDistance(alt, en)} · ETA {UniverseStarMapRules.FormatEta(d / cruise)}");
                for (int i = idxBase; i < _atlasDetailRows.Count; i++) _atlasDetailRows[i].Row.style.display = DisplayStyle.None;

                _atlasTravelBtn.text = engagedHere
                    ? (en ? "RETURNING TO BASE..." : "RETORNANDO À BASE...")
                    : (pendingXp > 0L
                        ? (en ? $"RETURN & SAVE +{pendingXp:N0} XP" : $"RETORNAR E SALVAR +{pendingXp:N0} XP")
                        : (en ? "RETURN TO MOTHERSHIP" : "RETORNAR À NAVE-MÃE"));
                _atlasTravelBtn.SetEnabled(!engagedHere);
                return;
            }

            if (StarMapAtlasRules.IsConfederatedCapitalPlanet(body.BodyId))
            {
                Color capAccent = AtlasGold;
                if (changed)
                {
                    var capTex = SpaceUniverseStarMapView.LoadConfederatedPlanetTexture()
                              ?? LoadSpaceArt("Textures/UI/SpaceCombat/hud_cosmic_planet_1");
                    if (capTex != null)
                    {
                        _atlasDetailsImg.style.backgroundImage = new StyleBackground(capTex);
                        _atlasDetailsImg.style.backgroundSize = new StyleBackgroundSize(new BackgroundSize(BackgroundSizeType.Cover));
                    }
                    SetBorder(_atlasDetailsImg, 2f, capAccent);
                }

                string capBadge = en ? "GALACTIC CAPITAL" : "CAPITAL GALÁCTICA";
                _atlasDetailsBadge.text = capBadge;
                _atlasDetailsBadge.style.width = Mathf.Max(92f, capBadge.Length * 6.2f + 12f);
                _atlasDetailsBadge.style.color = capAccent;
                _atlasDetailsBadge.style.backgroundColor = new Color(0.24f, 0.18f, 0.04f, 0.94f);
                SetBorder(_atlasDetailsBadge, 1f, capAccent);
                _atlasDetailsName.text = en ? AureaNexoWorldData.ConfederatedPlanetNameEn : AureaNexoWorldData.ConfederatedPlanetNamePt;
                _atlasDetailsSub.text = en ? "Aurea-Nexo · Ecumenopolis (Super-Earth)" : "Áurea-Nexo · Ecumenópole (Super-Terra)";

                int idxCap = 0;
                SetDetailRow(ref idxCap, en ? "Role" : "Função",
                    en ? "<color=#FFD866>Main City · 9 Districts & Safe Harbor</color>" : "<color=#FFD866>Cidade Principal · 9 Distritos & Porto Seguro</color>");
                SetDetailRow(ref idxCap, en ? "Districts" : "Serviços",
                    en ? "Forge · Exchange · Bank · Apothecary · Clans · Shipyard" : "Forja · Bolsa · Banco · Botica · Clãs · Estaleiro");
                SetDetailRow(ref idxCap, en ? "Threat" : "Ameaça",
                    en ? "<color=#7CF0C8>Protected Orbit · Confederated Fleet</color>" : "<color=#7CF0C8>Órbita Protegida · Frota Confederada</color>");
                SetDetailRow(ref idxCap, en ? "Distance" : "Distância",
                    $"{UniverseStarMapRules.FormatDistance(alt, en)} · ETA {UniverseStarMapRules.FormatEta(d / cruise)}");
                SetDetailRow(ref idxCap, en ? "Landing" : "Pouso",
                    en ? "<color=#7CF0E0>Docking clear [F] (Aurea-Nexo)</color>" : "<color=#7CF0E0>Pouso liberado [F] (Áurea-Nexo)</color>");
                for (int i = idxCap; i < _atlasDetailRows.Count; i++) _atlasDetailRows[i].Row.style.display = DisplayStyle.None;

                _atlasTravelBtn.text = engagedHere
                    ? (en ? "EN ROUTE TO CAPITAL..." : "A CAMINHO DA CAPITAL...")
                    : (en ? "TRAVEL TO CAPITAL" : "VIAJAR À CAPITAL");
                _atlasTravelBtn.SetEnabled(!engagedHere);
                return;
            }

            var e = StarMapAtlasRules.Describe(body.BodyId, body.Name, en);
            var node = _session?.Galaxy?.GetPlanet(body.BodyId);
            var conquest = _session?.PlanetConquest;
            var rec = conquest?.GetRecord(body.BodyId);
            bool conquered = rec != null && rec.IsConquered;
            bool firstBase = conquest != null && conquest.HasFirstBase && string.Equals(conquest.FirstBasePlanetId, body.BodyId, StringComparison.OrdinalIgnoreCase);
            int enemies = _flightCtrl != null ? _flightCtrl.CountAliveEnemiesNearPlanet(body.BodyId) : 0;
            bool canEnter = _flightCtrl != null && _flightCtrl.CanEnterPlanetNow(body.BodyId, out _);

            if (changed)
            {
                var tex = SpaceUniverseStarMapView.LoadPlanetTexture(body.VisualPlanetIndex);
                if (tex != null)
                {
                    _atlasDetailsImg.style.backgroundImage = new StyleBackground(tex);
                    _atlasDetailsImg.style.backgroundSize = new StyleBackgroundSize(new BackgroundSize(BackgroundSizeType.Cover));
                }
                Color sc = SectionColor(e.Section);
                SetBorder(_atlasDetailsImg, 2f, new Color(sc.r, sc.g, sc.b, 0.9f));
            }

            string badge = e.Section == StarMapSection.Story ? e.ChapterLabel
                : e.Section == StarMapSection.Secret ? (en ? "SECRET" : "SECRETO") : (en ? "EXPLORATION" : "EXPLORAÇÃO");
            Color bc = SectionColor(e.Section);
            _atlasDetailsBadge.text = badge;
            _atlasDetailsBadge.style.width = Mathf.Max(56f, badge.Length * 6.2f + 12f);
            _atlasDetailsBadge.style.color = bc;
            _atlasDetailsBadge.style.backgroundColor = new Color(bc.r * 0.22f, bc.g * 0.18f, bc.b * 0.10f, 0.9f);
            SetBorder(_atlasDetailsBadge, 1f, new Color(bc.r, bc.g, bc.b, 0.85f));
            _atlasDetailsName.text = e.DisplayName;
            string kind = node != null ? BiomeText(node.Biome, en) : GravityClassText(body.GravityClass, en);
            _atlasDetailsSub.text = string.IsNullOrEmpty(e.Subtitle) ? kind : $"{e.Subtitle} · {kind}";

            int idx = 0;
            SetDetailRow(ref idx, en ? "Recommended level" : "Nível recomendado",
                node != null ? (en ? $"Lv. {node.RequiredMinLevel}+" : $"Nv. {node.RequiredMinLevel}+") : (en ? "Free" : "Livre"));
            string threat = StarMapAtlasRules.ThreatText(node != null ? node.DangerLevel : 0, enemies, en);
            string ships = enemies > 0
                ? (en ? $"<color=#FF7A82>{enemies} ships in orbit</color>" : $"<color=#FF7A82>{enemies} naves em órbita</color>")
                : (en ? "<color=#7CF0C8>orbit clear</color>" : "<color=#7CF0C8>órbita limpa</color>");
            SetDetailRow(ref idx, en ? "Threat" : "Ameaça", $"{threat} · {ships}");
            string owner = firstBase ? (en ? "<color=#FFD866>Your 1st base</color>" : "<color=#FFD866>Sua 1ª base</color>")
                : conquered ? (en ? "<color=#7CF0E0>Your colony</color>" : "<color=#7CF0E0>Sua colônia</color>")
                : node != null ? FactionText(node.ControllingFaction, en) : (en ? "Free territory" : "Território livre");
            SetDetailRow(ref idx, en ? "Control" : "Domínio", owner);
            SetDetailRow(ref idx, en ? "Distance" : "Distância", $"{UniverseStarMapRules.FormatDistance(alt, en)} · ETA {UniverseStarMapRules.FormatEta(d / cruise)}");
            string guards = en ? e.GuardiansEn : e.GuardiansPt;
            if (!string.IsNullOrEmpty(guards)) SetDetailRow(ref idx, en ? "Guardians" : "Guardiões", guards);
            if (!canEnter) SetDetailRow(ref idx, en ? "Landing" : "Pouso", en ? "<color=#FF9A9A>Clear the orbit first</color>" : "<color=#FF9A9A>Limpe a órbita antes</color>");
            for (int i = idx; i < _atlasDetailRows.Count; i++) _atlasDetailRows[i].Row.style.display = DisplayStyle.None;

            _atlasTravelBtn.text = engagedHere ? (en ? "EN ROUTE..." : "A CAMINHO...") : (en ? "TRAVEL" : "VIAJAR");
            _atlasTravelBtn.SetEnabled(!engagedHere);
        }
    }
}
