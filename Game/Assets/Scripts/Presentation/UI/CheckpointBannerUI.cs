using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Banner dourado de Checkpoint Salvo (exatamente como no Print 9 de Champions of Norrath):
    /// Exibe no topo da tela o aviso "Check Point Saved" / "Ponto de Controle Salvo"
    /// com cor dourada e brilho rúnico suave ao registrar o progresso no disco de checkpoint.
    /// </summary>
    public sealed class CheckpointBannerUI : MonoBehaviour
    {
        private UIThemeAndPanelManager _ui;
        private VisualElement _bannerRoot;
        private Label _bannerLabel;
        private float _elapsed;
        private bool _showing;

        public bool IsVisible => _bannerRoot != null && _bannerRoot.style.display == DisplayStyle.Flex;

        public void Initialize(UIThemeAndPanelManager ui)
        {
            _ui = ui;
            _ui.EnsureInitialized();

            _bannerRoot = new VisualElement();
            _bannerRoot.AddToClassList("pd-checkpoint-banner");
            _bannerRoot.style.display = DisplayStyle.None;
            _bannerRoot.style.minWidth = 520;
            _bannerRoot.style.minHeight = 96;
            _bannerRoot.style.justifyContent = Justify.Center;
            _bannerRoot.style.alignItems = Align.Center;

            var bannerTex = Resources.Load<Texture2D>("Textures/UI/panels/banner_checkpoint_saved");
            if (bannerTex != null)
            {
                _bannerRoot.style.backgroundImage = new StyleBackground(bannerTex);
                _bannerRoot.style.backgroundColor = Color.clear;
            }

            _bannerLabel = new Label("Check Point Saved");
            _bannerLabel.AddToClassList("pd-title");
            _bannerLabel.style.fontSize = 24;
            _bannerLabel.style.color = new Color(0.98f, 0.85f, 0.36f);
            _bannerLabel.style.unityFontStyleAndWeight = FontStyle.Bold;

            _bannerRoot.Add(_bannerLabel);
            _ui.Root.Add(_bannerRoot);
        }

        public void ShowBanner(string text = "Check Point Saved")
        {
            if (_bannerRoot == null) return;
            _bannerLabel.text = text;
            // Já aparecendo: reinicia a permanência sem repetir a entrada; escondido: começa a entrada do zero.
            _elapsed = _showing ? CheckpointBannerTimeline.Retrigger(_elapsed) : 0f;
            _showing = true;
            _bannerRoot.style.display = DisplayStyle.Flex;
            ApplyFrame(CheckpointBannerTimeline.Evaluate(_elapsed, Animate()));
        }

        private static bool Animate() => !PerformanceProfile.IsLowSpec && Application.isPlaying;

        private void ApplyFrame(CheckpointBannerFrame f)
        {
            if (_bannerRoot == null) return;
            _bannerRoot.style.opacity = f.Alpha;
            _bannerRoot.style.translate = new StyleTranslate(new Translate(new Length(0f), new Length(f.OffsetY)));
        }

        private void Update()
        {
            if (!_showing || _bannerRoot == null) return;
            _elapsed += Time.unscaledDeltaTime; // não congela com o jogo pausado
            var f = CheckpointBannerTimeline.Evaluate(_elapsed, Animate());
            if (f.Finished)
            {
                _showing = false;
                _bannerRoot.style.display = DisplayStyle.None;
                return;
            }
            ApplyFrame(f);
        }
    }
}
