using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Navigation;
using PlanetDiscover.Presentation.UI;
using UnityEngine;
using UnityEngine.UI;

namespace PlanetDiscover.Presentation
{
    public enum KharDunMinimapMode
    {
        Corner = 0,    // topo-direita (padrão)
        Expanded = 1,  // mapa inteiro centralizado, translúcido
        Hidden = 2
    }

    /// <summary>
    /// Fonte de dados do minimapa (a cena real implementa; testes usam um falso).
    /// Coordenadas de célula no mesmo sistema do WalkGridNavGraph (X oeste→leste, Y norte→sul).
    /// </summary>
    public interface IKharDunMinimapSource
    {
        WalkGridNavGraph Nav { get; }
        string ZoneTitle { get; }
        bool IsCave { get; }
        Transform Hero { get; }
        Transform Partner { get; }
        /// <summary>Yaw da câmera (graus). O minimapa do canto gira junto: "para cima" = para onde a câmera olha.</summary>
        float CameraYawDegrees { get; }
        void CollectMarkers(List<KharDunHudMinimap.Marker> into);
    }

    /// <summary>
    /// Minimapa holográfico das cenas de Khar-Dûn (Cratera, Caverna dos 4 Pilares, Cidade do Koor).
    /// Antes ele só existia no HUD do GameBootstrap (cena PlanetDiscover), que é destruído no LoadScene,
    /// então nas cenas jogáveis não havia minimapa nenhum. Este é montado pelo próprio KharDunSceneRuntimeController.
    /// - Vidro escuro + aro neon fino (HudRightRailStyle), topo-direita, abaixo do toggle de Atalhos.
    /// - Textura assada do grafo de navegação (piso por altura, contorno ciano nas bordas, grade holográfica).
    /// - Névoa de guerra por célula (revela ~26 m ao redor do herói; memória por cena enquanto o jogo roda).
    /// - Seta do herói, parceiro, inimigos vivos, chefe e baús fechados.
    /// - N alterna: canto → mapa inteiro → oculto → canto.
    /// </summary>
    public sealed class KharDunHudMinimap : MonoBehaviour
    {
        public enum MarkerKind { Enemy = 0, Boss = 1, Chest = 2, Ally = 3, Exit = 4 }

        public struct Marker
        {
            public MarkerKind Kind;
            public float WorldX;
            public float WorldZ;
        }

        public const string RootName = "PD_KharDunMinimap";
        public const int PadCells = 12;
        public const int PixelsPerCell = 8;
        public const float RevealMeters = 26f;
        public const float DefaultViewMeters = 84f;
        public const float MinViewMeters = 44f;
        public const float MaxViewMeters = 150f;
        public const float ExpandedWidth = 760f;
        private const int MarkerPool = 64;

        private static readonly Dictionary<string, float[]> FogMemory = new Dictionary<string, float[]>();

        private IKharDunMinimapSource _src;
        private Font _font;
        private RectTransform _root;
        private RectTransform _well;
        private RawImage _map;
        private RawImage _fog;
        private RectTransform _markers;
        private RectTransform _arrow;
        private Text _zone;
        private RectTransform _northTag;
        private Image _glow;
        private RectTransform _zoomHost;
        private Texture2D _baseTex;
        private Texture2D _fogTex;
        private float[] _fogCells;
        private Color32[] _fogPx;
        private bool _fogDirty;
        private int _texW, _texH; // em células, com padding
        private int _bakedSignature = -1;
        private float _viewMeters = DefaultViewMeters;
        private float _markerTimer;
        private float _sigTimer;
        private int _lastHeroCellX = int.MinValue, _lastHeroCellY = int.MinValue;
        private KharDunMinimapMode _mode = KharDunMinimapMode.Corner;
        private readonly List<Image> _pool = new List<Image>(MarkerPool);
        private readonly List<Marker> _scratch = new List<Marker>(64);

        public KharDunMinimapMode Mode => _mode;
        public bool IsVisible => _root != null && _root.gameObject.activeSelf;
        public RectTransform Root => _root;
        public float ViewMeters => _viewMeters;
        public Texture2D BaseTexture => _baseTex;
        public float RevealedFraction
        {
            get
            {
                if (_fogCells == null || _fogCells.Length == 0) return 0f;
                int n = 0; for (int i = 0; i < _fogCells.Length; i++) if (_fogCells[i] > 0.5f) n++;
                return n / (float)_fogCells.Length;
            }
        }

