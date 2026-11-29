using System;
using System.Collections.Generic;
using PlanetDiscover.Backend;
using PlanetDiscover.Presentation.UI;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.World;
using UnityEngine;
using UnityEngine.UI;

namespace PlanetDiscover.Presentation
{
    public enum MinimapMarkerKind
    {
        QuestObjective = 0, // "!" Dourado
        MapPortal = 1,      // Losango Ciano
        Ally = 2,           // Ponto Azul-Celeste
        Enemy = 3,          // Ponto Carmesim
        Building = 4,       // Quadrado Prata/Ouro discreto
        Resource = 5        // Ponto Ciano/Esmeralda discreto
    }

    public enum MinimapDisplayMode
    {
        SmallRight = 0,
        BigOverlay = 1,
        Hidden = 2
    }

    public struct MinimapMarkerData
    {
        public string Id;
        public float WorldX;
        public float WorldZ;
        public MinimapMarkerKind Kind;
        public string Label;
    }

    /// <summary>
    /// Minimapa AAA Clean (inspirado no estilo quadrado clássico com moldura Ouro Solar fina,
    /// título da zona no topo, seta direcional 360° centralizada, marcadores dinâmicos "!"/Portais
    /// e pílula de horário HH:MM na base). Renderização 100% procedural (0 câmeras extras, 60 FPS WebGL).
    /// </summary>
    public class HudMinimapController : MonoBehaviour
    {
        private const float MapViewSize = 204f;
        private const float BorderThickness = 2f;
        private const int WindowRadiusTiles = 24; // Janela 49x49 tiles ao redor do herói
        private const int PixelsPerTile = 4;

        private static readonly Color ObsidianBg = new Color(0.04f, 0.06f, 0.11f, 0.94f);
        private static readonly Color SolarGoldBorder = new Color(0.76f, 0.59f, 0.24f, 0.92f);
        private static readonly Color GoldTitleColor = new Color(0.98f, 0.85f, 0.36f, 1f);
        private static readonly Color CyanAccent = new Color(0.16f, 0.90f, 1.00f, 1f);

        private GameBootstrapController _ctrl;
        private Font _font;

        private GameObject _rootObj;
        private Text _zoneTitleText;
        private Text _clockFooterText;
        private RawImage _mapRawImage;
        private RectTransform _mapContentRect;
        private RectTransform _markersLayer;
        private RectTransform _playerArrowRect;

        private Texture2D _mapTexture;
        private Sprite _playerArrowSprite;
        private Sprite _dotSprite;
        private Sprite _diamondSprite;

        private string _lastBakedSignature = "";
        private int _bakedCenterX;
        private int _bakedCenterZ;
        private float _zoomLevel = 1.65f; // 1.0x .. 3.2x
        private bool _showCoordsInFooter;

        private readonly List<MinimapMarkerData> _customMarkers = new List<MinimapMarkerData>();
        private readonly List<GameObject> _markerPool = new List<GameObject>();
        private readonly List<MinimapMarkerData> _frameMarkers = new List<MinimapMarkerData>();

        public string DisplayedZoneTitle => _zoneTitleText != null ? _zoneTitleText.text : "";
        public string DisplayedFooterTime => _clockFooterText != null ? _clockFooterText.text : "";
        public float ZoomLevel => _zoomLevel;
        public bool IsVisible => _rootObj != null && _rootObj.activeSelf;
        public MinimapDisplayMode DisplayMode => _displayMode;

        private MinimapDisplayMode _displayMode = MinimapDisplayMode.SmallRight;

        public void Initialize(GameBootstrapController controller, Transform canvasRoot, Font font)
        {
            _ctrl = controller;
            _font = font ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            _playerArrowSprite = CreatePlayerArrowSprite();
            _dotSprite = CreateCircleSprite(16);
            _diamondSprite = CreateDiamondSprite(18);

            BuildMinimapUI(canvasRoot);
            HudSafeArea.Changed -= ApplyRightInset;
            HudSafeArea.Changed += ApplyRightInset;
        }

        public void SetCustomMarkers(IEnumerable<MinimapMarkerData> markers)
        {
            _customMarkers.Clear();
            if (markers != null)
                _customMarkers.AddRange(markers);
        }

        public void SetZoom(float zoom)
        {
            _zoomLevel = Mathf.Clamp(zoom, 1.0f, 3.2f);
        }

