using System;
using System.Collections;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Dream;
using PlanetDiscover.Core.Loading;
using PlanetDiscover.Presentation.Input;
using UnityEngine;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Prelúdio cinematográfico AAA antes do carregamento do Mundo dos Sonhos:
    /// 1) Fade-out suave da cena atual até ficar completamente escuro (#020309);
    /// 2) Revelação do texto "Dormindo" traduzido nos 7 idiomas oficiais (BR, EN, PT, FR, AL, CH, AR)
    ///    com efeito CSS/USS multi-camada + atmosfera celestial Painter2D (anéis lunares, névoa e poeira estelar);
    /// 3) Dissolve suave do texto mantendo a escuridão absoluta enquanto a tela de loading do Mundo dos Sonhos
    ///    sobe por baixo, seguida por crossfade limpo do véu preto para o vídeo de loading.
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

        private GameObject _docGo;
        private UIDocument _document;
        private PanelSettings _panelSettings;
        private StyleSheet _sheet;

        private VisualElement _root;
        private VisualElement _veil;
        private VisualElement _vfxLayer;
        private VisualElement _stage;
        private VisualElement _starGlyph;
        private VisualElement _topRule;
        private VisualElement _bottomRule;
        private Label _wordGlowOuter;
        private Label _wordGlowInner;
        private Label _wordMain;
        private Label[] _dots;
        private Label _subtitle;

        private bool _built;
        private float _vfxElapsed;
        private float _vfxVisibility;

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
            _root = null;
            _veil = null;
            _vfxLayer = null;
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

            _vfxLayer = new VisualElement { name = "DreamSleepPreludeVfx", pickingMode = PickingMode.Ignore };
            _vfxLayer.AddToClassList("dream-prelude-vfx");
            _vfxLayer.generateVisualContent += ctx =>
            {
                if (_vfxVisibility <= 0.005f) return;
                NextGenUpgradeCssVfx.PaintDreamSleepPreludeVfx(ctx.painter2D, _vfxLayer.contentRect, _vfxElapsed, _vfxVisibility);
            };
            _root.Add(_vfxLayer);

            _stage = new VisualElement { name = "DreamSleepPreludeStage", pickingMode = PickingMode.Ignore };
            _stage.AddToClassList("dream-prelude-stage");

            _starGlyph = CosmicUi.CosmicOurosIcon(44f, "dream_prelude_ouros_emblem");
            _starGlyph.AddToClassList("dream-prelude-star");
            _stage.Add(_starGlyph);

            _topRule = BuildFilamentRule("dream-prelude-rule-host--top", out var topHost);
            _stage.Add(topHost);

            var wordStack = new VisualElement { pickingMode = PickingMode.Ignore };
            wordStack.AddToClassList("dream-prelude-word-stack");

            _wordGlowOuter = new Label { name = "DreamSleepWordGlowOuter", pickingMode = PickingMode.Ignore };
            _wordGlowOuter.AddToClassList("dream-prelude-word-glow-outer");
            _wordGlowInner = new Label { name = "DreamSleepWordGlowInner", pickingMode = PickingMode.Ignore };
            _wordGlowInner.AddToClassList("dream-prelude-word-glow-inner");
            _wordMain = new Label { name = "DreamSleepWordMain", pickingMode = PickingMode.Ignore };
            _wordMain.AddToClassList("dream-prelude-word-main");

            wordStack.Add(_wordGlowOuter);
            wordStack.Add(_wordGlowInner);
            wordStack.Add(_wordMain);
            _stage.Add(wordStack);

            var dotsRow = new VisualElement { pickingMode = PickingMode.Ignore };
            dotsRow.AddToClassList("dream-prelude-dots-row");
            _dots = new Label[3];
            for (int i = 0; i < 3; i++)
            {
                var d = new Label("◆") { pickingMode = PickingMode.Ignore };
                d.AddToClassList("dream-prelude-dot");
                dotsRow.Add(d);
                _dots[i] = d;
            }
            _stage.Add(dotsRow);

            _bottomRule = BuildFilamentRule("dream-prelude-rule-host--bottom", out var bottomHost);
            _stage.Add(bottomHost);

            _subtitle = new Label { name = "DreamSleepSubtitle", pickingMode = PickingMode.Ignore };
            _subtitle.AddToClassList("dream-prelude-subtitle");
            _stage.Add(_subtitle);

            _root.Add(_stage);
            docRoot.Add(_root);
            _built = true;
        }

        private static VisualElement BuildFilamentRule(string hostModifier, out VisualElement host)
        {
            host = new VisualElement { pickingMode = PickingMode.Ignore };
            host.AddToClassList("dream-prelude-rule-host");
            host.AddToClassList(hostModifier);

            var rule = new VisualElement { pickingMode = PickingMode.Ignore };
            rule.AddToClassList("dream-prelude-rule");

            var s1 = new VisualElement { pickingMode = PickingMode.Ignore }; s1.AddToClassList("dream-prelude-rule-side");
            var m1 = new VisualElement { pickingMode = PickingMode.Ignore }; m1.AddToClassList("dream-prelude-rule-mid");
            var core = new VisualElement { pickingMode = PickingMode.Ignore }; core.AddToClassList("dream-prelude-rule-core");
            var m2 = new VisualElement { pickingMode = PickingMode.Ignore }; m2.AddToClassList("dream-prelude-rule-mid");
            var s2 = new VisualElement { pickingMode = PickingMode.Ignore }; s2.AddToClassList("dream-prelude-rule-side");

            rule.Add(s1);
            rule.Add(m1);
            rule.Add(core);
            rule.Add(m2);
            rule.Add(s2);
            host.Add(rule);
            return rule;
        }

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

            // Árabe exige letter-spacing 0 para preservar ligaduras conectadas do alfabeto árabe.
            bool isArabic = lang == GameLanguage.AR;
            if (isArabic)
            {
                _subtitle.style.letterSpacing = 0f;
            }
            else
            {
                _subtitle.style.letterSpacing = lang == GameLanguage.CH ? 5f : 3.4f;
            }
        }

        /// <summary>
        /// Executa a sequência completa ANTES do loading do Mundo dos Sonhos:
        /// 1) Fade-out suave até escuridão total;
        /// 2) Texto "Dormindo" (no idioma ativo) com efeito CSS/Painter2D AAA respirando na escuridão;
        /// 3) Dissolve suave do texto mantendo o véu preto 100% opaco pronto para revelar o loading por baixo.
        /// </summary>
        public IEnumerator PlayFadeOutAndSleepTitleRoutine(GameLanguage lang)
        {
            ApplyLocalizedContent(lang);
            if (!_built || _root == null) yield break;

            bool isArabic = lang == GameLanguage.AR;
            bool isChinese = lang == GameLanguage.CH;
            float spacingStart = isArabic ? 0f : (isChinese ? 6f : 5f);
            float spacingEnd = isArabic ? 0f : (isChinese ? 16f : 17f);

            _root.style.display = DisplayStyle.Flex;
            _veil.style.opacity = 0f;
            _stage.style.opacity = 0f;
            _vfxElapsed = 0f;
            _vfxVisibility = 0f;
            SetRuleWidth(0f);
            ApplyTypographyFrame(spacingStart, 0.93f, 0f, 0f);
            _vfxLayer?.MarkDirtyRepaint();

            // FASE 1: Fade-out suave até ficar completamente escuro
            float t = 0f;
            while (t < FadeToBlackSeconds)
            {
                t += Mathf.Min(Time.unscaledDeltaTime, 0.05f);
                float u = Mathf.Clamp01(t / FadeToBlackSeconds);
                float smooth = u * u * (3f - 2f * u);
                _veil.style.opacity = smooth;
                yield return null;
            }
            _veil.style.opacity = 1f;

            // Breve pausa silenciosa no escuro absoluto (0.14s) antes do texto emergir
            float darkPause = 0f;
            while (darkPause < 0.14f)
            {
                darkPause += Mathf.Min(Time.unscaledDeltaTime, 0.05f);
                yield return null;
            }

            // FASE 2: Revelação AAA do texto "Dormindo" com efeito CSS + Painter2D na escuridão
            float holdT = 0f;
            while (holdT < TitleHoldSeconds)
            {
                float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
                holdT += dt;
                _vfxElapsed += dt;

                float u = Mathf.Clamp01(holdT / TitleHoldSeconds);
                float inT = Mathf.Clamp01(holdT / 0.72f);
                float inEase = 1f - Mathf.Pow(1f - inT, 3f);

                _stage.style.opacity = inEase;
                _vfxVisibility = inEase;
                SetRuleWidth(Mathf.Lerp(0f, 440f, inEase));

                float tracking = Mathf.Lerp(spacingStart, spacingEnd, 1f - Mathf.Pow(1f - u, 2f));
                float scale = Mathf.Lerp(0.93f, 1.035f, u);
                ApplyTypographyFrame(tracking, scale, _vfxElapsed, inEase);
                _vfxLayer?.MarkDirtyRepaint();
                yield return null;
            }

            // FASE 3: Dissolve suave do texto, mantendo a tela 100% escura para entrada do loading
            float outT = 0f;
            while (outT < TitleDissolveSeconds)
            {
                float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
                outT += dt;
                _vfxElapsed += dt;

                float u = Mathf.Clamp01(outT / TitleDissolveSeconds);
                float fade = 1f - (u * u * (3f - 2f * u));

                _stage.style.opacity = fade;
                _vfxVisibility = fade;
                SetRuleWidth(Mathf.Lerp(440f, 220f, u));
                ApplyTypographyFrame(spacingEnd + (isArabic ? 0f : u * 4f), Mathf.Lerp(1.035f, 1.06f, u), _vfxElapsed, fade);
                _vfxLayer?.MarkDirtyRepaint();
                yield return null;
            }

            _stage.style.opacity = 0f;
            _vfxVisibility = 0f;
            _veil.style.opacity = 1f;
            _vfxLayer?.MarkDirtyRepaint();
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
                float smooth = u * u * (3f - 2f * u);
                _veil.style.opacity = 1f - smooth;
                yield return null;
            }
            ForceHideImmediate();
        }

        public void ForceHideImmediate()
        {
            _vfxVisibility = 0f;
            if (_stage != null) _stage.style.opacity = 0f;
            if (_veil != null) _veil.style.opacity = 0f;
            if (_root != null) _root.style.display = DisplayStyle.None;
            _vfxLayer?.MarkDirtyRepaint();
        }

        private void SetRuleWidth(float widthPx)
        {
            if (_topRule != null) _topRule.style.width = widthPx;
            if (_bottomRule != null) _bottomRule.style.width = widthPx * 0.78f;
        }

        private void ApplyTypographyFrame(float letterSpacingPx, float scale, float elapsed, float visibility)
        {
            float breath = 0.5f + 0.5f * Mathf.Sin(elapsed * 2.1f);
            float outerScale = scale * (1.03f + 0.025f * breath);
            float innerScale = scale * (1.01f + 0.015f * Mathf.Sin(elapsed * 2.7f + 0.8f));

            if (_wordMain != null)
            {
                _wordMain.style.letterSpacing = letterSpacingPx;
                _wordMain.style.scale = new Scale(new Vector3(scale, scale, 1f));
            }
            if (_wordGlowInner != null)
            {
                _wordGlowInner.style.letterSpacing = letterSpacingPx;
                _wordGlowInner.style.scale = new Scale(new Vector3(innerScale, innerScale, 1f));
                _wordGlowInner.style.opacity = (0.36f + 0.28f * breath) * visibility;
            }
            if (_wordGlowOuter != null)
            {
                _wordGlowOuter.style.letterSpacing = letterSpacingPx;
                _wordGlowOuter.style.scale = new Scale(new Vector3(outerScale, outerScale, 1f));
                _wordGlowOuter.style.opacity = (0.24f + 0.24f * (1f - breath)) * visibility;
            }
            if (_starGlyph != null)
            {
                float starScale = 0.92f + 0.16f * breath;
                _starGlyph.style.scale = new Scale(new Vector3(starScale, starScale, 1f));
                _starGlyph.style.opacity = (0.72f + 0.28f * breath) * visibility;
            }
            if (_dots != null)
            {
                for (int i = 0; i < _dots.Length; i++)
                {
                    if (_dots[i] == null) continue;
                    float wave = 0.5f + 0.5f * Mathf.Sin(elapsed * 3.0f - i * 0.95f);
                    float dScale = 0.85f + 0.30f * wave;
                    _dots[i].style.opacity = (0.22f + 0.78f * wave) * visibility;
                    _dots[i].style.scale = new Scale(new Vector3(dScale, dScale, 1f));
                }
            }
        }
    }
}
