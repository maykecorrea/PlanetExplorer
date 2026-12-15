using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation.UI
{
    public enum CombatFeedbackStyle
    {
        NormalDamage = 0,
        CriticalDamage = 1,
        SkillchainBurst = 2,
        MagicBurst = 3,
        Heal = 4,
        AchievementToast = 5
    }

    /// <summary>
    /// Micro-UX de Feedback AAA em UI Toolkit:
    /// - Números flutuantes de dano (Normal, Crítico, Skillchain, Magic Burst, Cura)
    /// - Toasts de conquista no topo (Tier Up de Arma, Suprema Divindade Lv. 100, Herança de Cristal Lendário)
    /// </summary>
    public sealed class CombatFloatingFeedbackController : MonoBehaviour
    {
        private sealed class ActiveToast
        {
            public VisualElement Element;
            public float RemainingSeconds;
            public float OffsetY;
        }

        private UIThemeAndPanelManager _ui;
        private VisualElement _feedbackLayer;
        private readonly List<ActiveToast> _activeItems = new List<ActiveToast>();

        public int ActiveFeedbackCount => _activeItems.Count;

        public void Initialize(UIThemeAndPanelManager uiManager)
        {
            _ui = uiManager;
            _ui.EnsureInitialized();

            _feedbackLayer = new VisualElement();
            _feedbackLayer.pickingMode = PickingMode.Ignore;
            _feedbackLayer.style.position = Position.Absolute;
            _feedbackLayer.style.left = 0;
            _feedbackLayer.style.top = 0;
            _feedbackLayer.style.right = 0;
            _feedbackLayer.style.bottom = 0;
            _feedbackLayer.style.alignItems = Align.Center;
            _ui.Root.Add(_feedbackLayer);
        }

        public void ShowToast(string message, CombatFeedbackStyle style = CombatFeedbackStyle.AchievementToast, float duration = 2.8f)
        {
            if (_feedbackLayer == null || string.IsNullOrEmpty(message)) return;
            if (PlanetDiscover.Core.Combat.CombatHitAnnouncement.ShouldSuppressToast(message)) return;

            var badge = new Label(PlanetDiscover.Core.LocalizationCatalog.TranslateText(message, GameSettingsManager.CurrentLanguage));
            badge.pickingMode = PickingMode.Ignore;
            badge.AddToClassList("pd-panel");
            HudUiKit.ApplyCombatUiAlpha(badge);
            badge.style.position = Position.Absolute;
            badge.style.top = 96 + (_activeItems.Count * 48);
            badge.style.fontSize = style == CombatFeedbackStyle.SkillchainBurst || style == CombatFeedbackStyle.MagicBurst ? 20 : 16;
            badge.style.unityFontStyleAndWeight = FontStyle.Bold;
            OrnateUiFrames.ApplySlimRowFrame(badge);
            // pd-loot-feed-row ancora left/right=0 (faixa do feed); o toast do HUD fica centrado e com largura do texto.
            badge.RemoveFromClassList("pd-loot-feed-row");
            badge.style.left = StyleKeyword.Auto;
            badge.style.right = StyleKeyword.Auto;
            badge.style.width = StyleKeyword.Auto;
            badge.style.maxWidth = 760;
            badge.style.alignSelf = Align.Center;

            switch (style)
            {
                case CombatFeedbackStyle.CriticalDamage:
                case CombatFeedbackStyle.AchievementToast:
                    badge.style.color = new Color(1.0f, 0.86f, 0.36f);
                    break;
                case CombatFeedbackStyle.SkillchainBurst:
                case CombatFeedbackStyle.MagicBurst:
                    badge.style.color = new Color(0.32f, 0.92f, 1.0f);
                    break;
                case CombatFeedbackStyle.Heal:
                    badge.style.color = new Color(0.32f, 0.96f, 0.56f);
                    break;
                default:
                    badge.style.color = Color.white;
                    break;
            }

            _feedbackLayer.BringToFront();
            _feedbackLayer.Add(badge);
            _activeItems.Add(new ActiveToast
            {
                Element = badge,
                RemainingSeconds = duration,
                OffsetY = 96 + ((_activeItems.Count - 1) * 48)
            });
        }

        private void Update()
        {
            if (_activeItems.Count == 0) return;
            float dt = Time.unscaledDeltaTime;
            for (int i = _activeItems.Count - 1; i >= 0; i--)
            {
                var item = _activeItems[i];
                item.RemainingSeconds -= dt;
                item.OffsetY -= dt * 16f;
                if (item.Element != null)
                {
                    item.Element.style.top = item.OffsetY;
                    item.Element.style.opacity = Mathf.Clamp01(item.RemainingSeconds * 1.5f);
                }
                if (item.RemainingSeconds <= 0f)
                {
                    item.Element?.RemoveFromHierarchy();
                    _activeItems.RemoveAt(i);
                }
            }
        }
    }
}