        public static KharDunMinimapMode NextMode(KharDunMinimapMode m) => (KharDunMinimapMode)(((int)m + 1) % 3);

        public static KharDunHudMinimap Build(Transform canvasRoot, Font font, IKharDunMinimapSource source)
        {
            if (canvasRoot == null || source == null) return null;
            var existing = canvasRoot.GetComponentInChildren<KharDunHudMinimap>(true);
            if (existing != null) { existing._src = source; existing.Rebake(force: true); return existing; }
            var go = new GameObject(RootName, typeof(RectTransform), typeof(KharDunHudMinimap));
            go.transform.SetParent(canvasRoot, false);
            var mm = go.GetComponent<KharDunHudMinimap>();
            mm._src = source;
            mm._font = font != null ? font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            mm.BuildUi();
            mm.Rebake(force: true);
            mm.ApplyMode();
            mm.Tick(0f, forceMarkers: true);
            HudSafeArea.Changed -= mm.OnInsetChanged;
            HudSafeArea.Changed += mm.OnInsetChanged; // OnEnable não roda em edit mode
            return mm;
        }

        public void CycleMode() => SetMode(NextMode(_mode));

        public void SetMode(KharDunMinimapMode mode)
        {
            _mode = mode;
            ApplyMode();
            Tick(0f, forceMarkers: true);
        }

        public void ZoomIn() { _viewMeters = Mathf.Clamp(_viewMeters / 1.25f, MinViewMeters, MaxViewMeters); Tick(0f, true); }
        public void ZoomOut() { _viewMeters = Mathf.Clamp(_viewMeters * 1.25f, MinViewMeters, MaxViewMeters); Tick(0f, true); }

        private void OnEnable()
        {
            HudSafeArea.Changed -= OnInsetChanged;
            HudSafeArea.Changed += OnInsetChanged;
        }

        private void OnDisable() => HudSafeArea.Changed -= OnInsetChanged;

        private void OnInsetChanged()
        {
            if (this == null) { HudSafeArea.Changed -= OnInsetChanged; return; } // destruído sem OnDestroy (edit mode)
            if (_mode == KharDunMinimapMode.Corner) ApplyMode();
        }

        private void OnDestroy()
        {
            HudSafeArea.Changed -= OnInsetChanged;
            if (_baseTex != null) DestroyTex(_baseTex);
            if (_fogTex != null) DestroyTex(_fogTex);
        }

        private static void DestroyTex(Texture2D t)
        {
            if (Application.isPlaying) Destroy(t); else DestroyImmediate(t);
        }

        private void LateUpdate() => Tick(Time.unscaledDeltaTime, forceMarkers: false);

