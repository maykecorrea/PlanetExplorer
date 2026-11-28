using UnityEngine;
using UnityEngine.UI;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Banner dourado de Checkpoint (como no Print 9 de Champions of Norrath):
    /// "Check Point Saved" / "Checkpoint ativado" no topo da tela, com entrada deslizando e saída só com fade.
    /// Vive num Canvas uGUI próprio (sem GraphicRaycaster): o sorting sobe para
    /// <see cref="OverlaySortingOrder"/> (acima do painel de saves, 9960) só enquanto está visível,
    /// e volta a <see cref="RestingSortingOrder"/> ao sumir. Sem raycast, nunca rouba clique do painel.
    /// Não usa o PanelSettings compartilhado do HUD UI Toolkit (subir aquele sorting colocaria o HUD
    /// inteiro por cima do painel de saves e roubaria os cliques).
    /// </summary>
    public sealed class CheckpointBannerUI : MonoBehaviour
    {
        /// <summary>Igual ao PanelSettings padrão do <see cref="UIThemeAndPanelManager"/> (HUD UI Toolkit).</summary>
        public const int RestingSortingOrder = 200;
        /// <summary>Acima do Canvas do SaveSlotsModalPanel (9960) e da loja do Anão (9950).</summary>
        public const int OverlaySortingOrder = 9970;

        public static int SortingOrderFor(bool visible) => visible ? OverlaySortingOrder : RestingSortingOrder;

        private Canvas _canvas;
        private CanvasGroup _group;
        private RectTransform _bannerRt;
        private Vector2 _restPos;
        private Text _bannerLabel;
        private float _elapsed;
        private bool _showing;

        public bool IsVisible => _showing && _canvas != null && _canvas.gameObject.activeSelf;
        public int CurrentSortingOrder => _canvas != null ? _canvas.sortingOrder : RestingSortingOrder;

        /// <summary><paramref name="ui"/> é opcional (compatibilidade com os call sites); o banner não mora mais na árvore UI Toolkit compartilhada.</summary>
        public void Initialize(UIThemeAndPanelManager ui)
        {
            ui?.EnsureInitialized();
            EnsureOverlay();
        }

        public void ShowBanner(string text = "Check Point Saved")
        {
            PlanetDiscover.Presentation.Audio.SfxBus.RaiseCheckpointBanner(text); // GameSfxKind.CheckpointSave na mixagem UI (SfxEventRouter)
            EnsureOverlay();
            if (_bannerLabel != null) _bannerLabel.text = text;
            _elapsed = _showing ? CheckpointBannerTimeline.Retrigger(_elapsed) : 0f;
            _showing = true;
            _canvas.gameObject.SetActive(true);
            ApplySorting(true);
            ApplyFrame(CheckpointBannerTimeline.Evaluate(_elapsed, Animate()));
        }

        private static bool Animate() => !PerformanceProfile.IsLowSpec && Application.isPlaying;

        private void ApplySorting(bool visible)
        {
            if (_canvas != null) _canvas.sortingOrder = SortingOrderFor(visible);
        }

        private void ApplyFrame(CheckpointBannerFrame f)
        {
            if (_group != null) _group.alpha = f.Alpha;
            if (_bannerRt != null) _bannerRt.anchoredPosition = _restPos + new Vector2(0f, f.OffsetY);
        }

        private void Update()
        {
            if (!_showing || _canvas == null) return;
            _elapsed += Time.unscaledDeltaTime;
            var f = CheckpointBannerTimeline.Evaluate(_elapsed, Animate());
            if (f.Finished)
            {
                _showing = false;
                ApplySorting(false);
                _canvas.gameObject.SetActive(false);
                return;
            }
            ApplyFrame(f);
        }

        private void EnsureOverlay()
        {
            if (_canvas != null) return;

            var go = new GameObject("CheckpointBannerCanvas");
            go.transform.SetParent(transform, false);
            _canvas = go.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = RestingSortingOrder;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            // Sem GraphicRaycaster: este Canvas nunca participa de clique/hover (o painel de saves em 9960 continua clicável).
            _group = go.AddComponent<CanvasGroup>();
            _group.blocksRaycasts = false;
            _group.interactable = false;
            _group.ignoreParentGroups = true;

            var banner = new GameObject("Banner");
            banner.transform.SetParent(go.transform, false);
            _bannerRt = banner.AddComponent<RectTransform>();
            _bannerRt.anchorMin = new Vector2(0.5f, 1f);
            _bannerRt.anchorMax = new Vector2(0.5f, 1f);
            _bannerRt.pivot = new Vector2(0.5f, 1f);
            _bannerRt.anchoredPosition = new Vector2(0f, -64f); // equivalente ao top: 64px do USS .pd-checkpoint-banner
            _bannerRt.sizeDelta = new Vector2(560f, 96f);
            _restPos = _bannerRt.anchoredPosition;

            // A arte banner_checkpoint_saved é Texture Type=Default e isReadable=0: Sprite.Create quebraria.
            // RawImage aceita Texture2D não-readable; sem arte, cai no retângulo escuro com borda dourada.
            var tex = Resources.Load<Texture2D>("Textures/UI/panels/banner_checkpoint_saved");
            if (tex != null)
            {
                var raw = banner.AddComponent<RawImage>();
                raw.texture = tex;
                raw.color = Color.white;
                raw.raycastTarget = false;
            }
            else
            {
                var img = banner.AddComponent<Image>();
                img.color = new Color(8f / 255f, 12f / 255f, 20f / 255f, 0.90f);
                img.raycastTarget = false;
            }

            var outline = banner.AddComponent<Outline>();
            outline.effectColor = new Color(0xD4 / 255f, 0xAF / 255f, 0x37 / 255f, 1f);
            outline.effectDistance = new Vector2(1.2f, -1.2f);
            outline.useGraphicAlpha = true;

            var labelGo = new GameObject("Label");
            labelGo.transform.SetParent(banner.transform, false);
            var lrt = labelGo.AddComponent<RectTransform>();
            lrt.anchorMin = Vector2.zero;
            lrt.anchorMax = Vector2.one;
            lrt.offsetMin = new Vector2(32f, 8f);
            lrt.offsetMax = new Vector2(-32f, -8f);
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            _bannerLabel = labelGo.AddComponent<Text>();
            _bannerLabel.font = font;
            _bannerLabel.fontSize = 24;
            _bannerLabel.fontStyle = FontStyle.Bold;
            _bannerLabel.alignment = TextAnchor.MiddleCenter;
            _bannerLabel.color = new Color(0.98f, 0.85f, 0.36f);
            _bannerLabel.raycastTarget = false;
            _bannerLabel.text = "Check Point Saved";

            go.SetActive(false);
        }
    }
}
