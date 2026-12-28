using System;
using System.Collections;
using System.Collections.Generic;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Monsters;
using PlanetDiscover.Core.Navigation;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Presentation.Monsters;
using PlanetDiscover.Presentation.UI;
using UnityEngine;
using UnityEngine.EventSystems;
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
    /// Extensão opcional de <see cref="IKharDunMinimapSource"/> para cenários com acompanhantes extras
    /// em campo (ex.: Kael / Aelira em Khar-Dûn, Aurelia em Vael-Mora) para que todos os membros ativos
    /// da equipe se desmaterializem juntos no teletransporte para a Nave-Mãe.
    /// </summary>
    public interface IKharDunExtraBeamTargetsSource
    {
        void CollectExtraBeamTargets(List<Transform> into);
    }

    public struct HabitatMapLabel
    {
        public string Name;
        public float WorldX;
        public float WorldZ;
        public Color Tint;
        public bool Discovered;
    }

    public struct FastTravelMapPoint
    {
        public string CheckpointId;
        public string Label;
        public float WorldX;
        public float WorldZ;
        public bool Unlocked;
    }

    public interface IKharDunHabitatMapSource
    {
        void CollectHabitatLabels(List<HabitatMapLabel> into);
    }

    public interface IKharDunFastTravelSource
    {
        void CollectFastTravelPoints(List<FastTravelMapPoint> into);
        bool TryFastTravelTo(string checkpointId);
    }

    /// <summary>
    /// Minimapa holográfico das cenas de Khar-Dûn (Cratera, Caverna dos 4 Pilares, Cidade do Koor).
    /// Antes ele só existia no HUD do GameBootstrap (cena PlanetDiscover), que é destruído no LoadScene,
    /// então nas cenas jogáveis não havia minimapa nenhum. Este é montado pelo próprio KharDunSceneRuntimeController.
    /// - Vidro escuro + aro neon fino (HudRightRailStyle), topo-direita, abaixo do toggle de Atalhos.
    /// - Textura assada do grafo de navegação (piso por altura, contorno ciano nas bordas, grade holográfica).
    /// - Névoa de guerra por célula (revela ~26 m ao redor do herói; memória por cena enquanto o jogo roda).
    /// - Seta do herói, parceiro, inimigos vivos, chefe e baús fechados.
    /// - Botão compacto ao lado esquerdo com silhueta sendo desmaterializada (estilo Star Trek) para teletransporte à Nave-Mãe.
    /// - N alterna: canto → mapa inteiro → oculto → canto.
    /// </summary>
    public sealed class KharDunHudMinimap : MonoBehaviour
    {
        public enum MarkerKind { Enemy = 0, Boss = 1, Chest = 2, Ally = 3, Exit = 4, Base = 5, Mission = 6, Checkpoint = 7, JackpotCollector = 8 }

        public struct Marker
        {
            public MarkerKind Kind;
            public float WorldX;
            public float WorldZ;
            /// <summary>Rótulo curto opcional (usado em <see cref="MarkerKind.Mission"/> e marcadores AlwaysVisible como chefes).</summary>
            public string Label;
            /// <summary>Quando true, ignora a névoa de guerra e gruda na borda do minimapa (ex.: chefes ativos marcados após o Portão de Luz).</summary>
            public bool AlwaysVisible;
        }

        public const string RootName = "PD_KharDunMinimap";
        public const string BeamButtonName = "BeamToShipButton";
        public const int PadCells = 12;
        public const int PixelsPerCell = 8;
        public const float RevealMeters = 16f;
        public const float DefaultViewMeters = 84f;
        public const float MinViewMeters = 44f;
        public const float MaxViewMeters = 150f;
        public const float ExpandedWidth = 760f;
        private const int MarkerPool = 64;
        private const int MissionPathDotPool = 36;
        private const string FogPrefPrefix = "PD_MinimapFogV2_";

        private static readonly Dictionary<string, float[]> FogMemory = new Dictionary<string, float[]>();
        private static readonly HashSet<string> SavedFogKeys = new HashSet<string>();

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
        private Text _baseTag;
        private readonly List<Text> _alwaysVisibleTags = new List<Text>();
        private bool _baseMarked;
        private float _baseWorldX;
        private float _baseWorldZ;
        private RectTransform _missionPointer;
        private RectTransform _missionBeacon;
        private Image _missionPulseRing;
        private Text _missionExclam;
        private Image _missionBar;
        private Text _missionBarText;
        private bool _hasActiveMission;
        private bool _missionClampedToEdge;
        private float _missionWorldX;
        private float _missionWorldZ;
        private string _missionLabel = "";
        private Image _jackpotPulseRing;
        private Image _jackpotGlowHalo;
        private Image _jackpotIcon;
        private Text _jackpotTag;
        private RectTransform _collectorLegendHost;
        private bool _hasJackpotFromSource;
        private float _jackpotSourceWorldX;
        private float _jackpotSourceWorldZ;
        private string _jackpotSourceLabel = "";
        private bool _hasActiveJackpot;
        private bool _jackpotClampedToEdge;
        private Image _glow;
        private RectTransform _zoomHost;
        // ===== Mapa de área grande (modo Expanded): relevo 3D leve, silhuetas de marcos, pan/zoom, recentrar =====
        private RectTransform _maskRt;
        private RawImage _shadow, _wallSide, _wallTop;
        private Texture2D _reliefTex, _shadowTex;
        private RectTransform _lmRoot;
        private readonly List<Image> _lmSil = new List<Image>();
        private readonly List<Image> _lmShadow = new List<Image>();
        private readonly List<KharDunMapLandmark> _landmarks = new List<KharDunMapLandmark>(64);
        private bool _landmarksDirty = true;
        private Image _vignette;
        private RectTransform _dragSurface;
        private Text _legend, _hint, _zoomLabel;
        private RectTransform _closeBtn, _recenterBtn;
        private Vector2 _pan, _panTarget;       // em células (x leste, y norte), relativo ao centro do mapa
        private float _userZoom = 1f, _zoomTarget = 1f;
        private float _expFit = 1f;             // px por célula com o mapa inteiro cabendo no poço
        private Vector2 _parallax, _parallaxTarget;
        private bool _ptrOwned, _dragging;
        private Vector2 _lastParentSize;
        public const string PointerSource = "AreaMap";
        public const float ExpMinZoom = 1f;
        public const float ExpMaxZoom = 6f;
        public const float ExpandedHeaderHeight = 34f;
        public const float ExpandedFooterHeight = 30f;
        /// <summary>O ponteiro está sobre o mapa grande: a roda do mouse dá zoom no mapa (e não na câmera do jogo).</summary>
        public static bool PointerCapturesScroll { get; private set; }
        public float UserZoom => _userZoom;
        public float ZoomTarget => _zoomTarget;
        public Vector2 PanCells => _pan;
        public bool IsDraggingMap => _dragging;
        public int LandmarkCount => _landmarks.Count;
        public RectTransform DragSurface => _dragSurface;
        // Botão compacto estilo Star Trek (ao lado do minimapa) para teletransporte imediato à Nave-Mãe
        private RectTransform _beamHost;
        private Button _beamBtn;
        private Image _beamGlow;
        private Image _beamIcon;
        private RectTransform _beamScanBar;
        private GameObject _beamTooltip;
        private Text _beamTooltipText;
        private bool _beamHovered;
        private bool _beamingToShip;
        private Action _onTeleportToShip;
        private Func<bool> _canTeleportToShip;
        private Texture2D _baseTex;
        private Texture2D _fogTex;
        private float[] _fogCells;
        private float[] _visionCells;
        private Color32[] _fogPx;
        private bool _fogDirty;
        private bool _fogSavePending;
        private float _fogSaveTimer;
        private string _fogKey = "";
        private int _texW, _texH; // em células, com padding
        private int _bakedSignature = -1;
        private float _viewMeters = DefaultViewMeters;
        private float _markerTimer;
        private float _pathTimer;
        private float _sigTimer;
        private int _lastHeroCellX = int.MinValue, _lastHeroCellY = int.MinValue;
        private KharDunMinimapMode _mode = KharDunMinimapMode.Corner;
        private readonly List<Image> _pool = new List<Image>(MarkerPool);
        private readonly List<Image> _missionPathDots = new List<Image>(MissionPathDotPool);
        private readonly List<NavPoint> _missionPathPoints = new List<NavPoint>(128);
        private readonly List<Marker> _scratch = new List<Marker>(64);
        // ===== Habitats & Viagem Rápida (modo Expanded [M]) =====
        private sealed class FastTravelChipRef
        {
            public RectTransform Root;
            public Button Button;
            public Text Label;
            public string CheckpointId;
        }
        private IKharDunHabitatMapSource _habitatSourceOverride;
        private IKharDunFastTravelSource _fastTravelSourceOverride;
        private RectTransform _habitatLabelRoot;
        private readonly List<Text> _habitatLabelPool = new List<Text>(16);
        private readonly List<HabitatMapLabel> _habitatLabels = new List<HabitatMapLabel>(16);
        private RectTransform _fastTravelHost;
        private Text _fastTravelHeader;
        private readonly List<FastTravelChipRef> _fastTravelChips = new List<FastTravelChipRef>(12);
        private readonly List<FastTravelMapPoint> _fastTravelPoints = new List<FastTravelMapPoint>(16);

        public int ActiveHabitatLabelCount { get; private set; }
        public int ActiveFastTravelChipCount { get; private set; }

        public void SetHabitatMapSource(IKharDunHabitatMapSource source)
        {
            _habitatSourceOverride = source;
            if (_mode == KharDunMinimapMode.Expanded) Tick(0f, forceMarkers: true);
        }

        public void SetFastTravelSource(IKharDunFastTravelSource source)
        {
            _fastTravelSourceOverride = source;
            if (_mode == KharDunMinimapMode.Expanded) Tick(0f, forceMarkers: true);
        }

        public bool TriggerFastTravel(string checkpointId)
        {
            var source = ResolveFastTravelSource();
            if (source == null || string.IsNullOrEmpty(checkpointId)) return false;
            if (!source.TryFastTravelTo(checkpointId)) return false;
            SetMode(KharDunMinimapMode.Corner);
            return true;
        }

        private IKharDunHabitatMapSource ResolveHabitatMapSource()
            => _habitatSourceOverride ?? (_src as IKharDunHabitatMapSource);

        private IKharDunFastTravelSource ResolveFastTravelSource()
            => _fastTravelSourceOverride ?? (_src as IKharDunFastTravelSource);

        public static float EffectiveRevealMeters(WalkGridNavGraph nav)
        {
            if (nav == null) return RevealMeters;
            return nav.TileSize >= 6f ? Mathf.Max(RevealMeters, nav.TileSize * 4.5f) : RevealMeters;
        }

        public KharDunMinimapMode Mode => _mode;
        public bool IsVisible => _root != null && _root.gameObject.activeSelf;
        public RectTransform Root => _root;
        public RectTransform BeamButtonRect => _beamHost;
        public Button BeamToShipButton => _beamBtn;
        public bool HasBeamToShipHandler => _onTeleportToShip != null;
        public bool IsBeamButtonVisible => _beamHost != null && _beamHost.gameObject.activeSelf && IsVisible;
        public bool IsBeamingToShip => _beamingToShip;
        public float ViewMeters => _viewMeters;
        public Texture2D BaseTexture => _baseTex;
        public bool IsBaseRevealed => _baseMarked;
        public bool HasActiveMissionBeacon => _hasActiveMission;
        public bool IsMissionClampedToEdge => _missionClampedToEdge;
        public int ActiveMissionPathDotCount { get; private set; }
        public string DisplayedMissionBanner =>
            _missionBarText != null && _missionBar != null && _missionBar.gameObject.activeSelf ? _missionBarText.text : "";
        public RectTransform MissionPointerRect => _missionPointer;
        public RectTransform MissionBeaconRect => _missionBeacon;
        public bool HasActiveJackpotCollectorMarker => _hasActiveJackpot;
        public bool IsJackpotCollectorClampedToEdge => _jackpotClampedToEdge;
        public RectTransform JackpotCollectorIconRect => _jackpotIcon != null ? (RectTransform)_jackpotIcon.transform : null;
        public RectTransform JackpotCollectorPulseRingRect => _jackpotPulseRing != null ? (RectTransform)_jackpotPulseRing.transform : null;
        public Image JackpotCollectorIconImage => _jackpotIcon;

        /// <summary>Registra o teletransporte quântico para a Nave-Mãe e exibe o botão compacto ao lado do minimapa.</summary>
        public void SetTeleportToShipHandler(Action onTeleportToShip, Func<bool> canTeleport = null)
        {
            _onTeleportToShip = onTeleportToShip;
            _canTeleportToShip = canTeleport;
            RefreshBeamButtonVisibility();
        }

        /// <summary>Seta de bússola 8-direções (relativa à câmera do minimapa) ou "●" quando já está em cima do objetivo.</summary>
        public static string CompassArrowForLocalDirection(Vector2 localDir, float distanceMeters)
        {
            if (distanceMeters < 5f || localDir.sqrMagnitude < 1e-4f) return "●";
            // localDir: +Y = frente da câmera (topo do minimapa), +X = direita da câmera
            float deg = Mathf.Atan2(localDir.x, localDir.y) * Mathf.Rad2Deg;
            if (deg < 0f) deg += 360f;
            int sector = Mathf.FloorToInt((deg + 22.5f) / 45f) % 8;
            switch (sector)
            {
                case 0: return "↑";
                case 1: return "↗";
                case 2: return "→";
                case 3: return "↘";
                case 4: return "↓";
                case 5: return "↙";
                case 6: return "←";
                default: return "↖";
            }
        }

        /// <summary>Formata o banner compacto do Norte de Missão: "★ ENTRADA DA CAVERNA · 64m ↗".</summary>
        public static string FormatMissionBanner(string label, int distanceMeters, Vector2 localDir)
        {
            string clean = string.IsNullOrWhiteSpace(label) ? "MISSÃO ATIVA" : label.Trim().ToUpperInvariant();
            int meters = Mathf.Max(0, distanceMeters);
            return $"★ {clean} · {meters}m {CompassArrowForLocalDirection(localDir, meters)}";
        }

        /// <summary>
        /// Revela a névoa de guerra ao redor da Base/Acampamento e fixa a marcação pulsante
        /// "BASE" no minimapa e no mapa expandido (chamado 1x quando o jogador fica com vida baixa).
        /// </summary>
        public void RevealAndMarkBase(float worldX, float worldZ)
        {
            _baseMarked = true;
            _baseWorldX = worldX;
            _baseWorldZ = worldZ;
            var nav = _src?.Nav;
            if (nav != null && _fogCells != null && nav.WorldToCell(worldX, worldZ, out int bgx, out int bgy))
            {
                if (RevealAround(_fogCells, _texW, _texH, PadCells, bgx, bgy, nav.Height, RevealMeters * 0.95f / nav.TileSize))
                {
                    _fogDirty = true;
                    _fogSavePending = true;
                }
            }
            Tick(0f, forceMarkers: true);
        }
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
            mm._font = font != null ? font : PlanetDiscover.Presentation.Party.PartyUiKit.BodyFont;
            mm.BuildUi();
            mm.Rebake(force: true);
            mm.ApplyMode();
            mm.Tick(0f, forceMarkers: true);
            HudSafeArea.Changed -= mm.OnInsetChanged;
            HudSafeArea.Changed += mm.OnInsetChanged; // OnEnable não roda em edit mode
            return mm;
        }

        /// <summary>Mesmo <see cref="Build"/>, um frame entre UI, bake do mapa e o 1º tick (sob o loading, t563u).</summary>
        public static System.Collections.IEnumerator BuildSliced(Transform canvasRoot, Font font, IKharDunMinimapSource source, Action<KharDunHudMinimap> onDone)
        {
            if (canvasRoot == null || source == null) { onDone?.Invoke(null); yield break; }
            var existing = canvasRoot.GetComponentInChildren<KharDunHudMinimap>(true);
            if (existing != null) { existing._src = source; existing.Rebake(force: true); onDone?.Invoke(existing); yield break; }
            var go = new GameObject(RootName, typeof(RectTransform), typeof(KharDunHudMinimap));
            go.transform.SetParent(canvasRoot, false);
            var mm = go.GetComponent<KharDunHudMinimap>();
            mm._src = source;
            mm._font = font != null ? font : PlanetDiscover.Presentation.Party.PartyUiKit.BodyFont;
            mm.BuildUi();
            onDone?.Invoke(mm);
            PlanetDiscover.Presentation.Loading.FrameTag.Init = "mm.ui";
            mm.enabled = false; // sem LateUpdate/Tick antes do bake
            yield return null;
            var rb = mm.RebakeSliced(true, 4.0); // bake por pixel ≤ 4 ms/frame (t564u: era ~50 ms num frame)
            while (rb.MoveNext()) { PlanetDiscover.Presentation.Loading.FrameTag.Init = "mm.bake"; yield return rb.Current; }
            PlanetDiscover.Presentation.Loading.FrameTag.Init = "mm.bake.end";
            yield return null;
            mm.enabled = true;
            mm.ApplyMode();
            mm.Tick(0f, forceMarkers: true);
            HudSafeArea.Changed -= mm.OnInsetChanged;
            HudSafeArea.Changed += mm.OnInsetChanged;
        }

        public void CycleMode() => SetMode(NextMode(_mode));

        /// <summary>Atalho [M]: abre/fecha o mapa expandido da fase atual (nunca oculta o minimapa ao fechar).</summary>
        public void ToggleExpanded() => SetMode(
            _mode == KharDunMinimapMode.Expanded ? KharDunMinimapMode.Corner : KharDunMinimapMode.Expanded);

        /// <summary>Fecha o mapa expandido da fase atual para o minimapa do canto; retorna true se consumiu o comando.</summary>
        public bool CloseExpandedIfOpen()
        {
            if (_mode != KharDunMinimapMode.Expanded) return false;
            SetMode(KharDunMinimapMode.Corner);
            return true;
        }

        public void SetMode(KharDunMinimapMode mode)
        {
            bool enteringExpanded = mode == KharDunMinimapMode.Expanded && _mode != KharDunMinimapMode.Expanded;
            _mode = mode;
            if (enteringExpanded) { ResetExpandedView(); _landmarksDirty = true; EnsureLandmarks(); } // re-lê a cena a cada abertura (props do dressing/ponte nascem depois do HUD)
            ApplyMode();
            Tick(0f, forceMarkers: true);
        }

        public void ZoomIn()
        {
            if (_mode == KharDunMinimapMode.Expanded) { SetExpandedZoom(_zoomTarget * 1.25f); return; }
            _viewMeters = Mathf.Clamp(_viewMeters / 1.25f, MinViewMeters, MaxViewMeters); Tick(0f, true);
        }

        public void ZoomOut()
        {
            if (_mode == KharDunMinimapMode.Expanded) { SetExpandedZoom(_zoomTarget / 1.25f); return; }
            _viewMeters = Mathf.Clamp(_viewMeters * 1.25f, MinViewMeters, MaxViewMeters); Tick(0f, true);
        }

        /// <summary>Zoom do mapa grande (limitado a [<see cref="ExpMinZoom"/>, <see cref="ExpMaxZoom"/>]); o pan é reajustado para caber.</summary>
        public void SetExpandedZoom(float zoom)
        {
            _zoomTarget = Mathf.Clamp(zoom, ExpMinZoom, ExpMaxZoom);
            ClampPan();
            if (!Application.isPlaying) { _userZoom = _zoomTarget; _pan = _panTarget; }
        }

        /// <summary>Move o mapa grande por um delta em células (norte = +y) e respeita os limites.</summary>
        public void PanBy(Vector2 deltaCells)
        {
            _panTarget += deltaCells;
            _pan += deltaCells;
            ClampPan();
        }

        /// <summary>Centraliza o mapa grande no herói (com zoom confortável).</summary>
        public void RecenterOnHero()
        {
            var nav = _src?.Nav;
            if (nav == null) return;
            var hero = _src.Hero;
            Vector2 p = Vector2.zero;
            if (hero != null)
                p = new Vector2((hero.position.x - nav.OriginX) / nav.TileSize - nav.Width * 0.5f, (hero.position.z - nav.OriginZ) / nav.TileSize - nav.Height * 0.5f);
            _zoomTarget = Mathf.Clamp(Mathf.Max(_zoomTarget, 2.2f), ExpMinZoom, ExpMaxZoom);
            _panTarget = p;
            ClampPan();
            if (!Application.isPlaying) { _userZoom = _zoomTarget; _pan = _panTarget; }
        }

        /// <summary>Volta ao mapa inteiro, sem pan.</summary>
        public void ResetExpandedView()
        {
            _zoomTarget = _userZoom = ExpMinZoom;
            _panTarget = _pan = Vector2.zero;
            _parallax = _parallaxTarget = Vector2.zero;
        }

        private void ClampPan()
        {
            var nav = _src?.Nav;
            if (nav == null) return;
            _panTarget = ClampPanTo(_panTarget, nav, _zoomTarget);
            _pan = ClampPanTo(_pan, nav, _userZoom);
        }

        public static Vector2 ClampPanTo(Vector2 pan, WalkGridNavGraph nav, float zoom)
        {
            zoom = Mathf.Max(1f, zoom);
            float lx = nav.Width * 0.5f * (1f - 1f / zoom) + 1f;
            float ly = nav.Height * 0.5f * (1f - 1f / zoom) + 1f;
            return new Vector2(Mathf.Clamp(pan.x, -lx, lx), Mathf.Clamp(pan.y, -ly, ly));
        }

        private void OnEnable()
        {
            HudSafeArea.Changed -= OnInsetChanged;
            HudSafeArea.Changed += OnInsetChanged;
            if (_mode == KharDunMinimapMode.Expanded && _src?.Nav != null)
                MenuOpenState.BigMapOpen = true;
        }

        private void OnDisable()
        {
            HudSafeArea.Changed -= OnInsetChanged;
            if (_mode == KharDunMinimapMode.Expanded)
                MenuOpenState.BigMapOpen = false;
        }

        private void OnInsetChanged()
        {
            if (this == null) { HudSafeArea.Changed -= OnInsetChanged; return; } // destruído sem OnDestroy (edit mode)
            if (_mode == KharDunMinimapMode.Corner) ApplyMode();
        }

        private void OnDestroy()
        {
            FlushFogPersistence();
            HudSafeArea.Changed -= OnInsetChanged;
            if (_mode == KharDunMinimapMode.Expanded) MenuOpenState.BigMapOpen = false;
            SetMapPointer(false);
            if (_reliefTex != null) DestroyTex(_reliefTex);
            if (_shadowTex != null) DestroyTex(_shadowTex);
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

            _maskRt = mask;
            _map = NewRaw(mask, "Map");
            // Relevo 3D leve: sombra suave + lado escuro + topo claro (deslocado = altura) das paredes reais do grafo de navegação
            _shadow = NewRaw(mask, "WallShadow");
            _wallSide = NewRaw(mask, "WallSide");
            _wallTop = NewRaw(mask, "WallTop");
            _shadow.color = new Color(0f, 0f, 0f, 0.5f);
            _wallSide.color = new Color(0.04f, 0.08f, 0.15f, 0.96f);
            _wallTop.color = new Color(0.30f, 0.47f, 0.64f, 0.96f);
            var lm = new GameObject("Landmarks", typeof(RectTransform));
            lm.transform.SetParent(mask, false);
            _lmRoot = (RectTransform)lm.transform;
            HudRightRailStyle.Stretch(_lmRoot);
            _fog = NewRaw(mask, "Fog");
            _vignette = HudRightRailStyle.AddImage(mask, "Vignette", KharDunMapLandmarks.Vignette(), Color.white, sliced: false);
            _vignette.raycastTarget = false;
            HudRightRailStyle.Stretch((RectTransform)_vignette.transform);
            _vignette.gameObject.SetActive(false);
            var hlGo = new GameObject("HabitatLabels", typeof(RectTransform));
            hlGo.transform.SetParent(mask, false);
            _habitatLabelRoot = (RectTransform)hlGo.transform;
            HudRightRailStyle.Stretch(_habitatLabelRoot);
            _habitatLabelRoot.gameObject.SetActive(false);
            var mk = new GameObject("Markers", typeof(RectTransform));
            mk.transform.SetParent(mask, false);
            _markers = (RectTransform)mk.transform;
            HudRightRailStyle.Stretch(_markers);

            // Superfície de interação (só no mapa grande): arrastar, roda, duplo clique, hover
            var dsGo = new GameObject("DragSurface", typeof(RectTransform), typeof(Image), typeof(KharDunMapDragSurface));
            dsGo.transform.SetParent(mask, false);
            _dragSurface = (RectTransform)dsGo.transform;
            HudRightRailStyle.Stretch(_dragSurface);
            var dsImg = dsGo.GetComponent<Image>();
            dsImg.color = new Color(0f, 0f, 0f, 0f);
            dsImg.raycastTarget = true;
            var ds = dsGo.GetComponent<KharDunMapDragSurface>();
            ds.OnHover = OnMapHover;
            ds.OnMove = OnMapPointerMove;
            ds.OnDragState = OnMapDragState;
            ds.OnDragDelta = OnMapDragDelta;
            ds.OnWheel = OnMapWheel;
            ds.OnDoubleClick = RecenterOnHero;
            dsGo.SetActive(false);

            var arrowImg = HudRightRailStyle.AddImage(mask, "PlayerArrow", HudRightRailStyle.PlayerArrow, Color.white, sliced: false);
            _arrow = HudRightRailStyle.Place(arrowImg, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(22f, 22f));

            var rim = HudRightRailStyle.AddImage(_well, "WellRim", HudRightRailStyle.RimOnly, Color.white);
            HudRightRailStyle.Stretch(rim);

            // Norte: marca discreta azul-prateada que orbita a borda do poço conforme a câmera gira
            var north = HudRightRailStyle.AddText(mask, "North", _font, "N", 10, new Color(0.78f, 0.88f, 0.98f, 0.80f), TextAnchor.MiddleCenter);
            _northTag = HudRightRailStyle.Place(north, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 90f), new Vector2(16f, 14f));

            // Zoom − / +
            var zh = new GameObject("Zoom", typeof(RectTransform));
            zh.transform.SetParent(_well, false);
            _zoomHost = (RectTransform)zh.transform;
            HudRightRailStyle.Place(_zoomHost, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-6f, 6f), new Vector2(44f, 18f));
            ZoomButton(_zoomHost, "ZoomOut", "−", new Vector2(0f, 0f), ZoomOut);
            ZoomButton(_zoomHost, "ZoomIn", "+", new Vector2(24f, 0f), ZoomIn);
            _recenterBtn = ZoomButton(_zoomHost, "Recenter", "CENTRALIZAR", new Vector2(48f, 0f), RecenterOnHero, 88f);
            _recenterBtn.gameObject.SetActive(false);
            _zoomLabel = HudRightRailStyle.AddText(_zoomHost, "ZoomLabel", _font, "100%", 11, new Color(0.70f, 0.92f, 1f, 0.9f), TextAnchor.MiddleRight);
            HudRightRailStyle.Place(_zoomLabel, Vector2.zero, Vector2.zero, new Vector2(1f, 0f), new Vector2(-6f, 0f), new Vector2(46f, 18f));
            _zoomLabel.gameObject.SetActive(false);

            // Painel de Viagem Rápida (checkpoints desbloqueados, apenas no mapa expandido [M])
            var ftGo = new GameObject("FastTravelPanel", typeof(RectTransform));
            ftGo.transform.SetParent(_well, false);
            _fastTravelHost = (RectTransform)ftGo.transform;
            _fastTravelHost.anchorMin = _fastTravelHost.anchorMax = new Vector2(0f, 1f);
            _fastTravelHost.pivot = new Vector2(0f, 1f);
            _fastTravelHost.anchoredPosition = new Vector2(12f, -44f);
            _fastTravelHost.sizeDelta = new Vector2(216f, 240f);
            _fastTravelHeader = HudRightRailStyle.AddText(
                _fastTravelHost,
                "Header",
                _font,
                ResolveFastTravelHeaderLabel(),
                10,
                new Color(0.56f, 0.94f, 0.88f, 0.92f),
                TextAnchor.MiddleLeft);
            _fastTravelHeader.raycastTarget = false;
            var ftHeaderRt = (RectTransform)_fastTravelHeader.transform;
            ftHeaderRt.anchorMin = ftHeaderRt.anchorMax = new Vector2(0f, 1f);
            ftHeaderRt.pivot = new Vector2(0f, 1f);
            ftHeaderRt.anchoredPosition = Vector2.zero;
            ftHeaderRt.sizeDelta = new Vector2(216f, 18f);
            var ftOut = _fastTravelHeader.gameObject.AddComponent<Outline>();
            ftOut.effectColor = new Color(0.02f, 0.04f, 0.08f, 0.90f);
            ftOut.effectDistance = new Vector2(1f, -1f);
            _fastTravelHost.gameObject.SetActive(false);

            for (int i = 0; i < MarkerPool; i++)
            {
                var m = HudRightRailStyle.AddImage(_markers, "M" + i, HudRightRailStyle.GlowDot, Color.white, sliced: false);
                HudRightRailStyle.Place(m, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(10f, 10f));
                m.gameObject.SetActive(false);
                _pool.Add(m);
            }

            // Trilha dourada A* do caminho até o objetivo ativo (sempre visível no minimapa)
            for (int i = 0; i < MissionPathDotPool; i++)
            {
                var pd = HudRightRailStyle.AddImage(_markers, "PathDot" + i, HudRightRailStyle.GlowDot, CosmicTheme.Gold, sliced: false);
                HudRightRailStyle.Place(pd, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(6f, 6f));
                pd.gameObject.SetActive(false);
                _missionPathDots.Add(pd);
            }

            // ===== Norte de Missão em destaque (anel radar + farol/seta dourada solar + faixa de destino) =====
            _missionPulseRing = HudRightRailStyle.AddImage(_markers, "MissionPulseRing", HudRightRailStyle.GlowRing, new Color(1f, 0.82f, 0.34f, 0.85f), sliced: false);
            HudRightRailStyle.Place(_missionPulseRing, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(26f, 26f));
            _missionPulseRing.gameObject.SetActive(false);

            var beaconImg = HudRightRailStyle.AddImage(_markers, "MissionBeacon", HudRightRailStyle.GlowDiamond, CosmicTheme.Gold, sliced: false);
            _missionBeacon = HudRightRailStyle.Place(beaconImg, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(18f, 18f));
            _missionBeacon.gameObject.SetActive(false);

            _missionExclam = HudRightRailStyle.AddText(_markers, "MissionExclam", _font, "!", 12, new Color(0.10f, 0.06f, 0.01f, 1f), TextAnchor.MiddleCenter);
            HudRightRailStyle.Place(_missionExclam, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(16f, 16f));
            _missionExclam.gameObject.SetActive(false);

            var pointerImg = HudRightRailStyle.AddImage(mask, "MissionNorthPointer", HudRightRailStyle.MissionArrow, Color.white, sliced: false);
            _missionPointer = HudRightRailStyle.Place(pointerImg, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(24f, 24f));
            _missionPointer.gameObject.SetActive(false);

            _missionBar = HudRightRailStyle.AddImage(_well, "MissionBanner", HudRightRailStyle.MissionPill, Color.white);
            var mbrt = (RectTransform)_missionBar.transform;
            mbrt.anchorMin = new Vector2(0f, 1f);
            mbrt.anchorMax = new Vector2(1f, 1f);
            mbrt.pivot = new Vector2(0.5f, 1f);
            mbrt.offsetMin = new Vector2(4f, -22f);
            mbrt.offsetMax = new Vector2(-4f, -4f);
            _missionBarText = HudRightRailStyle.AddText(_missionBar.transform, "Label", _font, "", 10, CosmicTheme.Gold, TextAnchor.MiddleCenter);
            _missionBarText.resizeTextForBestFit = true;
            _missionBarText.resizeTextMinSize = 8;
            _missionBarText.resizeTextMaxSize = 10;
            _missionBarText.horizontalOverflow = HorizontalWrapMode.Wrap;
            _missionBarText.verticalOverflow = VerticalWrapMode.Truncate;
            HudRightRailStyle.Stretch(_missionBarText, 3f);
            _missionBar.gameObject.SetActive(false);

            _baseTag = HudRightRailStyle.AddText(_markers, "BaseTag", _font, "BASE", 10, new Color(0.32f, 1f, 0.68f, 1f), TextAnchor.MiddleCenter);
            HudRightRailStyle.Place(_baseTag, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(44f, 14f));
            _baseTag.gameObject.SetActive(false);

            for (int ti = 0; ti < 8; ti++)
            {
                var bt = HudRightRailStyle.AddText(_markers, "BossTag_" + ti, _font, "", 9, new Color(1f, 0.78f, 0.42f, 1f), TextAnchor.MiddleCenter);
                bt.resizeTextForBestFit = true;
                bt.resizeTextMinSize = 7;
                bt.resizeTextMaxSize = 9;
                bt.horizontalOverflow = HorizontalWrapMode.Wrap;
                bt.verticalOverflow = VerticalWrapMode.Truncate;
                var btOut = bt.gameObject.AddComponent<Outline>();
                btOut.effectColor = new Color(0.03f, 0.04f, 0.08f, 0.92f);
                btOut.effectDistance = new Vector2(1f, -1f);
                HudRightRailStyle.Place(bt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(124f, 16f));
                bt.gameObject.SetActive(false);
                _alwaysVisibleTags.Add(bt);
            }

            // ===== Coletor Dourado (Jackpot): cristal dourado real PNG com halo e onda de radar pulsando =====
            _jackpotPulseRing = HudRightRailStyle.AddImage(_markers, "JackpotPulseRing", HudRightRailStyle.GlowRing, new Color(1f, 0.84f, 0.24f, 0.92f), sliced: false);
            HudRightRailStyle.Place(_jackpotPulseRing, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(28f, 28f));
            _jackpotPulseRing.gameObject.SetActive(false);

            _jackpotGlowHalo = HudRightRailStyle.AddImage(_markers, "JackpotGlowHalo", HudRightRailStyle.GlowDot, new Color(1f, 0.78f, 0.16f, 0.65f), sliced: false);
            HudRightRailStyle.Place(_jackpotGlowHalo, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(30f, 30f));
            _jackpotGlowHalo.gameObject.SetActive(false);

            _jackpotIcon = HudRightRailStyle.AddImage(_markers, "JackpotCrystalIcon", HudRightRailStyle.GoldenCrystalIcon, Color.white, sliced: false);
            _jackpotIcon.preserveAspect = true;
            HudRightRailStyle.Place(_jackpotIcon, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(26f, 26f));
            _jackpotIcon.gameObject.SetActive(false);

            _jackpotTag = HudRightRailStyle.AddText(_markers, "JackpotTag", _font, ResolveCollectorTagLabel(), 9, new Color(1f, 0.88f, 0.36f, 1f), TextAnchor.MiddleCenter);
            _jackpotTag.horizontalOverflow = HorizontalWrapMode.Overflow;
            var jtOut = _jackpotTag.gameObject.AddComponent<Outline>();
            jtOut.effectColor = new Color(0.08f, 0.04f, 0.01f, 0.94f);
            jtOut.effectDistance = new Vector2(1f, -1f);
            HudRightRailStyle.Place(_jackpotTag, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(68f, 14f));
            _jackpotTag.gameObject.SetActive(false);

            // Rodapé do mapa grande: legenda + dicas de controle
            _legend = HudRightRailStyle.AddText(_root, "Legend", _font,
                "<color=#FF4D52>●</color> Inimigo    <color=#FF429E>◆</color> Chefe    <color=#FFD14D>◆</color> Baú    <color=#9980FF>◆</color> Saída    <color=#3DF594>◆</color> Base    <color=#FFD157>◆</color> Missão    <color=#66B3FF>●</color> Aliado",
                12, new Color(0.78f, 0.92f, 1f, 0.92f), TextAnchor.MiddleLeft, FontStyle.Normal);
            _legend.supportRichText = true;
            _legend.horizontalOverflow = HorizontalWrapMode.Overflow;
            var lrt = (RectTransform)_legend.transform;
            lrt.anchorMin = new Vector2(0f, 0f); lrt.anchorMax = new Vector2(0.62f, 0f); lrt.pivot = new Vector2(0f, 0f);
            lrt.offsetMin = new Vector2(18f, 6f); lrt.offsetMax = new Vector2(0f, ExpandedFooterHeight - 6f);

            var legColGo = new GameObject("LegendCollector", typeof(RectTransform));
            legColGo.transform.SetParent(_root, false);
            _collectorLegendHost = (RectTransform)legColGo.transform;
            _collectorLegendHost.anchorMin = new Vector2(0f, 0f);
            _collectorLegendHost.anchorMax = new Vector2(0f, 0f);
            _collectorLegendHost.pivot = new Vector2(0f, 0f);
            _collectorLegendHost.anchoredPosition = new Vector2(540f, 6f);
            _collectorLegendHost.sizeDelta = new Vector2(100f, ExpandedFooterHeight - 12f);
            var legColIcon = HudRightRailStyle.AddImage(_collectorLegendHost, "Icon", HudRightRailStyle.GoldenCrystalIcon, Color.white, sliced: false);
            legColIcon.preserveAspect = true;
            HudRightRailStyle.Place(legColIcon, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0f), new Vector2(16f, 16f));
            var legColLbl = HudRightRailStyle.AddText(_collectorLegendHost, "Label", _font, "Coletor", 12, new Color(1f, 0.88f, 0.42f, 0.95f), TextAnchor.MiddleLeft, FontStyle.Normal);
            HudRightRailStyle.Place(legColLbl, new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0f, 0.5f), new Vector2(18f, 0f), Vector2.zero);
            ((RectTransform)legColLbl.transform).offsetMin = new Vector2(19f, 0f);
            ((RectTransform)legColLbl.transform).offsetMax = Vector2.zero;
            _collectorLegendHost.gameObject.SetActive(false);

            _hint = HudRightRailStyle.AddText(_root, "Hint", _font, "Arraste para mover  ·  Roda: zoom  ·  Duplo clique: centralizar  ·  M: fechar  ·  N: ocultar",
                11, new Color(0.62f, 0.80f, 0.92f, 0.80f), TextAnchor.MiddleRight, FontStyle.Normal);
            _hint.horizontalOverflow = HorizontalWrapMode.Overflow;
            var hrt = (RectTransform)_hint.transform;
            hrt.anchorMin = new Vector2(0.45f, 0f); hrt.anchorMax = new Vector2(1f, 0f); hrt.pivot = new Vector2(1f, 0f);
            hrt.offsetMin = new Vector2(0f, 6f); hrt.offsetMax = new Vector2(-18f, ExpandedFooterHeight - 6f);
            _legend.gameObject.SetActive(false);
            _hint.gameObject.SetActive(false);

            // Fechar (volta ao minimapa do canto)
            var closeImg = HudRightRailStyle.AddImage(_root, "Close", HudRightRailStyle.Chip, Color.white);
            closeImg.raycastTarget = true;
            _closeBtn = HudRightRailStyle.Place(closeImg, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-(HudRightRailStyle.PadS + 30f), -(HudRightRailStyle.PadS + 2f)), new Vector2(24f, 20f));
            var closeBtn = closeImg.gameObject.AddComponent<Button>();
            closeBtn.targetGraphic = closeImg;
            closeBtn.onClick.AddListener(() => SetMode(KharDunMinimapMode.Corner));
            var cg = HudRightRailStyle.AddText(closeImg.transform, "G", _font, "X", 12, new Color(0.82f, 0.96f, 1f, 1f), TextAnchor.MiddleCenter);
            HudRightRailStyle.Stretch(cg);
            _closeBtn.gameObject.SetActive(false);

            BuildBeamToShipButton();
        }

        // ================== Interação do mapa grande ==================
        private void SetMapPointer(bool on)
        {
            if (on == _ptrOwned) return;
            _ptrOwned = on;
            PointerCapturesScroll = on;
            GameCursorTheme.SetUiPointerRequired(PointerSource, on); // mãozinha aberta; fechada enquanto o botão está apertado
            if (!on && _dragging) { _dragging = false; GameCursorTheme.SetUiDragging(false); }
        }

        private void OnMapHover(bool inside)
        {
            if (_mode != KharDunMinimapMode.Expanded) inside = false;
            SetMapPointer(inside);
            if (!inside) _parallaxTarget = Vector2.zero;
        }

        private bool TryLocalInMask(Vector2 screen, out Vector2 local)
        {
            local = Vector2.zero;
            if (_maskRt == null) return false;
            var canvas = _root != null ? _root.GetComponentInParent<Canvas>() : null;
            Camera cam = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
            return RectTransformUtility.ScreenPointToLocalPointInRectangle(_maskRt, screen, cam, out local);
        }

        private void OnMapPointerMove(Vector2 screen)
        {
            if (_mode != KharDunMinimapMode.Expanded || !TryLocalInMask(screen, out var l)) return;
            var r = _maskRt.rect;
            _parallaxTarget = new Vector2(Mathf.Clamp(l.x / Mathf.Max(1f, r.width * 0.5f), -1f, 1f), Mathf.Clamp(l.y / Mathf.Max(1f, r.height * 0.5f), -1f, 1f));
        }

        private void OnMapDragState(bool dragging)
        {
            _dragging = dragging && _mode == KharDunMinimapMode.Expanded;
            GameCursorTheme.SetUiDragging(_dragging); // mãozinha fechada ("grabbing")
        }

        private void OnMapDragDelta(Vector2 screenDelta)
        {
            if (_mode != KharDunMinimapMode.Expanded) return;
            var canvas = _root.GetComponentInParent<Canvas>();
            float sf = canvas != null ? Mathf.Max(0.01f, canvas.scaleFactor) : 1f;
            float ppc = Mathf.Max(0.01f, _expFit * _userZoom);
            PanBy(new Vector2(-screenDelta.x / sf / ppc, -screenDelta.y / sf / ppc));
        }

        private void OnMapWheel(float scrollY, Vector2 screen)
        {
            if (_mode != KharDunMinimapMode.Expanded || Mathf.Abs(scrollY) < 0.01f) return;
            float oldZ = _zoomTarget;
            float newZ = Mathf.Clamp(oldZ * (scrollY > 0f ? 1.2f : 1f / 1.2f), ExpMinZoom, ExpMaxZoom);
            if (Mathf.Approximately(oldZ, newZ)) return;
            if (TryLocalInMask(screen, out var l))
            {
                // zoom em direção ao cursor: o ponto sob o mouse fica parado
                float fit = Mathf.Max(0.01f, _expFit);
                _panTarget += l / (fit * oldZ) - l / (fit * newZ);
            }
            _zoomTarget = newZ;
            ClampPan();
        }

        // ================== Relevo 3D leve + marcos ==================
        private void EnsureLandmarks()
        {
            if (!_landmarksDirty) return;
            _landmarksDirty = false;
            _landmarks.Clear();
            var nav = _src?.Nav;
            if (nav == null) return;
            if (_src is IKharDunMinimapLandmarkSource ls)
            {
                ls.CollectLandmarks(_landmarks);
                KharDunMapLandmarks.Finish(_landmarks);
            }
            else if (Application.isPlaying)
            {
                var box = new Rect(nav.OriginX - 2f, nav.OriginZ - 2f, nav.Width * nav.TileSize + 4f, nav.Height * nav.TileSize + 4f);
                KharDunMapLandmarks.ScanScene(box, _landmarks);
            }
        }

        /// <summary>Força nova leitura dos marcos (ex.: depois de a ponte de cristal se materializar).</summary>
        public void InvalidateLandmarks() { _landmarksDirty = true; if (_mode == KharDunMinimapMode.Expanded) EnsureLandmarks(); }

        private static float[] BlurPass(float[] src, float[] tmp, int w, int h)
        {
            for (int y = 0; y < h; y++)
            {
                int o = y * w;
                for (int x = 0; x < w; x++)
                {
                    float a = src[o + (x > 0 ? x - 1 : x)], b = src[o + x], c = src[o + (x < w - 1 ? x + 1 : x)];
                    tmp[o + x] = (a + b + c) * (1f / 3f);
                }
            }
            for (int y = 0; y < h; y++)
            {
                int o = y * w, up = (y > 0 ? y - 1 : y) * w, dn = (y < h - 1 ? y + 1 : y) * w;
                for (int x = 0; x < w; x++)
                    src[o + x] = (tmp[up + x] + tmp[o + x] + tmp[dn + x]) * (1f / 3f);
            }
            return src;
        }

        /// <summary>
        /// Bake do relevo: as células não-andáveis coladas no chão (até 2 células) viram blocos de parede.
        /// Textura 1: pegada das paredes (alpha) com brilho maior na borda; Textura 2: sombra suave (pegada borrada).
        /// </summary>
        private void BuildRelief(WalkGridNavGraph nav)
        {
            if (_reliefTex != null) { DestroyTex(_reliefTex); _reliefTex = null; }
            if (_shadowTex != null) { DestroyTex(_shadowTex); _shadowTex = null; }
            int cw = _texW, ch = _texH;
            int R = (long)cw * ch * 16 > 1500000L ? 2 : 4;
            int w = cw * R, h = ch * R;
            var lvl = new byte[cw * ch];
            for (int gy = 0; gy < nav.Height; gy++)
            {
                for (int gx = 0; gx < nav.Width; gx++)
                {
                    if (nav.IsTerrainWalkable(gx, gy)) continue;
                    byte l = 0;
                    for (int dy = -2; dy <= 2 && l != 1; dy++)
                        for (int dx = -2; dx <= 2; dx++)
                        {
                            if (!nav.IsTerrainWalkable(gx + dx, gy + dy)) continue;
                            int cheb = Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dy));
                            if (cheb == 1) { l = 1; break; }
                            if (l == 0) l = 2;
                        }
                    if (l == 0) continue;
                    int tx = gx + PadCells, ty = (nav.Height - 1 - gy) + PadCells;
                    lvl[ty * cw + tx] = l;
                }
            }
            var a = new float[w * h];
            var br = new float[w * h];
            for (int y = 0; y < h; y++)
            {
                int cy = (y / R) * cw;
                for (int x = 0; x < w; x++)
                {
                    byte l = lvl[cy + x / R];
                    if (l == 0) continue;
                    a[y * w + x] = 1f;
                    br[y * w + x] = l == 1 ? 1f : 0.62f;
                }
            }
            var tmp = new float[w * h];
            // suaviza a pegada (1 passe) e o brilho; sombra = mais 3 passes
            for (int i = 0; i < 1; i++) { BlurPass(a, tmp, w, h); BlurPass(br, tmp, w, h); }
            var px1 = new Color32[w * h];
            for (int i = 0; i < px1.Length; i++)
            {
                float al = Mathf.Clamp01(a[i]);
                byte g = (byte)Mathf.Clamp(Mathf.RoundToInt((al > 0.001f ? br[i] / al : 0f) * 255f), 0, 255);
                px1[i] = new Color32(g, g, g, (byte)Mathf.RoundToInt(al * 255f));
            }
            for (int i = 0; i < 3; i++) BlurPass(a, tmp, w, h);
            var px2 = new Color32[w * h];
            for (int i = 0; i < px2.Length; i++)
                px2[i] = new Color32(0, 0, 0, (byte)Mathf.RoundToInt(Mathf.Clamp01(a[i] * 1.15f) * 255f));
            _reliefTex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, name = "PD_KharDunMapRelief" };
            _reliefTex.SetPixels32(px1); _reliefTex.Apply(false, false);
            _shadowTex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, name = "PD_KharDunMapShadow" };
            _shadowTex.SetPixels32(px2); _shadowTex.Apply(false, false);
            _shadow.texture = _shadowTex;
            _wallSide.texture = _reliefTex;
            _wallTop.texture = _reliefTex;
        }

        private void PlaceRelief(float imgW, float imgH, float yaw, Rect uv, float pxPerCell, bool expanded)
        {
            if (_wallTop == null) return;
            bool has = _reliefTex != null;
            if (_shadow.gameObject.activeSelf != has) { _shadow.gameObject.SetActive(has); _wallSide.gameObject.SetActive(has); _wallTop.gameObject.SetActive(has); }
            if (!has) return;
            // H = "altura" da parede em pixels de tela; offsets em espaço de tela (luz vem do noroeste) + parallax do mouse
            float H = expanded ? Mathf.Clamp(pxPerCell * 0.55f, 2.5f, 12f) : 1.5f;
            Vector2 par = expanded ? _parallax : Vector2.zero;
            PlaceMapLayer(_shadow, imgW, imgH, yaw, uv);
            _shadow.rectTransform.anchoredPosition = new Vector2(H * 1.2f - par.x * H * 0.5f, -H * 1.5f - par.y * H * 0.3f);
            _shadow.color = new Color(0f, 0f, 0f, expanded ? 0.55f : 0.38f);
            PlaceMapLayer(_wallSide, imgW, imgH, yaw, uv);
            PlaceMapLayer(_wallTop, imgW, imgH, yaw, uv);
            _wallTop.rectTransform.anchoredPosition = new Vector2(-par.x * H * 0.7f, H - par.y * H * 0.5f);
        }

        private static Color LandmarkTint(KharDunLandmarkKind k)
        {
            switch (k)
            {
                case KharDunLandmarkKind.Crystal: return new Color(0.45f, 0.92f, 1f, 0.92f);
                case KharDunLandmarkKind.Gate: return new Color(0.72f, 0.62f, 1f, 0.92f);
                case KharDunLandmarkKind.Tree: return new Color(0.40f, 0.80f, 0.62f, 0.90f);
                case KharDunLandmarkKind.Statue: return new Color(0.66f, 0.72f, 0.86f, 0.92f);
                case KharDunLandmarkKind.Building: return new Color(0.62f, 0.68f, 0.78f, 0.92f);
                default: return new Color(0.58f, 0.66f, 0.80f, 0.92f);
            }
        }

        private void UpdateLandmarks(WalkGridNavGraph nav, Func<float, float, Vector2> toLocal, float pxPerCell, float halfW, float halfH, bool expanded)
        {
            if (_lmRoot == null) return;
            if (!expanded || _landmarks.Count == 0)
            {
                for (int i = 0; i < _lmSil.Count; i++)
                {
                    if (_lmSil[i].gameObject.activeSelf) _lmSil[i].gameObject.SetActive(false);
                    if (_lmShadow[i].gameObject.activeSelf) _lmShadow[i].gameObject.SetActive(false);
                }
                return;
            }
            while (_lmSil.Count < _landmarks.Count)
            {
                var sh = HudRightRailStyle.AddImage(_lmRoot, "LmShadow" + _lmSil.Count, null, new Color(0f, 0f, 0f, 0.42f), sliced: false);
                sh.raycastTarget = false;
                { var _r = (RectTransform)sh.transform; _r.anchorMin = _r.anchorMax = new Vector2(0.5f, 0.5f); _r.pivot = new Vector2(0.5f, 0f); }
                var si = HudRightRailStyle.AddImage(_lmRoot, "Lm" + _lmSil.Count, null, Color.white, sliced: false);
                si.raycastTarget = false;
                { var _r = (RectTransform)si.transform; _r.anchorMin = _r.anchorMax = new Vector2(0.5f, 0.5f); _r.pivot = new Vector2(0.5f, 0f); }
                _lmShadow.Add(sh); _lmSil.Add(si);
            }
            float pxPerMeter = pxPerCell / Mathf.Max(0.01f, nav.TileSize);
            int n = _landmarks.Count;
            for (int i = 0; i < _lmSil.Count; i++)
            {
                bool show = false;
                if (i < n)
                {
                    var lmk = _landmarks[i];
                    Vector2 p = toLocal(lmk.WorldX, lmk.WorldZ);
                    float w = Mathf.Clamp(lmk.Radius * 2f * pxPerMeter * 1.25f, 8f, 52f);
                    float hgt = Mathf.Clamp(lmk.Height * pxPerMeter * 0.55f, 12f, 90f);
                    if (p.x > -halfW - w && p.x < halfW + w && p.y > -halfH - 12f && p.y < halfH + hgt)
                    {
                        show = true;
                        var sil = _lmSil[i]; var sh = _lmShadow[i];
                        var sp = KharDunMapLandmarks.Silhouette(lmk.Kind);
                        if (sil.sprite != sp) { sil.sprite = sp; sh.sprite = sp; }
                        sil.color = LandmarkTint(lmk.Kind);
                        var srt = (RectTransform)sil.transform;
                        srt.sizeDelta = new Vector2(w, hgt);
                        srt.anchoredPosition = p + new Vector2(-_parallax.x * hgt * 0.10f, -_parallax.y * hgt * 0.05f);
                        var hrt = (RectTransform)sh.transform;
                        hrt.sizeDelta = new Vector2(w, hgt * 0.55f);
                        hrt.anchoredPosition = p;
                        hrt.localEulerAngles = new Vector3(0f, 0f, -64f);
                        if (!sil.gameObject.activeSelf) { sil.gameObject.SetActive(true); sh.gameObject.SetActive(true); }
                    }
                }
                if (!show && _lmSil[i].gameObject.activeSelf) { _lmSil[i].gameObject.SetActive(false); _lmShadow[i].gameObject.SetActive(false); }
            }
        }

        private static string ResolveFastTravelHeaderLabel()
        {
            return LocalizationCatalog.T("VIAGEM RAPIDA", "FAST TRAVEL", GameSettingsManager.CurrentLanguage);
        }

        private void UpdateHabitatLabels(Func<float, float, Vector2> toLocal, float halfW, float halfH, bool expanded)
        {
            if (_habitatLabelRoot == null) return;
            var source = expanded ? ResolveHabitatMapSource() : null;
            if (!expanded || source == null)
            {
                ActiveHabitatLabelCount = 0;
                if (_habitatLabelRoot.gameObject.activeSelf) _habitatLabelRoot.gameObject.SetActive(false);
                for (int i = 0; i < _habitatLabelPool.Count; i++)
                    if (_habitatLabelPool[i] != null && _habitatLabelPool[i].gameObject.activeSelf)
                        _habitatLabelPool[i].gameObject.SetActive(false);
                return;
            }

            if (!_habitatLabelRoot.gameObject.activeSelf) _habitatLabelRoot.gameObject.SetActive(true);
            _habitatLabels.Clear();
            source.CollectHabitatLabels(_habitatLabels);

            while (_habitatLabelPool.Count < _habitatLabels.Count)
            {
                var lbl = HudRightRailStyle.AddText(
                    _habitatLabelRoot,
                    "HabitatLbl_" + _habitatLabelPool.Count,
                    _font,
                    "",
                    12,
                    new Color(0.84f, 0.94f, 1f, 0.72f),
                    TextAnchor.MiddleCenter);
                lbl.raycastTarget = false;
                lbl.horizontalOverflow = HorizontalWrapMode.Overflow;
                lbl.verticalOverflow = VerticalWrapMode.Overflow;
                var outline = lbl.gameObject.AddComponent<Outline>();
                outline.effectColor = new Color(0.02f, 0.04f, 0.08f, 0.88f);
                outline.effectDistance = new Vector2(1f, -1f);
                var rt = (RectTransform)lbl.transform;
                rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
                rt.sizeDelta = new Vector2(180f, 22f);
                lbl.gameObject.SetActive(false);
                _habitatLabelPool.Add(lbl);
            }

            int fontSize = Mathf.Clamp(Mathf.RoundToInt(11f + _userZoom * 0.75f), 11, 15);
            int used = 0;
            for (int i = 0; i < _habitatLabels.Count; i++)
            {
                var h = _habitatLabels[i];
                if (string.IsNullOrWhiteSpace(h.Name)) continue;

                Vector2 p = toLocal(h.WorldX, h.WorldZ);
                if (p.x < -halfW + 34f || p.x > halfW - 34f || p.y < -halfH + 18f || p.y > halfH - 22f)
                    continue;

                var lbl = _habitatLabelPool[used++];
                lbl.text = h.Name.Trim().ToUpperInvariant();
                lbl.fontSize = fontSize;

                // Eleva levemente a luminancia da cor do habitat para legibilidade sobre o mapa holografico escuro.
                Color baseTint = h.Tint.a > 0.01f ? h.Tint : new Color(0.68f, 0.86f, 0.96f, 1f);
                Color readable = Color.Lerp(baseTint, Color.white, h.Discovered ? 0.42f : 0.25f);
                readable.a = h.Discovered ? 0.80f : 0.44f;
                lbl.color = readable;

                ((RectTransform)lbl.transform).anchoredPosition = p;
                if (!lbl.gameObject.activeSelf) lbl.gameObject.SetActive(true);
            }

            ActiveHabitatLabelCount = used;
            for (int i = used; i < _habitatLabelPool.Count; i++)
                if (_habitatLabelPool[i] != null && _habitatLabelPool[i].gameObject.activeSelf)
                    _habitatLabelPool[i].gameObject.SetActive(false);
        }

        private void UpdateFastTravelPanel(bool expanded)
        {
            if (_fastTravelHost == null) return;
            var source = expanded ? ResolveFastTravelSource() : null;
            if (!expanded || source == null)
            {
                ActiveFastTravelChipCount = 0;
                if (_fastTravelHost.gameObject.activeSelf) _fastTravelHost.gameObject.SetActive(false);
                return;
            }

            _fastTravelPoints.Clear();
            source.CollectFastTravelPoints(_fastTravelPoints);

            int used = 0;
            for (int i = 0; i < _fastTravelPoints.Count; i++)
            {
                var pt = _fastTravelPoints[i];
                if (!pt.Unlocked || string.IsNullOrEmpty(pt.CheckpointId)) continue;

                var chip = GetOrCreateFastTravelChip(used);
                chip.CheckpointId = pt.CheckpointId;
                chip.Label.text = string.IsNullOrWhiteSpace(pt.Label)
                    ? pt.CheckpointId.ToUpperInvariant()
                    : pt.Label.Trim().ToUpperInvariant();
                chip.Root.anchoredPosition = new Vector2(0f, -22f - used * 26f);
                if (!chip.Root.gameObject.activeSelf) chip.Root.gameObject.SetActive(true);
                used++;
            }

            for (int i = used; i < _fastTravelChips.Count; i++)
                if (_fastTravelChips[i]?.Root != null && _fastTravelChips[i].Root.gameObject.activeSelf)
                    _fastTravelChips[i].Root.gameObject.SetActive(false);

            ActiveFastTravelChipCount = used;
            bool show = used > 0;
            if (show)
            {
                if (_fastTravelHeader != null) _fastTravelHeader.text = ResolveFastTravelHeaderLabel();
                _fastTravelHost.sizeDelta = new Vector2(216f, 24f + used * 26f);
                _fastTravelHost.anchoredPosition = new Vector2(12f, _hasActiveMission ? -44f : -12f);
                _fastTravelHost.SetAsLastSibling();
            }
            if (_fastTravelHost.gameObject.activeSelf != show)
                _fastTravelHost.gameObject.SetActive(show);
        }

        private FastTravelChipRef GetOrCreateFastTravelChip(int index)
        {
            while (_fastTravelChips.Count <= index)
            {
                int slotIdx = _fastTravelChips.Count;
                var bg = HudRightRailStyle.AddImage(_fastTravelHost, "FastTravelChip_" + slotIdx, HudRightRailStyle.Chip, new Color(0.86f, 0.98f, 1f, 0.94f));
                bg.raycastTarget = true;
                var rt = (RectTransform)bg.transform;
                rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
                rt.pivot = new Vector2(0f, 1f);
                rt.sizeDelta = new Vector2(204f, 22f);

                var btn = bg.gameObject.AddComponent<Button>();
                btn.targetGraphic = bg;
                var cb = btn.colors;
                cb.normalColor = Color.white;
                cb.highlightedColor = new Color(0.68f, 0.98f, 0.94f, 1f);
                cb.pressedColor = new Color(0.42f, 0.86f, 0.84f, 1f);
                btn.colors = cb;

                var lbl = HudRightRailStyle.AddText(bg.transform, "Label", _font, "", 10, new Color(0.80f, 0.98f, 0.96f, 1f), TextAnchor.MiddleLeft);
                lbl.raycastTarget = false;
                lbl.horizontalOverflow = HorizontalWrapMode.Wrap;
                lbl.verticalOverflow = VerticalWrapMode.Truncate;
                lbl.resizeTextForBestFit = true;
                lbl.resizeTextMinSize = 8;
                lbl.resizeTextMaxSize = 10;
                var lrt = (RectTransform)lbl.transform;
                lrt.anchorMin = Vector2.zero;
                lrt.anchorMax = Vector2.one;
                lrt.offsetMin = new Vector2(8f, 1f);
                lrt.offsetMax = new Vector2(-8f, -1f);

                var chip = new FastTravelChipRef { Root = rt, Button = btn, Label = lbl, CheckpointId = string.Empty };
                btn.onClick.AddListener(() => TriggerFastTravel(chip.CheckpointId));
                _fastTravelChips.Add(chip);
            }
            return _fastTravelChips[index];
        }

        /// <summary>Tamanho, cabeçalho/rodapé e camadas que mudam entre o minimapa do canto e o mapa de área grande.</summary>
        private void ApplyChrome(bool expanded)
        {
            float header = expanded ? ExpandedHeaderHeight : HudRightRailStyle.MinimapHeaderHeight;
            float footer = expanded ? ExpandedFooterHeight : 0f;
            _well.offsetMin = new Vector2(HudRightRailStyle.PadS, HudRightRailStyle.PadS + footer);
            _well.offsetMax = new Vector2(-HudRightRailStyle.PadS, -(HudRightRailStyle.PadS + header + HudRightRailStyle.PadS));
            var zrt = (RectTransform)_zone.transform;
            zrt.offsetMin = new Vector2(HudRightRailStyle.PadM, -HudRightRailStyle.PadS - header);
            zrt.offsetMax = new Vector2(-(HudRightRailStyle.PadS + (expanded ? 70f : 32f)), -HudRightRailStyle.PadS);
            _zone.fontSize = expanded ? 20 : 12;
            if (_missionBar != null)
            {
                var mbrt = (RectTransform)_missionBar.transform;
                mbrt.offsetMin = new Vector2(expanded ? 10f : 4f, expanded ? -36f : -22f);
                mbrt.offsetMax = new Vector2(expanded ? -10f : -4f, expanded ? -6f : -4f);
                _missionBarText.resizeTextMaxSize = expanded ? 17 : 10;
                _missionBarText.resizeTextMinSize = expanded ? 11 : 8;
            }
            if (_zoomHost != null)
            {
                _zoomHost.sizeDelta = new Vector2(expanded ? 136f : 44f, 18f);
                _zoomHost.localScale = expanded ? new Vector3(1.35f, 1.35f, 1f) : Vector3.one;
                _zoomHost.anchoredPosition = expanded ? new Vector2(-12f, 12f) : new Vector2(-6f, 6f);
                _zoomHost.gameObject.SetActive(true);
            }
            if (_recenterBtn != null) _recenterBtn.gameObject.SetActive(expanded);
            if (_zoomLabel != null) _zoomLabel.gameObject.SetActive(expanded);
            if (_legend != null) _legend.gameObject.SetActive(expanded);
            if (_collectorLegendHost != null)
            {
                _collectorLegendHost.gameObject.SetActive(expanded);
                if (expanded && _legend != null)
                {
                    float xAfterLegend = 18f + Mathf.Max(460f, _legend.preferredWidth) + 18f;
                    _collectorLegendHost.anchoredPosition = new Vector2(xAfterLegend, 6f);
                }
            }
            if (_hint != null) _hint.gameObject.SetActive(expanded);
            if (_closeBtn != null) _closeBtn.gameObject.SetActive(expanded);
            if (_vignette != null) _vignette.gameObject.SetActive(expanded);
            if (_dragSurface != null) _dragSurface.gameObject.SetActive(expanded);
            if (_lmRoot != null) _lmRoot.gameObject.SetActive(expanded);
            if (_habitatLabelRoot != null && !expanded) _habitatLabelRoot.gameObject.SetActive(false);
            if (_fastTravelHost != null && !expanded) _fastTravelHost.gameObject.SetActive(false);
        }

        private void LayoutExpandedRoot()
        {
            var parent = _root.parent as RectTransform;
            Vector2 ps = parent != null ? parent.rect.size : Vector2.zero;
            if (ps.x < 64f || ps.y < 64f) ps = new Vector2(1920f, 1080f);
            _lastParentSize = ps;
            _root.anchorMin = _root.anchorMax = _root.pivot = new Vector2(0.5f, 0.5f);
            _root.anchoredPosition = Vector2.zero;
            _root.sizeDelta = new Vector2(Mathf.Max(640f, ps.x * 0.90f), Mathf.Max(420f, ps.y * 0.86f));
            _root.SetAsLastSibling();
        }

        private void BuildBeamToShipButton()
        {
            float sz = HudRightRailStyle.BeamButtonSize;
            var hostGo = new GameObject(BeamButtonName, typeof(RectTransform));
            hostGo.transform.SetParent(_root, false);
            _beamHost = (RectTransform)hostGo.transform;
            _beamHost.anchorMin = _beamHost.anchorMax = new Vector2(0f, 1f);
            _beamHost.pivot = new Vector2(1f, 1f);
            _beamHost.anchoredPosition = new Vector2(-HudRightRailStyle.BeamButtonGap, -2f);
            _beamHost.sizeDelta = new Vector2(sz, sz);

            // Vidro escuro + aro neon ciano idêntico ao minimapa (com raycast para bloquear clique no chão!)
            var bg = HudRightRailStyle.AddImage(_beamHost, "Glass", HudRightRailStyle.GlassPanel, Color.white);
            bg.raycastTarget = true;
            HudRightRailStyle.Stretch(bg, -4f);

            _beamGlow = HudRightRailStyle.AddImage(_beamHost, "BeamGlow", HudRightRailStyle.GlowRim, new Color(0.26f, 0.92f, 1f, 0.24f));
            HudRightRailStyle.Stretch(_beamGlow, -4f);

            // Recorte interno com máscara para a silhueta Star Trek + linha de varredura quântica
            var maskGo = new GameObject("IconMask", typeof(RectTransform), typeof(RectMask2D));
            maskGo.transform.SetParent(_beamHost, false);
            HudRightRailStyle.Stretch((RectTransform)maskGo.transform, 4f);

            _beamIcon = HudRightRailStyle.AddImage(maskGo.transform, "SilhouetteIcon", HudRightRailStyle.BeamToShipIcon, Color.white, sliced: false);
            _beamIcon.preserveAspect = true;
            HudRightRailStyle.Stretch(_beamIcon, 0f);

            var scanImg = HudRightRailStyle.AddImage(maskGo.transform, "QuantumScanBar", null, new Color(0.68f, 0.98f, 1f, 0.65f), sliced: false);
            _beamScanBar = HudRightRailStyle.Place(scanImg, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(0f, 2f));

            _beamBtn = hostGo.AddComponent<Button>();
            _beamBtn.targetGraphic = bg;
            var cb = _beamBtn.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = new Color(0.84f, 0.98f, 1f, 1f);
            cb.pressedColor = new Color(0.55f, 0.90f, 1f, 1f);
            cb.selectedColor = Color.white;
            _beamBtn.colors = cb;
            _beamBtn.onClick.AddListener(TriggerBeamToShip);

            // Tooltip compacto ao passar o mouse
            var tipBg = HudRightRailStyle.AddImage(_beamHost, "BeamTooltip", HudRightRailStyle.Chip, new Color(0.95f, 0.98f, 1f, 0.96f));
            HudRightRailStyle.Place(tipBg, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, -6f), new Vector2(168f, 22f));
            _beamTooltipText = HudRightRailStyle.AddText(tipBg.transform, "Label", _font, ResolveBeamTooltipLabel(), 10, HudRightRailStyle.NeonCyan, TextAnchor.MiddleCenter);
            HudRightRailStyle.Stretch(_beamTooltipText, 4f);
            _beamTooltip = tipBg.gameObject;
            _beamTooltip.SetActive(false);

            var hover = hostGo.AddComponent<BeamButtonHoverListener>();
            hover.OnHoverChanged = isOver =>
            {
                _beamHovered = isOver;
                if (_beamTooltip != null)
                {
                    if (isOver && _beamTooltipText != null) _beamTooltipText.text = ResolveBeamTooltipLabel();
                    _beamTooltip.SetActive(isOver && !_beamingToShip);
                }
            };

            RefreshBeamButtonVisibility();
        }

        private static string ResolveBeamTooltipLabel()
        {
            return LocalizationCatalog.T("TELETRANSPORTE → NAVE", "BEAM TO MOTHERSHIP", GameSettingsManager.CurrentLanguage);
        }

        public void RefreshBeamButtonVisibility()
        {
            if (_beamHost == null) return;
            bool unlocked = _canTeleportToShip == null || _canTeleportToShip();
            bool show = _mode == KharDunMinimapMode.Corner && _onTeleportToShip != null && unlocked;
            _beamHost.gameObject.SetActive(show);
            if (!show && _beamTooltip != null)
            {
                _beamHovered = false;
                _beamTooltip.SetActive(false);
            }
        }

        /// <summary>Aciona o teletransporte quântico (efeito estilo Star Trek no herói em PlayMode e transição para a Nave-Mãe).</summary>
        public void TriggerBeamToShip()
        {
            if (_onTeleportToShip == null || _beamingToShip) return;
            if (_canTeleportToShip != null && !_canTeleportToShip()) return;

            if (!Application.isPlaying)
            {
                _onTeleportToShip.Invoke();
                return;
            }

            StartCoroutine(RunStarTrekBeamUpSequence());
        }

        private static readonly List<Transform> BeamTargets = new List<Transform>(8);

        private IEnumerator RunStarTrekBeamUpSequence()
        {
            _beamingToShip = true;
            if (_beamTooltip != null) _beamTooltip.SetActive(false);
            Time.timeScale = 1f;

            // Teletransporte AAA estilo Star Trek: herói, parceiro, acompanhantes extras (ex.: Kael/Aelira/Aurelia) e pets se desfazem em energia.
            CollectBeamTargets(_src, BeamTargets);
            float duration = PlanetDiscover.Presentation.Vfx.TransporterBeamTimeline.DefaultDuration;
            bool leadDone = false;
            PlanetDiscover.Presentation.Vfx.TransporterBeamFx.PlayGroup(
                BeamTargets, PlanetDiscover.Presentation.Vfx.TransporterBeamMode.Dematerialize, duration, () => leadDone = true);
            float tail = BeamTargets.Count > 1 ? 0.16f * (BeamTargets.Count - 1) : 0f;
            BeamTargets.Clear();

            float elapsed = 0f;
            float safety = duration + 1.5f;
            while (!leadDone && elapsed < safety)
            {
                elapsed += Time.unscaledDeltaTime;
                if (_beamGlow != null)
                    _beamGlow.color = new Color(0.45f, 0.96f, 1f, 0.45f + 0.45f * Mathf.Sin(elapsed * 24f));
                yield return null;
            }
            // Deixa o último companheiro terminar de virar energia antes de trocar de cena.
            float t2 = 0f;
            while (t2 < tail) { t2 += Time.unscaledDeltaTime; yield return null; }

            _beamingToShip = false;
            PlanetDiscover.Presentation.Vfx.TransporterBeamFx.RequestArrivalOnNextScene();
            _onTeleportToShip?.Invoke();
        }

        /// <summary>Herói primeiro (dono do som), depois parceiro, acompanhantes extras ativos (Kael/Aelira/Aurelia) e pets — sem duplicatas.</summary>
        public static void CollectBeamTargets(IKharDunMinimapSource src, List<Transform> into)
        {
            into.Clear();
            var hero = src?.Hero;
            if (hero != null && (hero.gameObject.activeInHierarchy || !Application.isPlaying))
                into.Add(hero);
            var partner = src?.Partner;
            if (partner != null && (partner.gameObject.activeInHierarchy || !Application.isPlaying) && !into.Contains(partner))
                into.Add(partner);
            if (src is IKharDunExtraBeamTargetsSource extraSource)
                extraSource.CollectExtraBeamTargets(into);
            if (!Application.isPlaying) return;
            var pets = UnityEngine.Object.FindObjectsByType<PetCompanionController>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < pets.Length; i++)
                if (pets[i] != null) pets[i].CollectVisualRoots(into);
        }

        private sealed class BeamButtonHoverListener : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
        {
            public Action<bool> OnHoverChanged;
            public void OnPointerEnter(PointerEventData eventData) => OnHoverChanged?.Invoke(true);
            public void OnPointerExit(PointerEventData eventData) => OnHoverChanged?.Invoke(false);
        }

        private RectTransform ZoomButton(Transform parent, string name, string glyph, Vector2 pos, Action onClick, float width = 20f)
        {
            var img = HudRightRailStyle.AddImage(parent, name, HudRightRailStyle.Chip, Color.white);
            img.raycastTarget = true;
            HudRightRailStyle.Place(img, Vector2.zero, Vector2.zero, Vector2.zero, pos, new Vector2(width, 18f));
            var btn = img.gameObject.AddComponent<Button>();
            btn.targetGraphic = img;
            var cb = btn.colors; cb.highlightedColor = new Color(0.75f, 0.95f, 1f, 1f); cb.pressedColor = new Color(0.55f, 0.80f, 1f, 1f); btn.colors = cb;
            btn.onClick.AddListener(() => onClick());
            var t = HudRightRailStyle.AddText(img.transform, "G", _font, glyph, width > 30f ? 10 : 13, new Color(0.82f, 0.96f, 1f, 1f), TextAnchor.MiddleCenter);
            HudRightRailStyle.Stretch(t);
            return (RectTransform)img.transform;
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
            var nav = _src?.Nav;
            MenuOpenState.BigMapOpen = (_mode == KharDunMinimapMode.Expanded && nav != null);
            if (_mode == KharDunMinimapMode.Hidden)
            {
                SetMapPointer(false);
                _root.gameObject.SetActive(false);
                RefreshBeamButtonVisibility();
                return;
            }
            _root.gameObject.SetActive(true);
            if (_mode == KharDunMinimapMode.Expanded && nav != null)
            {
                // Mapa de área: ocupa quase toda a tela (responsivo ao canvas), com pan/zoom e relevo 3D leve
                ApplyChrome(true);
                LayoutExpandedRoot();
                if (_map != null) _map.color = new Color(1f, 1f, 1f, 0.96f);
            }
            else
            {
                SetMapPointer(false);
                ApplyChrome(false);
                if (HudRightRailStyle.YieldsToSidebar(HudSafeArea.RightInset))
                {
                    _root.gameObject.SetActive(false); // inventário aberto: cede o canto (volta ao fechar)
                    RefreshBeamButtonVisibility();
                    return;
                }
                _root.anchorMin = _root.anchorMax = _root.pivot = new Vector2(1f, 1f);
                _root.anchoredPosition = new Vector2(-HudRightRailStyle.RightMargin - HudSafeArea.RightInset, -HudRightRailStyle.MinimapTop);
                _root.sizeDelta = new Vector2(HudRightRailStyle.MinimapWidth, HudRightRailStyle.MinimapHeight);
                if (_map != null) _map.color = Color.white;
            }
            RefreshBeamButtonVisibility();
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
            var e = RebakeCore(force, 0.0);
            while (e.MoveNext()) { }
        }

        /// <summary>Rebake com o bake por pixel espalhado em frames (≤ budgetMs cada; 0 = tudo de uma vez) — t564u.</summary>
        public System.Collections.IEnumerator RebakeSliced(bool force, double budgetMs) => RebakeCore(force, budgetMs);

        private System.Collections.IEnumerator RebakeCore(bool force, double budgetMs)
        {
            var nav = _src?.Nav;
            if (nav == null) yield break;
            int sig = Signature(nav);
            if (!force && sig == _bakedSignature) yield break;
            _bakedSignature = sig;
            if (_zone != null) _zone.text = (_src.ZoneTitle ?? "").ToUpperInvariant();

            _texW = nav.Width + 2 * PadCells;
            _texH = nav.Height + 2 * PadCells;
            Color32[] px;
            if (budgetMs <= 0) px = BakeBase(nav, _src.IsCave, PadCells, PixelsPerCell);
            else
            {
                int w = _texW * PixelsPerCell, h = _texH * PixelsPerCell;
                px = new Color32[w * h];
                var sw = System.Diagnostics.Stopwatch.StartNew();
                for (int y = 0; y < h; )
                {
                    int y1 = Mathf.Min(h, y + 4);
                    BakeRows(px, nav, _src.IsCave, PadCells, PixelsPerCell, y, y1);
                    y = y1;
                    if (y < h && sw.Elapsed.TotalMilliseconds >= budgetMs) { yield return null; sw.Restart(); }
                }
            }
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
            BuildRelief(nav);
            _landmarksDirty = true;
            if (_mode == KharDunMinimapMode.Expanded) EnsureLandmarks();

            string key = (_src.ZoneTitle ?? "zone") + "_" + nav.Width + "x" + nav.Height;
            _fogKey = key;
            if (!FogMemory.TryGetValue(key, out _fogCells) || _fogCells == null || _fogCells.Length != _texW * _texH)
            {
                _fogCells = new float[_texW * _texH];
                if (Application.isPlaying)
                    TryLoadFogFromPrefs(key, _fogCells);
                FogMemory[key] = _fogCells;
            }
            if (_visionCells == null || _visionCells.Length != _texW * _texH)
                _visionCells = new float[_texW * _texH];
            else
                Array.Clear(_visionCells, 0, _visionCells.Length);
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
            _fog.color = Color.white;
            _fogDirty = true;
            _lastHeroCellX = int.MinValue;
        }

        /// <summary>Pixels da textura base (Y da textura = sul→norte). Público para teste.</summary>
        public static Color32[] BakeBase(WalkGridNavGraph nav, bool cave, int pad, int ppc)
        {
            int h = (nav.Height + 2 * pad) * ppc;
            var px = new Color32[(nav.Width + 2 * pad) * ppc * h];
            BakeRows(px, nav, cave, pad, ppc, 0, h);
            return px;
        }

        /// <summary>Linhas [y0, y1) da textura base — mesmo resultado de <see cref="BakeBase"/> feito em pedaços (t564u).</summary>
        public static void BakeRows(Color32[] px, WalkGridNavGraph nav, bool cave, int pad, int ppc, int y0, int y1)
        {
            int cw = nav.Width + 2 * pad, ch = nav.Height + 2 * pad;
            int w = cw * ppc, h = ch * ppc;
            int pyStart = Mathf.Max(0, y0);
            int pyEnd = Mathf.Min(h, y1);
            if (pyStart >= pyEnd) return;

            Color voidA = cave ? new Color(0.010f, 0.016f, 0.032f, 1f) : new Color(0.016f, 0.022f, 0.042f, 1f);
            Color voidB = cave ? new Color(0.022f, 0.030f, 0.060f, 1f) : new Color(0.030f, 0.036f, 0.066f, 1f);
            Color floorLo = cave ? new Color(0.060f, 0.135f, 0.180f, 1f) : new Color(0.120f, 0.140f, 0.150f, 1f);
            Color floorHi = cave ? new Color(0.130f, 0.255f, 0.300f, 1f) : new Color(0.285f, 0.270f, 0.215f, 1f);
            Color edge = new Color(0.40f, 0.92f, 1.00f, 1f);
            Color gridC = new Color(0.30f, 0.55f, 0.85f, 1f);
            int maxStepDelta = Mathf.Max(1, nav.MaxStepDelta);

            // Cache local apenas para as linhas de grid cobertas por [pyStart, pyEnd) + 1 linha de margem:
            // suaviza degraus de 1 passo (rampa contínua de terreno 3D) eliminando os "quadrados fantasma" no chão aberto,
            // mantendo resultado 100% bit-a-bit idêntico entre BakeBase inteiro e BakeRows fatiado.
            int gyA = (nav.Height - 1) - (pyStart / ppc - pad);
            int gyB = (nav.Height - 1) - ((pyEnd - 1) / ppc - pad);
            int gyMin = Mathf.Max(0, Mathf.Min(gyA, gyB) - 1);
            int gyMax = Mathf.Min(nav.Height - 1, Mathf.Max(gyA, gyB) + 1);
            int stripRows = Mathf.Max(0, gyMax - gyMin + 1);
            float[] smoothElev = stripRows > 0 ? new float[nav.Width * stripRows] : null;
            if (smoothElev != null)
            {
                for (int sy = gyMin; sy <= gyMax; sy++)
                {
                    int rowOff = (sy - gyMin) * nav.Width;
                    for (int sx = 0; sx < nav.Width; sx++)
                        smoothElev[rowOff + sx] = ComputeSmoothWalkableElevation(nav, sx, sy, maxStepDelta);
                }
            }

            float ReadSmooth(int cx, int cy, float fallback)
            {
                if (smoothElev == null || cx < 0 || cx >= nav.Width || cy < gyMin || cy > gyMax) return fallback;
                if (!nav.IsTerrainWalkable(cx, cy)) return fallback;
                return smoothElev[(cy - gyMin) * nav.Width + cx];
            }

            bool IsImpassableBoundary(int gx, int gy, int myElev, int nx, int ny)
            {
                if (!nav.IsTerrainWalkable(nx, ny)) return true;
                // Degrau real de penhasco/muralha que bloqueia passagem no 3D (> MaxStepDelta) mantém borda neon;
                // rampas suaves andáveis (<= MaxStepDelta) NÃO desenham quadrados falsos onde não há estrutura 3D.
                return Mathf.Abs(nav.Elevation(nx, ny) - myElev) > maxStepDelta;
            }

            for (int py = pyStart; py < pyEnd; py++)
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
                        // Interpolação bilinear do relevo suavizado (sem manchas quadradas nos corredores)
                        float offX = fx - 0.5f;
                        float offY = (1f - fy) - 0.5f;
                        int nxCell = gx + (offX >= 0f ? 1 : -1);
                        int nyCell = gy + (offY >= 0f ? 1 : -1);
                        float ax = Mathf.Abs(offX);
                        float ay = Mathf.Abs(offY);
                        float e00 = ReadSmooth(gx, gy, e);
                        float e10 = IsImpassableBoundary(gx, gy, e, nxCell, gy) ? e00 : ReadSmooth(nxCell, gy, e00);
                        float e01 = IsImpassableBoundary(gx, gy, e, gx, nyCell) ? e00 : ReadSmooth(gx, nyCell, e00);
                        float e11 = IsImpassableBoundary(gx, gy, e, nxCell, nyCell) ? 0.5f * (e10 + e01) : ReadSmooth(nxCell, nyCell, 0.5f * (e10 + e01));
                        float se = (e00 * (1f - ax) + e10 * ax) * (1f - ay) + (e01 * (1f - ax) + e11 * ax) * ay;
                        float t = Mathf.Clamp01(se / 4.5f) * (cave ? 0.80f : 0.55f);
                        c = Color.Lerp(floorLo, floorHi, t);
                        float n = Hash(pxi >> 1, py >> 1);
                        c = Color.Lerp(c, c * 1.10f, n * 0.45f);
                        // borda: parede real não-andável ou queda de penhasco (> MaxStepDelta) → linha neon de ~1,6 px
                        float edgeW = 1.6f / ppc;
                        float ed = 0f;
                        if (fx < edgeW && IsImpassableBoundary(gx, gy, e, gx - 1, gy)) ed = 1f;
                        if (fx > 1f - edgeW && IsImpassableBoundary(gx, gy, e, gx + 1, gy)) ed = 1f;
                        if (fy > 1f - edgeW && IsImpassableBoundary(gx, gy, e, gx, gy - 1)) ed = 1f; // norte = cima
                        if (fy < edgeW && IsImpassableBoundary(gx, gy, e, gx, gy + 1)) ed = 1f;
                        if (ed > 0f) c = Color.Lerp(c, edge, 0.85f);
                    }
                    // grade holográfica a cada 4 células
                    int cellX = pxi / ppc, cellY = py / ppc;
                    if ((pxi % ppc == 0 && cellX % 4 == 0) || (py % ppc == 0 && cellY % 4 == 0))
                        c = Color.Lerp(c, gridC, walk ? 0.10f : 0.07f);
                    px[py * w + pxi] = c;
                }
            }
        }

        private static float ComputeSmoothWalkableElevation(WalkGridNavGraph nav, int gx, int gy, int maxStepDelta)
        {
            if (!nav.IsTerrainWalkable(gx, gy)) return 0f;
            int centerElev = nav.Elevation(gx, gy);
            float num = 0f, den = 0f;
            for (int dy = -2; dy <= 2; dy++)
            {
                for (int dx = -2; dx <= 2; dx++)
                {
                    int nx = gx + dx, ny = gy + dy;
                    if (!nav.IsTerrainWalkable(nx, ny)) continue;
                    int ne = nav.Elevation(nx, ny);
                    if (Mathf.Abs(ne - centerElev) > maxStepDelta * 2) continue;
                    float w = Mathf.Exp(-(dx * dx + dy * dy) / 3.2f);
                    num += ne * w;
                    den += w;
                }
            }
            return den > 1e-4f ? num / den : centerElev;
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

        /// <summary>
        /// Linha de visão no grid (Bresenham): revela o chão acessível e a 1ª parede visível na borda,
        /// mantendo corredores e salas atrás de paredes sólidas 100% ocultos até o jogador passar por lá.
        /// </summary>
        public static bool HasGridLineOfSight(WalkGridNavGraph nav, int x0, int y0, int x1, int y1)
        {
            if (nav == null) return true;
            int dx = Mathf.Abs(x1 - x0), dy = Mathf.Abs(y1 - y0);
            int sx = x0 < x1 ? 1 : -1, sy = y0 < y1 ? 1 : -1;
            int err = dx - dy;
            int x = x0, y = y0;
            while (x != x1 || y != y1)
            {
                int e2 = err * 2;
                if (e2 > -dy) { err -= dy; x += sx; }
                if (e2 < dx) { err += dx; y += sy; }
                if (x == x1 && y == y1) return true;
                if (!nav.IsTerrainWalkable(x, y)) return false;
            }
            return true;
        }

        /// <summary>
        /// Técnica de Névoa de Guerra com Linha de Visão + Memória de Exploração:
        /// atualiza a visão ativa (<paramref name="liveVision"/>) ao redor do herói e registra permanentemente
        /// em <paramref name="explored"/> tudo que o jogador descobriu ao passar (sem vazar através de paredes).
        /// </summary>
        public static bool RevealWithLineOfSight(
            float[] explored,
            float[] liveVision,
            WalkGridNavGraph nav,
            int texW,
            int texH,
            int pad,
            int heroGx,
            int heroGyFromNorth,
            float radiusCells)
        {
            if (explored == null || nav == null) return false;
            if (liveVision != null && liveVision.Length == explored.Length)
                Array.Clear(liveVision, 0, liveVision.Length);

            bool newlyExplored = false;
            int navHeight = nav.Height;
            int cx = heroGx + pad;
            int cy = (navHeight - 1 - heroGyFromNorth) + pad;
            int r = Mathf.CeilToInt(radiusCells + 1.5f);

            for (int y = cy - r; y <= cy + r; y++)
            {
                if (y < 0 || y >= texH) continue;
                int gy = (navHeight - 1) - (y - pad);
                for (int x = cx - r; x <= cx + r; x++)
                {
                    if (x < 0 || x >= texW) continue;
                    int gx = x - pad;
                    float d = Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy));
                    if (d > radiusCells + 1.25f) continue;

                    bool visible = (gx == heroGx && gy == heroGyFromNorth)
                        || HasGridLineOfSight(nav, heroGx, heroGyFromNorth, gx, gy);
                    if (!visible) continue;

                    float v = Mathf.Clamp01((radiusCells - d) / 1.8f + 0.35f);
                    if (v <= 0.01f) continue;

                    int idx = y * texW + x;
                    if (liveVision != null && idx < liveVision.Length)
                        liveVision[idx] = v;
                    if (v > explored[idx] + 0.01f)
                    {
                        explored[idx] = v;
                        newlyExplored = true;
                    }
                }
            }
            return newlyExplored;
        }

        private void RebuildFogTexture()
        {
            if (_fogTex == null || _fogCells == null || _fogPx == null) return;
            for (int y = 0; y < _texH; y++)
            {
                int row = y * _texW;
                for (int x = 0; x < _texW; x++)
                {
                    int i = row + x;
                    float exp = _fogCells[i];
                    float vis = (_visionCells != null && i < _visionCells.Length) ? _visionCells[i] : exp;

                    if (exp <= 0.01f)
                    {
                        // 100% OCULTO (alpha = 255): nenhuma parede, corredor ou contorno vaza antes do usuário passar!
                        float n = Hash(x, y);
                        bool gridDot = (x % 6 == 0) && (y % 6 == 0);
                        byte r = (byte)(gridDot ? 14 : (4 + (int)(n * 5f)));
                        byte g = (byte)(gridDot ? 22 : (7 + (int)(n * 6f)));
                        byte b = (byte)(gridDot ? 38 : (14 + (int)(n * 10f)));
                        _fogPx[i] = new Color32(r, g, b, 255);
                    }
                    else
                    {
                        // Transição suave da borda inexplorada (255) -> memória já visitada (~92) -> visão ativa atual (0)
                        float baseAlpha = Mathf.Lerp(255f, 92f, Mathf.Clamp01(exp));
                        float finalAlpha = baseAlpha * (1f - Mathf.Clamp01(vis) * 0.96f);
                        // Brilho ciano bem sutil na fronteira de descoberta (onde o mapa está sendo revelado)
                        float frontier = exp < 0.85f ? Mathf.Sin(Mathf.Clamp01(exp / 0.85f) * Mathf.PI) : 0f;
                        byte r = (byte)Mathf.RoundToInt(Mathf.Lerp(4f, 12f, frontier));
                        byte g = (byte)Mathf.RoundToInt(Mathf.Lerp(7f, 44f, frontier));
                        byte b = (byte)Mathf.RoundToInt(Mathf.Lerp(15f, 68f, frontier));
                        _fogPx[i] = new Color32(r, g, b, (byte)Mathf.Clamp(Mathf.RoundToInt(finalAlpha), 0, 255));
                    }
                }
            }
            _fogTex.SetPixels32(_fogPx);
            _fogTex.Apply(false, false);
        }

        private void FlushFogPersistence()
        {
            if (!_fogSavePending || !Application.isPlaying || _fogCells == null || string.IsNullOrEmpty(_fogKey))
                return;
            _fogSavePending = false;
            try
            {
                int n = _fogCells.Length;
                var bytes = new byte[(n + 7) >> 3];
                for (int i = 0; i < n; i++)
                {
                    if (_fogCells[i] > 0.35f)
                        bytes[i >> 3] |= (byte)(1 << (i & 7));
                }
                string prefKey = FogPrefPrefix + _fogKey;
                PlayerPrefs.SetString(prefKey, Convert.ToBase64String(bytes));
                SavedFogKeys.Add(prefKey);
            }
            catch { /* ignora em headless */ }
        }

        private static void TryLoadFogFromPrefs(string key, float[] target)
        {
            if (target == null || string.IsNullOrEmpty(key)) return;
            try
            {
                string prefKey = FogPrefPrefix + key;
                string raw = PlayerPrefs.GetString(prefKey, "");
                if (string.IsNullOrEmpty(raw)) return;
                byte[] bytes = Convert.FromBase64String(raw);
                int n = target.Length;
                if (bytes.Length != ((n + 7) >> 3)) return;
                for (int i = 0; i < n; i++)
                {
                    if ((bytes[i >> 3] & (1 << (i & 7))) != 0)
                        target[i] = 1f;
                }
                SavedFogKeys.Add(prefKey);
            }
            catch { /* ignora formato antigo ou corrompido */ }
        }

        // ================== Tick ==================
        public void Tick(float dt, bool forceMarkers)
        {
            if (_src == null || _root == null || !_root.gameObject.activeSelf) return;
            var nav = _src.Nav;
            if (nav == null) return;

            _sigTimer -= dt;
            if (_sigTimer <= 0f)
            {
                _sigTimer = 2f;
                Rebake(force: false);
                RefreshBeamButtonVisibility();
            }
            else if (forceMarkers)
            {
                RefreshBeamButtonVisibility();
            }
            if (_baseTex == null) return;

            var hero = _src.Hero;
            Vector3 hp = hero != null
                ? hero.position
                : new Vector3(nav.OriginX + nav.Width * nav.TileSize * 0.5f, 0f, nav.OriginZ + nav.Height * nav.TileSize * 0.5f);

            // Névoa de guerra (100% oculto até o jogador passar, com linha de visão e memória persistente)
            if (nav.WorldToCell(hp.x, hp.z, out int hgx, out int hgy) && (hgx != _lastHeroCellX || hgy != _lastHeroCellY))
            {
                _lastHeroCellX = hgx; _lastHeroCellY = hgy;
                bool newly = RevealWithLineOfSight(_fogCells, _visionCells, nav, _texW, _texH, PadCells, hgx, hgy, EffectiveRevealMeters(nav) / nav.TileSize);
                _fogDirty = true; // visão ativa mudou de posição -> redesenha halo claro + memória
                if (newly)
                {
                    _fogSavePending = true;
                    _fogSaveTimer = 1.5f;
                }
            }
            if (_fogDirty && _fogTex != null)
            {
                _fogDirty = false;
                RebuildFogTexture();
            }
            if (_fogSavePending)
            {
                _fogSaveTimer -= dt;
                if (_fogSaveTimer <= 0f) FlushFogPersistence();
            }

            // Janela de visão (em células da textura com padding)
            float wellW = (_well.rect.width > 8f ? _well.rect.width : HudRightRailStyle.MinimapWellSize) - 4f;
            float wellH = (_well.rect.height > 8f ? _well.rect.height : HudRightRailStyle.MinimapWellHeight) - 4f; // máscara tem 2 px de recuo
            float yaw = 0f;
            float centerX, centerY, pxPerCell, imgW, imgH;
            if (_mode == KharDunMinimapMode.Expanded)
            {
                // suavização de pan / zoom / parallax (dt = 0 → encaixa direto, como nos testes)
                if (dt > 0f)
                {
                    float k = 1f - Mathf.Exp(-14f * dt);
                    _userZoom = Mathf.Lerp(_userZoom, _zoomTarget, k);
                    if (Mathf.Abs(_userZoom - _zoomTarget) < 0.002f) _userZoom = _zoomTarget;
                    if (!_dragging) _pan = Vector2.Lerp(_pan, _panTarget, k);
                    _parallax = Vector2.Lerp(_parallax, _parallaxTarget, 1f - Mathf.Exp(-8f * dt));
                }
                else { _userZoom = _zoomTarget; _pan = _panTarget; _parallax = _parallaxTarget; }
                _userZoom = Mathf.Clamp(_userZoom, ExpMinZoom, ExpMaxZoom);
                _pan = ClampPanTo(_pan, nav, _userZoom);
                _panTarget = ClampPanTo(_panTarget, nav, _zoomTarget);
                _expFit = Mathf.Min(wellW / nav.Width, wellH / nav.Height);
                centerX = PadCells + nav.Width * 0.5f + _pan.x;
                centerY = PadCells + nav.Height * 0.5f + _pan.y;
                pxPerCell = _expFit * _userZoom;
                imgW = wellW; imgH = wellH;
                if (_zoomLabel != null) _zoomLabel.text = Mathf.RoundToInt(_userZoom * 100f) + "%";
                // responsivo: acompanha mudança de resolução/tamanho do canvas
                var parentRt = _root.parent as RectTransform;
                if (parentRt != null && parentRt.rect.size.x >= 64f && parentRt.rect.size.y >= 64f && (parentRt.rect.size - _lastParentSize).sqrMagnitude > 1f) LayoutExpandedRoot();
            }
            else
            {
                yaw = _src.CameraYawDegrees;
                float side = Mathf.Max(wellW, wellH);
                float spanCells = _viewMeters / nav.TileSize;
                pxPerCell = side / spanCells;
                imgW = imgH = side * 1.4143f; // quadrado maior: gira sem mostrar canto vazio
                centerX = PadCells + (hp.x - nav.OriginX) / nav.TileSize;
                centerY = PadCells + (hp.z - nav.OriginZ) / nav.TileSize;
            }
            float cellsW = imgW / pxPerCell, cellsH = imgH / pxPerCell;
            var uv = new Rect((centerX - cellsW * 0.5f) / _texW, (centerY - cellsH * 0.5f) / _texH, cellsW / _texW, cellsH / _texH);
            PlaceMapLayer(_map, imgW, imgH, yaw, uv);
            PlaceRelief(imgW, imgH, yaw, uv, pxPerCell, _mode == KharDunMinimapMode.Expanded);
            PlaceMapLayer(_fog, imgW, imgH, yaw, uv);
            float cy0 = Mathf.Cos(yaw * Mathf.Deg2Rad), sy0 = Mathf.Sin(yaw * Mathf.Deg2Rad);
            Vector2 Rot(Vector2 v) => new Vector2(v.x * cy0 - v.y * sy0, v.x * sy0 + v.y * cy0);
            Vector2 ToLocal(float wx, float wz) =>
                Rot(new Vector2((PadCells + (wx - nav.OriginX) / nav.TileSize - centerX) * pxPerCell, (PadCells + (wz - nav.OriginZ) / nav.TileSize - centerY) * pxPerCell));

            if (_northTag != null)
            {
                bool corner = _mode != KharDunMinimapMode.Expanded;
                _northTag.gameObject.SetActive(true);
                var nd = Rot(new Vector2(0f, 1f));
                float maxTop = wellH * 0.5f - (_hasActiveMission ? (corner ? 28f : 44f) : 9f);
                float rad = Mathf.Min(wellW, wellH) * 0.5f - 9f;
                // no quadrado, empurra até a borda sem encostar no banner superior de missão
                float k = rad / Mathf.Max(Mathf.Abs(nd.x), Mathf.Abs(nd.y), 1e-3f);
                Vector2 np = corner ? nd * Mathf.Min(k, rad * 1.30f) : new Vector2(0f, maxTop);
                if (np.y > maxTop) np.y = maxTop;
                _northTag.anchoredPosition = np;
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
                float s = _mode == KharDunMinimapMode.Expanded ? 30f : 22f;
                _arrow.sizeDelta = new Vector2(s, s);
            }

            // Pulso lento do aro neon + animação holográfica estilo Star Trek do botão de teletransporte para a Nave
            float tNow = Application.isPlaying ? Time.unscaledTime : 0f;
            if (_glow != null)
                _glow.color = new Color(0.40f, 0.88f, 1f, 0.10f + 0.08f * (0.5f + 0.5f * Mathf.Sin(tNow * 1.6f)));

            if (_beamHost != null && _beamHost.gameObject.activeSelf && !_beamingToShip)
            {
                float scanPhase = Mathf.Repeat(tNow * 0.65f, 1f);
                if (_beamScanBar != null)
                {
                    float beamHalfH = (HudRightRailStyle.BeamButtonSize - 8f) * 0.5f;
                    _beamScanBar.anchoredPosition = new Vector2(0f, Mathf.Lerp(-beamHalfH, beamHalfH, scanPhase));
                }
                if (_beamGlow != null)
                {
                    float baseA = _beamHovered ? 0.55f : 0.22f;
                    float pulse = 0.5f + 0.5f * Mathf.Sin(tNow * (_beamHovered ? 6.0f : 2.4f));
                    Color col = Color.Lerp(HudRightRailStyle.NeonCyan, HudRightRailStyle.NeonViolet, 0.22f * pulse);
                    _beamGlow.color = new Color(col.r, col.g, col.b, baseA + 0.16f * pulse);
                }
                if (_beamIcon != null)
                {
                    float iconScale = _beamHovered ? 1.08f : 1.0f;
                    _beamIcon.rectTransform.localScale = Vector3.one * iconScale;
                }
            }

            float halfW = wellW * 0.5f - 4f, halfH = wellH * 0.5f - 4f;
            UpdateLandmarks(nav, ToLocal, pxPerCell, halfW, halfH, _mode == KharDunMinimapMode.Expanded);
            UpdateHabitatLabels(ToLocal, halfW, halfH, _mode == KharDunMinimapMode.Expanded);
            _markerTimer -= dt;
            if (forceMarkers || _markerTimer <= 0f)
            {
                _markerTimer = 0.1f;
                _scratch.Clear();
                _src.CollectMarkers(_scratch);
                if (_src.Partner != null)
                    _scratch.Add(new Marker { Kind = MarkerKind.Ally, WorldX = _src.Partner.position.x, WorldZ = _src.Partner.position.z });
                if (_baseMarked)
                {
                    bool hasBaseMarker = false;
                    for (int i = 0; i < _scratch.Count; i++)
                        if (_scratch[i].Kind == MarkerKind.Base) { hasBaseMarker = true; break; }
                    if (!hasBaseMarker)
                        _scratch.Add(new Marker { Kind = MarkerKind.Base, WorldX = _baseWorldX, WorldZ = _baseWorldZ });
                }

                _hasActiveMission = false;
                _hasJackpotFromSource = false;
                int used = 0;
                int usedAlwaysTags = 0;
                bool baseTagPlaced = false;
                float pulseBase = Application.isPlaying ? (0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 3.8f)) : 1f;
                for (int i = 0; i < _scratch.Count; i++)
                {
                    var m = _scratch[i];
                    if (m.Kind == MarkerKind.Mission)
                    {
                        _hasActiveMission = true;
                        _missionWorldX = m.WorldX;
                        _missionWorldZ = m.WorldZ;
                        _missionLabel = m.Label ?? "";
                        continue; // renderizado pela camada dedicada de Norte de Missão (sempre acima da névoa!)
                    }
                    if (m.Kind == MarkerKind.JackpotCollector)
                    {
                        _hasJackpotFromSource = true;
                        _jackpotSourceWorldX = m.WorldX;
                        _jackpotSourceWorldZ = m.WorldZ;
                        _jackpotSourceLabel = m.Label ?? "";
                        continue; // renderizado pela camada dedicada de cristal dourado pulsando (sempre acima da névoa!)
                    }
                    if (used >= _pool.Count) continue;
                    // escondido pela névoa? (aliado, Base, Checkpoint e marcadores AlwaysVisible como Bosses ativos sempre aparecem)
                    if (!m.AlwaysVisible && m.Kind != MarkerKind.Ally && m.Kind != MarkerKind.Base && m.Kind != MarkerKind.Checkpoint && !IsRevealed(nav, m.WorldX, m.WorldZ)) continue;
                    var p = ToLocal(m.WorldX, m.WorldZ);
                    if (m.Kind == MarkerKind.Base || m.AlwaysVisible)
                    {
                        // Base ou Boss ativo marcado: mesmo fora da janela de zoom, gruda na borda apontando a direção!
                        float edgeW = Mathf.Max(8f, halfW - 6f);
                        float edgeH = Mathf.Max(8f, halfH - 8f);
                        if (Mathf.Abs(p.x) > edgeW || Mathf.Abs(p.y) > edgeH)
                        {
                            float k = Mathf.Min(edgeW / Mathf.Max(Mathf.Abs(p.x), 1e-3f), edgeH / Mathf.Max(Mathf.Abs(p.y), 1e-3f));
                            p *= k;
                        }
                    }
                    else if (Mathf.Abs(p.x) > halfW || Mathf.Abs(p.y) > halfH)
                    {
                        continue;
                    }

                    var img = _pool[used++];
                    img.gameObject.SetActive(true);
                    var rt = (RectTransform)img.transform;
                    rt.anchoredPosition = p;
                    switch (m.Kind)
                    {
                        case MarkerKind.Enemy:
                            img.sprite = HudRightRailStyle.GlowDot; img.color = new Color(1f, 0.30f, 0.32f, 1f); rt.sizeDelta = new Vector2(11f, 11f); break;
                        case MarkerKind.Boss:
                        {
                            float bsz = m.AlwaysVisible ? (19f + pulseBase * 4f) : 18f;
                            img.sprite = HudRightRailStyle.GlowDiamond;
                            img.color = m.AlwaysVisible
                                ? Color.Lerp(new Color(1f, 0.22f, 0.42f, 1f), new Color(1f, 0.72f, 0.30f, 1f), pulseBase * 0.45f)
                                : new Color(1f, 0.26f, 0.62f, 1f);
                            rt.sizeDelta = new Vector2(bsz, bsz);
                            if (m.AlwaysVisible && !string.IsNullOrEmpty(m.Label) && usedAlwaysTags < _alwaysVisibleTags.Count)
                            {
                                var tag = _alwaysVisibleTags[usedAlwaysTags++];
                                tag.text = m.Label;
                                tag.gameObject.SetActive(true);
                                var trt = (RectTransform)tag.transform;
                                float tagHalfW = Mathf.Min(trt.sizeDelta.x * 0.5f, Mathf.Max(tag.preferredWidth * 0.5f + 4f, m.Label.Length * 3.6f + 4f));
                                float tagHalfH = trt.sizeDelta.y * 0.5f;
                                float maxTagX = Mathf.Max(0f, halfW - tagHalfW - 2f);
                                float minTagY = -Mathf.Max(0f, halfH - tagHalfH - 2f);
                                float maxTagY = Mathf.Max(0f, halfH - tagHalfH - 2f);
                                float tagY = Mathf.Clamp(p.y + (p.y > halfH - 22f ? -15f : 15f), minTagY, maxTagY);
                                float tagX = Mathf.Clamp(p.x, -maxTagX, maxTagX);
                                trt.anchoredPosition = new Vector2(tagX, tagY);
                            }
                            break;
                        }
                        case MarkerKind.Chest:
                            img.sprite = HudRightRailStyle.GlowDiamond; img.color = new Color(1f, 0.82f, 0.30f, 1f); rt.sizeDelta = new Vector2(13f, 13f); break;
                        case MarkerKind.Exit:
                            img.sprite = HudRightRailStyle.GlowDiamond; img.color = new Color(0.60f, 0.50f, 1f, 1f); rt.sizeDelta = new Vector2(14f, 14f); break;
                        case MarkerKind.Checkpoint:
                        {
                            float sz = 14f + pulseBase * 3f;
                            img.sprite = HudRightRailStyle.GlowDiamond;
                            img.color = Color.Lerp(new Color(0.22f, 0.94f, 1f, 1f), new Color(0.78f, 0.99f, 1f, 1f), pulseBase * 0.5f);
                            rt.sizeDelta = new Vector2(sz, sz);
                            break;
                        }
                        case MarkerKind.Base:
                        {
                            float sz = 16f + pulseBase * 4f;
                            img.sprite = HudRightRailStyle.GlowDiamond;
                            img.color = Color.Lerp(new Color(0.24f, 0.96f, 0.58f, 1f), new Color(1f, 0.90f, 0.42f, 1f), pulseBase * 0.45f);
                            rt.sizeDelta = new Vector2(sz, sz);
                            if (_baseTag != null)
                            {
                                baseTagPlaced = true;
                                _baseTag.gameObject.SetActive(true);
                                var trt = (RectTransform)_baseTag.transform;
                                float tagY = p.y + (p.y > halfH - 18f ? -13f : 13f);
                                float tagX = Mathf.Clamp(p.x, -Mathf.Max(8f, halfW - 22f), Mathf.Max(8f, halfW - 22f));
                                trt.anchoredPosition = new Vector2(tagX, tagY);
                            }
                            break;
                        }
                        default:
                            img.sprite = HudRightRailStyle.GlowDot; img.color = new Color(0.40f, 0.70f, 1f, 1f); rt.sizeDelta = new Vector2(12f, 12f); break;
                    }
                }
                if (_baseTag != null && !baseTagPlaced && _baseTag.gameObject.activeSelf)
                    _baseTag.gameObject.SetActive(false);
                for (int i = usedAlwaysTags; i < _alwaysVisibleTags.Count; i++)
                    if (_alwaysVisibleTags[i] != null && _alwaysVisibleTags[i].gameObject.activeSelf)
                        _alwaysVisibleTags[i].gameObject.SetActive(false);
                for (int i = used; i < _pool.Count; i++)
                    if (_pool[i].gameObject.activeSelf) _pool[i].gameObject.SetActive(false);
                UpdateFastTravelPanel(_mode == KharDunMinimapMode.Expanded);
            }

            // ===== Rota dourada A* no minimapa (mostra sempre o caminho exato até o objetivo ativo!) =====
            _pathTimer -= dt;
            if (forceMarkers || _pathTimer <= 0f)
            {
                _pathTimer = 0.28f;
                _missionPathPoints.Clear();
                if (_hasActiveMission)
                {
                    bool found = nav != null
                        && nav.FindPathWorld(hp.x, hp.z, _missionWorldX, _missionWorldZ, _missionPathPoints, snapRadius: 4)
                        && _missionPathPoints.Count >= 2;
                    if (!found)
                    {
                        // Sem caminho andável (objetivo fora da malha / sem nav): trilha em linha reta até o objetivo.
                        _missionPathPoints.Clear();
                        _missionPathPoints.Add(new NavPoint(hp.x, hp.y, hp.z, 0, 0));
                        _missionPathPoints.Add(new NavPoint(_missionWorldX, hp.y, _missionWorldZ, 0, 0));
                    }
                }
            }
            Vector2 missionLocal = ToLocal(_missionWorldX, _missionWorldZ);
            UpdateMissionRoutePathVisual(nav, ToLocal, missionLocal, halfW, halfH);

            // ===== Norte de Missão em destaque (atualiza todo frame para rotação suave com a câmera!) =====
            UpdateMissionNorthVisual(missionLocal, hp, halfW, halfH);

            // ===== Coletor Dourado (Jackpot): cristal dourado pulsando em todas as cenas jogáveis =====
            UpdateJackpotCollectorVisual(ToLocal, halfW, halfH);
        }

        private void UpdateMissionRoutePathVisual(WalkGridNavGraph nav, Func<float, float, Vector2> toLocal, Vector2 missionLocalPos, float halfW, float halfH)
        {
            int used = 0;
            if (_hasActiveMission && _missionPathPoints.Count >= 2 && _missionPathDots.Count > 0)
            {
                // Se o herói já está praticamente em cima do objetivo (!), não polui o minimapa com pontinhos soltos
                if (missionLocalPos.magnitude >= 24f)
                {
                    float now = Application.isPlaying ? Time.unscaledTime : 0.35f;
                    int maxDots = _missionPathDots.Count;
                    float limW = Mathf.Max(8f, halfW - 8f);
                    float limH = Mathf.Max(8f, halfH - 10f);
                    const float spacingPx = 11.5f;
                    const float heroClearancePx = 13.5f;
                    const float missionClearancePx = 16.0f;
                    const float FlowSpeedPx = 18f;
                    Color goldA = new Color(1f, 0.82f, 0.34f, 0.55f);   // mesmo dourado do marcador do objetivo
                    Color goldB = new Color(1f, 0.93f, 0.62f, 0.95f);

                    // Fluxo: os pontos escorrem do herói para o objetivo (fase avança com o tempo) e somem suavemente nas pontas.
                    float carry = (now * FlowSpeedPx) % spacingPx;
                    Vector2 prevWorld = new Vector2(_missionPathPoints[0].X, _missionPathPoints[0].Z);
                    Vector2 prev = toLocal(prevWorld.x, prevWorld.y);
                    for (int i = 1; i < _missionPathPoints.Count && used < maxDots; i++)
                    {
                        Vector2 currWorld = new Vector2(_missionPathPoints[i].X, _missionPathPoints[i].Z);
                        Vector2 curr = toLocal(currWorld.x, currWorld.y);
                        float segLen = Vector2.Distance(prev, curr);
                        if (segLen < 0.25f) { prev = curr; prevWorld = currWorld; continue; }

                        float d = carry;
                        while (d <= segLen && used < maxDots)
                        {
                            float t = d / segLen;
                            Vector2 p = Vector2.Lerp(prev, curr, t);
                            Vector2 wp = Vector2.Lerp(prevWorld, currWorld, t);
                            // A trilha guia mesmo por áreas ainda não exploradas (pedido do dono): sem filtro de neblina.
                            if (Mathf.Abs(p.x) <= limW && Mathf.Abs(p.y) <= limH
                                && p.magnitude >= heroClearancePx
                                && Vector2.Distance(p, missionLocalPos) >= missionClearancePx)
                            {
                                var dot = _missionPathDots[used];
                                dot.gameObject.SetActive(true);
                                var rt = (RectTransform)dot.transform;
                                rt.anchoredPosition = p;
                                float wave = 0.5f + 0.5f * Mathf.Sin(now * 5.0f - used * 0.55f);
                                float sz = 4.4f + wave * 1.3f;
                                rt.sizeDelta = new Vector2(sz, sz);
                                // fade perto do herói e perto do objetivo
                                float fadeHero = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(heroClearancePx, heroClearancePx + 26f, p.magnitude));
                                float fadeGoal = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(missionClearancePx, missionClearancePx + 30f, Vector2.Distance(p, missionLocalPos)));
                                Color c = Color.Lerp(goldA, goldB, wave);
                                c.a *= fadeHero * fadeGoal;
                                dot.color = c;
                                used++;
                            }
                            d += spacingPx;
                        }
                        carry = d - segLen;
                        prev = curr;
                        prevWorld = currWorld;
                    }
                }
            }

            ActiveMissionPathDotCount = used;
            for (int i = used; i < _missionPathDots.Count; i++)
            {
                if (_missionPathDots[i].gameObject.activeSelf)
                    _missionPathDots[i].gameObject.SetActive(false);
            }
        }

        private void UpdateMissionNorthVisual(Vector2 localPos, Vector3 heroWorldPos, float halfW, float halfH)
        {
            if (!_hasActiveMission)
            {
                _missionClampedToEdge = false;
                if (_missionPointer != null && _missionPointer.gameObject.activeSelf) _missionPointer.gameObject.SetActive(false);
                if (_missionBeacon != null && _missionBeacon.gameObject.activeSelf) _missionBeacon.gameObject.SetActive(false);
                if (_missionPulseRing != null && _missionPulseRing.gameObject.activeSelf) _missionPulseRing.gameObject.SetActive(false);
                if (_missionExclam != null && _missionExclam.gameObject.activeSelf) _missionExclam.gameObject.SetActive(false);
                if (_missionBar != null && _missionBar.gameObject.activeSelf) _missionBar.gameObject.SetActive(false);
                return;
            }

            float now = Application.isPlaying ? Time.unscaledTime : 0.35f;
            float pulse = 0.5f + 0.5f * Mathf.Sin(now * 4.4f);
            float radarCycle = Mathf.Repeat(now * 0.95f, 1f);

            float distMeters = Vector2.Distance(
                new Vector2(heroWorldPos.x, heroWorldPos.z),
                new Vector2(_missionWorldX, _missionWorldZ));

            // Limites úteis dentro do poço (deixando margem superior para a faixa dourada de missão)
            float leftEdge = -Mathf.Max(10f, halfW - 10f);
            float rightEdge = Mathf.Max(10f, halfW - 10f);
            float bottomEdge = -Mathf.Max(10f, halfH - 12f);
            float topEdge = Mathf.Max(10f, halfH - (_mode == KharDunMinimapMode.Expanded ? 44f : 28f));

            bool outOfView = localPos.x < leftEdge || localPos.x > rightEdge
                          || localPos.y < bottomEdge || localPos.y > topEdge;
            _missionClampedToEdge = outOfView;

            if (outOfView)
            {
                // Projeta raio do centro até a borda útil do poço -> seta dourada orbita como "Norte da Missão"
                float tx = localPos.x > 1e-4f ? rightEdge / localPos.x
                         : (localPos.x < -1e-4f ? leftEdge / localPos.x : float.MaxValue);
                float ty = localPos.y > 1e-4f ? topEdge / localPos.y
                         : (localPos.y < -1e-4f ? bottomEdge / localPos.y : float.MaxValue);
                float k = Mathf.Min(tx, ty);
                Vector2 rimPos = localPos * k;
                float angleDeg = Mathf.Atan2(localPos.x, localPos.y) * Mathf.Rad2Deg;

                if (_missionPointer != null)
                {
                    _missionPointer.gameObject.SetActive(true);
                    _missionPointer.anchoredPosition = rimPos;
                    _missionPointer.localEulerAngles = new Vector3(0f, 0f, -angleDeg);
                    float sz = 23f + pulse * 4f;
                    _missionPointer.sizeDelta = new Vector2(sz, sz);
                }
                if (_missionPulseRing != null)
                {
                    _missionPulseRing.gameObject.SetActive(true);
                    var prt = (RectTransform)_missionPulseRing.transform;
                    prt.anchoredPosition = rimPos;
                    float rsz = 20f + radarCycle * 18f;
                    prt.sizeDelta = new Vector2(rsz, rsz);
                    _missionPulseRing.color = new Color(1f, 0.84f, 0.34f, (1f - radarCycle) * 0.85f);
                }
                if (_missionBeacon != null && _missionBeacon.gameObject.activeSelf) _missionBeacon.gameObject.SetActive(false);
                if (_missionExclam != null && _missionExclam.gameObject.activeSelf) _missionExclam.gameObject.SetActive(false);
            }
            else
            {
                // Dentro do minimapa: farol dourado pulsante + "!" + onda de radar no ponto exato do objetivo
                if (_missionPointer != null && _missionPointer.gameObject.activeSelf) _missionPointer.gameObject.SetActive(false);
                if (_missionBeacon != null)
                {
                    _missionBeacon.gameObject.SetActive(true);
                    _missionBeacon.anchoredPosition = localPos;
                    float bsz = 18f + pulse * 4f;
                    _missionBeacon.sizeDelta = new Vector2(bsz, bsz);
                    var bimg = _missionBeacon.GetComponent<Image>();
                    if (bimg != null)
                        bimg.color = Color.Lerp(CosmicTheme.Gold, new Color(1f, 0.96f, 0.72f, 1f), pulse * 0.55f);
                }
                if (_missionExclam != null)
                {
                    _missionExclam.gameObject.SetActive(true);
                    ((RectTransform)_missionExclam.transform).anchoredPosition = localPos;
                }
                if (_missionPulseRing != null)
                {
                    _missionPulseRing.gameObject.SetActive(true);
                    var prt = (RectTransform)_missionPulseRing.transform;
                    prt.anchoredPosition = localPos;
                    float rsz = 18f + radarCycle * 24f;
                    prt.sizeDelta = new Vector2(rsz, rsz);
                    _missionPulseRing.color = new Color(1f, 0.84f, 0.34f, (1f - radarCycle) * 0.92f);
                }
            }

            if (_missionBar != null && _missionBarText != null)
            {
                _missionBar.gameObject.SetActive(true);
                _missionBarText.text = FormatMissionBanner(_missionLabel, Mathf.RoundToInt(distMeters), localPos);
            }
        }

        private static string ResolveCollectorTagLabel(string overrideLabel = null)
        {
            if (!string.IsNullOrWhiteSpace(overrideLabel))
                return overrideLabel.Trim().ToUpperInvariant();
            return LocalizationCatalog.T("COLETOR", "COLLECTOR", GameSettingsManager.CurrentLanguage);
        }

        private bool TryResolveActiveJackpotWorldPos(out float wx, out float wz, out string label)
        {
            if (_hasJackpotFromSource)
            {
                wx = _jackpotSourceWorldX;
                wz = _jackpotSourceWorldZ;
                label = _jackpotSourceLabel;
                return true;
            }
            if (Application.isPlaying)
            {
                var actor = JackpotGoblinRuntimeActor.ActiveInScene(gameObject.scene);
                if (actor == null)
                    actor = JackpotGoblinRuntimeActor.ActiveInScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
                if (actor != null && actor.Alive
                    && actor.Phase != JackpotGoblinPhase.Escaped
                    && actor.Phase != JackpotGoblinPhase.Dead)
                {
                    var pos = actor.transform.position;
                    wx = pos.x;
                    wz = pos.z;
                    label = ResolveCollectorTagLabel();
                    return true;
                }
            }
            wx = 0f;
            wz = 0f;
            label = null;
            return false;
        }

        private void UpdateJackpotCollectorVisual(Func<float, float, Vector2> toLocal, float halfW, float halfH)
        {
            bool active = TryResolveActiveJackpotWorldPos(out float wx, out float wz, out string label);
            _hasActiveJackpot = active;
            if (!active)
            {
                _jackpotClampedToEdge = false;
                if (_jackpotPulseRing != null && _jackpotPulseRing.gameObject.activeSelf) _jackpotPulseRing.gameObject.SetActive(false);
                if (_jackpotGlowHalo != null && _jackpotGlowHalo.gameObject.activeSelf) _jackpotGlowHalo.gameObject.SetActive(false);
                if (_jackpotIcon != null && _jackpotIcon.gameObject.activeSelf) _jackpotIcon.gameObject.SetActive(false);
                if (_jackpotTag != null && _jackpotTag.gameObject.activeSelf) _jackpotTag.gameObject.SetActive(false);
                return;
            }

            Vector2 localPos = toLocal(wx, wz);
            bool expanded = _mode == KharDunMinimapMode.Expanded;
            float leftEdge = -Mathf.Max(10f, halfW - 12f);
            float rightEdge = Mathf.Max(10f, halfW - 12f);
            float bottomEdge = -Mathf.Max(10f, halfH - 14f);
            float topMargin = _hasActiveMission ? (expanded ? 46f : 32f) : 14f;
            float topEdge = Mathf.Max(10f, halfH - topMargin);

            bool outOfView = localPos.x < leftEdge || localPos.x > rightEdge
                          || localPos.y < bottomEdge || localPos.y > topEdge;
            _jackpotClampedToEdge = outOfView;

            Vector2 drawPos = localPos;
            if (outOfView)
            {
                float tx = localPos.x > 1e-4f ? rightEdge / localPos.x
                         : (localPos.x < -1e-4f ? leftEdge / localPos.x : float.MaxValue);
                float ty = localPos.y > 1e-4f ? topEdge / localPos.y
                         : (localPos.y < -1e-4f ? bottomEdge / localPos.y : float.MaxValue);
                float k = Mathf.Min(tx, ty);
                drawPos = localPos * k;
            }

            float now = Application.isPlaying ? Time.unscaledTime : 0.35f;
            // Pulso duplo: batimento luminoso do cristal + onda de radar dourada expandindo
            float pulse = 0.5f + 0.5f * Mathf.Sin(now * 5.2f);
            float radarCycle = Mathf.Repeat(now * 1.15f, 1f);

            float baseIconSz = expanded ? 36f : 28f;
            float iconSz = baseIconSz + pulse * (expanded ? 7f : 5.5f);
            float haloSz = baseIconSz * 1.45f + pulse * (expanded ? 16f : 12f);
            // GlowRing desenha o anel em r=19.5/32 (~0.61 do raio do sprite): compensar para o radar nascer na borda do cristal e expandir para fora.
            float ringSz = baseIconSz * 1.48f + radarCycle * (expanded ? 64f : 52f);

            if (_jackpotPulseRing != null)
            {
                _jackpotPulseRing.gameObject.SetActive(true);
                var prt = (RectTransform)_jackpotPulseRing.transform;
                prt.anchoredPosition = drawPos;
                prt.sizeDelta = new Vector2(ringSz, ringSz);
                _jackpotPulseRing.color = new Color(1f, 0.84f, 0.24f, (1f - radarCycle) * 0.95f);
            }
            if (_jackpotGlowHalo != null)
            {
                _jackpotGlowHalo.gameObject.SetActive(true);
                var hrt = (RectTransform)_jackpotGlowHalo.transform;
                hrt.anchoredPosition = drawPos;
                hrt.sizeDelta = new Vector2(haloSz, haloSz);
                _jackpotGlowHalo.color = new Color(1f, 0.78f, 0.16f, 0.40f + pulse * 0.38f);
            }
            if (_jackpotIcon != null)
            {
                if (_jackpotIcon.sprite != HudRightRailStyle.GoldenCrystalIcon)
                    _jackpotIcon.sprite = HudRightRailStyle.GoldenCrystalIcon;
                _jackpotIcon.gameObject.SetActive(true);
                var irt = (RectTransform)_jackpotIcon.transform;
                irt.anchoredPosition = drawPos;
                irt.sizeDelta = new Vector2(iconSz, iconSz);
                _jackpotIcon.color = Color.Lerp(new Color(1f, 0.94f, 0.76f, 1f), Color.white, pulse);
            }
            if (_jackpotTag != null)
            {
                _jackpotTag.text = ResolveCollectorTagLabel(label);
                _jackpotTag.gameObject.SetActive(true);
                var trt = (RectTransform)_jackpotTag.transform;
                float tagOffsetY = drawPos.y > topEdge - 20f ? -(baseIconSz * 0.5f + 10f) : (baseIconSz * 0.5f + 10f);
                float tagX = Mathf.Clamp(drawPos.x, -Mathf.Max(12f, halfW - 34f), Mathf.Max(12f, halfW - 34f));
                float tagY = Mathf.Clamp(drawPos.y + tagOffsetY, bottomEdge + 2f, topEdge - 2f);
                trt.anchoredPosition = new Vector2(tagX, tagY);
                _jackpotTag.color = Color.Lerp(new Color(1f, 0.80f, 0.24f, 0.92f), new Color(1f, 0.97f, 0.72f, 1f), pulse * 0.65f);
            }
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
            int cx = Mathf.FloorToInt((wx - nav.OriginX) / nav.TileSize) + PadCells;
            int cy = Mathf.FloorToInt((wz - nav.OriginZ) / nav.TileSize) + PadCells;
            if (cx < 0 || cy < 0 || cx >= _texW || cy >= _texH) return false;
            return _fogCells[cy * _texW + cx] > 0.45f;
        }

        public static void ClearFogMemoryForTests()
        {
            FogMemory.Clear();
            foreach (var k in SavedFogKeys)
                PlayerPrefs.DeleteKey(k);
            SavedFogKeys.Clear();
        }
    }

    /// <summary>Adaptador da cena real de Khar-Dûn para o minimapa.</summary>
    public sealed class KharDunMinimapSceneSource : IKharDunMinimapSource, IKharDunExtraBeamTargetsSource
    {
        private readonly KharDunSceneRuntimeController _ctrl;
        private readonly List<KharDunWorldCombatController.SfxEnemyView> _enemies = new List<KharDunWorldCombatController.SfxEnemyView>(48);
        private TreasureChestInteractable3D[] _chests = Array.Empty<TreasureChestInteractable3D>();
        private Transform _cachedBaseSocket;
        private bool _baseSocketScanned;
        private float _nextChestScan;

        public KharDunMinimapSceneSource(KharDunSceneRuntimeController ctrl) { _ctrl = ctrl; }

        public bool TryGetBaseWorldPosition(out float wx, out float wz)
        {
            wx = 0f; wz = 0f;
            if (_ctrl == null) return false;
            if (!_baseSocketScanned || _cachedBaseSocket == null)
            {
                _baseSocketScanned = true;
                var socketsRoot = _ctrl.GetSocketsRoot();
                if (socketsRoot != null)
                {
                    foreach (Transform child in socketsRoot.transform)
                    {
                        if (child != null && InteractableVisualGuard.IsCampRestSocketName(child.name))
                        {
                            _cachedBaseSocket = child;
                            break;
                        }
                    }
                }
            }
            if (_cachedBaseSocket == null) return false;
            wx = _cachedBaseSocket.position.x;
            wz = _cachedBaseSocket.position.z;
            return true;
        }

        public WalkGridNavGraph Nav => _ctrl != null ? _ctrl.NavGraph : null;
        public bool IsCave => _ctrl != null && _ctrl.IsDarkCavernScene;
        public Transform Hero => _ctrl != null ? _ctrl.HeroTransform : null;
        public Transform Partner => _ctrl != null ? _ctrl.PartnerTransform : null;
        public float CameraYawDegrees => _ctrl != null && _ctrl.TacticalCamera != null ? _ctrl.TacticalCamera.transform.eulerAngles.y : 0f;

        /// <summary>Inclui o 3º acompanhante ativo em campo (ex.: Kael / Aelira) no feixe de teletransporte da equipe.</summary>
        public void CollectExtraBeamTargets(List<Transform> into)
        {
            if (into == null || _ctrl == null) return;
            var extra = _ctrl.ExtraAllyTransform;
            if (extra != null && (extra.gameObject.activeInHierarchy || !Application.isPlaying) && !into.Contains(extra))
                into.Add(extra);
        }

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

        /// <summary>
        /// Resolve o socket e o rótulo curto do objetivo ativo da missão principal para cada cenário de Khar-Dûn.
        /// Puro/estático para testes EditMode e uso em runtime no Norte de Missão do minimapa.
        /// </summary>
        public static bool TryResolveMissionTarget(
            KharDunSceneKind sceneKind,
            Chapter01TrilogyProgressState prog,
            KharDunCenarioCBossDilemmaState dilemma,
            out string primarySocket,
            out string fallbackSocket,
            out string label)
        {
            primarySocket = null;
            fallbackSocket = null;
            label = null;

            switch (sceneKind)
            {
                case KharDunSceneKind.CenarioA_CrateraDaNave:
                {
                    if (dilemma != null && dilemma.PendingReturnToCrashedShip)
                    {
                        if (!dilemma.KorrCityAbandoned)
                        {
                            primarySocket = "Dwarf_ReturnByCrashedShip";
                            fallbackSocket = "Socket_CrashedShip";
                            label = "FALAR COM O ANÃO";
                        }
                        else
                        {
                            primarySocket = "Socket_CrashedShip";
                            fallbackSocket = "Socket_PlayerSpawn";
                            label = "NAVE ACIDENTADA";
                        }
                        return true;
                    }
                    bool caveUnlocked = prog != null &&
                        (prog.CenarioBCaveUnlocked
                         || prog.ValeriusKorrRecruited
                         || prog.IsPartyMember(PartyCompanionIds.ValeriusKorr));
                    if (!caveUnlocked)
                    {
                        primarySocket = "Socket_Personagem_Leste";
                        fallbackSocket = "Socket_CaveEntrance_Arch";
                        label = "VALERIUS KORR";
                    }
                    else
                    {
                        primarySocket = "Socket_CaveEntrance_Arch";
                        fallbackSocket = "Trigger_ToCenarioB";
                        label = "ENTRADA DA CAVERNA";
                    }
                    return true;
                }
                case KharDunSceneKind.CenarioB_CavernaDos4Pilares:
                {
                    if (dilemma != null && dilemma.PendingReturnToCrashedShip)
                    {
                        primarySocket = "Socket_EntryStairs_CenarioB";
                        fallbackSocket = "Socket_PlayerSpawn_B";
                        label = "SAIR P/ CRATERA";
                        return true;
                    }
                    bool crystalCollected = prog != null && prog.CenarioBFloatingCrystalCollected;
                    bool portalActive = prog != null && (prog.CenarioBHiddenPortalActive || crystalCollected);
                    bool pillarsSolved = prog != null && (prog.CenarioBCrystalBridgeMaterialized || prog.CenarioBPillarPuzzleSolved);
                    bool tabletRead = prog != null && prog.CenarioBTabletRead;

                    int activatedCount = prog != null ? KharDunPillarPuzzle.CountActivated(prog) : 0;
                    int nextPillar = prog != null ? KharDunPillarPuzzle.NextUnactivatedPillarIndex(prog) : 0;
                    if (portalActive)
                    {
                        primarySocket = "Socket_HiddenPortal_West";
                        fallbackSocket = "Trigger_ToCenarioC";
                        label = "PORTAL OCULTO";
                    }
                    else if (pillarsSolved)
                    {
                        primarySocket = "Socket_FloatingCrystal_Pedestal";
                        fallbackSocket = "Socket_CrystalPedestal";
                        label = "CRISTAL FLUTUANTE";
                    }
                    else if (tabletRead || activatedCount > 0)
                    {
                        int targetIdx = nextPillar >= 0 ? nextPillar : 0;
                        string code = KharDunPillarPuzzle.PillarCompassCode(targetIdx);
                        primarySocket = "Socket_Pillar_" + code;
                        fallbackSocket = KharDunPillarPuzzleData.PillarSocketNames[targetIdx];
                        label = activatedCount == 0 ? "4 PILARES" : $"PILAR {code} ({targetIdx + 1}/4)";
                    }
                    else
                    {
                        primarySocket = "Socket_FloorInscriptionTablet";
                        fallbackSocket = "Socket_FloorInscription_Tablet";
                        label = "PLACA DOS PILARES";
                    }
                    return true;
                }
                case KharDunSceneKind.CenarioC_CidadeDoKoorEColosso:
                {
                    if (dilemma != null && dilemma.Phase == CenarioCBossSequencePhase.CavernCollapsingToDoor)
                    {
                        primarySocket = "Socket_CollapsingGallery_Korr";
                        fallbackSocket = "Socket_EntryPortal_FromCenarioB";
                        label = "PORTA DE SAÍDA";
                        return true;
                    }
                    bool bossResolved = dilemma != null && dilemma.Phase == CenarioCBossSequencePhase.DecisionResolved;
                    if (!bossResolved)
                    {
                        if (prog != null && !prog.KoorDwarfShopTutorialCompleted)
                        {
                            primarySocket = "Socket_NPC_DwarfMerchant";
                            fallbackSocket = "Socket_Boss_ColossoSubterraneo";
                            label = "FALAR COM O ANÃO";
                        }
                        else
                        {
                            primarySocket = "Socket_Boss_ColossoSubterraneo";
                            fallbackSocket = "Socket_MiniBoss_C_Gate";
                            label = "BOSS COLOSSO";
                        }
                    }
                    else if (dilemma.AwaitingDwarfEvacuationTalk)
                    {
                        primarySocket = "Socket_NPC_DwarfMerchant";
                        fallbackSocket = "Socket_EntryPortal_FromCenarioB";
                        label = "FALAR COM O ANÃO";
                    }
                    else if (dilemma.EvacuationCountdownActive)
                    {
                        primarySocket = "Socket_EntryPortal_FromCenarioB";
                        fallbackSocket = "Socket_CollapsingGallery_Korr";
                        int secs = Mathf.Max(1, Mathf.CeilToInt(dilemma.RemainingEvacuationSeconds));
                        int mins = secs / 60;
                        int rem = secs % 60;
                        label = $"SAIR DA CAVERNA ({mins:00}:{rem:00})";
                    }
                    else if (dilemma.PendingReturnToCrashedShip)
                    {
                        primarySocket = "Socket_EntryPortal_FromCenarioB";
                        fallbackSocket = "Socket_CollapsingGallery_Korr";
                        label = "SAIR P/ CENÁRIO B";
                    }
                    else if (dilemma.MustBacktrackThroughEntry || dilemma.DirectExitSealed)
                    {
                        primarySocket = "Socket_EntryPortal_FromCenarioB";
                        fallbackSocket = "Socket_CollapsingGallery_Korr";
                        label = "PORTAL DE RETORNO";
                    }
                    else
                    {
                        primarySocket = "Socket_CollapsingGallery_Korr";
                        fallbackSocket = "Socket_EntryPortal_FromCenarioB";
                        label = "SAÍDA P/ NAVE";
                    }
                    return true;
                }
                default:
                    return false;
            }
        }

        private bool TryResolveLiveMissionWorldTarget(out float wx, out float wz, out string label)
        {
            wx = 0f; wz = 0f; label = null;
            if (_ctrl == null) return false;
            var prog = _ctrl.Session?.Chapter01Trilogy;
            var dilemma = _ctrl.Session?.CenarioCBossDilemma;
            if (!TryResolveMissionTarget(_ctrl.SceneKind, prog, dilemma, out string primary, out string fallback, out label))
                return false;

            // Se o objetivo for o Boss do Cenário C e o ator 3D dele estiver vivo na arena, rastreia a posição real dele
            if (primary == "Socket_Boss_ColossoSubterraneo" && _ctrl.WorldCombat?.SfxBossTransform != null
                && _ctrl.WorldCombat.SfxBossTransform.gameObject.activeInHierarchy)
            {
                var bt = _ctrl.WorldCombat.SfxBossTransform;
                wx = bt.position.x;
                wz = bt.position.z;
                return true;
            }

            Transform sock = !string.IsNullOrEmpty(primary) ? _ctrl.FindSocket(primary) : null;
            if (sock == null && !string.IsNullOrEmpty(fallback))
                sock = _ctrl.FindSocket(fallback);
            if (sock == null && primary == "Socket_HiddenPortal_West")
                sock = _ctrl.FindSocket("Socket_Portal_ToCenarioC");
            if (sock == null && ((primary != null && primary.StartsWith("Socket_Pillar_", StringComparison.Ordinal))
                              || (fallback != null && fallback.StartsWith("Socket_PuzzlePillar_", StringComparison.Ordinal))))
            {
                // Qualquer pilar do enigma disponível na cena serve como centro de referência
                var root = _ctrl.GetSocketsRoot();
                if (root != null)
                {
                    foreach (Transform child in root.transform)
                    {
                        if (child != null && (child.name.StartsWith("Socket_Pillar_", StringComparison.Ordinal)
                                              || child.name.StartsWith("Socket_PuzzlePillar_", StringComparison.Ordinal)))
                        {
                            sock = child;
                            break;
                        }
                    }
                }
            }
            if (sock == null) return false;
            wx = sock.position.x;
            wz = sock.position.z;
            return true;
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
                    if (e.SpeciesId == JackpotGoblinRules.SpeciesId)
                    {
                        into.Add(new KharDunHudMinimap.Marker { Kind = KharDunHudMinimap.MarkerKind.JackpotCollector, WorldX = e.T.position.x, WorldZ = e.T.position.z, AlwaysVisible = true });
                        continue;
                    }
                    if (StrategicMiniBossCatalog.IsStrategicMiniBossId(e.SpeciesId))
                        continue;
                    into.Add(new KharDunHudMinimap.Marker { Kind = KharDunHudMinimap.MarkerKind.Enemy, WorldX = e.T.position.x, WorldZ = e.T.position.z });
                }
                wc.CollectStrategicMiniBossMinimapMarkers(into);
                var boss = wc.SfxBossTransform;
                if (boss != null && boss.gameObject.activeInHierarchy)
                    into.Add(new KharDunHudMinimap.Marker { Kind = KharDunHudMinimap.MarkerKind.Boss, WorldX = boss.position.x, WorldZ = boss.position.z });
            }
            var extraAlly = _ctrl.ExtraAllyTransform;
            if (extraAlly != null && extraAlly != _ctrl.PartnerTransform && extraAlly.gameObject.activeInHierarchy)
                into.Add(new KharDunHudMinimap.Marker { Kind = KharDunHudMinimap.MarkerKind.Ally, WorldX = extraAlly.position.x, WorldZ = extraAlly.position.z });
            float now = Time.realtimeSinceStartup;
            if (now >= _nextChestScan)
            {
                _nextChestScan = now + 2f;
                _chests = UnityEngine.Object.FindObjectsByType<TreasureChestInteractable3D>(FindObjectsSortMode.None);
            }
            var nav = Nav;
            for (int i = 0; i < _chests.Length; i++)
            {
                var c = _chests[i];
                if (c == null || c.IsOpened || !c.gameObject.activeInHierarchy) continue;
                Vector3 pos = c.transform.position;
                var col = c.GetComponent<Collider>();
                if (col != null) pos = col.bounds.center;
                float wx = pos.x, wz = pos.z;
                // Se o pivô do baú encostar em uma célula de parede/beco fechado, ajusta o marcador para a célula andável acessível mais próxima
                if (nav != null && nav.WorldToCell(wx, wz, out int cgx, out int cgy) && !nav.IsTerrainWalkable(cgx, cgy))
                {
                    bool foundWalkable = false;
                    float bestD2 = float.MaxValue;
                    int bestX = cgx, bestY = cgy;
                    for (int rad = 1; rad <= 4 && !foundWalkable; rad++)
                    {
                        for (int dy = -rad; dy <= rad; dy++)
                        for (int dx = -rad; dx <= rad; dx++)
                        {
                            if (Mathf.Abs(dx) != rad && Mathf.Abs(dy) != rad) continue;
                            int nx = cgx + dx, ny = cgy + dy;
                            if (nx < 0 || ny < 0 || nx >= nav.Width || ny >= nav.Height) continue;
                            if (!nav.IsTerrainWalkable(nx, ny)) continue;
                            float d2 = dx * dx + dy * dy;
                            if (d2 < bestD2) { bestD2 = d2; bestX = nx; bestY = ny; foundWalkable = true; }
                        }
                    }
                    if (foundWalkable)
                    {
                        wx = nav.OriginX + (bestX + 0.5f) * nav.TileSize;
                        wz = nav.OriginZ + (bestY + 0.5f) * nav.TileSize;
                    }
                }
                into.Add(new KharDunHudMinimap.Marker { Kind = KharDunHudMinimap.MarkerKind.Chest, WorldX = wx, WorldZ = wz });
            }
            if (_ctrl.TryGetStartCheckpointWorldPosition(out float cpx, out float cpz)) // t673u: checkpoint inicial
                into.Add(new KharDunHudMinimap.Marker { Kind = KharDunHudMinimap.MarkerKind.Checkpoint, WorldX = cpx, WorldZ = cpz });
            if (GameSettingsManager.BaseHealHintTriggeredOnce && TryGetBaseWorldPosition(out float bx, out float bz))
            {
                into.Add(new KharDunHudMinimap.Marker { Kind = KharDunHudMinimap.MarkerKind.Base, WorldX = bx, WorldZ = bz });
            }
            if (TryResolveLiveMissionWorldTarget(out float mx, out float mz, out string mLabel))
            {
                into.Add(new KharDunHudMinimap.Marker
                {
                    Kind = KharDunHudMinimap.MarkerKind.Mission,
                    WorldX = mx,
                    WorldZ = mz,
                    Label = mLabel
                });
            }
        }
    }
}
