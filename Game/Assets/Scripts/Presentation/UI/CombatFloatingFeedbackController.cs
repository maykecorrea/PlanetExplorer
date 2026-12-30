using System;
using System.Collections.Generic;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Combat;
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
    /// Mini-Modal Cósmico AAA de Notificações Transitórias em UI Toolkit:
    /// - Substitui a antiga barra slim de texto sobreposta por um mini-modal compacto, limpo, personalizado e não-bloqueante;
    /// - Analisa a mensagem via <see cref="CosmicNotificationToastModel"/> (Kicker temático, Título, Subtítulo e Chips estruturados);
    /// - Usa ícones PNG transparentes reais (ou ícone 2D do item) + cromo vetorial <c>Painter2D</c> + barra de tempo decrescente;
    /// - Entra suavemente abaixo do cabeçalho (<c>top: 140px</c>), nunca invade a barra de recursos/abas, empilha até 3 itens,
    ///   agrupa mensagens idênticas (<c>×2</c>) e sai automaticamente sem bloquear cliques.
    /// </summary>
    public sealed class CombatFloatingFeedbackController : MonoBehaviour
    {
        public const string StyleSheetResourcePath = "UI/CosmicMiniToastModal";

        private sealed class ActiveToast
        {
            public string RawKey;
            public VisualElement Card;
            public VisualElement LifeFill;
            public Label RepeatBadge;
            public float ElapsedSeconds;
            public float DurationSeconds;
            public int RepeatCount;
        }

        /// <summary>Cromo vetorial minimalista Painter2D (filete luminoso superior, pilar lateral e micro-cantoneiras cósmicas).</summary>
        private sealed class CosmicMiniToastChromeElement : VisualElement
        {
            private Color _accent;

            public CosmicMiniToastChromeElement(Color accent)
            {
                _accent = accent;
                pickingMode = PickingMode.Ignore;
                AddToClassList("cmt-chrome-layer");
                generateVisualContent += OnGenerateVisualContent;
            }

            private void OnGenerateVisualContent(MeshGenerationContext ctx)
            {
                Rect r = contentRect;
                if (r.width < 60f || r.height < 28f) return;
                var p = ctx.painter2D;

                // 1. Pilar luminoso vertical à esquerda junto ao medalhão
                p.fillColor = new Color(_accent.r, _accent.g, _accent.b, 0.92f);
                p.BeginPath();
                p.MoveTo(new Vector2(2f, 9f));
                p.LineTo(new Vector2(5f, 9f));
                p.LineTo(new Vector2(5f, r.height - 11f));
                p.LineTo(new Vector2(2f, r.height - 11f));
                p.ClosePath();
                p.Fill();

                // 2. Filete especular superior centralizado + diamante cósmico discreto
                float topY = 1.5f;
                float inset = Mathf.Min(48f, r.width * 0.14f);
                p.lineWidth = 1.25f;
                p.strokeColor = new Color(_accent.r, _accent.g, _accent.b, 0.62f);
                p.BeginPath();
                p.MoveTo(new Vector2(inset, topY));
                p.LineTo(new Vector2(r.width - inset, topY));
                p.Stroke();

                float cx = r.width * 0.5f;
                p.fillColor = new Color(
                    Mathf.Lerp(_accent.r, 1f, 0.45f),
                    Mathf.Lerp(_accent.g, 1f, 0.45f),
                    Mathf.Lerp(_accent.b, 1f, 0.45f),
                    0.95f);
                p.BeginPath();
                p.MoveTo(new Vector2(cx, 0.2f));
                p.LineTo(new Vector2(cx + 4.5f, 2.8f));
                p.LineTo(new Vector2(cx, 5.4f));
                p.LineTo(new Vector2(cx - 4.5f, 2.8f));
                p.ClosePath();
                p.Fill();

                // 3. Micro-cantoneiras táticas no canto superior direito e inferior direito
                float leg = 10f;
                float pad = 5f;
                p.lineWidth = 1.1f;
                p.strokeColor = new Color(_accent.r, _accent.g, _accent.b, 0.42f);

                // Top-Right
                p.BeginPath();
                p.MoveTo(new Vector2(r.width - pad - leg, pad));
                p.LineTo(new Vector2(r.width - pad, pad));
                p.LineTo(new Vector2(r.width - pad, pad + leg));
                p.Stroke();

                // Bottom-Right (acima da barra de tempo)
                float botY = r.height - 7f;
                p.BeginPath();
                p.MoveTo(new Vector2(r.width - pad - leg, botY));
                p.LineTo(new Vector2(r.width - pad, botY));
                p.LineTo(new Vector2(r.width - pad, botY - leg));
                p.Stroke();
            }
        }

        private UIThemeAndPanelManager _ui;
        private VisualElement _toastHost;
        private StyleSheet _sheet;
        private readonly List<ActiveToast> _activeItems = new List<ActiveToast>();
        private readonly Dictionary<string, Texture2D> _iconCache = new Dictionary<string, Texture2D>(StringComparer.OrdinalIgnoreCase);

        private VisualElement _cachedSpaceHudRoot;
        private VisualElement _cachedStoryUxRoot;
        private VisualElement _cachedStoryHudWrap;
        private VisualElement _cachedStoryHudCard;
        private VisualElement _cachedCosmicStrip;
        private VisualElement _cachedAutopilotPill;
        private VisualElement _cachedBossBar;
        private VisualElement _cachedKillHudModal;
        private VisualElement _cachedWarningPill;
        private int _lastSpaceHudChildCount = -1;
        private float _lastAppliedTopPx = -1f;

        private const float SpaceStoryFallbackBottomPx = 264f;
        private const float SpaceTopObstacleGapPx = 12f;
        private const float SpaceMaxToastTopPx = 400f;
        private const int MaxSpaceStoryVisibleToasts = 2;

        public int ActiveFeedbackCount => _activeItems.Count;

        public static float ComputeToastTopOffsetPx(
            bool spaceHudVisible,
            bool storyHudVisible,
            float spaceTopObstacleBottomY,
            bool skillStageBannerVisible = false,
            float skillStageBannerBottomY = 0f)
        {
            if (!spaceHudVisible)
                return CosmicNotificationToastModel.DefaultTopSafeOffsetPx;

            float top = CosmicNotificationToastModel.DefaultTopSafeOffsetPx;
            if (storyHudVisible)
                top = Mathf.Max(top, SpaceStoryFallbackBottomPx + SpaceTopObstacleGapPx);
            if (spaceTopObstacleBottomY > 0f)
                top = Mathf.Max(top, spaceTopObstacleBottomY + SpaceTopObstacleGapPx);
            if (skillStageBannerVisible && skillStageBannerBottomY > 0f)
                top = Mathf.Max(top, skillStageBannerBottomY + 8f);
            return Mathf.Min(top, SpaceMaxToastTopPx);
        }

        public void Initialize(UIThemeAndPanelManager uiManager)
        {
            _ui = uiManager;
            _ui.EnsureInitialized();

            if (_toastHost != null && _toastHost.parent != null)
                return;

            _toastHost = new VisualElement { name = "CosmicMiniToastHost" };
            _toastHost.pickingMode = PickingMode.Ignore;
            _toastHost.AddToClassList(CosmicThemeApplier.SkipClass);
            _toastHost.AddToClassList(SolidTextBackdrop.SkipClass);
            _toastHost.style.position = Position.Absolute;
            _toastHost.style.left = 0;
            _toastHost.style.right = 0;
            _toastHost.style.top = CosmicNotificationToastModel.DefaultTopSafeOffsetPx;
            _lastAppliedTopPx = CosmicNotificationToastModel.DefaultTopSafeOffsetPx;
            _toastHost.style.flexDirection = FlexDirection.Column;
            _toastHost.style.alignItems = Align.Center;

            _sheet = Resources.Load<StyleSheet>(StyleSheetResourcePath);
            if (_sheet != null)
                _toastHost.styleSheets.Add(_sheet);

            _ui.Root.Add(_toastHost);
        }

        public void ShowToast(
            string message,
            CombatFeedbackStyle style = CombatFeedbackStyle.AchievementToast,
            float duration = 2.8f)
        {
            ShowToast(message, style, duration, customIcon: null);
        }

        public void ShowToast(
            string message,
            CombatFeedbackStyle style,
            float duration,
            Texture2D customIcon)
        {
            if (_toastHost == null || string.IsNullOrEmpty(message)) return;
            if (CombatHitAnnouncement.ShouldSuppressToast(message)) return;

            string localized = LocalizationCatalog.TranslateText(message, GameSettingsManager.CurrentLanguage);
            if (string.IsNullOrWhiteSpace(localized)) return;

            bool spaceStoryVisible = RefreshSpaceHudTopOffset();

            float safeDuration = Mathf.Max(1.6f, duration);
            string dedupKey = $"{(int)style}|{localized}";

            // Agrupa mensagens idênticas ativas em vez de duplicar cartões na tela
            for (int i = _activeItems.Count - 1; i >= 0; i--)
            {
                var existing = _activeItems[i];
                if (!string.Equals(existing.RawKey, dedupKey, StringComparison.Ordinal)) continue;

                existing.RepeatCount++;
                existing.DurationSeconds = Mathf.Max(existing.DurationSeconds, safeDuration);
                existing.ElapsedSeconds = Mathf.Min(existing.ElapsedSeconds, CosmicNotificationToastModel.EnterDurationSeconds);
                if (existing.RepeatBadge != null)
                {
                    existing.RepeatBadge.text = $"×{existing.RepeatCount}";
                    existing.RepeatBadge.style.display = DisplayStyle.Flex;
                }
                _toastHost.BringToFront();
                return;
            }

            // Mantém a tela limpa com no máximo MaxVisibleToasts (3) mini-modais (ou 2 com ATO I ativo no espaço)
            int maxToasts = spaceStoryVisible
                ? Mathf.Min(MaxSpaceStoryVisibleToasts, CosmicNotificationToastModel.MaxVisibleToasts)
                : CosmicNotificationToastModel.MaxVisibleToasts;
            while (_activeItems.Count >= maxToasts)
            {
                var oldest = _activeItems[0];
                oldest.Card?.RemoveFromHierarchy();
                _activeItems.RemoveAt(0);
            }

            bool isEnglish = !LocalizationCatalog.IsPortuguese(GameSettingsManager.CurrentLanguage);
            CosmicToastParsedContent parsed = CosmicNotificationToastModel.Parse(localized, (int)style, isEnglish);
            string kindSuffix = ResolveKindCssSuffix(parsed.Kind);
            Color accent = ResolveAccentColor(parsed.Kind);

            var card = new VisualElement { name = "CosmicMiniToastCard" };
            card.pickingMode = PickingMode.Ignore;
            card.AddToClassList(CosmicThemeApplier.SkipClass);
            card.AddToClassList(SolidTextBackdrop.SkipClass);
            card.AddToClassList("cmt-card");
            card.AddToClassList("cmt-card--" + kindSuffix);

            // 1. Cromo vetorial Painter2D personalizado
            var chrome = new CosmicMiniToastChromeElement(accent);
            card.Add(chrome);

            // 2. Medalhão esquerdo com ícone PNG transparente real (ou arte 2D do item)
            var iconSocket = new VisualElement { name = "CosmicMiniToastIconSocket" };
            iconSocket.pickingMode = PickingMode.Ignore;
            iconSocket.AddToClassList("cmt-icon-socket");
            iconSocket.AddToClassList("cmt-icon-socket--" + kindSuffix);

            Texture2D iconTex = customIcon != null ? customIcon : LoadCachedIcon(parsed.IconResourcePath);
            var iconImg = new Image
            {
                name = "CosmicMiniToastIcon",
                image = iconTex,
                scaleMode = ScaleMode.ScaleToFit,
                pickingMode = PickingMode.Ignore
            };
            iconImg.AddToClassList("cmt-icon-img");
            iconSocket.Add(iconImg);
            card.Add(iconSocket);

            // 3. Corpo estruturado: Kicker + Contador ×N + Título + Subtítulo + Chips
            var body = new VisualElement();
            body.pickingMode = PickingMode.Ignore;
            body.AddToClassList("cmt-body");

            var metaRow = new VisualElement();
            metaRow.pickingMode = PickingMode.Ignore;
            metaRow.AddToClassList("cmt-meta-row");

            var kickerLbl = new Label(parsed.Kicker) { name = "CosmicMiniToastKicker", pickingMode = PickingMode.Ignore };
            kickerLbl.AddToClassList("cmt-kicker");
            kickerLbl.AddToClassList("cmt-kicker--" + kindSuffix);
            metaRow.Add(kickerLbl);

            var repeatBadge = new Label("×2") { name = "CosmicMiniToastRepeatBadge", pickingMode = PickingMode.Ignore };
            repeatBadge.AddToClassList("cmt-repeat-badge");
            repeatBadge.style.display = DisplayStyle.None;
            metaRow.Add(repeatBadge);
            body.Add(metaRow);

            var titleLbl = new Label(parsed.Title) { name = "CosmicMiniToastTitle", pickingMode = PickingMode.Ignore };
            titleLbl.AddToClassList("cmt-title");
            body.Add(titleLbl);

            if (!string.IsNullOrEmpty(parsed.Subtitle))
            {
                var subLbl = new Label(parsed.Subtitle) { name = "CosmicMiniToastSubtitle", pickingMode = PickingMode.Ignore };
                subLbl.AddToClassList("cmt-subtitle");
                body.Add(subLbl);
            }

            if (parsed.Chips != null && parsed.Chips.Length > 0)
            {
                var chipsRow = new VisualElement { name = "CosmicMiniToastChips", pickingMode = PickingMode.Ignore };
                chipsRow.AddToClassList("cmt-chips-row");
                for (int i = 0; i < parsed.Chips.Length; i++)
                {
                    string chipText = parsed.Chips[i];
                    var chipLbl = new Label(chipText) { pickingMode = PickingMode.Ignore };
                    chipLbl.AddToClassList("cmt-chip");
                    chipLbl.AddToClassList("cmt-chip--" + ResolveChipCssSuffix(parsed.Kind, chipText));
                    chipsRow.Add(chipLbl);
                }
                body.Add(chipsRow);
            }

            card.Add(body);

            // 4. Barra fina luminosa de tempo restante na base do mini-modal
            var lifeTrack = new VisualElement { name = "CosmicMiniToastLifeTrack", pickingMode = PickingMode.Ignore };
            lifeTrack.AddToClassList("cmt-life-track");
            var lifeFill = new VisualElement { name = "CosmicMiniToastLifeFill", pickingMode = PickingMode.Ignore };
            lifeFill.AddToClassList("cmt-life-fill");
            lifeFill.AddToClassList("cmt-life-fill--" + kindSuffix);
            lifeTrack.Add(lifeFill);
            card.Add(lifeTrack);

            // Em EditMode (testes/preview), mantém visível imediatamente; em PlayMode inicia suavemente da entrada
            if (Application.isPlaying)
            {
                var frame0 = CosmicNotificationToastModel.EvaluateAnimation(0f, safeDuration);
                ApplyAnimationFrame(card, lifeFill, frame0);
            }
            else
            {
                card.style.opacity = 1f;
                lifeFill.style.width = Length.Percent(100f);
            }

            _toastHost.BringToFront();
            _toastHost.Add(card);
            _activeItems.Add(new ActiveToast
            {
                RawKey = dedupKey,
                Card = card,
                LifeFill = lifeFill,
                RepeatBadge = repeatBadge,
                ElapsedSeconds = 0f,
                DurationSeconds = safeDuration,
                RepeatCount = 1
            });
        }

        public void ClearAllToasts()
        {
            for (int i = _activeItems.Count - 1; i >= 0; i--)
                _activeItems[i].Card?.RemoveFromHierarchy();
            _activeItems.Clear();
        }

        private void Update()
        {
            if (_activeItems.Count == 0) return;

            RefreshSpaceHudTopOffset();

            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.10f);
            for (int i = _activeItems.Count - 1; i >= 0; i--)
            {
                var item = _activeItems[i];
                item.ElapsedSeconds += dt;

                if (item.ElapsedSeconds >= item.DurationSeconds)
                {
                    item.Card?.RemoveFromHierarchy();
                    _activeItems.RemoveAt(i);
                    continue;
                }

                var frame = CosmicNotificationToastModel.EvaluateAnimation(item.ElapsedSeconds, item.DurationSeconds);
                ApplyAnimationFrame(item.Card, item.LifeFill, frame);
            }
        }

        private bool RefreshSpaceHudTopOffset()
        {
            if (_toastHost == null) return false;

            EnsureSpaceHudRefs();
            bool spaceHudVisible = _cachedSpaceHudRoot != null
                && IsElementVisibleInHierarchy(_cachedSpaceHudRoot, _ui?.Root);

            bool storyHudVisible = false;
            float obstacleBottomY = 0f;

            if (spaceHudVisible)
            {
                float rootTopY = float.IsNaN(_cachedSpaceHudRoot.worldBound.yMin) ? 0f : _cachedSpaceHudRoot.worldBound.yMin;
                storyHudVisible = _cachedStoryHudWrap != null
                    && _cachedStoryHudWrap.style.display != DisplayStyle.None
                    && (_cachedStoryUxRoot == null || _cachedStoryUxRoot.style.display != DisplayStyle.None)
                    && IsElementVisibleInHierarchy(_cachedStoryHudWrap, _cachedSpaceHudRoot);

                if (storyHudVisible)
                {
                    float storyBottom = MeasureElementBottomY(_cachedStoryHudCard, _cachedSpaceHudRoot, rootTopY);
                    if (storyBottom <= 0f)
                        storyBottom = MeasureElementBottomY(_cachedStoryHudWrap, _cachedSpaceHudRoot, rootTopY);
                    obstacleBottomY = Mathf.Max(obstacleBottomY, storyBottom > 0f ? storyBottom : SpaceStoryFallbackBottomPx);
                }

                AccumulateElementBottomY(_cachedCosmicStrip, _cachedSpaceHudRoot, rootTopY, ref obstacleBottomY);
                AccumulateElementBottomY(_cachedAutopilotPill, _cachedSpaceHudRoot, rootTopY, ref obstacleBottomY);
                AccumulateElementBottomY(_cachedBossBar, _cachedSpaceHudRoot, rootTopY, ref obstacleBottomY);
                AccumulateElementBottomY(_cachedKillHudModal, _cachedSpaceHudRoot, rootTopY, ref obstacleBottomY);
                AccumulateElementBottomY(_cachedWarningPill, _cachedSpaceHudRoot, rootTopY, ref obstacleBottomY);
            }

            float targetTop = ComputeToastTopOffsetPx(
                spaceHudVisible,
                storyHudVisible,
                obstacleBottomY,
                SkillStageLegendaryHudOverlay.IsBannerVisible,
                SkillStageLegendaryHudOverlay.ActiveBannerBottomPx);

            if (Mathf.Abs(targetTop - _lastAppliedTopPx) > 0.5f)
            {
                _lastAppliedTopPx = targetTop;
                _toastHost.style.top = targetTop;
            }
            return spaceHudVisible && storyHudVisible;
        }

        private void EnsureSpaceHudRefs()
        {
            var hostRoot = _ui?.Root;
            if (hostRoot == null)
            {
                ClearSpaceHudRefs();
                return;
            }

            if (_cachedSpaceHudRoot == null || _cachedSpaceHudRoot.parent != hostRoot)
            {
                _cachedSpaceHudRoot = hostRoot.Q("space_flight_hud_root");
                _lastSpaceHudChildCount = -1;
            }

            if (_cachedSpaceHudRoot == null)
            {
                ClearSpaceHudRefs();
                return;
            }

            if (_cachedSpaceHudRoot.childCount == _lastSpaceHudChildCount)
                return;

            _lastSpaceHudChildCount = _cachedSpaceHudRoot.childCount;
            _cachedStoryUxRoot = _cachedSpaceHudRoot.Q("ArmadaUniqueSkillUxRoot");
            _cachedStoryHudWrap = _cachedStoryUxRoot?.Q(className: "story-hud-wrap");
            _cachedStoryHudCard = _cachedStoryHudWrap?.Q(className: "story-hud-card");
            _cachedCosmicStrip = _cachedSpaceHudRoot.Q("CosmicActTacticalStrip");
            _cachedAutopilotPill = _cachedSpaceHudRoot.Q("SpaceAutopilotPill");
            _cachedBossBar = _cachedSpaceHudRoot.Q("SpaceOrbitalBossBar");
            _cachedKillHudModal = _cachedSpaceHudRoot.Q("SpaceHardcoreKillHudModal");
            _cachedWarningPill = _cachedSpaceHudRoot.Q("SpaceWarningPill");
        }

        private void ClearSpaceHudRefs()
        {
            _cachedSpaceHudRoot = null;
            _cachedStoryUxRoot = null;
            _cachedStoryHudWrap = null;
            _cachedStoryHudCard = null;
            _cachedCosmicStrip = null;
            _cachedAutopilotPill = null;
            _cachedBossBar = null;
            _cachedKillHudModal = null;
            _cachedWarningPill = null;
            _lastSpaceHudChildCount = -1;
        }

        private static bool IsElementVisibleInHierarchy(VisualElement el, VisualElement stopAt)
        {
            VisualElement cur = el;
            while (cur != null)
            {
                if (cur.style.display == DisplayStyle.None)
                    return false;
                if (cur.panel != null && cur.resolvedStyle.display == DisplayStyle.None)
                    return false;
                if (cur == stopAt)
                    break;
                cur = cur.parent;
            }
            return true;
        }

        private static void AccumulateElementBottomY(VisualElement el, VisualElement spaceRoot, float rootTopY, ref float maxBottomY)
        {
            if (el == null || !IsElementVisibleInHierarchy(el, spaceRoot)) return;
            float bottom = MeasureElementBottomY(el, spaceRoot, rootTopY);
            if (bottom > maxBottomY)
                maxBottomY = bottom;
        }

        private static float MeasureElementBottomY(VisualElement el, VisualElement spaceRoot, float rootTopY)
        {
            if (el == null || el.panel == null) return 0f;
            Rect wb = el.worldBound;
            if (float.IsNaN(wb.yMax) || float.IsNaN(wb.height) || wb.height < 8f) return 0f;
            float bottom = wb.yMax - rootTopY;
            if (bottom <= 0f) return 0f;

            // Converte para escala do painel do toast caso ambos estejam em resoluções diferentes
            float spacePanelH = spaceRoot.resolvedStyle.height;
            float ownPanelH = spaceRoot.parent != null ? spaceRoot.parent.resolvedStyle.height : float.NaN;
            if (!float.IsNaN(ownPanelH) && ownPanelH > 200f && !float.IsNaN(spacePanelH) && spacePanelH > 200f)
                return bottom * (ownPanelH / spacePanelH);
            return bottom;
        }

        private static void ApplyAnimationFrame(VisualElement card, VisualElement lifeFill, CosmicToastAnimationFrame frame)
        {
            if (card != null)
            {
                card.style.opacity = frame.Opacity;
                card.style.translate = new Translate(0f, frame.TranslateY, 0f);
                card.style.scale = new Scale(new Vector3(frame.Scale, frame.Scale, 1f));
            }
            if (lifeFill != null)
            {
                lifeFill.style.width = Length.Percent(frame.Progress01 * 100f);
            }
        }

        private Texture2D LoadCachedIcon(string resourcePath)
        {
            if (string.IsNullOrEmpty(resourcePath)) return null;
            if (_iconCache.TryGetValue(resourcePath, out var cached)) return cached;
            var loaded = Resources.Load<Texture2D>(resourcePath);
            _iconCache[resourcePath] = loaded;
            return loaded;
        }

        private static string ResolveKindCssSuffix(CosmicToastKind kind)
        {
            switch (kind)
            {
                case CosmicToastKind.Sustenance: return "sustenance";
                case CosmicToastKind.Cosmic:     return "cosmic";
                case CosmicToastKind.Forge:      return "forge";
                case CosmicToastKind.Gems:       return "gems";
                case CosmicToastKind.Combat:     return "combat";
                case CosmicToastKind.Warning:    return "warning";
                default:                         return "achievement";
            }
        }

        private static string ResolveChipCssSuffix(CosmicToastKind kind, string chipText)
        {
            if (kind == CosmicToastKind.Sustenance && !string.IsNullOrEmpty(chipText))
            {
                string lower = chipText.ToLowerInvariant();
                if (lower.Contains("sede") || lower.Contains("thirst") || lower.Contains("mp") || lower.Contains("mana"))
                    return "thirst";
                return "sustenance";
            }
            return ResolveKindCssSuffix(kind);
        }

        private static Color ResolveAccentColor(CosmicToastKind kind)
        {
            switch (kind)
            {
                case CosmicToastKind.Sustenance: return new Color(0.27f, 0.96f, 0.66f, 1f);
                case CosmicToastKind.Cosmic:     return new Color(0.32f, 0.92f, 1.00f, 1f);
                case CosmicToastKind.Forge:      return new Color(1.00f, 0.75f, 0.30f, 1f);
                case CosmicToastKind.Gems:       return new Color(0.62f, 0.72f, 1.00f, 1f);
                case CosmicToastKind.Combat:     return new Color(1.00f, 0.50f, 0.32f, 1f);
                case CosmicToastKind.Warning:    return new Color(1.00f, 0.42f, 0.46f, 1f);
                default:                         return new Color(1.00f, 0.84f, 0.38f, 1f);
            }
        }
    }
}
