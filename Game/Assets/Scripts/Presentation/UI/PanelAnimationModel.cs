using System;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>Curvas de easing puras (sem UnityEngine) usadas pelo modelo uGUI. Formas: EaseOutCubic = 1-(1-t)^3; EaseIn = t^2.</summary>
    public static class PanelEasing
    {
        public static float Clamp01(float t) => float.IsNaN(t) ? 0f : (t < 0f ? 0f : (t > 1f ? 1f : t));
        public static float EaseOutCubic(float t) { t = Clamp01(t); float u = 1f - t; return 1f - u * u * u; }
        public static float EaseIn(float t) { t = Clamp01(t); return t * t; }
        public static float Lerp(float a, float b, float t) => a + (b - a) * t;
    }

    /// <summary>
    /// Modelo puro (testável em EditMode) da animação de abrir/fechar dos painéis uGUI, com os MESMOS tempos dos painéis UI Toolkit
    /// (<see cref="PanelTransitionAnimator"/>):
    /// - ABRIR 0,20 s: alpha 0→1 (ease-out-cubic em 80% do tempo), escala 0,965→1 e subida de 12 px→0 (ease-out-cubic).
    /// - FECHAR 0,14 s: alpha 1→0 (linear), escala 1→0,975 (ease-in).
    /// - Reabrir no meio do fechamento continua a partir da pose atual (sem salto); o token do <see cref="PanelVisibilityState"/>
    ///   garante que o fim do fechamento antigo não esconde o painel reaberto.
    /// - Sem animação (EditMode, modo leve): a pose muda na hora.
    /// </summary>
    public sealed class PanelAnimationModel
    {
        public readonly PanelVisibilityState Visibility = new PanelVisibilityState();

        public float Alpha { get; private set; }
        public float Scale { get; private set; } = 1f;
        public float OffsetY { get; private set; }
        public bool Running { get; private set; }

        private float _fromAlpha, _fromScale, _fromOffset;
        private float _toAlpha, _toScale, _toOffset;
        private float _elapsed, _duration;
        private bool _closing;
        private int _token;

        /// <summary>Abre. <paramref name="animate"/> false = pose final na hora.</summary>
        public void Show(bool animate)
        {
            var prev = Visibility.BeginOpen();
            if (prev == PanelPhase.Open) return;

            if (!animate)
            {
                SetPose(1f, 1f, 0f);
                Running = false;
                return;
            }
            if (prev == PanelPhase.Hidden)
                SetPose(0f, PanelTransitionAnimator.StartScale, PanelTransitionAnimator.StartOffsetY);
            Begin(1f, 1f, 0f, PanelTransitionAnimator.OpenSeconds, closing: false);
        }

        /// <summary>Fecha. Devolve true se o painel ficou escondido NA HORA (sem animação ou já estava escondido).</summary>
        public bool Hide(bool animate)
        {
            var before = Visibility.Phase;
            if (before == PanelPhase.Hidden) return true;
            int token = Visibility.BeginClose(animate);
            if (before == PanelPhase.Closing && animate) return false; // já fechando

            if (token < 0)
            {
                SetPose(0f, 1f, 0f);
                Running = false;
                return true;
            }
            _token = token;
            Begin(0f, PanelTransitionAnimator.CloseEndScale, 0f, PanelTransitionAnimator.CloseSeconds, closing: true);
            return false;
        }

        /// <summary>Avança a animação. Devolve true no quadro em que o FECHAMENTO termina (o dono desativa o objeto).</summary>
        public bool Step(float dt)
        {
            if (!Running || !(dt > 0f)) return false;
            _elapsed += dt;
            float t = PanelEasing.Clamp01(_elapsed / _duration);

            float a, s;
            if (_closing)
            {
                a = t;                                       // fade linear
                s = PanelEasing.EaseIn(t);                   // zoom ease-in
            }
            else
            {
                a = PanelEasing.EaseOutCubic(_elapsed / (_duration * 0.8f)); // fade termina em 80% do tempo
                s = PanelEasing.EaseOutCubic(t);
            }
            Alpha = PanelEasing.Lerp(_fromAlpha, _toAlpha, a);
            Scale = PanelEasing.Lerp(_fromScale, _toScale, s);
            OffsetY = PanelEasing.Lerp(_fromOffset, _toOffset, s);

            if (t < 1f) return false;
            Running = false;
            SetPose(_toAlpha, _toScale, _toOffset);
            return _closing && Visibility.CompleteClose(_token);
        }

        private void Begin(float alpha, float scale, float offset, float seconds, bool closing)
        {
            _fromAlpha = Alpha; _fromScale = Scale; _fromOffset = OffsetY;
            _toAlpha = alpha; _toScale = scale; _toOffset = offset;
            _elapsed = 0f;
            _duration = Math.Max(0.01f, seconds);
            _closing = closing;
            Running = true;
        }

        private void SetPose(float alpha, float scale, float offset)
        {
            Alpha = alpha; Scale = scale; OffsetY = offset;
        }
    }
}
