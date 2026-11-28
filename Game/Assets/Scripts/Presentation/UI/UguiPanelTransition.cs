using UnityEngine;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Abrir/fechar animado para painéis uGUI (um Canvas próprio): CanvasGroup (alpha) + zoom/subida numa janela interna.
    /// Mesmos tempos e curvas dos painéis UI Toolkit (ver <see cref="PanelAnimationModel"/>).
    /// - <see cref="IsOpen"/>: estado lógico (fechando já é falso). <see cref="IsVisibleOrClosing"/>: ainda na tela.
    /// - Durante o fechamento: interactable = false (botões mortos) e blocksRaycasts = true (o clique é engolido pelo painel, não vaza pro jogo).
    /// - Instantâneo no EditMode e no modo leve (<see cref="PerformanceProfile.IsLowSpec"/>).
    /// - Anima com Time.unscaledDeltaTime (funciona com o jogo pausado/câmera lenta).
    /// O dono deve chamar <see cref="Show"/>/<see cref="Hide"/> no lugar de SetActive e ler IsOpen/IsVisibleOrClosing daqui.
    /// </summary>
    public sealed class UguiPanelTransition : MonoBehaviour
    {
        private readonly PanelAnimationModel _model = new PanelAnimationModel();
        private CanvasGroup _group;
        private RectTransform _zoom;
        private Vector2 _zoomBasePos;

        public bool IsOpen => _model.Visibility.LogicalOpen;
        public bool IsVisibleOrClosing => _model.Visibility.Displayed;
        public PanelAnimationModel Model => _model;

        /// <summary>Anexa ao objeto do Canvas. <paramref name="zoomTarget"/> = janela que faz zoom/subida (null = só fade).</summary>
        public static UguiPanelTransition Attach(GameObject canvasObject, RectTransform zoomTarget)
        {
            var t = canvasObject.GetComponent<UguiPanelTransition>();
            if (t == null) t = canvasObject.AddComponent<UguiPanelTransition>();
            t._group = canvasObject.GetComponent<CanvasGroup>();
            if (t._group == null) t._group = canvasObject.AddComponent<CanvasGroup>();
            t._zoom = zoomTarget;
            t._zoomBasePos = zoomTarget != null ? zoomTarget.anchoredPosition : Vector2.zero;
            return t;
        }

        private static bool Animate() => PanelTransitionAnimator.ShouldAnimate(Application.isPlaying, PerformanceProfile.IsLowSpec, true);

        public void Show()
        {
            gameObject.SetActive(true);
            if (!_model.Visibility.LogicalOpen) PlanetDiscover.Presentation.Audio.SfxBus.RaisePanel(gameObject.name, true);
            _model.Show(Animate());
            Apply();
        }

        public void Hide()
        {
            if (_model.Visibility.LogicalOpen) PlanetDiscover.Presentation.Audio.SfxBus.RaisePanel(gameObject.name, false);
            bool hiddenNow = _model.Hide(Animate() && gameObject.activeInHierarchy);
            Apply();
            if (hiddenNow) gameObject.SetActive(false);
        }

        private void Update()
        {
            if (!_model.Running) return;
            bool closed = _model.Step(Time.unscaledDeltaTime);
            Apply();
            if (closed) gameObject.SetActive(false);
        }

        private void Apply()
        {
            if (_group != null)
            {
                _group.alpha = _model.Alpha;
                _group.interactable = _model.Visibility.InputAllowed;
                _group.blocksRaycasts = _model.Visibility.Displayed;
            }
            if (_zoom != null)
            {
                _zoom.localScale = new Vector3(_model.Scale, _model.Scale, 1f);
                _zoom.anchoredPosition = _zoomBasePos + new Vector2(0f, _model.OffsetY);
            }
        }
    }
}
