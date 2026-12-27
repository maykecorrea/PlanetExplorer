using System;
using System.Collections.Generic;
using PlanetDiscover.Backend;
using PlanetDiscover.Core;
using PlanetDiscover.Core.SquadBattle;
using PlanetDiscover.Core.Story;
using UnityEngine;
using UnityEngine.UI;

namespace PlanetDiscover.Presentation.SquadBattle
{
    /// <summary>
    /// Overlay dedicada do Modo RTS de Terra Nova (encaixada sobre o Canvas do SquadHud):
    /// - Barra de HP da Base Inimiga (Cidadela Arconde) no topo central
    /// - Contador de Matéria Orgânica
    /// - Tutorial interativo guiado em 4 passos (sem paredes de texto, destaque pulsante no botão-alvo)
    /// - Dock rápido de ações da Base (Montar Base, Robô Minerador, Soldado, Torre),
    ///   Comandos exclusivos das Tropas (Atacar Base Inimiga / Defender Base / Seguir Herói)
    ///   e Toggle de Movimento Livre do Esquadrão de Heróis (WASD).
    /// </summary>
    public sealed class TerraNovaRtsHudOverlay : MonoBehaviour
    {
        public Action OnEstablishOrUpgradeBase;
        public Action OnTrainMinerRobot;
        public Action OnTrainSoldier;
        public Action OnUpgradeDefenseTower;
        public Action OnTroopsAttackEnemyBase;
        public Action OnTroopsDefendBase;
        public Action OnTroopsFollowHero;
        public Action OnToggleHeroFreeMove;
        public Action OnSkipTutorial;
        public Action<string> OnFreePlaceBuilding;

        private RectTransform _enemyBarRoot;
        private Image _enemyHpFill;
        private Text _enemyHpText;
        private Text _enemyTitleText;
        private float _lastEnemyHp01 = 1f;
        private float _enemyHitFlash;

        private RectTransform _organicChip;
        private Text _organicText;

        private RectTransform _tutorialCard;
        private Text _tutTitle;
        private Text _tutBody;
        private Text _tutProgress;
        private readonly Image[] _tutDots = new Image[4];
        private GameObject _tutSkipBtn;
        private float _completionBannerTimer;
        private bool _wasTutorialActive;
        private int _lastSpokenRtsStep = -1;
        private GameLanguage _lastSpokenRtsLang = GameLanguage.BR;
        private bool _hasSpokenRtsLang;
        private bool _startedRtsVoice;

        private RectTransform _dockRoot;
        private RectTransform _buildStrip;
        private bool _buildStripOpen;
        private readonly Dictionary<string, (Button btn, Image bg, Outline glow)> _actionButtons =
            new Dictionary<string, (Button, Image, Outline)>(StringComparer.Ordinal);
        private Image _heroFreeMoveBg;
        private Text _heroFreeMoveTxt;

        private string _activeHighlightKey = "";
        private RectTransform _pointerBeaconRt;
        private Image _pointerBeaconImg;
        private Sprite _pointerBeaconSprite;
        private static Font _font;
        private static Sprite _white;

