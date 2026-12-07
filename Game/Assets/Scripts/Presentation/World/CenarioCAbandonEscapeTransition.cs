using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace PlanetDiscover.Presentation.World
{
    /// <summary>
    /// Transição AAA curta da fuga por abandono: flash do desabamento, tremor de câmera e fade ao preto
    /// antes de colocar o herói na saída da caverna. Em Edit Mode / batch, completa no mesmo instante.
    /// O overlay nunca bloqueia cliques (Raycast Target desligado).
    /// </summary>
    public sealed class CenarioCAbandonEscapeTransition : MonoBehaviour
    {
        public const float FlashDurationSeconds = 0.16f;
        public const float FadeOutSeconds = 0.42f;
        public const float HoldBlackSeconds = 0.18f;
        public const float ShakeAmplitude = 0.48f;
        public const float ShakeDurationSeconds = 0.70f;

        public static readonly Color FlashColor = new Color(1f, 0.86f, 0.62f, 0.92f);
        public static readonly Color HoldBlack = new Color(0.04f, 0.02f, 0.015f, 1f);

        private Canvas _canvas;
        private Image _veil;
        private Coroutine _routine;
        private Action _onFinished;

        public bool IsPlaying { get; private set; }
        public bool Completed { get; private set; }
        public float CurrentAlpha { get; private set; }
        public float PeakFlashAlpha { get; private set; }

        public void Play(Action onFinished)
        {
            _onFinished = onFinished;
            Completed = false;
            PeakFlashAlpha = 0f;
            CombatCameraFeel.TriggerShake(ShakeAmplitude, ShakeDurationSeconds);

            if (!Application.isPlaying)
            {
                CompleteImmediate();
                return;
            }

            EnsureVeil();
            if (_routine != null) StopCoroutine(_routine);
            _routine = StartCoroutine(PlayRoutine());
        }

        /// <summary>Avança a transição até o fim (testes EditMode e fallback sem coroutine).</summary>
        public void CompleteImmediate()
        {
            if (_routine != null && Application.isPlaying)
            {
                StopCoroutine(_routine);
                _routine = null;
            }

            EnsureVeil();
            SetVeil(HoldBlack);
            CurrentAlpha = 1f;
            PeakFlashAlpha = Mathf.Max(PeakFlashAlpha, FlashColor.a);
            IsPlaying = false;
            Completed = true;
            var cb = _onFinished;
            _onFinished = null;
            cb?.Invoke();
        }

        private IEnumerator PlayRoutine()
        {
            IsPlaying = true;
            Completed = false;
            EnsureVeil();

            // Flash quente do desabamento (poeira + clarão)
            float t = 0f;
            while (t < FlashDurationSeconds)
            {
                t += Time.unscaledDeltaTime;
                float u = Mathf.Clamp01(t / FlashDurationSeconds);
                float pulse = u < 0.45f ? (u / 0.45f) : (1f - (u - 0.45f) / 0.55f);
                Color c = FlashColor;
                c.a = FlashColor.a * Mathf.Clamp01(pulse);
                SetVeil(c);
                PeakFlashAlpha = Mathf.Max(PeakFlashAlpha, c.a);
                yield return null;
            }

            // Fade ao preto com tremor ainda ativo
            t = 0f;
            while (t < FadeOutSeconds)
            {
                t += Time.unscaledDeltaTime;
                float u = Mathf.Clamp01(t / FadeOutSeconds);
                u = u * u * (3f - 2f * u);
                SetVeil(Color.Lerp(new Color(FlashColor.r, FlashColor.g, FlashColor.b, 0.35f), HoldBlack, u));
                yield return null;
            }

            SetVeil(HoldBlack);
            if (HoldBlackSeconds > 0f)
                yield return new WaitForSecondsRealtime(HoldBlackSeconds);

            _routine = null;
            IsPlaying = false;
            Completed = true;
            var cb = _onFinished;
            _onFinished = null;
            cb?.Invoke();
        }

        private void EnsureVeil()
        {
            if (_veil != null) return;

            var canvasGo = new GameObject("CenarioCAbandonEscapeCanvas");
            canvasGo.transform.SetParent(transform, false);
            _canvas = canvasGo.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 9960;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>().enabled = false;

            var veilGo = new GameObject("CollapseVeil", typeof(RectTransform));
            veilGo.transform.SetParent(canvasGo.transform, false);
            var rt = (RectTransform)veilGo.transform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            _veil = veilGo.AddComponent<Image>();
            _veil.raycastTarget = false;
            SetVeil(new Color(0f, 0f, 0f, 0f));
        }

        private void SetVeil(Color color)
        {
            if (_veil != null) _veil.color = color;
            CurrentAlpha = color.a;
        }

        private void OnDestroy()
        {
            if (_routine != null && Application.isPlaying)
                StopCoroutine(_routine);
            _routine = null;
        }
    }
}