        public void ZoomIn() => SetZoom(_zoomLevel + 0.45f);
        public void ZoomOut() => SetZoom(_zoomLevel - 0.45f);

        public void SetVisible(bool visible)
        {
            if (_rootObj != null) _rootObj.SetActive(visible);
        }

        public void CycleMapState()
        {
            int next = ((int)_displayMode + 1) % 3;
            SetDisplayMode((MinimapDisplayMode)next);
        }

        public void SetDisplayMode(MinimapDisplayMode mode)
        {
            _displayMode = mode;
            if (_rootObj == null) return;

            var rootRt = (RectTransform)_rootObj.transform;
            if (_displayMode == MinimapDisplayMode.Hidden)
            {
                _rootObj.SetActive(false);
                return;
            }

            _rootObj.SetActive(true);
            if (_displayMode == MinimapDisplayMode.BigOverlay)
            {
                // Estado 1: Grande centralizado semitransparente em overlay (Print 7 e 10)
                rootRt.anchorMin = new Vector2(0.5f, 0.5f);
                rootRt.anchorMax = new Vector2(0.5f, 0.5f);
                rootRt.pivot = new Vector2(0.5f, 0.5f);
                rootRt.anchoredPosition = Vector2.zero;
                rootRt.localScale = new Vector3(2.2f, 2.2f, 1f);
                if (_mapRawImage != null)
                    _mapRawImage.color = new Color(1f, 1f, 1f, 0.65f); // Translúcido clean
            }
            else // SmallRight (Pequeno na direita, logo abaixo da faixa de ícones Aion 2)
            {
                rootRt.anchorMin = new Vector2(1f, 1f);
                rootRt.anchorMax = new Vector2(1f, 1f);
                rootRt.pivot = new Vector2(1f, 1f);
                rootRt.anchoredPosition = new Vector2(-12f - HudSafeArea.RightInset, -48f);
                rootRt.localScale = Vector3.one;
                if (_mapRawImage != null)
                    _mapRawImage.color = new Color(1f, 1f, 1f, 1.0f);
            }
        }

        private void ApplyRightInset()
        {
            if (_displayMode == MinimapDisplayMode.SmallRight)
                SetDisplayMode(MinimapDisplayMode.SmallRight);
        }

        private void OnDisable()
        {
            HudSafeArea.Changed -= ApplyRightInset;
        }

        private void OnDestroy()
        {
            if (_mapTexture != null)
            {
                if (Application.isPlaying) Destroy(_mapTexture);
                else DestroyImmediate(_mapTexture);
            }
        }

        private void BuildMinimapUI(Transform canvasRoot)
        {
            // Container no canto superior direito, logo abaixo da faixa compacta de ícones Aion 2
            _rootObj = new GameObject("AAA_MinimapRoot", typeof(RectTransform));
            _rootObj.transform.SetParent(canvasRoot, false);
            var rootRt = (RectTransform)_rootObj.transform;
            rootRt.anchorMin = new Vector2(1f, 1f);
            rootRt.anchorMax = new Vector2(1f, 1f);
            rootRt.pivot = new Vector2(1f, 1f);
            rootRt.anchoredPosition = new Vector2(-12f - HudSafeArea.RightInset, -48f);
            rootRt.sizeDelta = new Vector2(MapViewSize + 16f, MapViewSize + 80f);

            // 1. HEADER PILL (Nome da Zona / Planeta em Ouro Solar — estilo clean)
            var headerFrame = CreateFramedBox(_rootObj.transform, "MinimapHeader",
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                Vector2.zero, new Vector2(MapViewSize + 4f, 32f), HudUiKit.TexPanelMain);

            _zoneTitleText = CreateLabel(headerFrame.transform, "ZoneTitle", "Terra Nova", 15, FontStyle.Bold,
                GoldTitleColor, TextAnchor.MiddleCenter,
                new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(8f, 0f), new Vector2(-46f, 0f));

            // Botões discretos de Zoom (- / +) no canto do header
            CreateTinyButton(headerFrame.transform, "BtnZoomOut", "−", new Vector2(-24f, 0f), ZoomOut);
            CreateTinyButton(headerFrame.transform, "BtnZoomIn", "+", new Vector2(-4f, 0f), ZoomIn);

            // 2. MOLDURA PRINCIPAL QUADRADA CLEAN (204x204)
            var mapOuter = CreateFramedBox(_rootObj.transform, "MinimapFrame",
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -36f), new Vector2(MapViewSize + 8f, MapViewSize + 8f), HudUiKit.TexCardSlot);

