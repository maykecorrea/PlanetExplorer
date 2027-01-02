using System.Collections;
using System;
using System.Collections.Generic;
using PlanetDiscover.Backend;
using PlanetDiscover.Presentation;
using PlanetDiscover.Presentation.Input;
using PlanetDiscover.Presentation.Party;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Story;
using UnityEngine;
using UnityEngine.UI;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// HUD Unificado Compacto para cenas autônomas (Fase 1 Khar-Dûn e Nave-Mãe), com as molduras 2D
    /// já importadas em Resources/Textures/UI (sem caixas planas e sem arte gerada):
    /// - Topo-Esquerdo: cartão ornamentado (frame_deity_gold) com retrato do herói,
    ///   nome, classe ativa (`✦ HERDEIRO DE ANU`) e Soberanos / Metais / Minerais.
    /// - Inferior-Central: card 760×168 (Asas + barras líquidas oficiais de HP/MP + trilha de EXP + 8 slots em frame_card_slot).
    ///   A faixa solta de prompt [F] foi removida (o prompt flutuante no mundo cuida da interação).
    /// </summary>
    public sealed class CompactSceneVitalsAndClassBarHud : MonoBehaviour
    {
        private sealed class MiniSkillSlot
        {
            public RawImage Icon;
            public Image CdFill;
            public Text CdText;
            public Text Label;
            public Text CostText;
            public Text CastText;
            public RectTransform Root;
            public Image Flash;
            public Image HoverGlow;
            public Text EmptyGlyph;
            public Image LockIcon;
            public Image TemporalGleam;
            public RawImage TemporalFrame;
            public int TemporalFxMode;
            public float TemporalFxTimer;
            public float TemporalFxDuration;
            public Color TemporalFxTint = Color.white;
            public float HoverT;
            public float PressT;
            public ClassSkillBarSlotData Data;
            public string LastSkillId = "";
            public bool HasDisplayState;
            public bool LastUnlocked;
            public bool LastOnCooldown;
            public bool LastLowMp;
            public int LastRequiredLevel = int.MinValue;
            public int LastEffMpCost = int.MinValue;
            public float LastTpCost = -1f;
            public float LastCastSeconds = -1f;
            public int LastCdBucket = int.MinValue;
            public GameLanguage LastLang = (GameLanguage)(-1);
            public readonly SkillCooldownRadialModel Cd = new SkillCooldownRadialModel();
        }

        private static Texture2D _hasteHudFrameTex;
        private static Texture2D _foldHudFrameTex;
        private static Texture2D _fractureHudFrameTex;
        private static Texture2D _reversionHudFrameTex;
        private static Texture2D _collapseHudUltFlashTex;
        private static readonly System.Collections.Generic.Dictionary<string, Texture2D> _vanguardHudFrameCache = new System.Collections.Generic.Dictionary<string, Texture2D>(8, StringComparer.OrdinalIgnoreCase);
        private static readonly System.Collections.Generic.Dictionary<string, Texture2D> _voidHudFrameCache = new System.Collections.Generic.Dictionary<string, Texture2D>(8, StringComparer.OrdinalIgnoreCase);
        private static Texture2D _collapseLeftBracketTex;
        private static Texture2D _collapseRightBracketTex;
        private static Texture2D _collapseMetronomeBarTex;
        private static Texture2D _collapseWaveDiamondTex;
        private static Texture2D _collapseCutinBannerTex;
        private static Texture2D _collapseCdRewindArcTex;
        private static Texture2D _collapseHasteEmblemTex;

        private static Texture2D _voidEclipseLeftBracketTex;
        private static Texture2D _voidEclipseRightBracketTex;
        private static Texture2D _voidEclipseMeteorBarTex;
        private static Texture2D _voidEclipseMeteorOrbTex;
        private static Texture2D _voidEclipseCutinBannerTex;
        private static Texture2D _voidEclipseGravityPulseTex;
        private static Texture2D _voidSpecterBadgeTex;
        private static Texture2D _voidSpecterEmblemTex;
        private static Font _cachedCjkHudFont;
        private static Font _cachedArabicHudFont;

        // Kit Screen-Space UI/UX da Ultimate Colapso Eterno da Realidade (ete_juizo_eternidade)
        private GameObject _collapseOverlayRoot;
        private Image _collapseStopVeil;
        private RawImage _collapseLeftBracket;
        private RawImage _collapseRightBracket;
        private RawImage _collapseCutinBanner;
        private Text _collapseCutinTitle;
        private RawImage _collapseMetronomeBar;
        private readonly RawImage[] _collapseWavePips = new RawImage[5];
        private readonly float[] _collapseWavePipTimers = new float[5];
        private readonly bool[] _collapseWavePipLit = new bool[5];
        private RawImage _collapseHasteEmblem;
        private Text _collapseHasteText;
        private bool _collapseStopActive;
        private float _collapseStopElapsed;
        private float _collapseStopDuration = 3.5f;
        private float _collapseCutinTimer = -1f;
        private float _collapseHasteRemaining;
        private float _collapseHasteDuration = 5.0f;

        // Kit Screen-Space UI/UX da Ultimate Eclipse do Buraco Negro Supremo (vaz_colapso_apocalipse)
        private GameObject _voidEclipseOverlayRoot;
        private Image _voidEclipseStopVeil;
        private RawImage _voidEclipseLeftBracket;
        private RawImage _voidEclipseRightBracket;
        private RawImage _voidEclipseCutinBanner;
        private Text _voidEclipseCutinTitle;
        private RawImage _voidEclipseMeteorBar;
        private readonly RawImage[] _voidEclipseMeteorPips = new RawImage[5];
        private readonly float[] _voidEclipseMeteorPipTimers = new float[5];
        private readonly bool[] _voidEclipseMeteorPipLit = new bool[5];
        private RawImage _voidSpecterBadge;
        private Text _voidSpecterText;
        private bool _voidEclipseActive;
        private float _voidEclipseElapsed;
        private float _voidEclipseDuration = 5.0f;
        private float _voidEclipseCutinTimer = -1f;
        private int _voidSpecterActiveCount;
        private float _voidSpecterRemaining;
        private float _voidSpecterFadeAlpha;
        private float _voidSpecterAge;

        public static CompactSceneVitalsAndClassBarHud ActiveInstance { get; private set; }

        private GameSession _session;
        private Font _font;
        private bool _showSkillSlots = true;

        private Text _headerText;
        private Text _classBadgeText;
        private Text _levelBadgeText;
        private RectTransform _levelBadgeRt;
        private GameObject _portraitFrame;
        private RectTransform _identityCardRt;
        private CosmicNeonGraphic _cardAura;
        private Image _anuChassisImage;
        private RectTransform _cardDividerRt;
        private HeroIdentityCardInteraction _cardInteraction;
        private RectTransform _cardTooltipRt;
        private Text _cardTooltipText;
        private CosmicNeonGraphic _cardTooltipAura;

        // Relógio do Sol Central Cósmico ao lado do nome do herói + barras de Fome & Sede no cartão de identidade
        private RectTransform _cosmicClockBadgeRt;
        private Text _cosmicClockText;
        private RectTransform _survivalRowRt;
        private Image _hungerFill;
        private Text _hungerText;
        private Image _thirstFill;
        private Text _thirstText;
        private string _lastCosmicClockTooltip = "";

        public Text CosmicClockText => _cosmicClockText;
        public Image HungerFillImage => _hungerFill;
        public Image ThirstFillImage => _thirstFill;

        /// <summary>Chip de recurso do cartão do herói: ícone real + valor; o nome aparece no tooltip.</summary>
        public sealed class ResourceChipView
        {
            public string Id;
            public string DisplayName;
            public string IconPath;
            public RectTransform Root;
            public RawImage Icon;
            public Text Value;
            public CosmicNeonGraphic Aura;
            public Color Accent;
        }

        private readonly List<ResourceChipView> _resChips = new List<ResourceChipView>(3);
        public IReadOnlyList<ResourceChipView> ResourceChips => _resChips;
        public HeroIdentityCardInteraction CardInteraction => _cardInteraction;
        public HeroStatusEffectsTray StatusEffectsTray => _statusTray;
        private HeroStatusEffectsTray _statusTray;
        public VitalCrystalHintOverlay CrystalHints => _crystalHints;
        private VitalCrystalHintOverlay _crystalHints;
        public const float ResChipHeight = 25f;
        public const float ResIconSize = 18f;
        public const float SurvivalRowHeight = 16f;
        private LiquidVitalBarView _hpView;
        private LiquidVitalBarView _mpView;
        private RectTransform _hpHexRect;
        private Image _hpHexFillImg;
        private Image _hpHexFallbackFill;
        private Material _hpHexFillMat;
        private Text _hpValueText;
        private RectTransform _mpHexRect;
        private Image _mpHexFillImg;
        private Image _mpHexFallbackFill;
        private Material _mpHexFillMat;
        private Text _mpValueText;
        private Image _lightningRiftImg;
        private Material _lightningRiftMat;
        private float _vitalAnimTime;
        private readonly DelayedVitalBarModel _hpBar = new DelayedVitalBarModel(1f);
        private readonly DelayedVitalBarModel _mpBar = new DelayedVitalBarModel(1f);
        private readonly LiquidVitalFxModel _hpFx = new LiquidVitalFxModel();
        private readonly LiquidVitalFxModel _mpFx = new LiquidVitalFxModel();
        private object _barsHeroRef;
        private string _lastTopPortraitKey = "";
        private float _leaderSwitchPulseTimer;

        // Dirty-check caches para evitar GC/rebuild por frame no Update()
        private string _cachedHeroName;
        private int _cachedLastBarLevel = int.MinValue;
        private GameLanguage _cachedHudLang = (GameLanguage)(-1);
        private string _cachedClassName;
        private bool _cachedHeroFemale;
        private int _cachedHp = int.MinValue;
        private int _cachedMaxHp = int.MinValue;
        private int _cachedMp = int.MinValue;
        private int _cachedMaxMp = int.MinValue;
        private int _cachedCp = int.MinValue;
        private int _cachedCpAtk = int.MinValue;
        private int _cachedCpMag = int.MinValue;
        private int _cachedCpDef = int.MinValue;
        private int _cachedCpSpd = int.MinValue;
        private float _cachedCpTimer;
        private int _cachedHungerPct = int.MinValue;
        private int _cachedThirstPct = int.MinValue;
        private bool _cachedThirstShield;
        private bool _cachedHungryWarn;
        private bool _cachedThirstyWarn;
        private bool _cachedPausedInShip;
        private int _cachedClockDay = int.MinValue;
        private int _cachedClockHour = int.MinValue;
        private int _cachedClockMinute = int.MinValue;
        private bool _cachedClockReady;
        private int _cachedExpCurrent = int.MinValue;
        private int _cachedExpReq = int.MinValue;
        private long _cachedExpUnconsolidated = long.MinValue;
        private int _cachedConsolidatedLevel = int.MinValue;
        private int _cachedConsolidatedExp = int.MinValue;

        private CosmicExpBarView _expBarView;
        public CosmicExpBarView ExpBarView => _expBarView;
        private RectTransform _bottomDockRt;
        private RectTransform _unifiedPotionHost;
        private RectTransform _dockShelfRt;
        private RectTransform _leftMedallionHost;
        private RectTransform _centerDiamondCrestRt;
        private Text _dockLevelText;
        private Text _dockCombatPowerText;
        private PlayerCastBarHud _castBarHud;

        /// <summary>Posições X (centro do dock) dos 8 slots de skill na linha inferior (4 esq. + 4 dir., 62×62).</summary>
        public static readonly float[] UnifiedSkillSlotCenterXs = { -242f, -174f, -106f, -38f, 38f, 106f, 174f, 242f };

        /// <summary>Posições X (centro do dock) dos 5 slots de poção (R/T/G/V/F4) + Bolsa (I) acima das skills, ladeando o losango central.</summary>
        public static readonly float[] UnifiedPotionSlotCenterXs = { -222f, -158f, -94f, 94f, 158f, 222f };

        public RectTransform BottomDockRect => _bottomDockRt;
        public RectTransform DockShelfRect => _dockShelfRt;
        public RectTransform UnifiedPotionHost => _unifiedPotionHost;
        public RectTransform LeftMedallionHost => _leftMedallionHost;
        public GameSession Session => _session;
        public RectTransform CenterDiamondCrestRect => _centerDiamondCrestRt;
        public Text DockLevelText => _dockLevelText;
        public Text DockCombatPowerText => _dockCombatPowerText;
        public PlayerCastBarHud CastBarHud => _castBarHud;
        private WorldOverheadVitalsAndTargetOverlay _overheadOverlay;
        public WorldOverheadVitalsAndTargetOverlay OverheadOverlay => _overheadOverlay;
        private readonly List<MiniSkillSlot> _slots = new List<MiniSkillSlot>(8);
        private float _frameDt;

        // Tooltip das skills (hover do mouse sobre o slot; nenhum raycast: o HUD continua sem bloquear cliques)
        private Canvas _canvas;
        private RectTransform _tooltipRt;
        private CanvasGroup _tooltipGroup;
        private Text _ttTitle;
        private Text _ttMeta;
        private Text _ttDesc;
        private Text _ttState;
        private Text _ttHint;
        private int _tooltipSlot = -1;
        private int _hoveredSlot = -1;
        private float _tooltipAlpha;
        private static readonly Color ReadyFlashColor = new Color(1f, 0.86f, 0.46f, 1f);

        private void OnEnable()
        {
            ActiveInstance = this;
            if (Application.isPlaying)
                SkillStageLegendaryHudOverlay.EnsureMounted();
        }

        private void OnDisable()
        {
            if (ActiveInstance == this)
                ActiveInstance = null;
        }

        private void OnDestroy()
        {
            if (ActiveInstance == this)
                ActiveInstance = null;
            DestroyMat(ref _hpHexFillMat);
            DestroyMat(ref _mpHexFillMat);
            DestroyMat(ref _lightningRiftMat);
        }

        private static void DestroyMat(ref Material mat)
        {
            if (mat == null) return;
            if (Application.isPlaying) Destroy(mat);
            else DestroyImmediate(mat);
            mat = null;
        }

        public void Initialize(Transform canvasRoot, GameSession session, Font font = null, bool showSkillSlots = true)
        {
            var e = InitializeCore(canvasRoot, session, font, showSkillSlots, false);
            while (e.MoveNext()) { }
        }

        /// <summary>Mesma montagem de <see cref="Initialize"/>, uma parte por frame (sob o loading, t563u).</summary>
        public IEnumerator InitializeSliced(Transform canvasRoot, GameSession session, Font font = null, bool showSkillSlots = true)
            => InitializeCore(canvasRoot, session, font, showSkillSlots, true);

        /// <summary>Tempos (ms) das partes da última montagem.</summary>
        public static string LastInitTimings { get; private set; } = "";

        private IEnumerator InitializeCore(Transform canvasRoot, GameSession session, Font font, bool showSkillSlots, bool sliced)
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var tl = new System.Text.StringBuilder();
            void M(string k) { tl.Append(k).Append('=').Append(sw.Elapsed.TotalMilliseconds.ToString("0")).Append(' '); sw.Restart(); PlanetDiscover.Presentation.Loading.FrameTag.Init = "vitals." + k; }
            ActiveInstance = this;
            _session = session;
            _font = font ?? PartyUiKit.BodyFont ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            _showSkillSlots = showSkillSlots;
            _canvas = canvasRoot != null ? canvasRoot.GetComponentInParent<Canvas>() : null;

            _overheadOverlay = WorldOverheadVitalsAndTargetOverlay.Build(canvasRoot, _font, _session);
            BuildTopLeftIdentityCard(canvasRoot);
            M("card"); if (sliced) { yield return null; sw.Restart(); }
            _statusTray = HeroStatusEffectsTray.Build(canvasRoot, _font, "HeroStatusEffectsTray");
            PositionStatusEffectsTray();
            M("tray"); if (sliced) { yield return null; sw.Restart(); }
            BuildBottomVitalsAndSkillsDock(canvasRoot);
            M("dock"); if (sliced) { yield return null; sw.Restart(); }
            if (_showSkillSlots)
            {
                _crystalHints = VitalCrystalHintOverlay.Build(canvasRoot, _font);
                _crystalHints?.Bind(_session, null);
            }
            M("hints"); if (sliced) { yield return null; sw.Restart(); }
            var shortcuts = HudShortcutsMenu.Install(canvasRoot, _font);
            if (shortcuts != null && _showSkillSlots && _dockShelfRt != null && _slots.Count > 0)
                shortcuts.DockAfter(_dockShelfRt, _dockShelfRt, 2f);
            M("shortcuts"); if (sliced) { yield return null; sw.Restart(); }
            Refresh(_session);
            M("refresh"); if (sliced) { yield return null; sw.Restart(); }
            Canvas.ForceUpdateCanvases();
            _hpView?.RefreshInsets();
            _mpView?.RefreshInsets();
            if (_expBarView != null)
            {
                var crt = _canvas != null ? _canvas.transform as RectTransform : null;
                _expBarView.RefreshLayout(crt != null && crt.rect.width > 100f ? crt.rect.width : 1920f);
            }
            if (Application.isPlaying)
                GlobalOnlineChatOverlay.EnsureActive(_session);
            M("layout");
            LastInitTimings = tl.ToString().Trim();
        }

        public void BindSession(GameSession session)
        {
            _session = session ?? _session;
            _overheadOverlay?.Bind(_session);
            if (Application.isPlaying && _session != null)
                GlobalOnlineChatOverlay.EnsureActive(_session);
            Refresh(_session);
        }

        private void Update()
        {
            _frameDt = Time.unscaledDeltaTime;
            if (_session != null)
                Refresh(_session);
            _frameDt = 0f;
            StepVitalBars(Time.unscaledDeltaTime);
            UpdateTemporalSlotFeedbacks(Time.unscaledDeltaTime);
            if (!MenuOpenState.IsAnyFullMenuOpen)
            {
                UpdateEternalCollapseHudOverlay(Time.unscaledDeltaTime);
                UpdateVoidEclipseHudOverlay(Time.unscaledDeltaTime);
            }
            UpdateSlotInteraction(Time.unscaledDeltaTime);
            UpdateSkillTooltip(Time.unscaledDeltaTime);
            UpdateCardTooltip();
        }

        private void StepVitalBars(float dt)
        {
            bool cheap = HudUiKit.CheapMotion;
            _vitalAnimTime += dt;
            _hpBar.Cheap = cheap;
            _mpBar.Cheap = cheap;
            _hpBar.Step(dt);
            _mpBar.Step(dt);
            _hpFx.Step(_hpBar, dt, cheap);
            _mpFx.Step(_mpBar, dt, cheap);
            _hpView?.Apply(_hpBar, _hpFx, null, cheap);
            _mpView?.Apply(_mpBar, _mpFx, null, cheap);
            ApplyHexPlasma(_hpHexFillMat, _hpHexFallbackFill, _hpBar, _hpFx, 0f, cheap);
            ApplyHexPlasma(_mpHexFillMat, _mpHexFallbackFill, _mpBar, _mpFx, 1f, cheap);
            if (_lightningRiftMat != null)
            {
                _lightningRiftMat.SetFloat("_AnimTime", _vitalAnimTime);
                float surge = Mathf.Clamp01(Mathf.Max(_hpFx.Flash, _mpFx.Flash) * 1.4f + Mathf.Max(_hpFx.HealShimmer, _mpFx.HealShimmer) * 0.9f);
                _lightningRiftMat.SetFloat("_Surge", surge);
            }
            _expBarView?.Step(dt, cheap);
        }

        private void ApplyHexPlasma(Material mat, Image fallbackFill, DelayedVitalBarModel bar, LiquidVitalFxModel fx, float side, bool cheap)
        {
            if (fallbackFill != null && bar != null)
                fallbackFill.fillAmount = bar.Front;
            if (mat == null) return;
            mat.SetFloat("_Side", side);
            mat.SetFloat("_AnimTime", _vitalAnimTime);
            mat.SetFloat("_Cheap", cheap ? 1f : 0f);
            if (bar != null)
            {
                mat.SetFloat("_Fill", bar.Front);
                mat.SetFloat("_GhostFill", bar.Ghost);
                mat.SetFloat("_HealPreview", bar.HealPreviewActive ? 1f : 0f);
            }
            if (fx != null)
            {
                mat.SetFloat("_Flash", fx.Flash);
                mat.SetFloat("_HealShimmer", fx.HealShimmer);
                mat.SetFloat("_LowPulse", fx.LowPulse);
            }
        }

        public void Refresh(GameSession session)
        {
            if (session == null) return;
            _session = session;

            var hero = (session.PlayerSquad != null && session.PlayerSquad.Count > 0) ? session.PlayerSquad[0] : null;
            var slotsData = session.GetActiveHeroSkillBarSlots(hero);
            string className = (slotsData.Count > 0 && !string.IsNullOrEmpty(slotsData[0].OwnerClassName))
                ? slotsData[0].OwnerClassName
                : ClassSkillBarAndCooldownSystem.ProtagonistClassDisplayName;
            bool female = PartyLeaderSwitchRules.ResolveUnitIsFemale(hero, session.Journey != null && session.Journey.HeroIsFemale);
            GameLanguage hudLang = ResolveHudLanguage();
            bool langChanged = hudLang != _cachedHudLang;
            if (langChanged)
                _cachedHudLang = hudLang;
            bool identityDirty = langChanged;

            if (hero != null)
            {
                // Troca de herói (ou 1ª leitura): sem animação nas barras + pulso luminoso de posse no cartão!
                bool heroChanged = !ReferenceEquals(_barsHeroRef, hero);
                bool levelChanged = heroChanged || hero.Level != _cachedLastBarLevel;
                bool maxHpChanged = heroChanged || hero.MaxHp != _cachedMaxHp;
                bool maxMpChanged = heroChanged || hero.MaxMp != _cachedMaxMp;
                bool hpChanged = maxHpChanged || hero.CurrentHp != _cachedHp;
                bool mpChanged = maxMpChanged || hero.CurrentMp != _cachedMp;

                if (heroChanged || !string.Equals(_cachedHeroName, hero.Name, StringComparison.Ordinal))
                {
                    _cachedHeroName = hero.Name;
                    if (_headerText != null && !string.Equals(_headerText.text, hero.Name, StringComparison.Ordinal))
                    {
                        _headerText.text = hero.Name;
                        identityDirty = true;
                    }
                }
                if (levelChanged || langChanged)
                {
                    _cachedLastBarLevel = hero.Level;
                    if (_levelBadgeText != null)
                    {
                        string lvText = LocalizationCatalog.TranslateText("Nv. " + hero.Level.ToString());
                        if (!string.Equals(_levelBadgeText.text, lvText, StringComparison.Ordinal))
                        {
                            _levelBadgeText.text = lvText;
                            identityDirty = true;
                        }
                    }
                    if (_dockLevelText != null)
                    {
                        string dockLv = hero.Level.ToString();
                        if (!string.Equals(_dockLevelText.text, dockLv, StringComparison.Ordinal))
                            _dockLevelText.text = dockLv;
                    }
                }
                if (heroChanged || langChanged || female != _cachedHeroFemale || !string.Equals(_cachedClassName, className, StringComparison.Ordinal))
                {
                    _cachedClassName = className;
                    _cachedHeroFemale = female;
                    if (_classBadgeText != null)
                    {
                        string clsText = LocalizationCatalog.TranslateText(ClassSkillBarAndCooldownSystem.ClassBadgeText(className, female));
                        if (!string.Equals(_classBadgeText.text, clsText, StringComparison.Ordinal))
                        {
                            _classBadgeText.text = clsText;
                            identityDirty = true;
                        }
                    }
                }

                float hpPct = hero.MaxHp > 0 ? Mathf.Clamp01((float)hero.CurrentHp / hero.MaxHp) : 0f;
                float mpPct = hero.MaxMp > 0 ? Mathf.Clamp01((float)hero.CurrentMp / hero.MaxMp) : 0f;
                int expReq = Math.Max(1, ExperienceSystem.XpForNextLevel(hero.Level));

                if (heroChanged)
                {
                    bool wasSwap = _barsHeroRef != null;
                    _barsHeroRef = hero;
                    _hpBar.Snap(hpPct);
                    _mpBar.Snap(mpPct);
                    _hpFx.Snap(hpPct);
                    _mpFx.Snap(mpPct);
                    if (wasSwap) _leaderSwitchPulseTimer = 0.55f;
                    identityDirty = true;
                }
                else
                {
                    _hpBar.SetTarget(hpPct);
                    _mpBar.SetTarget(mpPct);
                }
                if (_leaderSwitchPulseTimer > 0f)
                {
                    _leaderSwitchPulseTimer = Mathf.Max(0f, _leaderSwitchPulseTimer - _frameDt);
                    float pulse = Mathf.Sin((_leaderSwitchPulseTimer / 0.55f) * Mathf.PI);
                    Color pulseTint = Color.Lerp(Color.white, new Color(0.88f, 0.98f, 1.0f, 1f), pulse * 0.70f);
                    if (_anuChassisImage != null)
                        _anuChassisImage.color = pulseTint;
                    else if (_cardAura != null)
                        _cardAura.color = Color.Lerp(Color.white, new Color(0.55f, 0.96f, 1f, 1f), pulse * 0.85f);
                }
                if (hpChanged)
                {
                    _cachedHp = hero.CurrentHp;
                    _cachedMaxHp = hero.MaxHp;
                    string hpLabel = $"{hero.CurrentHp:N0} / {hero.MaxHp:N0}";
                    if (_hpView != null && _hpView.ValueText != null && !string.Equals(_hpView.ValueText.text, hpLabel, StringComparison.Ordinal))
                        _hpView.ValueText.text = hpLabel;
                    if (_hpValueText != null && !string.Equals(_hpValueText.text, hpLabel, StringComparison.Ordinal))
                        _hpValueText.text = hpLabel;
                }
                if (mpChanged)
                {
                    _cachedMp = hero.CurrentMp;
                    _cachedMaxMp = hero.MaxMp;
                    string mpLabel = $"{hero.CurrentMp:N0} / {hero.MaxMp:N0}";
                    if (_mpView != null && _mpView.ValueText != null && !string.Equals(_mpView.ValueText.text, mpLabel, StringComparison.Ordinal))
                        _mpView.ValueText.text = mpLabel;
                    if (_mpValueText != null && !string.Equals(_mpValueText.text, mpLabel, StringComparison.Ordinal))
                        _mpValueText.text = mpLabel;
                }
                if (_dockCombatPowerText != null)
                {
                    _cachedCpTimer -= _frameDt;
                    int atk = hero.EffectiveAtk;
                    int mag = hero.EffectiveMag;
                    int def = hero.EffectiveDef;
                    int spd = hero.EffectiveSpeed;
                    bool statsChanged = heroChanged || levelChanged || maxHpChanged || maxMpChanged || langChanged
                        || atk != _cachedCpAtk || mag != _cachedCpMag || def != _cachedCpDef || spd != _cachedCpSpd;
                    if (statsChanged || _frameDt <= 0f || _cachedCpTimer <= 0f)
                    {
                        _cachedCpAtk = atk;
                        _cachedCpMag = mag;
                        _cachedCpDef = def;
                        _cachedCpSpd = spd;
                        _cachedCpTimer = 0.25f;
                        int cp = CombatPowerCalculator.Compute(hero);
                        if (cp != _cachedCp || langChanged || heroChanged)
                        {
                            _cachedCp = cp;
                            string cpTxt = "✦ " + CombatPowerCalculator.Format(cp, !LocalizationCatalog.IsEnglishActive);
                            if (!string.Equals(_dockCombatPowerText.text, cpTxt, StringComparison.Ordinal))
                                _dockCombatPowerText.text = cpTxt;
                        }
                    }
                }
                bool expStateChanged = heroChanged || levelChanged || hero.Experience != _cachedExpCurrent || expReq != _cachedExpReq
                    || hero.ConsolidatedLevel != _cachedConsolidatedLevel || hero.ConsolidatedExperience != _cachedConsolidatedExp;
                if (expStateChanged || _frameDt <= 0f)
                {
                    var expSeg = SessionUnconsolidatedXpRules.ComputeBarSegments(hero);
                    if (heroChanged || levelChanged || hero.Experience != _cachedExpCurrent || expReq != _cachedExpReq
                        || hero.ConsolidatedLevel != _cachedConsolidatedLevel || hero.ConsolidatedExperience != _cachedConsolidatedExp
                        || expSeg.UnconsolidatedXp != _cachedExpUnconsolidated)
                    {
                        _cachedExpCurrent = hero.Experience;
                        _cachedExpReq = expReq;
                        _cachedExpUnconsolidated = expSeg.UnconsolidatedXp;
                        _cachedConsolidatedLevel = hero.ConsolidatedLevel;
                        _cachedConsolidatedExp = hero.ConsolidatedExperience;
                        _expBarView?.SetExperience(hero.Level, hero.Experience, expReq, snap: heroChanged,
                            consolidatedFill01: expSeg.ConsolidatedFill01, unconsolidatedXp: expSeg.UnconsolidatedXp);
                    }
                }

                // Atualiza barras de Fome & Sede apenas do herói principal (pausado/estável dentro da Nave-Mãe; pulsa vermelho quando crítico fora dela)
                SurvivalNeedsSystem.EnsureInitialized(hero);
                bool pausedInShip = session.IsInsideMotherShip;
                bool hungryWarn = hero.IsHungryWarning;
                bool thirstyWarn = hero.IsThirstyWarning;
                bool hasShield = hero.HasHydrationShield;
                int hungerPct = Mathf.RoundToInt(hero.Hunger);
                int thirstPct = Mathf.RoundToInt(hero.Thirst);
                bool shipChanged = pausedInShip != _cachedPausedInShip;
                float pulseCrit = (!pausedInShip && (hungryWarn || thirstyWarn))
                    ? (0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 7.5f))
                    : 0f;

                if (_hungerFill != null)
                {
                    float hunger01 = hero.Hunger01;
                    if (Mathf.Abs(_hungerFill.fillAmount - hunger01) > 0.0005f)
                        _hungerFill.fillAmount = hunger01;
                    if (heroChanged || shipChanged || hungryWarn != _cachedHungryWarn || (!pausedInShip && hungryWarn))
                    {
                        Color baseH = pausedInShip ? new Color(0.68f, 0.58f, 0.34f, 0.92f) : new Color(0.96f, 0.62f, 0.14f, 1f);
                        Color critH = new Color(0.98f, 0.22f, 0.20f, 1f);
                        _hungerFill.color = !pausedInShip && hungryWarn ? Color.Lerp(baseH, critH, 0.45f + 0.55f * pulseCrit) : baseH;
                    }
                }
                if (_hungerText != null && (heroChanged || hungerPct != _cachedHungerPct || shipChanged || hungryWarn != _cachedHungryWarn))
                {
                    string ht = $"FOME {hungerPct}%";
                    if (!string.Equals(_hungerText.text, ht, StringComparison.Ordinal))
                        _hungerText.text = ht;
                    _hungerText.color = pausedInShip
                        ? new Color(0.90f, 0.97f, 0.92f)
                        : (hungryWarn ? new Color(1f, 0.80f, 0.76f) : new Color(1f, 0.96f, 0.86f));
                }
                if (_thirstFill != null)
                {
                    float thirst01 = hero.Thirst01;
                    if (Mathf.Abs(_thirstFill.fillAmount - thirst01) > 0.0005f)
                        _thirstFill.fillAmount = thirst01;
                    if (heroChanged || shipChanged || thirstyWarn != _cachedThirstyWarn || hasShield != _cachedThirstShield || (!pausedInShip && thirstyWarn))
                    {
                        Color baseT = pausedInShip
                            ? new Color(0.32f, 0.68f, 0.76f, 0.92f)
                            : (hasShield
                                ? new Color(0.24f, 0.96f, 1.00f, 1f)
                                : new Color(0.18f, 0.82f, 0.98f, 1f));
                        Color critT = new Color(0.98f, 0.22f, 0.24f, 1f);
                        _thirstFill.color = !pausedInShip && thirstyWarn ? Color.Lerp(baseT, critT, 0.45f + 0.55f * pulseCrit) : baseT;
                    }
                }
                if (_thirstText != null && (heroChanged || thirstPct != _cachedThirstPct || shipChanged || thirstyWarn != _cachedThirstyWarn || hasShield != _cachedThirstShield))
                {
                    string shieldMark = hasShield && !thirstyWarn ? " ✦" : "";
                    string tt = $"SEDE {thirstPct}%{shieldMark}";
                    if (!string.Equals(_thirstText.text, tt, StringComparison.Ordinal))
                        _thirstText.text = tt;
                    _thirstText.color = pausedInShip
                        ? new Color(0.88f, 0.97f, 0.98f)
                        : (thirstyWarn
                            ? new Color(1f, 0.80f, 0.80f)
                            : (hasShield ? new Color(0.84f, 1f, 1f) : new Color(0.88f, 0.98f, 1f)));
                }
                _cachedHungerPct = hungerPct;
                _cachedThirstPct = thirstPct;
                _cachedThirstShield = hasShield;
                _cachedHungryWarn = hungryWarn;
                _cachedThirstyWarn = thirstyWarn;
                _cachedPausedInShip = pausedInShip;
            }

            // Relógio do Sol Central Cósmico ao lado do nome do herói
            if (_cosmicClockText != null && session.Clock != null)
            {
                int clkDay = session.Clock.TotalDaysElapsed;
                int clkHour = session.Clock.Hour;
                int clkMin = session.Clock.Minute;
                if (!_cachedClockReady || langChanged || clkDay != _cachedClockDay || clkHour != _cachedClockHour || clkMin != _cachedClockMinute)
                {
                    _cachedClockReady = true;
                    _cachedClockDay = clkDay;
                    _cachedClockHour = clkHour;
                    _cachedClockMinute = clkMin;
                    string clockTxt = session.Clock.FormatCosmicDateAndTimeCompact();
                    if (!string.Equals(_cosmicClockText.text, clockTxt, StringComparison.Ordinal))
                    {
                        _cosmicClockText.text = clockTxt;
                        identityDirty = true;
                    }
                    _lastCosmicClockTooltip = $"{session.Clock.FormatCosmicFullSummary()} · Rotação do Anão em {session.Clock.HoursUntilNext24hRotation}h";
                }
            }

            if (_resChips.Count >= 3 && session.Inventory != null)
            {
                int met = session.ResourceMine != null ? session.ResourceMine.Metals : 0;
                int min = session.ResourceMine != null ? session.ResourceMine.Minerals : 0;
                if (SetChipValue(_resChips[0], session.Inventory.Gold)) identityDirty = true;
                if (SetChipValue(_resChips[1], met)) identityDirty = true;
                if (SetChipValue(_resChips[2], min)) identityDirty = true;
            }

            if (_portraitFrame != null)
            {
                session.BindActiveHeroPortrait();
                string portraitKey = PartyPortraitResolver.ResolveKey(hero, session.HeroPortraitId, female, session.Avatar, 0);
                if (!string.Equals(_lastTopPortraitKey, portraitKey, StringComparison.Ordinal))
                {
                    _lastTopPortraitKey = portraitKey;
                    Texture2D portraitTex = CharacterPortraitView.LoadPreferred(portraitKey)
                        ?? (PartyLeaderSwitchRules.IsProtagonistUnit(hero)
                            ? CharacterPortraitView.LoadPreferredPlayer(portraitKey, female)
                            : null)
                        ?? CharacterPortraitView.LoadPreferred("hero");
                    CharacterPortraitView.SetUguiPhoto(_portraitFrame, portraitTex);
                }
            }

            if (identityDirty)
                FitIdentityCard();
            _statusTray?.Refresh(hero);

            if (!_showSkillSlots) return;
            if (hero != null && _crystalHints != null)
            {
                _crystalHints.Bind(session, null);
                _crystalHints.TickVitals(hero.CurrentHp, hero.MaxHp, hero.CurrentMp, hero.MaxMp);
            }
            bool cheap = HudUiKit.CheapMotion;
            for (int i = 0; i < _slots.Count; i++)
            {
                var ui = _slots[i];
                var d = i < slotsData.Count ? slotsData[i] : null;
                ui.Data = d;
                string sid = d != null && d.HasSkill ? (d.SkillId ?? "") : "";
                if (sid != ui.LastSkillId)
                {
                    ui.LastSkillId = sid;
                    ui.HasDisplayState = false;
                    ui.Cd.Reset(); // troca de classe/skill não pisca "pronto"
                }
                if (d == null || !d.HasSkill)
                    ui.Cd.Reset();
                else
                {
                    float cdDenom = d.ActiveCooldownDisplayTotalSeconds > 0.01f ? d.ActiveCooldownDisplayTotalSeconds : d.CooldownTotalSeconds;
                    ui.Cd.Update(d.CooldownRemainingSeconds, cdDenom, _frameDt, cheap, d.IsUnlocked);
                }
                ApplyReadyFlash(ui);

                if (d == null || !d.HasSkill)
                {
                    // Slot livre: sem texto de placeholder; só um "+" discreto (acende ao passar o mouse).
                    if (ui.Icon.texture != null) ui.Icon.texture = null;
                    ui.Icon.color = new Color(1f, 1f, 1f, 0f);
                    if (ui.Label.text.Length != 0) ui.Label.text = "";
                    if (ui.CostText.text.Length != 0) ui.CostText.text = "";
                    if (ui.CastText != null && ui.CastText.text.Length != 0) ui.CastText.text = "";
                    ui.CdFill.fillAmount = 0f;
                    if (ui.CdText.text.Length != 0) ui.CdText.text = "";
                    if (ui.EmptyGlyph != null) ui.EmptyGlyph.color = new Color(0.42f, 0.90f, 1.00f, 0.72f + 0.28f * ui.HoverT);
                    if (ui.LockIcon != null) ui.LockIcon.enabled = false;
                    ui.HasDisplayState = false;
                    continue;
                }
                if (ui.EmptyGlyph != null) ui.EmptyGlyph.color = new Color(0.62f, 0.84f, 1f, 0f);

                if (!ui.HasDisplayState || ui.LastLang != hudLang)
                {
                    ui.Icon.texture = CombatSkillIconResolver.Resolve(d.IconKey, d.OwnerClassId);
                    string resolvedShortLabel = ResolveHotbarShortLabel(d, hudLang);
                    Font shortFont = ResolveFontForHudText(hudLang, resolvedShortLabel, _font);
                    if (shortFont != null && ui.Label.font != shortFont)
                        ui.Label.font = shortFont;
                    if (!string.Equals(ui.Label.text, resolvedShortLabel, StringComparison.Ordinal))
                        ui.Label.text = resolvedShortLabel;
                }
                if (ui.LockIcon != null)
                    ui.LockIcon.enabled = false;

                int effMpCost = hero != null && d.MpCost > 0
                    ? AetherChroniclesCatalog.ComputePassiveEffectiveMpCost(hero, d.MpCost)
                    : d.MpCost;
                bool lowMp = hero != null && effMpCost > 0 && hero.CurrentMp < effMpCost;
                int cdBucket = d.IsOnCooldown ? ComputeCooldownDisplayBucket(d.CooldownRemainingSeconds) : 0;
                bool slotTextDirty = !ui.HasDisplayState
                    || ui.LastLang != hudLang
                    || ui.LastUnlocked != d.IsUnlocked
                    || ui.LastOnCooldown != d.IsOnCooldown
                    || ui.LastRequiredLevel != d.RequiredLevel
                    || ui.LastEffMpCost != effMpCost
                    || !Mathf.Approximately(ui.LastTpCost, d.TpCost)
                    || !Mathf.Approximately(ui.LastCastSeconds, d.HasCastTime ? d.CastTimeSeconds : 0f)
                    || ui.LastCdBucket != cdBucket;

                if (!d.IsUnlocked)
                {
                    // Skill sem direito de uso (não deveria entrar na barra): cadeado desenhado + nível, nunca glifo de fonte nem "JP".
                    ui.Icon.color = new Color(0.35f, 0.38f, 0.44f, 0.65f);
                    ui.CdFill.fillAmount = 1f;
                    if (slotTextDirty)
                    {
                        string lockTxt = string.Format(LocalizationCatalog.Get("hotbar.slot.lock", hudLang), d.RequiredLevel);
                        if (!string.Equals(ui.CdText.text, lockTxt, StringComparison.Ordinal)) ui.CdText.text = lockTxt;
                        if (ui.CostText.text.Length != 0) ui.CostText.text = "";
                        if (ui.CastText != null && ui.CastText.text.Length != 0) ui.CastText.text = "";
                    }
                    if (ui.LockIcon != null)
                    {
                        ui.LockIcon.enabled = true;
                        ui.LockIcon.sprite = HudUiKit.LockSprite;
                    }
                }
                else if (d.IsOnCooldown)
                {
                    ui.Icon.color = new Color(0.50f, 0.52f, 0.60f, 0.90f);
                    ui.CdFill.fillAmount = ui.Cd.Fill; // véu radial: some no sentido horário a partir do topo
                    if (slotTextDirty)
                    {
                        string cdTxt = FormatCooldownRemainingInvariant(d.CooldownRemainingSeconds);
                        if (!string.Equals(ui.CdText.text, cdTxt, StringComparison.Ordinal)) ui.CdText.text = cdTxt;
                        string costTxt = d.TpCost > 0
                            ? (d.TpCost / 1000f).ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) + "k"
                            : (effMpCost > 0 ? $"{effMpCost}m" : "");
                        if (!string.Equals(ui.CostText.text, costTxt, StringComparison.Ordinal)) ui.CostText.text = costTxt;
                        if (ui.CastText != null)
                        {
                            string castTxt = d.HasCastTime ? (d.CastTimeSeconds.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) + "s") : "";
                            if (!string.Equals(ui.CastText.text, castTxt, StringComparison.Ordinal)) ui.CastText.text = castTxt;
                        }
                    }
                    ui.CostText.color = lowMp ? new Color(1f, 0.42f, 0.42f) : new Color(0.45f, 0.88f, 1f);
                }
                else
                {
                    ui.Icon.color = lowMp ? new Color(0.46f, 0.52f, 0.68f, 0.82f) : Color.white;
                    ui.CdFill.fillAmount = 0f;
                    if (slotTextDirty)
                    {
                        if (ui.CdText.text.Length != 0) ui.CdText.text = "";
                        string costTxt = d.TpCost > 0
                            ? (d.TpCost / 1000f).ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) + "k"
                            : (effMpCost > 0 ? $"{effMpCost}m" : "");
                        if (!string.Equals(ui.CostText.text, costTxt, StringComparison.Ordinal)) ui.CostText.text = costTxt;
                        if (ui.CastText != null)
                        {
                            string castTxt = d.HasCastTime ? (d.CastTimeSeconds.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) + "s") : "";
                            if (!string.Equals(ui.CastText.text, castTxt, StringComparison.Ordinal)) ui.CastText.text = castTxt;
                        }
                    }
                    ui.CostText.color = lowMp ? new Color(1f, 0.36f, 0.38f) : new Color(0.45f, 0.88f, 1f);
                }

                ui.HasDisplayState = true;
                ui.LastLang = hudLang;
                ui.LastUnlocked = d.IsUnlocked;
                ui.LastOnCooldown = d.IsOnCooldown;
                ui.LastLowMp = lowMp;
                ui.LastRequiredLevel = d.RequiredLevel;
                ui.LastEffMpCost = effMpCost;
                ui.LastTpCost = d.TpCost;
                ui.LastCastSeconds = d.HasCastTime ? d.CastTimeSeconds : 0f;
                ui.LastCdBucket = cdBucket;
            }
        }

        private static int ComputeCooldownDisplayBucket(float remainingSeconds)
        {
            if (remainingSeconds <= 0f) return 0;
            if (remainingSeconds >= 60f) return 2000 + (int)Math.Ceiling(remainingSeconds);
            if (remainingSeconds >= 10f) return 1000 + (int)Math.Ceiling(remainingSeconds);
            return 1 + (int)Math.Round(remainingSeconds * 10f, MidpointRounding.AwayFromZero);
        }

        private static string FormatCooldownRemainingInvariant(float remainingSeconds)
        {
            if (remainingSeconds <= 0f) return "";
            if (remainingSeconds >= 60f)
            {
                int total = (int)Math.Ceiling(remainingSeconds);
                return $"{total / 60}m{total % 60:00}s";
            }
            return remainingSeconds >= 10f
                ? $"{(int)Math.Ceiling(remainingSeconds)}s"
                : remainingSeconds.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + "s";
        }

        /// <summary>
        /// Feedback AAA nativo na HUD para as 3 habilidades temporais:
        /// - Lâmina de Cronos: feixe especular diagonal rápido (180ms) cruzando o slot.
        /// - Desaceleração/Estase: pulso azul-safira nos cantos/borda do slot (340ms).
        /// - Aceleração: moldura dourada radiante (haste_8_hud_frame) piscando por 280ms nos OUTROS slots (sinalizando -4s recarga).
        /// </summary>
        public static void TriggerTemporalSlotFeedback(string skillId)
        {
            if (ActiveInstance != null && !string.IsNullOrEmpty(skillId))
                ActiveInstance.TriggerTemporalSlotFeedbackInternal(skillId);
        }

        /// <summary>
        /// Feedback AAA nativo na HUD para habilidades da árvore Vanguarda:
        /// - Cataclismo Sísmico (van_seismic_cataclysm): flash quadrado magma-ouro-violeta (~280ms)
        ///   usando seismic_a8_hud_frame sobre o slot da habilidade na barra de ação.
        /// </summary>
        public static void TriggerVanguardSlotFeedback(string skillId)
        {
            if (ActiveInstance != null && !string.IsNullOrEmpty(skillId))
                ActiveInstance.TriggerVanguardSlotFeedbackInternal(skillId);
        }

        private static string ResolveVanguardHudFrameResource(string skillId)
        {
            if (string.Equals(skillId, "van_seismic_cataclysm", StringComparison.OrdinalIgnoreCase)) return "VFX/VanguardSkills/seismic_a8_hud_frame";
            if (string.Equals(skillId, "van_break_weapon", StringComparison.OrdinalIgnoreCase))      return "VFX/VanguardSkills/wbreak_a8";
            if (string.Equals(skillId, "van_break_armor", StringComparison.OrdinalIgnoreCase))       return "VFX/VanguardSkills/cuirass_a8";
            if (string.Equals(skillId, "van_kinetic_brake", StringComparison.OrdinalIgnoreCase))     return "VFX/VanguardSkills/kbrake_a8";
            if (string.Equals(skillId, "van_aegis_fortress", StringComparison.OrdinalIgnoreCase))    return "VFX/VanguardSkills/aegis_a8";
            if (string.Equals(skillId, "van_ether_drain", StringComparison.OrdinalIgnoreCase))       return "VFX/VanguardSkills/interf_a8";
            return null;
        }

        private void TriggerVanguardSlotFeedbackInternal(string skillId)
        {
            if (!_showSkillSlots || _slots.Count == 0) return;

            string resPath = ResolveVanguardHudFrameResource(skillId);
            if (string.IsNullOrEmpty(resPath)) return;

            if (!_vanguardHudFrameCache.TryGetValue(skillId, out var frameTex) || frameTex == null)
            {
                frameTex = Resources.Load<Texture2D>(resPath);
                _vanguardHudFrameCache[skillId] = frameTex;
            }

            for (int i = 0; i < _slots.Count; i++)
            {
                var ui = _slots[i];
                if (ui == null || ui.Data == null || !ui.Data.HasSkill) continue;
                if (!string.Equals(ui.Data.SkillId, skillId, StringComparison.OrdinalIgnoreCase)) continue;

                ui.TemporalFxMode = 10;
                ui.TemporalFxTimer = 0f;
                ui.TemporalFxDuration = 0.28f;
                if (ui.TemporalFrame != null && frameTex != null)
                {
                    ui.TemporalFrame.texture = frameTex;
                    ui.TemporalFrame.rectTransform.localRotation = Quaternion.identity;
                }
            }
        }

        /// <summary>
        /// Resolve o recurso PNG em Resources/ para a moldura de HUD de cada habilidade do Caminho do Vazio (vaz_*).
        /// </summary>
        public static string ResolveVoidHudFrameResource(string skillId)
        {
            if (string.IsNullOrEmpty(skillId)) return null;
            if (string.Equals(skillId, ClonePathCatalog.VazToqueEntropia, StringComparison.OrdinalIgnoreCase))     return "VFX/VoidPathSkills/entropy_8_hud_frame";
            if (string.Equals(skillId, ClonePathCatalog.VazNevoaVenenosa, StringComparison.OrdinalIgnoreCase))     return "VFX/VoidPathSkills/plague_8_hud_frame";
            if (string.Equals(skillId, ClonePathCatalog.VazInvocarEspectro, StringComparison.OrdinalIgnoreCase))   return "VFX/VoidPathSkills/specter_a8_hud_frame";
            if (string.Equals(skillId, ClonePathCatalog.VazMaldicaoAbissal, StringComparison.OrdinalIgnoreCase))   return "VFX/VoidPathSkills/curse_a8_hud_frame";
            if (string.Equals(skillId, ClonePathCatalog.VazChuvaMeteoros, StringComparison.OrdinalIgnoreCase))     return "VFX/VoidPathSkills/meteor_a8_hud_frame";
            if (string.Equals(skillId, ClonePathCatalog.VazBuracoNegro, StringComparison.OrdinalIgnoreCase))       return "VFX/VoidPathSkills/singularity_a8_hud_frame";
            if (string.Equals(skillId, ClonePathCatalog.VazColapsoApocalipse, StringComparison.OrdinalIgnoreCase)) return "VFX/VoidPathSkills/eclipse_a8_hud_ult_flash";
            return null;
        }

        /// <summary>
        /// Feedback AAA nativo na HUD para as 7 habilidades do Caminho do Vazio (vaz_*):
        /// - Normais (modo 11): flash violeta-esmeralda/magenta suave (0.30s, escala 1.20 -> 1.02).
        /// - Ultimate Eclipse [7] (modo 12): clarão dourado-violeta (0.48s, escala 0.84 -> 1.32 -> 1.06).
        /// </summary>
        public static void TriggerVoidPathSlotFeedback(string skillId)
        {
            if (ActiveInstance != null && !string.IsNullOrEmpty(skillId))
                ActiveInstance.TriggerVoidPathSlotFeedbackInternal(skillId);
        }

        private void TriggerVoidPathSlotFeedbackInternal(string skillId)
        {
            if (!_showSkillSlots || _slots.Count == 0) return;

            string resPath = ResolveVoidHudFrameResource(skillId);
            if (string.IsNullOrEmpty(resPath)) return;

            bool isUlt = string.Equals(skillId, ClonePathCatalog.VazColapsoApocalipse, StringComparison.OrdinalIgnoreCase);
            bool isEmeraldTint = string.Equals(skillId, ClonePathCatalog.VazToqueEntropia, StringComparison.OrdinalIgnoreCase)
                || string.Equals(skillId, ClonePathCatalog.VazNevoaVenenosa, StringComparison.OrdinalIgnoreCase)
                || string.Equals(skillId, ClonePathCatalog.VazInvocarEspectro, StringComparison.OrdinalIgnoreCase);

            if (!_voidHudFrameCache.TryGetValue(skillId, out var frameTex) || frameTex == null)
            {
                frameTex = Resources.Load<Texture2D>(resPath);
                _voidHudFrameCache[skillId] = frameTex;
            }

            Color tint = isUlt
                ? new Color(1.0f, 0.88f, 0.96f, 1f)
                : (isEmeraldTint ? new Color(0.84f, 1.0f, 0.92f, 1f) : new Color(0.95f, 0.82f, 1.0f, 1f));

            for (int i = 0; i < _slots.Count; i++)
            {
                var ui = _slots[i];
                if (ui == null || ui.Data == null || !ui.Data.HasSkill) continue;
                if (!string.Equals(ui.Data.SkillId, skillId, StringComparison.OrdinalIgnoreCase)) continue;

                ui.TemporalFxMode = isUlt ? 12 : 11;
                ui.TemporalFxTimer = 0f;
                ui.TemporalFxDuration = isUlt ? 0.48f : 0.30f;
                ui.TemporalFxTint = tint;
                if (ui.TemporalFrame != null && frameTex != null)
                {
                    ui.TemporalFrame.texture = frameTex;
                    ui.TemporalFrame.rectTransform.localRotation = Quaternion.identity;
                }
            }
        }

        private void TriggerTemporalSlotFeedbackInternal(string skillId)
        {
            if (!_showSkillSlots || _slots.Count == 0) return;

            bool isCronos   = string.Equals(skillId, ClonePathCatalog.EteLaminaCronos, StringComparison.OrdinalIgnoreCase);
            bool isEstase   = string.Equals(skillId, ClonePathCatalog.EteCampoEstase, StringComparison.OrdinalIgnoreCase);
            bool isHaste    = string.Equals(skillId, ClonePathCatalog.EtePulsoAceleracao, StringComparison.OrdinalIgnoreCase);
            bool isFold      = string.Equals(skillId, ClonePathCatalog.EteDobraRealidade, StringComparison.OrdinalIgnoreCase);
            bool isFracture  = string.Equals(skillId, ClonePathCatalog.EteFraturaEspaco, StringComparison.OrdinalIgnoreCase);
            bool isReversion = string.Equals(skillId, ClonePathCatalog.EteReversaoQuantica, StringComparison.OrdinalIgnoreCase);
            bool isCollapse  = string.Equals(skillId, ClonePathCatalog.EteJuizoEternidade, StringComparison.OrdinalIgnoreCase)
                            || string.Equals(skillId, "ora_temporal_collapse", StringComparison.OrdinalIgnoreCase);
            if (!isCronos && !isEstase && !isHaste && !isFold && !isFracture && !isReversion && !isCollapse) return;

            if (isHaste && _hasteHudFrameTex == null)
                _hasteHudFrameTex = Resources.Load<Texture2D>("VFX/TemporalSkills/haste_8_hud_frame");
            if (isFold && _foldHudFrameTex == null)
                _foldHudFrameTex = Resources.Load<Texture2D>("VFX/TemporalSkills/fold_a8_hud_frame");
            if (isFracture && _fractureHudFrameTex == null)
                _fractureHudFrameTex = Resources.Load<Texture2D>("VFX/TemporalSkills/fracture_a8_hud_frame");
            if (isReversion && _reversionHudFrameTex == null)
                _reversionHudFrameTex = Resources.Load<Texture2D>("VFX/TemporalSkills/reversion_a8_hud_frame");
            if (isCollapse && _collapseHudUltFlashTex == null)
                _collapseHudUltFlashTex = Resources.Load<Texture2D>("VFX/TemporalSkills/collapse_a8_hud_ult_flash");

            for (int i = 0; i < _slots.Count; i++)
            {
                var ui = _slots[i];
                if (ui == null || ui.Data == null || !ui.Data.HasSkill) continue;
                bool match = string.Equals(ui.Data.SkillId, skillId, StringComparison.OrdinalIgnoreCase);

                if (isCronos && match)
                {
                    ui.TemporalFxMode = 1;
                    ui.TemporalFxTimer = 0f;
                    ui.TemporalFxDuration = 0.22f;
                }
                else if (isEstase && match)
                {
                    ui.TemporalFxMode = 2;
                    ui.TemporalFxTimer = 0f;
                    ui.TemporalFxDuration = 0.34f;
                }
                else if (isFold && match)
                {
                    // Moldura quadrada ametista-ouro (fold_a8_hud_frame) piscando ~280ms sobre o slot da Dobra da Realidade
                    ui.TemporalFxMode = 5;
                    ui.TemporalFxTimer = 0f;
                    ui.TemporalFxDuration = 0.28f;
                    if (ui.TemporalFrame != null && _foldHudFrameTex != null)
                        ui.TemporalFrame.texture = _foldHudFrameTex;
                }
                else if (isFracture && match)
                {
                    // Moldura quadrada prismática (fracture_a8_hud_frame) piscando ~280ms sobre o slot da Fratura Espaço-Temporal
                    ui.TemporalFxMode = 6;
                    ui.TemporalFxTimer = 0f;
                    ui.TemporalFxDuration = 0.28f;
                    if (ui.TemporalFrame != null && _fractureHudFrameTex != null)
                        ui.TemporalFrame.texture = _fractureHudFrameTex;
                }
                else if (isReversion && match)
                {
                    // Moldura quadrada jade-cerúleo-ouro (reversion_a8_hud_frame) piscando ~280ms sobre o slot da Reversão Quântica
                    ui.TemporalFxMode = 7;
                    ui.TemporalFxTimer = 0f;
                    ui.TemporalFxDuration = 0.28f;
                    if (ui.TemporalFrame != null && _reversionHudFrameTex != null)
                        ui.TemporalFrame.texture = _reversionHudFrameTex;
                }
                else if (isCollapse && match)
                {
                    // Flash supremo de asas duplas douradas (collapse_a8_hud_ult_flash) incendiando o botão Ultimate [7]
                    ui.TemporalFxMode = 8;
                    ui.TemporalFxTimer = 0f;
                    ui.TemporalFxDuration = 0.44f;
                    if (ui.TemporalFrame != null && _collapseHudUltFlashTex != null)
                    {
                        ui.TemporalFrame.texture = _collapseHudUltFlashTex;
                        ui.TemporalFrame.rectTransform.localRotation = Quaternion.identity;
                    }
                }
                else if (isHaste)
                {
                    if (match)
                    {
                        ui.TemporalFxMode = 4;
                        ui.TemporalFxTimer = 0f;
                        ui.TemporalFxDuration = 0.28f;
                    }
                    else
                    {
                        // Moldura quadrada dourada (haste_8_hud_frame) pisca sobre TODOS os outros slots (destaque em recarga!)
                        ui.TemporalFxMode = 3;
                        ui.TemporalFxTimer = 0f;
                        ui.TemporalFxDuration = 0.28f;
                        if (ui.TemporalFrame != null && _hasteHudFrameTex != null)
                            ui.TemporalFrame.texture = _hasteHudFrameTex;
                    }
                }
            }
        }

        private void UpdateTemporalSlotFeedbacks(float dt)
        {
            if (!_showSkillSlots || _slots.Count == 0) return;
            for (int i = 0; i < _slots.Count; i++)
            {
                var ui = _slots[i];
                if (ui == null || ui.TemporalFxMode == 0) continue;

                ui.TemporalFxTimer += dt;
                float u = ui.TemporalFxDuration > 0.001f ? Mathf.Clamp01(ui.TemporalFxTimer / ui.TemporalFxDuration) : 1f;
                if (u >= 1f)
                {
                    ui.TemporalFxMode = 0;
                    if (ui.TemporalGleam != null) ui.TemporalGleam.color = new Color(1f, 1f, 1f, 0f);
                    if (ui.TemporalFrame != null)
                    {
                        ui.TemporalFrame.color = new Color(1f, 1f, 1f, 0f);
                        ui.TemporalFrame.rectTransform.localRotation = Quaternion.identity;
                        ui.TemporalFrame.rectTransform.localScale = Vector3.one;
                    }
                    continue;
                }

                if (ui.TemporalFxMode == 1 && ui.TemporalGleam != null)
                {
                    // Feixe especular diagonal (180ms) cruzando o ícone da Lâmina de Cronos
                    float sweep = Mathf.Clamp01(ui.TemporalFxTimer / 0.18f);
                    var rt = ui.TemporalGleam.rectTransform;
                    rt.localRotation = Quaternion.Euler(0f, 0f, -45f);
                    rt.sizeDelta = new Vector2(14f, 88f);
                    rt.anchoredPosition = Vector2.Lerp(new Vector2(-38f, -38f), new Vector2(38f, 38f), sweep);
                    float a = Mathf.Sin(sweep * Mathf.PI) * 0.92f;
                    ui.TemporalGleam.color = new Color(0.85f, 0.98f, 1.0f, a);
                }
                else if (ui.TemporalFxMode == 2 && ui.TemporalGleam != null)
                {
                    // Pulso azul-safira de trava mecânica no slot da Estase
                    var rt = ui.TemporalGleam.rectTransform;
                    rt.localRotation = Quaternion.identity;
                    rt.anchoredPosition = Vector2.zero;
                    rt.sizeDelta = new Vector2(62f, 62f);
                    float pulse = Mathf.Sin(u * Mathf.PI);
                    ui.TemporalGleam.color = new Color(0.28f, 0.78f, 1.0f, pulse * 0.58f);
                }
                else if (ui.TemporalFxMode == 3 && ui.TemporalFrame != null)
                {
                    // Sprite (8) haste_8_hud_frame piscando sobre os outros slots da barra (avanço de recarga!)
                    float boost = (ui.Data != null && ui.Data.IsOnCooldown) ? 1.0f : 0.72f;
                    float env = u < 0.22f ? (u / 0.22f) : (1f - (u - 0.22f) / 0.78f);
                    ui.TemporalFrame.color = new Color(1.0f, 0.96f, 0.78f, env * boost);
                    float sc = Mathf.Lerp(1.16f, 1.02f, u);
                    ui.TemporalFrame.rectTransform.localScale = new Vector3(sc, sc, 1f);
                }
                else if (ui.TemporalFxMode == 4 && ui.TemporalGleam != null)
                {
                    // Clarão solar-ouro no próprio slot de Aceleração
                    var rt = ui.TemporalGleam.rectTransform;
                    rt.localRotation = Quaternion.identity;
                    rt.anchoredPosition = Vector2.zero;
                    rt.sizeDelta = new Vector2(62f, 62f);
                    float env = Mathf.Sin(u * Mathf.PI);
                    ui.TemporalGleam.color = new Color(1.0f, 0.92f, 0.55f, env * 0.62f);
                }
                else if (ui.TemporalFxMode == 5 && ui.TemporalFrame != null)
                {
                    // Sprite (8) fold_a8_hud_frame ametista-ouro piscando ~280ms no slot da Dobra da Realidade
                    float env = u < 0.22f ? (u / 0.22f) : (1f - (u - 0.22f) / 0.78f);
                    ui.TemporalFrame.color = new Color(1.0f, 0.94f, 1.0f, env);
                    float sc = Mathf.Lerp(1.18f, 1.02f, u);
                    ui.TemporalFrame.rectTransform.localScale = new Vector3(sc, sc, 1f);
                }
                else if (ui.TemporalFxMode == 6 && ui.TemporalFrame != null)
                {
                    // Sprite (8) fracture_a8_hud_frame prismático piscando ~280ms no slot da Fratura Espaço-Temporal
                    float env = u < 0.22f ? (u / 0.22f) : (1f - (u - 0.22f) / 0.78f);
                    ui.TemporalFrame.color = new Color(0.96f, 1.0f, 1.0f, env);
                    float sc = Mathf.Lerp(1.18f, 1.02f, u);
                    ui.TemporalFrame.rectTransform.localScale = new Vector3(sc, sc, 1f);
                }
                else if (ui.TemporalFxMode == 7 && ui.TemporalFrame != null)
                {
                    // Sprite (8) reversion_a8_hud_frame jade-cerúleo-ouro piscando ~280ms no slot da Reversão Quântica
                    float env = u < 0.22f ? (u / 0.22f) : (1f - (u - 0.22f) / 0.78f);
                    ui.TemporalFrame.color = new Color(0.94f, 1.0f, 0.96f, env);
                    float sc = Mathf.Lerp(1.18f, 1.02f, u);
                    ui.TemporalFrame.rectTransform.localScale = new Vector3(sc, sc, 1f);
                }
                else if (ui.TemporalFxMode == 8 && ui.TemporalFrame != null)
                {
                    // Sprite (8) collapse_a8_hud_ult_flash: asas duplas douradas incendiando o botão Ultimate [7]
                    float env = u < 0.18f ? (u / 0.18f) : (u < 0.55f ? 1.0f : (1f - (u - 0.55f) / 0.45f));
                    ui.TemporalFrame.color = new Color(1.0f, 0.95f, 0.76f, env);
                    float sc = u < 0.22f ? Mathf.Lerp(0.86f, 1.28f, u / 0.22f) : Mathf.Lerp(1.28f, 1.08f, (u - 0.22f) / 0.78f);
                    ui.TemporalFrame.rectTransform.localRotation = Quaternion.identity;
                    ui.TemporalFrame.rectTransform.localScale = new Vector3(sc, sc, 1f);
                }
                else if (ui.TemporalFxMode == 9 && ui.TemporalFrame != null)
                {
                    // Sprite (6) collapse_ui6_cd_rewind_arc: varredura anti-horária de -30% CD simultânea em todos os slots
                    float env = u < 0.22f ? (u / 0.22f) : (1f - (u - 0.22f) / 0.78f);
                    float boost = (ui.Data != null && ui.Data.IsOnCooldown) ? 1.0f : 0.76f;
                    float sc = Mathf.Lerp(0.78f, 1.22f, u);
                    float rotZ = Mathf.Lerp(0f, 260f, u); // sentido anti-horário na tela!
                    ui.TemporalFrame.color = new Color(0.95f, 1.0f, 0.88f, env * boost);
                    ui.TemporalFrame.rectTransform.localRotation = Quaternion.Euler(0f, 0f, rotZ);
                    ui.TemporalFrame.rectTransform.localScale = new Vector3(sc, sc, 1f);
                }
                else if (ui.TemporalFxMode == 10 && ui.TemporalFrame != null)
                {
                    // Sprite (8) seismic_a8_hud_frame: flash quadrado magma-ouro-violeta (~280ms) no slot do Cataclismo Sísmico
                    float env = u < 0.20f ? (u / 0.20f) : (1f - (u - 0.20f) / 0.80f);
                    ui.TemporalFrame.color = new Color(1.0f, 0.92f, 0.84f, env);
                    float sc = Mathf.Lerp(1.20f, 1.02f, u);
                    ui.TemporalFrame.rectTransform.localRotation = Quaternion.identity;
                    ui.TemporalFrame.rectTransform.localScale = new Vector3(sc, sc, 1f);
                }
                else if (ui.TemporalFxMode == 11 && ui.TemporalFrame != null)
                {
                    // Moldura Void normal (0.30s): escala 1.20 -> 1.02 com tint violeta-esmeralda/magenta suave
                    float env = u < 0.20f ? (u / 0.20f) : (1f - (u - 0.20f) / 0.80f);
                    Color t = ui.TemporalFxTint;
                    ui.TemporalFrame.color = new Color(t.r, t.g, t.b, env);
                    float sc = Mathf.Lerp(1.20f, 1.02f, u);
                    ui.TemporalFrame.rectTransform.localRotation = Quaternion.identity;
                    ui.TemporalFrame.rectTransform.localScale = new Vector3(sc, sc, 1f);
                }
                else if (ui.TemporalFxMode == 12 && ui.TemporalFrame != null)
                {
                    // Ultimate Eclipse [7] (0.48s): escala 0.84 -> 1.32 -> 1.06 com tint dourado-violeta
                    float env = u < 0.16f ? (u / 0.16f) : (u < 0.56f ? 1.0f : (1f - (u - 0.56f) / 0.44f));
                    float sc = u < 0.24f ? Mathf.Lerp(0.84f, 1.32f, u / 0.24f) : Mathf.Lerp(1.32f, 1.06f, (u - 0.24f) / 0.76f);
                    ui.TemporalFrame.color = new Color(1.0f, 0.88f, 0.96f, env);
                    ui.TemporalFrame.rectTransform.localRotation = Quaternion.identity;
                    ui.TemporalFrame.rectTransform.localScale = new Vector3(sc, sc, 1f);
                }
                else if (ui.TemporalFxMode == 13 && ui.TemporalFrame != null)
                {
                    // Varredura gravitacional anti-horária (eclipse_ui6_gravity_pulse, 0.54s) nos demais slots
                    float env = u < 0.22f ? (u / 0.22f) : (1f - (u - 0.22f) / 0.78f);
                    float boost = (ui.Data != null && ui.Data.IsOnCooldown) ? 1.0f : 0.76f;
                    float sc = Mathf.Lerp(0.78f, 1.24f, u);
                    float rotZ = Mathf.Lerp(0f, 280f, u);
                    ui.TemporalFrame.color = new Color(0.86f, 0.74f, 1.0f, env * boost);
                    ui.TemporalFrame.rectTransform.localRotation = Quaternion.Euler(0f, 0f, rotZ);
                    ui.TemporalFrame.rectTransform.localScale = new Vector3(sc, sc, 1f);
                }
            }
        }

        // =========================================================================
        // KIT SCREEN-SPACE UI/UX — ULTIMATE: COLAPSO ETERNO DA REALIDADE
        // =========================================================================

        /// <summary>Ato I: fecha os arcos periféricos safira-ouro nas bordas da tela, dispara o Cut-In Anunnaki (450ms) e exibe o Metrônomo de 5 Ondas.</summary>
        public static void TriggerEternalCollapseHudSequence(float stopDuration = 3.5f)
        {
            if (ActiveInstance != null)
                ActiveInstance.StartEternalCollapseHudSequence(stopDuration);
        }

        /// <summary>Ato II: acende o diamante prismático da onda (0..4 => 1/5..5/5) no metrônomo acima da barra de skills.</summary>
        public static void NotifyEternalCollapseWave(int waveIndex)
        {
            if (ActiveInstance != null)
                ActiveInstance.LightEternalCollapseWavePip(waveIndex);
        }

        /// <summary>Ato IV: recolhe os arcos laterais, varre collapse_ui6_cd_rewind_arc (-30% CD) em todos os slots da hotbar e ativa o emblema Haste (5s).</summary>
        public static void TriggerEternalCollapseClosingSweep(float hasteDuration = 5.0f)
        {
            if (ActiveInstance != null)
                ActiveInstance.RunEternalCollapseClosingSweep(hasteDuration);
        }

        private void EnsureEternalCollapseOverlay()
        {
            if (_collapseOverlayRoot != null) return;
            Transform root = _canvas != null ? _canvas.transform : transform;

            if (_collapseLeftBracketTex == null) _collapseLeftBracketTex = Resources.Load<Texture2D>("VFX/TemporalSkills/collapse_ui1_left_bracket");
            if (_collapseRightBracketTex == null) _collapseRightBracketTex = Resources.Load<Texture2D>("VFX/TemporalSkills/collapse_ui2_right_bracket");
            if (_collapseMetronomeBarTex == null) _collapseMetronomeBarTex = Resources.Load<Texture2D>("VFX/TemporalSkills/collapse_ui3_metronome_bar");
            if (_collapseWaveDiamondTex == null) _collapseWaveDiamondTex = Resources.Load<Texture2D>("VFX/TemporalSkills/collapse_ui4_wave_diamond");
            if (_collapseCutinBannerTex == null) _collapseCutinBannerTex = Resources.Load<Texture2D>("VFX/TemporalSkills/collapse_ui5_cutin_banner");
            if (_collapseCdRewindArcTex == null) _collapseCdRewindArcTex = Resources.Load<Texture2D>("VFX/TemporalSkills/collapse_ui6_cd_rewind_arc");
            if (_collapseHasteEmblemTex == null) _collapseHasteEmblemTex = Resources.Load<Texture2D>("VFX/TemporalSkills/collapse_ui8_haste_emblem");

            _collapseOverlayRoot = new GameObject("EternalCollapseScreenSpaceHud", typeof(RectTransform));
            _collapseOverlayRoot.transform.SetParent(root, false);
            var rootRt = (RectTransform)_collapseOverlayRoot.transform;
            rootRt.anchorMin = Vector2.zero;
            rootRt.anchorMax = Vector2.one;
            rootRt.offsetMin = Vector2.zero;
            rootRt.offsetMax = Vector2.zero;

            // Véu sutil de vácuo temporal (contraste negativo sem obstruir combate)
            var veilGo = new GameObject("TimeStopVeil", typeof(RectTransform), typeof(Image));
            veilGo.transform.SetParent(_collapseOverlayRoot.transform, false);
            var veilRt = (RectTransform)veilGo.transform;
            veilRt.anchorMin = Vector2.zero; veilRt.anchorMax = Vector2.one;
            veilRt.offsetMin = Vector2.zero; veilRt.offsetMax = Vector2.zero;
            _collapseStopVeil = veilGo.GetComponent<Image>();
            _collapseStopVeil.color = new Color(0.05f, 0.08f, 0.16f, 0f);
            _collapseStopVeil.raycastTarget = false;

            // Arco periférico esquerdo (collapse_ui1_left_bracket)
            var leftGo = new GameObject("LeftBracket", typeof(RectTransform), typeof(RawImage));
            leftGo.transform.SetParent(_collapseOverlayRoot.transform, false);
            var leftRt = (RectTransform)leftGo.transform;
            leftRt.anchorMin = new Vector2(0f, 0.08f);
            leftRt.anchorMax = new Vector2(0f, 0.92f);
            leftRt.pivot = new Vector2(0f, 0.5f);
            leftRt.anchoredPosition = new Vector2(-80f, 0f);
            leftRt.sizeDelta = new Vector2(180f, 0f);
            _collapseLeftBracket = leftGo.GetComponent<RawImage>();
            _collapseLeftBracket.texture = _collapseLeftBracketTex;
            _collapseLeftBracket.color = new Color(1f, 1f, 1f, 0f);
            _collapseLeftBracket.raycastTarget = false;

            // Arco periférico direito (collapse_ui2_right_bracket)
            var rightGo = new GameObject("RightBracket", typeof(RectTransform), typeof(RawImage));
            rightGo.transform.SetParent(_collapseOverlayRoot.transform, false);
            var rightRt = (RectTransform)rightGo.transform;
            rightRt.anchorMin = new Vector2(1f, 0.08f);
            rightRt.anchorMax = new Vector2(1f, 0.92f);
            rightRt.pivot = new Vector2(1f, 0.5f);
            rightRt.anchoredPosition = new Vector2(80f, 0f);
            rightRt.sizeDelta = new Vector2(180f, 0f);
            _collapseRightBracket = rightGo.GetComponent<RawImage>();
            _collapseRightBracket.texture = _collapseRightBracketTex;
            _collapseRightBracket.color = new Color(1f, 1f, 1f, 0f);
            _collapseRightBracket.raycastTarget = false;

            // Banner Cut-In Anunnaki no topo-centro (450ms, nunca tampa o centro da arena)
            var bannerGo = new GameObject("CutinBanner", typeof(RectTransform), typeof(RawImage));
            bannerGo.transform.SetParent(_collapseOverlayRoot.transform, false);
            var bannerRt = (RectTransform)bannerGo.transform;
            bannerRt.anchorMin = new Vector2(0.5f, 1f);
            bannerRt.anchorMax = new Vector2(0.5f, 1f);
            bannerRt.pivot = new Vector2(0.5f, 1f);
            bannerRt.anchoredPosition = new Vector2(0f, -26f);
            bannerRt.sizeDelta = new Vector2(460f, 152f);
            _collapseCutinBanner = bannerGo.GetComponent<RawImage>();
            _collapseCutinBanner.texture = _collapseCutinBannerTex;
            _collapseCutinBanner.color = new Color(1f, 1f, 1f, 0f);
            _collapseCutinBanner.raycastTarget = false;

            _collapseCutinTitle = CreateLabel(bannerGo.transform, "CutinTitle",
                LocalizationCatalog.IsEnglishActive ? "ETERNAL REALITY COLLAPSE" : "COLAPSO ETERNO DA REALIDADE",
                15, FontStyle.Bold, new Color(1.0f, 0.91f, 0.62f, 0f),
                TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, new Vector2(44f, 22f), new Vector2(-44f, -22f));
            if (PartyUiKit.TitleFont != null) _collapseCutinTitle.font = PartyUiKit.TitleFont;

            // Metrônomo horizontal de 5 Ondas acima da barra de skills (collapse_ui3_metronome_bar)
            var metroGo = new GameObject("WaveMetronomeBar", typeof(RectTransform), typeof(RawImage));
            metroGo.transform.SetParent(_collapseOverlayRoot.transform, false);
            var metroRt = (RectTransform)metroGo.transform;
            metroRt.anchorMin = new Vector2(0.5f, 0f);
            metroRt.anchorMax = new Vector2(0.5f, 0f);
            metroRt.pivot = new Vector2(0.5f, 0.5f);
            metroRt.anchoredPosition = new Vector2(0f, 198f);
            metroRt.sizeDelta = new Vector2(316f, 118f);
            _collapseMetronomeBar = metroGo.GetComponent<RawImage>();
            _collapseMetronomeBar.texture = _collapseMetronomeBarTex;
            _collapseMetronomeBar.color = new Color(1f, 1f, 1f, 0f);
            _collapseMetronomeBar.raycastTarget = false;

            // 5 diamantes prismáticos encaixados nas 5 cavidades em losango do metrônomo
            const float pipSpacing = 41.5f;
            for (int i = 0; i < 5; i++)
            {
                var pipGo = new GameObject($"WavePip_{i + 1}", typeof(RectTransform), typeof(RawImage));
                pipGo.transform.SetParent(metroGo.transform, false);
                var pipRt = (RectTransform)pipGo.transform;
                pipRt.anchorMin = new Vector2(0.5f, 0.5f);
                pipRt.anchorMax = new Vector2(0.5f, 0.5f);
                pipRt.pivot = new Vector2(0.5f, 0.5f);
                pipRt.anchoredPosition = new Vector2((i - 2) * pipSpacing, -2f);
                pipRt.sizeDelta = new Vector2(34f, 34f);
                var raw = pipGo.GetComponent<RawImage>();
                raw.texture = _collapseWaveDiamondTex;
                raw.color = new Color(1f, 0.96f, 0.80f, 0f);
                raw.raycastTarget = false;
                _collapseWavePips[i] = raw;
            }

            // Emblema alado Haste 5s (collapse_ui8_haste_emblem) acoplado ao lado direito da barra de skills
            var hasteGo = new GameObject("HasteEmblemBadge", typeof(RectTransform), typeof(RawImage));
            hasteGo.transform.SetParent(_collapseOverlayRoot.transform, false);
            var hasteRt = (RectTransform)hasteGo.transform;
            hasteRt.anchorMin = new Vector2(0.5f, 0f);
            hasteRt.anchorMax = new Vector2(0.5f, 0f);
            hasteRt.pivot = new Vector2(0.5f, 0.5f);
            hasteRt.anchoredPosition = new Vector2(210f, 198f);
            hasteRt.sizeDelta = new Vector2(68f, 68f);
            _collapseHasteEmblem = hasteGo.GetComponent<RawImage>();
            _collapseHasteEmblem.texture = _collapseHasteEmblemTex;
            _collapseHasteEmblem.color = new Color(1f, 1f, 1f, 0f);
            _collapseHasteEmblem.raycastTarget = false;

            _collapseHasteText = CreateLabel(hasteGo.transform, "HasteTimerLabel", "HASTE 5.0s",
                11, FontStyle.Bold, new Color(0.72f, 1.0f, 0.84f, 0f),
                TextAnchor.MiddleCenter, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(-18f, -18f), new Vector2(18f, 0f));
        }

        private void StartEternalCollapseHudSequence(float stopDuration)
        {
            EnsureEternalCollapseOverlay();
            _collapseStopActive = true;
            _collapseStopElapsed = 0f;
            _collapseStopDuration = Mathf.Max(1.5f, stopDuration);
            _collapseCutinTimer = 0f;
            SyncUltimateOverlayPositions();
            for (int i = 0; i < 5; i++)
            {
                _collapseWavePipLit[i] = false;
                _collapseWavePipTimers[i] = 0f;
                if (_collapseWavePips[i] != null)
                {
                    _collapseWavePips[i].color = new Color(1f, 0.96f, 0.80f, 0f);
                    _collapseWavePips[i].rectTransform.localScale = new Vector3(0.65f, 0.65f, 1f);
                }
            }
        }

        private void LightEternalCollapseWavePip(int waveIndex)
        {
            if (waveIndex < 0 || waveIndex >= 5) return;
            EnsureEternalCollapseOverlay();
            _collapseWavePipLit[waveIndex] = true;
            _collapseWavePipTimers[waveIndex] = 0f;
        }

        private void RunEternalCollapseClosingSweep(float hasteDuration)
        {
            EnsureEternalCollapseOverlay();
            // Acelera saída dos arcos laterais e dispara varredura anti-horária (-30% CD) em TODOS os outros slots!
            _collapseHasteDuration = Mathf.Max(1f, hasteDuration);
            _collapseHasteRemaining = _collapseHasteDuration;

            if (_collapseCdRewindArcTex == null)
                _collapseCdRewindArcTex = Resources.Load<Texture2D>("VFX/TemporalSkills/collapse_ui6_cd_rewind_arc");

            if (_showSkillSlots && _slots.Count > 0)
            {
                for (int i = 0; i < _slots.Count; i++)
                {
                    var ui = _slots[i];
                    if (ui == null || ui.Data == null || !ui.Data.HasSkill) continue;
                    bool isUlt = string.Equals(ui.Data.SkillId, ClonePathCatalog.EteJuizoEternidade, StringComparison.OrdinalIgnoreCase);
                    if (isUlt) continue;

                    ui.TemporalFxMode = 9;
                    ui.TemporalFxTimer = 0f;
                    ui.TemporalFxDuration = 0.52f;
                    if (ui.TemporalFrame != null && _collapseCdRewindArcTex != null)
                        ui.TemporalFrame.texture = _collapseCdRewindArcTex;
                }
            }
        }

        private void UpdateEternalCollapseHudOverlay(float dt)
        {
            if (_collapseOverlayRoot == null || MenuOpenState.IsAnyFullMenuOpen) return;
            SyncUltimateOverlayPositions();

            // 1. Arcos periféricos + Véu de Stop + Metrônomo de 5 Ondas (3.5s + 0.35s fade-out)
            if (_collapseStopActive)
            {
                _collapseStopElapsed += dt;
                float totalOut = _collapseStopDuration + 0.35f;
                if (_collapseStopElapsed >= totalOut)
                {
                    _collapseStopActive = false;
                    if (_collapseStopVeil != null) _collapseStopVeil.color = new Color(0.05f, 0.08f, 0.16f, 0f);
                    if (_collapseLeftBracket != null) _collapseLeftBracket.color = new Color(1f, 1f, 1f, 0f);
                    if (_collapseRightBracket != null) _collapseRightBracket.color = new Color(1f, 1f, 1f, 0f);
                    if (_collapseMetronomeBar != null) _collapseMetronomeBar.color = new Color(1f, 1f, 1f, 0f);
                    for (int i = 0; i < 5; i++)
                        if (_collapseWavePips[i] != null) _collapseWavePips[i].color = new Color(1f, 1f, 1f, 0f);
                }
                else
                {
                    float inK = Mathf.Clamp01(_collapseStopElapsed / 0.28f);
                    float easeIn = 1f - (1f - inK) * (1f - inK);
                    float outK = _collapseStopElapsed > _collapseStopDuration
                        ? Mathf.Clamp01((_collapseStopElapsed - _collapseStopDuration) / 0.35f)
                        : 0f;
                    float vis = easeIn * (1f - outK);

                    if (_collapseStopVeil != null)
                        _collapseStopVeil.color = new Color(0.04f, 0.08f, 0.18f, vis * 0.16f);

                    float slideOffset = Mathf.Lerp(78f, 0f, easeIn) + outK * 78f;
                    if (_collapseLeftBracket != null)
                    {
                        _collapseLeftBracket.rectTransform.anchoredPosition = new Vector2(-slideOffset, 0f);
                        _collapseLeftBracket.color = new Color(1f, 1f, 1f, vis * 0.92f);
                    }
                    if (_collapseRightBracket != null)
                    {
                        _collapseRightBracket.rectTransform.anchoredPosition = new Vector2(slideOffset, 0f);
                        _collapseRightBracket.color = new Color(1f, 1f, 1f, vis * 0.92f);
                    }
                    if (_collapseMetronomeBar != null)
                    {
                        _collapseMetronomeBar.color = new Color(1f, 1f, 1f, vis * 0.96f);
                        float mSc = Mathf.Lerp(0.90f, 1.0f, easeIn);
                        _collapseMetronomeBar.rectTransform.localScale = new Vector3(mSc, mSc, 1f);
                    }

                    // Atualiza os 5 diamantes prismáticos do metrônomo
                    for (int i = 0; i < 5; i++)
                    {
                        var pip = _collapseWavePips[i];
                        if (pip == null) continue;
                        if (_collapseWavePipLit[i])
                        {
                            _collapseWavePipTimers[i] += dt;
                            float pu = Mathf.Clamp01(_collapseWavePipTimers[i] / 0.24f);
                            // Micro-pulso elástico ao acender cada onda (1/5 -> 5/5)
                            float sc = pu < 0.45f
                                ? Mathf.Lerp(0.65f, 1.26f, pu / 0.45f)
                                : Mathf.Lerp(1.26f, 1.04f, (pu - 0.45f) / 0.55f);
                            pip.rectTransform.localScale = new Vector3(sc, sc, 1f);
                            pip.color = new Color(1.0f, 0.96f, 0.80f, vis);
                        }
                        else
                        {
                            pip.rectTransform.localScale = new Vector3(0.62f, 0.62f, 1f);
                            pip.color = new Color(0.65f, 0.78f, 0.96f, vis * 0.14f);
                        }
                    }
                }
            }

            // 2. Cut-In Anunnaki no topo-centro (~450ms de leitura limpa, total 0.68s)
            if (_collapseCutinTimer >= 0f && _collapseCutinBanner != null)
            {
                _collapseCutinTimer += dt;
                const float cutTotal = 0.68f;
                if (_collapseCutinTimer >= cutTotal)
                {
                    _collapseCutinTimer = -1f;
                    _collapseCutinBanner.color = new Color(1f, 1f, 1f, 0f);
                    if (_collapseCutinTitle != null) _collapseCutinTitle.color = new Color(1f, 0.91f, 0.62f, 0f);
                }
                else
                {
                    float a;
                    float sc;
                    if (_collapseCutinTimer < 0.11f)
                    {
                        float k = _collapseCutinTimer / 0.11f;
                        a = k;
                        sc = Mathf.Lerp(1.16f, 1.0f, k * k);
                    }
                    else if (_collapseCutinTimer < 0.54f)
                    {
                        a = 1f;
                        sc = 1.0f;
                    }
                    else
                    {
                        float k = (_collapseCutinTimer - 0.54f) / 0.14f;
                        a = 1f - k;
                        sc = Mathf.Lerp(1.0f, 0.94f, k);
                    }
                    _collapseCutinBanner.rectTransform.localScale = new Vector3(sc, sc, 1f);
                    _collapseCutinBanner.color = new Color(1f, 1f, 1f, a * 0.96f);
                    if (_collapseCutinTitle != null)
                        _collapseCutinTitle.color = new Color(1.0f, 0.92f, 0.64f, a);
                }
            }

            // 3. Emblema alado Haste 5.0s (collapse_ui8_haste_emblem)
            if (_collapseHasteRemaining > 0f && _collapseHasteEmblem != null)
            {
                _collapseHasteRemaining -= dt;
                if (_collapseHasteRemaining <= 0f)
                {
                    _collapseHasteRemaining = 0f;
                    _collapseHasteEmblem.color = new Color(1f, 1f, 1f, 0f);
                    if (_collapseHasteText != null) _collapseHasteText.color = new Color(0.72f, 1f, 0.84f, 0f);
                }
                else
                {
                    float elapsedH = _collapseHasteDuration - _collapseHasteRemaining;
                    float inA = Mathf.Clamp01(elapsedH / 0.18f);
                    float outA = _collapseHasteRemaining < 0.45f ? (_collapseHasteRemaining / 0.45f) : 1f;
                    float blink = _collapseHasteRemaining < 0.8f ? (0.68f + 0.32f * Mathf.Abs(Mathf.Sin(_collapseHasteRemaining * 16f))) : 1f;
                    float a = inA * outA * blink;
                    float bob = Mathf.Sin(elapsedH * 4.5f) * 3.0f;
                    _collapseHasteEmblem.rectTransform.anchoredPosition = new Vector2(210f, 198f + bob);
                    _collapseHasteEmblem.color = new Color(1f, 1f, 1f, a * 0.96f);
                    if (_collapseHasteText != null)
                    {
                        _collapseHasteText.text = $"HASTE {_collapseHasteRemaining:0.0}s";
                        _collapseHasteText.color = new Color(0.74f, 1.0f, 0.86f, a);
                    }
                }
            }
        }

        // =========================================================================
        // KIT SCREEN-SPACE UI/UX — ULTIMATE: ECLIPSE DO BURACO NEGRO SUPREMO
        // =========================================================================

        /// <summary>Ato I: fecha os arcos periféricos abissais nas bordas, dispara o Cut-In do Eclipse e exibe a barra de 5 Meteoros.</summary>
        public static void TriggerVoidEclipseHudSequence(float eclipseDuration = 5.0f)
        {
            if (ActiveInstance != null)
                ActiveInstance.StartVoidEclipseHudSequence(eclipseDuration);
        }

        /// <summary>Ato II: acende o orbe do meteoro (0..4 => 1/5..5/5) na barra acima da hotbar.</summary>
        public static void NotifyVoidEclipseMeteor(int meteorIndex)
        {
            if (ActiveInstance != null)
                ActiveInstance.LightVoidEclipseMeteorPip(meteorIndex);
        }

        /// <summary>Ato IV: varre eclipse_ui6_gravity_pulse (anti-horário) nos demais slots e prepara o emblema de Espectros ativos.</summary>
        public static void TriggerVoidEclipseClosingSweep(float specterDuration = 12.0f)
        {
            if (ActiveInstance != null)
                ActiveInstance.RunVoidEclipseClosingSweep(specterDuration);
        }

        /// <summary>Atualiza o medalhão ao vivo de Espectros do Vazio ativos (1 = specter_b3_hud_badge, 2+ = eclipse_ui8_specter_emblem).</summary>
        public static void NotifyVoidSpecterActive(int activeCount, float maxRemainingSeconds)
        {
            if (ActiveInstance != null)
                ActiveInstance.UpdateVoidSpecterState(activeCount, maxRemainingSeconds);
        }

        private void EnsureVoidEclipseOverlay()
        {
            if (_voidEclipseOverlayRoot != null) return;
            Transform root = _canvas != null ? _canvas.transform : transform;

            if (_voidEclipseLeftBracketTex == null) _voidEclipseLeftBracketTex = Resources.Load<Texture2D>("VFX/VoidPathSkills/eclipse_ui1_left_bracket");
            if (_voidEclipseRightBracketTex == null) _voidEclipseRightBracketTex = Resources.Load<Texture2D>("VFX/VoidPathSkills/eclipse_ui2_right_bracket");
            if (_voidEclipseMeteorBarTex == null) _voidEclipseMeteorBarTex = Resources.Load<Texture2D>("VFX/VoidPathSkills/eclipse_ui3_meteor_bar");
            if (_voidEclipseMeteorOrbTex == null) _voidEclipseMeteorOrbTex = Resources.Load<Texture2D>("VFX/VoidPathSkills/eclipse_ui4_meteor_orb");
            if (_voidEclipseCutinBannerTex == null) _voidEclipseCutinBannerTex = Resources.Load<Texture2D>("VFX/VoidPathSkills/eclipse_ui5_cutin_banner");
            if (_voidEclipseGravityPulseTex == null) _voidEclipseGravityPulseTex = Resources.Load<Texture2D>("VFX/VoidPathSkills/eclipse_ui6_gravity_pulse");
            if (_voidSpecterBadgeTex == null) _voidSpecterBadgeTex = Resources.Load<Texture2D>("VFX/VoidPathSkills/specter_b3_hud_badge");
            if (_voidSpecterEmblemTex == null) _voidSpecterEmblemTex = Resources.Load<Texture2D>("VFX/VoidPathSkills/eclipse_ui8_specter_emblem");

            _voidEclipseOverlayRoot = new GameObject("VoidEclipseScreenSpaceHud", typeof(RectTransform));
            _voidEclipseOverlayRoot.transform.SetParent(root, false);
            var rootRt = (RectTransform)_voidEclipseOverlayRoot.transform;
            rootRt.anchorMin = Vector2.zero;
            rootRt.anchorMax = Vector2.one;
            rootRt.offsetMin = Vector2.zero;
            rootRt.offsetMax = Vector2.zero;

            // Véu roxo-abissal bem sutil (alpha <= 0.16, zero raycast)
            var veilGo = new GameObject("TimeStopVeil", typeof(RectTransform), typeof(Image));
            veilGo.transform.SetParent(_voidEclipseOverlayRoot.transform, false);
            var veilRt = (RectTransform)veilGo.transform;
            veilRt.anchorMin = Vector2.zero; veilRt.anchorMax = Vector2.one;
            veilRt.offsetMin = Vector2.zero; veilRt.offsetMax = Vector2.zero;
            _voidEclipseStopVeil = veilGo.GetComponent<Image>();
            _voidEclipseStopVeil.color = new Color(0.10f, 0.03f, 0.18f, 0f);
            _voidEclipseStopVeil.raycastTarget = false;

            // Arco periférico esquerdo (eclipse_ui1_left_bracket)
            var leftGo = new GameObject("LeftBracket", typeof(RectTransform), typeof(RawImage));
            leftGo.transform.SetParent(_voidEclipseOverlayRoot.transform, false);
            var leftRt = (RectTransform)leftGo.transform;
            leftRt.anchorMin = new Vector2(0f, 0.08f);
            leftRt.anchorMax = new Vector2(0f, 0.92f);
            leftRt.pivot = new Vector2(0f, 0.5f);
            leftRt.anchoredPosition = new Vector2(-80f, 0f);
            leftRt.sizeDelta = new Vector2(180f, 0f);
            _voidEclipseLeftBracket = leftGo.GetComponent<RawImage>();
            _voidEclipseLeftBracket.texture = _voidEclipseLeftBracketTex;
            _voidEclipseLeftBracket.color = new Color(1f, 1f, 1f, 0f);
            _voidEclipseLeftBracket.raycastTarget = false;

            // Arco periférico direito (eclipse_ui2_right_bracket)
            var rightGo = new GameObject("RightBracket", typeof(RectTransform), typeof(RawImage));
            rightGo.transform.SetParent(_voidEclipseOverlayRoot.transform, false);
            var rightRt = (RectTransform)rightGo.transform;
            rightRt.anchorMin = new Vector2(1f, 0.08f);
            rightRt.anchorMax = new Vector2(1f, 0.92f);
            rightRt.pivot = new Vector2(1f, 0.5f);
            rightRt.anchoredPosition = new Vector2(80f, 0f);
            rightRt.sizeDelta = new Vector2(180f, 0f);
            _voidEclipseRightBracket = rightGo.GetComponent<RawImage>();
            _voidEclipseRightBracket.texture = _voidEclipseRightBracketTex;
            _voidEclipseRightBracket.color = new Color(1f, 1f, 1f, 0f);
            _voidEclipseRightBracket.raycastTarget = false;

            // Banner Cut-In no topo-centro (eclipse_ui5_cutin_banner)
            var bannerGo = new GameObject("CutinBanner", typeof(RectTransform), typeof(RawImage));
            bannerGo.transform.SetParent(_voidEclipseOverlayRoot.transform, false);
            var bannerRt = (RectTransform)bannerGo.transform;
            bannerRt.anchorMin = new Vector2(0.5f, 1f);
            bannerRt.anchorMax = new Vector2(0.5f, 1f);
            bannerRt.pivot = new Vector2(0.5f, 1f);
            bannerRt.anchoredPosition = ResolveVoidCutinPosition();
            bannerRt.sizeDelta = new Vector2(460f, 152f);
            _voidEclipseCutinBanner = bannerGo.GetComponent<RawImage>();
            _voidEclipseCutinBanner.texture = _voidEclipseCutinBannerTex;
            _voidEclipseCutinBanner.color = new Color(1f, 1f, 1f, 0f);
            _voidEclipseCutinBanner.raycastTarget = false;

            _voidEclipseCutinTitle = CreateLabel(bannerGo.transform, "CutinTitle",
                LocalizationCatalog.IsEnglishActive ? "SUPREME BLACK HOLE ECLIPSE" : "ECLIPSE DO BURACO NEGRO SUPREMO",
                14, FontStyle.Bold, new Color(0.96f, 0.84f, 1.0f, 0f),
                TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, new Vector2(44f, 22f), new Vector2(-44f, -22f));
            if (PartyUiKit.TitleFont != null) _voidEclipseCutinTitle.font = PartyUiKit.TitleFont;

            // Barra horizontal de 5 Meteoros acima da barra de skills (eclipse_ui3_meteor_bar)
            var meteorBarGo = new GameObject("MeteorTrackerBar", typeof(RectTransform), typeof(RawImage));
            meteorBarGo.transform.SetParent(_voidEclipseOverlayRoot.transform, false);
            var meteorBarRt = (RectTransform)meteorBarGo.transform;
            meteorBarRt.anchorMin = new Vector2(0.5f, 0f);
            meteorBarRt.anchorMax = new Vector2(0.5f, 0f);
            meteorBarRt.pivot = new Vector2(0.5f, 0.5f);
            meteorBarRt.anchoredPosition = ResolveVoidMeteorBarPosition();
            meteorBarRt.sizeDelta = new Vector2(316f, 118f);
            _voidEclipseMeteorBar = meteorBarGo.GetComponent<RawImage>();
            _voidEclipseMeteorBar.texture = _voidEclipseMeteorBarTex;
            _voidEclipseMeteorBar.color = new Color(1f, 1f, 1f, 0f);
            _voidEclipseMeteorBar.raycastTarget = false;

            // 5 orbes encaixados nas 5 cavidades em losango (espaçamento idêntico ao metrônomo do Eterno)
            const float pipSpacing = 41.5f;
            for (int i = 0; i < 5; i++)
            {
                var pipGo = new GameObject($"MeteorOrb_{i + 1}", typeof(RectTransform), typeof(RawImage));
                pipGo.transform.SetParent(meteorBarGo.transform, false);
                var pipRt = (RectTransform)pipGo.transform;
                pipRt.anchorMin = new Vector2(0.5f, 0.5f);
                pipRt.anchorMax = new Vector2(0.5f, 0.5f);
                pipRt.pivot = new Vector2(0.5f, 0.5f);
                pipRt.anchoredPosition = new Vector2((i - 2) * pipSpacing, -2f);
                pipRt.sizeDelta = new Vector2(34f, 34f);
                var raw = pipGo.GetComponent<RawImage>();
                raw.texture = _voidEclipseMeteorOrbTex;
                raw.color = new Color(0.95f, 0.80f, 1.0f, 0f);
                raw.raycastTarget = false;
                _voidEclipseMeteorPips[i] = raw;
            }

            // Medalhão ao vivo de Espectro Ativo ao lado esquerdo da barra de skills (-210, 198)
            var specterGo = new GameObject("VoidSpecterEmblemBadge", typeof(RectTransform), typeof(RawImage));
            specterGo.transform.SetParent(_voidEclipseOverlayRoot.transform, false);
            var specterRt = (RectTransform)specterGo.transform;
            specterRt.anchorMin = new Vector2(0.5f, 0f);
            specterRt.anchorMax = new Vector2(0.5f, 0f);
            specterRt.pivot = new Vector2(0.5f, 0.5f);
            specterRt.anchoredPosition = new Vector2(-210f, 198f);
            specterRt.sizeDelta = new Vector2(68f, 68f);
            _voidSpecterBadge = specterGo.GetComponent<RawImage>();
            _voidSpecterBadge.texture = _voidSpecterBadgeTex;
            _voidSpecterBadge.color = new Color(1f, 1f, 1f, 0f);
            _voidSpecterBadge.raycastTarget = false;

            _voidSpecterText = CreateLabel(specterGo.transform, "SpecterTimerLabel", "",
                11, FontStyle.Bold, new Color(0.84f, 0.96f, 0.90f, 0f),
                TextAnchor.MiddleCenter, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(-34f, -18f), new Vector2(34f, 0f));
            _voidSpecterText.horizontalOverflow = HorizontalWrapMode.Overflow;
        }

        private Vector2 ResolveVoidCutinPosition()
        {
            // Evita sobreposição com o Cut-In do Colapso Eterno (topo-centro, 460x152 em y=-26, pico 1.16x).
            return _collapseCutinTimer >= 0f ? new Vector2(0f, -210f) : new Vector2(0f, -26f);
        }

        private Vector2 ResolveVoidMeteorBarPosition()
        {
            // Evita sobreposição com o Metrônomo do Colapso Eterno (base-centro, 316x118 em y=198).
            return _collapseStopActive ? new Vector2(0f, 330f) : new Vector2(0f, 198f);
        }

        private void SyncUltimateOverlayPositions()
        {
            if (_voidEclipseCutinBanner != null)
            {
                Vector2 target = ResolveVoidCutinPosition();
                if ((_voidEclipseCutinBanner.rectTransform.anchoredPosition - target).sqrMagnitude > 0.01f)
                    _voidEclipseCutinBanner.rectTransform.anchoredPosition = target;
            }
            if (_voidEclipseMeteorBar != null)
            {
                Vector2 target = ResolveVoidMeteorBarPosition();
                if ((_voidEclipseMeteorBar.rectTransform.anchoredPosition - target).sqrMagnitude > 0.01f)
                    _voidEclipseMeteorBar.rectTransform.anchoredPosition = target;
            }
        }

        private void StartVoidEclipseHudSequence(float eclipseDuration)
        {
            EnsureVoidEclipseOverlay();
            _voidEclipseActive = true;
            _voidEclipseElapsed = 0f;
            _voidEclipseDuration = Mathf.Max(1.5f, eclipseDuration);
            _voidEclipseCutinTimer = 0f;
            SyncUltimateOverlayPositions();
            if (_voidEclipseCutinTitle != null)
            {
                _voidEclipseCutinTitle.text = LocalizationCatalog.IsEnglishActive
                    ? "SUPREME BLACK HOLE ECLIPSE"
                    : "ECLIPSE DO BURACO NEGRO SUPREMO";
            }
            for (int i = 0; i < 5; i++)
            {
                _voidEclipseMeteorPipLit[i] = false;
                _voidEclipseMeteorPipTimers[i] = 0f;
                if (_voidEclipseMeteorPips[i] != null)
                {
                    _voidEclipseMeteorPips[i].color = new Color(0.95f, 0.80f, 1.0f, 0f);
                    _voidEclipseMeteorPips[i].rectTransform.localScale = new Vector3(0.65f, 0.65f, 1f);
                }
            }
        }

        private void LightVoidEclipseMeteorPip(int meteorIndex)
        {
            if (meteorIndex < 0 || meteorIndex >= 5) return;
            EnsureVoidEclipseOverlay();
            _voidEclipseMeteorPipLit[meteorIndex] = true;
            _voidEclipseMeteorPipTimers[meteorIndex] = 0f;
        }

        private void RunVoidEclipseClosingSweep(float specterDuration)
        {
            EnsureVoidEclipseOverlay();

            if (specterDuration > 0f && _voidSpecterActiveCount > 0)
            {
                if (_voidSpecterBadge != null)
                {
                    var tex = _voidSpecterActiveCount >= 2 ? _voidSpecterEmblemTex : _voidSpecterBadgeTex;
                    if (tex != null) _voidSpecterBadge.texture = tex;
                }
                SyncVoidSpecterBadgeText();
            }

            if (_voidEclipseGravityPulseTex == null)
                _voidEclipseGravityPulseTex = Resources.Load<Texture2D>("VFX/VoidPathSkills/eclipse_ui6_gravity_pulse");

            if (_showSkillSlots && _slots.Count > 0)
            {
                for (int i = 0; i < _slots.Count; i++)
                {
                    var ui = _slots[i];
                    if (ui == null || ui.Data == null || !ui.Data.HasSkill) continue;
                    bool isUlt = string.Equals(ui.Data.SkillId, ClonePathCatalog.VazColapsoApocalipse, StringComparison.OrdinalIgnoreCase);
                    if (isUlt) continue;

                    ui.TemporalFxMode = 13;
                    ui.TemporalFxTimer = 0f;
                    ui.TemporalFxDuration = 0.54f;
                    if (ui.TemporalFrame != null && _voidEclipseGravityPulseTex != null)
                        ui.TemporalFrame.texture = _voidEclipseGravityPulseTex;
                }
            }
        }

        private void UpdateVoidSpecterState(int activeCount, float maxRemainingSeconds)
        {
            if (activeCount <= 0 || maxRemainingSeconds <= 0f)
            {
                _voidSpecterActiveCount = 0;
                _voidSpecterRemaining = 0f;
                return;
            }

            EnsureVoidEclipseOverlay();
            _voidSpecterActiveCount = activeCount;
            _voidSpecterRemaining = maxRemainingSeconds;
            if (_voidSpecterBadge != null)
            {
                var tex = activeCount >= 2 ? _voidSpecterEmblemTex : _voidSpecterBadgeTex;
                if (tex != null) _voidSpecterBadge.texture = tex;
            }
            SyncVoidSpecterBadgeText();
        }

        private void UpdateVoidEclipseHudOverlay(float dt)
        {
            if (_voidEclipseOverlayRoot == null || MenuOpenState.IsAnyFullMenuOpen) return;
            SyncUltimateOverlayPositions();

            // 1. Arcos periféricos + Véu roxo-abissal + Barra de 5 Meteoros
            if (_voidEclipseActive)
            {
                _voidEclipseElapsed += dt;
                float totalOut = _voidEclipseDuration + 0.35f;
                if (_voidEclipseElapsed >= totalOut)
                {
                    _voidEclipseActive = false;
                    if (_voidEclipseStopVeil != null) _voidEclipseStopVeil.color = new Color(0.10f, 0.03f, 0.18f, 0f);
                    if (_voidEclipseLeftBracket != null) _voidEclipseLeftBracket.color = new Color(1f, 1f, 1f, 0f);
                    if (_voidEclipseRightBracket != null) _voidEclipseRightBracket.color = new Color(1f, 1f, 1f, 0f);
                    if (_voidEclipseMeteorBar != null) _voidEclipseMeteorBar.color = new Color(1f, 1f, 1f, 0f);
                    for (int i = 0; i < 5; i++)
                        if (_voidEclipseMeteorPips[i] != null) _voidEclipseMeteorPips[i].color = new Color(1f, 1f, 1f, 0f);
                }
                else
                {
                    float inK = Mathf.Clamp01(_voidEclipseElapsed / 0.28f);
                    float easeIn = 1f - (1f - inK) * (1f - inK);
                    float outK = _voidEclipseElapsed > _voidEclipseDuration
                        ? Mathf.Clamp01((_voidEclipseElapsed - _voidEclipseDuration) / 0.35f)
                        : 0f;
                    float vis = easeIn * (1f - outK);

                    if (_voidEclipseStopVeil != null)
                        _voidEclipseStopVeil.color = new Color(0.10f, 0.03f, 0.18f, vis * 0.15f);

                    float slideOffset = Mathf.Lerp(78f, 0f, easeIn) + outK * 78f;
                    if (_voidEclipseLeftBracket != null)
                    {
                        _voidEclipseLeftBracket.rectTransform.anchoredPosition = new Vector2(-slideOffset, 0f);
                        _voidEclipseLeftBracket.color = new Color(1f, 1f, 1f, vis * 0.92f);
                    }
                    if (_voidEclipseRightBracket != null)
                    {
                        _voidEclipseRightBracket.rectTransform.anchoredPosition = new Vector2(slideOffset, 0f);
                        _voidEclipseRightBracket.color = new Color(1f, 1f, 1f, vis * 0.92f);
                    }
                    if (_voidEclipseMeteorBar != null)
                    {
                        _voidEclipseMeteorBar.color = new Color(1f, 1f, 1f, vis * 0.96f);
                        float mSc = Mathf.Lerp(0.90f, 1.0f, easeIn);
                        _voidEclipseMeteorBar.rectTransform.localScale = new Vector3(mSc, mSc, 1f);
                    }

                    // Atualiza os 5 orbes de meteoro (0..4) com micro-pulso elástico
                    for (int i = 0; i < 5; i++)
                    {
                        var pip = _voidEclipseMeteorPips[i];
                        if (pip == null) continue;
                        if (_voidEclipseMeteorPipLit[i])
                        {
                            _voidEclipseMeteorPipTimers[i] += dt;
                            float pu = Mathf.Clamp01(_voidEclipseMeteorPipTimers[i] / 0.24f);
                            float sc = pu < 0.45f
                                ? Mathf.Lerp(0.65f, 1.28f, pu / 0.45f)
                                : Mathf.Lerp(1.28f, 1.04f, (pu - 0.45f) / 0.55f);
                            pip.rectTransform.localScale = new Vector3(sc, sc, 1f);
                            pip.color = new Color(1.0f, 0.88f, 1.0f, vis);
                        }
                        else
                        {
                            pip.rectTransform.localScale = new Vector3(0.62f, 0.62f, 1f);
                            pip.color = new Color(0.58f, 0.36f, 0.82f, vis * 0.16f);
                        }
                    }
                }
            }

            // 2. Banner Cut-In do Eclipse no topo-centro
            if (_voidEclipseCutinTimer >= 0f && _voidEclipseCutinBanner != null)
            {
                _voidEclipseCutinTimer += dt;
                const float cutTotal = 0.72f;
                if (_voidEclipseCutinTimer >= cutTotal)
                {
                    _voidEclipseCutinTimer = -1f;
                    _voidEclipseCutinBanner.color = new Color(1f, 1f, 1f, 0f);
                    if (_voidEclipseCutinTitle != null) _voidEclipseCutinTitle.color = new Color(0.96f, 0.84f, 1.0f, 0f);
                }
                else
                {
                    float a;
                    float sc;
                    if (_voidEclipseCutinTimer < 0.11f)
                    {
                        float k = _voidEclipseCutinTimer / 0.11f;
                        a = k;
                        sc = Mathf.Lerp(1.16f, 1.0f, k * k);
                    }
                    else if (_voidEclipseCutinTimer < 0.56f)
                    {
                        a = 1f;
                        sc = 1.0f;
                    }
                    else
                    {
                        float k = (_voidEclipseCutinTimer - 0.56f) / 0.16f;
                        a = 1f - k;
                        sc = Mathf.Lerp(1.0f, 0.94f, k);
                    }
                    _voidEclipseCutinBanner.rectTransform.localScale = new Vector3(sc, sc, 1f);
                    _voidEclipseCutinBanner.color = new Color(1f, 1f, 1f, a * 0.96f);
                    if (_voidEclipseCutinTitle != null)
                        _voidEclipseCutinTitle.color = new Color(0.96f, 0.86f, 1.0f, a);
                }
            }

            // 3. Medalhão ao vivo de Espectro Ativo (-210, 198)
            if (_voidSpecterBadge != null)
            {
                if (_voidSpecterActiveCount > 0)
                {
                    _voidSpecterAge += dt;
                    _voidSpecterRemaining = Mathf.Max(0f, _voidSpecterRemaining - dt);
                    if (_voidSpecterRemaining <= 0f)
                        _voidSpecterActiveCount = 0;
                }

                float targetAlpha = _voidSpecterActiveCount > 0 ? 1f : 0f;
                float speed = targetAlpha > _voidSpecterFadeAlpha ? 6.0f : 3.2f;
                _voidSpecterFadeAlpha = Mathf.MoveTowards(_voidSpecterFadeAlpha, targetAlpha, dt * speed);

                if (_voidSpecterFadeAlpha <= 0.004f)
                {
                    _voidSpecterBadge.color = new Color(1f, 1f, 1f, 0f);
                    if (_voidSpecterText != null) _voidSpecterText.color = new Color(0.84f, 0.96f, 0.90f, 0f);
                }
                else
                {
                    bool blink = _voidSpecterActiveCount > 0 && _voidSpecterRemaining < 1.2f;
                    float blinkMul = blink ? (0.68f + 0.32f * Mathf.Abs(Mathf.Sin(_voidSpecterRemaining * 16f))) : 1f;
                    float a = _voidSpecterFadeAlpha * blinkMul;
                    float bob = Mathf.Sin(_voidSpecterAge * 4.2f) * 3.0f;
                    _voidSpecterBadge.rectTransform.anchoredPosition = new Vector2(-210f, 198f + bob);
                    _voidSpecterBadge.color = new Color(1f, 1f, 1f, a * 0.96f);

                    if (_voidSpecterText != null)
                    {
                        if (_voidSpecterActiveCount >= 2)
                        {
                            SyncVoidSpecterBadgeText();
                            _voidSpecterText.color = new Color(0.95f, 0.80f, 1.0f, a);
                        }
                        else if (_voidSpecterActiveCount == 1)
                        {
                            SyncVoidSpecterBadgeText();
                            _voidSpecterText.color = new Color(0.76f, 1.0f, 0.88f, a);
                        }
                        else
                        {
                            _voidSpecterText.color = new Color(0.84f, 0.96f, 0.90f, a * 0.6f);
                        }
                    }
                }
            }
        }

        private static void ApplyReadyFlash(MiniSkillSlot ui)
        {
            float f = ui.Cd.ReadyFlash;
            if (ui.Flash != null)
            {
                var c = ReadyFlashColor;
                c.a = 0.55f * f * f; // queda quadrática: acende forte e apaga macio
                ui.Flash.color = c;
            }
            if (ui.Root != null)
            {
                float s = Mathf.Clamp((1f + 0.06f * f) * (1f + 0.06f * ui.HoverT - 0.09f * ui.PressT), 0.90f, 1.07f);
                ui.Root.localScale = new Vector3(s, s, 1f);
            }
        }

        private void SyncVoidSpecterBadgeText()
        {
            if (_voidSpecterText == null || _voidSpecterActiveCount <= 0)
                return;

            GameLanguage hudLang = ResolveHudLanguage();
            string specterText = FormatVoidSpecterBadgeText(hudLang, _voidSpecterActiveCount, _voidSpecterRemaining);
            Font specterFont = ResolveFontForHudText(hudLang, specterText, _font);
            if (specterFont != null && _voidSpecterText.font != specterFont)
                _voidSpecterText.font = specterFont;
            if (!string.Equals(_voidSpecterText.text, specterText, StringComparison.Ordinal))
                _voidSpecterText.text = specterText;
        }

        private static GameLanguage ResolveHudLanguage()
        {
            GameLanguage settingsLang = GameSettingsManager.CurrentLanguage;
            return LocalizationCatalog.ActiveLanguage != settingsLang
                ? LocalizationCatalog.ActiveLanguage
                : settingsLang;
        }

        private static string ResolveHotbarShortLabel(ClassSkillBarSlotData d, GameLanguage lang)
        {
            if (d == null) return string.Empty;
            if (LocalizationCatalog.IsPortuguese(lang))
                return d.ShortLabel ?? string.Empty;
            if (lang == GameLanguage.EN)
                return string.IsNullOrEmpty(d.ShortLabelEn) ? (d.ShortLabel ?? string.Empty) : d.ShortLabelEn;

            string ptLabel = d.ShortLabel ?? string.Empty;
            string translated = LocalizationCatalog.TranslateText(ptLabel, lang);
            if (!string.IsNullOrEmpty(translated) && !string.Equals(translated, ptLabel, StringComparison.OrdinalIgnoreCase))
                return translated;

            return string.IsNullOrEmpty(d.ShortLabelEn) ? ptLabel : d.ShortLabelEn;
        }

        private static string FormatVoidSpecterBadgeText(GameLanguage lang, int activeCount, float remainingSeconds)
        {
            bool isPt = LocalizationCatalog.IsPortuguese(lang);
            if (activeCount >= 2)
            {
                string pluralWord = isPt
                    ? "ESPECTROS"
                    : (lang == GameLanguage.EN
                        ? "SPECTERS"
                        : LocalizationCatalog.TranslateText("ESPECTROS", lang));
                if (string.IsNullOrEmpty(pluralWord))
                    pluralWord = "ESPECTROS";
                return $"{pluralWord} x{activeCount}  {remainingSeconds:0.0}s";
            }

            string singularWord = isPt
                ? "ESPECTRO"
                : (lang == GameLanguage.EN
                    ? "SPECTER"
                    : LocalizationCatalog.TranslateText("ESPECTRO", lang));
            if (string.IsNullOrEmpty(singularWord))
                singularWord = "ESPECTRO";
            return $"{singularWord} {remainingSeconds:0.0}s";
        }

        private static Font ResolveFontForHudText(GameLanguage lang, string text, Font defaultFont)
        {
            if (lang != GameLanguage.CH && lang != GameLanguage.AR)
                return defaultFont;
            if (string.IsNullOrEmpty(text) || !ContainsNonAscii(text))
                return defaultFont;

            if (lang == GameLanguage.CH)
            {
                if (_cachedCjkHudFont == null)
                    _cachedCjkHudFont = TryCreateOsHudFont(new[] { "Microsoft YaHei", "Noto Sans CJK SC", "PingFang SC", "SimHei", "WenQuanYi Zen Hei", "Segoe UI", "Arial" });
                return _cachedCjkHudFont ?? defaultFont;
            }

            if (_cachedArabicHudFont == null)
                _cachedArabicHudFont = TryCreateOsHudFont(new[] { "Segoe UI", "Tahoma", "Arial", "Noto Sans Arabic", "DejaVu Sans" });
            return _cachedArabicHudFont ?? defaultFont;
        }

        private static bool ContainsNonAscii(string text)
        {
            for (int i = 0; i < text.Length; i++)
            {
                if (text[i] > 0x7F)
                    return true;
            }
            return false;
        }

        private static Font TryCreateOsHudFont(string[] candidates)
        {
            try
            {
                var f = Font.CreateDynamicFontFromOSFont(candidates, 14);
                if (f != null) return f;
            }
            catch
            {
                // Headless/CI fallback
            }
            return null;
        }

        private static string L(string key, params object[] args)
        {
            string fmt = LocalizationCatalog.Get(key, LocalizationCatalog.ActiveLanguage);
            return args == null || args.Length == 0 ? fmt : string.Format(fmt, args);
        }

        /// <summary>Slot em cima do ponteiro (-1 = nenhum). Inclui slots livres.</summary>
        public static int FindSlotAt(IList<RectTransform> slotRoots, Vector2 screenPos, Camera cam)
        {
            if (slotRoots == null) return -1;
            for (int i = 0; i < slotRoots.Count; i++)
            {
                var rt = slotRoots[i];
                if (rt != null && RectTransformUtility.RectangleContainsScreenPoint(rt, screenPos, cam)) return i;
            }
            return -1;
        }

        private bool IsSlotInputBlocked()
        {
            // Modal aberto (ficha, picker, loja…), engolindo clique ou menu aberto: a barra não reage.
            return UIInputBlocker.IsModalOpen || PartyUiInputGate.IsBlocking ||
                   UIInputBlocker.GateState.IsSwallowing(Time.frameCount, Time.unscaledTime);
        }

        private readonly List<RectTransform> _slotRoots = new List<RectTransform>(8);

        /// <summary>
        /// Barra clicável: hover (brilho + leve zoom), clique esquerdo = mesma ação da hotkey, clique direito (ou
        /// clique num slot livre) = modal de escolha. O ponteiro sobre o slot é "UI" para o UIInputBlocker
        /// (mãozinha e nenhum clique vai para o mundo).
        /// </summary>
        private void UpdateSlotInteraction(float dt)
        {
            if (!_showSkillSlots || _slots.Count == 0) return;
            var mouse = UnityEngine.InputSystem.Mouse.current;
            bool blocked = IsSlotInputBlocked();

            int hovered = -1;
            if (mouse != null && !blocked)
            {
                if (_slotRoots.Count != _slots.Count)
                {
                    _slotRoots.Clear();
                    for (int i = 0; i < _slots.Count; i++) _slotRoots.Add(_slots[i].Root);
                }
                Camera cam = (_canvas == null || _canvas.renderMode == RenderMode.ScreenSpaceOverlay) ? null : _canvas.worldCamera;
                hovered = FindSlotAt(_slotRoots, mouse.position.ReadValue(), cam);
            }
            _hoveredSlot = hovered;

            bool leftHeld = mouse != null && mouse.leftButton.isPressed;
            bool cheap = HudUiKit.CheapMotion;
            for (int i = 0; i < _slots.Count; i++)
            {
                var ui = _slots[i];
                bool keyHeld = !blocked && i < SkillHotbarInput.SlotActions.Length &&
                    (GameInputBindings.IsHeld(SkillHotbarInput.SlotActions[i]) || GameInputBindings.WasPressed(SkillHotbarInput.SlotActions[i]));
                float hoverTarget = (i == hovered || keyHeld) ? 1f : 0f;
                float pressTarget = ((i == hovered && leftHeld) || keyHeld) ? 1f : 0f;
                ui.HoverT = cheap ? hoverTarget : Mathf.MoveTowards(ui.HoverT, hoverTarget, dt * 10f);
                ui.PressT = cheap ? pressTarget : Mathf.MoveTowards(ui.PressT, pressTarget, dt * 16f);
                if (ui.HoverGlow != null)
                {
                    var c = ui.HoverGlow.color;
                    c.a = 0.20f * ui.HoverT + 0.12f * ui.PressT;
                    ui.HoverGlow.color = c;
                }
            }

            if (hovered < 0 || mouse == null) return;
            var data = _slots[hovered].Data;
            bool filled = data != null && data.HasSkill;
            if (mouse.leftButton.wasPressedThisFrame)
            {
                if (filled) SkillHotbarInput.TryCast(hovered);
                else OpenSlotPicker(hovered);
            }
            else if (mouse.rightButton.wasPressedThisFrame)
            {
                OpenSlotPicker(hovered);
            }
        }

        private void OpenSlotPicker(int slotIndex)
        {
            var session = _session;
            if (session == null || session.PlayerSquad == null || session.PlayerSquad.Count == 0) return;
            var hero = session.PlayerSquad[0];
            Transform root = _canvas != null ? _canvas.transform : transform;
            SkillHotbarPickerModal.Open(root, _font, session, hero, slotIndex, () => Refresh(_session));
        }

        private void UpdateSkillTooltip(float dt)
        {
            if (_tooltipRt == null) return;

            int hovered = (_showSkillSlots && !IsSlotInputBlocked()) ? _hoveredSlot : -1;

            if (hovered >= 0)
            {
                var ui = _slots[hovered];
                var d = ui.Data;
                bool filled = d != null && d.HasSkill;
                if (filled)
                {
                    bool en = LocalizationCatalog.IsEnglishActive;
                    _ttTitle.text = en ? LocalizationCatalog.TranslateText(SkillTooltipFormatter.Title(d)) : SkillTooltipFormatter.Title(d);
                    string meta = SkillTooltipFormatter.MetaLine(d);
                    string cine = SkillTooltipFormatter.CinematicsLine(d, en);
                    var tipHero = (_session != null && _session.PlayerSquad != null && _session.PlayerSquad.Count > 0) ? _session.PlayerSquad[0] : null;
                    int tipRank = tipHero != null ? tipHero.GetSkillRank(d.SkillId) : 1;
                    int tipDmg = SkillDamageTypeRules.PreviewBaseDamage(tipHero, d.SkillId, d.Element, tipRank);
                    string dmgLine = SkillTooltipFormatter.DamageTypeLine(d, tipDmg, en);
                    meta = string.IsNullOrEmpty(dmgLine) ? meta : (dmgLine + "\n" + meta);
                    if (d.HasCastTime)
                    {
                        string castLine = FormatCastTooltipLine(d, en);
                        if (!string.IsNullOrEmpty(castLine))
                            meta = meta + "\n" + castLine;
                    }
                    _ttMeta.text = string.IsNullOrEmpty(cine) ? meta : (meta + "\n" + cine);
                    string desc = SkillPlayerTooltipText.DescribeForHud(d.SkillId, d.Description ?? "", en);
                    _ttDesc.text = desc;
                    _ttDesc.gameObject.SetActive(desc.Length > 0);
                    string state = SkillTooltipFormatter.StateLine(d);
                    _ttState.text = state;
                    _ttState.gameObject.SetActive(state.Length > 0);
                    _ttMeta.gameObject.SetActive(true);
                    _ttHint.text = L("hotbar.slot.rclick");
                }
                else
                {
                    _ttTitle.text = L("hotbar.slot.empty_title", hovered + 1);
                    _ttMeta.gameObject.SetActive(false);
                    _ttDesc.text = L("hotbar.slot.empty_body");
                    _ttDesc.gameObject.SetActive(true);
                    _ttState.gameObject.SetActive(false);
                    _ttHint.text = "";
                }
                _ttHint.gameObject.SetActive(_ttHint.text.Length > 0);
                if (hovered != _tooltipSlot)
                {
                    _tooltipSlot = hovered;
                    float tipY = _bottomDockRt != null ? Mathf.Max(48f, 234f - _bottomDockRt.sizeDelta.y) : 48f;
                    _tooltipRt.anchoredPosition = new Vector2(ui.Root.anchoredPosition.x, tipY);
                    _tooltipRt.SetAsLastSibling();
                }
                LayoutRebuilder.ForceRebuildLayoutImmediate(_tooltipRt);
            }
            else
            {
                _tooltipSlot = -1;
            }

            float target = hovered >= 0 ? 1f : 0f;
            _tooltipAlpha = HudUiKit.CheapMotion ? target : Mathf.MoveTowards(_tooltipAlpha, target, dt * 9f);
            bool visible = _tooltipAlpha > 0.001f;
            if (_tooltipRt.gameObject.activeSelf != visible)
            {
                _tooltipRt.gameObject.SetActive(visible);
                if (visible)
                    LayoutRebuilder.ForceRebuildLayoutImmediate(_tooltipRt);
            }
            if (visible)
            {
                _tooltipGroup.alpha = _tooltipAlpha;
                float s = 0.96f + 0.04f * _tooltipAlpha; // leve "pop" ao abrir
                _tooltipRt.localScale = new Vector3(s, s, 1f);
            }
        }

        private static string FormatCastTooltipLine(ClassSkillBarSlotData d, bool en)
        {
            if (d == null || !d.HasCastTime) return "";
            string sec = d.CastTimeSeconds.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + "s";
            string modeLabel;
            switch (d.CastMovementMode)
            {
                case CastMovementMode.Rooted:
                    modeLabel = en ? "Rooted" : "Enraizado";
                    break;
                case CastMovementMode.SuperArmorRooted:
                    modeLabel = en ? "Super Armor" : "Super Armadura";
                    break;
                case CastMovementMode.SlowWalk35:
                    modeLabel = en ? "35% Move" : "35% Vel.";
                    break;
                default:
                    modeLabel = en ? "Mobile" : "Livre";
                    break;
            }
            return en ? ("Cast " + sec + " (" + modeLabel + ")") : ("Conjuração " + sec + " (" + modeLabel + ")");
        }

        private void BuildSkillTooltip(Transform dock)
        {
            var go = new GameObject("SkillTooltip", typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
            go.transform.SetParent(dock, false);
            _tooltipRt = (RectTransform)go.transform;
            _tooltipRt.anchorMin = _tooltipRt.anchorMax = new Vector2(0.5f, 1f);
            _tooltipRt.pivot = new Vector2(0.5f, 0f);
            _tooltipRt.sizeDelta = new Vector2(320f, 60f);
            var bg = go.GetComponent<Image>();
            bg.color = new Color(0.03f, 0.05f, 0.11f, 0.96f);
            bg.raycastTarget = false;

            // Fundo modal escuro sólido + moldura dourada com ignoreLayout=true (nunca colapsa no VerticalLayoutGroup)
            var frame = HudUiKit.AddFrame(go.transform, HudUiKit.TexDeityGold);
            bool hasFrameTex = frame != null && frame.texture != null;

            var modalFillGo = new GameObject("ModalBackdropFill", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            modalFillGo.transform.SetParent(go.transform, false);
            modalFillGo.transform.SetAsFirstSibling();
            modalFillGo.GetComponent<LayoutElement>().ignoreLayout = true;
            var fillRt = (RectTransform)modalFillGo.transform;
            fillRt.anchorMin = Vector2.zero;
            fillRt.anchorMax = Vector2.one;
            float inset = hasFrameTex ? 5f : 0f;
            fillRt.offsetMin = new Vector2(inset, inset);
            fillRt.offsetMax = new Vector2(-inset, -inset);
            var fillImg = modalFillGo.GetComponent<Image>();
            fillImg.color = new Color(0.032f, 0.052f, 0.112f, 0.95f);
            fillImg.raycastTarget = false;
            if (!hasFrameTex)
            {
                var border = modalFillGo.AddComponent<Outline>();
                border.effectColor = new Color(0.84f, 0.70f, 0.34f, 0.88f);
                border.effectDistance = new Vector2(1.5f, -1.5f);
            }

            _tooltipGroup = go.GetComponent<CanvasGroup>();
            _tooltipGroup.alpha = 0f;
            _tooltipGroup.interactable = false;
            _tooltipGroup.blocksRaycasts = false;

            var vlg = go.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(22, 22, 16, 16);
            vlg.spacing = 4f;
            vlg.childAlignment = TextAnchor.UpperLeft;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;
            var fit = go.AddComponent<ContentSizeFitter>();
            fit.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            _ttTitle = CreateTooltipLine(go.transform, "Title", 15, new Color(1f, 0.86f, 0.46f));
            _ttMeta = CreateTooltipLine(go.transform, "Meta", 11, new Color(0.55f, 0.88f, 1f));
            _ttDesc = CreateTooltipLine(go.transform, "Desc", 12, new Color(0.90f, 0.92f, 0.96f));
            _ttDesc.fontStyle = FontStyle.Normal;
            _ttState = CreateTooltipLine(go.transform, "State", 11, new Color(1f, 0.52f, 0.42f));
            _ttHint = CreateTooltipLine(go.transform, "Hint", 10, new Color(0.62f, 0.74f, 0.90f));
            _ttHint.fontStyle = FontStyle.Italic;
            go.SetActive(false);
        }

        private Text CreateTooltipLine(Transform parent, string name, int size, Color col)
        {
            var t = CreateLabel(parent, name, "", size, FontStyle.Bold, col, TextAnchor.UpperLeft,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            return t;
        }

        private void BuildTopLeftIdentityCard(Transform root)
        {
            // Cartão Soberano Cósmico ANU: área clicável + chassi obsidiana-ouro 9-slice + fecho inferior em ConduitSpineX (22px)
            // que se encaixa fisicamente nos condutos da Bandeja de Buffs e das Placas da Party.
            var card = new GameObject("CompactHeroIdentityCard", typeof(RectTransform), typeof(Image));
            card.transform.SetParent(root, false);
            _identityCardRt = (RectTransform)card.transform;
            _identityCardRt.anchorMin = _identityCardRt.anchorMax = new Vector2(0f, 1f);
            _identityCardRt.pivot = new Vector2(0f, 1f);
            _identityCardRt.anchoredPosition = new Vector2(HudTopLeftLayout.Margin, -HudTopLeftLayout.Margin);
            _identityCardRt.sizeDelta = new Vector2(HudTopLeftLayout.CurrentCardWidth, HudTopLeftLayout.CardHeight);
            var hit = card.GetComponent<Image>();
            hit.color = new Color(0f, 0f, 0f, 0f);
            hit.raycastTarget = true;

            // Mantém CardAura (CosmicNeonStyle.Panel) para compatibilidade de testes/fallback; quando a arte ANU carrega, ela assume o visual limpo.
            _cardAura = CosmicTheme.AddNeonBehind(card.transform, CosmicNeonStyle.Panel, "CardAura");

            var chassisSp = HudTopLeftLayout.AnuHeroChassisSprite;
            if (chassisSp != null)
            {
                if (_cardAura != null) _cardAura.enabled = false;
                var chGo = new GameObject("AnuHeroChassisArt", typeof(RectTransform), typeof(Image));
                chGo.transform.SetParent(card.transform, false);
                var chRt = (RectTransform)chGo.transform;
                chRt.anchorMin = Vector2.zero;
                chRt.anchorMax = Vector2.one;
                chRt.offsetMin = Vector2.zero;
                chRt.offsetMax = Vector2.zero;
                _anuChassisImage = chGo.GetComponent<Image>();
                _anuChassisImage.sprite = chassisSp;
                _anuChassisImage.type = Image.Type.Sliced;
                _anuChassisImage.pixelsPerUnitMultiplier = 160f / HudTopLeftLayout.CardHeight;
                _anuChassisImage.fillCenter = true;
                _anuChassisImage.color = Color.white;
                _anuChassisImage.raycastTarget = false;
            }
            else if (_cardAura == null)
            {
                HudUiKit.AddFrame(card.transform, HudUiKit.TexDeityGold);
            }

            // Halo celeste astrolábio aberto atrás do retrato recortado (sem caixa opaca sobre o rosto).
            if (HudTopLeftLayout.AnuPortraitHaloTexture != null)
            {
                var haloGo = new GameObject("AnuPortraitHalo", typeof(RectTransform), typeof(RawImage));
                haloGo.transform.SetParent(card.transform, false);
                var hRt = (RectTransform)haloGo.transform;
                hRt.anchorMin = hRt.anchorMax = new Vector2(0f, 1f);
                hRt.pivot = new Vector2(0f, 1f);
                hRt.anchoredPosition = new Vector2(HudTopLeftLayout.Pad - 2f, -(HudTopLeftLayout.Pad - 2f));
                hRt.sizeDelta = new Vector2(HudTopLeftLayout.PortraitSize + 4f, HudTopLeftLayout.PortraitSize + 4f);
                var hRaw = haloGo.GetComponent<RawImage>();
                hRaw.texture = HudTopLeftLayout.AnuPortraitHaloTexture;
                hRaw.color = new Color(1f, 1f, 1f, 0.62f);
                hRaw.raycastTarget = false;
            }

            // Retrato limpo (recorte com alpha), SEM moldura pesada (regra do Mayke). O clique é do cartão inteiro.
            _portraitFrame = CharacterPortraitView.CreateFramedUgui(
                card.transform, "HeroPortraitFrame",
                new Vector2(HudTopLeftLayout.Pad, -HudTopLeftLayout.Pad),
                new Vector2(HudTopLeftLayout.PortraitSize, HudTopLeftLayout.PortraitSize),
                CharacterPortraitView.LoadPreferred("hero"));

            // Fecho de acoplamento energético ciano-dourado na borda inferior (eixo X = 22px -> conecta Buffs e Party).
            if (HudTopLeftLayout.AnuDockClaspTexture != null)
            {
                var claspGo = new GameObject("AnuDockClasp", typeof(RectTransform), typeof(RawImage));
                claspGo.transform.SetParent(card.transform, false);
                var clRt = (RectTransform)claspGo.transform;
                clRt.anchorMin = clRt.anchorMax = new Vector2(0f, 0f);
                clRt.pivot = new Vector2(0.5f, 0.5f);
                clRt.anchoredPosition = new Vector2(HudTopLeftLayout.ConduitSpineX, 1f);
                clRt.sizeDelta = new Vector2(20f, 20f);
                var clRaw = claspGo.GetComponent<RawImage>();
                clRaw.texture = HudTopLeftLayout.AnuDockClaspTexture;
                clRaw.color = Color.white;
                clRaw.raycastTarget = false;
            }

            _headerText = CreateLeftLabel(card.transform, "HeroHdr", "Kael", 16, FontStyle.Bold, HudTopLeftLayout.AnuTitleIvory);
            if (PartyUiKit.TitleFont != null) _headerText.font = PartyUiKit.TitleFont;

            var pillSp = HudTopLeftLayout.AnuPillBadgeSprite;

            var lv = new GameObject("LvTxt", typeof(RectTransform));
            lv.transform.SetParent(card.transform, false);
            _levelBadgeRt = (RectTransform)lv.transform;
            _levelBadgeRt.anchorMin = _levelBadgeRt.anchorMax = new Vector2(0f, 1f);
            _levelBadgeRt.pivot = new Vector2(0f, 1f);
            ApplyAnuPillBackdrop(lv, pillSp, 19f);
            _levelBadgeText = CreateLabel(lv.transform, "LvLabel", "Nv. 1", 11, FontStyle.Bold,
                HudTopLeftLayout.AnuGoldBright, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            _levelBadgeText.horizontalOverflow = HorizontalWrapMode.Overflow;

            // Relógio do Sol Central Cósmico em cápsula obsidiana-ouro ANU (glifo verificado ✦)
            var clk = new GameObject("CosmicClockBadge", typeof(RectTransform));
            clk.transform.SetParent(card.transform, false);
            _cosmicClockBadgeRt = (RectTransform)clk.transform;
            _cosmicClockBadgeRt.anchorMin = _cosmicClockBadgeRt.anchorMax = new Vector2(0f, 1f);
            _cosmicClockBadgeRt.pivot = new Vector2(0f, 1f);
            ApplyAnuPillBackdrop(clk, pillSp, 19f);
            _cosmicClockText = CreateLabel(clk.transform, "ClockLabel", "✦ Sol Central · A1·D01 · 06:00", 10, FontStyle.Bold,
                HudTopLeftLayout.AnuGoldBright, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            _cosmicClockText.horizontalOverflow = HorizontalWrapMode.Overflow;

            _classBadgeText = CreateLeftLabel(card.transform, "ClassHdr", "✦ HERDEIRO DE ANU", 11, FontStyle.Bold, HudTopLeftLayout.AnuGold);

            // Filete dourado ANU ultrafino separando identidade de recursos (limpo, sem brilho roxo)
            var divGo = new GameObject("CardDivider", typeof(RectTransform), typeof(Image));
            divGo.transform.SetParent(card.transform, false);
            _cardDividerRt = (RectTransform)divGo.transform;
            _cardDividerRt.anchorMin = _cardDividerRt.anchorMax = new Vector2(0f, 1f);
            _cardDividerRt.pivot = new Vector2(0f, 1f);
            var divImg = divGo.GetComponent<Image>();
            divImg.color = new Color(HudTopLeftLayout.AnuGold.r, HudTopLeftLayout.AnuGold.g, HudTopLeftLayout.AnuGold.b, 0.58f);
            divImg.raycastTarget = false;

            _resChips.Clear();
            _resChips.Add(CreateResourceChip(card.transform, "sovereigns", "SOB", CosmicTheme.IconSovereigns, HudTopLeftLayout.AnuGoldBright));
            _resChips.Add(CreateResourceChip(card.transform, "metals", "Metais", CosmicTheme.IconMetals, CosmicTheme.Hex(0xCADAEF)));
            _resChips.Add(CreateResourceChip(card.transform, "minerals", "Minerais", CosmicTheme.IconMinerals, CosmicTheme.Hex(0x7AE8FF)));

            // Linha de sobrevivência: Fome (âmbar-ouro) e Sede (ciano-éter) com brilho vítreo
            BuildHeroSurvivalBars(card.transform);

            _cardInteraction = card.AddComponent<HeroIdentityCardInteraction>();
            _cardInteraction.Aura = _cardAura;
            _cardInteraction.AnuChassisImage = _anuChassisImage;

            BuildCardTooltip(card.transform);
            FitIdentityCard();
        }

        private static void ApplyAnuPillBackdrop(GameObject host, Sprite pillSp, float targetHeight)
        {
            if (pillSp != null)
            {
                var bg = host.AddComponent<Image>();
                bg.sprite = pillSp;
                bg.type = Image.Type.Sliced;
                bg.pixelsPerUnitMultiplier = 64f / Mathf.Max(12f, targetHeight);
                bg.fillCenter = true;
                bg.color = Color.white;
                bg.raycastTarget = false;
            }
            else
            {
                var bg = host.AddComponent<Image>();
                bg.color = HudTopLeftLayout.AnuObsidianBg;
                bg.raycastTarget = false;
                var ol = host.AddComponent<Outline>();
                ol.effectColor = HudTopLeftLayout.AnuGoldRim;
                ol.effectDistance = new Vector2(1f, -1f);
            }
        }

        private void BuildHeroSurvivalBars(Transform card)
        {
            var row = new GameObject("SurvivalNeedsRow", typeof(RectTransform));
            row.transform.SetParent(card, false);
            _survivalRowRt = (RectTransform)row.transform;
            _survivalRowRt.anchorMin = _survivalRowRt.anchorMax = new Vector2(0f, 1f);
            _survivalRowRt.pivot = new Vector2(0f, 1f);
            _survivalRowRt.sizeDelta = new Vector2(220f, SurvivalRowHeight);

            CreateMiniSurvivalBar(row.transform, "HungerBar", 0f, 0.485f, new Color(0.86f, 0.54f, 0.12f, 1f), HudTopLeftLayout.AnuGoldRim, "FOME 100%", out _hungerFill, out _hungerText);
            CreateMiniSurvivalBar(row.transform, "ThirstBar", 0.515f, 1f, new Color(0.12f, 0.68f, 0.86f, 1f), new Color(0.32f, 0.74f, 0.88f, 0.72f), "SEDE 100%", out _thirstFill, out _thirstText);
        }

        private void CreateMiniSurvivalBar(Transform parent, string name, float anchorLeft, float anchorRight, Color fillColor, Color rimColor, string initialText, out Image fillImg, out Text labelTxt)
        {
            var box = new GameObject(name, typeof(RectTransform), typeof(Image));
            box.transform.SetParent(parent, false);
            var brt = (RectTransform)box.transform;
            brt.anchorMin = new Vector2(anchorLeft, 0f);
            brt.anchorMax = new Vector2(anchorRight, 1f);
            brt.offsetMin = Vector2.zero;
            brt.offsetMax = Vector2.zero;
            var bg = box.GetComponent<Image>();
            bg.color = new Color(0.025f, 0.04f, 0.075f, 0.92f);
            bg.raycastTarget = false;

            var border = box.AddComponent<Outline>();
            border.effectColor = rimColor;
            border.effectDistance = new Vector2(1f, -1f);

            var fillGo = new GameObject("Fill", typeof(RectTransform), typeof(Image));
            fillGo.transform.SetParent(box.transform, false);
            var frt = (RectTransform)fillGo.transform;
            frt.anchorMin = Vector2.zero;
            frt.anchorMax = Vector2.one;
            frt.offsetMin = new Vector2(1f, 1f);
            frt.offsetMax = new Vector2(-1f, -1f);
            fillImg = fillGo.GetComponent<Image>();
            fillImg.sprite = HudUiKit.WhiteSprite;
            fillImg.type = Image.Type.Filled;
            fillImg.fillMethod = Image.FillMethod.Horizontal;
            fillImg.fillOrigin = 0;
            fillImg.fillAmount = 1f;
            fillImg.color = fillColor;
            fillImg.raycastTarget = false;

            // Brilho vítreo superior (faixa especular AAA sobre a metade de cima da barra)
            var sheenGo = new GameObject("Sheen", typeof(RectTransform), typeof(Image));
            sheenGo.transform.SetParent(box.transform, false);
            var srt = (RectTransform)sheenGo.transform;
            srt.anchorMin = new Vector2(0f, 0.52f);
            srt.anchorMax = new Vector2(1f, 1f);
            srt.offsetMin = new Vector2(1f, 0f);
            srt.offsetMax = new Vector2(-1f, -1f);
            var sheenImg = sheenGo.GetComponent<Image>();
            sheenImg.color = new Color(1f, 0.98f, 0.94f, 0.16f);
            sheenImg.raycastTarget = false;

            // Faixa escura translúcida atrás do rótulo para garantir contraste WCAG >= 4.5:1 sobre preenchimentos claros ou barra vazia
            var scrimGo = new GameObject("TxtScrim", typeof(RectTransform), typeof(Image));
            scrimGo.transform.SetParent(box.transform, false);
            var scrimRt = (RectTransform)scrimGo.transform;
            scrimRt.anchorMin = Vector2.zero;
            scrimRt.anchorMax = Vector2.one;
            scrimRt.offsetMin = new Vector2(8f, 1.5f);
            scrimRt.offsetMax = new Vector2(-8f, -1.5f);
            var scrimImg = scrimGo.GetComponent<Image>();
            scrimImg.color = new Color(0.02f, 0.03f, 0.06f, 0.72f);
            scrimImg.raycastTarget = false;

            labelTxt = CreateLabel(box.transform, "Txt", initialText, 10, FontStyle.Bold, Color.white,
                TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, new Vector2(2f, 0f), new Vector2(-2f, 0f));
            labelTxt.horizontalOverflow = HorizontalWrapMode.Wrap;
            labelTxt.verticalOverflow = VerticalWrapMode.Truncate;
            labelTxt.resizeTextForBestFit = true;
            labelTxt.resizeTextMinSize = 8;
            labelTxt.resizeTextMaxSize = 10;
            var lo = labelTxt.gameObject.AddComponent<Outline>();
            lo.effectColor = new Color(0f, 0f, 0f, 0.96f);
            lo.effectDistance = new Vector2(1f, -1f);
        }

        private ResourceChipView CreateResourceChip(Transform card, string id, string displayName, string iconPath, Color accent)
        {
            var go = new GameObject("Res_" + id, typeof(RectTransform));
            go.transform.SetParent(card, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.sizeDelta = new Vector2(72f, ResChipHeight);

            var pillSp = HudTopLeftLayout.AnuPillBadgeSprite;
            CosmicNeonGraphic aura = null;
            if (pillSp != null)
            {
                ApplyAnuPillBackdrop(go, pillSp, ResChipHeight);
            }
            else
            {
                aura = CosmicTheme.AddNeonBehind(go.transform, CosmicNeonStyle.Tile, "ChipAura");
                if (aura != null) { aura.Radius = 6f; aura.GlowPad = 4f; }
            }

            var iconGo = new GameObject("Icon", typeof(RectTransform), typeof(RawImage));
            iconGo.transform.SetParent(go.transform, false);
            var irt = (RectTransform)iconGo.transform;
            irt.anchorMin = irt.anchorMax = new Vector2(0f, 0.5f);
            irt.pivot = new Vector2(0f, 0.5f);
            irt.anchoredPosition = new Vector2(7f, 0f);
            irt.sizeDelta = new Vector2(ResIconSize, ResIconSize);
            var raw = iconGo.GetComponent<RawImage>();
            raw.texture = CosmicTheme.LoadIcon(iconPath);
            raw.raycastTarget = false;
            if (raw.texture == null) raw.color = new Color(1f, 1f, 1f, 0f);

            var value = CreateLabel(go.transform, "Value", "0", 12, FontStyle.Bold,
                accent, TextAnchor.MiddleLeft,
                new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(7f + ResIconSize + 5f, 0f), Vector2.zero);
            value.horizontalOverflow = HorizontalWrapMode.Overflow;

            return new ResourceChipView { Id = id, DisplayName = displayName, IconPath = iconPath, Root = rt, Icon = raw, Value = value, Aura = aura, Accent = accent };
        }

        private static bool SetChipValue(ResourceChipView chip, int value)
        {
            if (chip?.Value == null) return false;
            string txt = value.ToString("N0");
            if (string.Equals(chip.Value.text, txt, StringComparison.Ordinal)) return false;
            chip.Value.text = txt;
            return true;
        }

        private static void AddGlow(Text t, Color c, float alpha)
        {
            if (t == null) return;
            var o = t.gameObject.AddComponent<Outline>();
            o.effectColor = CosmicTheme.WithAlpha(c, alpha);
            o.effectDistance = new Vector2(1f, -1f);
        }

        private void BuildCardTooltip(Transform card)
        {
            var go = new GameObject("CardTooltip", typeof(RectTransform));
            go.transform.SetParent(card, false);
            _cardTooltipRt = (RectTransform)go.transform;
            _cardTooltipRt.anchorMin = _cardTooltipRt.anchorMax = new Vector2(0f, 1f);
            _cardTooltipRt.pivot = new Vector2(0f, 1f);
            var pillSp = HudTopLeftLayout.AnuPillBadgeSprite;
            if (pillSp != null)
            {
                ApplyAnuPillBackdrop(go, pillSp, 26f);
            }
            else
            {
                _cardTooltipAura = CosmicTheme.AddNeonBehind(go.transform, CosmicNeonStyle.Card, "TipAura");
                if (_cardTooltipAura != null) _cardTooltipAura.Radius = 6f;
            }
            _cardTooltipText = CreateLabel(go.transform, "TipText", "", 11, FontStyle.Bold, HudTopLeftLayout.AnuTitleIvory,
                TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            _cardTooltipText.horizontalOverflow = HorizontalWrapMode.Overflow;
            go.SetActive(false);
        }

        /// <summary>Texto do tooltip do cartão: nome do recurso sob o mouse, ou a dica de clique.</summary>
        public static string CardHintText()
        {
            string key = "C";
            try { key = PlanetDiscover.Presentation.Input.GameInputBindings.KeycapOf(PlanetDiscover.Presentation.Input.GameInputAction.CharacterSheet); }
            catch { /* bindings ainda não carregados */ }
            return "Abrir ficha do herói  [" + key + "]";
        }

        /// <summary>Mostra o tooltip: índice do chip (0..3), -3 relógio cósmico, -4 fome/sede, -2 cartão; -1 esconde.</summary>
        public void ShowCardTooltip(int index)
        {
            if (_cardTooltipRt == null) return;
            if (index == -1) { if (_cardTooltipRt.gameObject.activeSelf) _cardTooltipRt.gameObject.SetActive(false); return; }
            string text;
            Color accent;
            float x;
            if (index >= 0 && index < _resChips.Count)
            {
                var chip = _resChips[index];
                text = chip.DisplayName;
                accent = chip.Accent;
                x = chip.Root.anchoredPosition.x;
            }
            else if (index == -3)
            {
                text = string.IsNullOrEmpty(_lastCosmicClockTooltip) ? "Sol Central Cósmico · Ciclo 24h (Dormir = 12h)" : _lastCosmicClockTooltip;
                accent = HudTopLeftLayout.AnuGoldBright;
                x = _cosmicClockBadgeRt != null ? _cosmicClockBadgeRt.anchoredPosition.x : HudTopLeftLayout.TextLeft;
            }
            else if (index == -4)
            {
                text = "Fome & Sede — Coma e beba para sobreviver (0% em ambos = Game Over → último Checkpoint)";
                accent = new Color(0.96f, 0.62f, 0.14f, 1f);
                x = HudTopLeftLayout.TextLeft;
            }
            else
            {
                text = CardHintText();
                accent = HudTopLeftLayout.AnuCyan;
                x = HudTopLeftLayout.TextLeft;
            }
            _cardTooltipText.text = text;
            _cardTooltipText.color = Color.Lerp(accent, HudTopLeftLayout.AnuTitleIvory, 0.45f);
            float w = HudTopLeftLayout.Preferred(_cardTooltipText) + 2f * CosmicTheme.Space12;
            _cardTooltipRt.sizeDelta = new Vector2(w, 26f);
            _cardTooltipRt.anchoredPosition = new Vector2(x, -(HudTopLeftLayout.CardHeight + CosmicTheme.Space12));
            _cardTooltipRt.SetAsLastSibling();
            if (!_cardTooltipRt.gameObject.activeSelf) _cardTooltipRt.gameObject.SetActive(true);
        }

        private void UpdateCardTooltip()
        {
            if (_cardTooltipRt == null || _identityCardRt == null) return;
            if (UIInputBlocker.IsModalOpen || MenuOpenState.IsAnyFullMenuOpen)
            {
                ShowCardTooltip(-1);
                return;
            }
            var mouse = UnityEngine.InputSystem.Mouse.current;
            if (mouse == null) return;
            Vector2 mp = mouse.position.ReadValue();
            Camera cam = (_canvas == null || _canvas.renderMode == RenderMode.ScreenSpaceOverlay) ? null : _canvas.worldCamera;
            int idx = -1;
            if (_cosmicClockBadgeRt != null && RectTransformUtility.RectangleContainsScreenPoint(_cosmicClockBadgeRt, mp, cam))
                idx = -3;
            else if (_survivalRowRt != null && RectTransformUtility.RectangleContainsScreenPoint(_survivalRowRt, mp, cam))
                idx = -4;
            else
            {
                for (int i = 0; i < _resChips.Count; i++)
                    if (RectTransformUtility.RectangleContainsScreenPoint(_resChips[i].Root, mp, cam)) { idx = i; break; }
            }
            if (idx < 0 && RectTransformUtility.RectangleContainsScreenPoint(_identityCardRt, mp, cam)) idx = -2;
            ShowCardTooltip(idx);
        }

        /// <summary>
        /// Largura = conteúdo + respiro interno da moldura ANU (escala 8/12/16). Linha 1: nome + selo "Nv. N" + Sol Central Cósmico;
        /// linha 2: classe; filete dourado ANU; linha 3: cápsulas de recursos; linha 4: barras cristalinas de Fome &amp; Sede.
        /// </summary>
        private void FitIdentityCard()
        {
            if (_identityCardRt == null) return;
            const float chipGap = 6f;
            const float rightBezelPad = 12f;

            float nameW = HudTopLeftLayout.Preferred(_headerText);
            float lvW = HudTopLeftLayout.Preferred(_levelBadgeText) + 14f;
            float clkW = _cosmicClockText != null ? HudTopLeftLayout.Preferred(_cosmicClockText) + 16f : 0f;
            float classW = HudTopLeftLayout.Preferred(_classBadgeText);
            float chipsW = 0f;
            for (int i = 0; i < _resChips.Count; i++)
            {
                var c = _resChips[i];
                float w = 7f + ResIconSize + 5f + HudTopLeftLayout.Preferred(c.Value) + 9f;
                c.Root.sizeDelta = new Vector2(w, ResChipHeight);
                chipsW += w + (i > 0 ? chipGap : 0f);
            }
            float line1 = nameW + HudTopLeftLayout.NameLevelGap + lvW + (clkW > 0f ? 6f + clkW : 0f);
            float textW = Mathf.Max(line1, classW, chipsW, 220f);
            float width = HudTopLeftLayout.WidthForTextColumn(textW + 6f);
            _identityCardRt.sizeDelta = new Vector2(width, HudTopLeftLayout.CardHeight);
            HudTopLeftLayout.SetCurrentCardWidth(width);

            float x = HudTopLeftLayout.TextLeft;
            float y = -(HudTopLeftLayout.Pad + 2f);
            PlaceLeft(_headerText, x, y, nameW + 2f, 20f);
            float lvX = x + nameW + HudTopLeftLayout.NameLevelGap;
            if (_levelBadgeRt != null)
            {
                _levelBadgeRt.anchoredPosition = new Vector2(lvX, y - 1f);
                _levelBadgeRt.sizeDelta = new Vector2(lvW, 19f);
            }
            if (_cosmicClockBadgeRt != null)
            {
                _cosmicClockBadgeRt.anchoredPosition = new Vector2(lvX + lvW + 6f, y - 1f);
                _cosmicClockBadgeRt.sizeDelta = new Vector2(clkW, 19f);
            }
            y -= 21f;
            PlaceLeft(_classBadgeText, x, y, classW + 2f, 15f);
            y -= 16f;
            if (_cardDividerRt != null)
            {
                _cardDividerRt.anchoredPosition = new Vector2(x, y);
                _cardDividerRt.sizeDelta = new Vector2(Mathf.Max(40f, width - x - rightBezelPad), 1.5f);
            }
            float chipTop = -(HudTopLeftLayout.Pad + 44f);
            float cx = x;
            for (int i = 0; i < _resChips.Count; i++)
            {
                var c = _resChips[i];
                c.Root.anchoredPosition = new Vector2(cx, chipTop);
                cx += c.Root.sizeDelta.x + chipGap;
            }
            if (_survivalRowRt != null)
            {
                float survTop = chipTop - ResChipHeight - 6f;
                float survW = Mathf.Max(180f, width - x - rightBezelPad);
                _survivalRowRt.anchoredPosition = new Vector2(x, survTop);
                _survivalRowRt.sizeDelta = new Vector2(survW, SurvivalRowHeight);
            }
            PositionStatusEffectsTray();
        }

        private void PositionStatusEffectsTray()
        {
            if (_statusTray == null) return;
            // Buffs logo abaixo do cartão do herói; a lista de aliados desce abaixo deles.
            _statusTray.SetAnchorPosition(HudTopLeftLayout.Margin, -HudTopLeftLayout.BuffTrayTop);
        }

        private Text CreateLeftLabel(Transform parent, string name, string text, int size, FontStyle style, Color col)
        {
            var t = CreateLabel(parent, name, text, size, style, col, TextAnchor.MiddleLeft,
                new Vector2(0f, 1f), new Vector2(0f, 1f), Vector2.zero, Vector2.zero);
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            var rt = t.rectTransform;
            rt.pivot = new Vector2(0f, 1f);
            return t;
        }

        private static void PlaceLeft(Text t, float x, float y, float w, float h)
        {
            if (t == null) return;
            var rt = t.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(x, y);
            rt.sizeDelta = new Vector2(Mathf.Max(8f, w), h);
        }

        private void OpenCharacterModalTabFromDock(CharacterModalTab tab)
        {
            var modal = FindFirstObjectByType<SplitCharacterModalPanel>(FindObjectsInactive.Include);
            if (modal != null)
            {
                modal.Toggle(tab);
                return;
            }
            if (GameplayShortcutRouter.RequestHeroMenu())
            {
                modal = FindFirstObjectByType<SplitCharacterModalPanel>(FindObjectsInactive.Include);
                if (modal != null && tab != CharacterModalTab.Attributes)
                    modal.Open(tab);
            }
        }

        private void BuildBottomVitalsAndSkillsDock(Transform root)
        {
            float dockW = InventorySidebarLayout.SkillBarWidth;
            float dockH = _showSkillSlots ? InventorySidebarLayout.SkillBarHeight : 122f;
            float dockY = InventorySidebarLayout.SkillBarBottom;

            var dock = new GameObject("CompactVitalsAndClassDock", typeof(RectTransform));
            dock.transform.SetParent(root, false);
            var dockRt = (RectTransform)dock.transform;
            dockRt.anchorMin = new Vector2(0.5f, 0f);
            dockRt.anchorMax = new Vector2(0.5f, 0f);
            dockRt.pivot = new Vector2(0.5f, 0f);
            dockRt.anchoredPosition = new Vector2(0f, dockY);
            dockRt.sizeDelta = new Vector2(dockW, dockH);
            _bottomDockRt = dockRt;

            // =========================================================================
            // CAMADA 1 (BASE): Prateleira Galáctica + 8 Slots de Habilidade (62×62)
            // + Medalhão Esquerdo (Ataque Automático)
            // =========================================================================
            _slots.Clear();
            _dockShelfRt = null;
            _leftMedallionHost = null;

            if (_showSkillSlots)
            {
                // Prateleira fina de vidro obsidiana + filete dourado + chevrons ciano abraçando os 8 slots
                var shelfGo = HudUiKit.CreateFramedRect(dock.transform, "DockShelfArt",
                    new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                    new Vector2(0f, 0f), new Vector2(584f, 74f), HudUiKit.TexActionDockShelf);
                _dockShelfRt = (RectTransform)shelfGo.transform;
                var shelfRaw = shelfGo.GetComponentInChildren<RawImage>();
                if (shelfRaw != null) shelfRaw.color = new Color(1f, 1f, 1f, 0.94f);

                float slotSize = HudUiKit.UnifiedSkillSlotSize;
                for (int i = 0; i < 8; i++)
                {
                    float x = UnifiedSkillSlotCenterXs[i];
                    var slotGo = HudUiKit.CreateFramedRect(dock.transform, $"ClassSlot_{i + 1}",
                        new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                        new Vector2(x, 6f), new Vector2(slotSize, slotSize), HudUiKit.TexActionSlotSkill);
                    HudUiKit.ApplyCombatUiAlpha(slotGo);

                    // Área clicável do slot (transparente): bloqueia clique no mundo e liga o hover/cursor
                    var hit = slotGo.AddComponent<Image>();
                    hit.color = new Color(0f, 0f, 0f, 0f);
                    hit.raycastTarget = true;

                    var iconHost = HudUiKit.CreateInsetHost(slotGo.transform, "IconHost", HudUiKit.InsetActionSlot);

                    // Fundo vítreo obsidiana limpo atrás do ícone da habilidade
                    var wellBg = new GameObject("WellBg", typeof(RectTransform), typeof(Image));
                    wellBg.transform.SetParent(iconHost, false);
                    var wbrt = (RectTransform)wellBg.transform;
                    wbrt.anchorMin = Vector2.zero; wbrt.anchorMax = Vector2.one;
                    wbrt.offsetMin = Vector2.zero; wbrt.offsetMax = Vector2.zero;
                    var wbImg = wellBg.GetComponent<Image>();
                    wbImg.color = new Color(0.028f, 0.044f, 0.095f, 0.88f);
                    wbImg.raycastTarget = false;

                    var icoGo = new GameObject("Icon", typeof(RectTransform), typeof(RawImage));
                    icoGo.transform.SetParent(iconHost, false);
                    var irt = (RectTransform)icoGo.transform;
                    irt.anchorMin = Vector2.zero; irt.anchorMax = Vector2.one;
                    irt.offsetMin = Vector2.zero; irt.offsetMax = Vector2.zero;
                    var ico = icoGo.GetComponent<RawImage>();
                    ico.raycastTarget = false;

                    var cdGo = new GameObject("CdFill", typeof(RectTransform), typeof(Image));
                    cdGo.transform.SetParent(iconHost, false);
                    var cdrt = (RectTransform)cdGo.transform;
                    cdrt.anchorMin = Vector2.zero; cdrt.anchorMax = Vector2.one;
                    cdrt.offsetMin = Vector2.zero; cdrt.offsetMax = Vector2.zero;
                    var cdImg = cdGo.GetComponent<Image>();
                    cdImg.color = new Color(0.02f, 0.03f, 0.07f, 0.78f);
                    cdImg.sprite = HudUiKit.WhiteSprite;
                    cdImg.type = Image.Type.Filled;
                    cdImg.fillMethod = Image.FillMethod.Radial360;
                    cdImg.fillOrigin = (int)Image.Origin360.Top;
                    cdImg.fillClockwise = false;
                    cdImg.fillAmount = 0f;
                    cdImg.raycastTarget = false;

                    var flGo = new GameObject("ReadyFlash", typeof(RectTransform), typeof(Image));
                    flGo.transform.SetParent(iconHost, false);
                    var flrt = (RectTransform)flGo.transform;
                    flrt.anchorMin = Vector2.zero; flrt.anchorMax = Vector2.one;
                    flrt.offsetMin = Vector2.zero; flrt.offsetMax = Vector2.zero;
                    var flImg = flGo.GetComponent<Image>();
                    flImg.color = new Color(ReadyFlashColor.r, ReadyFlashColor.g, ReadyFlashColor.b, 0f);
                    flImg.raycastTarget = false;

                    var glGo = new GameObject("HoverGlow", typeof(RectTransform), typeof(Image));
                    glGo.transform.SetParent(iconHost, false);
                    var glrt = (RectTransform)glGo.transform;
                    glrt.anchorMin = Vector2.zero; glrt.anchorMax = Vector2.one;
                    glrt.offsetMin = Vector2.zero; glrt.offsetMax = Vector2.zero;
                    var glImg = glGo.GetComponent<Image>();
                    glImg.color = new Color(0.55f, 0.90f, 1f, 0f);
                    glImg.raycastTarget = false;

                    var emptyGlyph = CreateLabel(iconHost, "EmptyPlus", "+", 22, FontStyle.Bold,
                        new Color(0.62f, 0.84f, 1f, 0f), TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

                    var lockGo = new GameObject("LockIcon", typeof(RectTransform), typeof(Image));
                    lockGo.transform.SetParent(iconHost, false);
                    var lockRt = (RectTransform)lockGo.transform;
                    lockRt.anchorMin = lockRt.anchorMax = new Vector2(0.5f, 0.58f);
                    lockRt.pivot = new Vector2(0.5f, 0.5f);
                    lockRt.sizeDelta = new Vector2(18f, 18f);
                    var lockImg = lockGo.GetComponent<Image>();
                    lockImg.sprite = HudUiKit.LockSprite;
                    lockImg.color = Color.white;
                    lockImg.raycastTarget = false;
                    lockImg.preserveAspect = true;
                    lockImg.enabled = false;

                    // Chip limpo de tecla (1..8) no canto superior esquerdo
                    var keyChip = CreatePanel(iconHost, "KeyChip", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                        new Vector2(2f, -2f), new Vector2(16f, 14f), new Color(0.02f, 0.04f, 0.09f, 0.86f));
                    var keyChipOl = keyChip.AddComponent<Outline>();
                    keyChipOl.effectColor = new Color(0.84f, 0.68f, 0.32f, 0.65f);
                    keyChipOl.effectDistance = new Vector2(0.8f, -0.8f);
                    CreateLabel(keyChip.transform, "Key", (i + 1).ToString(), 10, FontStyle.Bold,
                        new Color(1f, 0.92f, 0.58f), TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

                    var cost = CreateLabel(iconHost, "Cost", "", 10, FontStyle.Bold,
                        new Color(0.45f, 0.88f, 1f), TextAnchor.UpperRight, Vector2.zero, Vector2.one, new Vector2(18f, 0f), new Vector2(-3f, -2f));
                    cost.resizeTextForBestFit = true;
                    cost.resizeTextMinSize = 8;
                    cost.resizeTextMaxSize = 10;
                    var costOl = cost.gameObject.AddComponent<Outline>();
                    costOl.effectColor = new Color(0f, 0f, 0f, 0.94f);
                    costOl.effectDistance = new Vector2(1f, -1f);

                    var castTxt = CreateLabel(iconHost, "CastTime", "", 10, FontStyle.Bold,
                        new Color(1.00f, 0.86f, 0.48f), TextAnchor.LowerRight, Vector2.zero, Vector2.one, new Vector2(0f, 16f), new Vector2(-3f, 0f));
                    castTxt.resizeTextForBestFit = true;
                    castTxt.resizeTextMinSize = 8;
                    castTxt.resizeTextMaxSize = 10;
                    var castOl = castTxt.gameObject.AddComponent<Outline>();
                    castOl.effectColor = new Color(0f, 0f, 0f, 0.94f);
                    castOl.effectDistance = new Vector2(1f, -1f);

                    var cdTxt = CreateLabel(iconHost, "CdTxt", "", 13, FontStyle.Bold,
                        new Color(1f, 0.88f, 0.42f), TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

                    // Faixa inferior interna discreta com nome curto da skill (sem sobrar texto abaixo da prateleira)
                    var lblBand = CreatePanel(iconHost, "LblBand", new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                        Vector2.zero, new Vector2(0f, 15f), new Color(0.015f, 0.026f, 0.062f, 0.86f));
                    var lbl = CreateLabel(lblBand.transform, "Lbl", "", 10, FontStyle.Bold,
                        new Color(0.95f, 0.96f, 1f, 0.98f), TextAnchor.MiddleCenter,
                        Vector2.zero, Vector2.one, new Vector2(1f, 0f), new Vector2(-1f, 0f));
                    lbl.resizeTextForBestFit = true;
                    lbl.resizeTextMinSize = 8;
                    lbl.resizeTextMaxSize = 10;
                    lbl.horizontalOverflow = HorizontalWrapMode.Wrap;
                    lbl.verticalOverflow = VerticalWrapMode.Truncate;

                    // Overlays nativos para feedback AAA das 3 skills temporais (feixe diagonal, trava safira e moldura de recarga)
                    var tGleamGo = new GameObject("TemporalGleam", typeof(RectTransform), typeof(Image));
                    tGleamGo.transform.SetParent(iconHost, false);
                    var tGleamRt = (RectTransform)tGleamGo.transform;
                    tGleamRt.anchorMin = tGleamRt.anchorMax = new Vector2(0.5f, 0.5f);
                    tGleamRt.pivot = new Vector2(0.5f, 0.5f);
                    tGleamRt.sizeDelta = new Vector2(14f, 88f);
                    var tGleamImg = tGleamGo.GetComponent<Image>();
                    tGleamImg.color = new Color(1f, 1f, 1f, 0f);
                    tGleamImg.raycastTarget = false;

                    var tFrameGo = new GameObject("TemporalFrame", typeof(RectTransform), typeof(RawImage));
                    tFrameGo.transform.SetParent(slotGo.transform, false);
                    var tFrameRt = (RectTransform)tFrameGo.transform;
                    tFrameRt.anchorMin = Vector2.zero; tFrameRt.anchorMax = Vector2.one;
                    tFrameRt.offsetMin = new Vector2(-4f, -4f); tFrameRt.offsetMax = new Vector2(4f, 4f);
                    var tFrameImg = tFrameGo.GetComponent<RawImage>();
                    tFrameImg.color = new Color(1f, 1f, 1f, 0f);
                    tFrameImg.raycastTarget = false;

                    _slots.Add(new MiniSkillSlot
                    {
                        Icon = ico, CdFill = cdImg, CdText = cdTxt, Label = lbl, CostText = cost, CastText = castTxt,
                        Root = (RectTransform)slotGo.transform, Flash = flImg,
                        HoverGlow = glImg, EmptyGlyph = emptyGlyph, LockIcon = lockImg,
                        TemporalGleam = tGleamImg, TemporalFrame = tFrameImg
                    });
                }

                // Colar metálico dourado-ciano ligando o medalhão AUTO ATAQUE à extremidade esquerda da barra de skills
                var bridgeTex = Resources.Load<Texture2D>(HudUiKit.TexAutoAttackBridge);
                if (bridgeTex != null)
                {
                    var brGo = new GameObject("AutoAttackBridge", typeof(RectTransform), typeof(RawImage));
                    brGo.transform.SetParent(dock.transform, false);
                    var brRt = (RectTransform)brGo.transform;
                    brRt.anchorMin = brRt.anchorMax = new Vector2(0.5f, 0f);
                    brRt.pivot = new Vector2(1f, 0f);
                    brRt.anchoredPosition = new Vector2(-276f, 0f);
                    brRt.sizeDelta = new Vector2(72f, 74f);
                    var brRaw = brGo.GetComponent<RawImage>();
                    brRaw.texture = bridgeTex;
                    brRaw.color = Color.white;
                    brRaw.raycastTarget = false;
                }

                // Medalhão Esquerdo: host do AutoAttackToggleButton (Espada Cósmica com Fogo Tricolor AAA)
                var leftHostGo = new GameObject("LeftMedallionHost", typeof(RectTransform));
                leftHostGo.transform.SetParent(dock.transform, false);
                _leftMedallionHost = (RectTransform)leftHostGo.transform;
                _leftMedallionHost.anchorMin = _leftMedallionHost.anchorMax = new Vector2(0.5f, 0f);
                _leftMedallionHost.pivot = new Vector2(0.5f, 0.5f);
                _leftMedallionHost.anchoredPosition = new Vector2(-334f, 42f);
                _leftMedallionHost.sizeDelta = new Vector2(AutoAttackToggleButton.Size, AutoAttackToggleButton.Size);
            }

            // =========================================================================
            // CAMADA 2 (TOPO): Barras Hexagonais de Plasma Cósmico (HP esq. / MP dir.)
            // + Fenda de Raio Ouro-Ciano Crepitante + Micro-cápsula de Poder (CP)
            // =========================================================================
            float hexBarY = _showSkillSlots ? 132f : 68f;
            const float hexBarW = 348f;
            const float hexBarH = 64f;
            const float slashSeamOffset = 14.5f;

            _hpView = null;
            _mpView = null;
            BuildHexVitalBar(dock.transform, "HpHexBar", isHp: true,
                new Vector2(1f, 0f), new Vector2(slashSeamOffset, hexBarY), new Vector2(hexBarW, hexBarH),
                out _hpHexRect, out _hpHexFillImg, out _hpHexFallbackFill, out _hpHexFillMat, out _hpValueText);
            BuildHexVitalBar(dock.transform, "MpHexBar", isHp: false,
                new Vector2(0f, 0f), new Vector2(-slashSeamOffset, hexBarY), new Vector2(hexBarW, hexBarH),
                out _mpHexRect, out _mpHexFillImg, out _mpHexFallbackFill, out _mpHexFillMat, out _mpValueText);

            // Micro-cápsula discreta de Poder de Combate (CP) acoplada na base da baia central (entre G e V)
            var cpGo = new GameObject("CombatPowerPill", typeof(RectTransform));
            cpGo.transform.SetParent(dock.transform, false);
            var cpRt = (RectTransform)cpGo.transform;
            cpRt.anchorMin = cpRt.anchorMax = new Vector2(0.5f, 0f);
            cpRt.pivot = new Vector2(0.5f, 0.5f);
            cpRt.anchoredPosition = new Vector2(0f, _showSkillSlots ? 81f : 20f);
            cpRt.sizeDelta = new Vector2(74f, 16f);
            ApplyAnuPillBackdrop(cpGo, HudTopLeftLayout.AnuPillBadgeSprite, 16f);
            _dockCombatPowerText = CreateLabel(cpGo.transform, "CpValue", "✦ 0", 9, FontStyle.Bold,
                HudTopLeftLayout.AnuGoldBright, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            _dockCombatPowerText.horizontalOverflow = HorizontalWrapMode.Overflow;

            // Fenda de Raio Cósmico Ouro+Ciano dividindo diagonalmente HP e MP (clicável -> Atributos!)
            var riftGo = new GameObject("CenterLightningRift", typeof(RectTransform), typeof(Image));
            riftGo.transform.SetParent(dock.transform, false);
            _centerDiamondCrestRt = (RectTransform)riftGo.transform;
            _centerDiamondCrestRt.anchorMin = _centerDiamondCrestRt.anchorMax = new Vector2(0.5f, 0f);
            _centerDiamondCrestRt.pivot = new Vector2(0.5f, 0.5f);
            _centerDiamondCrestRt.anchoredPosition = new Vector2(0f, _showSkillSlots ? 160f : 96f);
            _centerDiamondCrestRt.sizeDelta = new Vector2(108f, 134f);

            _lightningRiftImg = riftGo.GetComponent<Image>();
            _lightningRiftImg.sprite = HudUiKit.WhiteSprite;
            _lightningRiftImg.color = Color.white;
            _lightningRiftImg.raycastTarget = true;
            var riftShader = Resources.Load<Shader>("Shaders/UI/UI_CosmicLightningRift")
                             ?? Shader.Find("UI/CosmicLightningRift");
            if (riftShader != null)
            {
                _lightningRiftMat = new Material(riftShader) { name = "PD_CosmicLightningRift_Inst" };
                _lightningRiftImg.material = _lightningRiftMat;
            }
            else
            {
                _lightningRiftImg.color = new Color(0.55f, 0.92f, 1f, 0f);
            }
            var riftBtn = riftGo.AddComponent<Button>();
            riftBtn.targetGraphic = _lightningRiftImg;
            riftBtn.transition = Selectable.Transition.None;
            riftBtn.onClick.AddListener(() => OpenCharacterModalTabFromDock(CharacterModalTab.Attributes));

            // Nível agora é exibido limpo no cabeçalho da barra de EXP (✦ NV. X · EXP), mantendo _dockLevelText nulo
            _dockLevelText = null;

            // =========================================================================
            // CAMADA 3 (MEIO — TRAPÉZIO DE POÇÕES R/T/G | RAIO | V/F4/I)
            // Posicionado após HP/MP e o raio na hierarquia para que o QuickPotionSelectMenu
            // (clique direito) abra sempre na frente das barras de HP/MP e da fenda.
            // =========================================================================
            var potionHostGo = new GameObject("UnifiedPotionHost", typeof(RectTransform));
            potionHostGo.transform.SetParent(dock.transform, false);
            _unifiedPotionHost = (RectTransform)potionHostGo.transform;
            _unifiedPotionHost.anchorMin = _unifiedPotionHost.anchorMax = new Vector2(0.5f, 0f);
            _unifiedPotionHost.pivot = new Vector2(0.5f, 0f);
            _unifiedPotionHost.anchoredPosition = new Vector2(0f, _showSkillSlots ? 70f : 12f);
            _unifiedPotionHost.sizeDelta = new Vector2(620f, 64f);

            var trapTex = Resources.Load<Texture2D>(HudUiKit.TexActionDockTrapezoid);
            if (trapTex != null)
            {
                var trapGo = new GameObject("PotionTrapezoidArt", typeof(RectTransform), typeof(RawImage));
                trapGo.transform.SetParent(_unifiedPotionHost, false);
                var trt = (RectTransform)trapGo.transform;
                trt.anchorMin = Vector2.zero;
                trt.anchorMax = Vector2.one;
                trt.offsetMin = Vector2.zero;
                trt.offsetMax = Vector2.zero;
                var traw = trapGo.GetComponent<RawImage>();
                traw.texture = trapTex;
                traw.color = new Color(1f, 1f, 1f, 0.96f);
                traw.raycastTarget = false;
            }

            // Garante que o micro-badge de CP fique legível à frente do trapézio (e atrás do QuickPotionSelectMenu)
            cpRt.SetParent(_unifiedPotionHost, false);
            cpRt.anchoredPosition = new Vector2(0f, _showSkillSlots ? 11f : 8f);
            cpRt.SetAsLastSibling();

            // Barra Lateral Cósmica AAA de EXP no canto inferior esquerdo (fora do dock central, com folga do medalhão)
            _expBarView = CosmicExpBarView.Build(root, _font);

            _castBarHud = PlayerCastBarHud.Build(_bottomDockRt, _font);
            BuildSkillTooltip(dock.transform);
        }

        private void BuildHexVitalBar(
            Transform parent,
            string name,
            bool isHp,
            Vector2 pivot,
            Vector2 anchoredPos,
            Vector2 size,
            out RectTransform barRt,
            out Image shaderFillImg,
            out Image fallbackFillImg,
            out Material instMat,
            out Text valueText)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            barRt = (RectTransform)go.transform;
            barRt.anchorMin = barRt.anchorMax = new Vector2(0.5f, 0f);
            barRt.pivot = pivot;
            barRt.anchoredPosition = anchoredPos;
            barRt.sizeDelta = size;

            // Fallback simples caso o shader não esteja disponível (ex.: headless)
            var fbGo = new GameObject("FallbackFill", typeof(RectTransform), typeof(Image));
            fbGo.transform.SetParent(barRt, false);
            var fbRt = (RectTransform)fbGo.transform;
            fbRt.anchorMin = Vector2.zero;
            fbRt.anchorMax = Vector2.one;
            fbRt.offsetMin = new Vector2(isHp ? 24f : 18f, 13f);
            fbRt.offsetMax = new Vector2(isHp ? -18f : -24f, -13f);
            fallbackFillImg = fbGo.GetComponent<Image>();
            fallbackFillImg.sprite = HudUiKit.WhiteSprite;
            fallbackFillImg.type = Image.Type.Filled;
            fallbackFillImg.fillMethod = Image.FillMethod.Horizontal;
            fallbackFillImg.fillOrigin = isHp ? 1 : 0;
            fallbackFillImg.fillAmount = 1f;
            fallbackFillImg.color = isHp ? new Color(0.84f, 0.08f, 0.16f, 0.94f) : new Color(0.10f, 0.44f, 0.94f, 0.94f);
            fallbackFillImg.raycastTarget = false;

            // Camada de Plasma Nebuloso Cósmico (UI/CosmicVitalHexPlasma)
            var fillGo = new GameObject("PlasmaFill", typeof(RectTransform), typeof(Image));
            fillGo.transform.SetParent(barRt, false);
            var fillRt = (RectTransform)fillGo.transform;
            fillRt.anchorMin = Vector2.zero;
            fillRt.anchorMax = Vector2.one;
            fillRt.offsetMin = Vector2.zero;
            fillRt.offsetMax = Vector2.zero;
            shaderFillImg = fillGo.GetComponent<Image>();
            shaderFillImg.sprite = HudUiKit.WhiteSprite;
            shaderFillImg.color = Color.white;
            shaderFillImg.raycastTarget = false;

            var sh = Resources.Load<Shader>("Shaders/UI/UI_CosmicVitalHexPlasma")
                     ?? Shader.Find("UI/CosmicVitalHexPlasma");
            if (sh != null)
            {
                instMat = new Material(sh) { name = isHp ? "PD_HpHexPlasma_Inst" : "PD_MpHexPlasma_Inst" };
                instMat.SetFloat("_Side", isHp ? 0f : 1f);
                instMat.SetFloat("_RectAspect", size.x / Mathf.Max(1f, size.y));
                if (isHp)
                {
                    instMat.SetColor("_LiquidDeep", new Color(0.26f, 0.01f, 0.05f, 1f));
                    instMat.SetColor("_LiquidColor", new Color(0.88f, 0.06f, 0.16f, 1f));
                    instMat.SetColor("_LiquidHi", new Color(1.00f, 0.48f, 0.56f, 1f));
                    instMat.SetColor("_GhostColor", new Color(1.00f, 0.78f, 0.46f, 0.72f));
                }
                else
                {
                    instMat.SetColor("_LiquidDeep", new Color(0.02f, 0.10f, 0.34f, 1f));
                    instMat.SetColor("_LiquidColor", new Color(0.08f, 0.42f, 0.96f, 1f));
                    instMat.SetColor("_LiquidHi", new Color(0.48f, 0.88f, 1.00f, 1f));
                    instMat.SetColor("_GhostColor", new Color(0.42f, 0.68f, 1.00f, 0.68f));
                }
                shaderFillImg.material = instMat;
                fallbackFillImg.enabled = false;
            }
            else
            {
                instMat = null;
                shaderFillImg.gameObject.SetActive(false);
            }

            // Moldura Hexagonal Metálica Ouro+Ciano sobre a cavidade de plasma
            var frameTex = Resources.Load<Texture2D>(isHp ? HudUiKit.TexVitalHexHpFrame : HudUiKit.TexVitalHexMpFrame);
            if (frameTex != null)
            {
                var frameGo = new GameObject("HexFrameArt", typeof(RectTransform), typeof(RawImage));
                frameGo.transform.SetParent(barRt, false);
                var frt = (RectTransform)frameGo.transform;
                frt.anchorMin = Vector2.zero;
                frt.anchorMax = Vector2.one;
                frt.offsetMin = Vector2.zero;
                frt.offsetMax = Vector2.zero;
                var fraw = frameGo.GetComponent<RawImage>();
                fraw.texture = frameTex;
                fraw.color = Color.white;
                fraw.raycastTarget = false;
            }

            // Numeração branca nítida centralizada na cavidade ("92 / 92" ou "20 / 20")
            valueText = CreateLabel(barRt, "ValueTxt", isHp ? "92 / 92" : "20 / 20", 17, FontStyle.Bold,
                Color.white, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one,
                new Vector2(isHp ? 32f : 26f, 10f), new Vector2(isHp ? -26f : -32f, -10f));
            if (PartyUiKit.TitleFont != null) valueText.font = PartyUiKit.TitleFont;
            var ol = valueText.gameObject.AddComponent<Outline>();
            ol.effectColor = new Color(0f, 0f, 0f, 0.88f);
            ol.effectDistance = new Vector2(1.2f, -1.2f);
        }

        private GameObject CreatePanel(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot,
            Vector2 anchoredPos, Vector2 sizeDelta, Color col)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = anchorMin; rt.anchorMax = anchorMax; rt.pivot = pivot;
            rt.anchoredPosition = anchoredPos; rt.sizeDelta = sizeDelta;
            go.GetComponent<Image>().color = col;
            go.GetComponent<Image>().raycastTarget = false;
            return go;
        }

        private Image CreateFill(Transform parent, Color col)
        {
            var go = new GameObject("Fill", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(1f, 1f); rt.offsetMax = new Vector2(-1f, -1f);
            var img = go.GetComponent<Image>();
            img.color = col;
            img.sprite = HudUiKit.WhiteSprite; // sem sprite o Filled ignora fillAmount e a barra fica sempre cheia
            img.type = Image.Type.Filled;
            img.fillMethod = Image.FillMethod.Horizontal;
            img.fillAmount = 1f;
            img.raycastTarget = false;
            return img;
        }

        private Text CreateLabel(Transform parent, string name, string text, int size, FontStyle style, Color col,
            TextAnchor align, Vector2 aMin, Vector2 aMax, Vector2 oMin, Vector2 oMax)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = aMin; rt.anchorMax = aMax; rt.offsetMin = oMin; rt.offsetMax = oMax;
            var t = go.AddComponent<Text>();
            t.font = _font;
            t.text = text;
            t.fontSize = size;
            t.fontStyle = style;
            t.color = col;
            t.alignment = align;
            t.raycastTarget = false;
            var sh = go.AddComponent<Shadow>();
            sh.effectColor = new Color(0f, 0f, 0f, 0.90f);
            sh.effectDistance = new Vector2(1f, -1f);
            return t;
        }
    }
}
