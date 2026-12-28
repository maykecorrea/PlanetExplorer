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
    /// Modal cósmico épico de morte (Paleta: preto obsidiana, branco porcelana, vermelho carmesim e ouro imperial com detalhes neon).
    /// Aparece TODA vez que o jogador morre (qualquer cena) e explica a regra real do jogo: ao morrer o laço temporal devolve
    /// o último checkpoint salvo e todo o XP ganho depois dele se perde — por isso é preciso ativar os cristais de checkpoint.
    /// Quem decide QUANDO abrir é o <see cref="DeathRewindNoticeDriver"/>: espera o fim do rewind visual (TimeLoopRewindOverlay).
    /// </summary>
    public sealed class DeathRewindNoticeModal
    {
        public const string LayerName = "DeathRewindNoticeLayer";
        public const int SortingOrder = 9992;
        public const string InputGateOwner = "death-rewind-notice";

        private const string StyleSheetResource = "UI/DeathRewindNoticeModal";
        private const string BackdropResource = "Textures/UI/DeathRewind/bg_death_rewind_backdrop";
        private const string CrestResource = "Textures/UI/DeathRewind/death_cosmic_skull_angels_crest";
        private const string FrameResource = "Textures/UI/DeathRewind/frame_death_rewind_card";
        private const string DiamondIconResource = "Textures/UI/DeathRewind/icon_death_checkpoint_diamond";

        private const float KeyGraceSeconds = 0.45f;
        private const int EmberCount = 44;

        // Paleta estrita: Preto / Branco / Vermelho Carmesim / Ouro Imperial Neon (zero ciano/azul).
        private static readonly Color NeonCrimson = new Color(1f, 0.14f, 0.22f, 1f);
        private static readonly Color DeepCrimson = new Color(0.72f, 0.06f, 0.14f, 1f);
        private static readonly Color ImperialGold = new Color(0.90f, 0.72f, 0.34f, 1f);
        private static readonly Color PaleGold = new Color(1f, 0.90f, 0.64f, 1f);
        private static readonly Color PorcelainWhite = new Color(0.98f, 0.96f, 0.93f, 1f);

        private struct Ember
        {
            public float X;       // normalizado [0..1]
            public float Y;       // normalizado [0..1]
            public float Speed;   // deslocamento vertical/s
            public float Drift;   // amplitude senoidal horizontal
            public float Phase;
            public float Size;
            public byte Tone;     // 0 = branco, 1 = ouro, 2 = carmesim
        }

        private GameObject _docGo;
        private UIDocument _doc;
        private PanelSettings _panelSettings;
        private VisualElement _scrim;
        private VisualElement _backdrop;
        private VisualElement _stage;
        private VisualElement _crestWrap;
        private VisualElement _vignetteFx;
        private VisualElement _embersFx;
        private VisualElement _astrolabeFx;
        private VisualElement _eyePulseFx;
        private VisualElement _dividerFx;
        private VisualElement _cardRimFx;
        private IVisualElementScheduledItem _animSchedule;

        private Ember[] _embers;
        private float _openTime;
        private float _animTime;
        private float _lastAnimRealtime;

        public bool IsOpen { get; private set; }

        public void Open(DeathNoticeContent c)
        {
            if (c == null || IsOpen) return;
            Build(c);
            IsOpen = true;
            _openTime = Time.realtimeSinceStartup;
            _lastAnimRealtime = _openTime;
            _animTime = 0f;

            _scrim.style.display = DisplayStyle.Flex;
            _scrim.AddToClassList("pd-dr-scrim--entering");
            _stage.AddToClassList("pd-dr-stage--entering");
            _scrim.schedule.Execute(() =>
            {
                if (_scrim == null) return;
                _scrim.RemoveFromClassList("pd-dr-scrim--entering");
                _stage?.RemoveFromClassList("pd-dr-stage--entering");
            }).StartingIn(16);

            _animSchedule = _scrim.schedule.Execute(StepAmbientAnimation).Every(33);
            UIInputBlocker.SetModalOpen(InputGateOwner, true);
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
            if (_animSchedule != null)
            {
                _animSchedule.Pause();
                _animSchedule = null;
            }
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
            _backdrop = null; _stage = null; _crestWrap = null;
            _vignetteFx = null; _embersFx = null; _astrolabeFx = null;
            _eyePulseFx = null; _dividerFx = null; _cardRimFx = null;
        }

        private void Build(DeathNoticeContent c)
        {
            if (_docGo != null) Destroy();
            UguiEventSystemBootstrap.Ensure();
            InitEmbers();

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
            root.AddToClassList("pd-dr-root");
            var uss = Resources.Load<StyleSheet>(StyleSheetResource);
            if (uss != null) root.styleSheets.Add(uss);
            UIInputBlocker.RegisterPanelRoot(root);

            _scrim = new VisualElement { name = LayerName, pickingMode = PickingMode.Position };
            _scrim.AddToClassList("pd-dr-scrim");
            _scrim.style.display = DisplayStyle.None;
            root.Add(_scrim);

            // 1. Fundo Eclipse Cósmico Full-Screen
            _backdrop = new VisualElement { pickingMode = PickingMode.Ignore };
            _backdrop.AddToClassList("pd-dr-backdrop");
            var bgTex = Resources.Load<Texture2D>(BackdropResource);
            if (bgTex != null) _backdrop.style.backgroundImage = new StyleBackground(bgTex);
            _scrim.Add(_backdrop);

            // 2. Vinheta Escura + Corona Sutil Carmesim/Ouro
            _vignetteFx = new VisualElement { pickingMode = PickingMode.Ignore };
            _vignetteFx.AddToClassList("pd-dr-vignette");
            _vignetteFx.generateVisualContent += PaintVignette;
            _scrim.Add(_vignetteFx);

            // 3. Campo de Brasas Neon (Branco / Ouro / Carmesim)
            _embersFx = new VisualElement { pickingMode = PickingMode.Ignore };
            _embersFx.AddToClassList("pd-dr-embers");
            _embersFx.generateVisualContent += PaintEmbers;
            _scrim.Add(_embersFx);

            // 4. Palco Central (Brasão Flutuante + Card Esculpido)
            _stage = new VisualElement { name = "DeathNoticeStage", pickingMode = PickingMode.Ignore };
            _stage.AddToClassList("pd-dr-stage");
            _scrim.Add(_stage);

            // 5. Card Principal Octogonal (adicionado antes do brasão para o brasão repousar POR CIMA da borda superior!)
            var card = new VisualElement { name = "DeathNoticeCard", pickingMode = PickingMode.Position };
            card.AddToClassList("pd-dr-card");
            card.RegisterCallback<ClickEvent>(evt => evt.StopPropagation());
            var frameTex = Resources.Load<Texture2D>(FrameResource);
            if (frameTex != null) card.style.backgroundImage = new StyleBackground(frameTex);
            _stage.Add(card);

            // Nebulosa interna sutil dentro da cavidade obsidiana
            var wash = new VisualElement { pickingMode = PickingMode.Ignore };
            wash.AddToClassList("pd-dr-card-wash");
            if (bgTex != null) wash.style.backgroundImage = new StyleBackground(bgTex);
            card.Add(wash);

            // Pulso neon carmesim/ouro fino nos trilhos da moldura
            _cardRimFx = new VisualElement { pickingMode = PickingMode.Ignore };
            _cardRimFx.AddToClassList("pd-dr-card-rim-fx");
            _cardRimFx.generateVisualContent += PaintCardRimPulse;
            card.Add(_cardRimFx);

            // Kicker com filetes dourados laterais
            var kickerRow = new VisualElement { pickingMode = PickingMode.Ignore };
            kickerRow.AddToClassList("pd-dr-kicker-row");
            var lineL = new VisualElement { pickingMode = PickingMode.Ignore };
            lineL.AddToClassList("pd-dr-kicker-line");
            lineL.AddToClassList("pd-dr-kicker-line--left");
            var kicker = new Label(c.Kicker) { pickingMode = PickingMode.Ignore };
            kicker.AddToClassList("pd-dr-kicker");
            kicker.style.textShadow = CosmicUi.Glow(ImperialGold, 8f, 0.55f);
            var lineR = new VisualElement { pickingMode = PickingMode.Ignore };
            lineR.AddToClassList("pd-dr-kicker-line");
            lineR.AddToClassList("pd-dr-kicker-line--right");
            kickerRow.Add(lineL);
            kickerRow.Add(kicker);
            kickerRow.Add(lineR);
            card.Add(kickerRow);

            // Título H1 Branco Porcelana com glow neon carmesim
            var title = new Label(c.Title) { pickingMode = PickingMode.Ignore };
            title.AddToClassList("pd-dr-title");
            title.style.textShadow = CosmicUi.Glow(NeonCrimson, 12f, 0.80f);
            card.Add(title);

            // Divisor laser carmesim -> ouro -> losango branco -> ouro -> carmesim
            _dividerFx = new VisualElement { pickingMode = PickingMode.Ignore };
            _dividerFx.AddToClassList("pd-dr-divider");
            _dividerFx.generateVisualContent += PaintDivider;
            card.Add(_dividerFx);

            // Área rolável (garante segurança em qualquer idioma/resolução)
            var scroll = new ScrollView(ScrollViewMode.Vertical) { pickingMode = PickingMode.Position };
            scroll.AddToClassList("pd-dr-scroll");
            scroll.verticalScrollerVisibility = ScrollerVisibility.Auto;
            scroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            card.Add(scroll);

            var body = new Label(c.Body) { pickingMode = PickingMode.Ignore };
            body.AddToClassList("pd-dr-body");
            scroll.Add(body);

            // Caixa de XP: Carmesim Neon (perda) ou Branco/Ouro (sem perda — ZERO ciano!)
            var xpBox = new VisualElement { pickingMode = PickingMode.Ignore };
            xpBox.AddToClassList("pd-dr-xp-box");
            xpBox.AddToClassList(c.HighlightLoss ? "pd-dr-xp-box--loss" : "pd-dr-xp-box--safe");
            var xp = new Label(c.XpLine) { pickingMode = PickingMode.Ignore };
            xp.AddToClassList("pd-dr-xp-text");
            xp.AddToClassList(c.HighlightLoss ? "pd-dr-xp-text--loss" : "pd-dr-xp-text--safe");
            if (c.HighlightLoss) xp.style.textShadow = CosmicUi.Glow(NeonCrimson, 8f, 0.65f);
            xpBox.Add(xp);
            scroll.Add(xpBox);

            // Caixa de dica com ícone PNG transparente real (Regra Zero Emoji / Unicode)
            var tipBox = new VisualElement { pickingMode = PickingMode.Ignore };
            tipBox.AddToClassList("pd-dr-tip-box");
            var diamondTex = Resources.Load<Texture2D>(DiamondIconResource);
            if (diamondTex != null)
            {
                var diamondImg = new Image
                {
                    image = diamondTex,
                    scaleMode = ScaleMode.ScaleToFit,
                    pickingMode = PickingMode.Ignore
                };
                diamondImg.AddToClassList("pd-dr-tip-icon");
                tipBox.Add(diamondImg);
            }
            var tip = new Label(c.Tip) { pickingMode = PickingMode.Ignore };
            tip.AddToClassList("pd-dr-tip-text");
            tipBox.Add(tip);
            scroll.Add(tipBox);

            // Botão CTA esculpido Preto / Ouro / Carmesim Neon
            var btnRow = new VisualElement { pickingMode = PickingMode.Position };
            btnRow.AddToClassList("pd-dr-btn-row");
            var ok = new Button(Close)
            {
                text = c.ButtonLabel,
                focusable = false, // evita que [ENTER] clique novamente no botão recém-aberto
                pickingMode = PickingMode.Position
            };
            ok.AddToClassList("pd-dr-btn");
            ok.style.textShadow = CosmicUi.Glow(NeonCrimson, 8f, 0.55f);
            btnRow.Add(ok);
            card.Add(btnRow);

            var hint = new Label(c.KeyHint) { pickingMode = PickingMode.Ignore };
            hint.AddToClassList("pd-dr-hint");
            card.Add(hint);

            // 6. Brasão Flutuante de Caveira Cósmica + Anjos Serafins
            // Com flex-direction: column-reverse no .pd-dr-stage, adicionar o brasão DEPOIS do card
            // posiciona-o ACIMA no layout E o desenha À FRENTE da borda superior do card.
            _crestWrap = new VisualElement { name = "DeathCrestWrap", pickingMode = PickingMode.Ignore };
            _crestWrap.AddToClassList("pd-dr-crest-wrap");
            _stage.Add(_crestWrap);

            _astrolabeFx = new VisualElement { pickingMode = PickingMode.Ignore };
            _astrolabeFx.AddToClassList("pd-dr-astrolabe");
            _astrolabeFx.generateVisualContent += PaintAstrolabe;
            _crestWrap.Add(_astrolabeFx);

            var crestTex = Resources.Load<Texture2D>(CrestResource);
            if (crestTex != null)
            {
                var crestImg = new Image
                {
                    image = crestTex,
                    scaleMode = ScaleMode.ScaleToFit,
                    pickingMode = PickingMode.Ignore
                };
                crestImg.AddToClassList("pd-dr-crest-image");
                _crestWrap.Add(crestImg);
            }

            _eyePulseFx = new VisualElement { pickingMode = PickingMode.Ignore };
            _eyePulseFx.AddToClassList("pd-dr-eye-pulse");
            _eyePulseFx.generateVisualContent += PaintEyePulse;
            _crestWrap.Add(_eyePulseFx);
        }

        private void InitEmbers()
        {
            _embers = new Ember[EmberCount];
            var rng = new System.Random(133707);
            for (int i = 0; i < EmberCount; i++)
            {
                double r = rng.NextDouble();
                byte tone = r < 0.34 ? (byte)0 : (r < 0.68 ? (byte)1 : (byte)2);
                _embers[i] = new Ember
                {
                    X = (float)rng.NextDouble(),
                    Y = (float)rng.NextDouble(),
                    Speed = 0.022f + (float)rng.NextDouble() * 0.055f,
                    Drift = 0.008f + (float)rng.NextDouble() * 0.018f,
                    Phase = (float)(rng.NextDouble() * Math.PI * 2.0),
                    Size = 0.85f + (float)rng.NextDouble() * 1.45f,
                    Tone = tone
                };
            }
        }

        private void StepAmbientAnimation()
        {
            if (!IsOpen || _scrim == null) return;
            float now = Time.realtimeSinceStartup;
            float dt = Mathf.Clamp(now - _lastAnimRealtime, 0f, 0.08f);
            _lastAnimRealtime = now;
            _animTime += dt;

            // Flutuação suave da caveira e dos anjos (respiração épica)
            if (_crestWrap != null)
            {
                float bob = Mathf.Sin(_animTime * 1.45f) * 4.5f;
                _crestWrap.style.translate = new StyleTranslate(new Translate(0f, bob));
            }

            // Respiração sutil do fundo de eclipse
            if (_backdrop != null)
            {
                float sc = 1.015f + Mathf.Sin(_animTime * 0.35f) * 0.015f;
                _backdrop.style.scale = new StyleScale(new Scale(new Vector3(sc, sc, 1f)));
            }

            // Move as brasas (zero-GC)
            if (_embers != null)
            {
                for (int i = 0; i < _embers.Length; i++)
                {
                    _embers[i].Y -= _embers[i].Speed * dt;
                    if (_embers[i].Y < -0.04f) _embers[i].Y += 1.08f;
                }
            }

            _astrolabeFx?.MarkDirtyRepaint();
            _eyePulseFx?.MarkDirtyRepaint();
            _embersFx?.MarkDirtyRepaint();
            _cardRimFx?.MarkDirtyRepaint();
        }

        private void PaintVignette(MeshGenerationContext mgc)
        {
            float w = _vignetteFx.contentRect.width;
            float h = _vignetteFx.contentRect.height;
            if (w <= 2f || h <= 2f) return;

            var p = mgc.painter2D;
            // Moldura radial escura nas bordas para focar o olhar no eclipse, caveira e card
            const int rings = 6;
            float maxR = Mathf.Sqrt(w * w + h * h) * 0.56f;
            Vector2 c = new Vector2(w * 0.5f, h * 0.46f);
            for (int i = 0; i < rings; i++)
            {
                float t = i / (float)(rings - 1);
                float r = Mathf.Lerp(maxR * 0.44f, maxR, t);
                p.strokeColor = new Color(0.01f, 0.005f, 0.012f, 0.16f + t * 0.24f);
                p.lineWidth = (maxR * 0.56f / rings) + 18f;
                p.BeginPath();
                p.Arc(c, r, 0f, 360f);
                p.Stroke();
            }

            // Halo sutil carmesim por trás da coroa da caveira
            Vector2 crown = new Vector2(w * 0.5f, h * 0.25f);
            p.fillColor = new Color(0.68f, 0.04f, 0.10f, 0.11f);
            p.BeginPath();
            p.Arc(crown, 230f, 0f, 360f);
            p.Fill();
            p.fillColor = new Color(0.95f, 0.72f, 0.28f, 0.06f);
            p.BeginPath();
            p.Arc(crown, 145f, 0f, 360f);
            p.Fill();
        }

        private void PaintEmbers(MeshGenerationContext mgc)
        {
            if (_embers == null) return;
            float w = _embersFx.contentRect.width;
            float h = _embersFx.contentRect.height;
            if (w <= 2f || h <= 2f) return;

            var p = mgc.painter2D;
            for (int i = 0; i < _embers.Length; i++)
            {
                ref readonly var e = ref _embers[i];
                float sway = Mathf.Sin(_animTime * 1.1f + e.Phase) * e.Drift;
                float px = (e.X + sway) * w;
                float py = e.Y * h;
                float twinkle = 0.45f + 0.55f * Mathf.Sin(_animTime * 2.9f + e.Phase * 1.7f);
                float edgeFade = Mathf.Clamp01(e.Y * 4f) * Mathf.Clamp01((1f - e.Y) * 3.5f);
                float alpha = twinkle * edgeFade;
                Vector2 pos = new Vector2(px, py);

                Color core = e.Tone == 0 ? PorcelainWhite : (e.Tone == 1 ? PaleGold : NeonCrimson);
                Color outer = core; outer.a = alpha * 0.07f;
                Color mid = core; mid.a = alpha * 0.18f;
                core.a = alpha * 0.88f;

                p.fillColor = outer;
                p.BeginPath();
                p.Arc(pos, e.Size * 4.4f, 0f, 360f);
                p.Fill();

                p.fillColor = mid;
                p.BeginPath();
                p.Arc(pos, e.Size * 2.2f, 0f, 360f);
                p.Fill();

                p.fillColor = core;
                p.BeginPath();
                p.Arc(pos, e.Size * 0.9f, 0f, 360f);
                p.Fill();
            }
        }

        private void PaintAstrolabe(MeshGenerationContext mgc)
        {
            float w = _astrolabeFx.contentRect.width;
            float h = _astrolabeFx.contentRect.height;
            if (w <= 2f || h <= 2f) return;

            var p = mgc.painter2D;
            Vector2 c = new Vector2(w * 0.5f, h * 0.47f);
            float pulse = 0.72f + 0.28f * Mathf.Sin(_animTime * 1.9f);

            // Anel externo dourado tracejado com rotação lenta
            float rOuter = 166f;
            float rot1 = _animTime * 9f;
            p.strokeColor = new Color(ImperialGold.r, ImperialGold.g, ImperialGold.b, 0.44f * pulse);
            p.lineWidth = 1.4f;
            p.BeginPath();
            p.Arc(c, rOuter, 0f, 360f);
            p.Stroke();

            p.strokeColor = new Color(PaleGold.r, PaleGold.g, PaleGold.b, 0.65f * pulse);
            p.lineWidth = 1.6f;
            for (int i = 0; i < 12; i++)
            {
                float a = (rot1 + i * 30f) * Mathf.Deg2Rad;
                float rIn = (i % 3 == 0) ? rOuter - 12f : rOuter - 5f;
                p.BeginPath();
                p.MoveTo(c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * rIn);
                p.LineTo(c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (rOuter + 5f));
                p.Stroke();
            }

            // Anel interno neon carmesim girando no sentido oposto
            float rInner = 138f;
            float rot2 = -_animTime * 14f;
            p.strokeColor = new Color(NeonCrimson.r, NeonCrimson.g, NeonCrimson.b, 0.36f * pulse);
            p.lineWidth = 1.3f;
            for (int i = 0; i < 4; i++)
            {
                float start = rot2 + i * 90f + 12f;
                p.BeginPath();
                p.Arc(c, rInner, start, start + 66f);
                p.Stroke();
            }

            // 4 nós losango orbitando o halo dourado
            for (int i = 0; i < 4; i++)
            {
                float a = (rot1 * 1.4f + i * 90f) * Mathf.Deg2Rad;
                Vector2 pt = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * rOuter;
                DrawMiniDiamond(p, pt, 4.5f, i % 2 == 0 ? PorcelainWhite : NeonCrimson, PaleGold);
            }
        }

        private void PaintEyePulse(MeshGenerationContext mgc)
        {
            float w = _eyePulseFx.contentRect.width;
            float h = _eyePulseFx.contentRect.height;
            if (w <= 2f || h <= 2f) return;

            // Coordenadas exatas dos núcleos oculares medidos no PNG death_cosmic_skull_angels_crest.png
            Vector2 eyeL = new Vector2(w * 0.456f, h * 0.477f);
            Vector2 eyeR = new Vector2(w * 0.545f, h * 0.478f);
            float pulse = 0.48f + 0.52f * (0.5f + 0.5f * Mathf.Sin(_animTime * 2.8f));

            var p = mgc.painter2D;
            PaintSingleEyeGlow(p, eyeL, pulse);
            PaintSingleEyeGlow(p, eyeR, pulse);
        }

        private static void PaintSingleEyeGlow(Painter2D p, Vector2 pos, float pulse)
        {
            // Brilho sutil e ameaçador (nada de farol estourado!)
            p.fillColor = new Color(NeonCrimson.r, NeonCrimson.g, NeonCrimson.b, 0.14f * pulse);
            p.BeginPath();
            p.Arc(pos, 18f + pulse * 4f, 0f, 360f);
            p.Fill();

            p.fillColor = new Color(NeonCrimson.r, NeonCrimson.g, NeonCrimson.b, 0.28f * pulse);
            p.BeginPath();
            p.Arc(pos, 7.5f + pulse * 1.8f, 0f, 360f);
            p.Fill();

            p.fillColor = new Color(PorcelainWhite.r, PorcelainWhite.g, PorcelainWhite.b, 0.45f * pulse);
            p.BeginPath();
            p.Arc(pos, 2.6f, 0f, 360f);
            p.Fill();
        }

        private void PaintDivider(MeshGenerationContext mgc)
        {
            float w = _dividerFx.contentRect.width;
            float h = _dividerFx.contentRect.height;
            if (w <= 4f || h <= 2f) return;

            var p = mgc.painter2D;
            float cy = h * 0.5f;
            float cx = w * 0.5f;

            // Trilhos externos carmesim neon
            p.strokeColor = new Color(NeonCrimson.r, NeonCrimson.g, NeonCrimson.b, 0.42f);
            p.lineWidth = 3.0f;
            p.BeginPath();
            p.MoveTo(new Vector2(cx - 210f, cy));
            p.LineTo(new Vector2(cx - 16f, cy));
            p.MoveTo(new Vector2(cx + 16f, cy));
            p.LineTo(new Vector2(cx + 210f, cy));
            p.Stroke();

            // Filetes internos dourados de precisão
            p.strokeColor = new Color(PaleGold.r, PaleGold.g, PaleGold.b, 0.90f);
            p.lineWidth = 1.2f;
            p.BeginPath();
            p.MoveTo(new Vector2(20f, cy));
            p.LineTo(new Vector2(cx - 16f, cy));
            p.MoveTo(new Vector2(cx + 16f, cy));
            p.LineTo(new Vector2(w - 20f, cy));
            p.Stroke();

            // Losango central branco porcelana + contorno ouro + ponto carmesim
            DrawMiniDiamond(p, new Vector2(cx, cy), 6.8f, DeepCrimson, PaleGold);
            DrawMiniDiamond(p, new Vector2(cx, cy), 3.0f, PorcelainWhite, PorcelainWhite);
        }

        private void PaintCardRimPulse(MeshGenerationContext mgc)
        {
            float w = _cardRimFx.contentRect.width;
            float h = _cardRimFx.contentRect.height;
            if (w <= 120f || h <= 120f) return;

            float pulse = 0.40f + 0.60f * (0.5f + 0.5f * Mathf.Sin(_animTime * 2.1f));
            var p = mgc.painter2D;
            // Fios neon horizontais discretos alinhados aos chanfros superior e inferior da moldura 9-slice
            float padX = 86f;
            p.strokeColor = new Color(NeonCrimson.r, NeonCrimson.g, NeonCrimson.b, 0.34f * pulse);
            p.lineWidth = 2.4f;
            p.BeginPath();
            p.MoveTo(new Vector2(padX, 19f));
            p.LineTo(new Vector2(w - padX, 19f));
            p.MoveTo(new Vector2(padX, h - 19f));
            p.LineTo(new Vector2(w - padX, h - 19f));
            p.Stroke();

            p.strokeColor = new Color(PaleGold.r, PaleGold.g, PaleGold.b, 0.48f * pulse);
            p.lineWidth = 1.0f;
            p.BeginPath();
            p.MoveTo(new Vector2(padX + 24f, 19f));
            p.LineTo(new Vector2(w - padX - 24f, 19f));
            p.MoveTo(new Vector2(padX + 24f, h - 19f));
            p.LineTo(new Vector2(w - padX - 24f, h - 19f));
            p.Stroke();
        }

        private static void DrawMiniDiamond(Painter2D p, Vector2 c, float s, Color fill, Color stroke)
        {
            p.fillColor = fill;
            p.strokeColor = stroke;
            p.lineWidth = 1.1f;
            p.BeginPath();
            p.MoveTo(new Vector2(c.x, c.y - s));
            p.LineTo(new Vector2(c.x + s * 0.85f, c.y));
            p.LineTo(new Vector2(c.x, c.y + s));
            p.LineTo(new Vector2(c.x - s * 0.85f, c.y));
            p.ClosePath();
            p.Fill();
            p.Stroke();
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

        /// <summary>Suprime a próxima exibição do modal de morte no solo (uso único, ex.: rewind disparado pelo modal espacial).</summary>
        public static bool SuppressNextRewindNotice;

        private static DeathRewindNoticeDriver _instance;
        private readonly DeathRewindNoticeModal _modal = new DeathRewindNoticeModal();
        private DeathRewindReport _pending;
        private GameLanguage _pendingLang = GameLanguage.BR;

        public bool IsPending => _pending != null;
        public bool IsOpen => _modal.IsOpen;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { _instance = null; CancelGuard = false; CancelConsumedFrame = -1; SuppressNextRewindNotice = false; }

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
            if (SuppressNextRewindNotice)
            {
                SuppressNextRewindNotice = false;
                return;
            }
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
