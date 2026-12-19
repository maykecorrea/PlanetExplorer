using System.Collections.Generic;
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
        /// <summary>Marca o filho que recebe zoom/subida (config guardada no próprio elemento, sobrevive à limpeza do estado).</summary>
        public const string ZoomTargetClass = "pd-zoom-target";
        /// <summary>Marca um elemento que faz zoom/subida nele mesmo (gavetas e cartões soltos, sem janela interna).</summary>
        public const string ZoomSelfClass = "pd-zoom-self";
        private const int PruneThreshold = 32;

        private sealed class PanelAnimState
        {
            public readonly PanelVisibilityState Visibility = new PanelVisibilityState();
            public VisualElement AppliedTarget;  // quem recebeu estilos inline (para limpar depois)
            public VisualElement Blocker;
        }

        // Dicionário comum (sem ConditionalWeakTable). Limpeza: o estado sai quando o elemento sai do painel já escondido
        // (OnDetach) e, ao crescer, PruneDetached() remove entradas de elementos soltos que não estão abertos.
        // Toda a configuração (alvo de zoom) vive em classes USS no elemento, então recriar o estado não perde nada.
        private static readonly Dictionary<VisualElement, PanelAnimState> States = new Dictionary<VisualElement, PanelAnimState>();

        /// <summary>Quantos painéis têm estado rastreado (para testes e diagnóstico).</summary>
        public static int TrackedCount => States.Count;

        private static PanelAnimState GetState(VisualElement el)
        {
            if (States.TryGetValue(el, out var st)) return st;
            if (States.Count >= PruneThreshold) PruneDetached();
            st = new PanelAnimState();
            States[el] = st;
            el.RegisterCallback<DetachFromPanelEvent>(OnDetach);
            return st;
        }

        private static void OnDetach(DetachFromPanelEvent evt)
        {
            var el = evt.target as VisualElement;
            if (el == null) return;
            if (States.TryGetValue(el, out var st) && st.Visibility.Phase == PanelPhase.Hidden)
            {
                States.Remove(el);
                el.UnregisterCallback<DetachFromPanelEvent>(OnDetach);
            }
        }

        /// <summary>Remove estados de elementos fora de qualquer painel que não estão abertos. Devolve quantos saíram.</summary>
        public static int PruneDetached()
        {
            List<VisualElement> dead = null;
            foreach (var kv in States)
            {
                if (kv.Key == null || (kv.Key.panel == null && kv.Value.Visibility.Phase != PanelPhase.Open))
                    (dead ?? (dead = new List<VisualElement>())).Add(kv.Key);
            }
            if (dead == null) return 0;
            for (int i = 0; i < dead.Count; i++)
            {
                if (dead[i] != null) dead[i].UnregisterCallback<DetachFromPanelEvent>(OnDetach);
                States.Remove(dead[i]);
            }
            return dead.Count;
        }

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
            return States.TryGetValue(el, out var st) ? st.Visibility.Phase : PanelPhase.Hidden;
        }

        /// <summary>Aberto logicamente (fechando já não conta).</summary>
        public static bool IsLogicalOpen(VisualElement el) => GetPhase(el) == PanelPhase.Open;

        /// <summary>Na tela: aberto OU ainda fazendo a animação de saída. Use para liberar input de jogo só depois que sumiu.</summary>
        public static bool IsVisibleOrClosing(VisualElement el) => GetPhase(el) != PanelPhase.Hidden;

        /// <summary>Define qual filho recebe zoom/subida (usado por PDDesignSystem.CreateModalShell: a janela dentro do backdrop).</summary>
        public static void SetZoomTarget(VisualElement panelRoot, VisualElement target)
        {
            if (panelRoot == null || target == null) return;
            if (target == panelRoot) { SetSelfZoom(panelRoot); return; }
            target.AddToClassList(ZoomTargetClass);
        }

        /// <summary>O próprio elemento faz zoom/subida (gavetas e cartões soltos).</summary>
        public static void SetSelfZoom(VisualElement el)
        {
            if (el != null) el.AddToClassList(ZoomSelfClass);
        }

        /// <summary>Zoom/subida: o próprio elemento (pd-zoom-self), o filho pd-zoom-target, o 1º filho pd-glass/pd-panel, senão nulo (só fade).</summary>
        public static VisualElement ResolveZoomTarget(VisualElement panelRoot)
        {
            if (panelRoot == null) return null;
            if (panelRoot.ClassListContains(ZoomSelfClass)) return panelRoot;
            VisualElement fallback = null;
            foreach (var child in panelRoot.Children())
            {
                if (child.name == ClosingBlockerName) continue;
                if (child.ClassListContains(ZoomTargetClass)) return child;
                if (fallback == null && (child.ClassListContains("pd-glass") || child.ClassListContains("pd-panel")))
                    fallback = child;
            }
            return fallback;
        }

        private static VisualElement ResolveZoomTarget(VisualElement root, PanelAnimState st) => ResolveZoomTarget(root);

        // ------------------------------------------------------------------ ABRIR

        /// <summary>Mostra o painel (display Flex) com a animação de abertura. Chamar no lugar de mexer em style.display.</summary>
        public static void Show(VisualElement el)
        {
            if (el == null) return;
            var st = GetState(el);
            var prev = st.Visibility.BeginOpen();
            el.style.display = DisplayStyle.Flex;
            if (prev == PanelPhase.Open) return; // já aberto (ex.: Open(tab) de novo): não pisca nem reinicia
            PlanetDiscover.Presentation.Audio.SfxBus.RaisePanel(el.name, true); // som de abrir (SfxEventRouter)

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
            if (animate && before == PanelPhase.Open) PlanetDiscover.Presentation.Audio.SfxBus.RaisePanel(el.name, false); // som de fechar (troca instantânea não toca)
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
            var fadeEase = new EasingFunction(closing ? EasingMode.Linear : EasingMode.EaseOut);
            var fadeTime = new TimeValue(closing ? seconds : seconds * 0.8f, TimeUnit.Second);
            var zoomEase = new EasingFunction(closing ? EasingMode.EaseIn : EasingMode.EaseOutCubic);
            var zoomTime = new TimeValue(seconds, TimeUnit.Second);

            if (target == root)
            {
                // Zoom no próprio elemento: uma única lista com opacity + scale + translate (inline sobrescreve, não soma)
                root.style.transitionProperty = new List<StylePropertyName>
                {
                    new StylePropertyName("opacity"), new StylePropertyName("scale"), new StylePropertyName("translate")
                };
                root.style.transitionDuration = new List<TimeValue> { fadeTime, zoomTime, zoomTime };
                root.style.transitionTimingFunction = new List<EasingFunction> { fadeEase, zoomEase, zoomEase };
                return;
            }

            root.style.transitionProperty = new List<StylePropertyName> { new StylePropertyName("opacity") };
            root.style.transitionDuration = new List<TimeValue> { fadeTime };
            root.style.transitionTimingFunction = new List<EasingFunction> { fadeEase };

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

    /// <summary>Curvas puras de interpolação compartilhadas por banners e transições UI Toolkit.</summary>
    public static class PanelEasing
    {
        public static float Clamp01(float t) => float.IsNaN(t) || t <= 0f ? 0f : (t >= 1f ? 1f : t);

        public static float EaseOutCubic(float t)
        {
            float inv = 1f - Clamp01(t);
            return 1f - inv * inv * inv;
        }

        public static float EaseIn(float t)
        {
            float c = Clamp01(t);
            return c * c;
        }

        public static float Lerp(float a, float b, float t) => a + (b - a) * Clamp01(t);
    }
}
