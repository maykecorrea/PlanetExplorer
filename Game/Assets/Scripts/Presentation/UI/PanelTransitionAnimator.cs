using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityEngine;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Transições de abertura e fechamento dos painéis exclusivos (UI Toolkit), usadas pelo <see cref="UIThemeAndPanelManager"/>.
    /// - ABRIR: fade (0→1) + zoom 0,965→1 + subida de 12 px, 0,20 s ease-out.
    /// - FECHAR: fade (1→0) + zoom 1→0,975, 0,14 s ease-in.
    /// - O fade vai no painel (overlay/backdrop); o zoom e a subida vão na "janela" (<see cref="ResolveZoomTarget"/>): evita
    ///   encolher um fundo de tela cheia e deixar bordas aparecendo. Sem janela identificável o painel só faz fade.
    /// - Instantâneo no EditMode, no modo leve (PD_LOWSPEC / -pd-lowspec) e quando o painel não está num UIDocument.
    /// - Estado lógico em <see cref="PanelVisibilityState"/>: durante o fechamento o painel já conta como FECHADO (ActivePanel muda
    ///   na hora) e o input fica bloqueado por um bloqueador de ponteiro transparente + perda de foco do teclado/gamepad.
    /// - Reabrir no meio do fechamento cancela a saída (token) e volta ao visível a partir dos valores atuais, sem salto.
    /// </summary>
    public static class PanelTransitionAnimator
    {
        public const float OpenSeconds = 0.20f;
        public const float CloseSeconds = 0.14f;
        public const float StartScale = 0.965f;
        public const float CloseEndScale = 0.975f;
        public const float StartOffsetY = 12f;
        public const string OpeningClass = "pd-panel-opening";
        public const string ClosingClass = "pd-panel-closing";
        public const string ClosingBlockerName = "pd-closing-input-blocker";

        private sealed class PanelAnimState
        {
            public readonly PanelVisibilityState Visibility = new PanelVisibilityState();
            public VisualElement ZoomTarget;     // definido por CreateModalShell (ou nulo = descobrir)
            public VisualElement AppliedTarget;  // quem recebeu estilos inline (para limpar depois)
            public VisualElement Blocker;
        }

        // Weak: não prende painéis destruídos (o projeto roda com domain reload desligado).
        private static readonly ConditionalWeakTable<VisualElement, PanelAnimState> States =
            new ConditionalWeakTable<VisualElement, PanelAnimState>();

        private static PanelAnimState GetState(VisualElement el) => States.GetValue(el, _ => new PanelAnimState());

        /// <summary>Regra pura (testável): anima só em Play, fora do modo leve e quando o painel estava escondido.</summary>
        public static bool ShouldAnimate(bool isPlaying, bool lowSpec, bool wasHidden)
        {
            return isPlaying && !lowSpec && wasHidden;
        }

        /// <summary>Mesma regra para fechar: só anima se estava realmente visível.</summary>
        public static bool ShouldAnimateClose(bool isPlaying, bool lowSpec, bool wasVisible, bool hasPanel)
        {
            return isPlaying && !lowSpec && wasVisible && hasPanel;
        }

        /// <summary>Fase lógica atual do painel (Hidden para painéis nunca abertos).</summary>
        public static PanelPhase GetPhase(VisualElement el)
        {
            if (el == null) return PanelPhase.Hidden;
            return GetState(el).Visibility.Phase;
        }

        /// <summary>Define qual elemento recebe zoom/subida (usado por PDDesignSystem.CreateModalShell: a janela dentro do backdrop).</summary>
        public static void SetZoomTarget(VisualElement panelRoot, VisualElement target)
        {
            if (panelRoot == null) return;
            GetState(panelRoot).ZoomTarget = target;
        }

        /// <summary>Zoom/subida: alvo explícito, senão o 1º filho com classe pd-glass/pd-panel, senão nulo (só fade).</summary>
        public static VisualElement ResolveZoomTarget(VisualElement panelRoot)
        {
            if (panelRoot == null) return null;
            return ResolveZoomTarget(panelRoot, GetState(panelRoot));
        }

        private static VisualElement ResolveZoomTarget(VisualElement root, PanelAnimState st)
        {
            if (st.ZoomTarget != null && st.ZoomTarget != root) return st.ZoomTarget;
            foreach (var child in root.Children())
            {
                if (child.name == ClosingBlockerName) continue;
                if (child.ClassListContains("pd-glass") || child.ClassListContains("pd-panel")) return child;
            }
            return null;
        }

        // ------------------------------------------------------------------ ABRIR

        /// <summary>Mostra o painel (display Flex) com a animação de abertura. Chamar no lugar de mexer em style.display.</summary>
        public static void Show(VisualElement el)
        {
            if (el == null) return;
            var st = GetState(el);
            var prev = st.Visibility.BeginOpen();
            el.style.display = DisplayStyle.Flex;
            if (prev == PanelPhase.Open) return; // já aberto (ex.: Open(tab) de novo): não pisca nem reinicia

            bool animate = ShouldAnimate(Application.isPlaying, PerformanceProfile.IsLowSpec, true);
            if (prev == PanelPhase.Closing)
            {
                // Reaberto no meio do fechamento: desbloqueia e volta ao visível a partir dos valores atuais
                EndClosingVisuals(el, st);
                if (animate) AnimateToVisible(el, st);
                else ClearInline(el, st);
                return;
            }

            if (!animate)
            {
                ClearInline(el, st);
                return;
            }
            BeginEntrance(el, st);
        }

        private static void BeginEntrance(VisualElement el, PanelAnimState st)
        {
            var target = ResolveZoomTarget(el, st);
            st.AppliedTarget = target;

            // Estado inicial aplicado sem transição
            el.AddToClassList(OpeningClass);
            SetZeroTransition(el);
            SetZeroTransition(target);
            el.style.opacity = 0f;
            if (target != null)
            {
                target.style.scale = new StyleScale(new Scale(new Vector2(StartScale, StartScale)));
                target.style.translate = new StyleTranslate(new Translate(new Length(0f), new Length(StartOffsetY)));
            }

            el.UnregisterCallback<GeometryChangedEvent>(OnFirstLayout);
            el.RegisterCallback<GeometryChangedEvent>(OnFirstLayout);
            el.schedule.Execute(() => FinishEntrance(el)).ExecuteLater(80);
        }

        private static void OnFirstLayout(GeometryChangedEvent evt)
        {
            var el = evt.target as VisualElement;
            if (el == null) return;
            el.UnregisterCallback<GeometryChangedEvent>(OnFirstLayout);
            FinishEntrance(el);
        }

        private static void FinishEntrance(VisualElement el)
        {
            if (el == null || !el.ClassListContains(OpeningClass)) return;
            el.RemoveFromClassList(OpeningClass);
            el.UnregisterCallback<GeometryChangedEvent>(OnFirstLayout);
            AnimateToVisible(el, GetState(el));
        }

        private static void AnimateToVisible(VisualElement el, PanelAnimState st)
        {
            var target = st.AppliedTarget ?? ResolveZoomTarget(el, st);
            st.AppliedTarget = target;
            SetTransitions(el, target, OpenSeconds, closing: false);
            el.style.opacity = 1f;
            if (target != null)
            {
                target.style.scale = new StyleScale(new Scale(Vector2.one));
                target.style.translate = new StyleTranslate(new Translate(new Length(0f), new Length(0f)));
            }
        }

        // ------------------------------------------------------------------ FECHAR

        /// <summary>
        /// Fecha o painel. O estado lógico vira "fechado" imediatamente. Com <paramref name="animate"/> (e fora do modo leve/EditMode)
        /// o painel faz fade + zoom 1→0,975 em 0,14 s, bloqueado para input, e só então recebe display None.
        /// </summary>
        public static void Hide(VisualElement el, bool animate = true)
        {
            if (el == null) return;
            var st = GetState(el);
            var before = st.Visibility.Phase;
            if (before == PanelPhase.Hidden)
            {
                el.style.display = DisplayStyle.None;
                return;
            }

            bool anim = animate && ShouldAnimateClose(Application.isPlaying, PerformanceProfile.IsLowSpec,
                before != PanelPhase.Hidden, el.panel != null);
            int token = st.Visibility.BeginClose(anim);
            if (before == PanelPhase.Closing && anim) return; // já fechando: segue a animação em curso

            // Cancela a entrada se ainda estava abrindo
            el.RemoveFromClassList(OpeningClass);
            el.UnregisterCallback<GeometryChangedEvent>(OnFirstLayout);

            if (token < 0)
            {
                FinishHidden(el, st);
                return;
            }

            el.AddToClassList(ClosingClass);
            BlockInput(el, st);

            var target = st.AppliedTarget ?? ResolveZoomTarget(el, st);
            st.AppliedTarget = target;
            SetTransitions(el, target, CloseSeconds, closing: true);
            el.style.opacity = 0f;
            if (target != null)
                target.style.scale = new StyleScale(new Scale(new Vector2(CloseEndScale, CloseEndScale)));

            el.schedule.Execute(() =>
            {
                if (st.Visibility.CompleteClose(token)) FinishHidden(el, st);
            }).ExecuteLater((long)(CloseSeconds * 1000f) + 40L);
        }

        /// <summary>Esconde na hora, sem animação, e zera o estado (RegisterPanel, troca direta de painel).</summary>
        public static void ForceHidden(VisualElement el)
        {
            if (el == null) return;
            var st = GetState(el);
            st.Visibility.ForceHidden();
            el.RemoveFromClassList(OpeningClass);
            el.UnregisterCallback<GeometryChangedEvent>(OnFirstLayout);
            FinishHidden(el, st);
        }

        private static void FinishHidden(VisualElement el, PanelAnimState st)
        {
            el.style.display = DisplayStyle.None;
            EndClosingVisuals(el, st);
            ClearInline(el, st);
        }

        private static void BlockInput(VisualElement el, PanelAnimState st)
        {
            // Bloqueador transparente por cima de tudo: engole cliques/hover/scroll enquanto fecha (PickingMode.Position).
            if (st.Blocker == null)
            {
                var b = new VisualElement { name = ClosingBlockerName, pickingMode = PickingMode.Position };
                b.style.position = Position.Absolute;
                b.style.left = 0;
                b.style.top = 0;
                b.style.right = 0;
                b.style.bottom = 0;
                st.Blocker = b;
            }
            if (st.Blocker.parent != el) el.Add(st.Blocker);
            st.Blocker.BringToFront();

            // Teclado/gamepad (navegação) só chega ao elemento focado: tira o foco de dentro do painel.
            var fc = el.panel?.focusController;
            if (fc != null && fc.focusedElement is VisualElement fe && el.Contains(fe))
                fe.Blur();
        }

        private static void EndClosingVisuals(VisualElement el, PanelAnimState st)
        {
            el.RemoveFromClassList(ClosingClass);
            if (st.Blocker != null)
            {
                st.Blocker.RemoveFromHierarchy();
                st.Blocker = null;
            }
        }

        // ------------------------------------------------------------------ estilos

        private static void SetZeroTransition(VisualElement e)
        {
            if (e == null) return;
            e.style.transitionDuration = new List<TimeValue> { new TimeValue(0f, TimeUnit.Second) };
        }

        private static void SetTransitions(VisualElement root, VisualElement target, float seconds, bool closing)
        {
            root.style.transitionProperty = new List<StylePropertyName> { new StylePropertyName("opacity") };
            root.style.transitionDuration = new List<TimeValue> { new TimeValue(closing ? seconds : seconds * 0.8f, TimeUnit.Second) };
            root.style.transitionTimingFunction = new List<EasingFunction>
            {
                new EasingFunction(closing ? EasingMode.Linear : EasingMode.EaseOut)
            };

            if (target == null) return;
            target.style.transitionProperty = new List<StylePropertyName>
            {
                new StylePropertyName("scale"),
                new StylePropertyName("translate")
            };
            target.style.transitionDuration = new List<TimeValue>
            {
                new TimeValue(seconds, TimeUnit.Second),
                new TimeValue(seconds, TimeUnit.Second)
            };
            var ease = closing ? EasingMode.EaseIn : EasingMode.EaseOutCubic;
            target.style.transitionTimingFunction = new List<EasingFunction>
            {
                new EasingFunction(ease),
                new EasingFunction(ease)
            };
        }

        private static void ClearInline(VisualElement el, PanelAnimState st)
        {
            el.RemoveFromClassList(OpeningClass);
            el.UnregisterCallback<GeometryChangedEvent>(OnFirstLayout);
            ClearStyles(el, clearOpacity: true, clearZoom: false);
            ClearStyles(st.AppliedTarget, clearOpacity: false, clearZoom: true);
            var resolved = ResolveZoomTarget(el, st);
            if (resolved != st.AppliedTarget) ClearStyles(resolved, clearOpacity: false, clearZoom: true);
            st.AppliedTarget = null;
        }

        private static void ClearStyles(VisualElement e, bool clearOpacity, bool clearZoom)
        {
            if (e == null) return;
            if (clearOpacity) e.style.opacity = new StyleFloat(StyleKeyword.Null);
            if (clearZoom)
            {
                e.style.scale = new StyleScale(StyleKeyword.Null);
                e.style.translate = new StyleTranslate(StyleKeyword.Null);
            }
            e.style.transitionProperty = new StyleList<StylePropertyName>(StyleKeyword.Null);
            e.style.transitionDuration = new StyleList<TimeValue>(StyleKeyword.Null);
            e.style.transitionTimingFunction = new StyleList<EasingFunction>(StyleKeyword.Null);
        }
    }
}