            // Viewport com máscara (onde o mapa desliza suavemente sob o herói centralizado)
            var maskGo = new GameObject("MinimapMask", typeof(RectTransform), typeof(Image), typeof(RectMask2D));
            maskGo.transform.SetParent(mapOuter.transform, false);
            var maskRt = (RectTransform)maskGo.transform;
            maskRt.anchorMin = Vector2.zero;
            maskRt.anchorMax = Vector2.one;
            HudUiKit.PadWithNormalizedInsets(maskRt, HudUiKit.InsetCardSlot);
            maskGo.GetComponent<Image>().color = new Color(0.03f, 0.05f, 0.09f, 1f);

            // Conteúdo do mapa (RawImage que move conforme a posição do herói + zoom)
            var contentGo = new GameObject("MapContent", typeof(RectTransform), typeof(RawImage));
            contentGo.transform.SetParent(maskGo.transform, false);
            _mapContentRect = (RectTransform)contentGo.transform;
            _mapContentRect.anchorMin = new Vector2(0.5f, 0.5f);
            _mapContentRect.anchorMax = new Vector2(0.5f, 0.5f);
            _mapContentRect.pivot = new Vector2(0.5f, 0.5f);
            _mapContentRect.sizeDelta = new Vector2(MapViewSize, MapViewSize);
            _mapRawImage = contentGo.GetComponent<RawImage>();
            _mapRawImage.raycastTarget = false;

            // Camada de marcadores (! Missão, Portais, Inimigos, Aliados) dentro do MapContent
            var markersGo = new GameObject("MarkersLayer", typeof(RectTransform));
            markersGo.transform.SetParent(_mapContentRect, false);
            _markersLayer = (RectTransform)markersGo.transform;
            _markersLayer.anchorMin = Vector2.zero;
            _markersLayer.anchorMax = Vector2.one;
            _markersLayer.offsetMin = Vector2.zero;
            _markersLayer.offsetMax = Vector2.zero;

            // Indicador minimalista de Norte ("N") no topo da moldura
            var northPill = CreateFramedBox(mapOuter.transform, "NorthTag",
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, -2f), new Vector2(28f, 22f), HudUiKit.TexPanelMain);
            CreateLabel(northPill.transform, "NTxt", "N", 10, FontStyle.Bold,
                GoldTitleColor, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            // Seta Direcional do Herói (sempre centralizada no viewport, gira 360°)
            var arrowGo = new GameObject("PlayerArrow", typeof(RectTransform), typeof(Image));
            arrowGo.transform.SetParent(maskGo.transform, false);
            _playerArrowRect = (RectTransform)arrowGo.transform;
            _playerArrowRect.anchorMin = new Vector2(0.5f, 0.5f);
            _playerArrowRect.anchorMax = new Vector2(0.5f, 0.5f);
            _playerArrowRect.pivot = new Vector2(0.5f, 0.5f);
            _playerArrowRect.anchoredPosition = Vector2.zero;
            _playerArrowRect.sizeDelta = new Vector2(22f, 22f);
            var arrowImg = arrowGo.GetComponent<Image>();
            arrowImg.sprite = _playerArrowSprite;
            arrowImg.raycastTarget = false;

            // 3. FOOTER PILL COMPACTO (Horário HH:MM — clicável para alternar Coordenadas X,Z)
            var footerGo = CreateFramedBox(_rootObj.transform, "MinimapFooter",
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -(MapViewSize + 48f)), new Vector2(100f, 28f), HudUiKit.TexPanelMain);
            var footerBtn = footerGo.AddComponent<Button>();
            footerBtn.onClick.AddListener(() => _showCoordsInFooter = !_showCoordsInFooter);

            _clockFooterText = CreateLabel(footerGo.transform, "ClockFooterTxt", "12:00", 13, FontStyle.Bold,
                new Color(0.94f, 0.96f, 1f, 1f), TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        }

        private void Update()
        {
            if (_ctrl == null || _ctrl.Session == null || !IsVisible) return;
            Refresh(_ctrl.Session);
        }

