using System;
using System.Collections;
using System.Collections.Generic;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Dream;
using PlanetDiscover.Core.Loading;
using PlanetDiscover.Presentation.Input;
using UnityEngine;
using UnityEngine.UIElements;
using DreamTexKind = PlanetDiscover.Presentation.UI.DreamPreludeProceduralTextures.Kind;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Prelúdio cinematográfico AAA (cósmico/onírico) antes do carregamento do Mundo dos Sonhos:
    /// 1) Fade-out suave da cena atual até a escuridão total (durante o fade as texturas procedurais são geradas, 1 por frame);
    /// 2) "Dormindo" (7 idiomas) emerge sobre um cosmos vivo: nebulosas em camadas com domain-warp (índigo, violeta, dourado),
    ///    brilhos profundos à deriva, raios de luz com falloff macio, estrelas cintilantes com flare, partículas oníricas
    ///    espiralando para um portal de runas + geometria sagrada girando em sentidos opostos, vinheta e dolly-in de câmera;
    /// 3) Dissolve: o portal se expande com um clarão suave e tudo some até o preto absoluto, pronto para o loading por baixo.
    /// Tudo procedural (UI Toolkit + Texture2D gerada em runtime), sem imagens externas. Fluxo e durações preservados.
    /// </summary>
    public sealed class DreamSleepPreludeOverlay : MonoBehaviour
    {
        public const string StyleSheetResourcePath = "UI/DreamSleepPrelude";
        /// <summary>Acima de GlobalMapLoadingCanvas (32650) e abaixo do cursor celestial (32767).</summary>
        public const int OverlaySortingOrder = 32660;

        public const float FadeToBlackSeconds = 0.90f;
        public const float TitleHoldSeconds = 2.25f;
        public const float TitleDissolveSeconds = 0.55f;
        public const float VeilRevealSeconds = 0.50f;

        private const int StarCount = 150;
        private const int MoteCount = 64;
        private const int RayCount = 18;

        private sealed class TexBinding
        {
            public VisualElement Element;
            public DreamTexKind Kind;
            public bool Applied;
        }

        private GameObject _docGo;
        private UIDocument _document;
        private PanelSettings _panelSettings;
        private StyleSheet _sheet;
        private static Font s_titleFont;

        private VisualElement _root;
        private VisualElement _veil;
        private VisualElement _cosmos;
        private VisualElement _stage;

        private readonly List<TexBinding> _texBindings = new List<TexBinding>();

        private VisualElement[] _deepGlows;
        private Vector2[] _deepGlowOffsets;
        private VisualElement[] _nebula;
        private float[] _nebulaRot0;
        private float[] _nebulaSpin;

        private VisualElement _raysPivot;
        private VisualElement[] _rays;
        private float[] _rayPhase;
        private float[] _raySpeed;
        private float[] _rayAlpha;

        private VisualElement _portal;
        private VisualElement _portalHalo;
        private VisualElement _portalOuterRunes;
        private VisualElement _portalCore;
        private VisualElement _portalGeometry;
        private VisualElement _portalRunes;
        private VisualElement _portalFlash;

        private VisualElement[] _stars;
        private float[] _starPhase;
        private float[] _starSpeed;
        private float[] _starAlpha;

        private VisualElement[] _motes;
        private float[] _moteAngle0;
        private float[] _moteRadius0;
        private float[] _moteSpin;
        private float[] _moteDuration;
        private float[] _moteOffset;
        private float[] _moteAlpha;

        private VisualElement _topRule;
        private VisualElement _bottomRule;
        private VisualElement _wordStack;
        private Label _wordGlowOuter;
        private Label _wordGlowInner;
        private Label _wordMain;
        private Label _subtitle;

        private bool _built;

        public bool IsActive => _root != null && _root.style.display == DisplayStyle.Flex;
        public string LastDisplayedTitle { get; private set; } = "";
        public string LastDisplayedSubtitle { get; private set; } = "";

        /// <summary>
        /// Retorna true apenas ao ENTRAR no Mundo dos Sonhos (dream_errante / dream_lucido / dream_pesadelo),
        /// nunca ao acordar (dream_wake) nem em transições de outros planetas.
        /// </summary>
        public static bool IsDreamEntryMap(string mapId)
        {
            if (string.IsNullOrEmpty(mapId)) return false;
            return LoadingVideoRules.IsDreamMap(mapId) &&
                   !string.Equals(mapId.Trim(), DreamWorldRules.MapIdWake, StringComparison.OrdinalIgnoreCase);
        }

        private void OnDestroy()
        {
            CleanupDocument();
        }

        private void CleanupDocument()
        {
            if (_document != null && _document.rootVisualElement != null)
                UIInputBlocker.UnregisterPanelRoot(_document.rootVisualElement);
            if (_docGo != null)
            {
                if (Application.isPlaying) Destroy(_docGo);
                else DestroyImmediate(_docGo);
                _docGo = null;
                _document = null;
            }
            if (_panelSettings != null)
            {
                if (Application.isPlaying) Destroy(_panelSettings);
                else DestroyImmediate(_panelSettings);
                _panelSettings = null;
            }
            _texBindings.Clear();
            _root = null;
            _veil = null;
            _cosmos = null;
            _stage = null;
            _built = false;
        }

        public void EnsureBuilt()
        {
            if (_built && _root != null && _docGo != null)
                return;

            CleanupDocument();

            _docGo = new GameObject("DreamSleepPrelude_UIDoc");
            _docGo.transform.SetParent(transform, false);
            _docGo.SetActive(false);

            _document = _docGo.AddComponent<UIDocument>();
            var sharedPs = Resources.Load<PanelSettings>("UI/RuntimePanelSettings");
            _panelSettings = sharedPs != null
                ? Instantiate(sharedPs)
                : ScriptableObject.CreateInstance<PanelSettings>();
            if (_panelSettings.themeStyleSheet == null)
            {
                var defaultTheme = Resources.Load<ThemeStyleSheet>("UI/UnityDefaultRuntimeTheme");
                if (defaultTheme != null) _panelSettings.themeStyleSheet = defaultTheme;
            }
            _panelSettings.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            _panelSettings.referenceResolution = new Vector2Int(1920, 1080);
            _panelSettings.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
            _panelSettings.match = 0.5f;
            _panelSettings.sortingOrder = OverlaySortingOrder;
            _document.panelSettings = _panelSettings;
            _docGo.SetActive(true);

            var docRoot = _document.rootVisualElement;
            if (docRoot == null) return;

            docRoot.pickingMode = PickingMode.Ignore;
            docRoot.style.width = Length.Percent(100);
            docRoot.style.height = Length.Percent(100);

            if (_sheet == null)
                _sheet = Resources.Load<StyleSheet>(StyleSheetResourcePath);
            if (_sheet != null)
                docRoot.styleSheets.Add(_sheet);

            _root = new VisualElement { name = "DreamSleepPreludeRoot" };
            _root.AddToClassList("dream-prelude-root");
            _root.AddToClassList(CosmicThemeApplier.SkipClass);
            _root.AddToClassList(SolidTextBackdrop.SkipClass);
            _root.pickingMode = PickingMode.Position;
            _root.style.display = DisplayStyle.None;
            if (_sheet != null) _root.styleSheets.Add(_sheet);

            _veil = new VisualElement { name = "DreamSleepPreludeVeil", pickingMode = PickingMode.Position };
            _veil.AddToClassList("dream-prelude-veil");
            _root.Add(_veil);

            _cosmos = new VisualElement { name = "DreamSleepPreludeCosmos", pickingMode = PickingMode.Ignore };
            _cosmos.AddToClassList("dream-prelude-cosmos");
            _root.Add(_cosmos);
            BuildCosmos();

            BuildStage();
            _root.Add(_stage);

            docRoot.Add(_root);
            _built = true;
            ApplyReadyTextures();
        }

        // ------------------------------------------------------------------ construção do cosmos

        private static VisualElement CenterPivot(VisualElement parent, string name)
        {
            var e = new VisualElement { name = name, pickingMode = PickingMode.Ignore };
            e.style.position = Position.Absolute;
            e.style.left = Length.Percent(50);
            e.style.top = Length.Percent(50);
            e.style.width = 0f;
            e.style.height = 0f;
            parent.Add(e);
            return e;
        }

        private VisualElement Bind(VisualElement e, DreamTexKind kind, Color tint)
        {
            e.pickingMode = PickingMode.Ignore;
            e.style.backgroundSize = new BackgroundSize(Length.Percent(100), Length.Percent(100));
            e.style.unityBackgroundImageTintColor = tint;
            _texBindings.Add(new TexBinding { Element = e, Kind = kind });
            return e;
        }

        /// <summary>Sprite procedural centrado no pivô pai (o centro do sprite coincide com o pivô).</summary>
        private VisualElement CenteredSprite(VisualElement parent, DreamTexKind kind, float w, float h, Color tint)
        {
            var e = new VisualElement();
            e.style.position = Position.Absolute;
            e.style.left = -w * 0.5f;
            e.style.top = -h * 0.5f;
            e.style.width = w;
            e.style.height = h;
            parent.Add(e);
            return Bind(e, kind, tint);
        }

        private void BuildCosmos()
        {
            var rng = new System.Random(7741);
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);

            var back = CenterPivot(_cosmos, "DreamPreludeBackPivot");

            // Brilhos profundos (base de cor da cena).
            _deepGlowOffsets = new[] { new Vector2(0f, 0f), new Vector2(-280f, -120f), new Vector2(430f, 230f), new Vector2(380f, -300f), new Vector2(-520f, 280f) };
            float[] glowSize = { 2600f, 1500f, 1200f, 900f, 1000f };
            Color[] glowTint =
            {
                new Color(0.12f, 0.10f, 0.42f, 0.85f),
                new Color(0.42f, 0.16f, 0.70f, 0.55f),
                new Color(0.10f, 0.55f, 0.80f, 0.32f),
                new Color(0.95f, 0.70f, 0.38f, 0.16f),
                new Color(0.55f, 0.12f, 0.55f, 0.28f)
            };
            _deepGlows = new VisualElement[glowSize.Length];
            for (int i = 0; i < glowSize.Length; i++)
                _deepGlows[i] = CenteredSprite(back, DreamTexKind.SoftGlow, glowSize[i], glowSize[i], glowTint[i]);

            // Nebulosas em camadas (cores já embutidas na textura; tint controla a densidade).
            DreamTexKind[] nebKinds = { DreamTexKind.NebulaIndigo, DreamTexKind.NebulaViolet, DreamTexKind.NebulaGold };
            float[] nebSize = { 2700f, 2200f, 1700f };
            float[] nebAlpha = { 0.82f, 0.80f, 0.44f };
            _nebulaRot0 = new[] { 0f, 40f, 130f };
            _nebulaSpin = new[] { 0.9f, -1.3f, 2.0f };
            _nebula = new VisualElement[nebKinds.Length];
            for (int i = 0; i < nebKinds.Length; i++)
                _nebula[i] = CenteredSprite(back, nebKinds[i], nebSize[i], nebSize[i], new Color(1f, 1f, 1f, nebAlpha[i]));

            // Estrelas cintilantes.
            var starsLayer = new VisualElement { name = "DreamPreludeStars", pickingMode = PickingMode.Ignore };
            starsLayer.AddToClassList("dream-prelude-fill");
            _cosmos.Add(starsLayer);
            _stars = new VisualElement[StarCount];
            _starPhase = new float[StarCount];
            _starSpeed = new float[StarCount];
            _starAlpha = new float[StarCount];
            Color[] starTints =
            {
                new Color(0.86f, 0.92f, 1f), new Color(0.80f, 0.72f, 1f), new Color(1f, 0.88f, 0.62f), new Color(0.62f, 0.92f, 1f)
            };
            for (int i = 0; i < StarCount; i++)
            {
                float roll = R(0f, 1f);
                float size = roll < 0.78f ? R(6f, 13f) : (roll < 0.95f ? R(16f, 26f) : R(34f, 54f));
                var e = new VisualElement();
                e.style.position = Position.Absolute;
                e.style.left = Length.Percent(R(0f, 100f));
                e.style.top = Length.Percent(R(0f, 100f));
                e.style.width = size;
                e.style.height = size;
                e.style.marginLeft = -size * 0.5f;
                e.style.marginTop = -size * 0.5f;
                starsLayer.Add(e);
                Bind(e, DreamTexKind.StarFlare, starTints[rng.Next(starTints.Length)]);
                _stars[i] = e;
                _starPhase[i] = R(0f, 6.283f);
                _starSpeed[i] = R(0.8f, 3.4f);
                _starAlpha[i] = roll < 0.78f ? R(0.35f, 0.75f) : R(0.65f, 1f);
            }

            // Raios de luz com falloff macio, emanando do portal.
            _raysPivot = CenterPivot(_cosmos, "DreamPreludeRays");
            _rays = new VisualElement[RayCount];
            _rayPhase = new float[RayCount];
            _raySpeed = new float[RayCount];
            _rayAlpha = new float[RayCount];
            for (int i = 0; i < RayCount; i++)
            {
                var wrap = CenterPivot(_raysPivot, "DreamPreludeRayWrap");
                wrap.style.rotate = new Rotate(new Angle(i * (360f / RayCount) + R(-7f, 7f), AngleUnit.Degree));
                float w = R(80f, 170f), len = R(680f, 1080f);
                var ray = new VisualElement();
                ray.style.position = Position.Absolute;
                ray.style.left = -w * 0.5f;
                ray.style.top = -len;
                ray.style.width = w;
                ray.style.height = len;
                wrap.Add(ray);
                Color tint = (i % 3 == 0)
                    ? new Color(1f, 0.86f, 0.60f, 1f)
                    : (i % 3 == 1 ? new Color(0.72f, 0.62f, 1f, 1f) : new Color(0.55f, 0.88f, 1f, 1f));
                Bind(ray, DreamTexKind.Ray, tint);
                _rays[i] = ray;
                _rayPhase[i] = R(0f, 6.283f);
                _raySpeed[i] = R(0.5f, 1.4f);
                _rayAlpha[i] = R(0.10f, 0.26f);
            }

            // Portal: halo, anel de runas externo, núcleo, geometria sagrada e anel de runas dourado.
            _portal = CenterPivot(_cosmos, "DreamPreludePortal");
            _portalHalo = CenteredSprite(_portal, DreamTexKind.SoftGlow, 1000f, 1000f, new Color(0.55f, 0.35f, 1f, 0.50f));
            _portalOuterRunes = CenteredSprite(_portal, DreamTexKind.RuneRing, 1040f, 1040f, new Color(0.62f, 0.50f, 1f, 0.26f));
            _portalCore = CenteredSprite(_portal, DreamTexKind.SoftGlow, 440f, 440f, new Color(0.70f, 0.90f, 1f, 0.42f));
            _portalGeometry = CenteredSprite(_portal, DreamTexKind.SacredGeometry, 620f, 620f, new Color(0.45f, 0.88f, 1f, 0.70f));
            _portalRunes = CenteredSprite(_portal, DreamTexKind.RuneRing, 780f, 780f, new Color(1f, 0.84f, 0.52f, 0.85f));

            // Partículas oníricas espiralando para dentro do portal.
            var motesPivot = CenterPivot(_cosmos, "DreamPreludeMotes");
            _motes = new VisualElement[MoteCount];
            _moteAngle0 = new float[MoteCount];
            _moteRadius0 = new float[MoteCount];
            _moteSpin = new float[MoteCount];
            _moteDuration = new float[MoteCount];
            _moteOffset = new float[MoteCount];
            _moteAlpha = new float[MoteCount];
            Color[] moteTints =
            {
                new Color(0.78f, 0.62f, 1f, 1f), new Color(0.55f, 0.90f, 1f, 1f), new Color(1f, 0.86f, 0.58f, 1f), new Color(0.95f, 0.75f, 1f, 1f)
            };
            for (int i = 0; i < MoteCount; i++)
            {
                float s = R(7f, 20f);
                _motes[i] = CenteredSprite(motesPivot, DreamTexKind.SoftGlow, s, s, moteTints[rng.Next(moteTints.Length)]);
                _moteAngle0[i] = R(0f, 6.283f);
                _moteRadius0[i] = R(380f, 1000f);
                _moteSpin[i] = R(1.4f, 2.6f) * (i % 5 == 0 ? -1f : 1f);
                _moteDuration[i] = R(2.4f, 4.2f);
                _moteOffset[i] = R(0f, 1f);
                _moteAlpha[i] = R(0.55f, 1f);
            }

            // Sombra suave atrás do título (legibilidade sobre o portal).
            var shadePivot = CenterPivot(_cosmos, "DreamPreludeTitleShade");
            CenteredSprite(shadePivot, DreamTexKind.SoftGlow, 1150f, 380f, new Color(0.01f, 0f, 0.04f, 0.62f));

            // Clarão de transição (entrada/saída).
            var flashPivot = CenterPivot(_cosmos, "DreamPreludeFlash");
            _portalFlash = CenteredSprite(flashPivot, DreamTexKind.SoftGlow, 1500f, 1500f, new Color(0.86f, 0.78f, 1f, 1f));
            _portalFlash.style.opacity = 0f;

            // Vinheta cinematográfica.
            var vignette = new VisualElement { name = "DreamPreludeVignette" };
            vignette.AddToClassList("dream-prelude-fill");
            _cosmos.Add(vignette);
            Bind(vignette, DreamTexKind.Vignette, Color.white);
        }

        private void BuildStage()
        {
            _stage = new VisualElement { name = "DreamSleepPreludeStage", pickingMode = PickingMode.Ignore };
            _stage.AddToClassList("dream-prelude-stage");

            _topRule = new VisualElement { name = "DreamSleepRuleTop" };
            _topRule.AddToClassList("dream-prelude-filament");
            _topRule.AddToClassList("dream-prelude-filament--top");
            Bind(_topRule, DreamTexKind.Filament, new Color(1f, 0.86f, 0.58f, 0.95f));
            _stage.Add(_topRule);

            _wordStack = new VisualElement { pickingMode = PickingMode.Ignore };
            _wordStack.AddToClassList("dream-prelude-word-stack");

            _wordGlowOuter = new Label { name = "DreamSleepWordGlowOuter", pickingMode = PickingMode.Ignore };
            _wordGlowOuter.AddToClassList("dream-prelude-word-glow-outer");
            _wordGlowInner = new Label { name = "DreamSleepWordGlowInner", pickingMode = PickingMode.Ignore };
            _wordGlowInner.AddToClassList("dream-prelude-word-glow-inner");
            _wordMain = new Label { name = "DreamSleepWordMain", pickingMode = PickingMode.Ignore };
            _wordMain.AddToClassList("dream-prelude-word-main");

            _wordStack.Add(_wordGlowOuter);
            _wordStack.Add(_wordGlowInner);
            _wordStack.Add(_wordMain);
            _stage.Add(_wordStack);

            _bottomRule = new VisualElement { name = "DreamSleepRuleBottom" };
            _bottomRule.AddToClassList("dream-prelude-filament");
            _bottomRule.AddToClassList("dream-prelude-filament--bottom");
            Bind(_bottomRule, DreamTexKind.Filament, new Color(0.62f, 0.86f, 1f, 0.85f));
            _stage.Add(_bottomRule);

            _subtitle = new Label { name = "DreamSleepSubtitle", pickingMode = PickingMode.Ignore };
            _subtitle.AddToClassList("dream-prelude-subtitle");
            _stage.Add(_subtitle);
        }

        private void ApplyReadyTextures()
        {
            for (int i = 0; i < _texBindings.Count; i++)
            {
                var b = _texBindings[i];
                if (b.Applied || b.Element == null) continue;
                var tex = DreamPreludeProceduralTextures.Get(b.Kind);
                if (tex == null) continue;
                b.Element.style.backgroundImage = new StyleBackground(tex);
                b.Applied = true;
            }
        }

        // ------------------------------------------------------------------ conteúdo localizado

        public void ApplyLocalizedContent(GameLanguage lang)
        {
            EnsureBuilt();
            if (!_built) return;

            string title = LocalizationCatalog.GetDreamSleepingTitle(lang);
            string subtitle = LocalizationCatalog.GetDreamSleepingSubtitle(lang);
            LastDisplayedTitle = title;
            LastDisplayedSubtitle = subtitle;

            _wordGlowOuter.text = title;
            _wordGlowInner.text = title;
            _wordMain.text = title;
            _subtitle.text = subtitle;

            bool isArabic = lang == GameLanguage.AR;
            bool isChinese = lang == GameLanguage.CH;
            bool latin = !isArabic && !isChinese;

            // Cinzel Decorative (OFL) só para alfabeto latino; CH/AR usam a fonte padrão com fallback de glifos.
            if (latin && s_titleFont == null)
                s_titleFont = Resources.Load<Font>("Fonts/PlanetDiscoverCosmicTitle");
            Label[] typed = { _wordGlowOuter, _wordGlowInner, _wordMain, _subtitle };
            foreach (var l in typed)
            {
                if (latin && s_titleFont != null)
                {
                    l.style.unityFontDefinition = new StyleFontDefinition(FontDefinition.FromFont(s_titleFont));
                    l.style.unityFontStyleAndWeight = FontStyle.Normal;
                }
                else
                {
                    l.style.unityFontDefinition = new StyleFontDefinition(StyleKeyword.Null);
                    l.style.unityFontStyleAndWeight = FontStyle.Bold;
                }
            }

            // Árabe exige letter-spacing 0 para preservar ligaduras conectadas do alfabeto árabe.
            _subtitle.style.letterSpacing = isArabic ? 0f : (isChinese ? 6f : 5.5f);
        }

        // ------------------------------------------------------------------ sequência

        /// <summary>
        /// Executa a sequência completa ANTES do loading do Mundo dos Sonhos:
        /// 1) Fade-out suave até escuridão total;
        /// 2) Cosmos onírico + "Dormindo" (idioma ativo) respirando;
        /// 3) Dissolve com clarão do portal, terminando com o véu preto 100% opaco para revelar o loading por baixo.
        /// </summary>
        public IEnumerator PlayFadeOutAndSleepTitleRoutine(GameLanguage lang)
        {
            ApplyLocalizedContent(lang);
            if (!_built || _root == null) yield break;

            bool isArabic = lang == GameLanguage.AR;
            bool isChinese = lang == GameLanguage.CH;
            float spacingStart = isArabic ? 0f : (isChinese ? 6f : 2f);
            float spacingEnd = isArabic ? 0f : (isChinese ? 16f : 12f);

            _root.style.display = DisplayStyle.Flex;
            _veil.style.opacity = 0f;
            _stage.style.opacity = 0f;
            _cosmos.style.opacity = 0f;
            ApplyTitleFrame(spacingStart, 0f, 0f, 0f, 0f, 0f);

            // FASE 1: fade-out cinematográfico (ease-in-out) até o escuro; gera as texturas procedurais (1 por frame).
            float t = 0f;
            while (t < FadeToBlackSeconds)
            {
                t += Mathf.Min(Time.unscaledDeltaTime, 0.05f);
                float u = Mathf.Clamp01(t / FadeToBlackSeconds);
                _veil.style.opacity = u * u * (3f - 2f * u);
                if (DreamPreludeProceduralTextures.CreateNextMissing())
                    ApplyReadyTextures();
                yield return null;
            }
            _veil.style.opacity = 1f;
            DreamPreludeProceduralTextures.CreateAll();
            ApplyReadyTextures();

            // Breve pausa silenciosa no escuro absoluto antes do cosmos emergir.
            float darkPause = 0f;
            while (darkPause < 0.14f)
            {
                darkPause += Mathf.Min(Time.unscaledDeltaTime, 0.05f);
                yield return null;
            }

            // FASE 2: o cosmos onírico emerge (dolly-in) e o título respira.
            _stage.style.opacity = 1f;
            float elapsed = 0f;
            float holdT = 0f;
            while (holdT < TitleHoldSeconds)
            {
                float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
                holdT += dt;
                elapsed += dt;

                float entry = Mathf.Clamp01(holdT / 1.10f);
                float entryEase = 1f - Mathf.Pow(1f - entry, 3f);
                TickCosmos(elapsed, entryEase, entry, 0f);

                float u = Mathf.Clamp01(holdT / TitleHoldSeconds);
                float textIn = EaseOutCubic(Mathf.Clamp01((holdT - 0.30f) / 0.85f));
                float subIn = EaseOutCubic(Mathf.Clamp01((holdT - 0.75f) / 0.70f));
                float rules = EaseOutCubic(Mathf.Clamp01((holdT - 0.45f) / 0.90f));
                float tracking = Mathf.Lerp(spacingStart, spacingEnd, 1f - Mathf.Pow(1f - u, 2f));
                ApplyTitleFrame(tracking, elapsed, textIn, subIn, rules, 0f);
                yield return null;
            }

            // FASE 3: dissolve — o portal se expande com clarão suave e tudo some no preto absoluto.
            float outT = 0f;
            while (outT < TitleDissolveSeconds)
            {
                float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
                outT += dt;
                elapsed += dt;

                float u = Mathf.Clamp01(outT / TitleDissolveSeconds);
                float cosmosVis = 1f - Smooth01(Mathf.Clamp01((u - 0.20f) / 0.80f));
                TickCosmos(elapsed, cosmosVis, 1f, u);

                float textFade = 1f - Smooth01(u);
                ApplyTitleFrame(spacingEnd + (isArabic ? 0f : u * 5f), elapsed, textFade, textFade, 1f, u);
                yield return null;
            }

            _stage.style.opacity = 0f;
            _cosmos.style.opacity = 0f;
            _veil.style.opacity = 1f;
        }

        /// <summary>
        /// Após o vídeo de loading do Mundo dos Sonhos subir por baixo do véu preto,
        /// dissolve suavemente a escuridão revelando o loading já em movimento.
        /// </summary>
        public IEnumerator FadeOutBlackVeilRoutine(float duration = VeilRevealSeconds)
        {
            if (!_built || _root == null || _veil == null) yield break;
            float dur = Mathf.Max(0.10f, duration);
            float t = 0f;
            while (t < dur)
            {
                t += Mathf.Min(Time.unscaledDeltaTime, 0.05f);
                float u = Mathf.Clamp01(t / dur);
                _veil.style.opacity = 1f - u * u * (3f - 2f * u);
                yield return null;
            }
            ForceHideImmediate();
        }

        public void ForceHideImmediate()
        {
            if (_stage != null) _stage.style.opacity = 0f;
            if (_cosmos != null) _cosmos.style.opacity = 0f;
            if (_veil != null) _veil.style.opacity = 0f;
            if (_root != null) _root.style.display = DisplayStyle.None;
        }

        // ------------------------------------------------------------------ animação por frame

        private static float EaseOutCubic(float x) => 1f - Mathf.Pow(1f - x, 3f);
        private static float Smooth01(float x) => x * x * (3f - 2f * x);
        private static Scale Uniform(float s) => new Scale(new Vector3(s, s, 1f));
        private static Rotate Deg(float d) => new Rotate(new Angle(d, AngleUnit.Degree));

        /// <param name="t">tempo do cosmos (s)</param>
        /// <param name="visibility">opacidade global do cosmos</param>
        /// <param name="entry01">progresso linear da entrada (0..1)</param>
        /// <param name="exit01">progresso linear do dissolve (0..1)</param>
        private void TickCosmos(float t, float visibility, float entry01, float exit01)
        {
            if (_cosmos == null) return;

            float entryEase = EaseOutCubic(entry01);
            float exitIn = exit01 * exit01 * exit01;
            _cosmos.style.opacity = visibility;
            _cosmos.style.scale = Uniform(Mathf.Lerp(1.10f, 1.0f, entryEase) + 0.08f * exitIn);

            if (_deepGlows != null)
            {
                for (int i = 0; i < _deepGlows.Length; i++)
                {
                    Vector2 o = _deepGlowOffsets[i];
                    float dx = o.x + Mathf.Sin(t * 0.21f + i * 1.7f) * 46f;
                    float dy = o.y + Mathf.Cos(t * 0.17f + i * 2.3f) * 34f;
                    _deepGlows[i].style.translate = new Translate(dx, dy);
                    _deepGlows[i].style.opacity = 0.82f + 0.18f * Mathf.Sin(t * 0.9f + i * 1.3f);
                }
            }

            if (_nebula != null)
            {
                for (int i = 0; i < _nebula.Length; i++)
                {
                    _nebula[i].style.rotate = Deg(_nebulaRot0[i] + _nebulaSpin[i] * t * 6f);
                    _nebula[i].style.scale = Uniform(1f + 0.04f * Mathf.Sin(t * 0.45f + i * 1.9f) + 0.10f * exitIn);
                    _nebula[i].style.translate = new Translate(Mathf.Sin(t * 0.13f + i) * 60f, Mathf.Cos(t * 0.11f + i * 2f) * 40f);
                }
            }

            if (_raysPivot != null)
            {
                _raysPivot.style.rotate = Deg(t * 4.0f);
                _raysPivot.style.scale = Uniform(Mathf.Lerp(0.55f, 1f, entryEase) * (1f + 0.30f * exitIn));
                for (int i = 0; i < _rays.Length; i++)
                {
                    float fl = 0.5f + 0.5f * Mathf.Sin(t * _raySpeed[i] + _rayPhase[i]);
                    _rays[i].style.opacity = _rayAlpha[i] * (0.45f + 0.55f * fl) * (1f - exit01 * 0.6f);
                }
            }

            if (_portal != null)
            {
                float breathe = 1f + 0.018f * Mathf.Sin(t * 1.7f);
                _portal.style.scale = Uniform(Mathf.Lerp(0.80f, 1f, entryEase) * breathe * (1f + 0.50f * exitIn));
                _portal.style.rotate = Deg(Mathf.Lerp(-18f, 0f, entryEase));
                _portalGeometry.style.rotate = Deg(t * 7f);
                _portalRunes.style.rotate = Deg(-t * 4.5f);
                _portalOuterRunes.style.rotate = Deg(t * 2.2f + 9f);
                _portalCore.style.opacity = 0.72f + 0.28f * Mathf.Sin(t * 2.3f);
                _portalHalo.style.opacity = 0.80f + 0.20f * Mathf.Sin(t * 1.3f + 1f);
                _portalRunes.style.opacity = 0.82f + 0.18f * Mathf.Sin(t * 1.1f + 0.4f);
            }

            if (_portalFlash != null)
            {
                float entryFlash = Mathf.Sin(Mathf.PI * Mathf.Clamp01(entry01 * 1.4f)) * 0.22f * (entry01 < 1f ? 1f : 0f);
                float exitFlash = Mathf.Sin(Mathf.PI * Mathf.Clamp01(exit01 * 1.5f)) * 0.55f;
                float f = Mathf.Max(entryFlash, exitFlash);
                _portalFlash.style.opacity = f;
                _portalFlash.style.scale = Uniform(0.6f + 0.6f * exit01 + 0.2f * entry01);
            }

            if (_stars != null)
            {
                for (int i = 0; i < _stars.Length; i++)
                {
                    float tw = 0.5f + 0.5f * Mathf.Sin(t * _starSpeed[i] + _starPhase[i]);
                    _stars[i].style.opacity = _starAlpha[i] * (0.30f + 0.70f * tw * tw);
                }
            }

            if (_motes != null)
            {
                for (int i = 0; i < _motes.Length; i++)
                {
                    float life = t / _moteDuration[i] + _moteOffset[i];
                    life -= Mathf.Floor(life);
                    float inward = 1f - Mathf.Pow(1f - life, 1.6f);
                    float radius = Mathf.Lerp(_moteRadius0[i], 60f, inward) * (1f + 0.6f * exitIn);
                    float ang = _moteAngle0[i] + _moteSpin[i] * life;
                    _motes[i].style.translate = new Translate(Mathf.Cos(ang) * radius, Mathf.Sin(ang) * radius * 0.62f);
                    float a = Mathf.Sin(Mathf.PI * life);
                    _motes[i].style.opacity = _moteAlpha[i] * a;
                    _motes[i].style.scale = Uniform(Mathf.Lerp(1.15f, 0.45f, life));
                }
            }
        }

        private void ApplyTitleFrame(float letterSpacingPx, float elapsed, float textIn, float subIn, float rules01, float exit01)
        {
            float breath = 0.5f + 0.5f * Mathf.Sin(elapsed * 2.1f);
            float baseScale = Mathf.Lerp(0.94f, 1f, textIn) + 0.012f * breath + 0.06f * exit01;
            float rise = (1f - textIn) * 16f - exit01 * 10f;

            if (_wordStack != null)
            {
                _wordStack.style.opacity = textIn;
                _wordStack.style.translate = new Translate(0f, rise);
            }
            if (_wordMain != null)
            {
                _wordMain.style.letterSpacing = letterSpacingPx;
                _wordMain.style.scale = Uniform(baseScale);
            }
            if (_wordGlowInner != null)
            {
                float s = baseScale * (1.01f + 0.015f * Mathf.Sin(elapsed * 2.7f + 0.8f));
                _wordGlowInner.style.letterSpacing = letterSpacingPx;
                _wordGlowInner.style.scale = Uniform(s);
                _wordGlowInner.style.opacity = 0.40f + 0.35f * breath;
            }
            if (_wordGlowOuter != null)
            {
                float s = baseScale * (1.035f + 0.03f * breath);
                _wordGlowOuter.style.letterSpacing = letterSpacingPx;
                _wordGlowOuter.style.scale = Uniform(s);
                _wordGlowOuter.style.opacity = 0.30f + 0.30f * (1f - breath);
            }
            if (_subtitle != null)
            {
                _subtitle.style.opacity = subIn * (0.82f + 0.18f * breath);
                _subtitle.style.translate = new Translate(0f, (1f - subIn) * 10f);
            }
            float rs = Mathf.Max(0.0001f, rules01);
            if (_topRule != null)
            {
                _topRule.style.scale = new Scale(new Vector3(rs, 1f, 1f));
                _topRule.style.opacity = rules01 * textIn * (0.75f + 0.25f * breath);
            }
            if (_bottomRule != null)
            {
                _bottomRule.style.scale = new Scale(new Vector3(rs * 0.78f, 1f, 1f));
                _bottomRule.style.opacity = rules01 * subIn * (0.70f + 0.30f * (1f - breath));
            }
        }
    }
}
