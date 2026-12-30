using System;
using System.Collections.Generic;
using PlanetDiscover.Backend;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Combat;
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
        public Action OnToggleHeroGuardStance;
        public Action OnTroopsAttackEnemyBase;
        public Action OnTroopsDefendBase;
        public Action OnTroopsFollowHero;
        public Action OnToggleHeroFreeMove;
        public Action OnSkipTutorial;
        public Action<string> OnFreePlaceBuilding;

        public bool HeroGuardActive { get; set; }

        private const string InvulnerableOwnerId = "terra-nova-rts-tutorial";
        private const string PcIconsRoot = "Textures/UI/PlanetaryConquest/Icons/";
        private const string IconUpgradePath = PcIconsRoot + "icon_pc_upgrade";
        private const string IconBuildPath = PcIconsRoot + "icon_pc_build";
        private const string IconWorkerPath = PcIconsRoot + "icon_pc_worker";
        private const string IconArmyPath = PcIconsRoot + "icon_pc_army";
        private const string IconAttackMovePath = PcIconsRoot + "icon_pc_attack_move";
        private const string IconHoldPath = PcIconsRoot + "icon_pc_hold";
        private const string IconRallyPath = PcIconsRoot + "icon_pc_rally";
        private const string IconCheckPath = PcIconsRoot + "icon_pc_check";
        private const string IconCrystalPath = PcIconsRoot + "icon_pc_crystal";
        private const string IconSupplyPath = PcIconsRoot + "icon_pc_supply";
        private const string IconClosePath = PcIconsRoot + "icon_pc_close";

        private static string Loc(string pt, string en) => LocalizationCatalog.T(pt, en);
        private static string LocPt(string pt) => LocalizationCatalog.TranslateText(pt);

        private SquadBattleSim _lastSim;
        private GameLanguage _builtLang = GameLanguage.BR;

        private RectTransform _enemyBarRoot;
        private Image _enemyHpFill;
        private Text _enemyHpText;
        private Text _enemyTitleText;
        private float _lastEnemyHp01 = 1f;
        private float _enemyHitFlash;

        private RectTransform _tutorialCard;
        private Text _tutTitle;
        private Text _tutBody;
        private Text _tutProgress;
        private Text _tutSkipTxt;
        private readonly Image[] _tutDots = new Image[4];
        private GameObject _tutSkipBtn;
        private float _completionBannerTimer;
        private bool _wasTutorialActive;
        private int _lastSpokenRtsStep = -1;
        private GameLanguage _lastSpokenRtsLang = GameLanguage.BR;
        private bool _hasSpokenRtsLang;
        private bool _startedRtsVoice;
        private float _lastTutorialHeight = 204f;

        private RectTransform _dockRoot;
        private RectTransform _buildStrip;
        private bool _buildStripOpen;
        private readonly Dictionary<string, (Button btn, Image bg, Outline glow, Text txt)> _actionButtons =
            new Dictionary<string, (Button, Image, Outline, Text)>(StringComparer.Ordinal);
        private readonly List<(Text txt, string pt, string en)> _buildStripLabels = new List<(Text, string, string)>();
        private Image _heroFreeMoveBg;
        private Image _heroFreeMoveIcon;
        private Text _heroFreeMoveTxt;
        private Image _guardIcon;

        private string _activeHighlightKey = "";
        private RectTransform _pointerBeaconRt;
        private Image _pointerBeaconImg;
        private Sprite _pointerBeaconSprite;
        private readonly List<Sprite> _createdSprites = new List<Sprite>();
        private static Font _font;
        private static Sprite _white;

        private static Font UiFont => _font != null ? _font : (_font = Resources.Load<Font>("LegacyRuntime") ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"));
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

        private static readonly Color BgDark = new Color(0.024f, 0.024f, 0.024f, 0.93f);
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

        public void SkipAll()
        {
            if (OnSkipTutorial != null)
                OnSkipTutorial.Invoke();
            else
                _lastSim?.TerraNovaTutorial?.Skip();
        }

        private void BuildUi(RectTransform root)
        {
            _builtLang = LocalizationCatalog.ActiveLanguage;

            // 1. Barra de HP da Base Inimiga (topo central abaixo da TacticalBar, acima do BiomeHazardBanner em -184px)
            _enemyBarRoot = MakePanel(root, "TerraNovaEnemyBaseBar",
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(-60f, -138f), new Vector2(460f, 40f), BgDark);
            AddBorder(_enemyBarRoot.gameObject, new Color(0.85f, 0.26f, 0.30f, 0.85f));

            _enemyTitleText = MakeText(_enemyBarRoot, "Title",
                Loc("BASE INIMIGA | CIDADELA ARCONDE", "ENEMY BASE | ARCHON CITADEL"), 13, TextAnchor.MiddleLeft,
                new Vector2(12f, -3f), new Vector2(290f, 18f), new Color(1f, 0.72f, 0.76f), FontStyle.Bold);
            _enemyHpText = MakeText(_enemyBarRoot, "HpTxt", "2400 / 2400", 13, TextAnchor.MiddleRight,
                new Vector2(-12f, -3f), new Vector2(140f, 18f), Color.white, FontStyle.Bold, anchorRight: true);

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

            // 2. Card do Tutorial Guiado Interativo (rail direito abaixo da TopBar: right 16px, top 64px, width 420px)
            _tutorialCard = MakePanel(root, "TerraNovaTutorialCard",
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-16f, -64f), new Vector2(420f, 204f), new Color(0.028f, 0.028f, 0.028f, 0.95f));
            AddBorder(_tutorialCard.gameObject, Gold);

            _tutTitle = MakeText(_tutorialCard, "TutTitle",
                Loc("PASSO 1/4 | MONTAR A BASE", "STEP 1/4 | BUILD BASE"), 14, TextAnchor.MiddleLeft,
                new Vector2(16f, -10f), new Vector2(310f, 24f), Gold, FontStyle.Bold);
            _tutTitle.horizontalOverflow = HorizontalWrapMode.Wrap;
            _tutTitle.verticalOverflow = VerticalWrapMode.Overflow;

            var skipBtn = MakeButton(_tutorialCard, "SkipBtn", new Vector2(334f, -10f), new Vector2(70f, 24f),
                new Color(0.16f, 0.19f, 0.27f, 0.95f), SkipAll);
            AddPngIcon((RectTransform)skipBtn.transform, "SkipIcon", IconClosePath, new Vector2(5f, -5f), 14f);
            _tutSkipTxt = MakeText((RectTransform)skipBtn.transform, "Txt", Loc("Pular", "Skip"), 11, TextAnchor.MiddleCenter,
                new Vector2(19f, 0f), new Vector2(47f, 24f), new Color(0.84f, 0.88f, 0.96f), FontStyle.Bold);
            _tutSkipBtn = skipBtn.gameObject;

            _tutBody = MakeText(_tutorialCard, "TutBody", "", 13, TextAnchor.UpperLeft,
                new Vector2(16f, -42f), new Vector2(388f, 100f), new Color(0.92f, 0.95f, 1f), FontStyle.Normal);
            _tutBody.horizontalOverflow = HorizontalWrapMode.Wrap;
            _tutBody.verticalOverflow = VerticalWrapMode.Truncate;
            _tutBody.lineSpacing = 1.15f;

            _tutProgress = MakeText(_tutorialCard, "TutProg", "", 13, TextAnchor.MiddleLeft,
                new Vector2(16f, -152f), new Vector2(388f, 24f), Emerald, FontStyle.Bold);
            _tutProgress.horizontalOverflow = HorizontalWrapMode.Wrap;
            _tutProgress.verticalOverflow = VerticalWrapMode.Truncate;

            for (int i = 0; i < 4; i++)
            {
                var dot = MakePanel(_tutorialCard, "Dot" + i,
                    new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f),
                    new Vector2(16f + i * 99f, 12f), new Vector2(91f, 7f), new Color(0.036f, 0.036f, 0.036f, 1f));
                _tutDots[i] = dot.GetComponent<Image>();
            }
            _tutorialCard.gameObject.SetActive(false);

            // 3. Dock Rapido de Acoes RTS (x=[230,1434], y_top=[776,824] -> zero overlap com BottomBar/Tooltip/CenterHint)
            _dockRoot = MakePanel(root, "TerraNovaRtsDock",
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(-128f, 256f), new Vector2(1204f, 48f), BgDark);
            AddBorder(_dockRoot.gameObject, new Color(0.32f, 0.44f, 0.62f, 0.75f));

            float x = 10f;
            AddDockAction("base", IconUpgradePath, Loc("Colocar Base", "Place Base"), new Color(0.16f, 0.24f, 0.38f, 0.95f), Gold, x, 134f, () => OnEstablishOrUpgradeBase?.Invoke()); x += 140f;
            AddDockAction("build", IconBuildPath, Loc("[B] Construir", "[B] Build"), new Color(0.24f, 0.22f, 0.12f, 0.96f), Gold, x, 120f, ToggleBuildStrip); x += 126f;
            AddDockAction("miner", IconWorkerPath, Loc("Minerador", "Miner"), new Color(0.12f, 0.26f, 0.24f, 0.95f), Emerald, x, 114f, () => OnTrainMinerRobot?.Invoke()); x += 120f;
            AddDockAction("soldier", IconArmyPath, Loc("Soldado", "Soldier"), new Color(0.16f, 0.22f, 0.36f, 0.95f), Cyan, x, 108f, () => OnTrainSoldier?.Invoke()); x += 114f;
            AddDockAction("guard", IconHoldPath, Loc("[G] Defesa", "[G] Defense"), new Color(0.18f, 0.20f, 0.30f, 0.95f), new Color(0.85f, 0.88f, 0.98f), x, 118f, () =>
            {
                if (OnToggleHeroGuardStance != null) OnToggleHeroGuardStance.Invoke();
                else OnUpgradeDefenseTower?.Invoke();
            });
            _guardIcon = _actionButtons["guard"].btn.transform.Find("Icon")?.GetComponent<Image>();
            x += 124f;

            // Faixa retratil de Construcao Livre (x=[327,1337], y_top=[726,770])
            _buildStrip = MakePanel(root, "TerraNovaBuildStrip",
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(-128f, 310f), new Vector2(1010f, 44f), new Color(0.024f, 0.024f, 0.024f, 0.96f));
            AddBorder(_buildStrip.gameObject, Gold);
            var buildItems = new (string id, string icon, string labelPt, string labelEn, Color txt)[]
            {
                (SquadCatalog.ExpMain, IconCrystalPath, "Base/Exp. (400)", "Base (400)", Gold),
                (SquadCatalog.ExpBarracks, IconArmyPath, "Quartel (150)", "Barracks (150)", Cyan),
                (SquadCatalog.ExpTower, IconBuildPath, "Torre (120)", "Tower (120)", new Color(0.88f, 0.90f, 1f)),
                (SquadCatalog.ExpSupply, IconSupplyPath, "Aloj. +8 (100)", "Supply +8 (100)", Emerald),
                (SquadCatalog.ExpForge, IconUpgradePath, "Forja (150)", "Forge (150)", new Color(1f, 0.78f, 0.45f)),
                (SquadConquestCatalog.ExpMineRefinery, IconWorkerPath, "Refinaria (160)", "Refinery (160)", new Color(0.65f, 0.96f, 0.85f)),
            };
            float bx = 8f;
            for (int bi = 0; bi < buildItems.Length; bi++)
            {
                var item = buildItems[bi];
                float bw = 160f;
                var bbtn = MakeButton(_buildStrip, "FreeBuild_" + item.id, new Vector2(bx, -5f), new Vector2(bw, 34f),
                    new Color(0.14f, 0.20f, 0.32f, 0.96f), () =>
                    {
                        _buildStripOpen = false;
                        _buildStrip.gameObject.SetActive(false);
                        OnFreePlaceBuilding?.Invoke(item.id);
                    });
                AddPngIcon((RectTransform)bbtn.transform, "Icon", item.icon, new Vector2(7f, -8f), 18f);
                var blbl = MakeText((RectTransform)bbtn.transform, "Txt", Loc(item.labelPt, item.labelEn), 11, TextAnchor.MiddleCenter,
                    new Vector2(26f, 0f), new Vector2(bw - 30f, 34f), item.txt, FontStyle.Bold);
                _buildStripLabels.Add((blbl, item.labelPt, item.labelEn));
                bx += bw + 6f;
            }
            _buildStrip.gameObject.SetActive(false);

            MakePanel(_dockRoot, "Sep1", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(x, 0f), new Vector2(2f, 30f), new Color(0.45f, 0.55f, 0.72f, 0.45f));
            x += 10f;

            AddDockAction("attack", IconAttackMovePath, Loc("Atacar Base", "Attack Base"), new Color(0.42f, 0.12f, 0.16f, 0.96f), new Color(1f, 0.78f, 0.78f), x, 128f, () => OnTroopsAttackEnemyBase?.Invoke()); x += 134f;
            AddDockAction("defend", IconHoldPath, Loc("Defender", "Defend"), new Color(0.14f, 0.24f, 0.34f, 0.95f), new Color(0.76f, 0.92f, 1f), x, 112f, () => OnTroopsDefendBase?.Invoke()); x += 118f;
            AddDockAction("follow", IconRallyPath, Loc("Seguir Herói", "Follow Hero"), new Color(0.24f, 0.18f, 0.36f, 0.95f), new Color(0.92f, 0.80f, 1f), x, 128f, () => OnTroopsFollowHero?.Invoke()); x += 134f;

            // Toggle Camera / Movimento Livre dos Herois ([V] Camera)
            var freeBtn = MakeButton(_dockRoot, "BtnHeroFreeMove", new Vector2(x, -6f), new Vector2(144f, 36f),
                new Color(0.10f, 0.30f, 0.20f, 0.95f), () => OnToggleHeroFreeMove?.Invoke());
            _heroFreeMoveBg = freeBtn.GetComponent<Image>();
            AddBorder(freeBtn.gameObject, Emerald);
            _heroFreeMoveIcon = AddPngIcon((RectTransform)freeBtn.transform, "Icon", IconCheckPath, new Vector2(8f, -9f), 18f);
            _heroFreeMoveTxt = MakeText((RectTransform)freeBtn.transform, "Txt",
                Loc("[V] Câmera", "[V] Camera"), 12, TextAnchor.MiddleCenter,
                new Vector2(28f, 0f), new Vector2(112f, 36f), Emerald, FontStyle.Bold);

            // Ponteiro dourado animado do tutorial (PNG real sem glifo Unicode)
            var beaconTex = Resources.Load<Texture2D>("Textures/UI/Tutorial/pointer_tutorial_beacon_aaa");
            if (beaconTex != null)
            {
                _pointerBeaconSprite = Sprite.Create(
                    beaconTex,
                    new Rect(0f, 0f, beaconTex.width, beaconTex.height),
                    new Vector2(0.5f, 0.5f));
                _createdSprites.Add(_pointerBeaconSprite);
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

        private void RefreshStaticLabelsIfLanguageChanged()
        {
            var lang = LocalizationCatalog.ActiveLanguage;
            if (lang == _builtLang) return;
            _builtLang = lang;
            if (_tutSkipTxt != null) _tutSkipTxt.text = Loc("Pular", "Skip");
            if (_actionButtons.TryGetValue("base", out var b)) b.txt.text = Loc("Colocar Base", "Place Base");
            if (_actionButtons.TryGetValue("build", out var bld)) bld.txt.text = Loc("[B] Construir", "[B] Build");
            if (_actionButtons.TryGetValue("miner", out var mn)) mn.txt.text = Loc("Minerador", "Miner");
            if (_actionButtons.TryGetValue("soldier", out var sl)) sl.txt.text = Loc("Soldado", "Soldier");
            if (_actionButtons.TryGetValue("guard", out var gd)) gd.txt.text = Loc("[G] Defesa", "[G] Defense");
            if (_actionButtons.TryGetValue("attack", out var at)) at.txt.text = Loc("Atacar Base", "Attack Base");
            if (_actionButtons.TryGetValue("defend", out var df)) df.txt.text = Loc("Defender", "Defend");
            if (_actionButtons.TryGetValue("follow", out var fl)) fl.txt.text = Loc("Seguir Herói", "Follow Hero");
            if (_heroFreeMoveTxt != null) _heroFreeMoveTxt.text = Loc("[V] Câmera", "[V] Camera");
            for (int i = 0; i < _buildStripLabels.Count; i++)
            {
                var entry = _buildStripLabels[i];
                if (entry.txt != null) entry.txt.text = Loc(entry.pt, entry.en);
            }
        }

        private void ToggleBuildStrip()
        {
            _buildStripOpen = !_buildStripOpen;
            if (_buildStrip != null) _buildStrip.gameObject.SetActive(_buildStripOpen);
        }

        private void AddDockAction(string key, string iconPath, string label, Color bg, Color txtColor, float x, float w, Action onClick)
        {
            var btn = MakeButton(_dockRoot, "Dock_" + key, new Vector2(x, -6f), new Vector2(w, 36f), bg, onClick);
            var img = btn.GetComponent<Image>();
            var glow = btn.gameObject.AddComponent<Outline>();
            glow.effectColor = new Color(Gold.r, Gold.g, Gold.b, 0f);
            glow.effectDistance = new Vector2(2f, -2f);
            AddPngIcon((RectTransform)btn.transform, "Icon", iconPath, new Vector2(7f, -8f), 20f);
            var txt = MakeText((RectTransform)btn.transform, "Txt", label, 12, TextAnchor.MiddleCenter,
                new Vector2(28f, 0f), new Vector2(w - 32f, 36f), txtColor, FontStyle.Bold);
            _actionButtons[key] = (btn, img, glow, txt);
        }

        public void Refresh(
            SquadBattleSim sim,
            SquadFaction human,
            bool heroFreeMoveEnabled,
            float dt)
        {
            _lastSim = sim;
            if (sim == null)
            {
                InvulnerabilityGuard.Release(InvulnerableOwnerId);
                return;
            }
            RefreshStaticLabelsIfLanguageChanged();

            // 1. Barra de HP da Base Inimiga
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
                    string baseName = LocPt(enemyBase.NamePt).ToUpperInvariant();
                    _enemyTitleText.text = Loc($"BASE INIMIGA | {baseName}", $"ENEMY BASE | {baseName}");
                }
                else if (sim.IsOver && sim.Winner == human)
                {
                    _enemyHpFill.fillAmount = 0f;
                    _enemyHpText.text = Loc("DESTRUÍDA!", "DESTROYED!");
                    _enemyTitleText.text = Loc("BASE INIMIGA | CONQUISTADA", "ENEMY BASE | CONQUERED");
                }
            }

            // 2. Estado visual de [G] Defesa e [V] Camera
            if (_actionButtons.TryGetValue("guard", out var guardBtn))
            {
                guardBtn.bg.color = HeroGuardActive
                    ? new Color(0.12f, 0.34f, 0.28f, 0.96f)
                    : new Color(0.18f, 0.20f, 0.30f, 0.95f);
                guardBtn.txt.color = HeroGuardActive ? Emerald : new Color(0.85f, 0.88f, 0.98f);
                if (_guardIcon != null) _guardIcon.color = HeroGuardActive ? Emerald : Color.white;
            }
            if (_heroFreeMoveBg != null && _heroFreeMoveTxt != null)
            {
                _heroFreeMoveBg.color = heroFreeMoveEnabled
                    ? new Color(0.10f, 0.32f, 0.20f, 0.96f)
                    : new Color(0.16f, 0.18f, 0.24f, 0.92f);
                _heroFreeMoveTxt.color = heroFreeMoveEnabled ? Emerald : new Color(0.75f, 0.80f, 0.88f);
                if (_heroFreeMoveIcon != null) _heroFreeMoveIcon.gameObject.SetActive(heroFreeMoveEnabled);
                _heroFreeMoveTxt.text = Loc("[V] Câmera", "[V] Camera");
            }

            // 3. Tutorial Interativo em 4 Passos (altura dinamica nao-truncante)
            var tut = sim.TerraNovaTutorial;
            InvulnerabilityGuard.SetActive(InvulnerableOwnerId, tut != null && tut.IsActive, InvulnerabilityReason.Tutorial);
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
                    LayoutTutorialCardHeight();

                    int stepNum = tut.StepNumber;
                    for (int i = 0; i < 4; i++)
                    {
                        if (i + 1 < stepNum) _tutDots[i].color = Emerald;
                        else if (i + 1 == stepNum) _tutDots[i].color = Gold;
                        else _tutDots[i].color = new Color(0.036f, 0.036f, 0.036f, 1f);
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
                        _tutTitle.text = Loc("[RTS] BATALHA RTS INICIADA!", "[RTS] BATTLE STARTED!");
                        _tutBody.text = Loc(
                            "Suas tropas estão em combate! Mova seus Heróis livremente (WASD) e destrua a Base Inimiga para conquistar o planeta.",
                            "Your squads are engaged! Move your Heroes freely (WASD) and destroy the Enemy Citadel to conquer the planet.");
                        _tutProgress.text = Loc(
                            "Objetivo: Destruir a Cidadela Arconde (NE)",
                            "Goal: Destroy the Archon Citadel (NE)");
                        LayoutTutorialCardHeight();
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

            // 4. Pulso visual + ponteiro dourado animado (PNG real) acima do botao destacado do tutorial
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
                    float bobY = Mathf.Sin(t * 5.8f) * 4f;
                    float targetX = activeBtnRt.anchoredPosition.x + activeBtnRt.sizeDelta.x * 0.5f;
                    float targetY = activeBtnRt.anchoredPosition.y + 26f + bobY;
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

        private void LayoutTutorialCardHeight()
        {
            if (_tutorialCard == null || _tutBody == null || _tutProgress == null) return;
            const float cardWidth = 420f;
            const float bodyWidth = 388f;
            const float topPad = 10f;
            const float titleToBodyGap = 8f;
            const float bodyToProgressGap = 10f;
            const float progressToDotsGap = 10f;
            const float dotsHeight = 7f;
            const float bottomPad = 12f;

            float titleH = _tutTitle != null ? Mathf.Max(24f, Mathf.Ceil(_tutTitle.preferredHeight)) : 24f;
            float bodyH = Mathf.Max(72f, Mathf.Ceil(_tutBody.preferredHeight));
            float progH = Mathf.Max(22f, Mathf.Ceil(_tutProgress.preferredHeight));
            float targetH = Mathf.Max(190f, topPad + titleH + titleToBodyGap + bodyH + bodyToProgressGap + progH + progressToDotsGap + dotsHeight + bottomPad);

            if (Mathf.Abs(targetH - _lastTutorialHeight) > 1f
                || Mathf.Abs(_tutBody.rectTransform.sizeDelta.y - bodyH) > 1f
                || Mathf.Abs(_tutProgress.rectTransform.sizeDelta.y - progH) > 1f)
            {
                _lastTutorialHeight = targetH;
                _tutorialCard.sizeDelta = new Vector2(cardWidth, targetH);
                if (_tutTitle != null)
                    _tutTitle.rectTransform.sizeDelta = new Vector2(310f, titleH);
                float bodyY = topPad + titleH + titleToBodyGap;
                _tutBody.rectTransform.anchoredPosition = new Vector2(16f, -bodyY);
                _tutBody.rectTransform.sizeDelta = new Vector2(bodyWidth, bodyH);
                float progY = bodyY + bodyH + bodyToProgressGap;
                _tutProgress.rectTransform.anchoredPosition = new Vector2(16f, -progY);
                _tutProgress.rectTransform.sizeDelta = new Vector2(bodyWidth, progH);
            }
        }

        private Image AddPngIcon(Transform parent, string name, string resourcePath, Vector2 topLeftPos, float size)
        {
            var tex = Resources.Load<Texture2D>(resourcePath);
            if (tex == null) return null;
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = topLeftPos;
            rt.sizeDelta = new Vector2(size, size);
            var img = go.GetComponent<Image>();
            var sprite = Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height), new Vector2(0.5f, 0.5f));
            _createdSprites.Add(sprite);
            img.sprite = sprite;
            img.preserveAspect = true;
            img.raycastTarget = false;
            return img;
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
            InvulnerabilityGuard.Release(InvulnerableOwnerId);
            StopAndResetRtsVoice();
        }

        private void OnDestroy()
        {
            InvulnerabilityGuard.Release(InvulnerableOwnerId);
            StopAndResetRtsVoice();
            for (int i = 0; i < _createdSprites.Count; i++)
            {
                if (_createdSprites[i] != null)
                    Destroy(_createdSprites[i]);
            }
            _createdSprites.Clear();
            _pointerBeaconSprite = null;
        }

        public bool IsPointerOver(Vector2 screen)
        {
            if (_dockRoot != null && _dockRoot.gameObject.activeInHierarchy &&
                RectTransformUtility.RectangleContainsScreenPoint(_dockRoot, screen, null)) return true;
            if (_buildStrip != null && _buildStrip.gameObject.activeInHierarchy &&
                RectTransformUtility.RectangleContainsScreenPoint(_buildStrip, screen, null)) return true;
            if (_tutorialCard != null && _tutorialCard.gameObject.activeInHierarchy &&
                RectTransformUtility.RectangleContainsScreenPoint(_tutorialCard, screen, null)) return true;
            if (_enemyBarRoot != null && _enemyBarRoot.gameObject.activeInHierarchy &&
                RectTransformUtility.RectangleContainsScreenPoint(_enemyBarRoot, screen, null)) return true;
            return false;
        }

        // Helpers UI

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