        public void Refresh(GameSession session)
        {
            if (session == null || _rootObj == null) return;

            // Esconde apenas no Mapa Estelar / Combate Orbital (onde não há grid planetário)
            bool showOnSurface = session.CurrentMode == GameModeState.FarmAndExplore
                              || session.CurrentMode == GameModeState.TacticalCombat
                              || session.CurrentMode == GameModeState.PvPArena;
            if (_rootObj.activeSelf != showOnSurface)
                _rootObj.SetActive(showOnSurface);
            if (!showOnSurface) return;

            var grid = session.ActiveGrid;
            var planet = session.ActivePlanet;
            if (grid == null) return;

            // 1. Atualiza Título da Zona
            if (_zoneTitleText != null)
            {
                string planetName = planet != null ? planet.Name : "Setor Desconhecido";
                string modeSuffix = session.CurrentMode == GameModeState.TacticalCombat ? " · Combate" : "";
                _zoneTitleText.text = planetName + modeSuffix;
            }

            // 2. Atualiza Rodapé (Horário HH:MM ou Coordenadas X,Z)
            if (_clockFooterText != null)
            {
                if (_showCoordsInFooter)
                    _clockFooterText.text = $"{Mathf.RoundToInt(session.HeroWorldX)}, {Mathf.RoundToInt(session.HeroWorldZ)}";
                else
                    _clockFooterText.text = $"{session.Clock.Hour:00}:{session.Clock.Minute:00}";
            }

            // 3. Re-bake da textura da janela local quando o planeta/chunks mudarem ou herói andar > 6 tiles
            int heroTileX = Mathf.RoundToInt(session.HeroWorldX);
            int heroTileZ = Mathf.RoundToInt(session.HeroWorldZ);
            bool movedFar = Mathf.Abs(heroTileX - _bakedCenterX) > 6 || Mathf.Abs(heroTileZ - _bakedCenterZ) > 6;
            string sig = $"{planet?.PlanetId}_{grid.Seed}_{grid.Biome}_{grid.ModifiedChunkCount}";
            if (_mapTexture == null || sig != _lastBakedSignature || movedFar)
            {
                _bakedCenterX = heroTileX;
                _bakedCenterZ = heroTileZ;
                BakeGridTexture(grid, planet != null ? planet.Biome : grid.Biome, _bakedCenterX, _bakedCenterZ);
                _lastBakedSignature = sig;
            }

            // 4. Desloca o mapa suavemente mantendo o Herói sempre centralizado
            float windowSpan = WindowRadiusTiles * 2f + 1f;
            float scaledSize = MapViewSize * _zoomLevel;
            if (_mapContentRect != null)
            {
                _mapContentRect.sizeDelta = new Vector2(scaledSize, scaledSize);

                float normX = (session.HeroWorldX - (_bakedCenterX - WindowRadiusTiles)) / windowSpan;
                float normZ = (session.HeroWorldZ - (_bakedCenterZ - WindowRadiusTiles)) / windowSpan;

                float offX = (0.5f - normX) * scaledSize;
                float offY = (0.5f - normZ) * scaledSize;
                _mapContentRect.anchoredPosition = new Vector2(offX, offY);
            }

            // 5. Rotaciona a seta do Herói em 360° no centro exato do viewport
            if (_playerArrowRect != null)
            {
                _playerArrowRect.anchoredPosition = Vector2.zero;
                _playerArrowRect.localEulerAngles = new Vector3(0f, 0f, -session.HeroYawDegrees);
            }

            // 6. Atualiza marcadores (! Missões, Portais, Combate, Edifícios)
            RefreshMarkers(session, grid, windowSpan);
        }