        // ================== UI ==================
        private void BuildUi()
        {
            _root = (RectTransform)transform;
            var panel = HudRightRailStyle.AddImage(_root, "Glass", HudRightRailStyle.GlassPanel, Color.white);
            HudRightRailStyle.Stretch(panel, -6f); // o halo do sprite fica para fora do retângulo útil
            _glow = HudRightRailStyle.AddImage(_root, "RimPulse", HudRightRailStyle.GlowRim, new Color(0.40f, 0.88f, 1f, 0.0f));
            HudRightRailStyle.Stretch(_glow, -6f);

            // Cabeçalho: zona + keycap N
            _zone = HudRightRailStyle.AddText(_root, "Zone", _font, "", 12, HudRightRailStyle.NeonCyan, TextAnchor.MiddleLeft);
            var zrt = (RectTransform)_zone.transform;
            zrt.anchorMin = new Vector2(0f, 1f);
            zrt.anchorMax = new Vector2(1f, 1f);
            zrt.pivot = new Vector2(0.5f, 1f);
            zrt.offsetMin = new Vector2(HudRightRailStyle.PadM, -HudRightRailStyle.PadS - HudRightRailStyle.MinimapHeaderHeight);
            zrt.offsetMax = new Vector2(-(HudRightRailStyle.PadS + 32f), -HudRightRailStyle.PadS);
            _zone.horizontalOverflow = HorizontalWrapMode.Wrap;
            HudRightRailStyle.AddKeycap(_root, "KeyN", _font, "N", new Vector2(1f, 1f), new Vector2(-HudRightRailStyle.PadS - 2f, -HudRightRailStyle.PadS - 2f), 16f);

            // Poço do mapa
            var wellBg = HudRightRailStyle.AddImage(_root, "Well", HudRightRailStyle.SlotWell, Color.white);
            _well = (RectTransform)wellBg.transform;
            _well.anchorMin = Vector2.zero;
            _well.anchorMax = Vector2.one;
            _well.pivot = new Vector2(0.5f, 0.5f);
            _well.offsetMin = new Vector2(HudRightRailStyle.PadS, HudRightRailStyle.PadS);
            _well.offsetMax = new Vector2(-HudRightRailStyle.PadS, -(HudRightRailStyle.PadS + HudRightRailStyle.MinimapHeaderHeight + HudRightRailStyle.PadS));

            var maskGo = new GameObject("Mask", typeof(RectTransform), typeof(RectMask2D));
            maskGo.transform.SetParent(_well, false);
            HudRightRailStyle.Stretch((RectTransform)maskGo.transform, 2f);
            var mask = (RectTransform)maskGo.transform;

            _map = NewRaw(mask, "Map");
            _fog = NewRaw(mask, "Fog");
            var mk = new GameObject("Markers", typeof(RectTransform));
            mk.transform.SetParent(mask, false);
            _markers = (RectTransform)mk.transform;
            HudRightRailStyle.Stretch(_markers);

            var arrowImg = HudRightRailStyle.AddImage(mask, "PlayerArrow", HudRightRailStyle.PlayerArrow, Color.white, sliced: false);
            _arrow = HudRightRailStyle.Place(arrowImg, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(22f, 22f));

            var rim = HudRightRailStyle.AddImage(_well, "WellRim", HudRightRailStyle.RimOnly, Color.white);
            HudRightRailStyle.Stretch(rim);

            // Norte: marca que orbita a borda do poço conforme a câmera gira
            var north = HudRightRailStyle.AddText(mask, "North", _font, "N", 11, new Color(1f, 0.86f, 0.42f, 1f), TextAnchor.MiddleCenter);
            _northTag = HudRightRailStyle.Place(north, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 90f), new Vector2(16f, 14f));

            // Zoom − / +
            var zh = new GameObject("Zoom", typeof(RectTransform));
            zh.transform.SetParent(_well, false);
            _zoomHost = (RectTransform)zh.transform;
            HudRightRailStyle.Place(_zoomHost, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-6f, 6f), new Vector2(44f, 18f));
            ZoomButton(_zoomHost, "ZoomOut", "−", new Vector2(0f, 0f), ZoomOut);
            ZoomButton(_zoomHost, "ZoomIn", "+", new Vector2(24f, 0f), ZoomIn);

