using System;
using System.Collections.Generic;
using PlanetDiscover.Backend;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Core.SquadBattle;
using PlanetDiscover.Core.World;
using PlanetDiscover.Presentation.Input;
using PlanetDiscover.Presentation.SquadBattle;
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
        private readonly Dictionary<string, Label> _radarConquestLbls = new Dictionary<string, Label>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, Label> _radarEtaLbls = new Dictionary<string, Label>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, Label> _blackHoleRadarEtaLbls = new Dictionary<string, Label>(StringComparer.OrdinalIgnoreCase);
        private readonly List<AtlasListRow> _atlasRows = new List<AtlasListRow>(48);
        private readonly List<Button> _atlasChips = new List<Button>(4);
        private StarMapFilter _atlasFilter = StarMapFilter.All;
        private string _atlasSearch = "";
        private TextField _atlasSearchField;
        private Button _atlasScaleBtn;
        private Button _atlasArchonBaseBtn;
        private Label _atlasArchonBaseBtnLbl;
        private VisualElement _atlasDetails;
        private VisualElement _atlasDetailsImg;
        private Label _atlasDetailsBadge;
        private Label _atlasDetailsName;
        private Label _atlasDetailsSub;
        private Label _atlasDetailsEmpty;
        private VisualElement _atlasDetailsBody;
        private readonly List<(VisualElement Row, Label Key, Label Val)> _atlasDetailRows = new List<(VisualElement, Label, Label)>(8);
        private Button _atlasTravelBtn;
        private string _atlasDetailsId;
        private GameLanguage _atlasDetailsLang = (GameLanguage)(-1);
        private float _atlasDetailsTick;

        private static readonly Color AtlasGold = new Color(1.00f, 0.80f, 0.30f, 1f);
        private static readonly Color AtlasViolet = new Color(0.74f, 0.50f, 1.00f, 1f);
        private static readonly Color AtlasCyan = new Color(0.36f, 0.86f, 1.00f, 1f);

        private static readonly Color ConquestSiegeCol = new Color(1.00f, 0.28f, 0.30f, 1f);
        private static readonly Color ConquestFirstBaseCol = new Color(0.18f, 0.88f, 1.00f, 1f);
        private static readonly Color ConquestEmeraldGoldCol = new Color(0.32f, 0.92f, 0.56f, 1f);
        private static readonly Color ConquestGroundBattleCol = new Color(1.00f, 0.66f, 0.18f, 1f);
        private static readonly Color ConquestReadyLandingCol = new Color(0.14f, 0.98f, 0.84f, 1f);
        private static readonly Color ConquestOrbitClearedCol = new Color(0.46f, 0.74f, 1.00f, 1f);
        private static readonly Color ConquestContestedCol = new Color(0.58f, 0.66f, 0.76f, 1f);

        private static bool AtlasEnglish => !LocalizationCatalog.IsPortuguese(GameSettingsManager.CurrentLanguage);

        /// <summary>Resolve selo compacto, cor e estado de conquista planetária usando ConquestLocalization (7 idiomas, zero emoji).</summary>
        internal static bool TryResolveConquestBadge(
            PlanetConquestRecord rec,
            bool isUnderSiege,
            bool isRecommendedFirst,
            bool compact,
            out string badgeText,
            out Color badgeColor)
        {
            if (isUnderSiege)
            {
                badgeText = ConquestLocalization.T("modal.under_siege", "Sob Cerco", "Under Siege").ToUpperInvariant();
                badgeColor = ConquestSiegeCol;
                return true;
            }
            if (rec != null && rec.IsFirstBase)
            {
                badgeText = ConquestLocalization.T("conquest.first_base", "1ª Base", "1st Base").ToUpperInvariant();
                badgeColor = ConquestFirstBaseCol;
                return true;
            }
            if (rec != null && rec.IsConquered)
            {
                badgeText = ConquestLocalization.T("modal.conquered", "Conquistado", "Conquered").ToUpperInvariant();
                badgeColor = ConquestEmeraldGoldCol;
                return true;
            }
            if (rec != null && rec.Stage == PlanetConquestStage.GroundConquestBattle)
            {
                badgeText = ConquestLocalization.T("modal.ground_battle", "Batalha Terrestre", "Ground Battle").ToUpperInvariant();
                badgeColor = ConquestGroundBattleCol;
                return true;
            }
            if (rec != null && rec.Stage == PlanetConquestStage.ReadyForMothershipLanding)
            {
                badgeText = ConquestLocalization.T("modal.ready_landing", "Pronto para Pouso", "Ready for Landing").ToUpperInvariant();
                badgeColor = ConquestReadyLandingCol;
                return true;
            }
            if (rec != null && rec.OrbitCleared)
            {
                badgeText = compact
                    ? (AtlasEnglish ? "ORBIT CLEAR" : "ÓRBITA LIMPA")
                    : ConquestLocalization.T("modal.orbital_cleared", "Órbita Limpa", "Orbit Cleared");
                badgeColor = ConquestOrbitClearedCol;
                return true;
            }
            if (isRecommendedFirst)
            {
                badgeText = ConquestLocalization.T("conquest.first_base", "1ª Base", "1st Base").ToUpperInvariant();
                badgeColor = ConquestFirstBaseCol;
                return true;
            }
            if (rec != null && rec.Stage == PlanetConquestStage.OrbitalContested)
            {
                badgeText = compact
                    ? (AtlasEnglish ? "CONTESTED" : "CONTESTADA")
                    : ConquestLocalization.T("conquest.orbital_contested", "Órbita Contestada", "Orbital Contested");
                badgeColor = ConquestContestedCol;
                return true;
            }

            badgeText = "";
            badgeColor = ConquestContestedCol;
            return false;
        }

        internal static string FormatConquestStageDetails(PlanetConquestRecord rec, bool isUnderSiege, bool isRecommendedFirst)
        {
            if (isUnderSiege)
            {
                string alert = ConquestLocalization.T("modal.under_siege", "Sob Cerco", "Under Siege").ToUpperInvariant();
                string penalty = ConquestLocalization.T("conquest.siege_penalty", "Tributos em -50% até defender a colônia", "Tributes at -50% until defended");
                return $"<color=#FF4A52>{alert}</color> · {penalty}";
            }
            if (rec != null && rec.IsFirstBase)
                return $"<color=#2EE0FF>{ConquestLocalization.T("conquest.first_base", "1ª Base", "1st Base")}</color> · {ConquestLocalization.T("conquest.colony_active", "Colônia ativa", "Active colony")}";
            if (rec != null && rec.IsConquered)
                return $"<color=#52EB8F>{ConquestLocalization.T("modal.conquered", "Conquistado", "Conquered")}</color>";
            if (rec != null && rec.Stage == PlanetConquestStage.GroundConquestBattle)
                return $"<color=#FFA82E>{ConquestLocalization.T("modal.ground_battle", "Batalha Terrestre", "Ground Battle")}</color>";
            if (rec != null && rec.Stage == PlanetConquestStage.ReadyForMothershipLanding)
                return $"<color=#24FAD6>{ConquestLocalization.T("modal.ready_landing", "Pronto para Pouso", "Ready for Landing")}</color>";
            if (rec != null && rec.OrbitCleared)
                return $"<color=#75BDFF>{ConquestLocalization.T("modal.orbital_cleared", "Órbita Limpa", "Orbit Cleared")}</color>";
            if (isRecommendedFirst)
                return $"<color=#2EE0FF>{ConquestLocalization.T("conquest.first_base", "1ª Base", "1st Base")}</color>";
            if (rec != null && rec.Stage == PlanetConquestStage.OrbitalContested)
                return $"<color=#94A8C2>{ConquestLocalization.T("conquest.orbital_contested", "Órbita Contestada", "Orbital Contested")}</color>";
            return "";
        }

        private void ApplyConquestPillStyle(Label pill, string text, Color c, bool isUnderSiege)
        {
            if (pill == null) return;
            if (string.IsNullOrEmpty(text))
            {
                pill.style.display = DisplayStyle.None;
                return;
            }
            float pulse = isUnderSiege ? (0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 6.5f)) : 0f;
            Color textCol = isUnderSiege ? Color.Lerp(new Color(1.00f, 0.72f, 0.74f), Color.white, pulse) : c;
            Color bgCol = isUnderSiege
                ? Color.Lerp(new Color(0.36f, 0.04f, 0.06f, 0.94f), new Color(0.62f, 0.07f, 0.10f, 0.98f), pulse)
                : new Color(c.r * 0.20f, c.g * 0.18f, c.b * 0.18f, 0.92f);
            Color rimCol = isUnderSiege
                ? Color.Lerp(new Color(0.92f, 0.20f, 0.24f, 0.80f), new Color(1.00f, 0.36f, 0.38f, 1.00f), pulse)
                : new Color(c.r, c.g, c.b, 0.65f);

            pill.text = text;
            pill.style.color = textCol;
            pill.style.backgroundColor = bgCol;
            SetBorder(pill, 1f, rimCol);
            pill.style.display = DisplayStyle.Flex;
        }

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
            _blackHoleRadarEtaLbls.Clear();
            _radarEnemyLbls.Clear();
            _radarConquestLbls.Clear();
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
                    Color rowBg = isCentralBase ? new Color(0.039f, 0.047f, 0.047f, 0.96f) : new Color(0.055f, 0.051f, 0.039f, 0.96f);
                    var rowBtn = AtlasRowButton(rowBg, new Color(accent.r, accent.g, accent.b, 0.72f), isCentralBase ? "sa-row--hub" : "sa-row--capital");
                    rowBtn.name = "SpaceRadarHub_" + hubId;

                    string badgeLabel = isCentralBase ? "BASE" : (isConfedPlanet ? "CAPITAL" : "HUB");
                    rowBtn.Add(AtlasBadge(badgeLabel, accent, isConfedPlanet ? 46f : 38f));
                    string facIconPath = isCentralBase
                        ? "Textures/UI/SpaceCombat/Icons/icon_faction_anu"
                        : "Textures/UI/SpaceCombat/Icons/icon_faction_confederated";
                    var facIcon = CosmicUi.CreateInlineImageIcon(facIconPath, 14f, "atlas_hub_fac_icon");
                    if (facIcon != null)
                    {
                        facIcon.style.marginRight = 4;
                        facIcon.style.flexShrink = 0;
                        rowBtn.Add(facIcon);
                    }

                    var thumb = new VisualElement();
                    thumb.pickingMode = PickingMode.Ignore;
                    thumb.style.width = 20; thumb.style.height = 20; thumb.style.flexShrink = 0; thumb.style.marginRight = 5;
                    SetRadius(thumb, 10);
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
                        ? (en ? "Central Base · Save XP" : "Base Central · Salva XP")
                        : (isConfedPlanet
                            ? (en ? "Aurea-Nexo · Main City · Safe Harbor" : "Áurea-Nexo · Cidade Principal · Porto Seguro")
                            : (en ? "Orbital Capital · Safe Harbor" : "Capital Orbital · Porto Seguro"));

                    var col = new VisualElement();
                    col.pickingMode = PickingMode.Ignore;
                    col.style.flexGrow = 1; col.style.flexShrink = 1; col.style.minWidth = 0;
                    col.style.flexDirection = FlexDirection.Column;
                    col.style.justifyContent = Justify.Center;

                    var titleRow = new VisualElement();
                    titleRow.pickingMode = PickingMode.Ignore;
                    titleRow.style.flexDirection = FlexDirection.Row;
                    titleRow.style.alignItems = Align.Center;
                    titleRow.style.minWidth = 0;
                    var nameLbl = AtlasNameLabel(hubTitle, isCentralBase ? new Color(0.68f, 1.00f, 0.94f) : new Color(1.00f, 0.90f, 0.56f));
                    titleRow.Add(nameLbl);
                    col.Add(titleRow);

                    var subRow = new VisualElement();
                    subRow.pickingMode = PickingMode.Ignore;
                    subRow.style.flexDirection = FlexDirection.Row;
                    subRow.style.alignItems = Align.Center;
                    subRow.style.minWidth = 0;
                    var subLbl = AtlasSubLabel(hubSub, new Color(0.70f, 0.88f, 0.96f));
                    subLbl.style.flexGrow = 1;
                    subRow.Add(subLbl);

                    var statusBadge = new Label("");
                    statusBadge.pickingMode = PickingMode.Ignore;
                    statusBadge.style.fontSize = 8.5f;
                    statusBadge.style.unityFontStyleAndWeight = FontStyle.Bold;
                    statusBadge.style.color = new Color(1.00f, 0.88f, 0.42f);
                    statusBadge.style.backgroundColor = new Color(0.24f, 0.16f, 0.03f, 0.94f);
                    statusBadge.style.paddingLeft = 4; statusBadge.style.paddingRight = 4;
                    statusBadge.style.paddingTop = 0; statusBadge.style.paddingBottom = 0;
                    statusBadge.style.marginLeft = 4; statusBadge.style.marginRight = 0;
                    statusBadge.style.marginTop = 1; statusBadge.style.marginBottom = 0;
                    statusBadge.style.height = 15; statusBadge.style.flexShrink = 0;
                    statusBadge.style.whiteSpace = WhiteSpace.NoWrap;
                    statusBadge.style.unityTextAlign = TextAnchor.MiddleCenter;
                    SetRadius(statusBadge, 7);
                    SetBorder(statusBadge, 1f, new Color(1.00f, 0.78f, 0.30f, 0.55f));
                    statusBadge.style.display = DisplayStyle.None;
                    subRow.Add(statusBadge);
                    col.Add(subRow);
                    rowBtn.Add(col);

                    var distCol = new VisualElement();
                    distCol.pickingMode = PickingMode.Ignore;
                    distCol.style.flexShrink = 0;
                    distCol.style.alignItems = Align.FlexEnd;
                    distCol.style.justifyContent = Justify.Center;
                    distCol.style.marginLeft = 4;
                    var distLbl = AtlasDistLabel(new Color(0.76f, 0.98f, 0.94f));
                    var etaLbl = AtlasDistLabel(new Color(0.56f, 0.78f, 0.86f));
                    etaLbl.style.fontSize = 9f;
                    etaLbl.style.unityFontStyleAndWeight = FontStyle.Normal;
                    etaLbl.style.marginTop = 1;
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
                        var rowBtn = AtlasRowButton(new Color(0.055f, 0.047f, 0.035f, 0.94f), new Color(AtlasGold.r, AtlasGold.g, AtlasGold.b, 0.68f), "sa-row--waypoint");
                        rowBtn.name = "SpaceRadarWaypoint_" + wpId;
                        rowBtn.Add(AtlasBadge(wpBadge, AtlasGold, 38f));

                        var col = new VisualElement();
                        col.pickingMode = PickingMode.Ignore;
                        col.style.flexGrow = 1; col.style.flexShrink = 1; col.style.minWidth = 0;
                        col.style.flexDirection = FlexDirection.Column;
                        col.style.justifyContent = Justify.Center;
                        var nameLbl = AtlasNameLabel(wpName, new Color(1.00f, 0.90f, 0.52f));
                        col.Add(nameLbl);
                        if (!string.IsNullOrEmpty(wpSub))
                            col.Add(AtlasSubLabel(wpSub, new Color(0.72f, 0.86f, 0.96f)));
                        rowBtn.Add(col);

                        var distCol = new VisualElement();
                        distCol.pickingMode = PickingMode.Ignore;
                        distCol.style.flexShrink = 0;
                        distCol.style.alignItems = Align.FlexEnd;
                        distCol.style.justifyContent = Justify.Center;
                        distCol.style.marginLeft = 4;
                        var distLbl = AtlasDistLabel(new Color(1.00f, 0.88f, 0.52f));
                        var etaLbl = AtlasDistLabel(new Color(0.68f, 0.78f, 0.88f));
                        etaLbl.style.fontSize = 9f;
                        etaLbl.style.unityFontStyleAndWeight = FontStyle.Normal;
                        etaLbl.style.marginTop = 1;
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
                    var rowBtn = AtlasRowButton(new Color(0.051f, 0.039f, 0.055f, 0.94f), new Color(0.86f, 0.24f, 0.56f, 0.55f), "sa-row--blackhole");
                    rowBtn.name = $"SpaceRadarBlackHole_{bhId}";
                    rowBtn.Add(AtlasDot(new Color(0f, 0f, 0f, 1f), new Color(1.00f, 0.55f, 0.82f, 1f)));
                    string bhRawName = bh.Name ?? string.Empty;
                    string bhCleanName = !en
                        ? bhRawName.Replace(" (Singularidade)", "").Replace(" (Quasar)", "")
                        : bhRawName;
                    var nameLbl = AtlasNameLabel(bhCleanName, new Color(1.00f, 0.72f, 0.88f));
                    var col = new VisualElement();
                    col.pickingMode = PickingMode.Ignore;
                    col.style.flexGrow = 1; col.style.flexShrink = 1; col.style.minWidth = 0;
                    col.Add(nameLbl);
                    rowBtn.Add(col);
                    var distCol = new VisualElement();
                    distCol.pickingMode = PickingMode.Ignore;
                    distCol.style.flexShrink = 0;
                    distCol.style.alignItems = Align.FlexEnd;
                    distCol.style.justifyContent = Justify.Center;
                    distCol.style.marginLeft = 4;
                    var distLbl = AtlasDistLabel(new Color(1.00f, 0.82f, 0.48f));
                    var etaLbl = AtlasDistLabel(new Color(0.76f, 0.62f, 0.72f));
                    etaLbl.style.fontSize = 9f;
                    etaLbl.style.unityFontStyleAndWeight = FontStyle.Normal;
                    etaLbl.style.marginTop = 1;
                    distCol.Add(distLbl);
                    distCol.Add(etaLbl);
                    rowBtn.Add(distCol);
                    rowBtn.clicked += () =>
                    {
                        UIInputBlocker.SwallowPointer();
                        _flightCtrl?.TryWarpToBlackHoleFromRadar(bhId);
                        if (_starMapExpandedOpen) SetStarMapExpanded(false);
                        RefreshNow();
                    };
                    _radarList.Add(rowBtn);
                    _blackHoleRadarRows[bhId] = (rowBtn, distLbl);
                    _blackHoleRadarEtaLbls[bhId] = etaLbl;
                    _atlasRows.Add(new AtlasListRow { Element = rowBtn, Section = (StarMapSection)99, Name = bh.Name, Sub = "", Chapter = "", Searchable = true });
                }
            }

            if (_radarTitle != null)
            {
                int visiblePlanets = planetCount - (secretTotal - secretFound);
                int anomalyCount = pw.BlackHoles != null ? pw.BlackHoles.Count : 0;
                float headerW = _radarTitle.parent != null ? _radarTitle.parent.resolvedStyle.width : 0f;
                bool compactHeader = float.IsNaN(headerW) || headerW <= 10f || headerW <= 320f;
                _radarTitle.text = FormatAtlasHeaderTitle(visiblePlanets, anomalyCount, compactHeader, en);
                _radarTitle.tooltip = FormatAtlasHeaderTitle(visiblePlanets, anomalyCount, compact: false, en);
                _radarTitle.style.paddingLeft = compactHeader ? 10f : 16f;
                _radarTitle.style.paddingRight = 0f;
                _radarTitle.style.marginRight = compactHeader ? 2f : 4f;
                _radarTitle.style.fontSize = compactHeader ? 9.5f : 10f;
            }

            ApplyAtlasListFilter();
            UpdateRadarDistances();
        }

        public static string FormatAtlasHeaderTitle(int visiblePlanets, int anomalyCount, bool compact, bool en)
        {
            if (compact)
                return $"ATLAS · {visiblePlanets}P · {anomalyCount}A";
            return en
                ? $"ATLAS · {visiblePlanets} PLANETS · {anomalyCount} ANOM."
                : $"ATLAS · {visiblePlanets} PLANETAS · {anomalyCount} ANOM.";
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
            row.style.marginTop = 9;
            row.style.marginBottom = 5;
            var l = new Label(title);
            l.pickingMode = PickingMode.Ignore;
            l.style.fontSize = 10.5f;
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
            n.style.fontSize = 10f;
            n.style.unityFontStyleAndWeight = FontStyle.Bold;
            n.style.color = new Color(c.r, c.g, c.b, 0.85f);
            n.style.whiteSpace = WhiteSpace.NoWrap;
            n.style.flexShrink = 0;
            n.style.paddingLeft = 0; n.style.paddingRight = 2;
            row.Add(n);
            return row;
        }

        private Button AtlasRowButton(Color bg, Color rim, string variantClass = null)
        {
            var rowBtn = new Button();
            rowBtn.focusable = false;
            rowBtn.AddToClassList("sa-row-btn");
            rowBtn.AddToClassList("pd-has-art-bg");
            if (!string.IsNullOrEmpty(variantClass))
                rowBtn.AddToClassList(variantClass);
            UIInputBlocker.AllowFreeCursorModifierClicks(rowBtn);
            rowBtn.style.flexDirection = FlexDirection.Row;
            rowBtn.style.alignItems = Align.Center;
            rowBtn.style.flexShrink = 0;
            if (_starAtlasModalStyleSheet != null)
            {
                ClearInlineButtonBoxColors(rowBtn);
            }
            else
            {
                rowBtn.style.minHeight = 44;
                rowBtn.style.marginTop = 0; rowBtn.style.marginLeft = 0; rowBtn.style.marginRight = 0; rowBtn.style.marginBottom = 5;
                rowBtn.style.paddingLeft = 7; rowBtn.style.paddingRight = 7; rowBtn.style.paddingTop = 5; rowBtn.style.paddingBottom = 5;
                SetRadius(rowBtn, 6);
                rowBtn.style.backgroundColor = bg;
                SetBorder(rowBtn, 1f, rim);
            }
            return rowBtn;
        }

        private static Label AtlasNameLabel(string text, Color c)
        {
            var l = new Label(text);
            l.pickingMode = PickingMode.Ignore;
            l.style.fontSize = 11.5f;
            l.style.unityFontStyleAndWeight = FontStyle.Bold;
            l.style.color = c;
            l.style.flexShrink = 1;
            l.style.minWidth = 0;
            l.style.whiteSpace = WhiteSpace.NoWrap;
            l.style.overflow = Overflow.Hidden;
            l.style.textOverflow = TextOverflow.Ellipsis;
            l.style.paddingLeft = 0; l.style.paddingRight = 0; l.style.paddingTop = 0; l.style.paddingBottom = 0;
            l.style.marginLeft = 0; l.style.marginRight = 0; l.style.marginTop = 0; l.style.marginBottom = 0;
            return l;
        }

        private static Label AtlasSubLabel(string text, Color c)
        {
            var l = AtlasNameLabel(text, c);
            l.style.fontSize = 9.5f;
            l.style.unityFontStyleAndWeight = FontStyle.Normal;
            l.style.marginTop = 2;
            return l;
        }

        private static Label AtlasDistLabel(Color c)
        {
            var l = new Label("--");
            l.pickingMode = PickingMode.Ignore;
            l.style.fontSize = 10.5f;
            l.style.unityFontStyleAndWeight = FontStyle.Bold;
            l.style.color = c;
            l.style.width = 64;
            l.style.flexShrink = 0;
            l.style.whiteSpace = WhiteSpace.NoWrap;
            l.style.overflow = Overflow.Hidden;
            l.style.textOverflow = TextOverflow.Ellipsis;
            l.style.unityTextAlign = TextAnchor.MiddleRight;
            l.style.paddingLeft = 0; l.style.paddingRight = 0; l.style.marginLeft = 0; l.style.marginRight = 0;
            return l;
        }

        private static Label AtlasBadge(string text, Color c, float minWidth = 38f)
        {
            var b = new Label(text);
            b.pickingMode = PickingMode.Ignore;
            b.style.fontSize = 8.5f;
            b.style.unityFontStyleAndWeight = FontStyle.Bold;
            b.style.color = c;
            b.style.unityTextAlign = TextAnchor.MiddleCenter;
            b.style.width = StyleKeyword.Auto;
            b.style.minWidth = Mathf.Max(38f, minWidth);
            b.style.height = 17;
            b.style.flexShrink = 0;
            b.style.whiteSpace = WhiteSpace.NoWrap;
            b.style.marginLeft = 0; b.style.marginRight = 5; b.style.marginTop = 0; b.style.marginBottom = 0;
            b.style.paddingLeft = 4; b.style.paddingRight = 4; b.style.paddingTop = 0; b.style.paddingBottom = 0;
            b.style.backgroundColor = new Color(c.r * 0.22f, c.g * 0.18f, c.b * 0.10f, 0.9f);
            SetRadius(b, 4);
            SetBorder(b, 1f, new Color(c.r, c.g, c.b, 0.85f));
            return b;
        }

        private static VisualElement AtlasDot(Color fill, Color rim)
        {
            var d = new VisualElement();
            d.pickingMode = PickingMode.Ignore;
            d.style.width = 14; d.style.height = 14; d.style.flexShrink = 0;
            d.style.marginRight = 6;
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
            d.style.marginRight = 5;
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
            string variantClass = isFirstBase || recommendedFirst ? "sa-row--first-base"
                : conquered ? "sa-row--conquered"
                : e.Section == StarMapSection.Secret ? "sa-row--secret"
                : null;
            Color bg = isFirstBase || recommendedFirst ? new Color(0.055f, 0.051f, 0.039f, 0.94f)
                : conquered ? new Color(0.039f, 0.047f, 0.047f, 0.94f)
                : e.Section == StarMapSection.Secret ? new Color(0.047f, 0.039f, 0.055f, 0.94f)
                : new Color(0.039f, 0.039f, 0.047f, 0.94f);
            var rowBtn = AtlasRowButton(bg, new Color(0.24f, 0.56f, 0.80f, 0.35f), variantClass);
            rowBtn.name = "SpaceRadarPlanet_" + bodyId;

            if (e.Section == StarMapSection.Story)
                rowBtn.Add(AtlasBadge(e.ChapterLabel, AtlasGold, 38f));
            else if (e.Section == StarMapSection.Secret)
                rowBtn.Add(AtlasBadge(en ? "SECRET" : "SECRETO", AtlasViolet, 38f));
            rowBtn.Add(AtlasPlanetThumb(b.VisualPlanetIndex, secCol, 20f));

            var col = new VisualElement();
            col.pickingMode = PickingMode.Ignore;
            col.style.flexGrow = 1; col.style.flexShrink = 1; col.style.minWidth = 0;
            col.style.flexDirection = FlexDirection.Column;
            col.style.justifyContent = Justify.Center;

            var titleRow = new VisualElement();
            titleRow.pickingMode = PickingMode.Ignore;
            titleRow.style.flexDirection = FlexDirection.Row;
            titleRow.style.alignItems = Align.Center;
            titleRow.style.minWidth = 0;
            var nameLbl = AtlasNameLabel(e.DisplayName, isFirstBase || recommendedFirst ? new Color(1.00f, 0.88f, 0.46f) : (conquered ? new Color(0.50f, 0.98f, 0.90f) : Color.white));
            titleRow.Add(nameLbl);

            var enemy = new Label("");
            enemy.pickingMode = PickingMode.Ignore;
            enemy.style.fontSize = 8.5f;
            enemy.style.unityFontStyleAndWeight = FontStyle.Bold;
            enemy.style.color = new Color(1.00f, 0.58f, 0.62f);
            enemy.style.backgroundColor = new Color(0.30f, 0.05f, 0.08f, 0.92f);
            enemy.style.paddingLeft = 4; enemy.style.paddingRight = 4;
            enemy.style.paddingTop = 0; enemy.style.paddingBottom = 0;
            enemy.style.marginLeft = 4; enemy.style.marginRight = 0;
            enemy.style.marginTop = 0; enemy.style.marginBottom = 0;
            enemy.style.height = 15; enemy.style.flexShrink = 0;
            enemy.style.whiteSpace = WhiteSpace.NoWrap;
            enemy.style.unityTextAlign = TextAnchor.MiddleCenter;
            SetRadius(enemy, 7);
            SetBorder(enemy, 1f, new Color(1.00f, 0.36f, 0.42f, 0.55f));
            enemy.style.display = DisplayStyle.None;
            titleRow.Add(enemy);

            col.Add(titleRow);
            string sub = e.Subtitle;
            if (isFirstBase) sub = string.IsNullOrEmpty(sub) ? (en ? "Your 1st base" : "Sua 1ª base") : sub + (en ? " · 1st base" : " · 1ª base");
            else if (recommendedFirst) sub = string.IsNullOrEmpty(sub) ? (en ? "Recommended 1st base" : "1ª base recomendada") : sub + (en ? " · 1st base" : " · 1ª base");
            else if (conquered) sub = string.IsNullOrEmpty(sub) ? (en ? "Your colony" : "Sua colônia") : sub + (en ? " · colony" : " · colônia");

            var subRow = new VisualElement();
            subRow.pickingMode = PickingMode.Ignore;
            subRow.style.flexDirection = FlexDirection.Row;
            subRow.style.alignItems = Align.Center;
            subRow.style.minWidth = 0;
            if (!string.IsNullOrEmpty(sub))
            {
                var subLbl = AtlasSubLabel(sub, new Color(0.62f, 0.78f, 0.95f));
                subLbl.style.flexGrow = 1;
                subRow.Add(subLbl);
            }

            var conquestPill = new Label("");
            conquestPill.pickingMode = PickingMode.Ignore;
            conquestPill.style.fontSize = 8f;
            conquestPill.style.unityFontStyleAndWeight = FontStyle.Bold;
            conquestPill.style.paddingLeft = 4; conquestPill.style.paddingRight = 4;
            conquestPill.style.paddingTop = 0; conquestPill.style.paddingBottom = 0;
            conquestPill.style.marginLeft = 4; conquestPill.style.marginRight = 0;
            conquestPill.style.marginTop = 1; conquestPill.style.marginBottom = 0;
            conquestPill.style.height = 14; conquestPill.style.flexShrink = 0;
            conquestPill.style.maxWidth = 108;
            conquestPill.style.overflow = Overflow.Hidden;
            conquestPill.style.textOverflow = TextOverflow.Ellipsis;
            conquestPill.style.whiteSpace = WhiteSpace.NoWrap;
            conquestPill.style.unityTextAlign = TextAnchor.MiddleCenter;
            SetRadius(conquestPill, 4);
            conquestPill.style.display = DisplayStyle.None;
            var initRec = _session?.PlanetConquest?.GetRecord(bodyId);
            bool initSiege = _session?.PlanetConquest != null && _session.PlanetConquest.IsPlanetUnderSiege(bodyId);
            if (TryResolveConquestBadge(initRec, initSiege, recommendedFirst, compact: true, out string initText, out Color initCol))
                ApplyConquestPillStyle(conquestPill, initText, initCol, initSiege);
            subRow.Add(conquestPill);
            col.Add(subRow);
            rowBtn.Add(col);

            var distCol = new VisualElement();
            distCol.pickingMode = PickingMode.Ignore;
            distCol.style.flexShrink = 0;
            distCol.style.alignItems = Align.FlexEnd;
            distCol.style.justifyContent = Justify.Center;
            distCol.style.marginLeft = 4;
            var distLbl = AtlasDistLabel(new Color(0.78f, 0.90f, 1.00f));
            var etaLbl = AtlasDistLabel(new Color(0.56f, 0.72f, 0.90f));
            etaLbl.style.fontSize = 9f;
            etaLbl.style.unityFontStyleAndWeight = FontStyle.Normal;
            etaLbl.style.marginTop = 1;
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
            _radarConquestLbls[bodyId] = conquestPill;
            _radarEtaLbls[bodyId] = etaLbl;
            return rowBtn;
        }

        private static VisualElement BuildSecretPlaceholderRow(bool en)
        {
            var row = new VisualElement();
            row.pickingMode = PickingMode.Position;
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;
            row.style.minHeight = 42;
            row.style.flexShrink = 0;
            row.style.marginBottom = 5;
            row.style.paddingLeft = 9; row.style.paddingRight = 9; row.style.paddingTop = 6; row.style.paddingBottom = 6;
            SetRadius(row, 6);
            row.style.backgroundColor = new Color(0.045f, 0.045f, 0.052f, 0.92f);
            SetBorder(row, 1f, new Color(AtlasViolet.r, AtlasViolet.g, AtlasViolet.b, 0.40f));
            row.tooltip = StarMapAtlasRules.SecretHint(en);

            var sil = new VisualElement();
            sil.pickingMode = PickingMode.Ignore;
            sil.style.width = 24; sil.style.height = 24; sil.style.flexShrink = 0; sil.style.marginRight = 8;
            sil.style.backgroundColor = new Color(0f, 0f, 0f, 1f);
            SetRadius(sil, 12);
            SetBorder(sil, 1.5f, new Color(AtlasViolet.r, AtlasViolet.g, AtlasViolet.b, 0.75f));
            sil.style.alignItems = Align.Center; sil.style.justifyContent = Justify.Center;
            var q = new Label("?");
            q.pickingMode = PickingMode.Ignore;
            q.style.fontSize = 12; q.style.unityFontStyleAndWeight = FontStyle.Bold;
            q.style.unityTextAlign = TextAnchor.MiddleCenter;
            q.style.color = new Color(0.84f, 0.70f, 1.00f);
            q.style.paddingLeft = 0; q.style.paddingRight = 0; q.style.paddingTop = 0; q.style.paddingBottom = 0;
            q.style.marginLeft = 0; q.style.marginRight = 0; q.style.marginTop = 0; q.style.marginBottom = 0;
            sil.Add(q);
            row.Add(sil);

            var col = new VisualElement();
            col.pickingMode = PickingMode.Ignore;
            col.style.flexGrow = 1; col.style.flexShrink = 1; col.style.minWidth = 0;
            col.style.justifyContent = Justify.Center;
            var secretTitle = AtlasNameLabel(StarMapAtlasRules.SecretPlaceholderName(en), new Color(0.82f, 0.68f, 1.00f));
            secretTitle.style.fontSize = 11.5f;
            col.Add(secretTitle);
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

        private static float ComputeAtlasEtaSeconds(SpaceFlightPhysicsWorld pw, CelestialBodyPhysicsState body, float dist3D, float cruiseSpeed)
        {
            if (pw == null || body == null) return 0f;
            float arrivalR = SpaceAutopilotRules.ComputeArrivalRadius(body.DockingOrbitRadius, body.SurfaceRadius);
            float effectiveSpeed = cruiseSpeed;
            if (dist3D > 1e-3f)
            {
                CosmicVec3 toT = body.Position - pw.Ship.Position;
                float shipRadial = CosmicQuat.Dot(pw.Ship.Velocity, toT * (1f / dist3D));
                if (shipRadial > effectiveSpeed) effectiveSpeed = shipRadial;
            }
            return SpaceAutopilotRules.ComputeRelativeClosingEtaSeconds(
                pw.Ship.Position, body.Position, body.Velocity, arrivalR, effectiveSpeed);
        }

        private static float ComputeBlackHoleEtaSeconds(SpaceFlightPhysicsWorld pw, BlackHolePhysicsBody bh, float dist3D, float cruiseSpeed)
        {
            if (pw == null || bh == null) return 0f;
            float safeRim = Mathf.Max(bh.NoEscapeCaptureRadius, bh.AccretionOuterRadius) * 1.15f;
            if (safeRim <= 0f) safeRim = bh.EventHorizonRadius * 2f;
            float effectiveSpeed = cruiseSpeed;
            if (dist3D > 1e-3f)
            {
                CosmicVec3 toT = bh.Position - pw.Ship.Position;
                float shipRadial = CosmicQuat.Dot(pw.Ship.Velocity, toT * (1f / dist3D));
                if (shipRadial > effectiveSpeed) effectiveSpeed = shipRadial;
            }
            return SpaceAutopilotRules.ComputeRelativeClosingEtaSeconds(
                pw.Ship.Position, bh.Position, bh.Velocity, safeRim, effectiveSpeed);
        }

        private static string FormatEtaSafe(float eta)
        {
            return float.IsInfinity(eta) || float.IsNaN(eta) ? "--" : UniverseStarMapRules.FormatEta(eta);
        }

        private static string FormatAtlasDecimal(double value, string fmt, bool en)
        {
            string s = value.ToString(fmt, System.Globalization.CultureInfo.InvariantCulture);
            return en ? s : s.Replace('.', ',');
        }

        private void UpdateRadarDistances()
        {
            if (_flightCtrl?.PhysicsWorld == null) return;
            var pw = _flightCtrl.PhysicsWorld;
            string selId = pw.SelectedTargetBodyId;
            var lang = GameSettingsManager.CurrentLanguage;
            bool en = AtlasEnglish;
            bool hasUss = _starAtlasModalStyleSheet != null;
            float cruiseV = Mathf.Max(1f, pw.Ship.MaxNormalSpeed * Mathf.Max(0.15f, pw.Ship.SpeedLimiterRatio));

            var conquestMgr = _session?.PlanetConquest;
            bool hasFirstBaseMgr = conquestMgr != null && conquestMgr.HasFirstBase;
            for (int i = 0; i < pw.Bodies.Count; i++)
            {
                var b = pw.Bodies[i];
                if (b == null || b.IsStar) continue;
                if (!_radarRows.TryGetValue(b.BodyId, out var entry)) continue;

                float d = CosmicVec3.Distance(pw.Ship.Position, b.Position);
                float alt = Mathf.Max(0f, PlanetOrbitZoneRules.Altitude(d, b.SurfaceRadius));
                entry.DistLbl.text = UniverseStarMapRules.FormatDistance(alt, en);
                if (_radarEtaLbls.TryGetValue(b.BodyId, out var etaLbl))
                    etaLbl.text = "ETA " + FormatEtaSafe(ComputeAtlasEtaSeconds(pw, b, d, cruiseV));
                if (_radarEnemyLbls.TryGetValue(b.BodyId, out var enemyLbl))
                {
                    int n = _flightCtrl.CountAliveEnemiesNearPlanet(b.BodyId);
                    enemyLbl.style.display = n > 0 ? DisplayStyle.Flex : DisplayStyle.None;
                    if (n > 0)
                        enemyLbl.text = en
                            ? (n == 1 ? "1 hostile" : $"{n} hostiles")
                            : (n == 1 ? "1 hostil" : $"{n} hostis");
                }
                if (_radarConquestLbls.TryGetValue(b.BodyId, out var conquestLbl))
                {
                    var rec = conquestMgr?.GetRecord(b.BodyId);
                    bool underSiege = conquestMgr != null && conquestMgr.IsPlanetUnderSiege(b.BodyId);
                    bool recFirst = !hasFirstBaseMgr && string.Equals(b.BodyId, PlanetConquestManager.RecommendedFirstBasePlanetId, StringComparison.OrdinalIgnoreCase);
                    if (TryResolveConquestBadge(rec, underSiege, recFirst, compact: true, out string cText, out Color cCol))
                        ApplyConquestPillStyle(conquestLbl, cText, cCol, underSiege);
                    else
                        conquestLbl.style.display = DisplayStyle.None;
                }

                bool selected = string.Equals(b.BodyId, selId, StringComparison.OrdinalIgnoreCase);
                if (hasUss)
                {
                    entry.RowBtn.EnableInClassList("sa-row--selected", selected);
                }
                else
                {
                    Color borderCol = selected ? new Color(1.00f, 0.82f, 0.26f, 0.96f) : new Color(0.24f, 0.56f, 0.80f, 0.35f);
                    SetBorder(entry.RowBtn, selected ? 1.8f : 1.0f, borderCol);
                }

                if (TerraNovaOrbitalEntryRules.IsTerraNovaPlanetId(b.BodyId))
                    ApplyTerraNovaRadarGate(entry.RowBtn, entry.NameLbl, b.BodyId, b.Name, selected);
            }

            if (pw.OrbitalHubs != null)
            {
                long pendingXp = (_session?.PlayerSquad != null && _session.PlayerSquad.Count > 0 && _session.PlayerSquad[0] != null)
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
                        etaLbl.text = "ETA " + FormatEtaSafe(ComputeAtlasEtaSeconds(pw, h, d, cruiseV));
                    if (_radarEnemyLbls.TryGetValue(h.BodyId, out var statusLbl))
                    {
                        bool isCentralBase = string.Equals(h.BodyId, SpaceFlightPhysicsWorld.PlanetaryMothershipHubId, StringComparison.OrdinalIgnoreCase);
                        bool showPending = isCentralBase && pendingXp > 0L;
                        statusLbl.style.display = showPending ? DisplayStyle.Flex : DisplayStyle.None;
                        if (showPending)
                            statusLbl.text = $"+{SpaceUniverseStarMapView.FormatLocaleInteger(pendingXp, lang)} XP";
                    }

                    bool selected = string.Equals(h.BodyId, selId, StringComparison.OrdinalIgnoreCase);
                    if (hasUss)
                    {
                        entry.RowBtn.EnableInClassList("sa-row--selected", selected);
                    }
                    else
                    {
                        bool isCentral = string.Equals(h.BodyId, SpaceFlightPhysicsWorld.PlanetaryMothershipHubId, StringComparison.OrdinalIgnoreCase);
                        Color baseBorder = isCentral ? new Color(0.24f, 0.96f, 0.88f, 0.72f) : new Color(1.00f, 0.80f, 0.30f, 0.55f);
                        SetBorder(entry.RowBtn, selected ? 2.0f : 1.1f, selected ? new Color(1.00f, 0.88f, 0.36f, 0.98f) : baseBorder);
                    }
                }
            }

            for (int i = 0; i < pw.BlackHoles.Count; i++)
            {
                var bh = pw.BlackHoles[i];
                if (bh == null) continue;
                if (!_blackHoleRadarRows.TryGetValue(bh.BodyId, out var entry)) continue;
                float d = CosmicVec3.Distance(pw.Ship.Position, bh.Position);
                entry.DistLbl.text = UniverseStarMapRules.FormatDistance(d, en);
                if (_blackHoleRadarEtaLbls.TryGetValue(bh.BodyId, out var bhEtaLbl))
                    bhEtaLbl.text = "ETA " + FormatEtaSafe(ComputeBlackHoleEtaSeconds(pw, bh, d, cruiseV));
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
                        etaLbl.text = "ETA " + FormatEtaSafe(ComputeAtlasEtaSeconds(pw, anchor, d, cruiseV));
                    bool selected = string.Equals(wp.AnchorBodyId, selId, StringComparison.OrdinalIgnoreCase)
                        || string.Equals(wp.WaypointId, selId, StringComparison.OrdinalIgnoreCase);
                    if (hasUss)
                    {
                        entry.RowBtn.EnableInClassList("sa-row--selected", selected);
                    }
                    else
                    {
                        SetBorder(entry.RowBtn, selected ? 1.8f : 1.0f,
                            selected ? new Color(1.00f, 0.82f, 0.26f, 0.96f) : new Color(0.24f, 0.56f, 0.80f, 0.35f));
                    }
                }
            }
        }

        // ============================ BUSCA · FILTROS · PAINEL DO PLANETA ============================

        private static void StyleAtlasSearchInput(VisualElement input, bool hasUss = false)
        {
            if (input == null) return;
            input.style.unityTextAlign = TextAnchor.MiddleLeft;
            if (hasUss) return;
            input.style.minHeight = 34;
            input.style.height = 34;
            input.style.paddingTop = 0;
            input.style.paddingBottom = 0;
            input.style.paddingLeft = 12;
            input.style.paddingRight = 12;
            input.style.marginTop = 0;
            input.style.marginBottom = 0;
            input.style.marginLeft = 0;
            input.style.marginRight = 0;
            input.style.backgroundColor = new Color(0f, 0f, 0f, 0.96f);
            SetBorder(input, 1f, new Color(0.28f, 0.74f, 0.94f, 0.44f));
            SetRadius(input, 6);
            input.style.color = new Color(0.91f, 0.96f, 1.00f);
            input.style.fontSize = 12.5f;
        }

        /// <summary>Monta a coluna lateral do mapa expandido: busca, filtros e painel do planeta selecionado.</summary>
        private void BuildAtlasSideControls(VisualElement side)
        {
            bool en = AtlasEnglish;
            bool hasUss = _starAtlasModalStyleSheet != null;
            _atlasSearchField = new TextField { name = "StarAtlasSearch" };
            _atlasSearchField.AddToClassList("sa-search");
            _atlasSearchField.style.flexShrink = 0;
            if (!hasUss)
            {
                _atlasSearchField.style.marginLeft = 0; _atlasSearchField.style.marginRight = 0; _atlasSearchField.style.marginTop = 0; _atlasSearchField.style.marginBottom = 7;
                _atlasSearchField.style.height = 34;
                _atlasSearchField.style.minHeight = 34;
            }
            _atlasSearchField.textEdition.placeholder = en ? "Search planet (name, chapter)..." : "Buscar planeta (nome, capítulo)...";
            var input = _atlasSearchField.Q(className: TextField.inputUssClassName);
            var baseInput = _atlasSearchField.Q(className: "unity-base-text-field__input");
            StyleAtlasSearchInput(input, hasUss);
            if (baseInput != null && baseInput != input)
                StyleAtlasSearchInput(baseInput, hasUss);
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
            chips.AddToClassList("sa-chips-row");
            chips.style.flexDirection = FlexDirection.Row;
            chips.style.flexWrap = Wrap.Wrap;
            chips.style.flexShrink = 0;
            if (!hasUss)
                chips.style.marginBottom = 7;
            side.Add(chips);
            _atlasChips.Clear();
            AddAtlasChip(chips, en ? "ALL" : "TODOS", StarMapFilter.All);
            AddAtlasChip(chips, en ? "STORY" : "HISTÓRIA", StarMapFilter.Story);
            AddAtlasChip(chips, en ? "EXPLORE" : "EXPLORAÇÃO", StarMapFilter.Exploration);
            AddAtlasChip(chips, en ? "MY BASES" : "MINHAS BASES", StarMapFilter.MyBases);
            RefreshAtlasChips();

            // Acesso rapido a Fortaleza Imperial Arconde (Scene_ArchonBase) com icone PNG real (zero emoji)
            _atlasArchonBaseBtn = new Button { name = "StarAtlasArchonBaseBtn", focusable = false };
            _atlasArchonBaseBtn.AddToClassList("pd-has-art-bg");
            UIInputBlocker.AllowFreeCursorModifierClicks(_atlasArchonBaseBtn);
            _atlasArchonBaseBtn.style.flexDirection = FlexDirection.Row;
            _atlasArchonBaseBtn.style.alignItems = Align.Center;
            _atlasArchonBaseBtn.style.justifyContent = Justify.Center;
            _atlasArchonBaseBtn.style.height = 26;
            _atlasArchonBaseBtn.style.flexShrink = 0;
            _atlasArchonBaseBtn.style.marginTop = 0;
            _atlasArchonBaseBtn.style.marginBottom = 7;
            _atlasArchonBaseBtn.style.marginLeft = 0;
            _atlasArchonBaseBtn.style.marginRight = 0;
            _atlasArchonBaseBtn.style.paddingLeft = 10;
            _atlasArchonBaseBtn.style.paddingRight = 10;
            _atlasArchonBaseBtn.style.paddingTop = 0;
            _atlasArchonBaseBtn.style.paddingBottom = 0;
            _atlasArchonBaseBtn.style.backgroundColor = new Color(0.14f, 0.03f, 0.05f, 0.94f);
            SetBorder(_atlasArchonBaseBtn, 1f, new Color(0.92f, 0.34f, 0.36f, 0.72f));
            SetRadius(_atlasArchonBaseBtn, 6);
            var archonIcon = CosmicUi.CreateInlineImageIcon("Textures/UI/SpaceCombat/Icons/icon_faction_archon", 14f, "atlas_archon_icon");
            if (archonIcon != null)
            {
                archonIcon.style.marginRight = 6;
                archonIcon.style.flexShrink = 0;
                _atlasArchonBaseBtn.Add(archonIcon);
            }
            string archonLabel = ConquestLocalization.T("conquest.archon_fortress", "Fortaleza Arconde", "Archon Fortress");
            _atlasArchonBaseBtnLbl = new Label(archonLabel);
            _atlasArchonBaseBtnLbl.pickingMode = PickingMode.Ignore;
            _atlasArchonBaseBtnLbl.style.fontSize = 10f;
            _atlasArchonBaseBtnLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            _atlasArchonBaseBtnLbl.style.color = new Color(1.00f, 0.80f, 0.78f);
            _atlasArchonBaseBtnLbl.style.whiteSpace = WhiteSpace.NoWrap;
            _atlasArchonBaseBtnLbl.style.paddingLeft = 0; _atlasArchonBaseBtnLbl.style.paddingRight = 0;
            _atlasArchonBaseBtnLbl.style.marginLeft = 0; _atlasArchonBaseBtnLbl.style.marginRight = 0;
            _atlasArchonBaseBtn.Add(_atlasArchonBaseBtnLbl);
            _atlasArchonBaseBtn.tooltip = ConquestLocalization.T("modal.visit_archon_base", "Visitar Base Arconde", "Visit Archon Base");
            _atlasArchonBaseBtn.clicked += () =>
            {
                UIInputBlocker.SwallowPointer();
                if (!SquadBattleLauncher.LaunchArchonBase())
                {
                    string title = ConquestLocalization.T("conquest.archon_fortress", "Fortaleza Arconde", "Archon Fortress");
                    string msg = ConquestLocalization.T("err.invalid_target", "Alvo indisponível no momento.", "Target unavailable right now.");
                    if (_flightCtrl != null)
                        _flightCtrl.PushCommanderRadio(title, msg, "#FF6E76", 4.5f);
                    else
                        Debug.LogWarning($"[StarAtlas] {title}: {msg}");
                }
            };
            side.Add(_atlasArchonBaseBtn);

            // Painel do planeta selecionado com borda dourada fina e limpa (sem sobreposição de 9-slice)
            _atlasDetails = new VisualElement { name = "StarAtlasDetails" };
            _atlasDetails.AddToClassList("sa-details-card");
            _atlasDetails.style.flexShrink = 0;
            _atlasDetails.style.position = Position.Relative;
            _atlasDetails.style.overflow = Overflow.Hidden;
            if (!hasUss)
            {
                _atlasDetails.style.backgroundColor = new Color(0.020f, 0.020f, 0.020f, 0.95f);
                _atlasDetails.style.paddingLeft = 13; _atlasDetails.style.paddingRight = 13;
                _atlasDetails.style.paddingTop = 11; _atlasDetails.style.paddingBottom = 11;
                SetRadius(_atlasDetails, 8);
                SetBorder(_atlasDetails, 1f, new Color(0.84f, 0.68f, 0.34f, 0.58f));
            }
            side.Add(_atlasDetails);

            _atlasDetailsEmpty = new Label(en ? "Select a planet on the map or in the list." : "Selecione um planeta no mapa ou na lista.");
            _atlasDetailsEmpty.style.fontSize = 11.5f;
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
            _atlasDetailsImg.style.width = 60; _atlasDetailsImg.style.height = 60; _atlasDetailsImg.style.flexShrink = 0;
            _atlasDetailsImg.style.marginRight = 12;
            SetRadius(_atlasDetailsImg, 30);
            SetBorder(_atlasDetailsImg, 2f, new Color(0.46f, 0.74f, 1.00f, 0.85f));
            _atlasDetailsImg.style.overflow = Overflow.Hidden;
            top.Add(_atlasDetailsImg);
            var titleCol = new VisualElement();
            titleCol.style.flexGrow = 1; titleCol.style.flexShrink = 1; titleCol.style.minWidth = 0;
            top.Add(titleCol);
            _atlasDetailsBadge = AtlasBadge("", AtlasGold, 54f);
            _atlasDetailsBadge.style.fontSize = 9.5f;
            _atlasDetailsBadge.style.height = 18;
            _atlasDetailsBadge.style.paddingLeft = 7; _atlasDetailsBadge.style.paddingRight = 7;
            _atlasDetailsBadge.style.paddingTop = 0; _atlasDetailsBadge.style.paddingBottom = 0;
            _atlasDetailsBadge.style.width = StyleKeyword.Auto;
            _atlasDetailsBadge.style.minWidth = 54;
            _atlasDetailsBadge.style.unityTextAlign = TextAnchor.MiddleCenter;
            _atlasDetailsBadge.style.whiteSpace = WhiteSpace.NoWrap;
            _atlasDetailsBadge.style.marginRight = 0;
            _atlasDetailsBadge.style.marginBottom = 3;
            titleCol.Add(_atlasDetailsBadge);
            _atlasDetailsName = AtlasNameLabel("", Color.white);
            _atlasDetailsName.style.fontSize = 18.5f;
            _atlasDetailsName.style.unityFontStyleAndWeight = FontStyle.Bold;
            _atlasDetailsName.style.whiteSpace = WhiteSpace.Normal;
            _atlasDetailsName.style.overflow = Overflow.Visible;
            _atlasDetailsName.style.textOverflow = TextOverflow.Clip;
            titleCol.Add(_atlasDetailsName);
            _atlasDetailsSub = AtlasSubLabel("", new Color(0.60f, 0.80f, 0.98f));
            _atlasDetailsSub.style.fontSize = 11f;
            _atlasDetailsSub.style.marginTop = 2;
            _atlasDetailsSub.style.whiteSpace = WhiteSpace.Normal;
            _atlasDetailsSub.style.overflow = Overflow.Visible;
            _atlasDetailsSub.style.textOverflow = TextOverflow.Clip;
            titleCol.Add(_atlasDetailsSub);

            _atlasDetailRows.Clear();
            for (int i = 0; i < 8; i++)
            {
                var r = new VisualElement();
                r.style.flexDirection = FlexDirection.Row;
                r.style.justifyContent = Justify.SpaceBetween;
                r.style.alignItems = Align.FlexStart;
                r.style.marginTop = i == 0 ? 7 : 2;
                var k = new Label();
                k.style.fontSize = 11f;
                k.style.color = new Color(0.52f, 0.68f, 0.86f);
                k.style.flexShrink = 0;
                k.style.whiteSpace = WhiteSpace.NoWrap;
                k.style.paddingLeft = 0; k.style.marginLeft = 0;
                var v = new Label();
                v.style.fontSize = 11f;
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

            _atlasTravelBtn = CreateHudButton(en ? "TRAVEL" : "VIAJAR", new Color(0.31f, 0.21f, 0.06f, 0.96f));
            _atlasTravelBtn.AddToClassList("sa-btn-gold");
            _atlasTravelBtn.AddToClassList("pd-has-art-bg");
            _atlasTravelBtn.style.marginTop = 9;
            _atlasTravelBtn.style.unityTextAlign = TextAnchor.MiddleCenter;
            _atlasTravelBtn.style.whiteSpace = WhiteSpace.NoWrap;
            _atlasTravelBtn.style.overflow = Overflow.Hidden;
            _atlasTravelBtn.style.textOverflow = TextOverflow.Ellipsis;
            if (!hasUss)
            {
                _atlasTravelBtn.style.height = 38;
                _atlasTravelBtn.style.fontSize = 12.5f;
                _atlasTravelBtn.style.paddingTop = 0; _atlasTravelBtn.style.paddingBottom = 0;
                _atlasTravelBtn.style.paddingLeft = 14; _atlasTravelBtn.style.paddingRight = 14;
            }
            ApplyCosmicButtonArt(_atlasTravelBtn, CosmicBtnGoldArtResource, new Color(1.00f, 0.95f, 0.78f), hasUss);
            _atlasTravelBtn.clicked += () =>
            {
                UIInputBlocker.SwallowPointer();
                if (!string.IsNullOrEmpty(_atlasDetailsId)) ActivateStarMapBody(_atlasDetailsId);
            };
            _atlasDetailsBody.Add(_atlasTravelBtn);
            _atlasDetailsBody.style.display = DisplayStyle.None;
        }

        internal static VisualElement ApplyStarAtlasPanelFrame(VisualElement host, float sliceScale, float outsetPx)
        {
            if (host == null) return null;
            for (int i = host.childCount - 1; i >= 0; i--)
            {
                if (host[i].name == "StarAtlasBevelFrame")
                    host.RemoveAt(i);
            }
            var frame = new VisualElement { name = "StarAtlasBevelFrame" };
            frame.pickingMode = PickingMode.Ignore;
            float outset = float.IsNaN(outsetPx) ? 0f : Mathf.Clamp(outsetPx, 0f, 1f);
            frame.style.position = Position.Absolute;
            frame.style.left = -outset;
            frame.style.right = -outset;
            frame.style.top = -outset;
            frame.style.bottom = -outset;
            frame.style.backgroundColor = Color.clear;
            float radius = sliceScale > 0f ? Mathf.Clamp(Mathf.Round(sliceScale * 60f), 6f, 8f) : 7f;
            SetRadius(frame, radius);
            SetBorder(frame, 1f, new Color(0.84f, 0.68f, 0.34f, 0.62f));
            host.Add(frame);
            return frame;
        }

        private static void ApplyCosmicButtonArt(Button btn, string resourcePath, Color textColor, bool hasUss = false)
        {
            if (btn == null) return;
            if (!btn.ClassListContains("pd-has-art-bg"))
                btn.AddToClassList("pd-has-art-bg");
            btn.style.backgroundImage = StyleKeyword.None;
            btn.style.unityTextAlign = TextAnchor.MiddleCenter;
            btn.style.whiteSpace = WhiteSpace.NoWrap;
            btn.style.overflow = Overflow.Hidden;
            btn.style.textOverflow = TextOverflow.Ellipsis;
            btn.style.unityFontStyleAndWeight = FontStyle.Bold;
            if (hasUss)
            {
                ClearInlineButtonBoxColors(btn);
                btn.style.height = StyleKeyword.Null;
                btn.style.paddingTop = StyleKeyword.Null;
                btn.style.paddingBottom = StyleKeyword.Null;
                btn.style.paddingLeft = StyleKeyword.Null;
                btn.style.paddingRight = StyleKeyword.Null;
                btn.style.fontSize = StyleKeyword.Null;
                return;
            }
            bool isGold = !string.IsNullOrEmpty(resourcePath)
                && resourcePath.IndexOf("gold", StringComparison.OrdinalIgnoreCase) >= 0;
            btn.style.backgroundColor = isGold
                ? new Color(0.31f, 0.21f, 0.06f, 0.96f)
                : new Color(0.047f, 0.047f, 0.055f, 0.95f);
            SetBorder(btn, isGold ? 1.5f : 1.2f, isGold
                ? new Color(0.98f, 0.84f, 0.46f, 0.94f)
                : new Color(0.36f, 0.78f, 0.96f, 0.64f));
            SetRadius(btn, 6);
            btn.style.paddingTop = 0;
            btn.style.paddingBottom = 0;
            btn.style.paddingLeft = 14;
            btn.style.paddingRight = 14;
            btn.style.color = textColor;
        }

        private void AddAtlasChip(VisualElement parent, string text, StarMapFilter filter)
        {
            bool hasUss = _starAtlasModalStyleSheet != null;
            var b = new Button { text = text, focusable = false };
            b.AddToClassList("sa-chip");
            b.AddToClassList("pd-has-art-bg");
            UIInputBlocker.AllowFreeCursorModifierClicks(b);
            b.style.unityTextAlign = TextAnchor.MiddleCenter;
            b.style.whiteSpace = WhiteSpace.NoWrap;
            b.style.flexShrink = 0;
            if (!hasUss)
            {
                b.style.height = 25;
                b.style.fontSize = 9;
                b.style.unityFontStyleAndWeight = FontStyle.Bold;
                b.style.paddingTop = 0; b.style.paddingBottom = 0;
                b.style.paddingLeft = 7; b.style.paddingRight = 7;
                b.style.marginLeft = 0; b.style.marginRight = 4; b.style.marginTop = 0; b.style.marginBottom = 4;
                SetRadius(b, 13);
            }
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
            bool hasUss = _starAtlasModalStyleSheet != null;
            for (int i = 0; i < _atlasChips.Count; i++)
            {
                var b = _atlasChips[i];
                bool on = b.userData is StarMapFilter f && f == _atlasFilter;
                if (hasUss)
                {
                    ClearInlineButtonBoxColors(b);
                    b.EnableInClassList("sa-chip--active", on);
                    continue;
                }
                b.style.backgroundColor = on ? new Color(0.173f, 0.133f, 0.039f, 0.96f) : new Color(0.039f, 0.039f, 0.047f, 0.94f);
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
            var activeLang = GameSettingsManager.CurrentLanguage;
            bool langChanged = activeLang != _atlasDetailsLang;
            if (!langChanged && _atlasDetailsTick < 0.16f && string.Equals(selId, _atlasDetailsId, StringComparison.OrdinalIgnoreCase)) return;
            _atlasDetailsTick = 0f;
            if (langChanged)
            {
                if (_atlasArchonBaseBtnLbl != null)
                    _atlasArchonBaseBtnLbl.text = ConquestLocalization.T("conquest.archon_fortress", "Fortaleza Arconde", "Archon Fortress");
                if (_atlasArchonBaseBtn != null)
                    _atlasArchonBaseBtn.tooltip = ConquestLocalization.T("modal.visit_archon_base", "Visitar Base Arconde", "Visit Archon Base");
            }

            var body = pw.GetBody(selId);
            bool en = AtlasEnglish;
            if (body == null || body.IsStar
                || (StarMapAtlasRules.IsSecretPlanet(body.BodyId) && !StarMapSecretDiscovery.IsDiscovered(body.BodyId, _session?.PlanetConquest?.GetRecord(body.BodyId)?.IsConquered ?? false)))
            {
                _atlasDetailsId = null;
                _atlasDetailsLang = activeLang;
                _atlasDetailsBody.style.display = DisplayStyle.None;
                _atlasDetailsEmpty.style.display = DisplayStyle.Flex;
                return;
            }

            bool changed = langChanged || !string.Equals(_atlasDetailsId, body.BodyId, StringComparison.OrdinalIgnoreCase);
            _atlasDetailsId = body.BodyId;
            _atlasDetailsLang = activeLang;
            _atlasDetailsBody.style.display = DisplayStyle.Flex;
            _atlasDetailsEmpty.style.display = DisplayStyle.None;

            float d = CosmicVec3.Distance(pw.Ship.Position, body.Position);
            float alt = Mathf.Max(0f, PlanetOrbitZoneRules.Altitude(d, body.SurfaceRadius));
            float cruise = Mathf.Max(1f, pw.Ship.MaxNormalSpeed * Mathf.Max(0.15f, pw.Ship.SpeedLimiterRatio));
            float etaSec = ComputeAtlasEtaSeconds(pw, body, d, cruise);
            string massUnit = en ? "M Earth" : "M Terra";
            string massStr = FormatAtlasDecimal(body.MassEarthUnits, body.MassEarthUnits >= 10f ? "0" : "0.00", en);
            string densStr = FormatAtlasDecimal(body.BulkDensityGPerCm3, "0.00", en);
            string gravStr = FormatAtlasDecimal(body.SurfaceGravityG, "0.00", en);
            string escStr = FormatAtlasDecimal(body.EscapeVelocityKmPerSec, "0.0", en);
            string periodStr = FormatAtlasDecimal(body.RealOrbitPeriodDays, body.RealOrbitPeriodDays >= 100f ? "0" : "0.0", en);
            string orbVelStr = FormatAtlasDecimal(body.RealOrbitalVelocityKmPerSec, "0.0", en);
            string dayStr = FormatAtlasDecimal(Math.Abs((double)body.RotationPeriodHours), "0.0", en);
            string tiltStr = FormatAtlasDecimal(body.AxialTiltDeg, "0.0", en);
            string retroTag = body.IsRetrograde ? (en ? " (Retrograde)" : " (Retrógrado)") : "";
            string physSummary = $"{massStr} {massUnit} · {densStr} g/cm³ · {gravStr} g · {escStr} km/s";
            string orbitSummary = $"{periodStr} d · {orbVelStr} km/s · {dayStr} h{retroTag} · {tiltStr}°";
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
                _atlasDetailsBadge.style.width = StyleKeyword.Auto;
                _atlasDetailsBadge.style.minWidth = 54;
                _atlasDetailsBadge.style.color = baseAccent;
                _atlasDetailsBadge.style.backgroundColor = new Color(0.05f, 0.24f, 0.26f, 0.92f);
                SetBorder(_atlasDetailsBadge, 1f, baseAccent);
                _atlasDetailsName.text = en ? "Planetary Mothership" : "Nave-Mãe Planetária";
                _atlasDetailsSub.text = en ? "Mobile Ark · Consolidate & Save XP" : "Arca Móvel · Consolida e Salva XP";

                long pendingXp = (_session?.PlayerSquad != null && _session.PlayerSquad.Count > 0 && _session.PlayerSquad[0] != null)
                    ? PlanetDiscover.Core.Combat.SessionUnconsolidatedXpRules.GetUnconsolidatedXp(_session.PlayerSquad[0])
                    : 0L;
                string xpFormatted = SpaceUniverseStarMapView.FormatLocaleInteger(pendingXp, GameSettingsManager.CurrentLanguage);
                int idxBase = 0;
                SetDetailRow(ref idxBase, en ? "Role" : "Função",
                    en ? "<color=#7CF0E0>Central Base & Checkpoint</color>" : "<color=#7CF0E0>Base Central & Checkpoint</color>");
                SetDetailRow(ref idxBase, en ? "Session XP" : "XP da sessão",
                    pendingXp > 0L
                        ? (en ? $"<color=#FFD866>+{xpFormatted} XP at risk (unsaved)</color>" : $"<color=#FFD866>+{xpFormatted} XP em risco (não salvo)</color>")
                        : (en ? "<color=#7CF0C8>All XP consolidated</color>" : "<color=#7CF0C8>Todo XP consolidado</color>"));
                SetDetailRow(ref idxBase, en ? "Status" : "Estado",
                    en ? "Roaming in orbital cruise" : "Vagando em órbita espacial");
                SetDetailRow(ref idxBase, en ? "Distance" : "Distância",
                    $"{UniverseStarMapRules.FormatDistance(alt, en)} · ETA {FormatEtaSafe(etaSec)}");
                SetDetailRow(ref idxBase, en ? "Orbit" : "Órbita", orbitSummary);
                for (int i = idxBase; i < _atlasDetailRows.Count; i++) _atlasDetailRows[i].Row.style.display = DisplayStyle.None;

                _atlasTravelBtn.text = engagedHere
                    ? (en ? "RETURNING TO BASE..." : "RETORNANDO À BASE...")
                    : (pendingXp > 0L
                        ? (en ? $"RETURN & SAVE +{xpFormatted} XP" : $"RETORNAR E SALVAR +{xpFormatted} XP")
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
                _atlasDetailsBadge.style.width = StyleKeyword.Auto;
                _atlasDetailsBadge.style.minWidth = 54;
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
                    $"{UniverseStarMapRules.FormatDistance(alt, en)} · ETA {FormatEtaSafe(etaSec)}");
                SetDetailRow(ref idxCap, en ? "Physics" : "Física", physSummary);
                SetDetailRow(ref idxCap, en ? "Orbit" : "Órbita", orbitSummary);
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
            bool recommendedFirst = (conquest == null || !conquest.HasFirstBase) && string.Equals(body.BodyId, PlanetConquestManager.RecommendedFirstBasePlanetId, StringComparison.OrdinalIgnoreCase);
            bool underSiege = conquest != null && conquest.IsPlanetUnderSiege(body.BodyId);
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
                Color sc = underSiege ? ConquestSiegeCol : SectionColor(e.Section);
                SetBorder(_atlasDetailsImg, 2f, new Color(sc.r, sc.g, sc.b, 0.9f));
            }
            else if (underSiege)
            {
                float sp = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 6.5f);
                SetBorder(_atlasDetailsImg, 2f, Color.Lerp(new Color(0.84f, 0.14f, 0.18f, 0.85f), new Color(1.00f, 0.30f, 0.34f, 1.00f), sp));
            }

            string badge = e.Section == StarMapSection.Story ? e.ChapterLabel
                : e.Section == StarMapSection.Secret ? (en ? "SECRET" : "SECRETO") : (en ? "EXPLORATION" : "EXPLORAÇÃO");
            Color bc = SectionColor(e.Section);
            if ((underSiege || conquered || (rec != null && rec.Stage != PlanetConquestStage.Unexplored && rec.Stage != PlanetConquestStage.OrbitalContested))
                && TryResolveConquestBadge(rec, underSiege, recommendedFirst, compact: false, out string stageBadgeText, out Color stageBadgeCol))
            {
                badge = stageBadgeText;
                bc = stageBadgeCol;
            }
            _atlasDetailsBadge.text = badge;
            _atlasDetailsBadge.style.width = StyleKeyword.Auto;
            _atlasDetailsBadge.style.minWidth = 54;
            if (underSiege)
            {
                float sp = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 6.5f);
                _atlasDetailsBadge.style.color = Color.Lerp(new Color(1.00f, 0.78f, 0.80f), Color.white, sp);
                _atlasDetailsBadge.style.backgroundColor = Color.Lerp(new Color(0.40f, 0.04f, 0.06f, 0.95f), new Color(0.68f, 0.08f, 0.10f, 0.98f), sp);
                SetBorder(_atlasDetailsBadge, 1f, Color.Lerp(new Color(0.92f, 0.20f, 0.24f, 0.88f), new Color(1.00f, 0.36f, 0.38f, 1.00f), sp));
            }
            else
            {
                _atlasDetailsBadge.style.color = bc;
                _atlasDetailsBadge.style.backgroundColor = new Color(bc.r * 0.22f, bc.g * 0.18f, bc.b * 0.10f, 0.9f);
                SetBorder(_atlasDetailsBadge, 1f, new Color(bc.r, bc.g, bc.b, 0.85f));
            }
            _atlasDetailsName.text = e.DisplayName;
            string kind = node != null ? BiomeText(node.Biome, en) : GravityClassText(body.GravityClass, en);
            _atlasDetailsSub.text = string.IsNullOrEmpty(e.Subtitle) ? kind : $"{e.Subtitle} · {kind}";

            int idx = 0;
            SetDetailRow(ref idx, en ? "Recommended level" : "Nível recomendado",
                node != null ? (en ? $"Lv. {node.RequiredMinLevel}+" : $"Nv. {node.RequiredMinLevel}+") : (en ? "Free" : "Livre"));
            string threat = StarMapAtlasRules.ThreatText(node != null ? node.DangerLevel : 0, enemies, en);
            string ships = enemies > 0
                ? (en
                    ? (enemies == 1 ? "<color=#FF7A82>1 ship in orbit</color>" : $"<color=#FF7A82>{enemies} ships in orbit</color>")
                    : (enemies == 1 ? "<color=#FF7A82>1 nave em órbita</color>" : $"<color=#FF7A82>{enemies} naves em órbita</color>"))
                : (en ? "<color=#7CF0C8>orbit clear</color>" : "<color=#7CF0C8>órbita limpa</color>");
            SetDetailRow(ref idx, en ? "Threat" : "Ameaça", $"{threat} · {ships}");
            string stageText = FormatConquestStageDetails(rec, underSiege, recommendedFirst);
            string owner = !string.IsNullOrEmpty(stageText)
                ? stageText
                : (firstBase ? (en ? "<color=#FFD866>Your 1st base</color>" : "<color=#FFD866>Sua 1ª base</color>")
                    : conquered ? (en ? "<color=#7CF0E0>Your colony</color>" : "<color=#7CF0E0>Sua colônia</color>")
                    : node != null ? FactionText(node.ControllingFaction, en) : (en ? "Free territory" : "Território livre"));
            SetDetailRow(ref idx, en ? "Control" : "Domínio", owner);
            SetDetailRow(ref idx, en ? "Distance" : "Distância", $"{UniverseStarMapRules.FormatDistance(alt, en)} · ETA {FormatEtaSafe(etaSec)}");
            SetDetailRow(ref idx, en ? "Physics" : "Física", physSummary);
            SetDetailRow(ref idx, en ? "Orbit" : "Órbita", orbitSummary);
            string guards = en ? e.GuardiansEn : e.GuardiansPt;
            if (!string.IsNullOrEmpty(guards)) SetDetailRow(ref idx, en ? "Guardians" : "Guardiões", guards);
            if (!canEnter) SetDetailRow(ref idx, en ? "Landing" : "Pouso", en ? "<color=#FF9A9A>Clear the orbit first</color>" : "<color=#FF9A9A>Limpe a órbita antes</color>");
            for (int i = idx; i < _atlasDetailRows.Count; i++) _atlasDetailRows[i].Row.style.display = DisplayStyle.None;

            _atlasTravelBtn.text = engagedHere ? (en ? "EN ROUTE..." : "A CAMINHO...") : (en ? "TRAVEL" : "VIAJAR");
            _atlasTravelBtn.SetEnabled(!engagedHere);
        }
    }
}
