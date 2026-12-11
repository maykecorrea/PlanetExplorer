using System;
using System.Collections.Generic;
using PlanetDiscover.Backend;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Base;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.TimeEvents;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Header Bar principal (Full HD UGUI) do Planet Discover:
    /// - Esquerda: Badge clicável do Herói + Barras de Vida (HP) e Mana (MP) com preenchimento dinâmico
    /// - Centro-Esquerda: Os 3 Recursos Planetários (Metais, Matéria Orgânica, Minerais) + Ouro
    /// - Centro-Direita: Relógio Mundial 24h (hora real/simulada, Dia, fase solar/noturna e planeta)
    /// - Direita: Atalhos rápidos, Menu dropdown de sistemas e botão de Opções/Configurações (⚙)
    /// </summary>
    public class HudHeaderBar : MonoBehaviour
    {
        public const float HeaderHeight = 74f;

        private GameBootstrapController _ctrl;
        private GameHUDController _hud;
        private Font _font;

        // Vitals (Vida & Mana)
        private Text _heroNameText;
        private RectTransform _hpFillRect;
        private RectTransform _hpShimmerRect;
        private Text _hpValueText;
        private GameObject _hpTooltipObj;
        private Text _hpTooltipText;
        private float _hpTargetPct = 1f;
        private float _hpDisplayPct = 1f;

        private RectTransform _mpFillRect;
        private RectTransform _mpShimmerRect;
        private Text _mpValueText;
        private GameObject _mpTooltipObj;
        private Text _mpTooltipText;
        private float _mpTargetPct = 1f;
        private float _mpDisplayPct = 1f;

        private static readonly Dictionary<string, Sprite> _hudIconCache = new Dictionary<string, Sprite>();

        // 3 Recursos + Ouro
        private Text _metalsValueText;
        private Text _organicValueText;
        private Text _mineralsValueText;
        private Text _goldValueText;

        // Relógio Mundial
        private Image _clockPhaseDot;
        private Text _clockTimeText;
        private Text _clockSubText;

        // Menus (Dropdown de Sistemas + Modal de Opções/Conf)
        private GameObject _systemsMenuPanel;
        private GameObject _optionsModalPanel;

        // Botões controlados por Modo DEV e desbloqueio da Base Planetária (1º planeta conquistado)
        private GameObject _topMapaBtnObj;
        private Text _topMapaBtnText;
        private GameObject _dev34HeroesBtnObj;
        private GameObject _dropdownSkirmishDevBtnObj;
        private GameObject _dropdownBaseUpgradesBtnObj;
        private GameObject _dropdownAnimalsBtnObj;
        private GameSession _lastRefreshedSession;

        // Controles do Modal de Configurações (Som, Gráficos, Idiomas)
        private Text _optTitleText;
        private Text _optSoundHeaderText;
        private Text _optMusicLabelText;
        private Slider _optMusicSlider;
        private Text _optSfxLabelText;
        private Slider _optSfxSlider;
        private Text _optGraphicsHeaderText;
        private Text _optShadowsLabelText;
        private Image _optShadowsOnBg;
        private Image _optShadowsOffBg;
        private Text _optSuperHdLabelText;
        private Image _optSuperHdOnBg;
        private Image _optSuperHdOffBg;
        private Text _optFullscreenLabelText;
        private Image _optFullscreenOnBg;
        private Image _optFullscreenOffBg;
        private Text _optVSyncLabelText;
        private Image _optVSyncOnBg;
        private Image _optVSyncOffBg;
        private Text _optResLabelText;
        private Image _optResHighBg;
        private Image _optResMedBg;
        private Image _optResLowBg;
        private Text _optResHighTxt;
        private Text _optResMedTxt;
        private Text _optResLowTxt;
        private Text _optLangHeaderText;
        private readonly Image[] _optLangBgs = new Image[7];
        private Text _optSaveBtnText;
        private Text _optLoadBtnText;
        private Text _optCloseBtnText;
        private static Sprite _gearIconSprite;
        private static Sprite _bookIconSprite;

        public bool IsOptionsOpen => _optionsModalPanel != null && _optionsModalPanel.activeSelf;
        public bool IsSystemsMenuOpen => _systemsMenuPanel != null && _systemsMenuPanel.activeSelf;

        // Propriedades de leitura para testes/diagnóstico
        public string DisplayedHpText => _hpValueText != null ? _hpValueText.text : "";
        public string DisplayedMpText => _mpValueText != null ? _mpValueText.text : "";
        public string DisplayedHpTooltipText => _hpTooltipText != null ? _hpTooltipText.text : "";
        public string DisplayedMpTooltipText => _mpTooltipText != null ? _mpTooltipText.text : "";
        public string DisplayedMetalsText => _metalsValueText != null ? _metalsValueText.text : "";
        public string DisplayedOrganicText => _organicValueText != null ? _organicValueText.text : "";
        public string DisplayedMineralsText => _mineralsValueText != null ? _mineralsValueText.text : "";
        public string DisplayedClockText => _clockTimeText != null ? _clockTimeText.text : "";

        private void Update()
        {
            // Transição fluida estilo CSS (ease-out) para as barras de Vida e Mana
            float dt = Time.unscaledDeltaTime;
            if (dt > 0f)
            {
                float speed = Mathf.Clamp01(dt * 9.5f);
                _hpDisplayPct = Mathf.Lerp(_hpDisplayPct, _hpTargetPct, speed);
                _mpDisplayPct = Mathf.Lerp(_mpDisplayPct, _mpTargetPct, speed);

                if (_hpFillRect != null)
                    _hpFillRect.anchorMax = new Vector2(_hpDisplayPct, 1f);
                if (_mpFillRect != null)
                    _mpFillRect.anchorMax = new Vector2(_mpDisplayPct, 1f);

                // Shimmer luminoso deslizando suavemente sobre as barras
                float phase = Mathf.Repeat(Time.unscaledTime * 0.42f, 1.4f) - 0.2f;
                UpdateShimmer(_hpShimmerRect, phase);
                UpdateShimmer(_mpShimmerRect, Mathf.Repeat(phase + 0.55f, 1.4f) - 0.2f);
            }
        }

        private static void UpdateShimmer(RectTransform shimmer, float phase)
        {
            if (shimmer == null) return;
            float xMin = Mathf.Clamp01(phase);
            float xMax = Mathf.Clamp01(phase + 0.22f);
            shimmer.anchorMin = new Vector2(xMin, 0f);
            shimmer.anchorMax = new Vector2(xMax, 1f);
        }

        public void Initialize(GameBootstrapController controller, GameHUDController hud, Transform canvasRoot, Font font)
        {
            _ctrl = controller;
            _hud = hud;
            _font = font ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            BuildHeaderBar(canvasRoot);
            BuildSystemsDropdown(canvasRoot);
            BuildOptionsModal(canvasRoot);

            DevModeController.OnDevModeChanged -= HandleDevModeChanged;
            DevModeController.OnDevModeChanged += HandleDevModeChanged;
            RefreshGatedButtons(_lastRefreshedSession);
        }

        private void OnDestroy()
        {
            DevModeController.OnDevModeChanged -= HandleDevModeChanged;
        }

        private void HandleDevModeChanged(bool _)
        {
            RefreshGatedButtons(_lastRefreshedSession);
        }

        private void RefreshGatedButtons(GameSession session)
        {
            bool dev = DevModeController.IsDevModeEnabled;
            bool baseUnlocked = session != null ? session.CanAccessPlanetaryBase(dev) : dev;

            if (_dev34HeroesBtnObj != null) _dev34HeroesBtnObj.SetActive(dev);
            if (_dropdownSkirmishDevBtnObj != null) _dropdownSkirmishDevBtnObj.SetActive(dev);
            if (_dropdownBaseUpgradesBtnObj != null) _dropdownBaseUpgradesBtnObj.SetActive(baseUnlocked);
            if (_dropdownAnimalsBtnObj != null) _dropdownAnimalsBtnObj.SetActive(baseUnlocked);

            if (_topMapaBtnText != null)
            {
                if (session != null && session.IsInChapter01KharDun)
                    _topMapaBtnText.text = "Khar-Dûn";
                else if (baseUnlocked)
                    _topMapaBtnText.text = "Base";
                else
                    _topMapaBtnText.text = "Nave-Mãe";
            }
        }

        public void ToggleOptionsModal()
        {
            // Usa o novo modal AAA SettingsModalPanel (UI Toolkit) em vez do modal UGUI legado!
            if (_ctrl?.ExclusiveUI?.SettingsModal != null)
            {
                if (_systemsMenuPanel != null) _systemsMenuPanel.SetActive(false);
                if (_optionsModalPanel != null) _optionsModalPanel.SetActive(false);
                if (_ctrl.ExclusiveUI.ThemeManager != null &&
                    _ctrl.ExclusiveUI.ThemeManager.ActivePanel == PlanetDiscover.Presentation.UI.ExclusivePanelId.Settings)
                {
                    _ctrl.ExclusiveUI.SettingsModal.CloseSettings();
                }
                else
                {
                    bool fromMenu = _ctrl.ExclusiveUI.ThemeManager != null &&
                                    _ctrl.ExclusiveUI.ThemeManager.IsBlockingFrontendScreenOpen;
                    _ctrl.ExclusiveUI.SettingsModal.Open(returnToMainMenu: fromMenu);
                }
                return;
            }

            if (_optionsModalPanel == null) return;
            bool next = !_optionsModalPanel.activeSelf;
            if (next && _systemsMenuPanel != null) _systemsMenuPanel.SetActive(false);
            _optionsModalPanel.SetActive(next);
            if (next) RefreshOptionsLabels();
        }

        public void CloseOptionsModal()
        {
            if (_optionsModalPanel != null) _optionsModalPanel.SetActive(false);
        }

        public void ToggleSystemsMenu()
        {
            if (_systemsMenuPanel == null) return;
            bool next = !_systemsMenuPanel.activeSelf;
            if (next && _optionsModalPanel != null) _optionsModalPanel.SetActive(false);
            _systemsMenuPanel.SetActive(next);
        }

        public void CloseAllMenus()
        {
            if (_systemsMenuPanel != null) _systemsMenuPanel.SetActive(false);
            if (_optionsModalPanel != null) _optionsModalPanel.SetActive(false);
        }

        public void Refresh(GameSession session)
        {
            if (session == null) return;
            _lastRefreshedSession = session;
            RefreshGatedButtons(session);

            HudHeaderSnapshot snap = session.GetHudHeaderSnapshot();

            // 1. Vida (HP) e Mana (MP) do Herói principal + Data e Hora do Sol Central Cósmico ao lado do nome
            string cosmicInline = session.Clock != null
                ? session.Clock.FormatCosmicDateAndTimeCompact()
                : $"☀ Sol Central · D{snap.Day:00} · {snap.Hour:00}:{snap.Minute:00}";
            if (_heroNameText != null)
                _heroNameText.text = $"{snap.HeroName}  Nv.{snap.HeroLevel}  ·  {cosmicInline}";

            _hpTargetPct = snap.HpNormalized;
            if (!Application.isPlaying) _hpDisplayPct = _hpTargetPct;
            if (_hpFillRect != null)
                _hpFillRect.anchorMax = new Vector2(_hpDisplayPct, 1f);
            if (_hpValueText != null)
                _hpValueText.text = $"{snap.HpPercentInt}%";
            if (_hpTooltipText != null)
                _hpTooltipText.text = $"Vida: {snap.HpCurrent} / {snap.HpMax}";

            _mpTargetPct = snap.MpNormalized;
            if (!Application.isPlaying) _mpDisplayPct = _mpTargetPct;
            if (_mpFillRect != null)
                _mpFillRect.anchorMax = new Vector2(_mpDisplayPct, 1f);
            if (_mpValueText != null)
                _mpValueText.text = $"{snap.MpPercentInt}%";
            if (_mpTooltipText != null)
                _mpTooltipText.text = $"Mana: {snap.MpCurrent} / {snap.MpMax}";

            // 2. Os 3 Recursos Planetários + Soberanos (moeda oficial)
            if (_metalsValueText != null) _metalsValueText.text = snap.Metals.ToString();
            if (_organicValueText != null) _organicValueText.text = snap.OrganicMatter.ToString();
            if (_mineralsValueText != null) _mineralsValueText.text = snap.Minerals.ToString();
            if (_goldValueText != null) _goldValueText.text = $"{snap.Gold:N0}";

            // 3. Relógio do Sol Central Cósmico (ciclo 24h · dormir = 12h)
            string phaseName = GalacticClock.GetPhaseDisplayName(snap.DayPhase);

            if (_clockTimeText != null)
                _clockTimeText.text = session.Clock != null
                    ? session.Clock.FormatCosmicDateAndTimeCompact()
                    : $"{snap.Hour:00}:{snap.Minute:00} · Dia {snap.Day}";
            if (_clockSubText != null)
                _clockSubText.text = $"{snap.PlanetName} · {phaseName} (Sol Central)";
            if (_clockPhaseDot != null)
                _clockPhaseDot.color = ResolvePhaseColor(snap.DayPhase);

            if (IsOptionsOpen)
                RefreshOptionsLabels();
        }

        private static Color ResolvePhaseColor(PlanetaryDayPhase phase)
        {
            switch (phase)
            {
                case PlanetaryDayPhase.Dawn: return new Color(0.98f, 0.72f, 0.34f, 1f);
                case PlanetaryDayPhase.Day: return new Color(1.00f, 0.90f, 0.35f, 1f);
                case PlanetaryDayPhase.Dusk: return new Color(0.96f, 0.48f, 0.28f, 1f);
                default: return new Color(0.40f, 0.72f, 1.00f, 1f);
            }
        }

        private void BuildHeaderBar(Transform root)
        {
            // Layout Aion 2 AAA: SEM barra opaca gigante bloqueando o topo da tela!
            // - Canto Superior Esquerdo: faixa fina translúcida de Moeda (Soberanos) e 3 Recursos
            // - Centro Superior: 100% LIVRE para a Barra de Vida do Monstro / Chefe (CombatTargetHeaderHud)
            // - Canto Superior Direito: ícones compactos de utilidades + micro-relógio acima do Minimapa

            // ===== 1. TOPO-ESQUERDO: FAIXA ULTRA-COMPACTA DE RECURSOS & SOBERANOS =====
            var resStrip = CreateRectPanel(root, "AionTopLeftCurrencyStrip",
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(12f, -8f), new Vector2(410f, 32f),
                new Color(0.03f, 0.05f, 0.09f, 0.62f));
            var resOut = resStrip.AddComponent<Outline>();
            resOut.effectColor = new Color(0.62f, 0.52f, 0.30f, 0.36f);
            resOut.effectDistance = new Vector2(1f, -1f);

            var resLayout = resStrip.AddComponent<HorizontalLayoutGroup>();
            resLayout.padding = new RectOffset(8, 8, 3, 3);
            resLayout.spacing = 6f;
            resLayout.childForceExpandWidth = true;
            resLayout.childForceExpandHeight = true;

            _goldValueText = CreateResourcePill(resStrip.transform, "Sob.", new Color(0.96f, 0.80f, 0.32f), "icon_res_gold");
            _metalsValueText = CreateResourcePill(resStrip.transform, "Met.", new Color(0.42f, 0.76f, 0.96f), "icon_res_metals");
            _organicValueText = CreateResourcePill(resStrip.transform, "Org.", new Color(0.36f, 0.86f, 0.54f), "icon_res_organic");
            _mineralsValueText = CreateResourcePill(resStrip.transform, "Min.", new Color(0.80f, 0.54f, 0.98f), "icon_res_minerals");

            // ===== 2. BACKING OCULTO DE VITAIS (mantém 100% compatibilidade com propriedades & testes) =====
            // Os vitais reais (HP/MP/TP) agora brilham no Dock Simétrico Inferior estilo Aion 2!
            var hiddenVitals = CreateRectPanel(root, "LegacyVitalsBacking",
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(-2000f, 2000f), new Vector2(260f, 48f),
                new Color(0f, 0f, 0f, 0f));
            hiddenVitals.SetActive(false);

            _heroNameText = CreateText(hiddenVitals.transform, "HeroNameTxt", "Herói Nv.1", 12, TextAnchor.MiddleLeft,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, FontStyle.Bold, Color.white);
            BuildVitalBar(hiddenVitals.transform, "HpBar",
                new Vector2(0f, 0.5f), new Vector2(1f, 1f),
                new Color(0.16f, 0.05f, 0.08f, 0.96f), new Color(0.88f, 0.18f, 0.25f, 1f), new Color(1f, 0.42f, 0.48f, 0.85f),
                "icon_vital_hp", "♥", "100%", "Vida: 130 / 130",
                out _hpFillRect, out _hpShimmerRect, out _hpValueText, out _hpTooltipObj, out _hpTooltipText);
            BuildVitalBar(hiddenVitals.transform, "MpBar",
                new Vector2(0f, 0f), new Vector2(1f, 0.5f),
                new Color(0.05f, 0.09f, 0.22f, 0.96f), new Color(0.14f, 0.56f, 0.98f, 1f), new Color(0.45f, 0.85f, 1f, 0.85f),
                "icon_vital_mp", "◆", "100%", "Mana: 40 / 40",
                out _mpFillRect, out _mpShimmerRect, out _mpValueText, out _mpTooltipObj, out _mpTooltipText);

            // ===== 3. TOPO-DIREITO: ÍCONES COMPACTOS ESTILO AION 2 + MINI-RELÓGIO =====
            var topRightDock = CreateRectPanel(root, "AionTopRightUtilityDock",
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-12f, -8f), new Vector2(396f, 34f),
                new Color(0.03f, 0.05f, 0.09f, 0.66f));
            var trOut = topRightDock.AddComponent<Outline>();
            trOut.effectColor = new Color(0.62f, 0.52f, 0.30f, 0.36f);
            trOut.effectDistance = new Vector2(1f, -1f);

            var actionsRow = new GameObject("HeaderActions", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            actionsRow.transform.SetParent(topRightDock.transform, false);
            var aRt = (RectTransform)actionsRow.transform;
            aRt.anchorMin = Vector2.zero;
            aRt.anchorMax = Vector2.one;
            aRt.offsetMin = new Vector2(4f, 3f);
            aRt.offsetMax = new Vector2(-4f, -3f);

            var hl = actionsRow.GetComponent<HorizontalLayoutGroup>();
            hl.spacing = 4f;
            hl.childForceExpandWidth = true;
            hl.childForceExpandHeight = true;

            var mapaBtn = CreateHeaderButton(actionsRow.transform, "Nave-Mãe", new Color(0.14f, 0.34f, 0.24f), () =>
            {
                CloseAllMenus();
                if (_ctrl?.Session != null && !_ctrl.Session.IsInChapter01KharDun && !_ctrl.Session.CanAccessPlanetaryBase(DevModeController.IsDevModeEnabled))
                    _ctrl.EnterMotherShipHub();
                else
                    _ctrl?.SwitchMode(GameModeState.FarmAndExplore);
            });
            _topMapaBtnObj = mapaBtn.gameObject;
            _topMapaBtnText = mapaBtn.GetComponentInChildren<Text>();

            CreateHeaderButton(actionsRow.transform, "Espaço", new Color(0.14f, 0.28f, 0.50f), () => { CloseAllMenus(); _ctrl?.SwitchMode(GameModeState.StarMap); });
            var dev34Btn = CreateHeaderButton(actionsRow.transform, "34 Heróis", new Color(0.52f, 0.38f, 0.12f), () => { CloseAllMenus(); _ctrl?.ExclusiveUI?.ToggleLive3DCharacterClassSwitcher(); });
            _dev34HeroesBtnObj = dev34Btn.gameObject;
            _dev34HeroesBtnObj.SetActive(DevModeController.IsDevModeEnabled);
            CreateHeaderButton(actionsRow.transform, "Ficha", new Color(0.16f, 0.36f, 0.48f), () => { CloseAllMenus(); _ctrl?.ToggleCharacterModal(); });
            CreateBookBestiaryButton(actionsRow.transform, () => { CloseAllMenus(); _ctrl?.ExclusiveUI?.ToggleBestiaryCodex(); });
            CreateHeaderButton(actionsRow.transform, "Menu", new Color(0.20f, 0.24f, 0.34f), ToggleSystemsMenu);
            CreateGearSettingsButton(actionsRow.transform, ToggleOptionsModal);

            // Mini-pílula discreta do Relógio Mundial logo à esquerda da faixa superior direita (sem poluir o centro!)
            var clockCard = CreateRectPanel(root, "WorldClockCompactPill",
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-416f, -8f), new Vector2(168f, 34f),
                new Color(0.03f, 0.05f, 0.09f, 0.58f));
            var dotGo = CreateCard(clockCard.transform, "PhaseDot",
                new Vector2(0.04f, 0.34f), new Vector2(0.095f, 0.66f),
                new Color(1f, 0.9f, 0.35f, 1f));
            _clockPhaseDot = dotGo.GetComponent<Image>();

            _clockTimeText = CreateText(clockCard.transform, "ClockTime", "12:00:00 · Dia 1", 11, TextAnchor.MiddleLeft,
                new Vector2(0.13f, 0.46f), new Vector2(0.97f, 0.96f), Vector2.zero, Vector2.zero, FontStyle.Bold, new Color(0.95f, 0.97f, 1f));

            _clockSubText = CreateText(clockCard.transform, "ClockSub", "Terra Nova · Dia", 9, TextAnchor.MiddleLeft,
                new Vector2(0.13f, 0.04f), new Vector2(0.97f, 0.48f), Vector2.zero, Vector2.zero, FontStyle.Normal, new Color(0.68f, 0.80f, 0.94f));
        }

        private static Sprite LoadHudIcon(string iconName)
        {
            if (string.IsNullOrEmpty(iconName)) return null;
            if (_hudIconCache.TryGetValue(iconName, out var cached) && cached != null)
                return cached;

            var sprite = Resources.Load<Sprite>("Textures/HUD/" + iconName);
            if (sprite == null)
            {
                var tex = Resources.Load<Texture2D>("Textures/HUD/" + iconName);
                if (tex != null)
                {
                    sprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
                }
            }
            if (sprite != null)
                _hudIconCache[iconName] = sprite;
            return sprite;
        }

        private void BuildVitalBar(
            Transform parent,
            string name,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Color bgColor,
            Color fillColor,
            Color glowColor,
            string iconName,
            string fallbackGlyph,
            string initialPercentLabel,
            string initialTooltipLabel,
            out RectTransform fillRect,
            out RectTransform shimmerRect,
            out Text labelText,
            out GameObject tooltipObj,
            out Text tooltipText)
        {
            var row = CreateCard(parent, name, anchorMin, anchorMax, new Color(bgColor.r, bgColor.g, bgColor.b, 0.96f));
            var outline = row.AddComponent<Outline>();
            outline.effectColor = new Color(glowColor.r, glowColor.g, glowColor.b, 0.45f);
            outline.effectDistance = new Vector2(1f, -1f);

            // Badge circular/quadrado do ícone exclusivo (Vida ♡ / Mana ◆)
            var iconHolder = CreateCard(row.transform, "IconBadge",
                new Vector2(0.01f, 0.06f), new Vector2(0.145f, 0.94f),
                new Color(0.05f, 0.08f, 0.14f, 0.92f));
            var iconSprite = LoadHudIcon(iconName);
            if (iconSprite != null)
            {
                var iconGo = new GameObject("IconImg", typeof(RectTransform), typeof(Image));
                iconGo.transform.SetParent(iconHolder.transform, false);
                var iRt = (RectTransform)iconGo.transform;
                iRt.anchorMin = new Vector2(0.08f, 0.08f);
                iRt.anchorMax = new Vector2(0.92f, 0.92f);
                iRt.offsetMin = Vector2.zero;
                iRt.offsetMax = Vector2.zero;
                var iImg = iconGo.GetComponent<Image>();
                iImg.sprite = iconSprite;
                iImg.preserveAspect = true;
                iImg.raycastTarget = false;
            }
            else
            {
                CreateText(iconHolder.transform, "Glyph", fallbackGlyph, 14, TextAnchor.MiddleCenter,
                    Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, FontStyle.Bold, glowColor);
            }

            // Trilho da barra com preenchimento fluido + gloss superior + shimmer animado (efeito CSS)
            var track = CreateCard(row.transform, "Track",
                new Vector2(0.16f, 0.10f), new Vector2(0.985f, 0.90f),
                new Color(bgColor.r * 0.7f, bgColor.g * 0.7f, bgColor.b * 0.7f, 0.98f));
            track.AddComponent<RectMask2D>();

            var fill = CreateCard(track.transform, "Fill", Vector2.zero, Vector2.one, fillColor);
            fillRect = (RectTransform)fill.transform;
            fill.GetComponent<Image>().raycastTarget = false;

            // Gloss especular na metade superior da barra
            var gloss = CreateCard(fill.transform, "TopGloss",
                new Vector2(0f, 0.52f), new Vector2(1f, 1f),
                new Color(1f, 1f, 1f, 0.22f));
            gloss.GetComponent<Image>().raycastTarget = false;

            // Faixa de shimmer fluido deslizando
            var shimmer = CreateCard(fill.transform, "Shimmer",
                new Vector2(0f, 0f), new Vector2(0.20f, 1f),
                new Color(1f, 1f, 1f, 0.16f));
            shimmerRect = (RectTransform)shimmer.transform;
            shimmer.GetComponent<Image>().raycastTarget = false;

            // Texto em porcentagem (ex: 100%) com sombra suave
            labelText = CreateText(track.transform, "Label", initialPercentLabel, 13, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, FontStyle.Bold, Color.white);
            var txtShadow = labelText.gameObject.AddComponent<Shadow>();
            txtShadow.effectColor = new Color(0f, 0f, 0f, 0.85f);
            txtShadow.effectDistance = new Vector2(1f, -1f);

            // Tooltip flutuante abaixo da barra: abre ao passar o mouse mostrando o total absoluto (ex: Vida: 130 / 130)
            tooltipObj = CreateRectPanel(row.transform, "AbsoluteTooltip",
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 1f),
                new Vector2(0f, -6f), new Vector2(168f, 28f),
                new Color(0.04f, 0.08f, 0.16f, 0.98f));
            var ttOutline = tooltipObj.AddComponent<Outline>();
            ttOutline.effectColor = glowColor;
            ttOutline.effectDistance = new Vector2(1f, -1f);
            tooltipText = CreateText(tooltipObj.transform, "TooltipTxt", initialTooltipLabel, 12, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(6f, 2f), new Vector2(-6f, -2f), FontStyle.Bold, new Color(0.95f, 0.98f, 1f));
            tooltipObj.SetActive(false);

            // Trigger de hover estilo CSS (exibe tooltip + intensifica borda/escala)
            var hover = row.AddComponent<HudHoverTooltipTrigger>();
            hover.Setup(tooltipObj, outline,
                new Color(glowColor.r, glowColor.g, glowColor.b, 0.45f),
                new Color(glowColor.r, glowColor.g, glowColor.b, 1.00f));
        }

        private Text CreateResourcePill(Transform parent, string title, Color accent, string iconName)
        {
            var pill = new GameObject("Res_" + title, typeof(RectTransform), typeof(Image));
            pill.transform.SetParent(parent, false);
            var bg = pill.GetComponent<Image>();
            bg.color = new Color(0.09f, 0.14f, 0.23f, 0.95f);

            var outline = pill.AddComponent<Outline>();
            outline.effectColor = new Color(accent.r, accent.g, accent.b, 0.35f);
            outline.effectDistance = new Vector2(1f, -1f);

            // Barra lateral colorida identificando o recurso
            CreateCard(pill.transform, "Accent", new Vector2(0f, 0f), new Vector2(0.06f, 1f), accent);

            // Ícone 3D do Ultimate RPG Items Bundle
            var iconSprite = LoadHudIcon(iconName);
            float textLeft = 0.12f;
            if (iconSprite != null)
            {
                var iconGo = new GameObject("Icon", typeof(RectTransform), typeof(Image));
                iconGo.transform.SetParent(pill.transform, false);
                var iRt = (RectTransform)iconGo.transform;
                iRt.anchorMin = new Vector2(0.09f, 0.12f);
                iRt.anchorMax = new Vector2(0.38f, 0.88f);
                iRt.offsetMin = Vector2.zero;
                iRt.offsetMax = Vector2.zero;
                var iImg = iconGo.GetComponent<Image>();
                iImg.sprite = iconSprite;
                iImg.preserveAspect = true;
                iImg.raycastTarget = false;
                textLeft = 0.41f;
            }

            CreateText(pill.transform, "Title", title, 10, TextAnchor.MiddleLeft,
                new Vector2(textLeft, 0.52f), new Vector2(0.96f, 0.96f), Vector2.zero, Vector2.zero, FontStyle.Bold, accent);

            var valText = CreateText(pill.transform, "Value", "0", 14, TextAnchor.MiddleLeft,
                new Vector2(textLeft, 0.04f), new Vector2(0.96f, 0.54f), Vector2.zero, Vector2.zero, FontStyle.Bold, Color.white);

            // Hover suave estilo CSS nos 3 recursos + ouro
            var hover = pill.AddComponent<HudHoverTooltipTrigger>();
            hover.Setup(null, outline,
                new Color(accent.r, accent.g, accent.b, 0.35f),
                new Color(accent.r, accent.g, accent.b, 0.95f));

            return valText;
        }

        /// <summary>
        /// Efeito CSS-like de hover (elevação suave, brilho de borda e exibição de tooltip absoluto).
        /// </summary>
        private sealed class HudHoverTooltipTrigger : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
        {
            private GameObject _tooltip;
            private Outline _outline;
            private Color _normalOutline;
            private Color _hoverOutline;
            private bool _hovered;

            public void Setup(GameObject tooltip, Outline outline, Color normalOutline, Color hoverOutline)
            {
                _tooltip = tooltip;
                _outline = outline;
                _normalOutline = normalOutline;
                _hoverOutline = hoverOutline;
            }

            public void OnPointerEnter(PointerEventData eventData)
            {
                _hovered = true;
                if (_tooltip != null)
                {
                    _tooltip.SetActive(true);
                    _tooltip.transform.SetAsLastSibling();
                }
                if (_outline != null) _outline.effectColor = _hoverOutline;
            }

            public void OnPointerExit(PointerEventData eventData)
            {
                _hovered = false;
                if (_tooltip != null) _tooltip.SetActive(false);
                if (_outline != null) _outline.effectColor = _normalOutline;
            }

            private void Update()
            {
                float targetScale = _hovered ? 1.03f : 1.00f;
                float s = Mathf.Lerp(transform.localScale.x, targetScale, Mathf.Clamp01(Time.unscaledDeltaTime * 14f));
                transform.localScale = new Vector3(s, s, 1f);
            }
        }

        private void BuildSystemsDropdown(Transform root)
        {
            _systemsMenuPanel = CreateRectPanel(root, "SystemsDropdownPanel",
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-12f, -(HeaderHeight + 6f)), new Vector2(310f, 360f),
                new Color(0.05f, 0.08f, 0.15f, 0.97f));

            var vl = _systemsMenuPanel.AddComponent<VerticalLayoutGroup>();
            vl.padding = new RectOffset(12, 12, 12, 12);
            vl.spacing = 6f;
            vl.childForceExpandWidth = true;
            vl.childForceExpandHeight = true;

            CreateHeaderButton(_systemsMenuPanel.transform, "História / Missões", new Color(0.46f, 0.30f, 0.14f), () => { CloseAllMenus(); _hud?.ToggleTab(HudTab.StoryCampaign); });
            _dropdownSkirmishDevBtnObj = CreateHeaderButton(_systemsMenuPanel.transform, "[DEV] Combate Tático", new Color(0.56f, 0.18f, 0.20f), () => { CloseAllMenus(); _ctrl?.StartSkirmish(); }).gameObject;
            _dropdownSkirmishDevBtnObj.SetActive(DevModeController.IsDevModeEnabled);
            CreateHeaderButton(_systemsMenuPanel.transform, "Arena PvP", new Color(0.54f, 0.14f, 0.34f), () => { CloseAllMenus(); _hud?.ToggleTab(HudTab.PvPArena); });
            CreateHeaderButton(_systemsMenuPanel.transform, "Hangar & Frota", new Color(0.18f, 0.40f, 0.54f), () => { CloseAllMenus(); _hud?.ToggleTab(HudTab.Hangar); });
            CreateHeaderButton(_systemsMenuPanel.transform, "Inventário & Itens", new Color(0.22f, 0.28f, 0.38f), () => { CloseAllMenus(); _hud?.ToggleTab(HudTab.InventoryCraft); });
            CreateHeaderButton(_systemsMenuPanel.transform, "Classes & Jobs", new Color(0.22f, 0.28f, 0.38f), () => { CloseAllMenus(); _hud?.ToggleTab(HudTab.JobsAndExp); });
            _dropdownBaseUpgradesBtnObj = CreateHeaderButton(_systemsMenuPanel.transform, "Upgrades da Base", new Color(0.22f, 0.28f, 0.38f), () => { CloseAllMenus(); _hud?.ToggleTab(HudTab.BaseUpgrades); }).gameObject;
            CreateHeaderButton(_systemsMenuPanel.transform, "Comércio & Diplomacia", new Color(0.22f, 0.28f, 0.38f), () => { CloseAllMenus(); _hud?.ToggleTab(HudTab.TradeAndDiplomacy); });
            _dropdownAnimalsBtnObj = CreateHeaderButton(_systemsMenuPanel.transform, "Animais & Fazenda", new Color(0.22f, 0.28f, 0.38f), () => { CloseAllMenus(); _hud?.ToggleTab(HudTab.Animals); }).gameObject;

            _systemsMenuPanel.SetActive(false);
        }

        private void BuildOptionsModal(Transform root)
        {
            GameSettingsManager.EnsureLoaded();

            // Overlay escurecido em tela cheia
            _optionsModalPanel = CreateCard(root, "OptionsModalOverlay", Vector2.zero, Vector2.one, new Color(0f, 0f, 0f, 0.66f));

            var card = CreateRectPanel(_optionsModalPanel.transform, "OptionsCard",
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(660f, 720f),
                new Color(0.05f, 0.09f, 0.17f, 0.98f));

            // Borda superior azul-ciano brilhante
            CreateCard(card.transform, "TopAccent", new Vector2(0f, 0.992f), new Vector2(1f, 1f), new Color(0.18f, 0.66f, 1.00f, 1f));

            // Barra de título do modal
            var titleBar = CreateCard(card.transform, "TitleBar", new Vector2(0f, 0.90f), new Vector2(1f, 0.992f), new Color(0.08f, 0.18f, 0.34f, 1f));
            _optTitleText = CreateText(titleBar.transform, "TitleTxt", GameSettingsManager.T("title"), 20, TextAnchor.MiddleLeft,
                new Vector2(0.04f, 0f), new Vector2(0.84f, 1f), Vector2.zero, Vector2.zero, FontStyle.Bold, new Color(0.86f, 0.95f, 1f));

            var closeBtn = CreateCard(titleBar.transform, "CloseBtn", new Vector2(0.89f, 0.16f), new Vector2(0.97f, 0.84f), new Color(0.58f, 0.16f, 0.20f, 1f));
            closeBtn.AddComponent<Button>().onClick.AddListener(CloseOptionsModal);
            CreateText(closeBtn.transform, "X", "X", 16, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, FontStyle.Bold, Color.white);

            // Corpo de configurações
            var body = new GameObject("OptionsBody", typeof(RectTransform), typeof(VerticalLayoutGroup));
            body.transform.SetParent(card.transform, false);
            var bRt = (RectTransform)body.transform;
            bRt.anchorMin = new Vector2(0.04f, 0.03f);
            bRt.anchorMax = new Vector2(0.96f, 0.88f);
            bRt.offsetMin = Vector2.zero;
            bRt.offsetMax = Vector2.zero;

            var vl = body.GetComponent<VerticalLayoutGroup>();
            vl.spacing = 8f;
            vl.childForceExpandWidth = true;
            vl.childForceExpandHeight = false;
            vl.childControlHeight = true;

            // ===== SEÇÃO 1: SOM =====
            _optSoundHeaderText = CreateSectionHeader(body.transform, GameSettingsManager.T("sound"));
            CreateSliderRow(body.transform, "MusicRow", GameSettingsManager.MusicVolume,
                out _optMusicLabelText, out _optMusicSlider,
                val => { GameSettingsManager.SetMusicVolume(val); RefreshOptionsLabels(); });
            CreateSliderRow(body.transform, "SfxRow", GameSettingsManager.SfxVolume,
                out _optSfxLabelText, out _optSfxSlider,
                val => { GameSettingsManager.SetSfxVolume(val); RefreshOptionsLabels(); });

            // ===== SEÇÃO 2: GRÁFICOS =====
            _optGraphicsHeaderText = CreateSectionHeader(body.transform, GameSettingsManager.T("graphics"));
            CreateOnOffRow(body.transform, "ShadowsRow", out _optShadowsLabelText, out _optShadowsOnBg, out _optShadowsOffBg,
                () => { GameSettingsManager.SetShadowsEnabled(true); RefreshOptionsLabels(); },
                () => { GameSettingsManager.SetShadowsEnabled(false); RefreshOptionsLabels(); });
            CreateOnOffRow(body.transform, "SuperHdRow", out _optSuperHdLabelText, out _optSuperHdOnBg, out _optSuperHdOffBg,
                () => { GameSettingsManager.SetSuperHdEnabled(true); RefreshOptionsLabels(); },
                () => { GameSettingsManager.SetSuperHdEnabled(false); RefreshOptionsLabels(); });
            CreateOnOffRow(body.transform, "FullscreenRow", out _optFullscreenLabelText, out _optFullscreenOnBg, out _optFullscreenOffBg,
                () => { GameSettingsManager.SetFullscreenEnabled(true); RefreshOptionsLabels(); },
                () => { GameSettingsManager.SetFullscreenEnabled(false); RefreshOptionsLabels(); });
            CreateOnOffRow(body.transform, "VSyncRow", out _optVSyncLabelText, out _optVSyncOnBg, out _optVSyncOffBg,
                () => { GameSettingsManager.SetVSyncEnabled(true); RefreshOptionsLabels(); },
                () => { GameSettingsManager.SetVSyncEnabled(false); RefreshOptionsLabels(); });
            CreateResolutionRow(body.transform);

            // ===== SEÇÃO 3: IDIOMAS (EN, BR, PT, CH, FR, AL, AR UAE) =====
            _optLangHeaderText = CreateSectionHeader(body.transform, GameSettingsManager.T("languages"));
            CreateLanguagesGrid(body.transform);

            // A escolha de protagonista (Kael / Aelira) é exclusiva da Criação do Herói ao iniciar novo jogo.

            // ===== RODAPÉ: SALVAR / CARREGAR / FECHAR / SAIR DO JOGO =====
            var footerRow = CreateHorizontalRow(body.transform, "FooterActionsRow", 40f, 8f);
            var saveBtn = CreateHeaderButton(footerRow.transform, GameSettingsManager.T("save"), new Color(0.15f, 0.44f, 0.28f), () => { _ctrl?.SaveGame(); CloseOptionsModal(); });
            _optSaveBtnText = saveBtn.GetComponentInChildren<Text>();
            var loadBtn = CreateHeaderButton(footerRow.transform, GameSettingsManager.T("load"), new Color(0.36f, 0.30f, 0.16f), () => { _ctrl?.LoadGame(); CloseOptionsModal(); });
            _optLoadBtnText = loadBtn.GetComponentInChildren<Text>();
            var backBtn = CreateHeaderButton(footerRow.transform, GameSettingsManager.T("close"), new Color(0.16f, 0.30f, 0.52f), CloseOptionsModal);
            _optCloseBtnText = backBtn.GetComponentInChildren<Text>();
            CreateHeaderButton(footerRow.transform, "SAIR", new Color(0.62f, 0.16f, 0.20f), GameSettingsManager.QuitGameSafely);

            RefreshOptionsLabels();
            _optionsModalPanel.SetActive(false);
        }

        private Text CreateSectionHeader(Transform parent, string title)
        {
            var go = new GameObject("Sec_" + title, typeof(RectTransform), typeof(LayoutElement));
            go.transform.SetParent(parent, false);
            go.GetComponent<LayoutElement>().preferredHeight = 24f;
            return CreateText(go.transform, "Txt", title, 14, TextAnchor.MiddleLeft,
                Vector2.zero, Vector2.one, new Vector2(4f, 0f), Vector2.zero, FontStyle.Bold, new Color(0.36f, 0.78f, 1.00f));
        }

        private GameObject CreateHorizontalRow(Transform parent, string name, float height, float spacing)
        {
            var row = new GameObject(name, typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            row.transform.SetParent(parent, false);
            row.GetComponent<LayoutElement>().preferredHeight = height;
            var hl = row.GetComponent<HorizontalLayoutGroup>();
            hl.spacing = spacing;
            hl.childForceExpandWidth = true;
            hl.childForceExpandHeight = true;
            hl.childControlWidth = true;
            hl.childControlHeight = true;
            return row;
        }

        private void CreateSliderRow(Transform parent, string name, float initialVal, out Text labelText, out Slider slider, Action<float> onChanged)
        {
            var row = CreateHorizontalRow(parent, name, 36f, 10f);
            var bg = row.AddComponent<Image>();
            bg.color = new Color(0.08f, 0.13f, 0.23f, 0.92f);

            var lblHolder = new GameObject("LabelHolder", typeof(RectTransform), typeof(LayoutElement));
            lblHolder.transform.SetParent(row.transform, false);
            lblHolder.GetComponent<LayoutElement>().preferredWidth = 175f;
            lblHolder.GetComponent<LayoutElement>().flexibleWidth = 0f;
            labelText = CreateText(lblHolder.transform, "Lbl", "", 14, TextAnchor.MiddleLeft,
                Vector2.zero, Vector2.one, new Vector2(10f, 0f), Vector2.zero, FontStyle.Bold, Color.white);

            // Slider UGUI 0% --- 100%
            var sliderGo = new GameObject("Slider", typeof(RectTransform), typeof(Slider), typeof(LayoutElement));
            sliderGo.transform.SetParent(row.transform, false);
            sliderGo.GetComponent<LayoutElement>().flexibleWidth = 1f;

            var track = CreateCard(sliderGo.transform, "Track", new Vector2(0.03f, 0.36f), new Vector2(0.97f, 0.64f), new Color(0.14f, 0.22f, 0.36f, 1f));
            var fillArea = new GameObject("FillArea", typeof(RectTransform));
            fillArea.transform.SetParent(track.transform, false);
            var faRt = (RectTransform)fillArea.transform;
            faRt.anchorMin = Vector2.zero; faRt.anchorMax = Vector2.one; faRt.offsetMin = Vector2.zero; faRt.offsetMax = Vector2.zero;

            var fill = CreateCard(fillArea.transform, "Fill", Vector2.zero, Vector2.one, new Color(0.18f, 0.64f, 1.00f, 1f));
            var handleArea = new GameObject("HandleArea", typeof(RectTransform));
            handleArea.transform.SetParent(sliderGo.transform, false);
            var haRt = (RectTransform)handleArea.transform;
            haRt.anchorMin = new Vector2(0.03f, 0.15f); haRt.anchorMax = new Vector2(0.97f, 0.85f); haRt.offsetMin = Vector2.zero; haRt.offsetMax = Vector2.zero;

            var handle = CreateRectPanel(handleArea.transform, "Handle", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(18f, 24f), new Color(0.90f, 0.96f, 1.00f, 1f));

            slider = sliderGo.GetComponent<Slider>();
            slider.minValue = 0f;
            slider.maxValue = 1f;
            slider.fillRect = (RectTransform)fill.transform;
            slider.handleRect = (RectTransform)handle.transform;
            slider.targetGraphic = handle.GetComponent<Image>();
            slider.SetValueWithoutNotify(initialVal);
            slider.onValueChanged.AddListener(v => onChanged?.Invoke(v));
        }

        private void CreateOnOffRow(Transform parent, string name, out Text labelText, out Image onBg, out Image offBg, Action onEnable, Action onDisable)
        {
            var row = CreateHorizontalRow(parent, name, 36f, 8f);
            var bg = row.AddComponent<Image>();
            bg.color = new Color(0.08f, 0.13f, 0.23f, 0.92f);

            var lblHolder = new GameObject("LabelHolder", typeof(RectTransform), typeof(LayoutElement));
            lblHolder.transform.SetParent(row.transform, false);
            lblHolder.GetComponent<LayoutElement>().flexibleWidth = 1.4f;
            labelText = CreateText(lblHolder.transform, "Lbl", "", 14, TextAnchor.MiddleLeft,
                Vector2.zero, Vector2.one, new Vector2(10f, 0f), Vector2.zero, FontStyle.Bold, Color.white);

            var onBtn = CreateHeaderButton(row.transform, "ON", new Color(0.14f, 0.48f, 0.86f), onEnable);
            onBg = onBtn.GetComponent<Image>();
            var offBtn = CreateHeaderButton(row.transform, "OFF", new Color(0.18f, 0.24f, 0.34f), onDisable);
            offBg = offBtn.GetComponent<Image>();
        }

        private void CreateResolutionRow(Transform parent)
        {
            var row = CreateHorizontalRow(parent, "ResolutionRow", 36f, 6f);
            var bg = row.AddComponent<Image>();
            bg.color = new Color(0.08f, 0.13f, 0.23f, 0.92f);

            var lblHolder = new GameObject("LabelHolder", typeof(RectTransform), typeof(LayoutElement));
            lblHolder.transform.SetParent(row.transform, false);
            lblHolder.GetComponent<LayoutElement>().flexibleWidth = 1.3f;
            _optResLabelText = CreateText(lblHolder.transform, "Lbl", "", 14, TextAnchor.MiddleLeft,
                Vector2.zero, Vector2.one, new Vector2(10f, 0f), Vector2.zero, FontStyle.Bold, Color.white);

            var highBtn = CreateHeaderButton(row.transform, "Alta", new Color(0.14f, 0.48f, 0.86f), () => { GameSettingsManager.SetResolutionTier(GraphicsResolutionTier.High); RefreshOptionsLabels(); });
            _optResHighBg = highBtn.GetComponent<Image>();
            _optResHighTxt = highBtn.GetComponentInChildren<Text>();

            var medBtn = CreateHeaderButton(row.transform, "Média", new Color(0.18f, 0.24f, 0.34f), () => { GameSettingsManager.SetResolutionTier(GraphicsResolutionTier.Medium); RefreshOptionsLabels(); });
            _optResMedBg = medBtn.GetComponent<Image>();
            _optResMedTxt = medBtn.GetComponentInChildren<Text>();

            var lowBtn = CreateHeaderButton(row.transform, "Baixa", new Color(0.18f, 0.24f, 0.34f), () => { GameSettingsManager.SetResolutionTier(GraphicsResolutionTier.Low); RefreshOptionsLabels(); });
            _optResLowBg = lowBtn.GetComponent<Image>();
            _optResLowTxt = lowBtn.GetComponentInChildren<Text>();
        }

        private void CreateLanguagesGrid(Transform parent)
        {
            var row1 = CreateHorizontalRow(parent, "LangRow1", 36f, 6f);
            var row2 = CreateHorizontalRow(parent, "LangRow2", 36f, 6f);

            GameLanguage[] langs =
            {
                GameLanguage.EN, GameLanguage.BR, GameLanguage.PT, GameLanguage.CH,
                GameLanguage.FR, GameLanguage.AL, GameLanguage.AR
            };

            for (int i = 0; i < langs.Length; i++)
            {
                GameLanguage lang = langs[i];
                Transform targetRow = i < 4 ? row1.transform : row2.transform;
                var btn = CreateLanguageHeaderButton(targetRow, lang, new Color(0.14f, 0.24f, 0.40f), () =>
                {
                    GameSettingsManager.SetLanguage(lang);
                    RefreshOptionsLabels();
                });
                _optLangBgs[i] = btn.GetComponent<Image>();
            }
        }

        private Button CreateLanguageHeaderButton(Transform parent, GameLanguage lang, Color bg, Action onClick)
        {
            string label = GameSettingsManager.GetLanguageButtonLabel(lang);
            var go = new GameObject("Btn_Lang_" + lang, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            go.GetComponent<Image>().color = bg;
            var btn = go.GetComponent<Button>();
            btn.onClick.AddListener(() => onClick?.Invoke());

            var content = new GameObject("Content", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            content.transform.SetParent(go.transform, false);
            var crt = (RectTransform)content.transform;
            crt.anchorMin = Vector2.zero;
            crt.anchorMax = Vector2.one;
            crt.offsetMin = new Vector2(6f, 2f);
            crt.offsetMax = new Vector2(-6f, -2f);
            var hl = content.GetComponent<HorizontalLayoutGroup>();
            hl.childAlignment = TextAnchor.MiddleCenter;
            hl.spacing = 6f;
            hl.childForceExpandWidth = false;
            hl.childForceExpandHeight = false;
            hl.childControlWidth = true;
            hl.childControlHeight = true;

            var flagGo = new GameObject("LangFlag_" + lang, typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            flagGo.transform.SetParent(content.transform, false);
            var fle = flagGo.GetComponent<LayoutElement>();
            fle.preferredWidth = 22f;
            fle.preferredHeight = 15f;
            fle.flexibleWidth = 0f;
            var flagImg = flagGo.GetComponent<Image>();
            flagImg.sprite = PlanetDiscover.Presentation.UI.LanguageFlagIcons.GetFlagSprite(lang);
            flagImg.preserveAspect = true;
            flagImg.color = Color.white;
            flagImg.raycastTarget = false;

            var txtGo = new GameObject("Txt", typeof(RectTransform), typeof(Text), typeof(LayoutElement));
            txtGo.transform.SetParent(content.transform, false);
            var txt = txtGo.GetComponent<Text>();
            txt.font = _font;
            txt.text = label;
            txt.fontSize = 13;
            txt.fontStyle = FontStyle.Bold;
            txt.alignment = TextAnchor.MiddleLeft;
            txt.color = Color.white;
            txt.raycastTarget = false;

            return btn;
        }

        private void RefreshOptionsLabels()
        {
            GameSettingsManager.EnsureLoaded();
            Color activeBlue = new Color(0.12f, 0.50f, 0.90f, 1f);
            Color inactiveSlate = new Color(0.16f, 0.22f, 0.33f, 1f);

            if (_optTitleText != null) _optTitleText.text = GameSettingsManager.T("title");
            if (_optSoundHeaderText != null) _optSoundHeaderText.text = GameSettingsManager.T("sound");
            if (_optMusicLabelText != null) _optMusicLabelText.text = $"{GameSettingsManager.T("music")}: {Mathf.RoundToInt(GameSettingsManager.MusicVolume * 100f)}%";
            if (_optMusicSlider != null) _optMusicSlider.SetValueWithoutNotify(GameSettingsManager.MusicVolume);
            if (_optSfxLabelText != null) _optSfxLabelText.text = $"{GameSettingsManager.T("sfx")}: {Mathf.RoundToInt(GameSettingsManager.SfxVolume * 100f)}%";
            if (_optSfxSlider != null) _optSfxSlider.SetValueWithoutNotify(GameSettingsManager.SfxVolume);

            if (_optGraphicsHeaderText != null) _optGraphicsHeaderText.text = GameSettingsManager.T("graphics");
            if (_optShadowsLabelText != null) _optShadowsLabelText.text = GameSettingsManager.T("shadows");
            if (_optShadowsOnBg != null) _optShadowsOnBg.color = GameSettingsManager.ShadowsEnabled ? activeBlue : inactiveSlate;
            if (_optShadowsOffBg != null) _optShadowsOffBg.color = !GameSettingsManager.ShadowsEnabled ? activeBlue : inactiveSlate;

            if (_optSuperHdLabelText != null) _optSuperHdLabelText.text = GameSettingsManager.T("superhd");
            if (_optSuperHdOnBg != null) _optSuperHdOnBg.color = GameSettingsManager.SuperHdEnabled ? activeBlue : inactiveSlate;
            if (_optSuperHdOffBg != null) _optSuperHdOffBg.color = !GameSettingsManager.SuperHdEnabled ? activeBlue : inactiveSlate;

            if (_optFullscreenLabelText != null) _optFullscreenLabelText.text = "Tela Cheia (Sem Bordas)";
            if (_optFullscreenOnBg != null) _optFullscreenOnBg.color = GameSettingsManager.FullscreenEnabled ? activeBlue : inactiveSlate;
            if (_optFullscreenOffBg != null) _optFullscreenOffBg.color = !GameSettingsManager.FullscreenEnabled ? activeBlue : inactiveSlate;

            if (_optVSyncLabelText != null) _optVSyncLabelText.text = "V-Sync (Anti-Tearing)";
            if (_optVSyncOnBg != null) _optVSyncOnBg.color = GameSettingsManager.VSyncEnabled ? activeBlue : inactiveSlate;
            if (_optVSyncOffBg != null) _optVSyncOffBg.color = !GameSettingsManager.VSyncEnabled ? activeBlue : inactiveSlate;

            if (_optResLabelText != null) _optResLabelText.text = GameSettingsManager.T("resolution");
            if (_optResHighTxt != null) _optResHighTxt.text = GameSettingsManager.T("high");
            if (_optResMedTxt != null) _optResMedTxt.text = GameSettingsManager.T("medium");
            if (_optResLowTxt != null) _optResLowTxt.text = GameSettingsManager.T("low");
            if (_optResHighBg != null) _optResHighBg.color = GameSettingsManager.ResolutionTier == GraphicsResolutionTier.High ? activeBlue : inactiveSlate;
            if (_optResMedBg != null) _optResMedBg.color = GameSettingsManager.ResolutionTier == GraphicsResolutionTier.Medium ? activeBlue : inactiveSlate;
            if (_optResLowBg != null) _optResLowBg.color = GameSettingsManager.ResolutionTier == GraphicsResolutionTier.Low ? activeBlue : inactiveSlate;

            if (_optLangHeaderText != null) _optLangHeaderText.text = GameSettingsManager.T("languages");
            for (int i = 0; i < _optLangBgs.Length; i++)
            {
                if (_optLangBgs[i] != null)
                    _optLangBgs[i].color = ((int)GameSettingsManager.CurrentLanguage == i) ? activeBlue : inactiveSlate;
            }

            if (_optSaveBtnText != null) _optSaveBtnText.text = GameSettingsManager.T("save");
            if (_optLoadBtnText != null) _optLoadBtnText.text = GameSettingsManager.T("load");
            if (_optCloseBtnText != null) _optCloseBtnText.text = GameSettingsManager.T("close");
        }

        private Button CreateBookBestiaryButton(Transform parent, Action onClick)
        {
            var go = new GameObject("Btn_BestiaryBook", typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
            go.transform.SetParent(parent, false);
            var le = go.GetComponent<LayoutElement>();
            le.preferredWidth = 54f;
            le.flexibleWidth = 0f;

            // Botão dourado-safira com Ícone de Livro para abrir o Bestiário (Tecla B)
            go.GetComponent<Image>().color = new Color(0.22f, 0.16f, 0.46f, 1f);
            var btn = go.GetComponent<Button>();
            btn.onClick.AddListener(() => onClick?.Invoke());

            var iconGo = new GameObject("BookIcon", typeof(RectTransform), typeof(Image));
            iconGo.transform.SetParent(go.transform, false);
            var irt = (RectTransform)iconGo.transform;
            irt.anchorMin = new Vector2(0.14f, 0.12f);
            irt.anchorMax = new Vector2(0.86f, 0.88f);
            irt.offsetMin = Vector2.zero;
            irt.offsetMax = Vector2.zero;
            var img = iconGo.GetComponent<Image>();
            img.sprite = GetOrCreateBookIconSprite();
            img.preserveAspect = true;
            img.color = Color.white;
            img.raycastTarget = false;
            return btn;
        }

        private static Sprite GetOrCreateBookIconSprite()
        {
            if (_bookIconSprite != null) return _bookIconSprite;

            var customTex = Resources.Load<Texture2D>("Textures/UI/Bestiary/icon_bestiary_book");
            if (customTex != null)
            {
                _bookIconSprite = Sprite.Create(customTex, new Rect(0, 0, customTex.width, customTex.height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
                return _bookIconSprite;
            }

            // Fallback procedural limpo de Livro Aberto Dourado/Ciano até a arte 2D ser enviada
            const int sz = 64;
            var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Bilinear;
            Color clear = new Color(0f, 0f, 0f, 0f);
            Color gold = new Color(0.98f, 0.82f, 0.36f, 1f);
            Color page = new Color(0.86f, 0.95f, 1.00f, 1f);
            Color spine = new Color(0.24f, 0.80f, 1.00f, 1f);

            for (int y = 0; y < sz; y++)
            {
                for (int x = 0; x < sz; x++)
                {
                    bool inOuter = x >= 8 && x <= 55 && y >= 12 && y <= 52;
                    bool isSpine = Math.Abs(x - 32) <= 2 && y >= 12 && y <= 52;
                    bool isLeftPage = x >= 12 && x <= 29 && y >= 16 && y <= 48;
                    bool isRightPage = x >= 35 && x <= 51 && y >= 16 && y <= 48;
                    if (!inOuter) tex.SetPixel(x, y, clear);
                    else if (isSpine) tex.SetPixel(x, y, spine);
                    else if (isLeftPage || isRightPage) tex.SetPixel(x, y, page);
                    else tex.SetPixel(x, y, gold);
                }
            }
            tex.Apply();
            _bookIconSprite = Sprite.Create(tex, new Rect(0, 0, sz, sz), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
            return _bookIconSprite;
        }

        private Button CreateGearSettingsButton(Transform parent, Action onClick)
        {
            var go = new GameObject("Btn_SettingsGear", typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
            go.transform.SetParent(parent, false);
            var le = go.GetComponent<LayoutElement>();
            le.preferredWidth = 54f;
            le.flexibleWidth = 0f;

            // Botão azul futurista padrão com engrenagem branca/ciano
            go.GetComponent<Image>().color = new Color(0.10f, 0.38f, 0.78f, 1f);
            var btn = go.GetComponent<Button>();
            btn.onClick.AddListener(() => onClick?.Invoke());

            var iconGo = new GameObject("GearIcon", typeof(RectTransform), typeof(Image));
            iconGo.transform.SetParent(go.transform, false);
            var irt = (RectTransform)iconGo.transform;
            irt.anchorMin = new Vector2(0.16f, 0.14f);
            irt.anchorMax = new Vector2(0.84f, 0.86f);
            irt.offsetMin = Vector2.zero;
            irt.offsetMax = Vector2.zero;
            var img = iconGo.GetComponent<Image>();
            img.sprite = GetOrCreateGearIconSprite();
            img.preserveAspect = true;
            img.color = new Color(0.90f, 0.97f, 1.00f, 1f);
            img.raycastTarget = false;
            return btn;
        }

        private static Sprite GetOrCreateGearIconSprite()
        {
            if (_gearIconSprite != null) return _gearIconSprite;
            const int sz = 64;
            var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Bilinear;
            float cx = (sz - 1) * 0.5f;
            float cy = (sz - 1) * 0.5f;

            for (int y = 0; y < sz; y++)
            {
                for (int x = 0; x < sz; x++)
                {
                    float dx = (x - cx) / (sz * 0.5f);
                    float dy = (y - cy) / (sz * 0.5f);
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float ang = Mathf.Atan2(dy, dx);
                    float tooth = Mathf.Cos(ang * 8f);
                    float outerR = tooth > 0.25f ? 0.88f : 0.68f;
                    bool inBody = r <= outerR && r >= 0.30f;
                    tex.SetPixel(x, y, inBody ? Color.white : new Color(1f, 1f, 1f, 0f));
                }
            }
            tex.Apply();
            _gearIconSprite = Sprite.Create(tex, new Rect(0, 0, sz, sz), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
            return _gearIconSprite;
        }

        private static GameObject CreateRectPanel(
            Transform parent, string name,
            Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot,
            Vector2 anchoredPos, Vector2 sizeDelta, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = sizeDelta;
            go.GetComponent<Image>().color = color;
            return go;
        }

        private static GameObject CreateCard(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            go.GetComponent<Image>().color = color;
            return go;
        }

        private Text CreateText(
            Transform parent, string name, string content, int size, TextAnchor align,
            Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax,
            FontStyle style, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = offsetMin;
            rt.offsetMax = offsetMax;

            var txt = go.GetComponent<Text>();
            txt.font = _font;
            txt.text = content;
            txt.fontSize = size;
            txt.fontStyle = style;
            txt.alignment = align;
            txt.color = color;
            txt.raycastTarget = false;
            return txt;
        }

        private Button CreateHeaderButton(Transform parent, string label, Color bg, Action onClick)
        {
            var go = new GameObject("Btn_" + label, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            go.GetComponent<Image>().color = bg;
            var btn = go.GetComponent<Button>();
            btn.onClick.AddListener(() => onClick?.Invoke());

            CreateText(go.transform, "Txt", label, 14, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(4f, 2f), new Vector2(-4f, -2f), FontStyle.Bold, Color.white);
            return btn;
        }
    }
}