        private void BakeGridTexture(WorldGrid3D grid, PlanetBiome biome, int centerX, int centerZ)
        {
            int tiles = WindowRadiusTiles * 2 + 1;
            int texSize = tiles * PixelsPerTile;

            if (_mapTexture != null)
            {
                if (Application.isPlaying) Destroy(_mapTexture);
                else DestroyImmediate(_mapTexture);
            }

            _mapTexture = new Texture2D(texSize, texSize, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };

            var pixels = new Color[texSize * texSize];
            int minX = centerX - WindowRadiusTiles;
            int minZ = centerZ - WindowRadiusTiles;

            for (int tzOff = 0; tzOff < tiles; tzOff++)
            {
                int tz = minZ + tzOff;
                for (int txOff = 0; txOff < tiles; txOff++)
                {
                    int tx = minX + txOff;
                    var cell = grid.PeekTile(tx, tz);
                    Color c = ResolveCellColor(cell, biome);

                    // Sombreamento suave de relevo (hill-shade) baseado na diferença de elevação vizinha
                    float slope = (cell.Height - grid.PeekTile(tx + 1, tz).Height) * 0.08f
                                + (cell.Height - grid.PeekTile(tx, tz + 1).Height) * 0.06f;
                    c.r = Mathf.Clamp01(c.r + slope);
                    c.g = Mathf.Clamp01(c.g + slope);
                    c.b = Mathf.Clamp01(c.b + slope);

                    if (cell.Structure != null && cell.Structure.Kind != StructureKind.None)
                        c = Color.Lerp(c, new Color(0.62f, 0.72f, 0.84f, 1f), 0.72f);
                    else if (cell.ResourceNode != ResourceNodeType.None)
                        c = Color.Lerp(c, new Color(0.20f, 0.88f, 0.96f, 1f), 0.50f);

                    int basePy = tzOff * PixelsPerTile;
                    int basePx = txOff * PixelsPerTile;
                    for (int dy = 0; dy < PixelsPerTile; dy++)
                    {
                        int row = (basePy + dy) * texSize + basePx;
                        for (int dx = 0; dx < PixelsPerTile; dx++)
                            pixels[row + dx] = c;
                    }
                }
            }

            _mapTexture.SetPixels(pixels);
            _mapTexture.Apply();

            if (_mapRawImage != null)
                _mapRawImage.texture = _mapTexture;
        }

        private static Color ResolveCellColor(TerrainCell3D cell, PlanetBiome biome)
        {
            switch (cell.Ground)
            {
                case GroundType.Water:
                    return new Color(0.10f, 0.28f, 0.48f, 1f);
                case GroundType.LavaCrust:
                    return new Color(0.46f, 0.16f, 0.09f, 1f);
                case GroundType.CrystalFloor:
                    return new Color(0.18f, 0.36f, 0.56f, 1f);
                case GroundType.Stone:
                    return new Color(0.28f, 0.31f, 0.37f, 1f);
                case GroundType.Sand:
                    return new Color(0.56f, 0.46f, 0.28f, 1f);
                case GroundType.Soil:
                case GroundType.IrrigatedSoil:
                    return new Color(0.29f, 0.23f, 0.17f, 1f);
                default: // Grass / Biome base
                    switch (biome)
                    {
                        case PlanetBiome.Oceanic:     return new Color(0.16f, 0.38f, 0.44f, 1f);
                        case PlanetBiome.Volcanic:    return new Color(0.24f, 0.17f, 0.16f, 1f);
                        case PlanetBiome.Crystalline: return new Color(0.22f, 0.26f, 0.44f, 1f);
                        case PlanetBiome.Arid:        return new Color(0.50f, 0.39f, 0.24f, 1f);
                        default:                      return new Color(0.20f, 0.36f, 0.22f, 1f);
                    }
            }
        }

