using System;
using PlanetDiscover.Backend;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Presentation.UI;
using UnityEngine;
using UnityEngine.UI;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Overlay Cinematográfico em Câmera Lenta (Time.timeScale = 0.25×) com Contagem Regressiva de 7,0s Reais
    /// e Faixa de Evacuação de 2 min (120s) no Cenário C:
    /// - Visual AAA Cosmic Obsidian + Aro Neon Duplo + Brilho Cinético nos textos e no balão de diálogo.
    /// - Ambas as escolhas usam a MESMA cor neutra nobre (sem verde/vermelho para não entregar spoiler moral).
    /// - 100% localizado em PT-BR e EN sem vazamento misto de idiomas.
    /// </summary>
    public sealed class CenarioCSlowMoDilemmaOverlay : MonoBehaviour
    {
        /// <summary>Cor unificada neutra usada em TODAS as escolhas do dilema (sem verde/vermelho).</summary>
        public static readonly Color UnifiedChoiceFillColor = new Color(0.055f, 0.078f, 0.140f, 0.94f);
        public static readonly Color UnifiedChoiceHoverColor = new Color(0.115f, 0.165f, 0.275f, 0.98f);
        public static readonly Color UnifiedChoicePressedColor = new Color(0.175f, 0.245f, 0.380f, 1.00f);
        public static readonly Color UnifiedChoiceBorderColor = new Color(0.56f, 0.78f, 0.98f, 0.82f);

        private GameSession _session;
        private Canvas _canvas;
        private RectTransform _panelRt;
        private CanvasGroup _panelGroup;
        private Image _panelGlowRim;
        private Text _timerText;
        private RectTransform _timerRt;
        private Image _timerFill;
        private RectTransform _timerShimmerRt;
        private Text _statusText;
        private Text _badgeText;
        private bool _active;
        private float _openAnim;
        private float _savedTimeScale = 1f;
        private Action<CenarioCDilemmaChoice> _onResolved;
        private Action _onTimedOutDeath;

        // HUD persistente da contagem regressiva de 2 min (120s) após conversar com O Anão
        private Canvas _evacCanvas;
        private GameObject _evacBannerGo;
        private CanvasGroup _evacGroup;
        private Image _evacGlowRim;
        private Text _evacBadgeText;
        private Text _evacTimerText;
        private RectTransform _evacTimerRt;
        private Text _evacSubtitleText;
        private Image _evacBarFill;
        private RectTransform _evacShimmerRt;
        private static readonly Color PausedCyanColor = new Color32(0x5C, 0xE4, 0xFF, 0xFF);
        private static readonly Color PausedGoldColor = new Color32(0xF2, 0xCE, 0x74, 0xFF);
        private static Font _cachedEvacCjkFont;
        private static Font _cachedEvacArabicFont;

        private const float EvacBannerPreferredWidth = 730f;
        private const float EvacBannerHeight = 114f;
        private const float EvacBannerTopOffsetY = -14f;

        private bool _evacHudShown;
        private Font _activeEvacFont;
        private float _evacFade;
        private RectTransform _evacBannerRt;
        private RectTransform _evacPillRt;
        private RectTransform _evacBarBgRt;
        private float _lastEvacCanvasW = -1f;
        private float _lastEvacRightInset = -1f;

        public static bool IsAnyEvacuationHudVisible { get; private set; }
        public bool IsActive => _active;
        public bool IsEvacuationHudVisible => _evacBannerGo != null && _evacBannerGo.activeSelf;

        private string L(string pt) => LocalizationCatalog.TranslateText(pt, _session != null ? _session.ActiveLanguage : GameSettingsManager.CurrentLanguage);

        public void BeginSlowMoDecision(
            GameSession session,
            Action<CenarioCDilemmaChoice> onResolved = null,
            Action onTimedOutDeath = null)
        {
            if (session == null) return;
            _session = session;
            _onResolved = onResolved;
            _onTimedOutDeath = onTimedOutDeath;
            EnsureUi();

            // Se o dilema abrir no meio de um hit-stop (0,04×), encerra o hit-stop antes de salvar a escala;
            // senão o jogo voltava em 0,04× (quase congelado) ao fechar o dilema.
            HD2DCameraRig.CancelGlobalHitStop();
            _savedTimeScale = Time.timeScale > 0.05f ? Time.timeScale : 1f;
            Time.timeScale = KharDunCenarioCBossDilemmaState.SlowMotionTimeScale; // 0.25× câmera lenta!
            _active = true;
            _openAnim = 0f;
            _canvas.gameObject.SetActive(true);
            if (_badgeText != null) _badgeText.text = L("✦  DECISÃO CRÍTICA  ✦");
            if (_statusText != null) _statusText.text = L("A CAVERNA ESTÁ DESMORONANDO! O QUE VOCÊ VAI FAZER?");
            UpdateTimerVisuals(KharDunCenarioCBossDilemmaState.DecisionTimeLimitSeconds);
        }

        /// <summary>Formata o cronômetro de evacuação (ex.: 02:00, 01:45, ou 00:08.4 nos últimos 10 segundos).</summary>
        public static string FormatCountdownTimer(float remainingSeconds)
        {
            float clamped = Mathf.Max(0f, remainingSeconds);
            if (clamped < 10f)
                return $"00:{clamped:00.0}";
            int total = Mathf.CeilToInt(clamped);
            int mins = total / 60;
            int secs = total % 60;
            return $"{mins:00}:{secs:00}";
        }

        /// <summary>
        /// Exibe/atualiza a faixa cósmica de emergência no topo da tela durante a fuga de 2 minutos da caverna.
        /// </summary>
        public void UpdateEvacuationCountdownHud(bool active, float remainingSeconds, bool awaitingDwarfTalk = false, bool paused = false)
        {
            if (!active)
            {
                _evacFade = 0f;
                if (_evacBannerGo != null && _evacBannerGo.activeSelf)
                    _evacBannerGo.SetActive(false);
                ClearEvacuationHudVisibility();
                return;
            }

            EnsureEvacuationHud();
            bool justShown = !_evacBannerGo.activeSelf;
            if (justShown)
            {
                _evacBannerGo.SetActive(true);
                _evacFade = 0f;
            }
            RefreshEvacuationBannerSafeArea(force: justShown);
            _evacHudShown = true;
            IsAnyEvacuationHudVisible = true;

            _evacFade = Mathf.MoveTowards(_evacFade, 1f, Time.unscaledDeltaTime * 4.5f);
            if (_evacGroup != null) _evacGroup.alpha = _evacFade;

            GameLanguage lang = GameSettingsManager.CurrentLanguage;
            ApplyEvacuationFont(lang);

            float clamped = Mathf.Clamp(remainingSeconds, 0f, KharDunCenarioCBossDilemmaState.EvacuationEscapeTimeLimitSeconds);
            float ratio = Mathf.Clamp01(clamped / KharDunCenarioCBossDilemmaState.EvacuationEscapeTimeLimitSeconds);
            string formatted = FormatCountdownTimer(clamped);

            if (paused)
            {
                string pausedKicker = KoorDwarfEvacuationDialogueCatalog.GetPausedBadgeLabel(lang);
                if (_evacBadgeText != null)
                {
                    _evacBadgeText.text = FormatEvacBadge(pausedKicker, lang);
                    _evacBadgeText.color = PausedCyanColor;
                }

                if (_evacTimerText != null)
                {
                    _evacTimerText.text = KoorDwarfEvacuationDialogueCatalog.GetEvacuationBannerTitle(lang, formatted, paused: true);
                    _evacTimerText.color = PausedGoldColor;
                }

                if (_evacTimerRt != null)
                    _evacTimerRt.localScale = Vector3.one;

                if (_evacSubtitleText != null)
                {
                    _evacSubtitleText.text = KoorDwarfEvacuationDialogueCatalog.GetPausedBannerSubtitle(lang);
                    _evacSubtitleText.color = Color.Lerp(CosmicTheme.TextBody, PausedCyanColor, 0.25f);
                }

                if (_evacBarFill != null)
                {
                    _evacBarFill.fillAmount = ratio;
                    _evacBarFill.color = Color.Lerp(PausedCyanColor, PausedGoldColor, 0.35f);
                }

                if (_evacGlowRim != null)
                {
                    Color pausedRim = Color.Lerp(PausedCyanColor, PausedGoldColor, 0.28f);
                    _evacGlowRim.color = new Color(pausedRim.r, pausedRim.g, pausedRim.b, 0.50f);
                }

                if (_evacShimmerRt != null && _evacShimmerRt.gameObject.activeSelf)
                    _evacShimmerRt.gameObject.SetActive(false);

                return;
            }

            bool critical = clamped <= 15f;
            float t = Time.unscaledTime;
            float pulse = 0.5f + 0.5f * Mathf.Sin(t * (critical ? 10f : 4.2f));

            string alertKicker = KoorDwarfEvacuationDialogueCatalog.GetEvacuationAlertKicker(lang);
            if (_evacBadgeText != null)
            {
                _evacBadgeText.text = FormatEvacBadge(alertKicker, lang);
                _evacBadgeText.color = CosmicTheme.Gold;
            }

            if (_evacTimerText != null)
            {
                _evacTimerText.text = KoorDwarfEvacuationDialogueCatalog.GetEvacuationBannerTitle(lang, formatted, paused: false);
                _evacTimerText.color = critical
                    ? Color.Lerp(CosmicTheme.Gold, Color.white, pulse * 0.65f)
                    : Color.Lerp(CosmicTheme.TextTitle, CosmicTheme.Gold, 0.55f + pulse * 0.35f);
            }

            if (_evacTimerRt != null)
            {
                float sc = critical ? (1.0f + pulse * 0.048f) : (1.0f + pulse * 0.014f);
                _evacTimerRt.localScale = new Vector3(sc, sc, 1f);
            }

            if (_evacSubtitleText != null)
            {
                _evacSubtitleText.text = KoorDwarfEvacuationDialogueCatalog.GetEvacuationRunSubtitle(lang, awaitingDwarfTalk);
                _evacSubtitleText.color = CosmicTheme.TextBody;
            }

            if (_evacBarFill != null)
            {
                _evacBarFill.fillAmount = ratio;
                Color barCol = Color.Lerp(CosmicTheme.Gold, CosmicTheme.Cyan, ratio * 0.55f);
                _evacBarFill.color = Color.Lerp(barCol, Color.white, pulse * (critical ? 0.28f : 0.10f));
            }

            if (_evacGlowRim != null)
            {
                Color rimBase = critical ? CosmicTheme.Gold : CosmicTheme.Cyan;
                _evacGlowRim.color = new Color(rimBase.r, rimBase.g, rimBase.b, Mathf.Lerp(0.18f, critical ? 0.65f : 0.40f, pulse));
            }

            if (_evacShimmerRt != null)
            {
                if (!_evacShimmerRt.gameObject.activeSelf)
                    _evacShimmerRt.gameObject.SetActive(true);
                float sweep = Mathf.Repeat(t * 0.85f, 1.35f) - 0.18f;
                float innerBarW = _evacBarBgRt != null && _evacBarBgRt.rect.width > 10f
                    ? Mathf.Max(40f, _evacBarBgRt.rect.width - 8f)
                    : 656f;
                float barWidth = innerBarW * Mathf.Max(0.05f, ratio);
                _evacShimmerRt.anchoredPosition = new Vector2(-innerBarW * 0.5f + sweep * barWidth, 0f);
            }
        }

        private void Update()
        {
            if (!_active || _session == null) return;

            if (_openAnim < 1f)
            {
                _openAnim = Mathf.MoveTowards(_openAnim, 1f, Time.unscaledDeltaTime * 5.0f);
                float ease = 1f - Mathf.Pow(1f - _openAnim, 3f);
                if (_panelGroup != null) _panelGroup.alpha = ease;
                if (_panelRt != null)
                {
                    float sc = Mathf.Lerp(0.93f, 1.0f, ease);
                    _panelRt.localScale = new Vector3(sc, sc, 1f);
                }
            }

            if (DesktopInputRouter.WasDilemmaOption1Pressed())
            {
                Choose(CenarioCDilemmaChoice.SaveCidadeDoKoor);
                return;
            }
            if (DesktopInputRouter.WasDilemmaOption2Pressed())
            {
                Choose(CenarioCDilemmaChoice.AbandonCityGoDirect);
                return;
            }

            bool died = !InvulnerabilityGuard.IsInvulnerable && _session.TickCenarioCSlowMoDecision(Time.unscaledDeltaTime);
            float remaining = _session.CenarioCBossDilemma != null
                ? _session.CenarioCBossDilemma.RemainingDecisionSeconds
                : 0f;
            UpdateTimerVisuals(remaining);

            if (died)
            {
                if (_statusText != null) _statusText.text = L("VOCÊ MORREU NO DESABAMENTO — VOLTANDO AO CHECKPOINT DO BOSS!");
                var cb = _onTimedOutDeath;
                CloseOverlay();
                cb?.Invoke();
            }
        }

        private void Choose(CenarioCDilemmaChoice choice)
        {
            if (!_active || _session == null) return;
            var res = _session.ChooseCenarioCDilemmaOption(choice);
            if (_statusText != null) _statusText.text = res.Message;
            var cb = _onResolved;
            CloseOverlay();
            if (res.Ok)
                cb?.Invoke(choice);
        }

        private void CloseOverlay()
        {
            _active = false;
            _onResolved = null;
            _onTimedOutDeath = null;
            HD2DCameraRig.CancelGlobalHitStop();
            Time.timeScale = _savedTimeScale;
            if (_canvas != null) _canvas.gameObject.SetActive(false);
        }

        private void OnDisable()
        {
            ClearEvacuationHudVisibility();
        }

        private void OnDestroy()
        {
            ClearEvacuationHudVisibility();
            if (_active)
            {
                HD2DCameraRig.CancelGlobalHitStop();
                Time.timeScale = _savedTimeScale;
            }
        }

        private void ClearEvacuationHudVisibility()
        {
            if (_evacHudShown)
            {
                _evacHudShown = false;
                IsAnyEvacuationHudVisible = false;
            }
        }

        private void UpdateTimerVisuals(float remainingSeconds)
        {
            float ratio = Mathf.Clamp01(remainingSeconds / KharDunCenarioCBossDilemmaState.DecisionTimeLimitSeconds);
            bool urgent = remainingSeconds <= 3.0f;
            float t = Time.unscaledTime;
            float pulse = 0.5f + 0.5f * Mathf.Sin(t * (urgent ? 12f : 5.2f));

            if (_timerText != null)
            {
                _timerText.text = $"{remainingSeconds:0.0}s";
                _timerText.color = Color.Lerp(CosmicTheme.Gold, Color.white, urgent ? (0.35f + pulse * 0.55f) : (pulse * 0.28f));
            }
            if (_timerRt != null)
            {
                float sc = 1.0f + pulse * (urgent ? 0.065f : 0.022f);
                _timerRt.localScale = new Vector3(sc, sc, 1f);
            }
            if (_timerFill != null)
            {
                _timerFill.fillAmount = ratio;
                _timerFill.color = Color.Lerp(CosmicTheme.Gold, CosmicTheme.Cyan, ratio * 0.55f);
            }
            if (_panelGlowRim != null)
            {
                Color c = Color.Lerp(CosmicTheme.Cyan, CosmicTheme.Gold, 1f - ratio);
                _panelGlowRim.color = new Color(c.r, c.g, c.b, Mathf.Lerp(0.22f, 0.58f, pulse));
            }
            if (_timerShimmerRt != null)
            {
                float sweep = Mathf.Repeat(t * 0.95f, 1.30f) - 0.15f;
                float barWidth = 840f * Mathf.Max(0.05f, ratio);
                _timerShimmerRt.anchoredPosition = new Vector2(-420f + sweep * barWidth, 0f);
            }
        }

        private void EnsureUi()
        {
            if (_canvas != null) return;

            var canvasGo = new GameObject("CenarioCSlowMoDilemmaCanvas");
            canvasGo.transform.SetParent(transform, false);
            _canvas = canvasGo.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 9985;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();

            Font font = PlanetDiscover.Presentation.Party.PartyUiKit.BodyFont;

            // Vinheta abissal cósmica cinematográfica (sem tom vermelho agressivo)
            var bgGo = new GameObject("SlowMoVignette");
            bgGo.transform.SetParent(canvasGo.transform, false);
            var bg = bgGo.AddComponent<Image>();
            bg.color = new Color(0.018f, 0.024f, 0.055f, 0.74f);
            StretchFull(bgGo.GetComponent<RectTransform>());

            // Balão de Diálogo Central AAA (vidro obsidiana + aro neon duplo ciano/ouro + pulso suave)
            var panelGo = new GameObject("DecisionPanel");
            panelGo.transform.SetParent(canvasGo.transform, false);
            _panelRt = panelGo.AddComponent<RectTransform>();
            _panelRt.anchorMin = new Vector2(0.5f, 0.5f);
            _panelRt.anchorMax = new Vector2(0.5f, 0.5f);
            _panelRt.sizeDelta = new Vector2(1000f, 498f);
            _panelGroup = panelGo.AddComponent<CanvasGroup>();

            var panelGlass = HudRightRailStyle.AddImage(_panelRt, "GlassFrame", HudRightRailStyle.GlassPanel, new Color(0.92f, 0.96f, 1f, 0.98f));
            HudRightRailStyle.Stretch(panelGlass, -7f);
            _panelGlowRim = HudRightRailStyle.AddImage(_panelRt, "GlowRimPulse", HudRightRailStyle.GlowRim, new Color(CosmicTheme.Cyan.r, CosmicTheme.Cyan.g, CosmicTheme.Cyan.b, 0.35f));
            HudRightRailStyle.Stretch(_panelGlowRim, -8f);

            // Selo superior ornamentado
            var badgeBg = HudRightRailStyle.AddImage(_panelRt, "DecisionBadge", HudRightRailStyle.MissionPill, Color.white);
            var badgeRt = badgeBg.rectTransform;
            badgeRt.anchorMin = badgeRt.anchorMax = badgeRt.pivot = new Vector2(0.5f, 1f);
            badgeRt.anchoredPosition = new Vector2(0f, -18f);
            badgeRt.sizeDelta = new Vector2(310f, 30f);
            _badgeText = CreateStyledText(badgeRt, "BadgeLabel", L("✦  DECISÃO CRÍTICA  ✦"), font, 13, CosmicTheme.Gold, Vector2.zero, new Vector2(290f, 26f));

            // Título dramático com efeito luminoso + sombra
            _statusText = CreateStyledText(_panelRt, "Title", L("A CAVERNA ESTÁ DESMORONANDO! O QUE VOCÊ VAI FAZER?"),
                font, 23, CosmicTheme.TextTitle, new Vector2(0f, 166f), new Vector2(920f, 42f));

            // Cronômetro cinético brilhante
            _timerText = CreateStyledText(_panelRt, "TimerText", "7.0s",
                font, 54, CosmicTheme.Gold, new Vector2(0f, 108f), new Vector2(320f, 68f));
            _timerRt = _timerText.rectTransform;

            // Barra de progresso com trilho de vidro + brilho deslizante
            var barFrame = HudRightRailStyle.AddImage(_panelRt, "TimerBarTrack", HudRightRailStyle.SlotWell, Color.white);
            var barBgRt = barFrame.rectTransform;
            barBgRt.anchorMin = barBgRt.anchorMax = barBgRt.pivot = new Vector2(0.5f, 0.5f);
            barBgRt.anchoredPosition = new Vector2(0f, 54f);
            barBgRt.sizeDelta = new Vector2(848f, 20f);

            var barMaskGo = new GameObject("TimerBarMask", typeof(RectTransform), typeof(RectMask2D));
            barMaskGo.transform.SetParent(barBgRt, false);
            HudRightRailStyle.Stretch((RectTransform)barMaskGo.transform, 3f);

            var barFill = new GameObject("TimerBarFill");
            barFill.transform.SetParent(barMaskGo.transform, false);
            _timerFill = barFill.AddComponent<Image>();
            _timerFill.type = Image.Type.Filled;
            _timerFill.fillMethod = Image.FillMethod.Horizontal;
            _timerFill.color = CosmicTheme.Gold;
            StretchFull(barFill.GetComponent<RectTransform>());

            var shimmerGo = new GameObject("TimerBarShimmer", typeof(RectTransform));
            shimmerGo.transform.SetParent(barMaskGo.transform, false);
            _timerShimmerRt = (RectTransform)shimmerGo.transform;
            _timerShimmerRt.anchorMin = _timerShimmerRt.anchorMax = _timerShimmerRt.pivot = new Vector2(0.5f, 0.5f);
            _timerShimmerRt.sizeDelta = new Vector2(90f, 24f);
            var shimmerImg = shimmerGo.AddComponent<Image>();
            shimmerImg.color = new Color(1f, 1f, 1f, 0.28f);
            shimmerImg.raycastTarget = false;

            // Botão Opção 1 & Botão Opção 2 — MESMA COR UNIFICADA (sem verde e sem vermelho!)
            CreateUnifiedChoiceButton(
                _panelRt,
                "BtnSaveCidadeDoKoor",
                "1",
                L("SALVAR TODOS DA VILA DE KOOR E TER QUE DAR A VOLTA"),
                L("A saída da frente fecha — você tem 2 minutos para falar com O Anão e sair pela entrada"),
                new Vector2(0f, -38f),
                font,
                () => Choose(CenarioCDilemmaChoice.SaveCidadeDoKoor));

            CreateUnifiedChoiceButton(
                _panelRt,
                "BtnAbandonGoDirect",
                "2",
                L("SAIR O MAIS RÁPIDO POSSÍVEL DA CAVERNA SEM OLHAR PARA TRÁS"),
                L("Fuga direta imediata · A Vila de Koor sucumbirá ao desabamento"),
                new Vector2(0f, -158f),
                font,
                () => Choose(CenarioCDilemmaChoice.AbandonCityGoDirect));
        }

        private void EnsureEvacuationHud()
        {
            if (_evacCanvas != null) return;

            var canvasGo = new GameObject("CenarioCEvacuationCountdownCanvas");
            canvasGo.transform.SetParent(transform, false);
            _evacCanvas = canvasGo.AddComponent<Canvas>();
            _evacCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _evacCanvas.sortingOrder = 9940;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            GameLanguage lang = GameSettingsManager.CurrentLanguage;
            Font font = ResolveEvacuationFont(lang);
            _activeEvacFont = font;

            _evacBannerGo = new GameObject("EvacuationCountdownBanner");
            _evacBannerGo.transform.SetParent(canvasGo.transform, false);
            var rt = _evacBannerGo.AddComponent<RectTransform>();
            _evacBannerRt = rt;
            rt.anchorMin = new Vector2(0.5f, 1f);
            rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = new Vector2(0f, EvacBannerTopOffsetY);
            rt.sizeDelta = new Vector2(EvacBannerPreferredWidth, EvacBannerHeight);
            _evacGroup = _evacBannerGo.AddComponent<CanvasGroup>();

            var glass = HudRightRailStyle.AddImage(rt, "EvacGlassFrame", HudRightRailStyle.GlassPanel, new Color(0.94f, 0.97f, 1f, 0.96f));
            HudRightRailStyle.Stretch(glass, -6f);
            _evacGlowRim = HudRightRailStyle.AddImage(rt, "EvacGlowRim", HudRightRailStyle.GlowRim, new Color(CosmicTheme.Cyan.r, CosmicTheme.Cyan.g, CosmicTheme.Cyan.b, 0.35f));
            HudRightRailStyle.Stretch(_evacGlowRim, -7f);

            // Faixa superior ornamentada com ícone de alerta cósmico
            var pill = HudRightRailStyle.AddImage(rt, "EvacPill", HudRightRailStyle.MissionPill, Color.white);
            var pillRt = pill.rectTransform;
            _evacPillRt = pillRt;
            pillRt.anchorMin = pillRt.anchorMax = pillRt.pivot = new Vector2(0.5f, 1f);
            pillRt.anchoredPosition = new Vector2(0f, -8f);
            pillRt.sizeDelta = new Vector2(320f, 22f);
            string initKicker = FormatEvacBadge(KoorDwarfEvacuationDialogueCatalog.GetEvacuationAlertKicker(lang), lang);
            _evacBadgeText = CreateStyledText(pillRt, "EvacBadge", initKicker, font, 10, CosmicTheme.Gold, Vector2.zero, new Vector2(-16f, 20f));
            var badgeRt = _evacBadgeText.rectTransform;
            badgeRt.anchorMin = new Vector2(0f, 0.5f);
            badgeRt.anchorMax = new Vector2(1f, 0.5f);
            badgeRt.pivot = new Vector2(0.5f, 0.5f);
            badgeRt.anchoredPosition = Vector2.zero;
            badgeRt.sizeDelta = new Vector2(-16f, 20f);
            _evacBadgeText.resizeTextForBestFit = true;
            _evacBadgeText.resizeTextMinSize = 8;
            _evacBadgeText.resizeTextMaxSize = 10;
            _evacBadgeText.raycastTarget = false;

            string initTimer = KoorDwarfEvacuationDialogueCatalog.GetEvacuationBannerTitle(
                lang,
                FormatCountdownTimer(KharDunCenarioCBossDilemmaState.EvacuationEscapeTimeLimitSeconds),
                paused: false);
            _evacTimerText = CreateStyledText(rt, "EvacTimer", initTimer,
                font, 26, CosmicTheme.Gold, new Vector2(0f, 12f), new Vector2(-40f, 34f));
            _evacTimerRt = _evacTimerText.rectTransform;
            _evacTimerRt.anchorMin = new Vector2(0f, 0.5f);
            _evacTimerRt.anchorMax = new Vector2(1f, 0.5f);
            _evacTimerRt.pivot = new Vector2(0.5f, 0.5f);
            _evacTimerRt.anchoredPosition = new Vector2(0f, 12f);
            _evacTimerRt.sizeDelta = new Vector2(-40f, 34f);
            _evacTimerText.resizeTextForBestFit = true;
            _evacTimerText.resizeTextMinSize = 14;
            _evacTimerText.resizeTextMaxSize = 26;
            _evacTimerText.raycastTarget = false;

            string initSub = KoorDwarfEvacuationDialogueCatalog.GetEvacuationRunSubtitle(lang, awaitingDwarfTalk: false);
            _evacSubtitleText = CreateStyledText(rt, "EvacSubtitle", initSub,
                font, 14, CosmicTheme.TextBody, new Vector2(0f, -16f), new Vector2(-40f, 22f));
            var subRt = _evacSubtitleText.rectTransform;
            subRt.anchorMin = new Vector2(0f, 0.5f);
            subRt.anchorMax = new Vector2(1f, 0.5f);
            subRt.pivot = new Vector2(0.5f, 0.5f);
            subRt.anchoredPosition = new Vector2(0f, -16f);
            subRt.sizeDelta = new Vector2(-40f, 22f);
            _evacSubtitleText.resizeTextForBestFit = true;
            _evacSubtitleText.resizeTextMinSize = 9;
            _evacSubtitleText.resizeTextMaxSize = 14;
            _evacSubtitleText.raycastTarget = false;

            // Barra de tempo cósmica com moldura de vidro e brilho deslizante
            var barTrack = HudRightRailStyle.AddImage(rt, "EvacBarBg", HudRightRailStyle.SlotWell, Color.white);
            var barBgRt = barTrack.rectTransform;
            _evacBarBgRt = barBgRt;
            barBgRt.anchorMin = new Vector2(0f, 0.5f);
            barBgRt.anchorMax = new Vector2(1f, 0.5f);
            barBgRt.pivot = new Vector2(0.5f, 0.5f);
            barBgRt.anchoredPosition = new Vector2(0f, -40f);
            barBgRt.sizeDelta = new Vector2(-66f, 16f);

            var barMaskGo = new GameObject("EvacBarMask", typeof(RectTransform), typeof(RectMask2D));
            barMaskGo.transform.SetParent(barBgRt, false);
            HudRightRailStyle.Stretch((RectTransform)barMaskGo.transform, 2.5f);

            var barFill = new GameObject("EvacBarFill");
            barFill.transform.SetParent(barMaskGo.transform, false);
            _evacBarFill = barFill.AddComponent<Image>();
            _evacBarFill.type = Image.Type.Filled;
            _evacBarFill.fillMethod = Image.FillMethod.Horizontal;
            _evacBarFill.color = CosmicTheme.Gold;
            _evacBarFill.raycastTarget = false;
            StretchFull(barFill.GetComponent<RectTransform>());

            var shimmerGo = new GameObject("EvacBarShimmer", typeof(RectTransform));
            shimmerGo.transform.SetParent(barMaskGo.transform, false);
            _evacShimmerRt = (RectTransform)shimmerGo.transform;
            _evacShimmerRt.anchorMin = _evacShimmerRt.anchorMax = _evacShimmerRt.pivot = new Vector2(0.5f, 0.5f);
            _evacShimmerRt.sizeDelta = new Vector2(78f, 20f);
            var shimmerImg = shimmerGo.AddComponent<Image>();
            shimmerImg.color = new Color(1f, 1f, 1f, 0.30f);
            shimmerImg.raycastTarget = false;

            RefreshEvacuationBannerSafeArea(force: true);
        }

        private void RefreshEvacuationBannerSafeArea(bool force)
        {
            if (_evacBannerRt == null) return;
            float canvasW = HudUiKit.CanvasWidth(_evacBannerRt);
            float rightInset = HudSafeArea.RightInset;
            if (!force && Mathf.Abs(canvasW - _lastEvacCanvasW) <= 0.5f && Mathf.Abs(rightInset - _lastEvacRightInset) <= 0.5f)
                return;
            _lastEvacCanvasW = canvasW;
            _lastEvacRightInset = rightInset;
            HudUiKit.ApplyTopCenterSafeArea(_evacBannerRt, EvacBannerPreferredWidth, EvacBannerHeight, EvacBannerTopOffsetY);
            if (_evacPillRt != null)
            {
                float pillW = Mathf.Min(320f, Mathf.Max(180f, _evacBannerRt.sizeDelta.x - 24f));
                _evacPillRt.sizeDelta = new Vector2(pillW, 22f);
            }
        }

        private static string FormatEvacBadge(string kicker, GameLanguage lang)
        {
            if (lang == GameLanguage.CH || lang == GameLanguage.AR)
                return kicker;
            return $"✦  {kicker}  ✦";
        }

        private void ApplyEvacuationFont(GameLanguage lang)
        {
            Font target = ResolveEvacuationFont(lang);
            if (target == null || ReferenceEquals(target, _activeEvacFont)) return;
            _activeEvacFont = target;
            if (_evacBadgeText != null) _evacBadgeText.font = target;
            if (_evacTimerText != null) _evacTimerText.font = target;
            if (_evacSubtitleText != null) _evacSubtitleText.font = target;
        }

        private static Font ResolveEvacuationFont(GameLanguage lang)
        {
            if (lang == GameLanguage.CH)
            {
                if (_cachedEvacCjkFont == null)
                    _cachedEvacCjkFont = TryCreateDynamicOsFont(new[] { "Microsoft YaHei", "Noto Sans CJK SC", "PingFang SC", "SimHei", "WenQuanYi Zen Hei", "Segoe UI", "Arial" }, 28);
                return _cachedEvacCjkFont ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            }
            if (lang == GameLanguage.AR)
            {
                if (_cachedEvacArabicFont == null)
                    _cachedEvacArabicFont = TryCreateDynamicOsFont(new[] { "Segoe UI", "Tahoma", "Noto Sans Arabic", "DejaVu Sans", "Arial" }, 28);
                return _cachedEvacArabicFont ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            }
            return PlanetDiscover.Presentation.Party.PartyUiKit.BodyFont
                   ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        }

        private static Font TryCreateDynamicOsFont(string[] candidates, int size)
        {
            try
            {
                return Font.CreateDynamicFontFromOSFont(candidates, size);
            }
            catch
            {
                return null;
            }
        }

        private static Text CreateStyledText(Transform parent, string name, string content, Font font, int size, Color color, Vector2 pos, Vector2 dims)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchoredPosition = pos;
            rt.sizeDelta = dims;
            var txt = go.AddComponent<Text>();
            txt.text = content;
            txt.font = font;
            txt.fontSize = size;
            txt.fontStyle = FontStyle.Bold;
            txt.alignment = TextAnchor.MiddleCenter;
            txt.color = color;

            var shadow = go.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.85f);
            shadow.effectDistance = new Vector2(1.5f, -1.8f);

            var outline = go.AddComponent<Outline>();
            outline.effectColor = new Color(0.01f, 0.02f, 0.06f, 0.72f);
            outline.effectDistance = new Vector2(1.0f, -1.0f);
            return txt;
        }

        private static void CreateUnifiedChoiceButton(
            Transform parent,
            string name,
            string keyLabel,
            string headline,
            string subline,
            Vector2 pos,
            Font font,
            Action onClick)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchoredPosition = pos;
            rt.sizeDelta = new Vector2(880f, 102f);

            // Mesma superfície cósmica nobre + moldura chanfrada em AMBAS as escolhas (zero verde / zero vermelho)
            var img = go.AddComponent<Image>();
            img.sprite = HudRightRailStyle.SlotWell;
            img.type = Image.Type.Sliced;
            img.color = UnifiedChoiceFillColor;

            var rim = HudRightRailStyle.AddImage(rt, "ChoiceRim", HudRightRailStyle.RimOnly, UnifiedChoiceBorderColor);
            HudRightRailStyle.Stretch(rim);

            var btn = go.AddComponent<Button>();
            btn.targetGraphic = img;
            var cb = btn.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = new Color(1.45f, 1.55f, 1.75f, 1f);
            cb.pressedColor = new Color(1.75f, 1.85f, 2.0f, 1f);
            cb.selectedColor = cb.highlightedColor;
            cb.fadeDuration = 0.10f;
            btn.colors = cb;
            btn.onClick.AddListener(() => onClick?.Invoke());

            // Keycap dourado à esquerda ([1] / [2])
            var keyChip = HudRightRailStyle.AddImage(rt, "KeyBadge", HudRightRailStyle.Chip, Color.white);
            var krt = keyChip.rectTransform;
            krt.anchorMin = krt.anchorMax = krt.pivot = new Vector2(0f, 0.5f);
            krt.anchoredPosition = new Vector2(22f, 0f);
            krt.sizeDelta = new Vector2(44f, 44f);
            var keyTxt = CreateStyledText(krt, "KeyGlyph", keyLabel, font, 20, CosmicTheme.Gold, Vector2.zero, new Vector2(40f, 40f));
            keyTxt.raycastTarget = false;

            // Texto principal + descrição (alinhados à esquerda com hierarquia limpa)
            var title = CreateStyledText(rt, "Headline", headline, font, 19, CosmicTheme.TextTitle, new Vector2(36f, 16f), new Vector2(770f, 34f));
            title.alignment = TextAnchor.MiddleLeft;
            title.resizeTextForBestFit = true;
            title.resizeTextMinSize = 14;
            title.resizeTextMaxSize = 19;
            title.raycastTarget = false;

            var sub = CreateStyledText(rt, "Subline", subline, font, 14, CosmicTheme.TextMuted, new Vector2(36f, -18f), new Vector2(770f, 30f));
            sub.fontStyle = FontStyle.Normal;
            sub.alignment = TextAnchor.MiddleLeft;
            sub.resizeTextForBestFit = true;
            sub.resizeTextMinSize = 11;
            sub.resizeTextMaxSize = 14;
            sub.raycastTarget = false;
        }

        private static void StretchFull(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }
    }
}
