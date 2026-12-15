using System;
using PlanetDiscover.Core;
using PlanetDiscover.Presentation.Input;
using PlanetDiscover.Presentation.UI;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation.Dream
{
    /// <summary>
    /// HUD AAA do Mundo dos Sonhos em Unity 6 UI Toolkit (DreamHud.uss + Painter2D next-gen):
    /// - Cronômetro com números estilizados em blocos glassmórficos ([M][M] : [S][S]) com pop por dígito e alerta nos 15s finais;
    /// - Barra líquida astral personalizada (ondas vivas, reflexo especular, estrela na ponta e faíscas oníricas);
    /// - Card de Tier/Região, botão ACORDAR glassmórfico, barra de vitalidade do Pesadelo com percentual,
    ///   caixas de sussurros/prompts/toast, vinheta radial de aviso e flash de teleporte.
    /// </summary>
    public sealed class DreamHud : MonoBehaviour
    {
        public const string StyleSheetResourcePath = "UI/DreamHud";
        public const int HudSortingOrder = 110; // Acima do HUD de solo (100), abaixo de todos os modais (200+)

        private GameObject _docGo;
        private UIDocument _document;
        private PanelSettings _panelSettings;
        private StyleSheet _sheet;

        private VisualElement _root;
        private VisualElement _vignetteEl;
        private VisualElement _flashEl;

        private VisualElement _tierCard;
        private VisualElement _tierGlyph;
        private Label _tierText;
        private Label _regionText;

        private VisualElement _sleepCard;
        private Label _sleepKicker;
        private Label _sleepIsland;
        private VisualElement _sleepTitleBlock;
        private Label _titleTip;
        private VisualElement[] _digitBoxes;
        private Label[] _digitChars;
        private string _lastDigits = "0000";
        private readonly float[] _digitPopTimers = new float[4];
        private Label _colonLbl;
        private Label _pctPillLbl;
        private VisualElement _sleepBarCanvas;

        private Button _wakeButton;

        private VisualElement _hpCard;
        private Label _hpKickerLbl;
        private Label _hpNumLbl;
        private VisualElement _hpBarCanvas;

        private VisualElement _toastPill;
        private Label _toastText;
        private VisualElement _lineBox;
        private GlobalCosmicChatTheme.UitkChatChrome _lineChrome;
        private Label _lineText;
        private VisualElement _promptPill;
        private Label _promptText;
        private VisualElement _hintsBar;
        private Label _hintText;

        private float _sleepFill01 = 1f;
        private float _sleepRemainingSec = 180f;
        private bool _sleepUrgent;
        private float _hpFill01 = 1f;
        private bool _hpVisible;
        private bool _unifiedHudMode;
        private string _tierTitleCache = "SONHO";
        private string _regionCache = "";

        private Color _barPrimary = new Color(0.97f, 0.79f, 0.41f, 1f);
        private Color _barSecondary = new Color(0.55f, 0.42f, 0.96f, 1f);
        private Color _vignetteTint = new Color(0.45f, 0.40f, 0.80f, 1f);
        private float _vignetteAlpha;

        private float _lineT, _toastT, _regionT, _flashT, _flashDur;
        private Color _flashColor = Color.white;
        private float _elapsed;

        public event Action WakeClicked;
        public bool SuppressLegacyPrompt { get; set; }
        public bool IsUnifiedHudMode => _unifiedHudMode;
        public string LastFormattedTimer => _lastDigits.Length == 4
            ? $"{_lastDigits[0]}{_lastDigits[1]}:{_lastDigits[2]}{_lastDigits[3]}"
            : "00:00";

        public static DreamHud Create(Transform parent)
        {
            var go = new GameObject("DreamHud");
            go.transform.SetParent(parent, false);
            var hud = go.AddComponent<DreamHud>();
            hud.Build();
            return hud;
        }

        private void OnDestroy()
        {
            if (_wakeButton != null)
                UIInputBlocker.UnregisterPickArea(_wakeButton);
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
        }

        private void Build()
        {
            _docGo = new GameObject("DreamHud_UIDoc");
            if (gameObject.scene.IsValid())
                SceneManager.MoveGameObjectToScene(_docGo, gameObject.scene);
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
            _panelSettings.sortingOrder = HudSortingOrder;
            _document.panelSettings = _panelSettings;
            _docGo.SetActive(true);

            var docRoot = _document.rootVisualElement;
            if (docRoot == null) return;
            docRoot.pickingMode = PickingMode.Ignore;
            docRoot.style.width = Length.Percent(100);
            docRoot.style.height = Length.Percent(100);

            _sheet = Resources.Load<StyleSheet>(StyleSheetResourcePath);
            if (_sheet != null)
                docRoot.styleSheets.Add(_sheet);

            _root = new VisualElement { name = "DreamHudRoot", pickingMode = PickingMode.Ignore };
            _root.AddToClassList("dreamhud-root");
            _root.AddToClassList(CosmicThemeApplier.SkipClass);
            _root.AddToClassList(SolidTextBackdrop.SkipClass);
            if (_sheet != null) _root.styleSheets.Add(_sheet);

            // 1) Vinheta radial de aviso (últimos segundos) + Flash de teleporte
            _vignetteEl = new VisualElement { name = "DreamWakeVignette", pickingMode = PickingMode.Ignore };
            _vignetteEl.AddToClassList("dreamhud-vignette");
            _vignetteEl.generateVisualContent += ctx =>
            {
                if (_vignetteAlpha > 0.004f)
                    NextGenUpgradeCssVfx.PaintDreamVignetteVfx(ctx.painter2D, _vignetteEl.contentRect, _vignetteTint, _vignetteAlpha);
            };
            _root.Add(_vignetteEl);

            _flashEl = new VisualElement { name = "DreamTeleportFlash", pickingMode = PickingMode.Ignore };
            _flashEl.AddToClassList("dreamhud-flash");
            _root.Add(_flashEl);

            // 2) Faixa Superior
            var topBar = new VisualElement { pickingMode = PickingMode.Ignore };
            topBar.AddToClassList("dreamhud-top-bar");

            // 2a) Esquerda: Tier & Região
            _tierCard = new VisualElement { name = "DreamTierCard", pickingMode = PickingMode.Ignore };
            _tierCard.AddToClassList("dreamhud-tier-card");
            var tierRow = new VisualElement { pickingMode = PickingMode.Ignore };
            tierRow.AddToClassList("dreamhud-tier-row");
            _tierGlyph = CosmicUi.CosmicOurosIcon(26f, "dream_tier_ouros_emblem");
            _tierGlyph.AddToClassList("dreamhud-tier-glyph");
            _tierText = new Label("SONHO") { name = "DreamTierTitle", pickingMode = PickingMode.Ignore };
            _tierText.AddToClassList("dreamhud-tier-title");
            tierRow.Add(_tierGlyph);
            tierRow.Add(_tierText);
            _regionText = new Label("") { name = "DreamRegionLabel", pickingMode = PickingMode.Ignore };
            _regionText.AddToClassList("dreamhud-region-lbl");
            _tierCard.Add(tierRow);
            _tierCard.Add(_regionText);
            topBar.Add(_tierCard);

            // 2b) Centro: Console AAA com Números Estilizados + Barra Líquida Astral
            _sleepCard = new VisualElement { name = "DreamSleepConsole", pickingMode = PickingMode.Ignore };
            _sleepCard.AddToClassList("dreamhud-sleep-card");

            var beam = new VisualElement { pickingMode = PickingMode.Ignore };
            beam.AddToClassList("dreamhud-sleep-beam");
            var bGold = new VisualElement { pickingMode = PickingMode.Ignore }; bGold.AddToClassList("dreamhud-beam-gold");
            var bCyan = new VisualElement { pickingMode = PickingMode.Ignore }; bCyan.AddToClassList("dreamhud-beam-cyan");
            var bViol = new VisualElement { pickingMode = PickingMode.Ignore }; bViol.AddToClassList("dreamhud-beam-violet");
            beam.Add(bGold); beam.Add(bCyan); beam.Add(bViol);
            _sleepCard.Add(beam);

            // Linha 1: [lua + título / ilha] ......... [cronômetro mm:ss]  (áreas separadas, sem sobreposição)
            var sleepHeader = new VisualElement { pickingMode = PickingMode.Ignore };
            sleepHeader.AddToClassList("dreamhud-sleep-header");

            _sleepTitleBlock = new VisualElement { name = "DreamSleepTitleBlock", pickingMode = PickingMode.Position };
            _sleepTitleBlock.AddToClassList("dreamhud-sleep-left");
            var titleLine = new VisualElement { pickingMode = PickingMode.Ignore };
            titleLine.AddToClassList("dreamhud-sleep-title-line");
            var moonLbl = new Label("☾") { pickingMode = PickingMode.Ignore };
            moonLbl.AddToClassList("dreamhud-sleep-moon");
            _sleepKicker = new Label(LocalizationCatalog.T("SONHO RESTANTE", "DREAM REMAINING")) { pickingMode = PickingMode.Ignore };
            _sleepKicker.AddToClassList("dreamhud-sleep-kicker");
            titleLine.Add(moonLbl);
            titleLine.Add(_sleepKicker);
            _sleepIsland = new Label("") { name = "DreamSleepIsland", pickingMode = PickingMode.Ignore };
            _sleepIsland.AddToClassList("dreamhud-sleep-island");
            _sleepIsland.style.display = DisplayStyle.None;
            _sleepTitleBlock.Add(titleLine);
            _sleepTitleBlock.Add(_sleepIsland);
            _sleepTitleBlock.RegisterCallback<PointerEnterEvent>(_ => ShowTitleTip(true));
            _sleepTitleBlock.RegisterCallback<PointerLeaveEvent>(_ => ShowTitleTip(false));

            // Caixas estilizadas de números [0][3] : [4][7] — área própria à direita
            var digitsStrip = new VisualElement { name = "DreamDigitsStrip", pickingMode = PickingMode.Ignore };
            digitsStrip.AddToClassList("dreamhud-digits-strip");
            _digitBoxes = new VisualElement[4];
            _digitChars = new Label[4];
            for (int i = 0; i < 4; i++)
            {
                if (i == 2)
                {
                    _colonLbl = new Label(":") { pickingMode = PickingMode.Ignore };
                    _colonLbl.AddToClassList("dreamhud-digit-colon");
                    digitsStrip.Add(_colonLbl);
                }
                var box = new VisualElement { name = "DreamDigitBox_" + i, pickingMode = PickingMode.Ignore };
                box.AddToClassList("dreamhud-digit-box");
                var ch = new Label("0") { pickingMode = PickingMode.Ignore };
                ch.AddToClassList("dreamhud-digit-char");
                box.Add(ch);
                digitsStrip.Add(box);
                _digitBoxes[i] = box;
                _digitChars[i] = ch;
            }

            sleepHeader.Add(_sleepTitleBlock);
            sleepHeader.Add(digitsStrip);
            _sleepCard.Add(sleepHeader);

            // Linha 2: [barra de progresso ................] [88%]  — % alinhado ao eixo da barra
            var sleepFooter = new VisualElement { name = "DreamSleepFooter", pickingMode = PickingMode.Ignore };
            sleepFooter.AddToClassList("dreamhud-sleep-footer");

            _sleepBarCanvas = new VisualElement { name = "DreamSleepBarCanvas", pickingMode = PickingMode.Ignore };
            _sleepBarCanvas.AddToClassList("dreamhud-sleep-bar-shell");
            _sleepBarCanvas.generateVisualContent += ctx =>
            {
                NextGenUpgradeCssVfx.PaintDreamSleepBarVfx(
                    ctx.painter2D,
                    _sleepBarCanvas.contentRect,
                    _sleepFill01,
                    _elapsed,
                    _barPrimary,
                    _barSecondary,
                    _sleepUrgent);
            };
            _pctPillLbl = new Label("100%") { name = "DreamSleepPctPill", pickingMode = PickingMode.Ignore };
            _pctPillLbl.AddToClassList("dreamhud-pct-pill");
            sleepFooter.Add(_sleepBarCanvas);
            sleepFooter.Add(_pctPillLbl);
            _sleepCard.Add(sleepFooter);
            topBar.Add(_sleepCard);

            // 2c) Direita: Botão ACORDAR
            _wakeButton = new Button(() => WakeClicked?.Invoke()) { name = "DreamWakeButton", text = "✦ ACORDAR" };
            _wakeButton.AddToClassList("dreamhud-wake-btn");
            _wakeButton.pickingMode = PickingMode.Position;
            UIInputBlocker.RegisterPickArea(_wakeButton);
            topBar.Add(_wakeButton);

            _root.Add(topBar);

            // Tooltip com o nome completo (tier · ilha) quando o título/ilha é cortado com reticências
            _titleTip = new Label("") { name = "DreamSleepTitleTip", pickingMode = PickingMode.Ignore };
            _titleTip.AddToClassList("dreamhud-title-tip");
            _titleTip.style.display = DisplayStyle.None;
            _root.Add(_titleTip);

            // 3) Toast central superior
            _toastPill = new VisualElement { name = "DreamToastPill", pickingMode = PickingMode.Ignore };
            _toastPill.AddToClassList("dreamhud-toast-pill");
            HudUiKit.ApplyCombatUiAlpha(_toastPill);
            _toastText = new Label("") { pickingMode = PickingMode.Ignore };
            _toastText.AddToClassList("dreamhud-toast-txt");
            _toastPill.Add(_toastText);
            _root.Add(_toastPill);

            // 4) Fala / Sussurros — Tema Global AAA Cósmico-Obsidiana (moldura 9-slice + CSS/Painter2D)
            _lineBox = new VisualElement { name = "DreamLineBox", pickingMode = PickingMode.Ignore };
            _lineBox.AddToClassList("dreamhud-line-box");
            _lineChrome = GlobalCosmicChatTheme.ApplyToUitkBox(
                _lineBox,
                styleSheetHost: _root,
                accentPrimary: _barPrimary,
                accentSecondary: _barSecondary,
                compact: false,
                elapsedProvider: () => _elapsed);
            _lineText = new Label("") { pickingMode = PickingMode.Ignore };
            _lineText.AddToClassList("dreamhud-line-txt");
            _lineText.AddToClassList("pd-cosmic-chat-body--whisper");
            _lineBox.Add(_lineText);
            _root.Add(_lineBox);

            // 5) Prompt de interação
            _promptPill = new VisualElement { name = "DreamPromptPill", pickingMode = PickingMode.Ignore };
            _promptPill.AddToClassList("dreamhud-prompt-pill");
            _promptText = new Label("") { pickingMode = PickingMode.Ignore };
            _promptText.AddToClassList("dreamhud-prompt-txt");
            _promptPill.Add(_promptText);
            _root.Add(_promptPill);

            // 6) Dicas de controle na base
            _hintsBar = new VisualElement { name = "DreamHintsBar", pickingMode = PickingMode.Ignore };
            _hintsBar.AddToClassList("dreamhud-hints-bar");
            _hintText = new Label("") { pickingMode = PickingMode.Ignore };
            _hintText.AddToClassList("dreamhud-hints-txt");
            _hintsBar.Add(_hintText);
            _root.Add(_hintsBar);

            // 7) Barra de Vida no Pesadelo (com número estilizado e líquido carmesim)
            _hpCard = new VisualElement { name = "DreamNightmareHpCard", pickingMode = PickingMode.Ignore };
            _hpCard.AddToClassList("dreamhud-hp-card");
            var hpHeader = new VisualElement { pickingMode = PickingMode.Ignore };
            hpHeader.AddToClassList("dreamhud-hp-header");
            _hpKickerLbl = new Label(LocalizationCatalog.T("VITALIDADE ONÍRICA", "DREAM VITALITY")) { pickingMode = PickingMode.Ignore };
            _hpKickerLbl.AddToClassList("dreamhud-hp-kicker");
            _hpNumLbl = new Label("100%") { name = "DreamHpNumLabel", pickingMode = PickingMode.Ignore };
            _hpNumLbl.AddToClassList("dreamhud-hp-num");
            hpHeader.Add(_hpKickerLbl);
            hpHeader.Add(_hpNumLbl);
            _hpCard.Add(hpHeader);

            _hpBarCanvas = new VisualElement { name = "DreamHpBarCanvas", pickingMode = PickingMode.Ignore };
            _hpBarCanvas.AddToClassList("dreamhud-hp-bar-shell");
            _hpBarCanvas.generateVisualContent += ctx =>
            {
                NextGenUpgradeCssVfx.PaintDreamSleepBarVfx(
                    ctx.painter2D,
                    _hpBarCanvas.contentRect,
                    _hpFill01,
                    _elapsed,
                    new Color(0.98f, 0.22f, 0.36f, 1f),
                    new Color(1.00f, 0.56f, 0.20f, 1f),
                    _hpFill01 <= 0.25f);
            };
            _hpCard.Add(_hpBarCanvas);
            _root.Add(_hpCard);
            SetHpVisible(false);

            docRoot.Add(_root);
        }

        public void SetWakeLabel(string s)
        {
            if (_wakeButton != null)
                _wakeButton.text = string.IsNullOrEmpty(s) ? "✦ ACORDAR" : ("✦ " + s.Trim());
        }

        /// <summary>
        /// Harmoniza o HUD do Mundo dos Sonhos com o HUD oficial unificado do mundo real
        /// (Cartão do Herói/Party topo-esquerdo, Minimapa/Dock topo-direito, Barra de 8 Skills rodapé),
        /// deixando apenas o Console do Sono + Botão Acordar centralizados no topo sem qualquer sobreposição.
        /// </summary>
        public void EnableUnifiedHudMode()
        {
            if (_unifiedHudMode) return;
            _unifiedHudMode = true;
            _root?.AddToClassList("dreamhud-root--unified");
            if (_hintsBar != null) _hintsBar.style.display = DisplayStyle.None;
            if (_hpCard != null) _hpCard.style.display = DisplayStyle.None;
            RefreshUnifiedSleepKicker();
        }

        private void RefreshUnifiedSleepKicker()
        {
            if (!_unifiedHudMode || _sleepKicker == null) return;
            string tier = string.IsNullOrWhiteSpace(_tierTitleCache)
                ? LocalizationCatalog.T("SONHO", "DREAM")
                : _tierTitleCache;
            // Título e ilha em linhas próprias: o nome longo da ilha nunca invade o cronômetro.
            _sleepKicker.text = tier;
            if (_sleepIsland != null)
            {
                bool hasRegion = !string.IsNullOrWhiteSpace(_regionCache);
                _sleepIsland.text = hasRegion ? _regionCache.Trim().ToUpperInvariant() : "";
                _sleepIsland.style.display = hasRegion ? DisplayStyle.Flex : DisplayStyle.None;
            }
        }

        private string FullTitleText()
        {
            string tier = (_sleepKicker != null ? _sleepKicker.text : _tierTitleCache) ?? "";
            string island = _unifiedHudMode ? (_regionCache ?? "").Trim().ToUpperInvariant() : "";
            return string.IsNullOrEmpty(island) ? tier : $"{tier} · {island}";
        }

        private void ShowTitleTip(bool show)
        {
            if (_titleTip == null || _sleepCard == null || _root == null) return;
            if (!show)
            {
                _titleTip.style.display = DisplayStyle.None;
                return;
            }
            string full = FullTitleText();
            if (string.IsNullOrWhiteSpace(full)) { _titleTip.style.display = DisplayStyle.None; return; }
            _titleTip.text = full;
            Rect card = _sleepCard.worldBound;
            Rect root = _root.worldBound;
            _titleTip.style.left = card.xMin - root.xMin;
            _titleTip.style.top = card.yMax - root.yMin + 6f;
            _titleTip.style.maxWidth = Mathf.Max(240f, card.width);
            _titleTip.style.display = DisplayStyle.Flex;
        }

        public void SetTier(string title, Color color)
        {
            _tierTitleCache = (title ?? "").ToUpperInvariant();
            if (_tierText != null)
            {
                _tierText.text = _tierTitleCache;
                _tierText.style.color = color;
            }
            if (_tierGlyph is Label tierGlyphLbl) tierGlyphLbl.style.color = color;
            if (_tierCard != null) _tierCard.style.borderLeftColor = color;
            RefreshUnifiedSleepKicker();

            // Harmoniza a barra líquida com a paleta do Tier do sonho
            _barPrimary = color;
            bool isCrimson = color.r > 0.7f && color.g < 0.35f;
            bool isCyan = color.b > 0.6f && color.g > 0.55f;
            _barSecondary = isCrimson
                ? new Color(1.00f, 0.54f, 0.18f, 1f)
                : (isCyan ? new Color(0.98f, 0.80f, 0.36f, 1f) : new Color(0.54f, 0.40f, 0.96f, 1f));
            _lineChrome?.SetAccent(_barPrimary, _barSecondary);
            _sleepBarCanvas?.MarkDirtyRepaint();
        }

        public void SetHints(string s)
        {
            if (_hintText != null) _hintText.text = s ?? "";
            if (_hintsBar != null)
                _hintsBar.style.display = (!_unifiedHudMode && !string.IsNullOrEmpty(s)) ? DisplayStyle.Flex : DisplayStyle.None;
        }

        public void SetRegion(string s)
        {
            _regionCache = s ?? "";
            RefreshUnifiedSleepKicker();
            if (_regionText == null || _regionText.text == s) return;
            _regionText.text = _regionCache;
            _regionT = 4f;
        }

        public void SetPrompt(string s)
        {
            if (SuppressLegacyPrompt) s = null;
            if (_promptText != null) _promptText.text = s ?? "";
            if (_promptPill != null)
                _promptPill.style.opacity = string.IsNullOrEmpty(s) ? 0f : 1f;
        }

        public void ShowLine(string s, float seconds)
        {
            if (_lineText != null) _lineText.text = s ?? "";
            _lineT = seconds;
            _lineChrome?.Repaint();
        }

        public void Toast(string s, float seconds = 3f)
        {
            if (_toastText != null) _toastText.text = s ?? "";
            _toastT = seconds;
        }

        public void Flash(Color c, float seconds)
        {
            _flashColor = c;
            _flashT = seconds;
            _flashDur = seconds;
        }

        public void SetSleep(float remaining01, float remainingSeconds)
        {
            _sleepFill01 = Mathf.Clamp01(remaining01);
            _sleepRemainingSec = Mathf.Max(0f, remainingSeconds);
            bool urgent = _sleepRemainingSec <= 15f;
            _sleepUrgent = urgent;

            int totalSec = Mathf.CeilToInt(_sleepRemainingSec);
            int mins = Mathf.Clamp(totalSec / 60, 0, 99);
            int secs = totalSec % 60;
            string digits = $"{mins:00}{secs:00}";

            if (_digitChars != null && _digitBoxes != null)
            {
                for (int i = 0; i < 4; i++)
                {
                    char c = digits[i];
                    if (_lastDigits.Length == 4 && _lastDigits[i] != c)
                    {
                        _digitPopTimers[i] = 0.16f;
                        _digitBoxes[i]?.AddToClassList("dreamhud-digit-box--pop");
                    }
                    if (_digitChars[i] != null)
                    {
                        _digitChars[i].text = c.ToString();
                        _digitChars[i].EnableInClassList("dreamhud-digit-char--urgent", urgent);
                    }
                    _digitBoxes[i]?.EnableInClassList("dreamhud-digit-box--urgent", urgent);
                }
            }
            _lastDigits = digits;

            if (_sleepCard != null)
                _sleepCard.EnableInClassList("dreamhud-sleep-card--urgent", urgent);

            if (_pctPillLbl != null)
            {
                int pct = Mathf.Clamp(Mathf.RoundToInt(_sleepFill01 * 100f), 0, 100);
                _pctPillLbl.text = $"{pct}%";
                _pctPillLbl.EnableInClassList("dreamhud-pct-pill--urgent", urgent);
            }

            _sleepBarCanvas?.MarkDirtyRepaint();
        }

        public void SetWarning(float alpha)
        {
            _vignetteAlpha = Mathf.Clamp01(alpha);
            _vignetteEl?.MarkDirtyRepaint();
        }

        public void SetHpVisible(bool v)
        {
            _hpVisible = v && !_unifiedHudMode;
            if (_hpCard != null)
                _hpCard.style.display = _hpVisible ? DisplayStyle.Flex : DisplayStyle.None;
        }

        public void SetHp(float k)
        {
            _hpFill01 = Mathf.Clamp01(k);
            if (_hpNumLbl != null)
                _hpNumLbl.text = $"{Mathf.RoundToInt(_hpFill01 * 100f)}%";
            _hpBarCanvas?.MarkDirtyRepaint();
        }

        public void SetVignetteTint(Color c)
        {
            _vignetteTint = c;
            _vignetteEl?.MarkDirtyRepaint();
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            _elapsed += dt;

            // Pulso suave do separador ":" e remoção do pop de dígito
            if (_colonLbl != null)
            {
                float cPulse = 0.45f + 0.55f * Mathf.Abs(Mathf.Sin(_elapsed * (_sleepUrgent ? 6.2f : 3.14159f)));
                _colonLbl.style.opacity = cPulse;
            }
            for (int i = 0; i < 4; i++)
            {
                if (_digitPopTimers[i] > 0f)
                {
                    _digitPopTimers[i] -= dt;
                    if (_digitPopTimers[i] <= 0f)
                        _digitBoxes?[i]?.RemoveFromClassList("dreamhud-digit-box--pop");
                }
            }

            // Repintura fluida das barras líquidas Painter2D
            _sleepBarCanvas?.MarkDirtyRepaint();
            if (_hpVisible) _hpBarCanvas?.MarkDirtyRepaint();

            if (_lineT > 0f) _lineT -= dt;
            float la = Mathf.Clamp01(_lineT / 0.3f);
            if (_lineBox != null) _lineBox.style.opacity = la;
            if (la > 0.005f) _lineChrome?.Repaint();

            if (_toastT > 0f) _toastT -= dt;
            if (_toastPill != null) _toastPill.style.opacity = Mathf.Clamp01(_toastT / 0.4f);

            if (_regionT > 0f) _regionT -= dt;
            if (_regionText != null) _regionText.style.opacity = Mathf.Clamp01(_regionT / 0.8f);

            if (_flashT > 0f)
            {
                _flashT -= dt;
                float k = _flashDur > 0f ? _flashT / _flashDur : 0f;
                float a = k > 0.5f ? (1f - k) * 2f : k * 2f;
                if (_flashEl != null)
                {
                    _flashEl.style.backgroundColor = new Color(_flashColor.r, _flashColor.g, _flashColor.b, 1f);
                    _flashEl.style.opacity = Mathf.Clamp01(a);
                }
            }
            else if (_flashEl != null && _flashEl.style.opacity.value > 0f)
            {
                _flashEl.style.opacity = 0f;
            }
        }

        /// <summary>Meio do flash (tela coberta): hora de teleportar sem o jogador ver o salto.</summary>
        public bool FlashAtPeak => _flashT > 0f && _flashDur > 0f && _flashT <= _flashDur * 0.5f;
    }
}
