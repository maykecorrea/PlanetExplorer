using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Transição de ABERTURA dos painéis exclusivos (UI Toolkit): fade + leve zoom (0,965 → 1) + subida de 12 px, 0,2 s ease-out.
    /// - Só anima quando o painel estava escondido (display None) e o jogo está rodando; no EditMode e no modo leve é instantâneo.
    /// - Começa no 1º GeometryChangedEvent (o painel já tem layout e foi resolvido com opacidade 0), com fallback de 80 ms.
    /// - O fechamento continua instantâneo de propósito: vários painéis leem style.display == Flex como "aberto" e alguns se
    ///   abrem sozinhos (fora do UIThemeAndPanelManager); esconder com atraso brigaria com isso.
    /// </summary>
    public static class PanelTransitionAnimator
    {
        public const float OpenSeconds = 0.20f;
        public const float StartScale = 0.965f;
        public const float StartOffsetY = 12f;
        public const string OpeningClass = "pd-panel-opening";

        /// <summary>Regra pura (testável): anima só em Play, fora do modo leve e quando o painel estava escondido.</summary>
        public static bool ShouldAnimate(bool isPlaying, bool lowSpec, bool wasHidden)
        {
            return isPlaying && !lowSpec && wasHidden;
        }

        public static void PlayOpen(VisualElement el, bool wasHidden)
        {
            if (el == null) return;
            if (!ShouldAnimate(Application.isPlaying, PerformanceProfile.IsLowSpec, wasHidden))
            {
                ClearInline(el);
                return;
            }

            // Estado inicial aplicado sem transição
            el.AddToClassList(OpeningClass);
            el.style.transitionDuration = new List<TimeValue> { new TimeValue(0f, TimeUnit.Second) };
            el.style.opacity = 0f;
            el.style.scale = new StyleScale(new Scale(new Vector2(StartScale, StartScale)));
            el.style.translate = new StyleTranslate(new Translate(new Length(0f), new Length(StartOffsetY)));

            el.UnregisterCallback<GeometryChangedEvent>(OnFirstLayout);
            el.RegisterCallback<GeometryChangedEvent>(OnFirstLayout);
            el.schedule.Execute(() => Finish(el)).ExecuteLater(80);
        }

        private static void OnFirstLayout(GeometryChangedEvent evt)
        {
            var el = evt.target as VisualElement;
            if (el == null) return;
            el.UnregisterCallback<GeometryChangedEvent>(OnFirstLayout);
            Finish(el);
        }

        private static void Finish(VisualElement el)
        {
            if (el == null || !el.ClassListContains(OpeningClass)) return;
            el.RemoveFromClassList(OpeningClass);
            el.UnregisterCallback<GeometryChangedEvent>(OnFirstLayout);

            el.style.transitionProperty = new List<StylePropertyName>
            {
                new StylePropertyName("opacity"),
                new StylePropertyName("scale"),
                new StylePropertyName("translate")
            };
            el.style.transitionDuration = new List<TimeValue>
            {
                new TimeValue(OpenSeconds * 0.8f, TimeUnit.Second),
                new TimeValue(OpenSeconds, TimeUnit.Second),
                new TimeValue(OpenSeconds, TimeUnit.Second)
            };
            el.style.transitionTimingFunction = new List<EasingFunction>
            {
                new EasingFunction(EasingMode.EaseOut),
                new EasingFunction(EasingMode.EaseOutCubic),
                new EasingFunction(EasingMode.EaseOutCubic)
            };
            el.style.opacity = 1f;
            el.style.scale = new StyleScale(new Scale(Vector2.one));
            el.style.translate = new StyleTranslate(new Translate(new Length(0f), new Length(0f)));
        }

        private static void ClearInline(VisualElement el)
        {
            el.RemoveFromClassList(OpeningClass);
            el.UnregisterCallback<GeometryChangedEvent>(OnFirstLayout);
            el.style.opacity = new StyleFloat(StyleKeyword.Null);
            el.style.scale = new StyleScale(StyleKeyword.Null);
            el.style.translate = new StyleTranslate(StyleKeyword.Null);
        }
    }
}