        private static Font UiFont => _font != null ? _font : (_font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"));
        private static Sprite WhiteSprite
        {
            get
            {
                if (_white != null) return _white;
                var t = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                t.SetPixels(new[] { Color.white, Color.white, Color.white, Color.white });
                t.Apply();
                _white = Sprite.Create(t, new Rect(0, 0, 2, 2), new Vector2(0.5f, 0.5f));
                return _white;
            }
        }

        private static readonly Color BgDark = new Color(0.05f, 0.08f, 0.13f, 0.93f);
        private static readonly Color Gold = new Color(0.96f, 0.80f, 0.36f, 1f);
        private static readonly Color Emerald = new Color(0.32f, 0.92f, 0.58f, 1f);
        private static readonly Color Crimson = new Color(0.95f, 0.28f, 0.32f, 1f);
        private static readonly Color Cyan = new Color(0.45f, 0.88f, 1f, 1f);

        public static TerraNovaRtsHudOverlay Create(RectTransform hudRoot)
        {
            var go = new GameObject("TerraNovaRtsOverlay", typeof(RectTransform));
            go.transform.SetParent(hudRoot, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;

            var ov = go.AddComponent<TerraNovaRtsHudOverlay>();
            ov.BuildUi(rt);
            return ov;
        }

        private void BuildUi(RectTransform root)
        {
            // ── 1. Barra de HP da Base Inimiga (topo central, abaixo da TacticalBar) ──
            _enemyBarRoot = MakePanel(root, "TerraNovaEnemyBaseBar",
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -138f), new Vector2(460f, 40f), BgDark);
            AddBorder(_enemyBarRoot.gameObject, new Color(0.85f, 0.26f, 0.30f, 0.85f));

            _enemyTitleText = MakeText(_enemyBarRoot, "Title", "BASE INIMIGA · CIDADELA ARCONDE", 13, TextAnchor.MiddleLeft,
                new Vector2(12f, -3f), new Vector2(280f, 18f), new Color(1f, 0.72f, 0.76f), FontStyle.Bold);
            _enemyHpText = MakeText(_enemyBarRoot, "HpTxt", "2400 / 2400", 13, TextAnchor.MiddleRight,
                new Vector2(-12f, -3f), new Vector2(150f, 18f), Color.white, FontStyle.Bold, anchorRight: true);

            var hpBg = MakePanel(_enemyBarRoot, "HpBg",
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 6f), new Vector2(-24f, 12f), new Color(0.14f, 0.05f, 0.07f, 1f));
            var hpFillGo = new GameObject("Fill", typeof(RectTransform), typeof(Image));
            hpFillGo.transform.SetParent(hpBg, false);
            var hfrt = (RectTransform)hpFillGo.transform;
            hfrt.anchorMin = Vector2.zero; hfrt.anchorMax = Vector2.one;
            hfrt.offsetMin = Vector2.zero; hfrt.offsetMax = Vector2.zero;
            _enemyHpFill = hpFillGo.GetComponent<Image>();
            _enemyHpFill.sprite = WhiteSprite;
            _enemyHpFill.type = Image.Type.Filled;
            _enemyHpFill.fillMethod = Image.FillMethod.Horizontal;
            _enemyHpFill.color = Crimson;
            _enemyHpFill.fillAmount = 1f;

            // ── 2. Chip de Matéria Orgânica (à direita do card Hero0, sem sobreposição) ──
            _organicChip = MakePanel(root, "TerraNovaOrganicChip",
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(252f, -60f), new Vector2(215f, 32f), new Color(0.05f, 0.14f, 0.10f, 0.92f));
            AddBorder(_organicChip.gameObject, new Color(0.32f, 0.85f, 0.52f, 0.8f));
            _organicText = MakeText(_organicChip, "OrgTxt", "✦ Matéria Orgânica: 120", 14, TextAnchor.MiddleCenter,
                Vector2.zero, new Vector2(210f, 30f), Emerald, FontStyle.Bold, centered: true);

            // ── 3. Card do Tutorial Guiado Interativo (topo direito, abaixo da TopBar) ──
            _tutorialCard = MakePanel(root, "TerraNovaTutorialCard",
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-16f, -92f), new Vector2(390f, 142f), new Color(0.06f, 0.09f, 0.16f, 0.95f));
            AddBorder(_tutorialCard.gameObject, Gold);

            _tutTitle = MakeText(_tutorialCard, "TutTitle", "PASSO 1/4 · MONTAR A BASE", 14, TextAnchor.MiddleLeft,
                new Vector2(14f, -8f), new Vector2(300f, 22f), Gold, FontStyle.Bold);

            // Botão sutil Pular
            var skipBtn = MakeButton(_tutorialCard, "SkipBtn", new Vector2(318f, -7f), new Vector2(58f, 22f),
                new Color(0.16f, 0.19f, 0.27f, 0.9f), () => OnSkipTutorial?.Invoke());
            MakeText((RectTransform)skipBtn.transform, "Txt", "Pular", 11, TextAnchor.MiddleCenter,
                Vector2.zero, new Vector2(58f, 22f), new Color(0.75f, 0.8f, 0.9f), FontStyle.Normal, centered: true);
            _tutSkipBtn = skipBtn.gameObject;

