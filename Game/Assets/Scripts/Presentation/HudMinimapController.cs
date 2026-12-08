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
        public const float ChromeWidth = 220f;
        public const float HeaderHeight = 28f;
        public const float SquareFrameSize = 220f;
        public const float RootWidth = ChromeWidth;
        public const float RootHeight = HeaderHeight + SquareFrameSize;

        private const float MapViewSize = 204f;
        private const float BorderThickness = 2f;
        private const int WindowRadiusTiles = 24; // Janela 49x49 tiles ao redor do herói
        private const int RevealRadiusTiles = 10; // Raio de descoberta da névoa de guerra ao redor do herói
        private const int PixelsPerTile = 4;

        private static readonly Dictionary<string, HashSet<long>> ExploredTilesByMap = new Dictionary<string, HashSet<long>>();

        private static readonly Color ObsidianBg = new Color(0.04f, 0.06f, 0.11f, 0.94f);
        private static readonly Color SolarGoldBorder = new Color(0.76f, 0.59f, 0.24f, 0.92f);
        private static readonly Color GoldTitleColor = new Color(0.98f, 0.85f, 0.36f, 1f);
        private static readonly Color CyanAccent = new Color(0.16f, 0.90f, 1.00f, 1f);

        private GameBootstrapController _ctrl;
        private Font _font;

        private GameObject _rootObj;
        private Text _minimapChromeTitle;
        private Text _zoneTitleText;
        private Text _clockFooterText;
        private RawImage _mapRawImage;
        private RectTransform _mapContentRect;
        private RectTransform _markersLayer;
        private RectTransform _playerArrowRect;
        private RectTransform _missionCompassPointer;

        private Texture2D _mapTexture;
        private Sprite _playerArrowSprite;
        private Sprite _dotSprite;
        private Sprite _diamondSprite;

        private string _lastBakedSignature = "";
        private string _currentFogMapKey = "";
        private int _bakedCenterX;
        private int _bakedCenterZ;
        private int _lastRevealTileX = int.MinValue;
        private int _lastRevealTileZ = int.MinValue;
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
            MenuOpenState.BigMapOpen = mode == MinimapDisplayMode.BigOverlay; // estado central: rádio some com o mapa grande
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
            if (_displayMode == MinimapDisplayMode.BigOverlay) MenuOpenState.BigMapOpen = false;
            if (_mapTexture != null)
            {
                if (Application.isPlaying) Destroy(_mapTexture);
                else DestroyImmediate(_mapTexture);
            }
        }

        /// <summary>
        /// Chrome do minimapa para captura/editor: moldura quadrada frame_card_slot,
        /// título "MINIMAPA" e uma textura escura de mapa no poço (sem Bootstrap).
        /// </summary>
        public static GameObject BuildCapturePreview(Transform canvasRoot, Font font, string zone)
        {
            font = font ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var rootGo = new GameObject("MinimapPreview", typeof(RectTransform));
            rootGo.transform.SetParent(canvasRoot, false);
            var rootRt = (RectTransform)rootGo.transform;
            rootRt.anchorMin = rootRt.anchorMax = rootRt.pivot = new Vector2(1f, 1f);
            rootRt.anchoredPosition = new Vector2(-InventorySidebarLayout.MinimapRightMargin, -InventorySidebarLayout.MinimapTopOffset);
            rootRt.sizeDelta = new Vector2(RootWidth, RootHeight);

            var header = HudUiKit.CreateFramedRect(rootGo.transform, "MinimapHeader",
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                Vector2.zero, new Vector2(ChromeWidth, HeaderHeight), HudUiKit.TexPanelMain);
            var titleGo = new GameObject("MinimapTitle", typeof(RectTransform), typeof(Text), typeof(Shadow));
            titleGo.transform.SetParent(header.transform, false);
            var trt = (RectTransform)titleGo.transform;
            trt.anchorMin = Vector2.zero;
            trt.anchorMax = Vector2.one;
            trt.offsetMin = new Vector2(8f, 0f);
            trt.offsetMax = new Vector2(-8f, 0f);
            var title = titleGo.GetComponent<Text>();
            title.font = font;
            title.text = "MINIMAPA";
            title.fontSize = 13;
            title.fontStyle = FontStyle.Bold;
            title.alignment = TextAnchor.MiddleCenter;
            title.color = GoldTitleColor;
            title.raycastTarget = false;
            titleGo.GetComponent<Shadow>().effectColor = new Color(0f, 0f, 0f, 0.85f);
            titleGo.GetComponent<Shadow>().effectDistance = new Vector2(1f, -1f);

            var mapOuter = HudUiKit.CreateFramedRect(rootGo.transform, "MinimapFrame",
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -HeaderHeight), new Vector2(SquareFrameSize, SquareFrameSize), HudUiKit.TexCardSlot);
            var inner = HudUiKit.CreateInsetHost(mapOuter.transform, "MapWell", HudUiKit.InsetCardSlot);
            var mapGo = new GameObject("MapTex", typeof(RectTransform), typeof(RawImage));
            mapGo.transform.SetParent(inner, false);
            var mrt = (RectTransform)mapGo.transform;
            mrt.anchorMin = Vector2.zero;
            mrt.anchorMax = Vector2.one;
            mrt.offsetMin = mrt.offsetMax = Vector2.zero;
            var raw = mapGo.GetComponent<RawImage>();
            raw.texture = BuildPreviewMapTexture();
            raw.raycastTarget = false;

            var zoneGo = new GameObject("ZoneTitle", typeof(RectTransform), typeof(Text), typeof(Shadow));
            zoneGo.transform.SetParent(mapOuter.transform, false);
            var zrt = (RectTransform)zoneGo.transform;
            zrt.anchorMin = new Vector2(0f, 1f);
            zrt.anchorMax = new Vector2(1f, 1f);
            zrt.pivot = new Vector2(0.5f, 1f);
            zrt.anchoredPosition = new Vector2(0f, -8f);
            zrt.sizeDelta = new Vector2(-24f, 18f);
            var zoneTxt = zoneGo.GetComponent<Text>();
            zoneTxt.font = font;
            zoneTxt.text = string.IsNullOrEmpty(zone) ? "Khar-Dûn" : zone;
            zoneTxt.fontSize = 11;
            zoneTxt.fontStyle = FontStyle.Bold;
            zoneTxt.alignment = TextAnchor.MiddleCenter;
            zoneTxt.color = GoldTitleColor;
            zoneTxt.raycastTarget = false;
            zoneGo.GetComponent<Shadow>().effectColor = new Color(0f, 0f, 0f, 0.9f);
            zoneGo.GetComponent<Shadow>().effectDistance = new Vector2(1f, -1f);

            var north = HudUiKit.CreateFramedRect(mapOuter.transform, "NorthTag",
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-10f, -8f), new Vector2(28f, 20f), HudUiKit.TexPanelMain);
            var nGo = new GameObject("NTxt", typeof(RectTransform), typeof(Text));
            nGo.transform.SetParent(north.transform, false);
            var nrt = (RectTransform)nGo.transform;
            nrt.anchorMin = Vector2.zero;
            nrt.anchorMax = Vector2.one;
            nrt.offsetMin = nrt.offsetMax = Vector2.zero;
            var nTxt = nGo.GetComponent<Text>();
            nTxt.font = font;
            nTxt.text = "N";
            nTxt.fontSize = 10;
            nTxt.fontStyle = FontStyle.Bold;
            nTxt.alignment = TextAnchor.MiddleCenter;
            nTxt.color = GoldTitleColor;
            nTxt.raycastTarget = false;

            // Seta do herói no centro do poço
            var arrow = new GameObject("PlayerArrow", typeof(RectTransform), typeof(Image));
            arrow.transform.SetParent(inner, false);
            var art = (RectTransform)arrow.transform;
            art.anchorMin = art.anchorMax = art.pivot = new Vector2(0.5f, 0.5f);
            art.anchoredPosition = Vector2.zero;
            art.sizeDelta = new Vector2(16f, 18f);
            var aimg = arrow.GetComponent<Image>();
            aimg.sprite = HudUiKit.WhiteSprite;
            aimg.color = new Color(0.98f, 0.86f, 0.38f, 1f);
            aimg.raycastTarget = false;

            return rootGo;
        }

        internal static Texture2D BuildPreviewMapTexture(int size = 256)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGB24, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                name = "MinimapPreviewTex"
            };
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float u = x / (float)(size - 1);
                    float v = y / (float)(size - 1);
                    // Terreno escuro (não é arte de moldura: só o poço do mapa na captura).
                    float n = Mathf.PerlinNoise(u * 6.4f + 2.1f, v * 6.4f + 0.7f);
                    float n2 = Mathf.PerlinNoise(u * 14f + 8f, v * 14f + 3f);
                    float ridge = Mathf.Abs(n - 0.5f) * 2f;
                    Color land = Color.Lerp(
                        new Color(0.07f, 0.10f, 0.11f),
                        new Color(0.16f, 0.22f, 0.18f),
                        n);
                    Color rock = new Color(0.18f, 0.17f, 0.14f);
                    Color water = new Color(0.05f, 0.08f, 0.13f);
                    Color c = n < 0.32f ? water : Color.Lerp(land, rock, ridge * 0.45f);
                    c = Color.Lerp(c, new Color(0.10f, 0.14f, 0.10f), n2 * 0.25f);
                    // Grade sutil
                    if (x % 32 == 0 || y % 32 == 0)
                        c = Color.Lerp(c, new Color(0.20f, 0.24f, 0.22f), 0.22f);
                    // Trilha
                    float path = 1f - Mathf.Abs((u * 0.7f + 0.15f) - v);
                    if (path > 0.94f)
                        c = Color.Lerp(c, new Color(0.28f, 0.24f, 0.16f), (path - 0.94f) / 0.06f);
                    pixels[y * size + x] = c;
                }
            }
            // Marcador de missão (ponto dourado) e um portal ciano — só para o poço não parecer vazio.
            StampDot(pixels, size, (int)(size * 0.62f), (int)(size * 0.72f), 3, new Color(0.95f, 0.82f, 0.28f));
            StampDot(pixels, size, (int)(size * 0.28f), (int)(size * 0.40f), 3, new Color(0.20f, 0.85f, 0.95f));
            tex.SetPixels(pixels);
            tex.Apply(false, false);
            return tex;
        }

        private static void StampDot(Color[] pixels, int size, int cx, int cy, int r, Color col)
        {
            for (int y = cy - r; y <= cy + r; y++)
            for (int x = cx - r; x <= cx + r; x++)
            {
                if ((uint)x >= (uint)size || (uint)y >= (uint)size) continue;
                float d = Vector2.Distance(new Vector2(x, y), new Vector2(cx, cy));
                if (d <= r)
                    pixels[y * size + x] = Color.Lerp(pixels[y * size + x], col, 1f - d / (r + 0.5f));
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
            rootRt.sizeDelta = new Vector2(RootWidth, RootHeight);

            // 1. HEADER: título "MINIMAPA" (legível) + zoom. A zona vai para dentro do poço do mapa.
            var headerFrame = CreateFramedBox(_rootObj.transform, "MinimapHeader",
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                Vector2.zero, new Vector2(ChromeWidth, HeaderHeight), HudUiKit.TexPanelMain);

            _minimapChromeTitle = CreateLabel(headerFrame.transform, "MinimapTitle", "MINIMAPA", 13, FontStyle.Bold,
                GoldTitleColor, TextAnchor.MiddleCenter,
                new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(8f, 0f), new Vector2(-46f, 0f));

            // Botões discretos de Zoom (- / +) no canto do header
            CreateTinyButton(headerFrame.transform, "BtnZoomOut", "−", new Vector2(-24f, 0f), ZoomOut);
            CreateTinyButton(headerFrame.transform, "BtnZoomIn", "+", new Vector2(-4f, 0f), ZoomIn);

            // 2. MOLDURA QUADRADA frame_card_slot — o mapa preenche o poço interno.
            var mapOuter = CreateFramedBox(_rootObj.transform, "MinimapFrame",
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -HeaderHeight), new Vector2(SquareFrameSize, SquareFrameSize), HudUiKit.TexCardSlot);

            // Viewport com máscara (onde o mapa desliza suavemente sob o herói centralizado)
            var maskGo = new GameObject("MinimapMask", typeof(RectTransform), typeof(Image), typeof(RectMask2D));
            maskGo.transform.SetParent(mapOuter.transform, false);
            var maskRt = (RectTransform)maskGo.transform;
            maskRt.anchorMin = Vector2.zero;
            maskRt.anchorMax = Vector2.one;
            HudUiKit.PadWithNormalizedInsets(maskRt, HudUiKit.InsetCardSlot);
            maskGo.GetComponent<Image>().color = new Color(0.03f, 0.05f, 0.09f, 1f);

            _zoneTitleText = CreateLabel(mapOuter.transform, "ZoneTitle", "Terra Nova", 11, FontStyle.Bold,
                GoldTitleColor, TextAnchor.MiddleCenter,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(16f, -22f), new Vector2(-16f, -4f));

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
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-10f, -8f), new Vector2(28f, 22f), HudUiKit.TexPanelMain);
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

            // Seta dourada do Norte de Missão (orbita a borda do viewport quando o objetivo ativo está fora da janela)
            var missionPtrGo = new GameObject("MissionNorthPointer", typeof(RectTransform), typeof(Image));
            missionPtrGo.transform.SetParent(maskGo.transform, false);
            _missionCompassPointer = (RectTransform)missionPtrGo.transform;
            _missionCompassPointer.anchorMin = new Vector2(0.5f, 0.5f);
            _missionCompassPointer.anchorMax = new Vector2(0.5f, 0.5f);
            _missionCompassPointer.pivot = new Vector2(0.5f, 0.5f);
            _missionCompassPointer.anchoredPosition = Vector2.zero;
            _missionCompassPointer.sizeDelta = new Vector2(22f, 22f);
            var mPtrImg = missionPtrGo.GetComponent<Image>();
            mPtrImg.sprite = HudRightRailStyle.MissionArrow;
            mPtrImg.raycastTarget = false;
            missionPtrGo.SetActive(false);

            // 3. FOOTER PILL sobre a base da moldura quadrada (não alonga o bloco).
            var footerGo = CreateFramedBox(mapOuter.transform, "MinimapFooter",
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 6f), new Vector2(100f, 22f), HudUiKit.TexPanelMain);
            var footerBtn = footerGo.AddComponent<Button>();
            footerBtn.onClick.AddListener(() => _showCoordsInFooter = !_showCoordsInFooter);

            _clockFooterText = CreateLabel(footerGo.transform, "ClockFooterTxt", "12:00", 12, FontStyle.Bold,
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

            // 3. Névoa de Guerra (oculta o mapa até o herói passar por lá) + Re-bake suave da textura local
            int heroTileX = Mathf.RoundToInt(session.HeroWorldX);
            int heroTileZ = Mathf.RoundToInt(session.HeroWorldZ);
            string mapKey = $"{planet?.PlanetId ?? "sector"}_{grid.Seed}";
            _currentFogMapKey = mapKey;
            bool fogChanged = RevealTilesAroundHero(mapKey, heroTileX, heroTileZ);

            bool movedFar = Mathf.Abs(heroTileX - _bakedCenterX) > 3 || Mathf.Abs(heroTileZ - _bakedCenterZ) > 3;
            string sig = $"{planet?.PlanetId}_{grid.Seed}_{grid.Biome}_{grid.ModifiedChunkCount}";
            if (_mapTexture == null || sig != _lastBakedSignature || movedFar || fogChanged)
            {
                _bakedCenterX = heroTileX;
                _bakedCenterZ = heroTileZ;
                BakeGridTexture(grid, planet != null ? planet.Biome : grid.Biome, _bakedCenterX, _bakedCenterZ, mapKey, heroTileX, heroTileZ);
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

        private static long PackTileCoord(int tx, int tz) => ((long)tx << 32) ^ (uint)tz;

        private bool RevealTilesAroundHero(string mapKey, int heroTileX, int heroTileZ)
        {
            if (!ExploredTilesByMap.TryGetValue(mapKey, out var set))
            {
                set = new HashSet<long>();
                ExploredTilesByMap[mapKey] = set;
                _lastRevealTileX = int.MinValue;
                _lastRevealTileZ = int.MinValue;
            }
            if (heroTileX == _lastRevealTileX && heroTileZ == _lastRevealTileZ)
                return false;
            _lastRevealTileX = heroTileX;
            _lastRevealTileZ = heroTileZ;

            int r2 = RevealRadiusTiles * RevealRadiusTiles;
            for (int dz = -RevealRadiusTiles; dz <= RevealRadiusTiles; dz++)
            {
                for (int dx = -RevealRadiusTiles; dx <= RevealRadiusTiles; dx++)
                {
                    if (dx * dx + dz * dz <= r2)
                        set.Add(PackTileCoord(heroTileX + dx, heroTileZ + dz));
                }
            }
            return true;
        }

        private bool IsTileExplored(string mapKey, int tx, int tz)
        {
            return !string.IsNullOrEmpty(mapKey)
                && ExploredTilesByMap.TryGetValue(mapKey, out var set)
                && set.Contains(PackTileCoord(tx, tz));
        }

        private void BakeGridTexture(WorldGrid3D grid, PlanetBiome biome, int centerX, int centerZ, string mapKey, int heroTileX, int heroTileZ)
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
            ExploredTilesByMap.TryGetValue(mapKey, out var exploredSet);
            int liveR2 = RevealRadiusTiles * RevealRadiusTiles;
            Color fogShroud = new Color(0.018f, 0.028f, 0.060f, 1f);

            for (int tzOff = 0; tzOff < tiles; tzOff++)
            {
                int tz = minZ + tzOff;
                for (int txOff = 0; txOff < tiles; txOff++)
                {
                    int tx = minX + txOff;
                    bool explored = exploredSet != null && exploredSet.Contains(PackTileCoord(tx, tz));
                    Color c;
                    if (!explored)
                    {
                        // Território inexplorado: 100% oculto até o jogador passar
                        bool gridDot = (tx % 6 == 0) && (tz % 6 == 0);
                        c = gridDot ? new Color(0.055f, 0.085f, 0.145f, 1f) : fogShroud;
                    }
                    else
                    {
                        var cell = grid.PeekTile(tx, tz);
                        c = ResolveCellColor(cell, biome);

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

                        // Memória explorada fora da visão imediata fica levemente escurecida para destacar o halo atual
                        int ddx = tx - heroTileX;
                        int ddz = tz - heroTileZ;
                        if (ddx * ddx + ddz * ddz > liveR2)
                            c = Color.Lerp(c, fogShroud, 0.42f);
                    }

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

            bool missionPointerShown = false;
            float pulse = Application.isPlaying ? (0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 4.4f)) : 1f;
            float halfView = MapViewSize * 0.5f - 14f;

            for (int i = 0; i < _markerPool.Count; i++)
            {
                var go = _markerPool[i];
                if (i >= _frameMarkers.Count)
                {
                    if (go.activeSelf) go.SetActive(false);
                    continue;
                }

                var data = _frameMarkers[i];
                // Esconde inimigos, portais e construções em território ainda não explorado (missão e aliados atravessam névoa)
                if (data.Kind != MinimapMarkerKind.QuestObjective
                    && data.Kind != MinimapMarkerKind.Ally
                    && !IsTileExplored(_currentFogMapKey, Mathf.RoundToInt(data.WorldX), Mathf.RoundToInt(data.WorldZ)))
                {
                    if (go.activeSelf) go.SetActive(false);
                    continue;
                }
                float nx = (data.WorldX - (_bakedCenterX - WindowRadiusTiles)) / windowSpan;
                float nz = (data.WorldZ - (_bakedCenterZ - WindowRadiusTiles)) / windowSpan;
                bool outOfWindow = nx < 0f || nx > 1f || nz < 0f || nz > 1f;
                if (outOfWindow)
                {
                    if (go.activeSelf) go.SetActive(false);
                    if (data.Kind == MinimapMarkerKind.QuestObjective && _missionCompassPointer != null && !missionPointerShown)
                    {
                        float dx = data.WorldX - session.HeroWorldX;
                        float dz = data.WorldZ - session.HeroWorldZ;
                        if (dx * dx + dz * dz > 0.01f)
                        {
                            float k = halfView / Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dz), 1e-3f);
                            _missionCompassPointer.gameObject.SetActive(true);
                            _missionCompassPointer.anchoredPosition = new Vector2(dx * k, dz * k);
                            float angleDeg = Mathf.Atan2(dx, dz) * Mathf.Rad2Deg;
                            _missionCompassPointer.localEulerAngles = new Vector3(0f, 0f, -angleDeg);
                            float psz = 21f + pulse * 4f;
                            _missionCompassPointer.sizeDelta = new Vector2(psz, psz);
                            missionPointerShown = true;
                        }
                    }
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
                        float qsz = 19f + pulse * 3f;
                        rt.sizeDelta = new Vector2(qsz, qsz);
                        img.sprite = _dotSprite;
                        img.color = Color.Lerp(new Color(0.95f, 0.72f, 0.16f, 0.96f), new Color(1f, 0.94f, 0.62f, 1f), pulse * 0.5f);
                        if (txt != null) { txt.text = "!"; txt.color = new Color(0.10f, 0.06f, 0.01f, 1f); txt.fontSize = 15; }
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

            if (_missionCompassPointer != null && !missionPointerShown && _missionCompassPointer.gameObject.activeSelf)
                _missionCompassPointer.gameObject.SetActive(false);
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
            return Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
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
            return Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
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
            return Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
        }
    }
}