            for (int i = 0; i < MarkerPool; i++)
            {
                var m = HudRightRailStyle.AddImage(_markers, "M" + i, HudRightRailStyle.GlowDot, Color.white, sliced: false);
                HudRightRailStyle.Place(m, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(10f, 10f));
                m.gameObject.SetActive(false);
                _pool.Add(m);
            }
        }

        private void ZoomButton(Transform parent, string name, string glyph, Vector2 pos, Action onClick)
        {
            var img = HudRightRailStyle.AddImage(parent, name, HudRightRailStyle.Chip, Color.white);
            img.raycastTarget = true;
            HudRightRailStyle.Place(img, Vector2.zero, Vector2.zero, Vector2.zero, pos, new Vector2(20f, 18f));
            var btn = img.gameObject.AddComponent<Button>();
            btn.targetGraphic = img;
            var cb = btn.colors; cb.highlightedColor = new Color(0.75f, 0.95f, 1f, 1f); cb.pressedColor = new Color(0.55f, 0.80f, 1f, 1f); btn.colors = cb;
            btn.onClick.AddListener(() => onClick());
            var t = HudRightRailStyle.AddText(img.transform, "G", _font, glyph, 13, new Color(0.82f, 0.96f, 1f, 1f), TextAnchor.MiddleCenter);
            HudRightRailStyle.Stretch(t);
        }

        private static RawImage NewRaw(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(RawImage));
            go.transform.SetParent(parent, false);
            HudRightRailStyle.Stretch((RectTransform)go.transform);
            var r = go.GetComponent<RawImage>();
            r.raycastTarget = false;
            return r;
        }

        private void ApplyMode()
        {
            if (_root == null) return;
            if (_mode == KharDunMinimapMode.Hidden)
            {
                _root.gameObject.SetActive(false);
                return;
            }
            _root.gameObject.SetActive(true);
            var nav = _src?.Nav;
            if (_mode == KharDunMinimapMode.Expanded && nav != null)
            {
                float aspect = nav.Height / (float)Mathf.Max(1, nav.Width);
                float wellW = ExpandedWidth - 2f * HudRightRailStyle.PadS;
                float h = HudRightRailStyle.PadS + HudRightRailStyle.MinimapHeaderHeight + HudRightRailStyle.PadS + wellW * aspect + HudRightRailStyle.PadS;
                _root.anchorMin = _root.anchorMax = _root.pivot = new Vector2(0.5f, 0.5f);
                _root.anchoredPosition = new Vector2(0f, 20f);
                _root.sizeDelta = new Vector2(ExpandedWidth, h);
                if (_map != null) _map.color = new Color(1f, 1f, 1f, 0.92f);
                if (_zoomHost != null) _zoomHost.gameObject.SetActive(false);
            }
            else
            {
                if (HudRightRailStyle.YieldsToSidebar(HudSafeArea.RightInset))
                {
                    _root.gameObject.SetActive(false); // inventário aberto: cede o canto (volta ao fechar)
                    return;
                }
                _root.anchorMin = _root.anchorMax = _root.pivot = new Vector2(1f, 1f);
                _root.anchoredPosition = new Vector2(-HudRightRailStyle.RightMargin - HudSafeArea.RightInset, -HudRightRailStyle.MinimapTop);
                _root.sizeDelta = new Vector2(HudRightRailStyle.MinimapWidth, HudRightRailStyle.MinimapHeight);
                if (_map != null) _map.color = Color.white;
                if (_zoomHost != null) _zoomHost.gameObject.SetActive(true);
            }
        }

        // ================== Bake ==================
        private int Signature(WalkGridNavGraph nav)
        {
            int h = nav.Width * 73856093 ^ nav.Height * 19349663;
            for (int y = 0; y < nav.Height; y++)
                for (int x = 0; x < nav.Width; x++)
                    if (nav.IsTerrainWalkable(x, y)) h = h * 31 + (x * 7 + y * 131);
            return h;
        }

        public void Rebake(bool force)
        {
            var nav = _src?.Nav;
            if (nav == null) return;
            int sig = Signature(nav);
            if (!force && sig == _bakedSignature) return;
            _bakedSignature = sig;
            if (_zone != null) _zone.text = (_src.ZoneTitle ?? "").ToUpperInvariant();

            _texW = nav.Width + 2 * PadCells;
            _texH = nav.Height + 2 * PadCells;
            var px = BakeBase(nav, _src.IsCave, PadCells, PixelsPerCell);
            if (_baseTex != null) DestroyTex(_baseTex);
            _baseTex = new Texture2D(_texW * PixelsPerCell, _texH * PixelsPerCell, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                name = "PD_KharDunMinimapBase"
            };
            _baseTex.SetPixels32(px);
            _baseTex.Apply(false, false);
            _map.texture = _baseTex;

            string key = (_src.ZoneTitle ?? "zone") + "_" + nav.Width + "x" + nav.Height;
            if (!FogMemory.TryGetValue(key, out _fogCells) || _fogCells == null || _fogCells.Length != _texW * _texH)
            {
                _fogCells = new float[_texW * _texH];
                FogMemory[key] = _fogCells;
            }
            if (_fogTex == null || _fogTex.width != _texW || _fogTex.height != _texH)
            {
                if (_fogTex != null) DestroyTex(_fogTex);
                _fogTex = new Texture2D(_texW, _texH, TextureFormat.RGBA32, false)
                {
                    filterMode = FilterMode.Bilinear,
                    wrapMode = TextureWrapMode.Clamp,
                    name = "PD_KharDunMinimapFog"
                };
                _fogPx = new Color32[_texW * _texH];
            }
            _fog.texture = _fogTex;
            _fogDirty = true;
            _lastHeroCellX = int.MinValue;
        }

        /// <summary>Pixels da textura base (Y da textura = sul→norte). Público para teste.</summary>
        public static Color32[] BakeBase(WalkGridNavGraph nav, bool cave, int pad, int ppc)
        {
            int cw = nav.Width + 2 * pad, ch = nav.Height + 2 * pad;
            int w = cw * ppc, h = ch * ppc;
            var px = new Color32[w * h];
            Color voidA = cave ? new Color(0.010f, 0.016f, 0.032f, 1f) : new Color(0.016f, 0.022f, 0.042f, 1f);
            Color voidB = cave ? new Color(0.022f, 0.030f, 0.060f, 1f) : new Color(0.030f, 0.036f, 0.066f, 1f);
            Color floorLo = cave ? new Color(0.060f, 0.135f, 0.180f, 1f) : new Color(0.150f, 0.150f, 0.150f, 1f);
            Color floorHi = cave ? new Color(0.130f, 0.255f, 0.300f, 1f) : new Color(0.300f, 0.262f, 0.200f, 1f);
            if (!cave)
            {
                floorLo = new Color(0.120f, 0.140f, 0.150f, 1f);
                floorHi = new Color(0.285f, 0.270f, 0.215f, 1f);
            }
            Color edge = new Color(0.40f, 0.92f, 1.00f, 1f);
            Color contour = new Color(0.62f, 0.86f, 0.98f, 1f);
            Color gridC = new Color(0.30f, 0.55f, 0.85f, 1f);

            for (int py = 0; py < h; py++)
            {
                int cyTex = py / ppc;                       // célula na textura (0 = sul)
                int gy = (nav.Height - 1) - (cyTex - pad);  // célula no grafo (0 = norte)
                float fy = (py % ppc + 0.5f) / ppc;         // 0..1 dentro da célula (para cima)
                for (int pxi = 0; pxi < w; pxi++)
                {
                    int gx = pxi / ppc - pad;
                    float fx = (pxi % ppc + 0.5f) / ppc;
                    bool walk = nav.IsTerrainWalkable(gx, gy);
                    Color c;
                    if (!walk)
                    {
                        float n = Hash(pxi >> 2, py >> 2) * 0.5f + Hash(pxi >> 4, py >> 4) * 0.5f;
                        c = Color.Lerp(voidA, voidB, n);
                        // hachura diagonal discreta
                        if (((pxi + py) % 9) == 0) c = Color.Lerp(c, new Color(0.08f, 0.12f, 0.20f, 1f), 0.35f);
                    }
                    else
                    {
                        int e = nav.Elevation(gx, gy);
                        float t = Mathf.Clamp01(e / 3.5f);
                        c = Color.Lerp(floorLo, floorHi, t);
                        float n = Hash(pxi >> 1, py >> 1);
                        c = Color.Lerp(c, c * 1.12f, n * 0.5f);
                        // borda: lado da célula vizinho não-andável → linha neon de ~1,5 px
                        float edgeW = 1.6f / ppc;
                        float ed = 0f;
                        if (fx < edgeW && !nav.IsTerrainWalkable(gx - 1, gy)) ed = 1f;
                        if (fx > 1f - edgeW && !nav.IsTerrainWalkable(gx + 1, gy)) ed = 1f;
                        if (fy > 1f - edgeW && !nav.IsTerrainWalkable(gx, gy - 1)) ed = 1f; // norte = cima
                        if (fy < edgeW && !nav.IsTerrainWalkable(gx, gy + 1)) ed = 1f;
                        if (ed > 0f) c = Color.Lerp(c, edge, 0.85f);
                        else
                        {
                            // degrau de altura → contorno fino
                            float cw2 = 1.0f / ppc;
                            bool step =
                                (fx < cw2 && nav.IsTerrainWalkable(gx - 1, gy) && nav.Elevation(gx - 1, gy) != e) ||
                                (fy > 1f - cw2 && nav.IsTerrainWalkable(gx, gy - 1) && nav.Elevation(gx, gy - 1) != e);
                            if (step) c = Color.Lerp(c, contour, 0.30f);
                        }
                    }
                    // grade holográfica a cada 4 células
                    int cellX = pxi / ppc, cellY = py / ppc;
                    if ((pxi % ppc == 0 && cellX % 4 == 0) || (py % ppc == 0 && cellY % 4 == 0))
                        c = Color.Lerp(c, gridC, walk ? 0.10f : 0.07f);
                    px[py * w + pxi] = c;
                }
            }
            return px;
        }

        private static float Hash(int x, int y)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263);
                h = (h ^ (h >> 13)) * 1274126177u;
                return ((h ^ (h >> 16)) & 0xFFFF) / 65535f;
            }
        }

        /// <summary>Revela a névoa num raio (em células) ao redor da célula do herói. Público para teste.</summary>
        public static bool RevealAround(float[] cells, int texW, int texH, int pad, int heroGx, int heroGyFromNorth, int navHeight, float radiusCells)
        {
            bool changed = false;
            int cx = heroGx + pad;
            int cy = (navHeight - 1 - heroGyFromNorth) + pad;
            int r = Mathf.CeilToInt(radiusCells + 2f);
            for (int y = cy - r; y <= cy + r; y++)
            {
                if (y < 0 || y >= texH) continue;
                for (int x = cx - r; x <= cx + r; x++)
                {
                    if (x < 0 || x >= texW) continue;
                    float d = Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy));
                    float v = Mathf.Clamp01((radiusCells - d) / 2.5f + 0.25f);
                    int i = y * texW + x;
                    if (v > cells[i] + 0.01f) { cells[i] = v; changed = true; }
                }
            }
            return changed;
        }

        // ================== Tick ==================
        public void Tick(float dt, bool forceMarkers)
        {
            if (_src == null || _root == null || !_root.gameObject.activeSelf) return;
            var nav = _src.Nav;
            if (nav == null) return;

            _sigTimer -= dt;
            if (_sigTimer <= 0f) { _sigTimer = 2f; Rebake(force: false); }
            if (_baseTex == null) return;

            var hero = _src.Hero;
            Vector3 hp = hero != null ? hero.position : new Vector3(nav.Width * nav.TileSize * 0.5f, 0f, nav.Height * nav.TileSize * 0.5f);

            // Névoa
            if (nav.WorldToCell(hp.x, hp.z, out int hgx, out int hgy) && (hgx != _lastHeroCellX || hgy != _lastHeroCellY))
            {
                _lastHeroCellX = hgx; _lastHeroCellY = hgy;
                if (RevealAround(_fogCells, _texW, _texH, PadCells, hgx, hgy, nav.Height, RevealMeters / nav.TileSize)) _fogDirty = true;
            }
            if (_fogDirty && _fogTex != null)
            {
                _fogDirty = false;
                for (int i = 0; i < _fogCells.Length; i++)
                {
                    float a = 1f - _fogCells[i];
                    _fogPx[i] = new Color32(3, 5, 12, (byte)Mathf.RoundToInt(a * 236f));
                }
                _fogTex.SetPixels32(_fogPx);
                _fogTex.Apply(false, false);
            }

            // Janela de visão (em células da textura com padding)
            float wellW = _well.rect.width - 4f, wellH = _well.rect.height - 4f; // máscara tem 2 px de recuo
            float yaw = 0f;
            float centerX, centerY, pxPerCell, imgW, imgH;
            if (_mode == KharDunMinimapMode.Expanded)
            {
                centerX = PadCells + nav.Width * 0.5f;
                centerY = PadCells + nav.Height * 0.5f;
                pxPerCell = Mathf.Min(wellW / nav.Width, wellH / nav.Height);
                imgW = wellW; imgH = wellH;
            }
            else
            {
                yaw = _src.CameraYawDegrees;
                float side = Mathf.Max(wellW, wellH);
                float spanCells = _viewMeters / nav.TileSize;
                pxPerCell = side / spanCells;
                imgW = imgH = side * 1.4143f; // quadrado maior: gira sem mostrar canto vazio
                centerX = PadCells + hp.x / nav.TileSize;
                centerY = PadCells + hp.z / nav.TileSize;
            }
            float cellsW = imgW / pxPerCell, cellsH = imgH / pxPerCell;
            var uv = new Rect((centerX - cellsW * 0.5f) / _texW, (centerY - cellsH * 0.5f) / _texH, cellsW / _texW, cellsH / _texH);
            PlaceMapLayer(_map, imgW, imgH, yaw, uv);
            PlaceMapLayer(_fog, imgW, imgH, yaw, uv);
            float cy0 = Mathf.Cos(yaw * Mathf.Deg2Rad), sy0 = Mathf.Sin(yaw * Mathf.Deg2Rad);
            Vector2 Rot(Vector2 v) => new Vector2(v.x * cy0 - v.y * sy0, v.x * sy0 + v.y * cy0);
            Vector2 ToLocal(float wx, float wz) =>
                Rot(new Vector2((PadCells + wx / nav.TileSize - centerX) * pxPerCell, (PadCells + wz / nav.TileSize - centerY) * pxPerCell));

            if (_northTag != null)
            {
                bool corner = _mode != KharDunMinimapMode.Expanded;
                _northTag.gameObject.SetActive(true);
                var nd = Rot(new Vector2(0f, 1f));
                float rad = Mathf.Min(wellW, wellH) * 0.5f - 9f;
                // no quadrado, empurra até a borda
                float k = rad / Mathf.Max(Mathf.Abs(nd.x), Mathf.Abs(nd.y), 1e-3f);
                _northTag.anchoredPosition = corner ? nd * Mathf.Min(k, rad * 1.30f) : new Vector2(0f, wellH * 0.5f - 9f);
            }

            // Seta do herói
            if (_arrow != null)
            {
                _arrow.anchoredPosition = ToLocal(hp.x, hp.z);
                if (hero != null)
                {
                    Vector3 f = hero.forward; f.y = 0f;
                    if (f.sqrMagnitude > 1e-4f)
                        _arrow.localEulerAngles = new Vector3(0f, 0f, -(Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg - yaw));
                }
                float s = _mode == KharDunMinimapMode.Expanded ? 26f : 22f;
                _arrow.sizeDelta = new Vector2(s, s);
            }

            // Pulso lento do aro neon
            if (_glow != null)
            {
                float t = Application.isPlaying ? Time.unscaledTime : 0f;
                _glow.color = new Color(0.40f, 0.88f, 1f, 0.10f + 0.08f * (0.5f + 0.5f * Mathf.Sin(t * 1.6f)));
            }

            _markerTimer -= dt;
            if (!forceMarkers && _markerTimer > 0f) return;
            _markerTimer = 0.1f;
            _scratch.Clear();
            _src.CollectMarkers(_scratch);
            if (_src.Partner != null)
                _scratch.Add(new Marker { Kind = MarkerKind.Ally, WorldX = _src.Partner.position.x, WorldZ = _src.Partner.position.z });

            int used = 0;
            float halfW = wellW * 0.5f - 4f, halfH = wellH * 0.5f - 4f;
            for (int i = 0; i < _scratch.Count && used < _pool.Count; i++)
            {
                var m = _scratch[i];
                // escondido pela névoa? (aliado sempre aparece)
                if (m.Kind != MarkerKind.Ally && !IsRevealed(nav, m.WorldX, m.WorldZ)) continue;
                var p = ToLocal(m.WorldX, m.WorldZ);
                if (Mathf.Abs(p.x) > halfW || Mathf.Abs(p.y) > halfH) continue;
                var img = _pool[used++];
                img.gameObject.SetActive(true);
                var rt = (RectTransform)img.transform;
                rt.anchoredPosition = p;
                switch (m.Kind)
                {
                    case MarkerKind.Enemy:
                        img.sprite = HudRightRailStyle.GlowDot; img.color = new Color(1f, 0.30f, 0.32f, 1f); rt.sizeDelta = new Vector2(11f, 11f); break;
                    case MarkerKind.Boss:
                        img.sprite = HudRightRailStyle.GlowDiamond; img.color = new Color(1f, 0.26f, 0.62f, 1f); rt.sizeDelta = new Vector2(18f, 18f); break;
                    case MarkerKind.Chest:
                        img.sprite = HudRightRailStyle.GlowDiamond; img.color = new Color(1f, 0.82f, 0.30f, 1f); rt.sizeDelta = new Vector2(13f, 13f); break;
                    case MarkerKind.Exit:
                        img.sprite = HudRightRailStyle.GlowDiamond; img.color = new Color(0.60f, 0.50f, 1f, 1f); rt.sizeDelta = new Vector2(14f, 14f); break;
                    default:
                        img.sprite = HudRightRailStyle.GlowDot; img.color = new Color(0.40f, 0.70f, 1f, 1f); rt.sizeDelta = new Vector2(12f, 12f); break;
                }
            }
            for (int i = used; i < _pool.Count; i++)
                if (_pool[i].gameObject.activeSelf) _pool[i].gameObject.SetActive(false);
        }

        private static void PlaceMapLayer(RawImage raw, float w, float h, float yaw, Rect uv)
        {
            var r = raw.rectTransform;
            r.anchorMin = r.anchorMax = r.pivot = new Vector2(0.5f, 0.5f);
            r.anchoredPosition = Vector2.zero;
            r.sizeDelta = new Vector2(w, h);
            r.localEulerAngles = new Vector3(0f, 0f, yaw);
            raw.uvRect = uv;
        }

        private bool IsRevealed(WalkGridNavGraph nav, float wx, float wz)
        {
            if (_fogCells == null) return true;
            int cx = Mathf.FloorToInt(wx / nav.TileSize) + PadCells;
            int cy = Mathf.FloorToInt(wz / nav.TileSize) + PadCells;
            if (cx < 0 || cy < 0 || cx >= _texW || cy >= _texH) return false;
            return _fogCells[cy * _texW + cx] > 0.45f;
        }

        public static void ClearFogMemoryForTests() => FogMemory.Clear();
    }

    /// <summary>Adaptador da cena real de Khar-Dûn para o minimapa.</summary>
    public sealed class KharDunMinimapSceneSource : IKharDunMinimapSource
    {
        private readonly KharDunSceneRuntimeController _ctrl;
        private readonly List<KharDunWorldCombatController.SfxEnemyView> _enemies = new List<KharDunWorldCombatController.SfxEnemyView>(48);
        private TreasureChestInteractable3D[] _chests = Array.Empty<TreasureChestInteractable3D>();
        private float _nextChestScan;

        public KharDunMinimapSceneSource(KharDunSceneRuntimeController ctrl) { _ctrl = ctrl; }

        public WalkGridNavGraph Nav => _ctrl != null ? _ctrl.NavGraph : null;
        public bool IsCave => _ctrl != null && _ctrl.IsDarkCavernScene;
        public Transform Hero => _ctrl != null ? _ctrl.HeroTransform : null;
        public Transform Partner => _ctrl != null ? _ctrl.PartnerTransform : null;
        public float CameraYawDegrees => _ctrl != null && _ctrl.TacticalCamera != null ? _ctrl.TacticalCamera.transform.eulerAngles.y : 0f;

        public string ZoneTitle
        {
            get
            {
                if (_ctrl == null) return "";
                switch (_ctrl.SceneKind)
                {
                    case KharDunSceneKind.CenarioA_CrateraDaNave: return "Cratera da Nave";
                    case KharDunSceneKind.CenarioB_CavernaDos4Pilares: return "Caverna dos 4 Pilares";
                    default: return "Cidade do Koor";
                }
            }
        }

        public void CollectMarkers(List<KharDunHudMinimap.Marker> into)
        {
            if (_ctrl == null) return;
            var wc = _ctrl.WorldCombat;
            if (wc != null)
            {
                wc.SfxCollectEnemies(_enemies);
                for (int i = 0; i < _enemies.Count; i++)
                {
                    var e = _enemies[i];
                    if (e.T == null || e.Hp <= 0) continue;
                    if (e.State == KharDunWorldCombatController.SfxEnemyState.Dying || e.State == KharDunWorldCombatController.SfxEnemyState.Dead) continue;
                    if (!e.T.gameObject.activeInHierarchy) continue;
                    into.Add(new KharDunHudMinimap.Marker { Kind = KharDunHudMinimap.MarkerKind.Enemy, WorldX = e.T.position.x, WorldZ = e.T.position.z });
                }
                var boss = wc.SfxBossTransform;
                if (boss != null && boss.gameObject.activeInHierarchy)
                    into.Add(new KharDunHudMinimap.Marker { Kind = KharDunHudMinimap.MarkerKind.Boss, WorldX = boss.position.x, WorldZ = boss.position.z });
            }
            float now = Time.realtimeSinceStartup;
            if (now >= _nextChestScan)
            {
                _nextChestScan = now + 2f;
                _chests = UnityEngine.Object.FindObjectsByType<TreasureChestInteractable3D>(FindObjectsSortMode.None);
            }
            for (int i = 0; i < _chests.Length; i++)
            {
                var c = _chests[i];
                if (c == null || c.IsOpened || !c.gameObject.activeInHierarchy) continue;
                into.Add(new KharDunHudMinimap.Marker { Kind = KharDunHudMinimap.MarkerKind.Chest, WorldX = c.transform.position.x, WorldZ = c.transform.position.z });
            }
        }
    }
}