            _tutBody = MakeText(_tutorialCard, "TutBody", "", 13, TextAnchor.UpperLeft,
                new Vector2(14f, -34f), new Vector2(362f, 52f), new Color(0.92f, 0.95f, 1f), FontStyle.Normal);
            _tutBody.horizontalOverflow = HorizontalWrapMode.Wrap;
            _tutBody.verticalOverflow = VerticalWrapMode.Truncate;

            _tutProgress = MakeText(_tutorialCard, "TutProg", "", 13, TextAnchor.MiddleLeft,
                new Vector2(14f, -92f), new Vector2(362f, 22f), Emerald, FontStyle.Bold);

            // 4 indicadores de progresso (passos 1..4)
            for (int i = 0; i < 4; i++)
            {
                var dot = MakePanel(_tutorialCard, "Dot" + i,
                    new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f),
                    new Vector2(14f + i * 91f, 10f), new Vector2(83f, 7f), new Color(0.18f, 0.22f, 0.30f, 1f));
                _tutDots[i] = dot.GetComponent<Image>();
            }
            _tutorialCard.gameObject.SetActive(false);

            // ── 4. Dock Rápido de Ações RTS (Base + Construção Livre + Tropas + Movimento Livre dos Heróis) ──
            _dockRoot = MakePanel(root, "TerraNovaRtsDock",
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 252f), new Vector2(1252f, 48f), BgDark);
            AddBorder(_dockRoot.gameObject, new Color(0.32f, 0.44f, 0.62f, 0.75f));

            float x = 10f;
            AddDockAction("base", "[UP] Base+", new Color(0.16f, 0.24f, 0.38f, 0.95f), Gold, x, 106f, () => OnEstablishOrUpgradeBase?.Invoke()); x += 112f;
            AddDockAction("build", "[B] Construir", new Color(0.24f, 0.22f, 0.12f, 0.96f), Gold, x, 124f, ToggleBuildStrip); x += 130f;
            AddDockAction("miner", "[MINA] Minerador", new Color(0.12f, 0.26f, 0.24f, 0.95f), Emerald, x, 134f, () => OnTrainMinerRobot?.Invoke()); x += 140f;
            AddDockAction("soldier", "[ATQ] Soldado", new Color(0.16f, 0.22f, 0.36f, 0.95f), Cyan, x, 118f, () => OnTrainSoldier?.Invoke()); x += 124f;
            AddDockAction("tower", "[TORRE] Torre+", new Color(0.18f, 0.20f, 0.30f, 0.95f), new Color(0.85f, 0.88f, 0.98f), x, 116f, () => OnUpgradeDefenseTower?.Invoke()); x += 124f;

            // Faixa retrátil de Construção Livre (fantasma 3D no terreno, estilo WC3/StarCraft)
            _buildStrip = MakePanel(root, "TerraNovaBuildStrip",
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 304f), new Vector2(960f, 44f), new Color(0.06f, 0.10f, 0.18f, 0.96f));
            AddBorder(_buildStrip.gameObject, Gold);
            var buildItems = new (string id, string label, Color txt)[]
            {
                (SquadCatalog.ExpMain, "Base/Expansão (400 [+])", Gold),
                (SquadCatalog.ExpBarracks, "Quartel (150 [+])", Cyan),
                (SquadCatalog.ExpTower, "Torre (120 [+])", new Color(0.88f, 0.90f, 1f)),
                (SquadCatalog.ExpSupply, "Alojamento +8Pop (100 [+])", Emerald),
                (SquadCatalog.ExpForge, "Forja/Upgrades (150 [+])", new Color(1f, 0.78f, 0.45f)),
                (SquadConquestCatalog.ExpMineRefinery, "Refinaria (160 [+])", new Color(0.65f, 0.96f, 0.85f)),
            };
            float bx = 8f;
            for (int bi = 0; bi < buildItems.Length; bi++)
            {
                var item = buildItems[bi];
                float bw = 152f;
                var bbtn = MakeButton(_buildStrip, "FreeBuild_" + item.id, new Vector2(bx, -5f), new Vector2(bw, 34f),
                    new Color(0.14f, 0.20f, 0.32f, 0.96f), () =>
                    {
                        _buildStripOpen = false;
                        _buildStrip.gameObject.SetActive(false);
                        OnFreePlaceBuilding?.Invoke(item.id);
                    });
                MakeText((RectTransform)bbtn.transform, "Txt", item.label, 11, TextAnchor.MiddleCenter,
                    Vector2.zero, new Vector2(bw - 4f, 32f), item.txt, FontStyle.Bold, centered: true);
                bx += bw + 6f;
            }
            _buildStrip.gameObject.SetActive(false);

            // Separador visual
            MakePanel(_dockRoot, "Sep1", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(x, 0f), new Vector2(2f, 30f), new Color(0.45f, 0.55f, 0.72f, 0.45f));
            x += 10f;

            AddDockAction("attack", "[ATQ] Atacar Base", new Color(0.42f, 0.12f, 0.16f, 0.96f), new Color(1f, 0.78f, 0.78f), x, 142f, () => OnTroopsAttackEnemyBase?.Invoke()); x += 148f;
            AddDockAction("defend", "[DEF] Defender", new Color(0.14f, 0.24f, 0.34f, 0.95f), new Color(0.76f, 0.92f, 1f), x, 124f, () => OnTroopsDefendBase?.Invoke()); x += 130f;
            AddDockAction("follow", "★ Seguir Herói", new Color(0.24f, 0.18f, 0.36f, 0.95f), new Color(0.92f, 0.80f, 1f), x, 132f, () => OnTroopsFollowHero?.Invoke()); x += 144f;

            // Toggle Movimento Livre dos Heróis (WASD)
            var freeBtn = MakeButton(_dockRoot, "BtnHeroFreeMove", new Vector2(x, -6f), new Vector2(154f, 36f),
                new Color(0.10f, 0.30f, 0.20f, 0.95f), () => OnToggleHeroFreeMove?.Invoke());
            _heroFreeMoveBg = freeBtn.GetComponent<Image>();
            AddBorder(freeBtn.gameObject, Emerald);
            _heroFreeMoveTxt = MakeText((RectTransform)freeBtn.transform, "Txt", "Heróis: WASD ✓", 13, TextAnchor.MiddleCenter,
                Vector2.zero, new Vector2(150f, 34f), Emerald, FontStyle.Bold, centered: true);

            // Ponteiro dourado animado do tutorial (PNG real sem glifo Unicode, rotacionado -90° para apontar para baixo)
            var beaconTex = Resources.Load<Texture2D>("Textures/UI/Tutorial/pointer_tutorial_beacon_aaa");
            if (beaconTex != null)
            {
                _pointerBeaconSprite = Sprite.Create(
                    beaconTex,
                    new Rect(0f, 0f, beaconTex.width, beaconTex.height),
                    new Vector2(0.5f, 0.5f));
                var beaconGo = new GameObject("TutPointerBeacon", typeof(RectTransform), typeof(Image));
                beaconGo.transform.SetParent(_dockRoot, false);
                _pointerBeaconRt = (RectTransform)beaconGo.transform;
                _pointerBeaconRt.anchorMin = new Vector2(0f, 1f);
                _pointerBeaconRt.anchorMax = new Vector2(0f, 1f);
                _pointerBeaconRt.pivot = new Vector2(0.5f, 0.5f);
                _pointerBeaconRt.sizeDelta = new Vector2(42f, 42f);
                _pointerBeaconRt.localRotation = Quaternion.Euler(0f, 0f, -90f);
                _pointerBeaconImg = beaconGo.GetComponent<Image>();
                _pointerBeaconImg.sprite = _pointerBeaconSprite;
                _pointerBeaconImg.preserveAspect = true;
                _pointerBeaconImg.raycastTarget = false;
                _pointerBeaconImg.color = new Color(1f, 0.94f, 0.72f, 1f);
                beaconGo.SetActive(false);
            }
        }

        private void ToggleBuildStrip()
        {
            _buildStripOpen = !_buildStripOpen;
            if (_buildStrip != null) _buildStrip.gameObject.SetActive(_buildStripOpen);
        }

        private void AddDockAction(string key, string label, Color bg, Color txtColor, float x, float w, Action onClick)
        {
            var btn = MakeButton(_dockRoot, "Dock_" + key, new Vector2(x, -6f), new Vector2(w, 36f), bg, onClick);
            var img = btn.GetComponent<Image>();
            var glow = btn.gameObject.AddComponent<Outline>();
            glow.effectColor = new Color(Gold.r, Gold.g, Gold.b, 0f);
            glow.effectDistance = new Vector2(2f, -2f);
            MakeText((RectTransform)btn.transform, "Txt", label, 13, TextAnchor.MiddleCenter,
                Vector2.zero, new Vector2(w - 6f, 34f), txtColor, FontStyle.Bold, centered: true);
            _actionButtons[key] = (btn, img, glow);
        }

        public void Refresh(
            SquadBattleSim sim,
            SquadFaction human,
            bool heroFreeMoveEnabled,
            float dt)
        {
            if (sim == null) return;
            var p = sim.Player(human);

            // 1. Matéria Orgânica
            if (_organicText != null)
                _organicText.text = $"✦ Matéria Orgânica: {p.Organic}";

            // 2. Barra de HP da Base Inimiga
            var enemyBase = sim.GetEnemyMainBase(human);
            if (_enemyBarRoot != null)
            {
                bool showEnemy = enemyBase != null || sim.IsOver;
                _enemyBarRoot.gameObject.SetActive(showEnemy);
                if (enemyBase != null)
                {
                    float hp01 = enemyBase.Hp01;
                    if (hp01 < _lastEnemyHp01 - 0.001f) _enemyHitFlash = 0.45f;
                    _lastEnemyHp01 = hp01;
                    _enemyHitFlash = Mathf.Max(0f, _enemyHitFlash - dt);

                    _enemyHpFill.fillAmount = hp01;
                    _enemyHpFill.color = Color.Lerp(Crimson, new Color(1f, 0.85f, 0.35f), _enemyHitFlash * 1.4f);
                    _enemyHpText.text = $"{Mathf.CeilToInt(enemyBase.Hp)} / {Mathf.CeilToInt(enemyBase.MaxHp)}";
                    _enemyTitleText.text = $"BASE INIMIGA · {enemyBase.NamePt.ToUpperInvariant()}";
                }
                else if (sim.IsOver && sim.Winner == human)
                {
                    _enemyHpFill.fillAmount = 0f;
                    _enemyHpText.text = "DESTRUÍDA!";
                    _enemyTitleText.text = "BASE INIMIGA · CONQUISTADA ✓";
                }
            }

            // 3. Toggle Heróis WASD
            if (_heroFreeMoveBg != null && _heroFreeMoveTxt != null)
            {
                _heroFreeMoveBg.color = heroFreeMoveEnabled
                    ? new Color(0.10f, 0.32f, 0.20f, 0.96f)
                    : new Color(0.16f, 0.18f, 0.24f, 0.92f);
                _heroFreeMoveTxt.color = heroFreeMoveEnabled ? Emerald : new Color(0.75f, 0.80f, 0.88f);
                _heroFreeMoveTxt.text = heroFreeMoveEnabled ? "Heróis: WASD ✓ [V]" : "Heróis: RTS [V]";
            }

            // 4. Tutorial Interativo em 4 Passos
            var tut = sim.TerraNovaTutorial;
            if (tut != null)
            {
                var lang = LocalizationCatalog.ActiveLanguage;
                if (tut.IsActive)
                {
                    _wasTutorialActive = true;
                    _tutorialCard.gameObject.SetActive(true);
                    _tutSkipBtn.SetActive(true);
                    _tutTitle.text = tut.StepTitle;
                    _tutBody.text = tut.StepInstruction;
                    _tutProgress.text = tut.StepProgressText;
                    _activeHighlightKey = tut.HighlightedActionKey;

                    int stepNum = tut.StepNumber;
                    for (int i = 0; i < 4; i++)
                    {
                        if (i + 1 < stepNum) _tutDots[i].color = Emerald;
                        else if (i + 1 == stepNum) _tutDots[i].color = Gold;
                        else _tutDots[i].color = new Color(0.18f, 0.22f, 0.30f, 1f);
                    }

                    int stepIdx = Mathf.Clamp(stepNum - 1, 0, 3);
                    if (_lastSpokenRtsStep != stepIdx || !_hasSpokenRtsLang || _lastSpokenRtsLang != lang)
                        SpeakRtsStep(stepIdx, lang);
                }
                else
                {
                    if (_wasTutorialActive && !tut.Skipped)
                    {
                        _wasTutorialActive = false;
                        _completionBannerTimer = 5.0f;
                        SpeakRtsStep(4, lang);
                    }
                    else if (tut.Skipped)
                    {
                        _wasTutorialActive = false;
                        StopAndResetRtsVoice();
                    }
                    _activeHighlightKey = "";

                    if (_completionBannerTimer > 0f)
                    {
                        _completionBannerTimer -= dt;
                        _tutorialCard.gameObject.SetActive(true);
                        _tutSkipBtn.SetActive(false);
                        _tutTitle.text = "[RTS] BATALHA RTS INICIADA!";
                        _tutBody.text = "Suas tropas estão em combate! Mova seus Heróis livremente (WASD) e destrua a Base Inimiga para conquistar Terra Nova.";
                        _tutProgress.text = "Objetivo: Destruir a Cidadela Arconde (NE)";
                        for (int i = 0; i < 4; i++) _tutDots[i].color = Emerald;

                        if (!_hasSpokenRtsLang || _lastSpokenRtsStep != 4 || _lastSpokenRtsLang != lang)
                            SpeakRtsStep(4, lang);
                    }
                    else
                    {
                        _tutorialCard.gameObject.SetActive(false);
                    }
                }
            }
            else
            {
                _activeHighlightKey = "";
                _tutorialCard.gameObject.SetActive(false);
                StopAndResetRtsVoice();
            }

            // 5. Pulso visual + ponteiro dourado animado (PNG real) acima do botão destacado do tutorial
            float t = Time.unscaledTime;
            float pulse = 0.55f + 0.45f * Mathf.Sin(t * 6.5f);
            float borderDist = 1.6f + 1.4f * pulse;
            RectTransform activeBtnRt = null;
            foreach (var kv in _actionButtons)
            {
                bool hi = !string.IsNullOrEmpty(_activeHighlightKey) && kv.Key == _activeHighlightKey;
                kv.Value.glow.effectColor = hi ? new Color(Gold.r, Gold.g, Gold.b, pulse) : new Color(0f, 0f, 0f, 0f);
                kv.Value.glow.effectDistance = hi ? new Vector2(borderDist, -borderDist) : new Vector2(2f, -2f);
                if (hi && kv.Value.btn != null)
                    activeBtnRt = kv.Value.btn.transform as RectTransform;
            }

            if (_pointerBeaconRt != null)
            {
                bool showBeacon = activeBtnRt != null && activeBtnRt.gameObject.activeInHierarchy && !_buildStripOpen;
                _pointerBeaconRt.gameObject.SetActive(showBeacon);
                if (showBeacon)
                {
                    float bobY = Mathf.Sin(t * 5.8f) * 6f;
                    float targetX = activeBtnRt.anchoredPosition.x + activeBtnRt.sizeDelta.x * 0.5f;
                    float targetY = activeBtnRt.anchoredPosition.y + 28f + bobY;
                    _pointerBeaconRt.anchoredPosition = new Vector2(targetX, targetY);
                    _pointerBeaconRt.localRotation = Quaternion.Euler(0f, 0f, -90f);
                    float scale = 0.96f + 0.08f * pulse;
                    _pointerBeaconRt.localScale = new Vector3(scale, scale, 1f);
                    if (_pointerBeaconImg != null)
                        _pointerBeaconImg.color = Color.Lerp(Gold, new Color(1f, 0.97f, 0.84f, 1f), pulse);
                    _pointerBeaconRt.SetAsLastSibling();
                }
            }
        }

        private void SpeakRtsStep(int stepIdx, GameLanguage lang)
        {
            var line = AnuAiGuideTutorialCatalog.GetCompanionLine(AnuAiCompanionTutorialId.TerraNovaRts, stepIdx, lang);
            _lastSpokenRtsStep = stepIdx;
            _lastSpokenRtsLang = lang;
            _hasSpokenRtsLang = true;
            var voiceSvc = VoiceLineService.EnsureGlobal();
            if (voiceSvc != null)
            {
                _startedRtsVoice = true;
                voiceSvc.PlayLine(AnuAiGuideTutorialCatalog.GuideId, line.SpokenLine, line.AudioId);
            }
        }

        private void StopAndResetRtsVoice()
        {
            _lastSpokenRtsStep = -1;
            _hasSpokenRtsLang = false;
            if (_startedRtsVoice)
            {
                _startedRtsVoice = false;
                VoiceLineService.Instance?.Stop();
            }
        }

        private void OnDisable()
        {
            StopAndResetRtsVoice();
        }

        private void OnDestroy()
        {
            StopAndResetRtsVoice();
            if (_pointerBeaconSprite != null)
            {
                Destroy(_pointerBeaconSprite);
                _pointerBeaconSprite = null;
            }
        }

        public bool IsPointerOver(Vector2 screen)
        {
            if (_dockRoot != null && _dockRoot.gameObject.activeInHierarchy &&
                RectTransformUtility.RectangleContainsScreenPoint(_dockRoot, screen, null)) return true;
            if (_buildStrip != null && _buildStrip.gameObject.activeInHierarchy &&
                RectTransformUtility.RectangleContainsScreenPoint(_buildStrip, screen, null)) return true;
            if (_organicChip != null && _organicChip.gameObject.activeInHierarchy &&
                RectTransformUtility.RectangleContainsScreenPoint(_organicChip, screen, null)) return true;
            if (_tutorialCard != null && _tutorialCard.gameObject.activeInHierarchy &&
                RectTransformUtility.RectangleContainsScreenPoint(_tutorialCard, screen, null)) return true;
            if (_enemyBarRoot != null && _enemyBarRoot.gameObject.activeInHierarchy &&
                RectTransformUtility.RectangleContainsScreenPoint(_enemyBarRoot, screen, null)) return true;
            return false;
        }

        // ── Helpers UI ──

        private static RectTransform MakePanel(RectTransform parent, string name, Vector2 aMin, Vector2 aMax, Vector2 pivot, Vector2 pos, Vector2 size, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = aMin; rt.anchorMax = aMax; rt.pivot = pivot;
            rt.anchoredPosition = pos; rt.sizeDelta = size;
            var img = go.GetComponent<Image>(); img.sprite = WhiteSprite; img.color = color;
            return rt;
        }

        private static Text MakeText(RectTransform parent, string name, string text, int size, TextAnchor align, Vector2 pos, Vector2 sz, Color color, FontStyle style, bool anchorRight = false, bool centered = false)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            if (centered)
            {
                rt.anchorMin = new Vector2(0.5f, 0.5f); rt.anchorMax = new Vector2(0.5f, 0.5f); rt.pivot = new Vector2(0.5f, 0.5f);
            }
            else if (anchorRight)
            {
                rt.anchorMin = new Vector2(1f, 1f); rt.anchorMax = new Vector2(1f, 1f); rt.pivot = new Vector2(1f, 1f);
            }
            else
            {
                rt.anchorMin = new Vector2(0f, 1f); rt.anchorMax = new Vector2(0f, 1f); rt.pivot = new Vector2(0f, 1f);
            }
            rt.anchoredPosition = pos; rt.sizeDelta = sz;
            var t = go.GetComponent<Text>();
            t.font = UiFont; t.fontSize = size; t.alignment = align; t.color = color; t.fontStyle = style;
            t.text = text; t.raycastTarget = false;
            return t;
        }

        private static Button MakeButton(RectTransform parent, string name, Vector2 pos, Vector2 size, Color color, Action onClick)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = new Vector2(0f, 1f); rt.anchorMax = new Vector2(0f, 1f); rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = pos; rt.sizeDelta = size;
            var img = go.GetComponent<Image>(); img.sprite = WhiteSprite; img.color = color;
            var btn = go.GetComponent<Button>();
            btn.targetGraphic = img;
            btn.onClick.AddListener(() => onClick?.Invoke());
            return btn;
        }

        private static void AddBorder(GameObject go, Color c)
        {
            var ol = go.AddComponent<Outline>();
            ol.effectColor = c;
            ol.effectDistance = new Vector2(1.5f, -1.5f);
        }
    }
}