        private void RefreshMarkers(GameSession session, WorldGrid3D grid, float windowSpan)
        {
            if (_markersLayer == null) return;
            _frameMarkers.Clear();

            // 1. Marcadores customizados (Portais do Modo História, Missões "!", NPCs Lendários)
            for (int i = 0; i < _customMarkers.Count; i++)
                _frameMarkers.Add(_customMarkers[i]);

            // 2. Unidades em Combate (Inimigos carmesim / Aliados azul-celeste)
            if ((session.CurrentMode == GameModeState.TacticalCombat || session.CurrentMode == GameModeState.PvPArena)
                && session.Combat != null && session.Combat.Units != null)
            {
                foreach (var u in session.Combat.Units)
                {
                    if (!u.IsAlive) continue;
                    _frameMarkers.Add(new MinimapMarkerData
                    {
                        Id = u.UnitId,
                        WorldX = u.Position.X,
                        WorldZ = u.Position.Z,
                        Kind = u.IsPlayerTeam ? MinimapMarkerKind.Ally : MinimapMarkerKind.Enemy
                    });
                }
            }

            // 3. Objetivo ativo da Missão Principal / Secundária rastreada ("!" Dourado dinâmico)
            if (session.CurrentMode == GameModeState.FarmAndExplore && _customMarkers.Count == 0)
            {
                if (session.GetActiveQuestObjectiveMarker(out int qx, out int qz, out string qLabel))
                {
                    _frameMarkers.Add(new MinimapMarkerData
                    {
                        Id = "active_quest_obj",
                        WorldX = qx,
                        WorldZ = qz,
                        Kind = MinimapMarkerKind.QuestObjective,
                        Label = qLabel
                    });
                }
                else
                {
                    for (int dz = -WindowRadiusTiles; dz <= WindowRadiusTiles; dz++)
                    {
                        int tz = _bakedCenterZ + dz;
                        for (int dx = -WindowRadiusTiles; dx <= WindowRadiusTiles; dx++)
                        {
                            int tx = _bakedCenterX + dx;
                            var st = grid.PeekTile(tx, tz).Structure;
                            if (st != null && st.Kind == StructureKind.Anchor && st.BuildingId == "base_hub")
                            {
                                _frameMarkers.Add(new MinimapMarkerData
                                {
                                    Id = "hub_quest",
                                    WorldX = tx + st.Width * 0.5f,
                                    WorldZ = tz + st.Height * 0.5f,
                                    Kind = MinimapMarkerKind.QuestObjective
                                });
                            }
                        }
                    }
                }
            }

            // Garante pool de GameObjects sem alocar todo frame
            while (_markerPool.Count < _frameMarkers.Count)
            {
                var mGo = new GameObject($"Marker_{_markerPool.Count}", typeof(RectTransform), typeof(Image));
                mGo.transform.SetParent(_markersLayer, false);
                var lbl = CreateLabel(mGo.transform, "Glyph", "", 13, FontStyle.Bold, GoldTitleColor,
                    TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
                lbl.raycastTarget = false;
                mGo.GetComponent<Image>().raycastTarget = false;
                _markerPool.Add(mGo);
            }

            for (int i = 0; i < _markerPool.Count; i++)
            {
                var go = _markerPool[i];
                if (i >= _frameMarkers.Count)
                {
                    if (go.activeSelf) go.SetActive(false);
                    continue;
                }

                var data = _frameMarkers[i];
                float nx = (data.WorldX - (_bakedCenterX - WindowRadiusTiles)) / windowSpan;
                float nz = (data.WorldZ - (_bakedCenterZ - WindowRadiusTiles)) / windowSpan;
                if (nx < 0f || nx > 1f || nz < 0f || nz > 1f)
                {
                    if (go.activeSelf) go.SetActive(false);
                    continue;
                }

                if (!go.activeSelf) go.SetActive(true);
                var rt = (RectTransform)go.transform;
                var img = go.GetComponent<Image>();
                var txt = go.GetComponentInChildren<Text>();

                rt.anchorMin = new Vector2(nx, nz);
                rt.anchorMax = new Vector2(nx, nz);
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.anchoredPosition = Vector2.zero;

                switch (data.Kind)
                {
                    case MinimapMarkerKind.QuestObjective:
                        rt.sizeDelta = new Vector2(18f, 18f);
                        img.sprite = _dotSprite;
                        img.color = new Color(0.08f, 0.06f, 0.02f, 0.85f);
                        if (txt != null) { txt.text = "!"; txt.color = GoldTitleColor; txt.fontSize = 15; }
                        break;
                    case MinimapMarkerKind.MapPortal:
                        rt.sizeDelta = new Vector2(14f, 14f);
                        img.sprite = _diamondSprite;
                        img.color = CyanAccent;
                        if (txt != null) txt.text = "";
                        break;
                    case MinimapMarkerKind.Enemy:
                        rt.sizeDelta = new Vector2(9f, 9f);
                        img.sprite = _dotSprite;
                        img.color = new Color(0.96f, 0.24f, 0.28f, 1f);
                        if (txt != null) txt.text = "";
                        break;
                    case MinimapMarkerKind.Ally:
                        rt.sizeDelta = new Vector2(9f, 9f);
                        img.sprite = _dotSprite;
                        img.color = new Color(0.28f, 0.78f, 1.00f, 1f);
                        if (txt != null) txt.text = "";
                        break;
                    default:
                        rt.sizeDelta = new Vector2(7f, 7f);
                        img.sprite = _dotSprite;
                        img.color = new Color(0.85f, 0.90f, 0.96f, 0.9f);
                        if (txt != null) txt.text = "";
                        break;
                }
            }
        }

        // ==================== UI & SPRITE HELPERS ====================

        private static GameObject CreateFramedBox(Transform parent, string name,
            Vector2 aMin, Vector2 aMax, Vector2 pivot, Vector2 pos, Vector2 size, string framePath)
        {
            var outer = HudUiKit.CreateFramedRect(parent, name, aMin, aMax, pivot, pos, size, framePath);
            return outer;
        }

        private static GameObject CreateBorderedBox(Transform parent, string name,
            Vector2 aMin, Vector2 aMax, Vector2 pivot, Vector2 pos, Vector2 size, Color bg, Color border)
        {
            var outer = new GameObject(name, typeof(RectTransform), typeof(Image));
            outer.transform.SetParent(parent, false);
            var ort = (RectTransform)outer.transform;
            ort.anchorMin = aMin; ort.anchorMax = aMax; ort.pivot = pivot;
            ort.anchoredPosition = pos; ort.sizeDelta = size;
            outer.GetComponent<Image>().color = border;

            var inner = new GameObject("InnerBg", typeof(RectTransform), typeof(Image));
            inner.transform.SetParent(outer.transform, false);
            var irt = (RectTransform)inner.transform;
            irt.anchorMin = Vector2.zero; irt.anchorMax = Vector2.one;
            irt.offsetMin = new Vector2(BorderThickness, BorderThickness);
            irt.offsetMax = new Vector2(-BorderThickness, -BorderThickness);
            var iimg = inner.GetComponent<Image>();
            iimg.color = bg;
            iimg.raycastTarget = false;

            return outer;
        }

        private void CreateTinyButton(Transform parent, string name, string label, Vector2 pos, Action onClick)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = new Vector2(1f, 0.5f);
            rt.anchorMax = new Vector2(1f, 0.5f);
            rt.pivot = new Vector2(1f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = new Vector2(18f, 18f);
            go.GetComponent<Image>().color = new Color(0.11f, 0.16f, 0.25f, 0.95f);
            go.GetComponent<Button>().onClick.AddListener(() => onClick?.Invoke());
            CreateLabel(go.transform, "Txt", label, 12, FontStyle.Bold, GoldTitleColor,
                TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        }

        private Text CreateLabel(Transform parent, string name, string text, int size, FontStyle style,
            Color col, TextAnchor align, Vector2 aMin, Vector2 aMax, Vector2 oMin, Vector2 oMax)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = aMin; rt.anchorMax = aMax;
            rt.offsetMin = oMin; rt.offsetMax = oMax;
            var t = go.GetComponent<Text>();
            t.font = _font;
            t.text = text;
            t.fontSize = size;
            t.fontStyle = style;
            t.color = col;
            t.alignment = align;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            return t;
        }

        private static Sprite CreatePlayerArrowSprite()
        {
            const int s = 32;
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
            float cx = s * 0.5f, cy = s * 0.5f;
            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    float dx = (x - cx) / (s * 0.44f);
                    float dy = (y - cy) / (s * 0.44f);
                    // Seta limpa apontando para +Y (Norte) com recorte em V na base + núcleo safira
                    bool inBody = dy <= 0.95f && dy >= -0.70f && Mathf.Abs(dx) <= (0.95f - dy) * 0.52f;
                    bool inNotch = dy < -0.25f && Mathf.Abs(dx) < (-0.25f - dy) * 0.65f;
                    float coreDist = Mathf.Sqrt(dx * dx + (dy + 0.05f) * (dy + 0.05f));

                    if (coreDist < 0.24f)
                        tex.SetPixel(x, y, new Color(0.12f, 0.36f, 0.96f, 1f));
                    else if (coreDist < 0.31f)
                        tex.SetPixel(x, y, Color.white);
                    else if (inBody && !inNotch)
                    {
                        float edge = Mathf.Abs(dx) / Mathf.Max(0.01f, (0.95f - dy) * 0.52f);
                        tex.SetPixel(x, y, edge > 0.80f ? new Color(0.08f, 0.14f, 0.24f, 0.95f) : new Color(0.92f, 0.98f, 1f, 1f));
                    }
                    else
                        tex.SetPixel(x, y, Color.clear);
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f));
        }

        private static Sprite CreateCircleSprite(int s)
        {
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
            float c = (s - 1) * 0.5f, r = s * 0.45f;
            for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                {
                    float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c));
                    float a = Mathf.Clamp01((r - d) * 1.6f);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f));
        }

        private static Sprite CreateDiamondSprite(int s)
        {
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
            float c = (s - 1) * 0.5f, r = s * 0.44f;
            for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                {
                    float d = Mathf.Abs(x - c) + Mathf.Abs(y - c);
                    float a = Mathf.Clamp01((r - d) * 1.5f);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f));
        }
    }
}
