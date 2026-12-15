using System;
using PlanetDiscover.Backend;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Presentation.Input;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Modal cósmico de morte. Aparece TODA vez que o jogador morre (qualquer cena) e explica a regra real do jogo:
    /// ao morrer o laço temporal devolve o último checkpoint salvo e todo o XP ganho depois dele se perde — por isso é preciso
    /// ativar os cristais de checkpoint. Mostra também quanto XP essa queda custou.
    /// Quem decide QUANDO abrir é o <see cref="DeathRewindNoticeDriver"/>: espera o fim do rewind visual (TimeLoopRewindOverlay).
    /// </summary>
    public sealed class DeathRewindNoticeModal
    {
        public const string LayerName = "DeathRewindNoticeLayer";
        public const int SortingOrder = 9992;
        public const string InputGateOwner = "death-rewind-notice";
        private const float CardWidth = 560f;
        private const float KeyGraceSeconds = 0.45f;

        private GameObject _docGo;
        private UIDocument _doc;
        private PanelSettings _panelSettings;
        private VisualElement _scrim;
        private float _openTime;

        public bool IsOpen { get; private set; }

        public void Open(DeathNoticeContent c)
        {
            if (c == null || IsOpen) return;
            Build(c);
            IsOpen = true;
            _openTime = Time.realtimeSinceStartup;
            _scrim.style.display = DisplayStyle.Flex;
            UIInputBlocker.SetModalOpen(InputGateOwner, true);
            CosmicUi.EnterAnimation(_scrim.Q<VisualElement>("DeathNoticeCard"));
        }

        public void Close()
        {
            if (!IsOpen) return;
            IsOpen = false;
            UIInputBlocker.SetModalOpen(InputGateOwner, false);
            UIInputBlocker.SwallowPointer();
            Destroy();
        }

        /// <summary>Todo frame enquanto aberto: [ENTER] / [ESPAÇO] / [ESC] fecham (após a pequena folga anti-vazamento de input).</summary>
        public void Tick()
        {
            if (!IsOpen) return;
            DeathRewindNoticeDriver.CancelGuard = true;
            if (Time.realtimeSinceStartup - _openTime < KeyGraceSeconds) return;
            var kb = Keyboard.current;
            if (kb == null) return;
            if (kb.escapeKey.wasPressedThisFrame)
            {
                DeathRewindNoticeDriver.CancelConsumedFrame = Time.frameCount;
                Close();
                return;
            }
            if (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame)
                Close();
        }

        public void Destroy()
        {
            DeathRewindNoticeDriver.CancelGuard = false;
            if (_scrim != null) UIInputBlocker.UnregisterPanelRoot(_doc != null ? _doc.rootVisualElement : null);
            if (_docGo != null)
            {
                if (Application.isPlaying) UnityEngine.Object.Destroy(_docGo);
                else UnityEngine.Object.DestroyImmediate(_docGo);
            }
            if (_panelSettings != null)
            {
                if (Application.isPlaying) UnityEngine.Object.Destroy(_panelSettings);
                else UnityEngine.Object.DestroyImmediate(_panelSettings);
            }
            _docGo = null; _doc = null; _panelSettings = null; _scrim = null;
        }

        private void Build(DeathNoticeContent c)
        {
            if (_docGo != null) Destroy();
            UguiEventSystemBootstrap.Ensure();
            _docGo = new GameObject("DeathRewindNotice_UIDoc");
            if (Application.isPlaying) UnityEngine.Object.DontDestroyOnLoad(_docGo);
            _docGo.SetActive(false);
            _doc = _docGo.AddComponent<UIDocument>();

            var shared = Resources.Load<PanelSettings>("UI/RuntimePanelSettings");
            _panelSettings = shared != null ? UnityEngine.Object.Instantiate(shared) : ScriptableObject.CreateInstance<PanelSettings>();
            if (_panelSettings.themeStyleSheet == null)
            {
                var theme = Resources.Load<ThemeStyleSheet>("UI/UnityDefaultRuntimeTheme");
                if (theme != null) _panelSettings.themeStyleSheet = theme;
            }
            _panelSettings.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            _panelSettings.referenceResolution = new Vector2Int(1920, 1080);
            _panelSettings.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
            _panelSettings.match = 0.5f;
            _panelSettings.sortingOrder = SortingOrder;
            _doc.panelSettings = _panelSettings;
            _docGo.SetActive(true);

            var root = _doc.rootVisualElement;
            root.Clear();
            root.pickingMode = PickingMode.Ignore;
            UIInputBlocker.RegisterPanelRoot(root);

            _scrim = new VisualElement { name = LayerName, pickingMode = PickingMode.Position };
            _scrim.style.position = Position.Absolute;
            _scrim.style.left = 0; _scrim.style.top = 0; _scrim.style.right = 0; _scrim.style.bottom = 0;
            _scrim.style.backgroundColor = new Color(0.01f, 0.015f, 0.04f, 0.72f);
            _scrim.style.alignItems = Align.Center;
            _scrim.style.justifyContent = Justify.Center;
            _scrim.style.display = DisplayStyle.None;
            root.Add(_scrim);

            var card = new VisualElement { name = "DeathNoticeCard", pickingMode = PickingMode.Position };
            card.style.width = CardWidth;
            card.style.maxWidth = Length.Percent(92);
            card.style.maxHeight = Length.Percent(90);
            card.style.paddingLeft = 28; card.style.paddingRight = 28;
            card.style.paddingTop = 22; card.style.paddingBottom = 20;
            card.style.flexDirection = FlexDirection.Column;
            card.RegisterCallback<ClickEvent>(evt => evt.StopPropagation());
            var skin = CosmicSkin.Attach(card, CosmicSurface.Panel, CosmicTheme.Life);
            skin.DeepObsidianFill = true;
            skin.Chamfer = 12f;
            skin.GlowPad = 10f;
            _scrim.Add(card);

            var kicker = new Label(c.Kicker) { pickingMode = PickingMode.Ignore };
            kicker.style.fontSize = 12;
            kicker.style.unityFontStyleAndWeight = FontStyle.Bold;
            kicker.style.letterSpacing = 2.4f;
            kicker.style.color = CosmicTheme.Gold;
            kicker.style.unityTextAlign = TextAnchor.MiddleCenter;
            kicker.style.marginBottom = 6;
            card.Add(kicker);

            var title = new Label(c.Title) { pickingMode = PickingMode.Ignore };
            title.style.fontSize = 26;
            title.style.unityFontStyleAndWeight = FontStyle.Bold;
            title.style.color = new Color(1f, 0.86f, 0.80f, 1f);
            title.style.textShadow = CosmicUi.Glow(CosmicTheme.Life, 8f, 0.7f);
            title.style.unityTextAlign = TextAnchor.MiddleCenter;
            title.style.whiteSpace = WhiteSpace.Normal;
            title.style.marginBottom = 10;
            card.Add(title);

            card.Add(CosmicUi.Divider(CosmicTheme.Life));

            var scroll = new ScrollView(ScrollViewMode.Vertical) { pickingMode = PickingMode.Position };
            scroll.style.flexShrink = 1;
            scroll.style.marginTop = 10;
            card.Add(scroll);

            var body = new Label(c.Body) { pickingMode = PickingMode.Ignore };
            body.style.fontSize = 15;
            body.style.color = new Color(0.86f, 0.90f, 0.97f, 1f);
            body.style.whiteSpace = WhiteSpace.Normal;
            body.style.unityTextAlign = TextAnchor.UpperLeft;
            body.style.marginBottom = 12;
            scroll.Add(body);

            var xpBox = new VisualElement { pickingMode = PickingMode.Ignore };
            Color xpAccent = c.HighlightLoss ? CosmicTheme.Life : CosmicTheme.Cyan;
            xpBox.style.backgroundColor = new Color(xpAccent.r * 0.18f, xpAccent.g * 0.18f, xpAccent.b * 0.18f, 0.92f);
            xpBox.style.borderLeftWidth = 3;
            xpBox.style.borderLeftColor = xpAccent;
            xpBox.style.paddingLeft = 12; xpBox.style.paddingRight = 12;
            xpBox.style.paddingTop = 8; xpBox.style.paddingBottom = 8;
            xpBox.style.borderTopRightRadius = 5; xpBox.style.borderBottomRightRadius = 5;
            xpBox.style.marginBottom = 10;
            var xp = new Label(c.XpLine) { pickingMode = PickingMode.Ignore };
            xp.style.fontSize = 15;
            xp.style.unityFontStyleAndWeight = FontStyle.Bold;
            xp.style.color = c.HighlightLoss ? new Color(1f, 0.55f, 0.58f, 1f) : new Color(0.54f, 0.92f, 1f, 1f);
            xp.style.whiteSpace = WhiteSpace.Normal;
            xpBox.Add(xp);
            scroll.Add(xpBox);

            var tipBox = new VisualElement { pickingMode = PickingMode.Ignore };
            tipBox.style.backgroundColor = new Color(0.07f, 0.055f, 0.02f, 0.92f);
            tipBox.style.borderLeftWidth = 3;
            tipBox.style.borderLeftColor = CosmicTheme.Gold;
            tipBox.style.paddingLeft = 12; tipBox.style.paddingRight = 12;
            tipBox.style.paddingTop = 8; tipBox.style.paddingBottom = 8;
            tipBox.style.borderTopRightRadius = 5; tipBox.style.borderBottomRightRadius = 5;
            tipBox.style.marginBottom = 6;
            var tip = new Label("◆ " + c.Tip) { pickingMode = PickingMode.Ignore };
            tip.style.fontSize = 14;
            tip.style.color = new Color(1f, 0.92f, 0.70f, 1f);
            tip.style.whiteSpace = WhiteSpace.Normal;
            tipBox.Add(tip);
            scroll.Add(tipBox);

            var btnRow = new VisualElement { pickingMode = PickingMode.Position };
            btnRow.style.alignItems = Align.Center;
            btnRow.style.marginTop = 12;
            var ok = CosmicUi.EnergyButton(c.ButtonLabel, CosmicTheme.Gold, Close, 42f);
            ok.focusable = false; // senão o [ENTER] "clicaria" de novo no botão recém-clicado
            ok.style.minWidth = 180;
            btnRow.Add(ok);
            card.Add(btnRow);

            var hint = new Label(c.KeyHint) { pickingMode = PickingMode.Ignore };
            hint.style.fontSize = 10.5f;
            hint.style.color = new Color(0.62f, 0.70f, 0.82f, 0.9f);
            hint.style.unityTextAlign = TextAnchor.MiddleCenter;
            hint.style.marginTop = 8;
            card.Add(hint);
        }
    }

    /// <summary>
    /// Gatilho do modal de morte: vive sozinho (criado após a 1ª cena, sem tocar em cenas/prefabs), escuta
    /// <see cref="GameSession.AnyPlayerRewoundFromDeath"/> e abre o <see cref="DeathRewindNoticeModal"/> toda vez, assim que o
    /// efeito do laço temporal termina. Mortes seguidas durante o efeito viram um único modal (o relatório mais recente).
    /// </summary>
    public sealed class DeathRewindNoticeDriver : MonoBehaviour
    {
        public const string ObjectName = "DeathRewindNoticeDriver";

        /// <summary>true enquanto o modal aberto deve ficar com o [ESC] (o roteador de atalhos não abre Configurações).</summary>
        public static bool CancelGuard;
        public static int CancelConsumedFrame = -1;
        public static bool ConsumesCancelNow => CancelGuard || CancelConsumedFrame == Time.frameCount;

        private static DeathRewindNoticeDriver _instance;
        private readonly DeathRewindNoticeModal _modal = new DeathRewindNoticeModal();
        private DeathRewindReport _pending;
        private GameLanguage _pendingLang = GameLanguage.BR;

        public bool IsPending => _pending != null;
        public bool IsOpen => _modal.IsOpen;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { _instance = null; CancelGuard = false; CancelConsumedFrame = -1; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            if (_instance != null) return;
            var go = new GameObject(ObjectName);
            DontDestroyOnLoad(go);
            _instance = go.AddComponent<DeathRewindNoticeDriver>();
        }

        private void OnEnable() => GameSession.AnyPlayerRewoundFromDeath += HandleRewound;

        private void OnDisable()
        {
            GameSession.AnyPlayerRewoundFromDeath -= HandleRewound;
            _modal.Close();
            CancelGuard = false;
        }

        private void HandleRewound(GameSession session, DeathRewindReport report)
        {
            if (!DeathRewindNoticeRules.ShouldShow(report)) return;
            _pending = report;
            _pendingLang = session != null ? session.ActiveLanguage : LocalizationCatalog.ActiveLanguage;
        }

        private void Update()
        {
            if (_modal.IsOpen) { _modal.Tick(); return; }
            CancelGuard = false;
            if (_pending == null) return;
            if (TimeLoopRewindOverlay.IsPlaying) return; // espera o rebobinar terminar: o modal nunca fica sob o efeito
            var report = _pending;
            _pending = null;
            _modal.Open(DeathRewindNoticeRules.BuildContent(report, _pendingLang));
        }
    }
}
