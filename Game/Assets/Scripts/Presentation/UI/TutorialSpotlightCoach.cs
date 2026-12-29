using System;
using System.Runtime.CompilerServices;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Tema visual AAA unificado dos tutoriais de Planet Discover (nível Honkai Star Rail / Lost Ark / Diablo IV):
    /// carrega em cache as artes 9-slice/RGBA exclusivas de <c>Resources/Textures/UI/Tutorial/</c> e o shader
    /// <c>Resources/Shaders/UI/UI_TutorialSpotlightBlur.shader</c>, fornecendo moldura cósmica Anunnaki,
    /// medalhão de passo, botões primário/secundário esculpidos, ponteiro holográfico e animação suave de entrada.
    /// </summary>
    public static class TutorialAaaTheme
    {
        public const string ModalFramePath = "Textures/UI/Tutorial/frame_tutorial_modal_aaa";
        public const string ObsidianModalFramePath = "Textures/UI/Tutorial/frame_tut_modal_obsidian_9s";
        public const string CleanModalFramePath = "Textures/UI/Tutorial/frame_tut_modal_clean_9s";
        public const string ModalCrestPath = "Textures/UI/Tutorial/crest_tut_modal_wing";
        public const string StepBadgePath = "Textures/UI/Tutorial/badge_tutorial_step_aaa";
        public const string NextButtonPath = "Textures/UI/Tutorial/btn_tutorial_next_aaa";
        public const string ObsidianButtonPlatePath = "Textures/UI/Tutorial/btn_tut_plate_obsidian_9s";
        public const string SkipButtonPath = "Textures/UI/Tutorial/btn_tutorial_skip_aaa";
        public const string ActionSparkIconPath = "Textures/UI/Tutorial/icon_tut_action_spark";
        public const string PointerBeaconPath = "Textures/UI/Tutorial/pointer_tutorial_beacon_aaa";
        public const string SpotlightBlurShaderPath = "Shaders/UI/UI_TutorialSpotlightBlur";

        public static readonly Color ObsidianDeep = new Color(0.020f, 0.020f, 0.020f, 0.94f);
        public static readonly Color ObsidianGlass = new Color(0.028f, 0.028f, 0.028f, 0.88f);
        public static readonly Color GoldBright = new Color(0.98f, 0.86f, 0.48f, 1f);
        public static readonly Color GoldWarm = new Color(0.92f, 0.74f, 0.30f, 1f);
        public static readonly Color AntiqueGold = new Color(0.88f, 0.72f, 0.36f, 1f);
        public static readonly Color CyanGlow = new Color(0.28f, 0.90f, 1.00f, 1f);
        public static readonly Color PrimaryButtonInk = new Color(0.09f, 0.05f, 0.01f, 1f);
        public static readonly Color SecondaryButtonInk = new Color(0.95f, 0.93f, 0.89f, 1f);

        private sealed class ArtHoverState
        {
            public Color Idle;
            public Color Hover;
            public Color Down;
            public bool IsHovered;
            public bool IsPressed;
        }

        private static readonly ConditionalWeakTable<Button, ArtHoverState> HoverStates = new ConditionalWeakTable<Button, ArtHoverState>();
        private static readonly ConditionalWeakTable<VisualElement, IVisualElementScheduledItem> ActiveEntranceAnims = new ConditionalWeakTable<VisualElement, IVisualElementScheduledItem>();

        private static Texture2D _modalFrame;
        private static Texture2D _obsidianModalFrame;
        private static Texture2D _cleanModalFrame;
        private static Texture2D _modalCrest;
        private static Texture2D _stepBadge;
        private static Texture2D _nextButton;
        private static Texture2D _obsidianButtonPlate;
        private static Texture2D _skipButton;
        private static Texture2D _actionSparkIcon;
        private static Texture2D _pointerBeacon;
        private static Shader _blurShader;
        private static bool _loadedShader;

        public static Texture2D LoadModalFrame()
        {
            EnsureTexturesLoaded();
            return _modalFrame;
        }

        public static Texture2D LoadObsidianModalFrame()
        {
            EnsureTexturesLoaded();
            return _obsidianModalFrame;
        }

        public static Texture2D LoadCleanModalFrame()
        {
            EnsureTexturesLoaded();
            return _cleanModalFrame;
        }

        public static Texture2D LoadModalCrest()
        {
            EnsureTexturesLoaded();
            return _modalCrest;
        }

        public static Texture2D LoadStepBadge()
        {
            EnsureTexturesLoaded();
            return _stepBadge;
        }

        public static Texture2D LoadNextButton()
        {
            EnsureTexturesLoaded();
            return _nextButton;
        }

        public static Texture2D LoadObsidianButtonPlate()
        {
            EnsureTexturesLoaded();
            return _obsidianButtonPlate;
        }

        public static Texture2D LoadSkipButton()
        {
            EnsureTexturesLoaded();
            return _skipButton;
        }

        public static Texture2D LoadActionSparkIcon()
        {
            EnsureTexturesLoaded();
            return _actionSparkIcon;
        }

        public static Texture2D LoadPointerBeacon()
        {
            EnsureTexturesLoaded();
            return _pointerBeacon;
        }

        public static Shader LoadSpotlightBlurShader()
        {
            if (!_loadedShader || _blurShader == null)
            {
                _loadedShader = true;
                _blurShader = Resources.Load<Shader>(SpotlightBlurShaderPath)
                              ?? Shader.Find("UI/TutorialSpotlightBlur");
            }
            return _blurShader;
        }

        private static void EnsureTexturesLoaded()
        {
            // Retenta individualmente qualquer textura secundaria que ainda nao tenha carregado.
            if (_obsidianModalFrame == null) _obsidianModalFrame = Resources.Load<Texture2D>(ObsidianModalFramePath);
            if (_cleanModalFrame == null) _cleanModalFrame = Resources.Load<Texture2D>(CleanModalFramePath);
            if (_modalCrest == null) _modalCrest = Resources.Load<Texture2D>(ModalCrestPath);
            if (_modalFrame == null) _modalFrame = Resources.Load<Texture2D>(ModalFramePath);
            if (_stepBadge == null) _stepBadge = Resources.Load<Texture2D>(StepBadgePath);
            if (_nextButton == null) _nextButton = Resources.Load<Texture2D>(NextButtonPath);
            if (_obsidianButtonPlate == null) _obsidianButtonPlate = Resources.Load<Texture2D>(ObsidianButtonPlatePath);
            if (_skipButton == null) _skipButton = Resources.Load<Texture2D>(SkipButtonPath);
            if (_actionSparkIcon == null) _actionSparkIcon = Resources.Load<Texture2D>(ActionSparkIconPath);
            if (_pointerBeacon == null) _pointerBeacon = Resources.Load<Texture2D>(PointerBeaconPath);
        }

        /// <summary>
        /// Aplica a moldura 9-slice obsidiana-dourada <c>frame_tut_modal_obsidian_9s.png</c> em qualquer cartão de tutorial,
        /// com fallback para <c>frame_tut_modal_clean_9s.png</c>, <c>frame_tutorial_modal_aaa.png</c> e CSS obsidiana puro.
        /// </summary>
        public static void ApplyModalFrame(VisualElement card, Color accent, bool compact = false)
        {
            if (card == null) return;
            var obsidianFrame = LoadObsidianModalFrame();
            var cleanFrame = obsidianFrame == null ? LoadCleanModalFrame() : null;
            var legacyFrame = (obsidianFrame == null && cleanFrame == null) ? LoadModalFrame() : null;
            card.AddToClassList("pd-has-art-bg");
            card.AddToClassList(CosmicThemeApplier.SkipClass);
            card.AddToClassList(SolidTextBackdrop.SkipClass);
            // Overflow.Visible evita cortar botoes em hover scale (1.025f) e realces da borda dourada.
            card.style.overflow = Overflow.Visible;

            if (obsidianFrame != null)
            {
                card.style.backgroundImage = new StyleBackground(obsidianFrame);
                card.style.backgroundColor = Color.clear;
                card.style.unityBackgroundImageTintColor = Color.white;
                card.style.backgroundSize = new BackgroundSize(Length.Percent(100), Length.Percent(100));
                // Bordas 9-slice medidas no PNG final: fechos de latao nos cantos terminam em 85px.
                card.style.unitySliceLeft = 90;
                card.style.unitySliceRight = 90;
                card.style.unitySliceTop = 90;
                card.style.unitySliceBottom = 90;
                card.style.unitySliceScale = compact ? 0.36f : 0.42f;
                card.style.borderTopWidth = 0;
                card.style.borderBottomWidth = 0;
                card.style.borderLeftWidth = 0;
                card.style.borderRightWidth = 0;
                card.style.borderTopLeftRadius = 0;
                card.style.borderTopRightRadius = 0;
                card.style.borderBottomLeftRadius = 0;
                card.style.borderBottomRightRadius = 0;
                card.style.paddingLeft = compact ? 24 : 32;
                card.style.paddingRight = compact ? 24 : 32;
                card.style.paddingTop = compact ? 24 : 30;
                card.style.paddingBottom = compact ? 22 : 28;
            }
            else if (cleanFrame != null)
            {
                card.style.backgroundImage = new StyleBackground(cleanFrame);
                card.style.backgroundColor = Color.clear;
                card.style.unityBackgroundImageTintColor = Color.white;
                card.style.backgroundSize = new BackgroundSize(Length.Percent(100), Length.Percent(100));
                card.style.unitySliceLeft = 64;
                card.style.unitySliceRight = 64;
                card.style.unitySliceTop = 64;
                card.style.unitySliceBottom = 64;
                card.style.unitySliceScale = compact ? 0.36f : 0.44f;
                card.style.borderTopWidth = 0;
                card.style.borderBottomWidth = 0;
                card.style.borderLeftWidth = 0;
                card.style.borderRightWidth = 0;
                card.style.borderTopLeftRadius = 0;
                card.style.borderTopRightRadius = 0;
                card.style.borderBottomLeftRadius = 0;
                card.style.borderBottomRightRadius = 0;
                card.style.paddingLeft = compact ? 22 : 30;
                card.style.paddingRight = compact ? 22 : 30;
                card.style.paddingTop = compact ? 22 : 28;
                card.style.paddingBottom = compact ? 20 : 26;
            }
            else if (legacyFrame != null)
            {
                card.style.backgroundImage = new StyleBackground(legacyFrame);
                card.style.backgroundColor = Color.clear;
                card.style.unityBackgroundImageTintColor = Color.white;
                card.style.backgroundSize = new BackgroundSize(Length.Percent(100), Length.Percent(100));
                card.style.unitySliceLeft = 128;
                card.style.unitySliceRight = 128;
                card.style.unitySliceTop = 148;
                card.style.unitySliceBottom = 84;
                card.style.unitySliceScale = compact ? 0.40f : 0.50f;
                card.style.borderTopWidth = 0;
                card.style.borderBottomWidth = 0;
                card.style.borderLeftWidth = 0;
                card.style.borderRightWidth = 0;
                card.style.borderTopLeftRadius = 0;
                card.style.borderTopRightRadius = 0;
                card.style.borderBottomLeftRadius = 0;
                card.style.borderBottomRightRadius = 0;
                card.style.paddingLeft = compact ? 28 : 36;
                card.style.paddingRight = compact ? 28 : 36;
                card.style.paddingTop = compact ? 60 : 76;
                card.style.paddingBottom = compact ? 26 : 32;
            }
            else
            {
                Color warmGoldBorder = new Color(0.84f, 0.68f, 0.34f, 0.92f);
                card.style.backgroundColor = new Color(0.024f, 0.024f, 0.024f, 0.96f);
                card.style.borderTopWidth = 2.2f;
                card.style.borderBottomWidth = 2f;
                card.style.borderLeftWidth = 1.6f;
                card.style.borderRightWidth = 1.6f;
                card.style.borderTopColor = warmGoldBorder;
                card.style.borderBottomColor = GoldWarm;
                card.style.borderLeftColor = warmGoldBorder;
                card.style.borderRightColor = warmGoldBorder;
                card.style.borderTopLeftRadius = 14;
                card.style.borderTopRightRadius = 14;
                card.style.borderBottomLeftRadius = 14;
                card.style.borderBottomRightRadius = 14;
                card.style.paddingLeft = compact ? 22 : 28;
                card.style.paddingRight = compact ? 22 : 28;
                card.style.paddingTop = compact ? 18 : 22;
                card.style.paddingBottom = compact ? 16 : 20;
            }
        }

        /// <summary>Cria o emblema geométrico dourado <c>badge_tutorial_step_aaa.png</c> para cabeçalhos de passo.</summary>
        public static VisualElement CreateStepBadge(float size = 34f, string name = "pd_tutorial_step_badge")
        {
            var host = new VisualElement { name = name, pickingMode = PickingMode.Ignore };
            host.style.width = size;
            host.style.height = size;
            host.style.minWidth = size;
            host.style.minHeight = size;
            host.style.flexShrink = 0;
            host.style.marginRight = 8;
            host.style.alignItems = Align.Center;
            host.style.justifyContent = Justify.Center;

            var tex = LoadStepBadge();
            if (tex != null)
            {
                var img = new Image { image = tex, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                img.style.width = Length.Percent(100);
                img.style.height = Length.Percent(100);
                host.Add(img);
            }
            else
            {
                host.style.backgroundColor = new Color(0f, 0f, 0f, 0.95f);
                host.style.borderTopWidth = host.style.borderBottomWidth = host.style.borderLeftWidth = host.style.borderRightWidth = 1.5f;
                host.style.borderTopColor = host.style.borderBottomColor = host.style.borderLeftColor = host.style.borderRightColor = GoldWarm;
                host.style.borderTopLeftRadius = host.style.borderTopRightRadius =
                    host.style.borderBottomLeftRadius = host.style.borderBottomRightRadius = size * 0.5f;
            }
            return host;
        }

        /// <summary>Aplica a arte AAA dourada <c>btn_tutorial_next_aaa.png</c> no botão primário (Próximo / Concluir).</summary>
        public static void ApplyPrimaryButton(Button btn, float height = 42f, float minWidth = 152f)
        {
            if (btn == null) return;
            var tex = LoadNextButton();
            btn.AddToClassList("pd-has-art-bg");
            btn.style.height = height;
            btn.style.minHeight = height;
            btn.style.minWidth = minWidth;
            btn.style.paddingLeft = 30;
            btn.style.paddingRight = 30;
            btn.style.paddingTop = 0;
            btn.style.paddingBottom = 0;
            btn.style.unityFontStyleAndWeight = FontStyle.Bold;
            btn.style.unityTextAlign = TextAnchor.MiddleCenter;
            btn.style.whiteSpace = WhiteSpace.NoWrap;

            if (tex != null)
            {
                btn.style.backgroundImage = new StyleBackground(tex);
                btn.style.backgroundColor = Color.clear;
                btn.style.backgroundSize = new BackgroundSize(Length.Percent(100), Length.Percent(100));
                btn.style.unitySliceLeft = 88;
                btn.style.unitySliceRight = 88;
                btn.style.unitySliceTop = 28;
                btn.style.unitySliceBottom = 28;
                btn.style.unitySliceScale = 0.30f;
                btn.style.borderTopWidth = btn.style.borderBottomWidth = btn.style.borderLeftWidth = btn.style.borderRightWidth = 0;
                btn.style.borderTopLeftRadius = btn.style.borderTopRightRadius = btn.style.borderBottomLeftRadius = btn.style.borderBottomRightRadius = 0;
                btn.style.color = PrimaryButtonInk;
                btn.style.unityBackgroundImageTintColor = Color.white;
                AttachArtHoverFx(btn, Color.white, new Color(1.08f, 1.05f, 0.96f, 1f), new Color(0.92f, 0.87f, 0.78f, 1f));
            }
            else
            {
                btn.style.backgroundColor = new Color(0.92f, 0.72f, 0.24f, 0.98f);
                btn.style.color = PrimaryButtonInk;
                btn.style.borderTopWidth = btn.style.borderBottomWidth = btn.style.borderLeftWidth = btn.style.borderRightWidth = 1.5f;
                btn.style.borderTopColor = btn.style.borderBottomColor = btn.style.borderLeftColor = btn.style.borderRightColor = GoldBright;
                btn.style.borderTopLeftRadius = btn.style.borderTopRightRadius = btn.style.borderBottomLeftRadius = btn.style.borderBottomRightRadius = 8;
            }
        }

        /// <summary>
        /// Aplica a placa 9-slice obsidiana-dourada <c>btn_tut_plate_obsidian_9s.png</c> em botões secundários (Pular / Voltar),
        /// com fallback para <c>btn_tutorial_skip_aaa.png</c> e depois CSS obsidiana neutro com aro dourado.
        /// </summary>
        public static void ApplySecondaryButton(Button btn, float height = 42f, float minWidth = 128f, bool cyanTint = false)
        {
            if (btn == null) return;
            var obsidianPlate = LoadObsidianButtonPlate();
            var skipTex = obsidianPlate == null ? LoadSkipButton() : null;
            btn.AddToClassList("pd-has-art-bg");
            btn.style.height = height;
            btn.style.minHeight = height;
            btn.style.minWidth = minWidth;
            btn.style.paddingLeft = 30;
            btn.style.paddingRight = 30;
            btn.style.paddingTop = 0;
            btn.style.paddingBottom = 0;
            btn.style.unityFontStyleAndWeight = FontStyle.Bold;
            btn.style.unityTextAlign = TextAnchor.MiddleCenter;
            btn.style.whiteSpace = WhiteSpace.NoWrap;

            if (obsidianPlate != null)
            {
                btn.style.backgroundImage = new StyleBackground(obsidianPlate);
                btn.style.backgroundColor = Color.clear;
                btn.style.backgroundSize = new BackgroundSize(Length.Percent(100), Length.Percent(100));
                // Bordas 9-slice medidas no PNG final: ponteira losango e chanfro interno terminam em 46px X / 16px Y.
                btn.style.unitySliceLeft = 50;
                btn.style.unitySliceRight = 50;
                btn.style.unitySliceTop = 20;
                btn.style.unitySliceBottom = 20;
                btn.style.unitySliceScale = 0.35f;
                btn.style.borderTopWidth = btn.style.borderBottomWidth = btn.style.borderLeftWidth = btn.style.borderRightWidth = 0;
                btn.style.borderTopLeftRadius = btn.style.borderTopRightRadius = btn.style.borderBottomLeftRadius = btn.style.borderBottomRightRadius = 0;
                btn.style.color = cyanTint ? GoldBright : SecondaryButtonInk;
                Color baseTint = cyanTint ? new Color(1.04f, 0.98f, 0.86f, 1f) : Color.white;
                Color hoverTint = new Color(1.12f, 1.05f, 0.90f, 1f);
                Color downTint = new Color(0.88f, 0.83f, 0.75f, 1f);
                btn.style.unityBackgroundImageTintColor = baseTint;
                AttachArtHoverFx(btn, baseTint, hoverTint, downTint);
            }
            else if (skipTex != null)
            {
                btn.style.backgroundImage = new StyleBackground(skipTex);
                btn.style.backgroundColor = Color.clear;
                btn.style.backgroundSize = new BackgroundSize(Length.Percent(100), Length.Percent(100));
                btn.style.unitySliceLeft = 88;
                btn.style.unitySliceRight = 88;
                btn.style.unitySliceTop = 28;
                btn.style.unitySliceBottom = 28;
                btn.style.unitySliceScale = 0.30f;
                btn.style.borderTopWidth = btn.style.borderBottomWidth = btn.style.borderLeftWidth = btn.style.borderRightWidth = 0;
                btn.style.borderTopLeftRadius = btn.style.borderTopRightRadius = btn.style.borderBottomLeftRadius = btn.style.borderBottomRightRadius = 0;
                btn.style.color = cyanTint ? GoldBright : SecondaryButtonInk;
                Color baseTint = cyanTint ? new Color(1.04f, 0.98f, 0.86f, 1f) : Color.white;
                Color hoverTint = new Color(1.12f, 1.05f, 0.90f, 1f);
                Color downTint = new Color(0.88f, 0.83f, 0.75f, 1f);
                btn.style.unityBackgroundImageTintColor = baseTint;
                AttachArtHoverFx(btn, baseTint, hoverTint, downTint);
            }
            else
            {
                btn.style.backgroundColor = new Color(0.06f, 0.06f, 0.06f, 0.95f);
                btn.style.color = cyanTint ? GoldBright : SecondaryButtonInk;
                btn.style.borderTopWidth = btn.style.borderBottomWidth = btn.style.borderLeftWidth = btn.style.borderRightWidth = 1.2f;
                Color edge = cyanTint ? new Color(0.92f, 0.76f, 0.38f, 0.88f) : new Color(0.84f, 0.68f, 0.34f, 0.72f);
                btn.style.borderTopColor = btn.style.borderBottomColor = btn.style.borderLeftColor = btn.style.borderRightColor = edge;
                btn.style.borderTopLeftRadius = btn.style.borderTopRightRadius = btn.style.borderBottomLeftRadius = btn.style.borderBottomRightRadius = 8;
            }
        }

        /// <summary>Anima entrada suave (scale + fade) do cartão AAA sem bloquear EditMode, cancelando animação anterior.</summary>
        public static void PlayCardEntranceAnimation(VisualElement card)
        {
            if (card == null) return;
            if (ActiveEntranceAnims.TryGetValue(card, out var prevAnim))
            {
                prevAnim?.Pause();
                ActiveEntranceAnims.Remove(card);
            }

            if (!Application.isPlaying || card.panel == null)
            {
                card.style.opacity = 1f;
                card.style.scale = new Scale(Vector3.one);
                return;
            }

            float startTime = Time.realtimeSinceStartup;
            const float duration = 0.22f;
            card.style.opacity = 0.08f;
            card.style.scale = new Scale(new Vector3(0.94f, 0.94f, 1f));

            IVisualElementScheduledItem anim = null;
            anim = card.schedule.Execute(() =>
            {
                if (card.panel == null)
                {
                    anim?.Pause();
                    ActiveEntranceAnims.Remove(card);
                    return;
                }
                float t = Mathf.Clamp01((Time.realtimeSinceStartup - startTime) / duration);
                float ease = 1f - (1f - t) * (1f - t) * (1f - t);
                float sc = Mathf.Lerp(0.94f, 1f, ease);
                card.style.opacity = Mathf.Lerp(0.08f, 1f, ease);
                card.style.scale = new Scale(new Vector3(sc, sc, 1f));
                if (t >= 1f)
                {
                    anim?.Pause();
                    ActiveEntranceAnims.Remove(card);
                }
            }).Every(16);
            ActiveEntranceAnims.Add(card, anim);
        }

        private static void AttachArtHoverFx(Button btn, Color idle, Color hover, Color down)
        {
            if (HoverStates.TryGetValue(btn, out var existing))
            {
                existing.Idle = idle;
                existing.Hover = hover;
                existing.Down = down;
                if (!existing.IsPressed)
                {
                    btn.style.unityBackgroundImageTintColor = existing.IsHovered ? hover : idle;
                    btn.style.scale = existing.IsHovered ? new Scale(new Vector3(1.025f, 1.025f, 1f)) : new Scale(Vector3.one);
                }
                return;
            }

            var state = new ArtHoverState { Idle = idle, Hover = hover, Down = down };
            HoverStates.Add(btn, state);
            btn.AddToClassList("pd-tut-art-hover-wired");
            btn.RegisterCallback<MouseEnterEvent>(_ =>
            {
                state.IsHovered = true;
                if (state.IsPressed) return;
                btn.style.unityBackgroundImageTintColor = state.Hover;
                btn.style.scale = new Scale(new Vector3(1.025f, 1.025f, 1f));
            });
            btn.RegisterCallback<MouseLeaveEvent>(_ =>
            {
                state.IsHovered = false;
                state.IsPressed = false;
                btn.style.unityBackgroundImageTintColor = state.Idle;
                btn.style.scale = new Scale(Vector3.one);
            });
            btn.RegisterCallback<PointerDownEvent>(_ =>
            {
                state.IsPressed = true;
                btn.style.unityBackgroundImageTintColor = state.Down;
                btn.style.scale = new Scale(new Vector3(0.975f, 0.975f, 1f));
            });
            btn.RegisterCallback<PointerUpEvent>(_ =>
            {
                state.IsPressed = false;
                btn.style.unityBackgroundImageTintColor = state.IsHovered ? state.Hover : state.Idle;
                btn.style.scale = state.IsHovered ? new Scale(new Vector3(1.025f, 1.025f, 1f)) : new Scale(Vector3.one);
            });
            btn.RegisterCallback<PointerCancelEvent>(_ =>
            {
                state.IsPressed = false;
                state.IsHovered = false;
                btn.style.unityBackgroundImageTintColor = state.Idle;
                btn.style.scale = new Scale(Vector3.one);
            });
            btn.RegisterCallback<PointerCaptureOutEvent>(_ =>
            {
                if (!state.IsPressed) return;
                state.IsPressed = false;
                btn.style.unityBackgroundImageTintColor = state.IsHovered ? state.Hover : state.Idle;
                btn.style.scale = Vector3.one;
            });
            btn.RegisterCallback<DetachFromPanelEvent>(_ =>
            {
                state.IsPressed = false;
                state.IsHovered = false;
                btn.style.unityBackgroundImageTintColor = state.Idle;
                btn.style.scale = new Scale(Vector3.one);
            });
        }
    }

    /// <summary>Resultado geométrico determinístico do posicionamento do ponteiro holográfico fora do alvo e fora do modal.</summary>
    public struct TutorialPointerPlacement
    {
        public Rect Bounds;
        public Vector2 TipPoint;
        public float AngleDegrees;
        public Vector2 PullbackDirection;
        /// <summary>0 = Esquerda do alvo, 1 = Direita do alvo, 2 = Acima do alvo, 3 = Abaixo do alvo.</summary>
        public int Edge;
        /// <summary>Falso se nenhuma borda dentro da viewport consegue evitar o cartão de texto.</summary>
        public bool IsValid;
    }

    /// <summary>
    /// Coach visual AAA para tutoriais interativos (nível Honkai Star Rail / Lost Ark / Diablo IV):
    /// - Efeito real de **Backdrop Blur (Kawase/Gaussian multi-pass GPU via <c>UI_TutorialSpotlightBlur.shader</c>)**
    ///   + vinheta cinematográfica ao redor do elemento focado, deixando o alvo **100% nítido e destacado** enquanto
    ///   todo o resto da tela fica desfocado e escurecido (com fallback gracioso em EditMode / sem câmera).
    /// - No modo interativo (<see cref="BlockOutside"/> = true), cliques fora do alvo são bloqueados e pulsam o foco,
    ///   enquanto o buraco do spotlight fica 100% clicável para o jogador PRATICAR direto no botão real.
    /// - Ponteiro holográfico AAA (<c>pointer_tutorial_beacon_aaa.png</c>) sempre posicionado na **borda externa** do
    ///   alvo apontando PARA ele, com garantia geométrica de **JAMAIS sobrepor o cartão de texto ou sair da viewport**.
    /// - Posicionamento inteligente automático do cartão de explicação no quadrante oposto ao alvo focado.
    /// </summary>
    public sealed class TutorialSpotlightCoach : VisualElement
    {
        public const string ElementName = "pd_tutorial_spotlight_coach";
        public const string BlurBackdropName = "pd_tutorial_spotlight_blur_backdrop";
        public const string PointerName = "pd_tutorial_pointer_hand";
        public const string RingName = "pd_tutorial_focus_ring";

        public const float MaxBackdropAlpha = 0.86f;
        public const int MinBlurRtDimension = 64;
        public const int MaxCaptureRtLongEdge = 512;
        public const int MaxBlurRtLongEdge = 256;
        public const int MaxCompositeRtLongEdge = 1024;

        private const float DefaultPointerSize = 54f;
        private const float PointerEdgeGap = 7f;
        private const float PointerMaxTravel = 8f;
        private const float PointerViewportMargin = 8f;
        private const float CameraCaptureIntervalSec = 0.10f;
        private const float CaptureArmTimeoutSec = 0.50f;

        private static readonly Vector3[] SharedWorldCorners = new Vector3[4];

        private static readonly int PropBlurRadius = Shader.PropertyToID("_BlurRadius");
        private static readonly int PropFocusRect = Shader.PropertyToID("_FocusRect");
        private static readonly int PropFeather = Shader.PropertyToID("_Feather");
        private static readonly int PropCornerRadius = Shader.PropertyToID("_CornerRadius");
        private static readonly int PropDimColor = Shader.PropertyToID("_DimColor");
        private static readonly int PropVignetteStrength = Shader.PropertyToID("_VignetteStrength");
        private static readonly int PropRingColor = Shader.PropertyToID("_RingColor");
        private static readonly int PropRingSecondaryColor = Shader.PropertyToID("_RingSecondaryColor");
        private static readonly int PropRingWidth = Shader.PropertyToID("_RingWidth");
        private static readonly int PropAnimTime = Shader.PropertyToID("_AnimTime");
        private static readonly int PropNudgeFlash = Shader.PropertyToID("_NudgeFlash");
        private static readonly int PropSuccessFlash = Shader.PropertyToID("_SuccessFlash");
        private static readonly int PropHasSourceTex = Shader.PropertyToID("_HasSourceTex");
        private static readonly int PropHasFocusHole = Shader.PropertyToID("_HasFocusHole");
        private static readonly int PropAspect = Shader.PropertyToID("_Aspect");
        private static readonly int PropMaxOutsideAlpha = Shader.PropertyToID("_MaxOutsideAlpha");
        private static readonly int PropFlipFocusY = Shader.PropertyToID("_FlipFocusY");

        private readonly Image _blurBackdropImage;
        private readonly VisualElement _scrimTop;
        private readonly VisualElement _scrimBottom;
        private readonly VisualElement _scrimLeft;
        private readonly VisualElement _scrimRight;
        private readonly VisualElement _fxCanvas;
        private readonly VisualElement _pointerHost;
        private readonly Image _pointerImg;
        private readonly VisualElement _pointerVectorFallback;

        private bool _blockOutside = true;
        private float _dimAlpha = 0.68f;
        private float _padding = 8f;
        private Color _accent = CosmicTheme.Gold;
        private Color _accentSecondary = new Color(0.88f, 0.72f, 0.36f, 1f);

        private VisualElement _targetElement;
        private Rect _explicitTargetRect;
        private bool _hasExplicitRect;
        private bool _hasSpotlight;
        private bool _backdropBlurOnly;

        private Rect _currentRect;
        private Rect _desiredRect;
        private bool _rectInitialized;

        private VisualElement _calloutCard;
        private bool _autoPlaceCallout;
        private float _calloutPreferredWidth = 396f;
        private StyleLength _calloutOriginalMaxHeight = new StyleLength(StyleKeyword.Null);
        private bool _calloutHeightConstrained;
        private float _calloutLastAppliedMaxHeight = -1f;
        private Rect _calloutConstraintHole;
        private Vector2 _calloutConstraintViewport;
        private float _calloutConstraintPreferredWidth;
        private Rect _avoidCardRect;
        private bool _hasAvoidCardRect;
        private Rect _currentPointerRect;
        private TutorialPointerPlacement _lastPointerPlacement;

        private float _nudgeTime = -10f;
        private float _successTime = -10f;
        private float _lastTickTime;
        private IVisualElementScheduledItem _tick;

        private Texture2D _beaconTex;
        private bool _triedLoadBeacon;

        // Recursos GPU do efeito real de Backdrop Blur + Spotlight Cutout
        private Material _blurMat;
        private RenderTexture _captureRt;
        private RenderTexture _blurPingRt;
        private RenderTexture _blurPongRt;
        private RenderTexture _compositeRt;
        private GameObject _captureCamGo;
        private Camera _captureCam;
        private UniversalAdditionalCameraData _captureCamUrpData;
        private float _lastCameraCaptureTime = -10f;
        private bool _hasCapturedBackdrop;
        private bool _gpuBlurActive;
        private bool _urpCaptureHooked;
        private bool _captureArmed;
        private float _captureArmedTime = -10f;
        private bool _capturePendingBlur;
        private bool _isProcessingEndCamera;

        /// <summary>True = cliques fora do spotlight são bloqueados (tutorial de modal prático); False = mundo livre.</summary>
        public bool BlockOutside
        {
            get => _blockOutside;
            set
            {
                _blockOutside = value;
                ApplyCurtainPicking();
            }
        }

        /// <summary>Opacidade do escurecimento/desfoque periférico ao redor do objetivo (0..0.92).</summary>
        public float DimAlpha
        {
            get => _dimAlpha;
            set
            {
                _dimAlpha = Mathf.Clamp(value, 0f, 0.92f);
                ApplyCurtainColors();
                _fxCanvas?.MarkDirtyRepaint();
            }
        }

        public Color Accent
        {
            get => _accent;
            set
            {
                _accent = value;
                _fxCanvas?.MarkDirtyRepaint();
            }
        }

        public bool HasActiveSpotlight => _hasSpotlight;
        public bool IsBackdropBlurOnly => _backdropBlurOnly;
        public bool IsGpuBlurActive => _gpuBlurActive;
        public bool IsCaptureArmed => _captureArmed;
        public bool HasCapturedBackdrop => _hasCapturedBackdrop;
        public Rect CurrentSpotlightRect => _currentRect;
        public Rect CurrentPointerRect => _currentPointerRect;
        public VisualElement PointerElement => _pointerHost;
        public Image BlurBackdropElement => _blurBackdropImage;

        public TutorialSpotlightCoach(bool blockOutside = true, float dimAlpha = 0.68f)
        {
            name = ElementName;
            _blockOutside = blockOutside;
            _dimAlpha = Mathf.Clamp(dimAlpha, 0f, 0.92f);

            pickingMode = PickingMode.Ignore;
            style.position = Position.Absolute;
            style.left = 0;
            style.top = 0;
            style.right = 0;
            style.bottom = 0;
            style.overflow = Overflow.Visible;

            // Camada 0: Backdrop Blur GPU real + recorte spotlight transparente (100% nítido sobre o alvo)
            _blurBackdropImage = new Image
            {
                name = BlurBackdropName,
                scaleMode = ScaleMode.StretchToFill,
                pickingMode = PickingMode.Ignore
            };
            _blurBackdropImage.style.position = Position.Absolute;
            _blurBackdropImage.style.left = 0;
            _blurBackdropImage.style.top = 0;
            _blurBackdropImage.style.right = 0;
            _blurBackdropImage.style.bottom = 0;
            _blurBackdropImage.style.display = DisplayStyle.None;
            Add(_blurBackdropImage);

            // Camada 1: 4 cortinas de picking ao redor do furo (bloqueiam fora quando BlockOutside=true; fallback visual sem GPU)
            _scrimTop = CreateCurtain("SpotlightScrimTop");
            _scrimBottom = CreateCurtain("SpotlightScrimBottom");
            _scrimLeft = CreateCurtain("SpotlightScrimLeft");
            _scrimRight = CreateCurtain("SpotlightScrimRight");
            Add(_scrimTop);
            Add(_scrimBottom);
            Add(_scrimLeft);
            Add(_scrimRight);

            // Camada 2: Ornamentos vetoriais AAA (cantoneiras animadas, ondas de foco e linha-guia até o cartão)
            _fxCanvas = new VisualElement
            {
                name = RingName,
                pickingMode = PickingMode.Ignore
            };
            _fxCanvas.style.position = Position.Absolute;
            _fxCanvas.style.left = 0;
            _fxCanvas.style.top = 0;
            _fxCanvas.style.right = 0;
            _fxCanvas.style.bottom = 0;
            _fxCanvas.style.overflow = Overflow.Visible;
            _fxCanvas.generateVisualContent += PaintSpotlightFx;
            Add(_fxCanvas);

            // Camada 3: Ponteiro holográfico AAA (posicionado na borda externa do alvo, nunca sobre o cartão de texto)
            _pointerHost = new VisualElement
            {
                name = PointerName,
                pickingMode = PickingMode.Ignore
            };
            _pointerHost.style.position = Position.Absolute;
            _pointerHost.style.width = DefaultPointerSize;
            _pointerHost.style.height = DefaultPointerSize;
            _pointerHost.style.overflow = Overflow.Visible;
            _pointerHost.style.display = DisplayStyle.None;

            _pointerImg = new Image
            {
                scaleMode = ScaleMode.ScaleToFit,
                pickingMode = PickingMode.Ignore
            };
            _pointerImg.style.width = Length.Percent(100);
            _pointerImg.style.height = Length.Percent(100);
            _pointerHost.Add(_pointerImg);

            _pointerVectorFallback = new VisualElement { pickingMode = PickingMode.Ignore };
            _pointerVectorFallback.style.position = Position.Absolute;
            _pointerVectorFallback.style.left = 0;
            _pointerVectorFallback.style.top = 0;
            _pointerVectorFallback.style.right = 0;
            _pointerVectorFallback.style.bottom = 0;
            _pointerVectorFallback.generateVisualContent += PaintVectorBeaconArrow;
            _pointerHost.Add(_pointerVectorFallback);

            Add(_pointerHost);

            ApplyCurtainPicking();
            ApplyCurtainColors();
            EnsurePointerArt();

            RegisterCallback<AttachToPanelEvent>(_ =>
            {
                _fxCanvas.generateVisualContent -= PaintSpotlightFx;
                _fxCanvas.generateVisualContent += PaintSpotlightFx;
                _pointerVectorFallback.generateVisualContent -= PaintVectorBeaconArrow;
                _pointerVectorFallback.generateVisualContent += PaintVectorBeaconArrow;
                if (_calloutCard != null && _autoPlaceCallout)
                {
                    _calloutCard.UnregisterCallback<GeometryChangedEvent>(OnCalloutCardGeometryChanged);
                    _calloutCard.RegisterCallback<GeometryChangedEvent>(OnCalloutCardGeometryChanged);
                }
                if (_hasSpotlight || _backdropBlurOnly)
                    StartAnimation();
            });
            RegisterCallback<DetachFromPanelEvent>(_ =>
            {
                StopAnimation();
                if (_calloutCard != null)
                    _calloutCard.UnregisterCallback<GeometryChangedEvent>(OnCalloutCardGeometryChanged);
                _fxCanvas.generateVisualContent -= PaintSpotlightFx;
                _pointerVectorFallback.generateVisualContent -= PaintVectorBeaconArrow;
                DisposeBlurResources();
            });
            RegisterCallback<GeometryChangedEvent>(_ => SyncImmediate());
        }

        /// <summary>Anexa um cartão flutuante para ser posicionado automaticamente no quadrante oposto ao spotlight.</summary>
        public void BindCalloutCard(VisualElement card, float preferredWidth = 396f)
        {
            if (_calloutCard != null)
            {
                _calloutCard.UnregisterCallback<GeometryChangedEvent>(OnCalloutCardGeometryChanged);
                if (_calloutCard != card || _calloutHeightConstrained)
                    _calloutCard.style.maxHeight = _calloutOriginalMaxHeight;
            }
            _calloutCard = card;
            _calloutPreferredWidth = Mathf.Max(280f, preferredWidth);
            _calloutOriginalMaxHeight = card != null ? card.style.maxHeight : new StyleLength(StyleKeyword.Null);
            ResetCalloutConstraintState();
            _autoPlaceCallout = card != null;
            if (_calloutCard != null)
                _calloutCard.RegisterCallback<GeometryChangedEvent>(OnCalloutCardGeometryChanged);
        }

        private void OnCalloutCardGeometryChanged(GeometryChangedEvent evt)
        {
            if (!_autoPlaceCallout || !_hasSpotlight || !_rectInitialized) return;
            if (Mathf.Abs(evt.newRect.height - evt.oldRect.height) < 1f && Mathf.Abs(evt.newRect.width - evt.oldRect.width) < 1f)
                return;
            // Ignora reducoes de altura induzidas pelo proprio clamp enquanto o alvo e a viewport forem os mesmos.
            if (_calloutHeightConstrained
                && IsSameCalloutConstraintContext(_currentRect, layout.width, layout.height, _calloutPreferredWidth)
                && evt.newRect.height <= _calloutLastAppliedMaxHeight + 1f)
            {
                return;
            }
            SyncImmediate();
        }

        /// <summary>Informa explicitamente o retângulo do cartão de texto (coordenadas locais top-down) para blindagem anti-sobreposição do ponteiro.</summary>
        public void SetAvoidCardRect(Rect localCardRect)
        {
            _avoidCardRect = localCardRect;
            _hasAvoidCardRect = localCardRect.width > 4f && localCardRect.height > 4f;
        }

        /// <summary>Remove o retângulo de proteção do cartão.</summary>
        public void ClearAvoidCardRect()
        {
            _hasAvoidCardRect = false;
            _avoidCardRect = default;
        }

        /// <summary>Ativa ou desativa o desfoque de fundo em tela cheia (sem recorte), ideal para modais centralizados.</summary>
        public void SetBackdropBlurOnly(bool enabled)
        {
            _backdropBlurOnly = enabled;
            if (enabled)
            {
                _hasSpotlight = false;
                _targetElement = null;
                _hasExplicitRect = false;
                _rectInitialized = false;
                _lastPointerPlacement = default;
                _currentPointerRect = default;
                ClearAvoidCardRect();
                if (_pointerHost != null) _pointerHost.style.display = DisplayStyle.None;
                StartAnimation();
                SyncTargetRect(immediate: true);
            }
            else if (!_hasSpotlight)
            {
                HideBackdropAndCurtains();
                StopAnimation();
            }
        }

        /// <summary>Aponta o spotlight, blur periférico e ponteiro holográfico para um VisualElement real da tela.</summary>
        public void FocusElement(VisualElement target, float padding = 8f, Color? accent = null)
        {
            bool targetChanged = _targetElement != target || _hasExplicitRect || _backdropBlurOnly;
            _backdropBlurOnly = false;
            _targetElement = target;
            _hasExplicitRect = false;
            _padding = Mathf.Max(0f, padding);
            if (accent.HasValue) _accent = accent.Value;
            _hasSpotlight = target != null;
            if (!_hasSpotlight)
            {
                _rectInitialized = false;
                _lastPointerPlacement = default;
                _currentPointerRect = default;
                HideBackdropAndCurtains();
                if (_pointerHost != null) _pointerHost.style.display = DisplayStyle.None;
                StopAnimation();
                _fxCanvas?.MarkDirtyRepaint();
                return;
            }
            EnsurePointerArt();
            StartAnimation();
            SyncTargetRect(immediate: !_rectInitialized || targetChanged);
        }

        /// <summary>Aponta o spotlight, blur periférico e ponteiro holográfico para um retângulo lógico (coordenadas top-down).</summary>
        public void FocusRect(Rect localRect, float padding = 6f, Color? accent = null)
        {
            bool isValidRect = localRect.width > 4f && localRect.height > 4f;
            bool stepChanged = !_hasExplicitRect
                               || _targetElement != null
                               || _backdropBlurOnly
                               || Mathf.Abs(_explicitTargetRect.center.x - localRect.center.x) > 48f
                               || Mathf.Abs(_explicitTargetRect.center.y - localRect.center.y) > 48f
                               || Mathf.Abs(_explicitTargetRect.width - localRect.width) > 48f
                               || Mathf.Abs(_explicitTargetRect.height - localRect.height) > 48f;
            _backdropBlurOnly = false;
            _targetElement = null;
            _explicitTargetRect = localRect;
            _hasExplicitRect = isValidRect;
            _padding = Mathf.Max(0f, padding);
            if (accent.HasValue) _accent = accent.Value;
            _hasSpotlight = _hasExplicitRect;
            if (!_hasSpotlight)
            {
                _rectInitialized = false;
                _lastPointerPlacement = default;
                _currentPointerRect = default;
                HideBackdropAndCurtains();
                if (_pointerHost != null) _pointerHost.style.display = DisplayStyle.None;
                StopAnimation();
                _fxCanvas?.MarkDirtyRepaint();
                return;
            }
            EnsurePointerArt();
            StartAnimation();
            SyncTargetRect(immediate: !_rectInitialized || stepChanged);
        }

        /// <summary>Remove o spotlight e o blur de fundo (esconde cortinas, anel, blur e ponteiro).</summary>
        public void ClearFocus()
        {
            _targetElement = null;
            _hasExplicitRect = false;
            _hasSpotlight = false;
            _backdropBlurOnly = false;
            _rectInitialized = false;
            _currentPointerRect = default;
            _lastPointerPlacement = default;
            if (_calloutCard != null)
                _calloutCard.style.maxHeight = _calloutOriginalMaxHeight;
            ResetCalloutConstraintState();
            HideBackdropAndCurtains();
            StopAnimation();
            if (_pointerHost != null) _pointerHost.style.display = DisplayStyle.None;
            _fxCanvas?.MarkDirtyRepaint();
        }

        /// <summary>Dispara um pulso verde-dourado de conclusão quando o jogador executa a ação prática.</summary>
        public void FlashSuccess()
        {
            _successTime = Time.realtimeSinceStartup;
            _fxCanvas?.MarkDirtyRepaint();
        }

        /// <summary>Dispara um pulso de atenção quando o jogador clica fora da área destacada.</summary>
        public void TriggerOutsideNudge()
        {
            _nudgeTime = Time.realtimeSinceStartup;
            _fxCanvas?.MarkDirtyRepaint();
        }

        /// <summary>Recalcula imediatamente posição do blur, cortinas, ponteiro holográfico e cartão acoplado.</summary>
        public void SyncImmediate()
        {
            SyncTargetRect(immediate: true);
        }

        /// <summary>
        /// Calcula a opacidade translúcida periférica (espelho exato de <c>UI_TutorialSpotlightBlur.shader</c>):
        /// garante que o backdrop blur/dim NUNCA atinja 1.0 (opaco), preservando leitura dos painéis HUD/UI
        /// fora do recorte tanto com textura 3D capturada (_HasSourceTex=1) quanto em fallback (_HasSourceTex=0).
        /// </summary>
        public static float ComputeOutsideBackdropAlpha(
            float dimAlpha,
            float vignette01,
            bool hasSourceTex,
            float outsideMask01 = 1f,
            float maxOutsideAlpha = MaxBackdropAlpha)
        {
            float maxAllowed = Mathf.Clamp(maxOutsideAlpha, 0.10f, 0.92f);
            float safeDim = Mathf.Clamp(dimAlpha, 0f, maxAllowed);
            float dimPresence = Mathf.Clamp01(safeDim * 2.5f);
            float vignetteBoost = Mathf.Clamp01(vignette01) * 0.12f * dimPresence;
            float blurFrostBoost = (hasSourceTex ? 0.04f : 0f) * dimPresence;
            float baseAlpha = Mathf.Min(maxAllowed, safeDim + vignetteBoost + blurFrostBoost);
            return baseAlpha * Mathf.Clamp01(outsideMask01);
        }

        /// <summary>
        /// Indica se a coordenada vertical do spotlight/screenUv sofre inversão de origem no pipeline gráfico.
        /// Em APIs com UV iniciando no topo (D3D11/DX12/Vulkan/Metal: <c>uvStartsAtTop=true</c>), o Unity já inverte
        /// a projeção ao renderizar em RenderTexture não-MSAA; a inversão residual ocorre quando o source texel Y é
        /// negativo (<c>_MainTex_TexelSize.y &lt; 0</c>, ex.: fonte MSAA/backbuffer).
        /// </summary>
        public static bool ShouldFlipFocusUvY(bool uvStartsAtTop, bool sourceTexelYNegative)
        {
            return uvStartsAtTop && sourceTexelYNegative;
        }

        /// <summary>Converte um retângulo de spotlight em coordenadas UI Toolkit (top-down) para UV canônico do shader (bottom-up).</summary>
        public static Vector4 ToShaderFocusUv(Rect hole, float vw, float vh)
        {
            return ToShaderFocusUv(hole, vw, vh, uvStartsAtTop: false, sourceTexelYNegative: false);
        }

        private static bool IsFinite(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }

        /// <summary>
        /// Converte um retângulo top-down UI Toolkit (y=0 topo, y=vh base) em UV do shader de spotlight,
        /// compensando explicitamente <paramref name="uvStartsAtTop"/> e <paramref name="sourceTexelYNegative"/>
        /// para alinhamento 100% simétrico entre Windows (D3D11/DX12/Vulkan) e OpenGL/WebGL.
        /// </summary>
        public static Vector4 ToShaderFocusUv(
            Rect hole,
            float vw,
            float vh,
            bool uvStartsAtTop,
            bool sourceTexelYNegative)
        {
            float safeW = (IsFinite(vw) && vw > 0f) ? Mathf.Max(1f, vw) : 1f;
            float safeH = (IsFinite(vh) && vh > 0f) ? Mathf.Max(1f, vh) : 1f;

            float hXMin = IsFinite(hole.xMin) ? hole.xMin : 0f;
            float hXMax = IsFinite(hole.xMax) ? hole.xMax : hXMin;
            float hYMin = IsFinite(hole.yMin) ? hole.yMin : 0f;
            float hYMax = IsFinite(hole.yMax) ? hole.yMax : hYMin;
            if (hXMax < hXMin) { float tmp = hXMin; hXMin = hXMax; hXMax = tmp; }
            if (hYMax < hYMin) { float tmp = hYMin; hYMin = hYMax; hYMax = tmp; }

            float xMin = Mathf.Clamp01(hXMin / safeW);
            float xMax = Mathf.Clamp01(hXMax / safeW);

            bool flipToTopDown = ShouldFlipFocusUvY(uvStartsAtTop, sourceTexelYNegative);
            float yMin = flipToTopDown
                ? Mathf.Clamp01(hYMin / safeH)
                : Mathf.Clamp01(1f - (hYMax / safeH));
            float yMax = flipToTopDown
                ? Mathf.Clamp01(hYMax / safeH)
                : Mathf.Clamp01(1f - (hYMin / safeH));

            if (xMax < xMin + 0.004f)
            {
                xMax = Mathf.Min(1f, xMin + 0.004f);
                xMin = Mathf.Max(0f, xMax - 0.004f);
            }
            if (yMax < yMin + 0.004f)
            {
                yMax = Mathf.Min(1f, yMin + 0.004f);
                yMin = Mathf.Max(0f, yMax - 0.004f);
            }
            return new Vector4(xMin, yMin, xMax, yMax);
        }

        /// <summary>
        /// Reprojeta o retângulo UV do shader de volta para coordenadas top-down da viewport UI Toolkit (0=topo, vh=base),
        /// espelhando o pipeline <c>vertCommon (UNITY_UV_STARTS_AT_TOP) -&gt; Graphics.Blit -&gt; UITK Image</c>.
        /// </summary>
        public static Rect ShaderFocusUvToTopDownViewportRect(
            Vector4 focusUv,
            float vw,
            float vh,
            bool uvStartsAtTop,
            bool sourceTexelYNegative)
        {
            float safeW = (IsFinite(vw) && vw > 0f) ? Mathf.Max(1f, vw) : 1f;
            float safeH = (IsFinite(vh) && vh > 0f) ? Mathf.Max(1f, vh) : 1f;
            bool flipFromTopDown = ShouldFlipFocusUvY(uvStartsAtTop, sourceTexelYNegative);

            float ux = IsFinite(focusUv.x) ? Mathf.Clamp01(focusUv.x) : 0f;
            float uy = IsFinite(focusUv.y) ? Mathf.Clamp01(focusUv.y) : 0f;
            float uz = IsFinite(focusUv.z) ? Mathf.Clamp01(focusUv.z) : ux;
            float uw = IsFinite(focusUv.w) ? Mathf.Clamp01(focusUv.w) : uy;

            float xMin = ux * safeW;
            float xMax = uz * safeW;
            float yMin = (flipFromTopDown ? uy : (1f - uw)) * safeH;
            float yMax = (flipFromTopDown ? uw : (1f - uy)) * safeH;
            return Rect.MinMaxRect(xMin, yMin, xMax, yMax);
        }

        /// <summary>
        /// Calcula dimensões inteiras (pares) de RenderTexture preservando a razão de aspecto da viewport (vw / vh)
        /// em 16:9, 21:9 ultrawide, 16:10, 4:3, portrait e resoluções 4K/8K, protegendo contra &lt;= 0, NaN e Infinity.
        /// </summary>
        public static bool TryComputeBlurRtSize(
            float vw,
            float vh,
            float scale,
            int minDim,
            int maxLongEdge,
            out int width,
            out int height)
        {
            width = 0;
            height = 0;
            if (!IsFinite(vw) || !IsFinite(vh))
                return false;
            if (vw <= 0f || vh <= 0f)
                return false;
            if (!IsFinite(scale) || scale <= 0f)
                return false;

            int clampedMin = Mathf.Clamp(minDim, 16, 16384);
            int safeMin = ((clampedMin + 1) / 2) * 2;
            int clampedMax = Mathf.Clamp(maxLongEdge, safeMin, 16384);
            int safeMax = Mathf.Max(safeMin, (clampedMax / 2) * 2);

            double scaledW = (double)vw * scale;
            double scaledH = (double)vh * scale;

            double longEdge = Math.Max(scaledW, scaledH);
            if (longEdge > safeMax)
            {
                double k = safeMax / longEdge;
                scaledW *= k;
                scaledH *= k;
            }

            double shortEdge = Math.Min(scaledW, scaledH);
            if (shortEdge < safeMin)
            {
                double k = safeMin / Math.Max(1e-9, shortEdge);
                scaledW *= k;
                scaledH *= k;
                double newLong = Math.Max(scaledW, scaledH);
                if (newLong > safeMax)
                {
                    double k2 = safeMax / newLong;
                    scaledW *= k2;
                    scaledH *= k2;
                }
            }

            width = Mathf.Clamp(RoundToNearestEven(scaledW), safeMin, safeMax);
            height = Mathf.Clamp(RoundToNearestEven(scaledH), safeMin, safeMax);
            return true;
        }

        /// <summary>Sobrecarga padrão para o RenderTexture composto do spotlight (escala 0.5x, teto 1024px).</summary>
        public static bool TryComputeBlurRtSize(float vw, float vh, out int width, out int height)
        {
            return TryComputeBlurRtSize(vw, vh, 0.5f, MinBlurRtDimension, MaxCompositeRtLongEdge, out width, out height);
        }

        private static int RoundToNearestEven(double value)
        {
            if (double.IsNaN(value) || double.IsInfinity(value))
                return 2;
            int even = (int)Math.Round(value * 0.5, MidpointRounding.ToEven) * 2;
            return even < 2 ? 2 : even;
        }

        /// <summary>
        /// Calcula a posição ótima do ponteiro holográfico na **borda externa** do alvo focado, apontando PARA o alvo,
        /// dentro da viewport e com garantia matemática de ZERO sobreposição com o retângulo do cartão de texto.
        /// </summary>
        public static TutorialPointerPlacement ComputePointerPlacement(
            Rect hole,
            Rect avoidCardRect,
            float vw,
            float vh,
            float pointerSize = DefaultPointerSize,
            float edgeGap = PointerEdgeGap,
            float viewportMargin = PointerViewportMargin,
            float maxTravel = PointerMaxTravel)
        {
            float minVp = pointerSize + viewportMargin * 2f;
            vw = IsFinite(vw) ? Mathf.Max(minVp, vw) : minVp;
            vh = IsFinite(vh) ? Mathf.Max(minVp, vh) : minVp;
            bool hasAvoid = avoidCardRect.width > 4f && avoidCardRect.height > 4f;
            Rect expandedAvoid = hasAvoid
                ? new Rect(avoidCardRect.x - 8f, avoidCardRect.y - 8f, avoidCardRect.width + 16f, avoidCardRect.height + 16f)
                : default;

            float half = pointerSize * 0.5f;
            float cx = hole.center.x;
            float cy = hole.center.y;
            bool isWideHorizontalButton = hole.width >= hole.height * 1.8f && hole.width >= 110f;

            // Candidatos externos ao longo das 4 bordas do alvo (centro e extremidades para desviar do cartão)
            var candidates = new (float X, float Y, int Edge, Vector2 PullDir)[]
            {
                // Borda esquerda -> aponta para a direita (+X)
                (hole.xMin - edgeGap - pointerSize, cy - half, 0, new Vector2(-1f, 0f)),
                // Borda direita -> aponta para a esquerda (-X)
                (hole.xMax + edgeGap, cy - half, 1, new Vector2(1f, 0f)),
                // Borda superior -> aponta para baixo (+Y)
                (cx - half, hole.yMin - edgeGap - pointerSize, 2, new Vector2(0f, -1f)),
                // Borda inferior -> aponta para cima (-Y)
                (cx - half, hole.yMax + edgeGap, 3, new Vector2(0f, 1f)),
                // Secundários deslocados nas 4 bordas (caso o centro de uma borda encoste no cartão)
                (hole.xMin - edgeGap - pointerSize, hole.yMin, 0, new Vector2(-1f, 0f)),
                (hole.xMin - edgeGap - pointerSize, hole.yMax - pointerSize, 0, new Vector2(-1f, 0f)),
                (hole.xMax + edgeGap, hole.yMin, 1, new Vector2(1f, 0f)),
                (hole.xMax + edgeGap, hole.yMax - pointerSize, 1, new Vector2(1f, 0f)),
                (hole.xMin, hole.yMin - edgeGap - pointerSize, 2, new Vector2(0f, -1f)),
                (hole.xMax - pointerSize, hole.yMin - edgeGap - pointerSize, 2, new Vector2(0f, -1f)),
                (hole.xMin, hole.yMax + edgeGap, 3, new Vector2(0f, 1f)),
                (hole.xMax - pointerSize, hole.yMax + edgeGap, 3, new Vector2(0f, 1f))
            };

            int bestIndex = -1;
            float bestScore = float.NegativeInfinity;
            Rect bestBounds = default;

            for (int i = 0; i < candidates.Length; i++)
            {
                var c = candidates[i];
                Rect baseRect = new Rect(c.X, c.Y, pointerSize, pointerSize);
                Rect pulledRect = new Rect(c.X + c.PullDir.x * maxTravel, c.Y + c.PullDir.y * maxTravel, pointerSize, pointerSize);
                Rect swept = Rect.MinMaxRect(
                    Mathf.Min(baseRect.xMin, pulledRect.xMin),
                    Mathf.Min(baseRect.yMin, pulledRect.yMin),
                    Mathf.Max(baseRect.xMax, pulledRect.xMax),
                    Mathf.Max(baseRect.yMax, pulledRect.yMax));

                bool inViewport = swept.xMin >= viewportMargin
                                  && swept.yMin >= viewportMargin
                                  && swept.xMax <= vw - viewportMargin
                                  && swept.yMax <= vh - viewportMargin;
                bool avoidsCard = !hasAvoid || !swept.Overlaps(expandedAvoid);
                bool outsideHole = !baseRect.Overlaps(hole) && !pulledRect.Overlaps(hole);

                float score = 0f;
                if (inViewport) score += 1000f;
                if (avoidsCard) score += 2000f;
                if (outsideHole) score += 500f;
                // Preferir candidatos centralizados na borda (índices 0..3)
                if (i < 4) score += 120f;

                if (isWideHorizontalButton)
                {
                    // Botoes largos horizontais (ex.: VENDER SUCATA): preferir topo-centro, depois base-centro, evitando ponteiro distante nas laterais.
                    if (c.Edge == 2) score += 240f;
                    else if (c.Edge == 3) score += 180f;
                }
                else
                {
                    // Alvos estreitos/altos: preferir o corredor mais curto entre alvo e cartao sem cruzar o cartao.
                    score -= Vector2.Distance(baseRect.center, hole.center) * 0.05f;
                    if (hasAvoid)
                        score -= Mathf.Min(36f, Vector2.Distance(baseRect.center, avoidCardRect.center) * 0.03f);
                }

                // Penalidade proporcional se sair da viewport
                if (!inViewport)
                {
                    float over = Mathf.Max(0f, viewportMargin - swept.xMin)
                                 + Mathf.Max(0f, viewportMargin - swept.yMin)
                                 + Mathf.Max(0f, swept.xMax - (vw - viewportMargin))
                                 + Mathf.Max(0f, swept.yMax - (vh - viewportMargin));
                    score -= over * 4f;
                }

                if (score > bestScore)
                {
                    bestScore = score;
                    bestIndex = i;
                    bestBounds = baseRect;
                }
            }

            Vector2 pullDir = bestIndex >= 0 ? candidates[bestIndex].PullDir : new Vector2(-1f, 0f);
            int edge = bestIndex >= 0 ? candidates[bestIndex].Edge : 0;

            // Clamp estrito dentro da viewport
            float clampedX = Mathf.Clamp(bestBounds.x, viewportMargin, vw - viewportMargin - pointerSize);
            float clampedY = Mathf.Clamp(bestBounds.y, viewportMargin, vh - viewportMargin - pointerSize);
            Rect finalBounds = new Rect(clampedX, clampedY, pointerSize, pointerSize);

            // Segurança absoluta: se após clamp ainda encostar no cartão de texto ou no alvo, tenta escapar para borda segura
            bool overlapsAvoidAfterClamp = hasAvoid && finalBounds.Overlaps(expandedAvoid);
            bool overlapsHoleAfterClamp = finalBounds.Overlaps(hole);
            if (overlapsAvoidAfterClamp || overlapsHoleAfterClamp)
            {
                var escapes = new (Vector2 Pos, int Edge, Vector2 PullDir)[]
                {
                    (new Vector2(hole.xMin - edgeGap - pointerSize, cy - half), 0, new Vector2(-1f, 0f)),
                    (new Vector2(hole.xMax + edgeGap, cy - half), 1, new Vector2(1f, 0f)),
                    (new Vector2(cx - half, hole.yMin - edgeGap - pointerSize), 2, new Vector2(0f, -1f)),
                    (new Vector2(cx - half, hole.yMax + edgeGap), 3, new Vector2(0f, 1f)),
                    hasAvoid ? (new Vector2(expandedAvoid.xMin - pointerSize, clampedY), 0, new Vector2(-1f, 0f)) : (Vector2.zero, -1, Vector2.zero),
                    hasAvoid ? (new Vector2(expandedAvoid.xMax, clampedY), 1, new Vector2(1f, 0f)) : (Vector2.zero, -1, Vector2.zero),
                    hasAvoid ? (new Vector2(clampedX, expandedAvoid.yMin - pointerSize), 2, new Vector2(0f, -1f)) : (Vector2.zero, -1, Vector2.zero),
                    hasAvoid ? (new Vector2(clampedX, expandedAvoid.yMax), 3, new Vector2(0f, 1f)) : (Vector2.zero, -1, Vector2.zero)
                };

                float minHoleDist = float.MaxValue;
                for (int e = 0; e < escapes.Length; e++)
                {
                    if (escapes[e].Edge < 0) continue;
                    var cand = new Rect(escapes[e].Pos.x, escapes[e].Pos.y, pointerSize, pointerSize);
                    if (cand.xMin < viewportMargin || cand.yMin < viewportMargin
                        || cand.xMax > vw - viewportMargin || cand.yMax > vh - viewportMargin)
                        continue;
                    if (hasAvoid && cand.Overlaps(expandedAvoid))
                        continue;
                    if (cand.Overlaps(hole))
                        continue;
                    float d = Vector2.Distance(cand.center, hole.center);
                    if (d < minHoleDist)
                    {
                        minHoleDist = d;
                        finalBounds = cand;
                        edge = escapes[e].Edge;
                        pullDir = escapes[e].PullDir;
                    }
                }
            }

            bool validPlacement = (!hasAvoid || !finalBounds.Overlaps(expandedAvoid))
                                  && !finalBounds.Overlaps(hole)
                                  && finalBounds.xMin >= viewportMargin - 0.5f
                                  && finalBounds.yMin >= viewportMargin - 0.5f
                                  && finalBounds.xMax <= vw - viewportMargin + 0.5f
                                  && finalBounds.yMax <= vh - viewportMargin + 0.5f;

            // Calcula ângulo exato apontando da posição final do ponteiro diretamente para a borda mais próxima do alvo
            Vector2 aimTarget = ClosestPointOnRectBorder(hole, finalBounds.center);
            Vector2 toTarget = aimTarget - finalBounds.center;
            if (toTarget.sqrMagnitude < 1f)
                toTarget = hole.center - finalBounds.center;
            float angleDeg = Mathf.Atan2(toTarget.y, toTarget.x) * Mathf.Rad2Deg;
            Vector2 normalizedPull = toTarget.sqrMagnitude > 0.01f ? (-toTarget.normalized) : pullDir;

            return new TutorialPointerPlacement
            {
                Bounds = finalBounds,
                TipPoint = aimTarget,
                AngleDegrees = angleDeg,
                PullbackDirection = normalizedPull,
                Edge = edge,
                IsValid = validPlacement
            };
        }

        private VisualElement CreateCurtain(string curtainName)
        {
            var el = new VisualElement { name = curtainName };
            el.style.position = Position.Absolute;
            el.style.display = DisplayStyle.None;
            el.RegisterCallback<PointerDownEvent>(evt =>
            {
                if (!_blockOutside) return;
                evt.StopPropagation();
                TriggerOutsideNudge();
            });
            el.RegisterCallback<PointerUpEvent>(evt =>
            {
                if (!_blockOutside) return;
                evt.StopPropagation();
            });
            el.RegisterCallback<ClickEvent>(evt =>
            {
                if (!_blockOutside) return;
                evt.StopPropagation();
            });
            el.RegisterCallback<WheelEvent>(evt =>
            {
                if (!_blockOutside) return;
                evt.StopPropagation();
            });
            return el;
        }

        private void ApplyCurtainPicking()
        {
            var mode = _blockOutside ? PickingMode.Position : PickingMode.Ignore;
            if (_scrimTop != null) _scrimTop.pickingMode = mode;
            if (_scrimBottom != null) _scrimBottom.pickingMode = mode;
            if (_scrimLeft != null) _scrimLeft.pickingMode = mode;
            if (_scrimRight != null) _scrimRight.pickingMode = mode;
        }

        private void ApplyCurtainColors()
        {
            // Quando o shader GPU de Blur+Spotlight está ativo, ele desenha o blur + escurecimento;
            // as cortinas ficam 100% transparentes e servem apenas como bloqueadoras de clique quando BlockOutside=true.
            Color c = _gpuBlurActive ? Color.clear : new Color(0f, 0f, 0f, _dimAlpha);
            if (_scrimTop != null) _scrimTop.style.backgroundColor = c;
            if (_scrimBottom != null) _scrimBottom.style.backgroundColor = c;
            if (_scrimLeft != null) _scrimLeft.style.backgroundColor = c;
            if (_scrimRight != null) _scrimRight.style.backgroundColor = c;
        }

        private void SetCurtainsVisible(bool show)
        {
            var d = show ? DisplayStyle.Flex : DisplayStyle.None;
            if (_scrimTop != null) _scrimTop.style.display = d;
            if (_scrimBottom != null) _scrimBottom.style.display = d;
            if (_scrimLeft != null) _scrimLeft.style.display = d;
            if (_scrimRight != null) _scrimRight.style.display = d;
        }

        private void HideBackdropAndCurtains()
        {
            DisarmCaptureCamera();
            UnhookCapture();
            SetCurtainsVisible(false);
            if (_blurBackdropImage != null)
                _blurBackdropImage.style.display = DisplayStyle.None;
            _gpuBlurActive = false;
        }

        private void EnsurePointerArt()
        {
            if (!_triedLoadBeacon)
            {
                _triedLoadBeacon = true;
                _beaconTex = TutorialAaaTheme.LoadPointerBeacon();
            }

            if (_beaconTex != null)
            {
                _pointerImg.image = _beaconTex;
                _pointerImg.style.display = DisplayStyle.Flex;
                _pointerVectorFallback.style.display = DisplayStyle.None;
            }
            else
            {
                _pointerImg.style.display = DisplayStyle.None;
                _pointerVectorFallback.style.display = DisplayStyle.Flex;
            }
        }

        private void StartAnimation()
        {
            if (panel == null) return;
            _lastTickTime = Time.realtimeSinceStartup;
            if (_tick == null)
                _tick = schedule.Execute(OnTick).Every(16);
            else
                _tick.Resume();
        }

        private void StopAnimation()
        {
            _tick?.Pause();
            DisarmCaptureCamera();
            UnhookCapture();
        }

        private void OnTick()
        {
            if (panel == null || resolvedStyle.display == DisplayStyle.None || (!_hasSpotlight && !_backdropBlurOnly))
            {
                StopAnimation();
                return;
            }
            SyncTargetRect(immediate: false);
        }

        private void SyncTargetRect(bool immediate)
        {
            float vw = layout.width;
            float vh = layout.height;
            if (float.IsNaN(vw) || float.IsNaN(vh) || vw < 10f || vh < 10f)
                return;

            if (_backdropBlurOnly)
            {
                UpdateGpuBackdropBlur(vw, vh, hasHole: false, hole: default);
                SetCurtainsVisible(true);
                ApplyCurtainColors();
                _scrimTop.style.left = 0; _scrimTop.style.top = 0; _scrimTop.style.width = vw; _scrimTop.style.height = vh;
                _scrimBottom.style.width = 0; _scrimBottom.style.height = 0;
                _scrimLeft.style.width = 0; _scrimLeft.style.height = 0;
                _scrimRight.style.width = 0; _scrimRight.style.height = 0;
                if (_pointerHost != null) _pointerHost.style.display = DisplayStyle.None;
                _fxCanvas?.MarkDirtyRepaint();
                return;
            }

            if (!_hasSpotlight)
            {
                _lastPointerPlacement = default;
                _currentPointerRect = default;
                HideBackdropAndCurtains();
                StopAnimation();
                if (_pointerHost != null) _pointerHost.style.display = DisplayStyle.None;
                _fxCanvas?.MarkDirtyRepaint();
                return;
            }

            if (TryResolveTargetRect(vw, vh, out Rect resolved))
            {
                _desiredRect = ClampSpotlightRect(ExpandRect(resolved, _padding), vw, vh);
                bool grewBeyondCurrent = _rectInitialized
                                         && (_desiredRect.xMin < _currentRect.xMin - 0.5f
                                             || _desiredRect.yMin < _currentRect.yMin - 0.5f
                                             || _desiredRect.xMax > _currentRect.xMax + 0.5f
                                             || _desiredRect.yMax > _currentRect.yMax + 0.5f);
                if (immediate || !_rectInitialized || grewBeyondCurrent)
                {
                    _currentRect = _desiredRect;
                    _rectInitialized = true;
                    _lastTickTime = Time.realtimeSinceStartup;
                }
                else
                {
                    float now = Time.realtimeSinceStartup;
                    float dt = Mathf.Clamp(now - _lastTickTime, 0.001f, 0.08f);
                    _lastTickTime = now;
                    float k = 1f - Mathf.Exp(-15f * dt);
                    _currentRect = new Rect(
                        Mathf.Lerp(_currentRect.x, _desiredRect.x, k),
                        Mathf.Lerp(_currentRect.y, _desiredRect.y, k),
                        Mathf.Lerp(_currentRect.width, _desiredRect.width, k),
                        Mathf.Lerp(_currentRect.height, _desiredRect.height, k));
                }

                // 1. Posiciona o cartão acoplado PRIMEIRO para que o ponteiro holográfico conheça o retângulo proibido!
                if (_autoPlaceCallout && _calloutCard != null)
                    PositionCalloutCard(_currentRect, vw, vh);

                // 2. Renderiza o Backdrop Blur real + recorte spotlight transparente no GPU
                UpdateGpuBackdropBlur(vw, vh, hasHole: true, hole: _currentRect);

                // 3. Cortinas de picking sempre seguem _desiredRect (evita bloquear cliques durante lerp/troca de passo).
                ApplyCurtainRects(_desiredRect, vw, vh);
                UpdateAnimatedPointer(_currentRect, vw, vh);
            }
            else
            {
                _lastPointerPlacement = default;
                _currentPointerRect = default;
                UpdateGpuBackdropBlur(vw, vh, hasHole: false, hole: default);
                SetCurtainsVisible(true);
                ApplyCurtainColors();
                _scrimTop.style.left = 0; _scrimTop.style.top = 0; _scrimTop.style.width = vw; _scrimTop.style.height = vh;
                _scrimBottom.style.width = 0; _scrimBottom.style.height = 0;
                _scrimLeft.style.width = 0; _scrimLeft.style.height = 0;
                _scrimRight.style.width = 0; _scrimRight.style.height = 0;
                if (_pointerHost != null) _pointerHost.style.display = DisplayStyle.None;
                if (_autoPlaceCallout && _calloutCard != null)
                    CenterCalloutCard(vw, vh);
            }

            _fxCanvas?.MarkDirtyRepaint();
        }

        private void UpdateGpuBackdropBlur(float vw, float vh, bool hasHole, Rect hole)
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
            {
                DisarmCaptureCamera();
                UnhookCapture();
                _gpuBlurActive = false;
                if (_blurBackdropImage != null) _blurBackdropImage.style.display = DisplayStyle.None;
                return;
            }

            EnsureBlurResources(vw, vh);
            if (_blurMat == null || _compositeRt == null)
            {
                DisarmCaptureCamera();
                UnhookCapture();
                _gpuBlurActive = false;
                if (_blurBackdropImage != null) _blurBackdropImage.style.display = DisplayStyle.None;
                return;
            }

            float now = Time.realtimeSinceStartup;

            // Guarda de segurança: se a URP pular frames (ex.: janela minimizada/troca de cena), desarma automaticamente
            if (_captureArmed && (now - _captureArmedTime >= CaptureArmTimeoutSec))
            {
                DisarmCaptureCamera();
            }

            // Consome a textura capturada pela URP no tick seguinte (fora de callbacks SRP, sem reentrância!)
            if (_capturePendingBlur)
            {
                _capturePendingBlur = false;
                RunKawaseBlurPasses();
            }

            // Captura one-shot agendada na própria URP (zero chamada síncrona bloqueante de câmera no tick UI Toolkit)
            if (Application.isPlaying)
            {
                if (GraphicsSettings.currentRenderPipeline == null)
                {
                    DisarmCaptureCamera();
                    _hasCapturedBackdrop = false;
                }
                else if (!_captureArmed
                         && !_capturePendingBlur
                         && (!_hasCapturedBackdrop || (now - _lastCameraCaptureTime >= CameraCaptureIntervalSec)))
                {
                    TryArmUrpBackdropCapture(now);
                }
            }

            if (!_compositeRt.IsCreated()) _compositeRt.Create();

            float nudge = Mathf.Clamp01(1f - (now - _nudgeTime) / 0.50f);
            float success = Mathf.Clamp01(1f - (now - _successTime) / 0.55f);

            // UV canônico bottom-up para blit em RenderTexture não-MSAA -> UITK Image (o shader compensa
            // UNITY_UV_STARTS_AT_TOP + _MainTex_TexelSize.y < 0 automaticamente no GPU, sem double-flip em D3D11/Vulkan).
            _blurMat.SetVector(PropFocusRect, hasHole ? ToShaderFocusUv(hole, vw, vh) : new Vector4(0.5f, 0.5f, 0.5f, 0.5f));
            _blurMat.SetFloat(PropFlipFocusY, 0f);
            _blurMat.SetFloat(PropMaxOutsideAlpha, MaxBackdropAlpha);
            _blurMat.SetFloat(PropFeather, 0.016f);
            _blurMat.SetFloat(PropCornerRadius, 0.013f);
            _blurMat.SetColor(PropDimColor, new Color(0f, 0f, 0f, Mathf.Min(_dimAlpha, MaxBackdropAlpha)));
            _blurMat.SetFloat(PropVignetteStrength, 0.44f);
            _blurMat.SetColor(PropRingColor, _accent);
            _blurMat.SetColor(PropRingSecondaryColor, _accentSecondary);
            _blurMat.SetFloat(PropRingWidth, 0.0032f);
            _blurMat.SetFloat(PropAnimTime, now);
            _blurMat.SetFloat(PropNudgeFlash, nudge);
            _blurMat.SetFloat(PropSuccessFlash, success);
            bool hasValidSource = _hasCapturedBackdrop && _blurPingRt != null && _blurPingRt.IsCreated();
            _blurMat.SetFloat(PropHasSourceTex, hasValidSource ? 1f : 0f);
            _blurMat.SetFloat(PropHasFocusHole, hasHole ? 1f : 0f);
            _blurMat.SetFloat(PropAspect, vw / Mathf.Max(1f, vh));
            _blurMat.SetFloat(PropBlurRadius, 1.8f);

            var prevActive = RenderTexture.active;
            try
            {
                Texture srcTex = hasValidSource ? (Texture)_blurPingRt : Texture2D.blackTexture;
                Graphics.Blit(srcTex, _compositeRt, _blurMat, 1);
            }
            finally
            {
                RenderTexture.active = prevActive;
            }

            _blurBackdropImage.image = _compositeRt;
            _blurBackdropImage.style.display = DisplayStyle.Flex;
            _blurBackdropImage.MarkDirtyRepaint();
            _gpuBlurActive = true;
            ApplyCurtainColors();
        }

        private void TryArmUrpBackdropCapture(float now)
        {
            if (_captureRt == null || _blurPingRt == null || _blurPongRt == null || _blurMat == null)
            {
                DisarmCaptureCamera();
                _hasCapturedBackdrop = false;
                return;
            }

            Camera worldCam = FindActiveWorldCamera(_captureCam);
            if (worldCam == null)
            {
                DisarmCaptureCamera();
                _hasCapturedBackdrop = false;
                return;
            }

            try
            {
                if (_captureCam == null)
                {
                    _captureCamUrpData = null;
                    _captureCamGo = new GameObject("PD_TutorialBlurCaptureCamera")
                    {
                        hideFlags = HideFlags.HideAndDontSave
                    };
                    _captureCam = _captureCamGo.AddComponent<Camera>();
                    _captureCam.enabled = false;
                }

                if (!_captureRt.IsCreated()) _captureRt.Create();
                if (!_blurPingRt.IsCreated()) _blurPingRt.Create();
                if (!_blurPongRt.IsCreated()) _blurPongRt.Create();

                _captureCam.CopyFrom(worldCam);
                _captureCam.enabled = false;
                _captureCam.allowHDR = false;
                _captureCam.allowMSAA = false;
                _captureCam.useOcclusionCulling = false;
                _captureCam.cullingMask = worldCam.cullingMask & ~(1 << 5); // Exclui camada UI (5) para nunca capturar overlay uGUI
                _captureCam.depth = worldCam.depth - 10f;
                _captureCam.targetTexture = _captureRt;
                _captureCam.ResetAspect();

                if (_captureCamUrpData == null && _captureCamGo != null)
                {
                    _captureCamUrpData = _captureCamGo.GetComponent<UniversalAdditionalCameraData>()
                                         ?? _captureCamGo.AddComponent<UniversalAdditionalCameraData>();
                }
                if (_captureCamUrpData != null)
                {
                    // Definir Base ANTES de limpar cameraStack (URP só permite acesso a cameraStack em câmeras Base)
                    _captureCamUrpData.renderType = CameraRenderType.Base;
                    if (_captureCamUrpData.cameraStack != null && _captureCamUrpData.cameraStack.Count > 0)
                        _captureCamUrpData.cameraStack.Clear();
                    _captureCamUrpData.renderShadows = false;
                    _captureCamUrpData.renderPostProcessing = false;
                    _captureCamUrpData.antialiasing = AntialiasingMode.None;
                    _captureCamUrpData.requiresColorTexture = false;
                    _captureCamUrpData.requiresDepthTexture = false;
                    _captureCamUrpData.stopNaN = false;
                    _captureCamUrpData.dithering = false;
                }

                EnsureCaptureHook();
                _captureArmed = true;
                _captureArmedTime = now;
                _captureCam.enabled = true;
            }
            catch
            {
                DisarmCaptureCamera();
                _hasCapturedBackdrop = false;
            }
        }

        private void OnEndCameraRendering(ScriptableRenderContext context, Camera cam)
        {
            if (_isProcessingEndCamera || _captureCam == null || cam != _captureCam)
                return;
            _isProcessingEndCamera = true;
            try
            {
                _captureCam.enabled = false;
                _captureArmed = false;
                _capturePendingBlur = true;
                _lastCameraCaptureTime = Time.realtimeSinceStartup;
            }
            finally
            {
                _isProcessingEndCamera = false;
            }
        }

        private void RunKawaseBlurPasses()
        {
            if (_blurMat == null || _captureRt == null || _blurPingRt == null || _blurPongRt == null)
            {
                _hasCapturedBackdrop = false;
                return;
            }
            if (!_captureRt.IsCreated())
            {
                _hasCapturedBackdrop = false;
                return;
            }

            if (!_blurPingRt.IsCreated()) _blurPingRt.Create();
            if (!_blurPongRt.IsCreated()) _blurPongRt.Create();

            var prevActive = RenderTexture.active;
            try
            {
                // 3 passes Kawase downsampled (1/4 -> 1/8 -> 1/8 -> 1/8) para bokeh suave cinematográfico em <0.1ms
                _blurMat.SetFloat(PropBlurRadius, 2.0f);
                Graphics.Blit(_captureRt, _blurPingRt, _blurMat, 0);

                _blurMat.SetFloat(PropBlurRadius, 3.2f);
                Graphics.Blit(_blurPingRt, _blurPongRt, _blurMat, 0);

                _blurMat.SetFloat(PropBlurRadius, 2.4f);
                Graphics.Blit(_blurPongRt, _blurPingRt, _blurMat, 0);

                _hasCapturedBackdrop = true;
            }
            catch
            {
                _hasCapturedBackdrop = false;
            }
            finally
            {
                RenderTexture.active = prevActive;
            }
        }

        private void EnsureCaptureHook()
        {
            if (_urpCaptureHooked) return;
            RenderPipelineManager.endCameraRendering -= OnEndCameraRendering;
            RenderPipelineManager.endCameraRendering += OnEndCameraRendering;
            _urpCaptureHooked = true;
        }

        private void UnhookCapture()
        {
            if (!_urpCaptureHooked) return;
            RenderPipelineManager.endCameraRendering -= OnEndCameraRendering;
            _urpCaptureHooked = false;
        }

        private void DisarmCaptureCamera()
        {
            _captureArmed = false;
            _capturePendingBlur = false;
            if (_captureCam != null)
                _captureCam.enabled = false;
        }

        private static bool IsValidWorldCamera(Camera cam, Camera excludeCam)
        {
            if (cam == null || cam == excludeCam || !cam.isActiveAndEnabled) return false;
            if (cam.targetTexture != null || cam.cameraType != CameraType.Game) return false;
            if (cam.pixelWidth < 8 || cam.pixelHeight < 8) return false;
            if (cam.TryGetComponent<UniversalAdditionalCameraData>(out var urp) && urp.renderType != CameraRenderType.Base)
                return false;
            return true;
        }

        private static Camera FindActiveWorldCamera(Camera excludeCam)
        {
            var main = Camera.main;
            if (IsValidWorldCamera(main, excludeCam))
                return main;

            var all = Camera.allCameras;
            Camera best = null;
            float bestDepth = float.NegativeInfinity;
            for (int i = 0; i < all.Length; i++)
            {
                var cam = all[i];
                if (!IsValidWorldCamera(cam, excludeCam)) continue;
                if (cam.depth >= bestDepth)
                {
                    bestDepth = cam.depth;
                    best = cam;
                }
            }
            return best;
        }

        private static bool NeedsRtResize(RenderTexture rt, int targetW, int targetH)
        {
            return rt == null
                   || Mathf.Abs(rt.width - targetW) >= 4
                   || Mathf.Abs(rt.height - targetH) >= 4;
        }

        private void EnsureBlurResources(float vw, float vh)
        {
            if (_blurMat == null)
            {
                var shader = TutorialAaaTheme.LoadSpotlightBlurShader();
                if (shader != null)
                    _blurMat = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            }
            if (_blurMat == null) return;

            if (!TryComputeBlurRtSize(vw, vh, 0.25f, MinBlurRtDimension, MaxCaptureRtLongEdge, out int capW, out int capH)
                || !TryComputeBlurRtSize(vw, vh, 0.125f, MinBlurRtDimension, MaxBlurRtLongEdge, out int blurW, out int blurH)
                || !TryComputeBlurRtSize(vw, vh, 0.5f, MinBlurRtDimension, MaxCompositeRtLongEdge, out int compW, out int compH))
            {
                return;
            }

            bool resizeCap = NeedsRtResize(_captureRt, capW, capH);
            bool resizePing = NeedsRtResize(_blurPingRt, blurW, blurH);
            bool resizePong = NeedsRtResize(_blurPongRt, blurW, blurH);
            bool resizeComp = NeedsRtResize(_compositeRt, compW, compH);
            if (!resizeCap && !resizePing && !resizePong && !resizeComp)
                return;

            DisarmCaptureCamera();
            if (resizeCap && _captureCam != null)
                _captureCam.targetTexture = null;
            if (resizeComp && _blurBackdropImage != null)
                _blurBackdropImage.image = null;

            if (resizeCap)
            {
                ReleaseRt(ref _captureRt);
                _captureRt = CreateBackdropRt("PD_TutCaptureRT", capW, capH, depth: 16);
            }
            if (resizePing)
            {
                ReleaseRt(ref _blurPingRt);
                _blurPingRt = CreateBackdropRt("PD_TutBlurPingRT", blurW, blurH, depth: 0);
            }
            if (resizePong)
            {
                ReleaseRt(ref _blurPongRt);
                _blurPongRt = CreateBackdropRt("PD_TutBlurPongRT", blurW, blurH, depth: 0);
            }
            if (resizeComp)
            {
                ReleaseRt(ref _compositeRt);
                _compositeRt = CreateBackdropRt("PD_TutCompositeRT", compW, compH, depth: 0);
            }

            if (resizeCap || resizePing || resizePong)
            {
                _hasCapturedBackdrop = false;
                _capturePendingBlur = false;
            }
        }

        private static RenderTexture CreateBackdropRt(string rtName, int w, int h, int depth)
        {
            var rt = new RenderTexture(w, h, depth, RenderTextureFormat.ARGB32)
            {
                name = rtName,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.HideAndDontSave
            };
            rt.Create();
            return rt;
        }

        public void DisposeBlurResources()
        {
            DisarmCaptureCamera();
            UnhookCapture();

            if (_blurBackdropImage != null)
            {
                _blurBackdropImage.image = null;
                _blurBackdropImage.style.display = DisplayStyle.None;
            }
            if (_captureCam != null)
            {
                _captureCam.targetTexture = null;
            }

            ReleaseRt(ref _captureRt);
            ReleaseRt(ref _blurPingRt);
            ReleaseRt(ref _blurPongRt);
            ReleaseRt(ref _compositeRt);
            if (_blurMat != null)
            {
                if (Application.isPlaying) UnityEngine.Object.Destroy(_blurMat);
                else UnityEngine.Object.DestroyImmediate(_blurMat);
                _blurMat = null;
            }
            if (_captureCamGo != null)
            {
                if (Application.isPlaying) UnityEngine.Object.Destroy(_captureCamGo);
                else UnityEngine.Object.DestroyImmediate(_captureCamGo);
                _captureCamGo = null;
                _captureCam = null;
                _captureCamUrpData = null;
            }
            _hasCapturedBackdrop = false;
            _gpuBlurActive = false;
        }

        private static void ReleaseRt(ref RenderTexture rt)
        {
            if (rt == null) return;
            if (rt.IsCreated()) rt.Release();
            if (Application.isPlaying) UnityEngine.Object.Destroy(rt);
            else UnityEngine.Object.DestroyImmediate(rt);
            rt = null;
        }

        /// <summary>
        /// Projeta um <see cref="RectTransform"/> uGUI (ex.: <c>HudCameraModeToggleButton</c> ou medalhão de Auto-Ataque)
        /// para coordenadas locais top-down dentro de um <see cref="VisualElement"/> UI Toolkit.
        /// Retorna <c>false</c> se inativo, NaN, área mínima (&lt; 4px) ou completamente fora da tela.
        /// </summary>
        public static bool TryProjectRectTransformToPanel(RectTransform rt, VisualElement panelSpace, out Rect localRect)
        {
            localRect = default;
            if (rt == null || !rt.gameObject.activeInHierarchy || panelSpace == null)
                return false;

            float sw = Screen.width;
            float sh = Screen.height;
            if (!IsFinite(sw) || !IsFinite(sh) || sw < 4f || sh < 4f)
                return false;

            Canvas canvas = rt.GetComponentInParent<Canvas>();
            Camera cam = (canvas == null || canvas.renderMode == RenderMode.ScreenSpaceOverlay)
                ? null
                : canvas.worldCamera;

            rt.GetWorldCorners(SharedWorldCorners);

            float minX = float.PositiveInfinity;
            float minY = float.PositiveInfinity;
            float maxX = float.NegativeInfinity;
            float maxY = float.NegativeInfinity;

            bool hasPanel = panelSpace.panel != null;
            float fallbackW = panelSpace.layout.width;
            float fallbackH = panelSpace.layout.height;
            if (!IsFinite(fallbackW) || fallbackW < 4f) fallbackW = panelSpace.resolvedStyle.width;
            if (!IsFinite(fallbackH) || fallbackH < 4f) fallbackH = panelSpace.resolvedStyle.height;
            if (!IsFinite(fallbackW) || fallbackW < 4f) fallbackW = panelSpace.worldBound.width;
            if (!IsFinite(fallbackH) || fallbackH < 4f) fallbackH = panelSpace.worldBound.height;
            if (!IsFinite(fallbackW) || fallbackW < 4f) fallbackW = sw;
            if (!IsFinite(fallbackH) || fallbackH < 4f) fallbackH = sh;

            for (int i = 0; i < 4; i++)
            {
                Vector2 sp = RectTransformUtility.WorldToScreenPoint(cam, SharedWorldCorners[i]);
                if (!IsFinite(sp.x) || !IsFinite(sp.y))
                    return false;

                Vector2 localPt;
                if (hasPanel)
                {
                    Vector2 panelPt = RuntimePanelUtils.ScreenToPanel(panelSpace.panel, new Vector2(sp.x, sh - sp.y));
                    localPt = panelSpace.WorldToLocal(panelPt);
                }
                else
                {
                    localPt = new Vector2((sp.x / sw) * fallbackW, ((sh - sp.y) / sh) * fallbackH);
                }

                if (!IsFinite(localPt.x) || !IsFinite(localPt.y))
                    return false;

                if (localPt.x < minX) minX = localPt.x;
                if (localPt.y < minY) minY = localPt.y;
                if (localPt.x > maxX) maxX = localPt.x;
                if (localPt.y > maxY) maxY = localPt.y;
            }

            float w = maxX - minX;
            float h = maxY - minY;
            if (!IsFinite(w) || !IsFinite(h) || w < 4f || h < 4f)
                return false;

            float spaceW = (IsFinite(panelSpace.layout.width) && panelSpace.layout.width >= 4f) ? panelSpace.layout.width : fallbackW;
            float spaceH = (IsFinite(panelSpace.layout.height) && panelSpace.layout.height >= 4f) ? panelSpace.layout.height : fallbackH;
            if (maxX <= 0f || maxY <= 0f || minX >= spaceW || minY >= spaceH)
                return false;

            localRect = Rect.MinMaxRect(minX, minY, maxX, maxY);
            return true;
        }

        /// <summary>Verifica se o elemento e todos os seus ancestrais estão anexados ao painel e visíveis.</summary>
        public static bool IsTargetVisibleAndInteractive(VisualElement el)
        {
            if (el == null || el.panel == null)
                return false;
            for (VisualElement cur = el; cur != null; cur = cur.parent)
            {
                var rs = cur.resolvedStyle;
                if (rs.display == DisplayStyle.None
                    || rs.visibility == Visibility.Hidden
                    || rs.opacity <= 0.01f)
                {
                    return false;
                }
            }
            return true;
        }

        private bool TryResolveTargetRect(float vw, float vh, out Rect rect)
        {
            if (_hasExplicitRect)
            {
                rect = _explicitTargetRect;
                return IsFinite(rect.x) && IsFinite(rect.y) && IsFinite(rect.width) && IsFinite(rect.height)
                       && rect.width >= 4f && rect.height >= 4f;
            }

            if (!IsTargetVisibleAndInteractive(_targetElement))
            {
                rect = default;
                return false;
            }

            Rect wb = _targetElement.worldBound;
            if (!IsFinite(wb.x) || !IsFinite(wb.y) || !IsFinite(wb.width) || !IsFinite(wb.height)
                || wb.width < 4f || wb.height < 4f)
            {
                rect = default;
                return false;
            }

            Vector2 tl = this.WorldToLocal(new Vector2(wb.xMin, wb.yMin));
            Vector2 br = this.WorldToLocal(new Vector2(wb.xMax, wb.yMax));
            if (!IsFinite(tl.x) || !IsFinite(tl.y) || !IsFinite(br.x) || !IsFinite(br.y))
            {
                rect = default;
                return false;
            }

            rect = Rect.MinMaxRect(tl.x, tl.y, br.x, br.y);
            return rect.width >= 4f && rect.height >= 4f;
        }

        public static Rect ExpandRect(Rect r, float pad)
        {
            return new Rect(r.x - pad, r.y - pad, r.width + pad * 2f, r.height + pad * 2f);
        }

        public static Rect ClampSpotlightRect(Rect r, float vw, float vh)
        {
            float safeW = (IsFinite(vw) && vw >= 1f) ? vw : 1920f;
            float safeH = (IsFinite(vh) && vh >= 1f) ? vh : 1080f;

            float rawXMin = IsFinite(r.xMin) ? r.xMin : 2f;
            float rawYMin = IsFinite(r.yMin) ? r.yMin : 2f;
            float rawXMax = IsFinite(r.xMax) ? r.xMax : rawXMin + 6f;
            float rawYMax = IsFinite(r.yMax) ? r.yMax : rawYMin + 6f;
            if (rawXMax < rawXMin) { float tmp = rawXMin; rawXMin = rawXMax; rawXMax = tmp; }
            if (rawYMax < rawYMin) { float tmp = rawYMin; rawYMin = rawYMax; rawYMax = tmp; }

            float xMin;
            float xMax;
            if (safeW < 10f)
            {
                float marginX = safeW * 0.1f;
                float minSpanX = Mathf.Max(0.1f, safeW - marginX * 2f);
                xMin = Mathf.Clamp(rawXMin, marginX, Mathf.Max(marginX, safeW - marginX - minSpanX));
                xMax = Mathf.Clamp(rawXMax, xMin + minSpanX, safeW - marginX);
                if (xMax <= xMin) xMax = xMin + Mathf.Max(0.1f, minSpanX);
            }
            else
            {
                xMin = Mathf.Clamp(rawXMin, 2f, safeW - 8f);
                xMax = Mathf.Clamp(rawXMax, xMin + 6f, safeW - 2f);
            }

            float yMin;
            float yMax;
            if (safeH < 10f)
            {
                float marginY = safeH * 0.1f;
                float minSpanY = Mathf.Max(0.1f, safeH - marginY * 2f);
                yMin = Mathf.Clamp(rawYMin, marginY, Mathf.Max(marginY, safeH - marginY - minSpanY));
                yMax = Mathf.Clamp(rawYMax, yMin + minSpanY, safeH - marginY);
                if (yMax <= yMin) yMax = yMin + Mathf.Max(0.1f, minSpanY);
            }
            else
            {
                yMin = Mathf.Clamp(rawYMin, 2f, safeH - 8f);
                yMax = Mathf.Clamp(rawYMax, yMin + 6f, safeH - 2f);
            }

            return Rect.MinMaxRect(xMin, yMin, xMax, yMax);
        }

        private void ApplyCurtainRects(Rect hole, float vw, float vh)
        {
            SetCurtainsVisible(true);
            ApplyCurtainColors();

            // Top curtain: largura total acima do spotlight
            _scrimTop.style.left = 0f;
            _scrimTop.style.top = 0f;
            _scrimTop.style.width = vw;
            _scrimTop.style.height = Mathf.Max(0f, hole.yMin);

            // Bottom curtain: largura total abaixo do spotlight
            _scrimBottom.style.left = 0f;
            _scrimBottom.style.top = hole.yMax;
            _scrimBottom.style.width = vw;
            _scrimBottom.style.height = Mathf.Max(0f, vh - hole.yMax);

            // Left curtain: faixa entre yMin..yMax à esquerda
            _scrimLeft.style.left = 0f;
            _scrimLeft.style.top = hole.yMin;
            _scrimLeft.style.width = Mathf.Max(0f, hole.xMin);
            _scrimLeft.style.height = Mathf.Max(0f, hole.height);

            // Right curtain: faixa entre yMin..yMax à direita
            _scrimRight.style.left = hole.xMax;
            _scrimRight.style.top = hole.yMin;
            _scrimRight.style.width = Mathf.Max(0f, vw - hole.xMax);
            _scrimRight.style.height = Mathf.Max(0f, hole.height);
        }

        private Rect ResolveAvoidCardRect()
        {
            if (_hasAvoidCardRect)
                return _avoidCardRect;
            if (_calloutCard != null && _calloutCard.panel != null && _calloutCard.resolvedStyle.display != DisplayStyle.None)
            {
                Rect wb = _calloutCard.worldBound;
                if (!float.IsNaN(wb.width) && !float.IsNaN(wb.height) && wb.width > 10f && wb.height > 10f)
                {
                    Vector2 tl = this.WorldToLocal(new Vector2(wb.xMin, wb.yMin));
                    Vector2 br = this.WorldToLocal(new Vector2(wb.xMax, wb.yMax));
                    return Rect.MinMaxRect(tl.x, tl.y, br.x, br.y);
                }
                Rect lr = _calloutCard.layout;
                if (!float.IsNaN(lr.width) && lr.width > 10f && lr.height > 10f)
                    return lr;
            }
            return default;
        }

        private void UpdateAnimatedPointer(Rect hole, float vw, float vh)
        {
            if (_pointerHost == null) return;

            Rect avoidRect = ResolveAvoidCardRect();
            _lastPointerPlacement = ComputePointerPlacement(
                hole, avoidRect, vw, vh,
                pointerSize: DefaultPointerSize,
                edgeGap: PointerEdgeGap,
                viewportMargin: PointerViewportMargin,
                maxTravel: PointerMaxTravel);

            if (!_lastPointerPlacement.IsValid)
            {
                _pointerHost.style.display = DisplayStyle.None;
                _currentPointerRect = default;
                return;
            }

            _pointerHost.style.display = DisplayStyle.Flex;

            float t = Time.realtimeSinceStartup;
            float cycle = Mathf.Repeat(t / 1.35f, 1f);
            // Movimento suave de pulsação holográfica: aproxima do alvo (0..0.42) -> destaca (0.42..0.58) -> recua suave (0.58..1.0)
            float glide;
            if (cycle < 0.42f)
                glide = Mathf.SmoothStep(0f, 1f, cycle / 0.42f);
            else if (cycle < 0.58f)
                glide = 1f;
            else
                glide = 1f - Mathf.SmoothStep(0f, 1f, (cycle - 0.58f) / 0.42f);

            float nudge = Mathf.Clamp01(1f - (t - _nudgeTime) / 0.45f);
            float pullDist = Mathf.Clamp((1f - glide) * PointerMaxTravel + nudge * 3.5f * Mathf.Abs(Mathf.Sin(t * 24f)), 0f, PointerMaxTravel);

            float x = _lastPointerPlacement.Bounds.x + _lastPointerPlacement.PullbackDirection.x * pullDist;
            float y = _lastPointerPlacement.Bounds.y + _lastPointerPlacement.PullbackDirection.y * pullDist;
            x = Mathf.Clamp(x, PointerViewportMargin, vw - PointerViewportMargin - DefaultPointerSize);
            y = Mathf.Clamp(y, PointerViewportMargin, vh - PointerViewportMargin - DefaultPointerSize);

            Rect animatedRect = new Rect(x, y, DefaultPointerSize, DefaultPointerSize);
            Rect expandedAvoid = (avoidRect.width > 4f && avoidRect.height > 4f)
                ? ExpandRect(avoidRect, 8f)
                : default;
            // Trava final: impede o deslocamento animado de invadir o cartao de texto OU o alvo destacado.
            bool hitsCard = expandedAvoid.width > 4f && expandedAvoid.height > 4f && animatedRect.Overlaps(expandedAvoid);
            bool hitsHole = animatedRect.Overlaps(hole);
            if (hitsCard || hitsHole)
                animatedRect = _lastPointerPlacement.Bounds;

            _currentPointerRect = animatedRect;
            float sc = 1f + 0.06f * glide + 0.06f * nudge;
            _pointerHost.style.left = animatedRect.x;
            _pointerHost.style.top = animatedRect.y;
            _pointerHost.style.rotate = new Rotate(Angle.Degrees(_lastPointerPlacement.AngleDegrees));
            _pointerHost.style.scale = new Scale(new Vector3(sc, sc, 1f));
        }

        /// <summary>
        /// Posiciona o cartão compacto de explicação no quadrante oposto ao spotlight (direita, esquerda, abaixo ou acima),
        /// garantindo zero sobreposição sobre o objetivo destacado e mantendo-o dentro da tela.
        /// </summary>
        public static Rect ComputeBestCardPosition(Rect hole, float cardW, float cardH, float vw, float vh, float gap = 24f, float margin = 18f)
        {
            float safeVw = Mathf.Max(margin * 2f + 220f, vw);
            float safeVh = Mathf.Max(margin * 2f + 130f, vh);
            cardW = Mathf.Min(cardW, Mathf.Max(220f, safeVw - margin * 2f));
            cardH = Mathf.Min(cardH, Mathf.Max(130f, safeVh - margin * 2f));

            float spaceRight = safeVw - hole.xMax - margin - gap;
            float spaceLeft = hole.xMin - margin - gap;
            float spaceBottom = safeVh - hole.yMax - margin - gap;
            float spaceTop = hole.yMin - margin - gap;

            bool isWideTarget = hole.width > safeVw * 0.55f;

            // Escolhe o quadrante oposto mais espaçoso para estética equilibrada (sem sobrepor o alvo)
            bool rightFits = spaceRight >= cardW;
            bool leftFits = spaceLeft >= cardW;
            bool bottomFits = spaceBottom >= cardH;
            bool topFits = spaceTop >= cardH;

            float x, y;
            if (!isWideTarget && rightFits && (!leftFits || spaceRight >= spaceLeft))
            {
                x = hole.xMax + gap;
                y = Mathf.Clamp(hole.center.y - cardH * 0.5f, margin, safeVh - margin - cardH);
            }
            else if (!isWideTarget && leftFits)
            {
                x = hole.xMin - gap - cardW;
                y = Mathf.Clamp(hole.center.y - cardH * 0.5f, margin, safeVh - margin - cardH);
            }
            else if (bottomFits && (!topFits || spaceBottom >= spaceTop))
            {
                x = Mathf.Clamp(hole.center.x - cardW * 0.5f, margin, safeVw - margin - cardW);
                y = hole.yMax + gap;
            }
            else if (topFits)
            {
                x = Mathf.Clamp(hole.center.x - cardW * 0.5f, margin, safeVw - margin - cardW);
                y = hole.yMin - gap - cardH;
            }
            else if (rightFits && (!leftFits || spaceRight >= spaceLeft))
            {
                x = hole.xMax + gap;
                y = Mathf.Clamp(hole.center.y - cardH * 0.5f, margin, safeVh - margin - cardH);
            }
            else if (leftFits)
            {
                x = hole.xMin - gap - cardW;
                y = Mathf.Clamp(hole.center.y - cardH * 0.5f, margin, safeVh - margin - cardH);
            }
            else
            {
                // Alvo amplo (>55% largura, ex.: skill_tree_scroll) ou viewport compacta:
                // evita esmagar cardH abaixo de 200px quando houver faixa lateral utilizavel (>= 220px).
                float maxVertSpace = Mathf.Max(spaceTop, spaceBottom);
                float maxHorizSpace = Mathf.Max(spaceLeft, spaceRight);
                float minReadableVertH = Mathf.Min(cardH, 200f);

                if (isWideTarget || maxVertSpace >= maxHorizSpace)
                {
                    if (maxVertSpace >= minReadableVertH || (maxHorizSpace < 220f && maxVertSpace >= 96f))
                    {
                        cardH = Mathf.Min(cardH, maxVertSpace);
                        cardW = Mathf.Min(Mathf.Max(cardW, 560f), safeVw - margin * 2f);
                        x = Mathf.Clamp(hole.center.x - cardW * 0.5f, margin, safeVw - margin - cardW);
                        y = spaceTop >= spaceBottom
                            ? Mathf.Clamp(hole.yMin - gap - cardH, margin, safeVh - margin - cardH)
                            : Mathf.Clamp(hole.yMax + gap, margin, safeVh - margin - cardH);
                    }
                    else if (maxHorizSpace >= 220f)
                    {
                        cardW = Mathf.Min(cardW, maxHorizSpace);
                        x = spaceRight >= spaceLeft
                            ? Mathf.Clamp(hole.xMax + gap, margin, safeVw - margin - cardW)
                            : Mathf.Clamp(hole.xMin - gap - cardW, margin, safeVw - margin - cardW);
                        y = Mathf.Clamp(hole.center.y - cardH * 0.5f, margin, safeVh - margin - cardH);
                    }
                    else
                    {
                        // Último recurso quando nenhuma faixa externa comporta altura legível:
                        // ancora na borda vertical com maior folga sem sair da viewport.
                        x = Mathf.Clamp(hole.center.x - cardW * 0.5f, margin, safeVw - margin - cardW);
                        y = spaceTop >= spaceBottom ? margin : safeVh - margin - cardH;
                    }
                }
                else
                {
                    if (maxHorizSpace >= 220f)
                    {
                        cardW = Mathf.Min(cardW, maxHorizSpace);
                        x = spaceRight >= spaceLeft
                            ? Mathf.Clamp(hole.xMax + gap, margin, safeVw - margin - cardW)
                            : Mathf.Clamp(hole.xMin - gap - cardW, margin, safeVw - margin - cardW);
                        y = Mathf.Clamp(hole.center.y - cardH * 0.5f, margin, safeVh - margin - cardH);
                    }
                    else
                    {
                        x = spaceRight >= spaceLeft ? safeVw - margin - cardW : margin;
                        y = Mathf.Clamp(hole.yMin > safeVh * 0.5f ? margin : safeVh - margin - cardH, margin, safeVh - margin - cardH);
                    }
                }
            }

            x = Mathf.Clamp(x, margin, Mathf.Max(margin, safeVw - margin - cardW));
            y = Mathf.Clamp(y, margin, Mathf.Max(margin, safeVh - margin - cardH));
            return new Rect(x, y, cardW, cardH);
        }

        private void CenterCalloutCard(float vw, float vh)
        {
            if (_calloutCard == null) return;
            float safeVw = Mathf.Max(260f, vw);
            float safeVh = Mathf.Max(220f, vh);
            float cardW = Mathf.Min(_calloutPreferredWidth, Mathf.Max(220f, safeVw - 36f));
            float layoutH = _calloutCard.layout.height;
            if (float.IsNaN(layoutH) || layoutH < 90f) layoutH = 240f;
            float safeViewportMaxH = Mathf.Max(180f, safeVh - 32f);
            float cardH = Mathf.Min(layoutH, safeViewportMaxH);

            float x = Mathf.Max(18f, (safeVw - cardW) * 0.5f);
            float y = Mathf.Max(18f, (safeVh - cardH) * 0.5f);
            Rect centered = new Rect(x, y, cardW, cardH);

            _calloutCard.style.position = Position.Absolute;
            _calloutCard.style.left = centered.x;
            _calloutCard.style.top = centered.y;
            _calloutCard.style.width = centered.width;
            _calloutCard.style.maxHeight = ResolveRestoredCalloutMaxHeight(safeViewportMaxH);
            ResetCalloutConstraintState();
            SetAvoidCardRect(centered);
        }

        private void PositionCalloutCard(Rect hole, float vw, float vh)
        {
            float cardW = _calloutPreferredWidth;
            float layoutH = _calloutCard.layout.height;
            if (float.IsNaN(layoutH) || layoutH < 90f) layoutH = 240f;

            float safeViewportMaxH = Mathf.Max(180f, vh - 32f);
            bool sameContext = _calloutHeightConstrained
                && IsSameCalloutConstraintContext(hole, vw, vh, cardW);
            // Enquanto o alvo/viewport/largura forem os mesmos de um clamp ativo, testa acima do limite aplicado
            // para nao confundir a propria altura ja reduzida com "espaco livre" e restaurar maxHeight em loop.
            float probeH = sameContext
                ? Mathf.Max(layoutH, _calloutLastAppliedMaxHeight + 2f)
                : layoutH;

            Rect cardRect = ComputeBestCardPosition(hole, cardW, probeH, vw, vh);
            _calloutCard.style.position = Position.Absolute;
            _calloutCard.style.left = cardRect.x;
            _calloutCard.style.top = cardRect.y;
            _calloutCard.style.width = cardRect.width;
            if (cardRect.height < probeH - 1f)
            {
                float clampedMaxH = Mathf.Min(cardRect.height, safeViewportMaxH);
                _calloutCard.style.maxHeight = new StyleLength(clampedMaxH);
                _calloutHeightConstrained = true;
                _calloutLastAppliedMaxHeight = clampedMaxH;
                _calloutConstraintHole = hole;
                _calloutConstraintViewport = new Vector2(vw, vh);
                _calloutConstraintPreferredWidth = cardW;
            }
            else
            {
                _calloutCard.style.maxHeight = ResolveRestoredCalloutMaxHeight(safeViewportMaxH);
                ResetCalloutConstraintState();
            }
            SetAvoidCardRect(cardRect);
        }

        private bool IsSameCalloutConstraintContext(Rect hole, float vw, float vh, float preferredWidth)
        {
            return Mathf.Abs(_calloutConstraintHole.x - hole.x) < 1f
                && Mathf.Abs(_calloutConstraintHole.y - hole.y) < 1f
                && Mathf.Abs(_calloutConstraintHole.width - hole.width) < 1f
                && Mathf.Abs(_calloutConstraintHole.height - hole.height) < 1f
                && Mathf.Abs(_calloutConstraintViewport.x - vw) < 1f
                && Mathf.Abs(_calloutConstraintViewport.y - vh) < 1f
                && Mathf.Abs(_calloutConstraintPreferredWidth - preferredWidth) < 1f;
        }

        private void ResetCalloutConstraintState()
        {
            _calloutHeightConstrained = false;
            _calloutLastAppliedMaxHeight = -1f;
            _calloutConstraintHole = default;
            _calloutConstraintViewport = default;
            _calloutConstraintPreferredWidth = 0f;
        }

        private StyleLength ResolveRestoredCalloutMaxHeight(float safeViewportMaxH)
        {
            if (_calloutOriginalMaxHeight.keyword == StyleKeyword.Null)
                return new StyleLength(StyleKeyword.Null);
            if (_calloutOriginalMaxHeight.keyword == StyleKeyword.Auto)
                return new StyleLength(StyleKeyword.Auto);
            if (_calloutOriginalMaxHeight.keyword == StyleKeyword.None)
                return new StyleLength(StyleKeyword.None);
            if (_calloutOriginalMaxHeight.keyword == StyleKeyword.Undefined && _calloutOriginalMaxHeight.value.value > 0f)
            {
                if (_calloutOriginalMaxHeight.value.unit == LengthUnit.Pixel)
                    return new StyleLength(Mathf.Min(_calloutOriginalMaxHeight.value.value, safeViewportMaxH));
                return _calloutOriginalMaxHeight;
            }
            return new StyleLength(safeViewportMaxH);
        }

        private void PaintSpotlightFx(MeshGenerationContext ctx)
        {
            if (!_hasSpotlight || !_rectInitialized) return;
            var p = ctx.painter2D;
            float vw = layout.width;
            float vh = layout.height;
            if (vw < 10f || vh < 10f) return;

            Rect hole = _currentRect;
            float t = Time.realtimeSinceStartup;
            float breathe = 0.5f + 0.5f * Mathf.Sin(t * 2.8f);
            float nudge = Mathf.Clamp01(1f - (t - _nudgeTime) / 0.5f);
            float success = Mathf.Clamp01(1f - (t - _successTime) / 0.55f);

            Color activeAccent = success > 0.01f
                ? Color.Lerp(_accent, new Color(0.24f, 0.92f, 0.68f, 1f), success)
                : _accent;

            // 1. Vinheta vetorial complementar somente quando o shader GPU não está ativo (fallback EditMode)
            if (!_gpuBlurActive)
            {
                const int featherLayers = 6;
                for (int i = 0; i < featherLayers; i++)
                {
                    float k = (i + 1f) / featherLayers;
                    float expand = 2f + k * 24f;
                    float a = _dimAlpha * 0.20f * (1f - k * 0.72f);
                    Rect fr = new Rect(hole.x - expand * 0.35f, hole.y - expand * 0.35f, hole.width + expand * 0.7f, hole.height + expand * 0.7f);
                    p.strokeColor = new Color(0.01f, 0.01f, 0.01f, a);
                    p.lineWidth = 4f + k * 10f;
                    p.lineJoin = LineJoin.Round;
                    StrokeRect(p, fr);
                }

                for (int g = 3; g >= 1; g--)
                {
                    float gw = 2.5f + g * 3.2f + nudge * 4f;
                    float ga = (0.055f + 0.035f * breathe + 0.14f * nudge) * (1f - (g - 1f) * 0.28f);
                    p.strokeColor = CosmicTheme.WithAlpha(activeAccent, ga);
                    p.lineWidth = gw;
                    p.lineJoin = LineJoin.Round;
                    StrokeRect(p, hole);
                }

                p.strokeColor = CosmicTheme.WithAlpha(Color.Lerp(activeAccent, Color.white, 0.18f + 0.25f * nudge), 0.90f + 0.10f * breathe);
                p.lineWidth = 1.8f;
                p.lineJoin = LineJoin.Round;
                StrokeRect(p, hole);
            }

            // 2. Cantoneiras Anunnaki animadas (mira AAA dourada ao redor do recorte nítido)
            float bOff = 5.5f + (1f - breathe) * 3.2f + nudge * 3f;
            float arm = Mathf.Clamp(Mathf.Min(hole.width, hole.height) * 0.22f, 14f, 28f);
            p.strokeColor = CosmicTheme.WithAlpha(Color.Lerp(activeAccent, Color.white, 0.24f), 0.94f);
            p.lineWidth = 2.6f;
            p.lineCap = LineCap.Round;
            DrawCornerBrackets(p, new Rect(hole.x - bOff, hole.y - bOff, hole.width + bOff * 2f, hole.height + bOff * 2f), arm);

            // 3. Onda expansiva luminosa na borda apontada pelo beacon (somente com posicionamento valido)
            if (_lastPointerPlacement.IsValid)
            {
                Vector2 tip = _lastPointerPlacement.TipPoint;
                if (tip.sqrMagnitude > 1f)
                {
                    float cycle = Mathf.Repeat(t / 1.35f, 1f);
                    if (cycle >= 0.40f && cycle <= 0.94f)
                    {
                        float rk = (cycle - 0.40f) / 0.54f;
                        float radius = 5f + rk * 22f;
                        float alpha = (1f - rk) * (1f - rk) * 0.62f;
                        p.strokeColor = CosmicTheme.WithAlpha(_accentSecondary, alpha);
                        p.lineWidth = 2.0f * (1f - rk * 0.5f);
                        p.BeginPath();
                        p.Arc(tip, radius, 0f, 360f);
                        p.Stroke();

                        if (rk < 0.65f)
                        {
                            float r2 = 3f + (rk / 0.65f) * 12f;
                            p.strokeColor = CosmicTheme.WithAlpha(activeAccent, (1f - rk / 0.65f) * 0.55f);
                            p.lineWidth = 1.4f;
                            p.BeginPath();
                            p.Arc(tip, r2, 0f, 360f);
                            p.Stroke();
                        }
                    }
                }
            }

            // 4. Pulso verde-dourado de conclusão da prática
            if (success > 0.01f)
            {
                float exp = (1f - success) * 28f;
                Rect sr = new Rect(hole.x - exp, hole.y - exp, hole.width + exp * 2f, hole.height + exp * 2f);
                p.strokeColor = new Color(0.24f, 0.94f, 0.68f, success * 0.76f);
                p.lineWidth = 2.6f * success;
                StrokeRect(p, sr);
            }

            // 5. Linha-guia energética elegante conectando o cartão de explicação ao alvo destacado
            if (_lastPointerPlacement.IsValid)
            {
                Rect cardBounds = ResolveAvoidCardRect();
                if (cardBounds.width > 20f && cardBounds.height > 20f)
                {
                    Vector2 from = ClosestPointOnRectBorder(cardBounds, hole.center);
                    Vector2 to = ClosestPointOnRectBorder(hole, cardBounds.center);
                    if (Vector2.Distance(from, to) > 16f)
                    {
                        p.strokeColor = CosmicTheme.WithAlpha(activeAccent, 0.48f);
                        p.lineWidth = 1.6f;
                        p.lineCap = LineCap.Round;
                        p.BeginPath();
                        p.MoveTo(from);
                        p.LineTo(to);
                        p.Stroke();

                        p.fillColor = CosmicTheme.WithAlpha(Color.Lerp(_accentSecondary, Color.white, 0.35f), 0.92f);
                        p.BeginPath();
                        p.Arc(to, 4.0f, 0f, 360f);
                        p.Fill();
                    }
                }
            }
        }

        /// <summary>Fallback vetorial holográfico (chevron obsidiana-dourado apontando para a direita, 0°) se a textura não carregar.</summary>
        private static void PaintVectorBeaconArrow(MeshGenerationContext ctx)
        {
            var p = ctx.painter2D;
            var r = ctx.visualElement.contentRect;
            float w = Mathf.Max(20f, r.width);
            float h = Mathf.Max(20f, r.height);
            float cy = h * 0.5f;
            Color champagneGold = new Color(0.96f, 0.82f, 0.44f, 1f);

            // Sombra obsidiana sutil
            p.fillColor = new Color(0.02f, 0.02f, 0.02f, 0.72f);
            p.BeginPath();
            p.MoveTo(new Vector2(w * 0.94f, cy + 2f));
            p.LineTo(new Vector2(w * 0.46f, h * 0.16f + 2f));
            p.LineTo(new Vector2(w * 0.56f, cy + 2f));
            p.LineTo(new Vector2(w * 0.46f, h * 0.84f + 2f));
            p.ClosePath();
            p.Fill();

            // Seta principal dourada
            p.fillColor = TutorialAaaTheme.GoldBright;
            p.strokeColor = champagneGold;
            p.lineWidth = 1.8f;
            p.lineJoin = LineJoin.Round;
            p.BeginPath();
            p.MoveTo(new Vector2(w * 0.92f, cy));
            p.LineTo(new Vector2(w * 0.44f, h * 0.15f));
            p.LineTo(new Vector2(w * 0.55f, cy));
            p.LineTo(new Vector2(w * 0.44f, h * 0.85f));
            p.ClosePath();
            p.Fill();
            p.Stroke();

            // Núcleo champanhe-dourado
            p.fillColor = champagneGold;
            p.BeginPath();
            p.MoveTo(new Vector2(w * 0.72f, cy));
            p.LineTo(new Vector2(w * 0.56f, cy - h * 0.14f));
            p.LineTo(new Vector2(w * 0.40f, cy));
            p.LineTo(new Vector2(w * 0.56f, cy + h * 0.14f));
            p.ClosePath();
            p.Fill();
        }

        private static void StrokeRect(Painter2D p, Rect r)
        {
            p.BeginPath();
            p.MoveTo(new Vector2(r.xMin, r.yMin));
            p.LineTo(new Vector2(r.xMax, r.yMin));
            p.LineTo(new Vector2(r.xMax, r.yMax));
            p.LineTo(new Vector2(r.xMin, r.yMax));
            p.ClosePath();
            p.Stroke();
        }

        private static void DrawCornerBrackets(Painter2D p, Rect r, float arm)
        {
            // Top-Left
            p.BeginPath();
            p.MoveTo(new Vector2(r.xMin, r.yMin + arm));
            p.LineTo(new Vector2(r.xMin, r.yMin));
            p.LineTo(new Vector2(r.xMin + arm, r.yMin));
            p.Stroke();
            // Top-Right
            p.BeginPath();
            p.MoveTo(new Vector2(r.xMax - arm, r.yMin));
            p.LineTo(new Vector2(r.xMax, r.yMin));
            p.LineTo(new Vector2(r.xMax, r.yMin + arm));
            p.Stroke();
            // Bottom-Right
            p.BeginPath();
            p.MoveTo(new Vector2(r.xMax, r.yMax - arm));
            p.LineTo(new Vector2(r.xMax, r.yMax));
            p.LineTo(new Vector2(r.xMax - arm, r.yMax));
            p.Stroke();
            // Bottom-Left
            p.BeginPath();
            p.MoveTo(new Vector2(r.xMin + arm, r.yMax));
            p.LineTo(new Vector2(r.xMin, r.yMax));
            p.LineTo(new Vector2(r.xMin, r.yMax - arm));
            p.Stroke();
        }

        private static Vector2 ClosestPointOnRectBorder(Rect r, Vector2 toward)
        {
            Vector2 c = r.center;
            Vector2 d = toward - c;
            if (d.sqrMagnitude < 0.001f) return c;
            float hw = r.width * 0.5f;
            float hh = r.height * 0.5f;
            float tx = Mathf.Abs(d.x) > 0.001f ? hw / Mathf.Abs(d.x) : float.MaxValue;
            float ty = Mathf.Abs(d.y) > 0.001f ? hh / Mathf.Abs(d.y) : float.MaxValue;
            float t = Mathf.Min(tx, ty);
            return c + d * t;
        }
    }
}
