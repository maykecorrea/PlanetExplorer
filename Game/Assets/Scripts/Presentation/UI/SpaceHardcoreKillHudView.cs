using System;
using System.Collections.Generic;
using System.Globalization;
using PlanetDiscover.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Dados estruturados de um abate espacial (ou emergência crítica da Nave-Mãe)
    /// para sincronizar o Modal Hardcore Superior + Barra de XP em Plasma + Popup Flutuante Agrupado.
    /// </summary>
    public struct SpaceHardcoreKillEvent
    {
        public string TargetName;
        public int Coins;
        public int XpGain;
        public int Streak;
        public bool IsCrit;
        public bool IsBoss;
        public bool IsPlayerShipBreakup;
        public int CurrentXp;
        public int MaxXp;
        public int LevelsGained;
        public int HeroLevel;
        public Vector3 ExplosionWorldPos;
    }

    /// <summary>
    /// Barra de XP em Plasma Animado 60fps via Unity 6 UI Toolkit Painter2D (zero alocação por frame):
    /// - Polígono chanfrado hexagonal alinhado ao recorte metálico da moldura kill_xp_modal_frame.png
    /// - Gradiente multi-parada ciano-elétrico (#083b5c -> #0d88b5 -> #35e8ff -> #d4ffff) com pulso dourado em Level Up
    /// - Faixas diagonais de plasma (-55°) em fluxo contínuo + onda especular + centelha incandescente na ponta
    /// - Suavização crítica-amortecida ao subir o XP com cada abate.
    /// </summary>
    public sealed class KillXpPlasmaBarElement : VisualElement
    {
        private float _displayedFill01;
        private float _targetFill01;
        private float _fillVelocity;
        private float _animTime;
        private float _impactFlash01;
        private float _levelUpFlash01;
        private IVisualElementScheduledItem _repaintSchedule;

        public float DisplayedFill01 => _displayedFill01;
        public float TargetFill01 => _targetFill01;

        public KillXpPlasmaBarElement()
        {
            name = "KillHudXpPlasmaCanvas";
            pickingMode = PickingMode.Ignore;
            AddToClassList("kill-hud__xp-canvas");
            generateVisualContent += OnGenerateVisualContent;

            RegisterCallback<AttachToPanelEvent>(_ =>
            {
                if (!Application.isPlaying) return;
                _repaintSchedule?.Pause();
                _repaintSchedule = schedule.Execute(() =>
                {
                    TickAnimation(0.016f);
                    MarkDirtyRepaint();
                }).Every(16);
            });
            RegisterCallback<DetachFromPanelEvent>(_ =>
            {
                _repaintSchedule?.Pause();
                _repaintSchedule = null;
            });
        }

        public void SetXpProgress(float fill01, bool triggerImpactPulse, bool leveledUp, bool snapImmediate = false)
        {
            float clamped = Mathf.Clamp01(fill01);
            if (snapImmediate || (leveledUp && clamped < _displayedFill01))
            {
                _displayedFill01 = leveledUp ? 0.02f : clamped;
                _fillVelocity = 0f;
            }
            _targetFill01 = clamped;
            if (triggerImpactPulse)
                _impactFlash01 = 1.0f;
            if (leveledUp)
                _levelUpFlash01 = 1.0f;
            MarkDirtyRepaint();
        }

        public void TickAnimation(float unscaledDt)
        {
            float dt = Mathf.Clamp(unscaledDt, 0.001f, 0.06f);
            _animTime = (_animTime + dt) % 600f;

            if (Mathf.Abs(_targetFill01 - _displayedFill01) < 0.0005f)
            {
                _displayedFill01 = _targetFill01;
                _fillVelocity = 0f;
            }
            else
            {
                _displayedFill01 = Mathf.SmoothDamp(
                    _displayedFill01,
                    _targetFill01,
                    ref _fillVelocity,
                    0.18f,
                    float.PositiveInfinity,
                    dt);
            }

            if (_impactFlash01 > 0f)
                _impactFlash01 = Mathf.Max(0f, _impactFlash01 - dt * 2.2f);
            if (_levelUpFlash01 > 0f)
                _levelUpFlash01 = Mathf.Max(0f, _levelUpFlash01 - dt * 1.15f);
        }

        private void OnGenerateVisualContent(MeshGenerationContext ctx)
        {
            float w = contentRect.width;
            float h = contentRect.height;
            if (w <= 6f || h <= 4f) return;

            var p = ctx.painter2D;
            float bevel = Mathf.Min(10f, h * 0.34f);

            // 1. Fundo translúcido interno (vidro escuro) com recorte hexagonal chanfrado
            DrawChamferedRect(p, 0f, 0f, w, h, bevel);
            p.fillColor = new Color(0.02f, 0.05f, 0.09f, 0.56f);
            p.Fill();

            // 2. Preenchimento em gradiente multi-faixa de plasma (#083b5c -> #0d88b5 -> #35e8ff -> #d4ffff)
            float fillW = Mathf.Clamp(w * _displayedFill01, 0f, w);
            if (fillW > 2f)
            {
                const int segs = 12;
                float segW = fillW / segs;
                for (int i = 0; i < segs; i++)
                {
                    float x0 = i * segW;
                    float x1 = (i == segs - 1) ? fillW : (x0 + segW + 0.6f);
                    float u = (i + 0.5f) / segs;

                    Color c = EvaluatePlasmaGradient(u);
                    if (_levelUpFlash01 > 0.01f)
                        c = Color.Lerp(c, new Color(1.00f, 0.86f, 0.32f, 0.98f), _levelUpFlash01 * 0.72f);
                    if (_impactFlash01 > 0.01f)
                        c = Color.Lerp(c, Color.white, _impactFlash01 * 0.28f);

                    float leftBevel = i == 0 ? Mathf.Min(bevel, (x1 - x0) * 0.85f) : 0f;
                    float rightBevel = (i == segs - 1 && fillW >= w - 1f) ? Mathf.Min(bevel, (x1 - x0) * 0.85f) : 0f;
                    DrawSegmentChamfered(p, x0, 0f, x1, h, leftBevel, rightBevel);
                    p.fillColor = c;
                    p.Fill();
                }

                // 3. Faixas diagonais de plasma (-55°) correndo continuamente dentro da barra
                float stripeSpacing = 22f;
                float stripeWidth = 7.5f;
                float slant = h * 0.72f;
                float scroll = (_animTime * 48f) % stripeSpacing;
                p.fillColor = new Color(0.86f, 0.99f, 1.00f, 0.22f + _impactFlash01 * 0.14f);

                for (float sx = -slant - stripeSpacing + scroll; sx < fillW + slant; sx += stripeSpacing)
                {
                    float topX0 = Mathf.Clamp(sx, bevel * 0.45f, fillW);
                    float topX1 = Mathf.Clamp(sx + stripeWidth, bevel * 0.45f, fillW);
                    float botX0 = Mathf.Clamp(sx - slant, bevel * 0.45f, fillW);
                    float botX1 = Mathf.Clamp(sx + stripeWidth - slant, bevel * 0.45f, fillW);
                    if (topX1 - topX0 < 0.8f && botX1 - botX0 < 0.8f) continue;

                    p.BeginPath();
                    p.MoveTo(new Vector2(topX0, 1f));
                    p.LineTo(new Vector2(topX1, 1f));
                    p.LineTo(new Vector2(botX1, h - 1f));
                    p.LineTo(new Vector2(botX0, h - 1f));
                    p.ClosePath();
                    p.Fill();
                }

                // 4. Onda de energia viajante (sweep brilhante contínuo)
                float sweepCenter = ((_animTime * 0.78f) % 1.35f - 0.15f) * fillW;
                float sweepHalf = Mathf.Max(22f, w * 0.10f);
                float sw0 = Mathf.Clamp(sweepCenter - sweepHalf, bevel * 0.5f, fillW);
                float sw1 = Mathf.Clamp(sweepCenter + sweepHalf, bevel * 0.5f, fillW);
                if (sw1 > sw0 + 2f)
                {
                    p.BeginPath();
                    p.MoveTo(new Vector2(sw0, 1f));
                    p.LineTo(new Vector2(sw1, 1f));
                    p.LineTo(new Vector2(sw1, h - 1f));
                    p.LineTo(new Vector2(sw0, h - 1f));
                    p.ClosePath();
                    p.fillColor = new Color(0.92f, 1.00f, 1.00f, 0.18f);
                    p.Fill();
                }

                // 5. Reflexo vítreo superior (highlight de tubo pressurizado)
                float hlEnd = Mathf.Max(bevel, fillW - 2f);
                p.BeginPath();
                p.MoveTo(new Vector2(bevel * 0.75f, 1.5f));
                p.LineTo(new Vector2(hlEnd, 1.5f));
                p.LineTo(new Vector2(hlEnd, h * 0.34f));
                p.LineTo(new Vector2(bevel * 0.45f, h * 0.34f));
                p.ClosePath();
                p.fillColor = new Color(1.00f, 1.00f, 1.00f, 0.24f);
                p.Fill();

                // 6. Centelha incandescente na ponta direita onde a barra termina!
                float sparkX = Mathf.Clamp(fillW, bevel * 0.8f, w - 3f);
                float pulse = 0.85f + Mathf.Sin(_animTime * 16f) * 0.15f;
                p.BeginPath();
                p.Arc(new Vector2(sparkX, h * 0.5f), h * 0.52f * pulse, Angle.Degrees(0f), Angle.Degrees(360f));
                p.ClosePath();
                p.fillColor = new Color(0.26f, 0.96f, 1.00f, 0.48f);
                p.Fill();

                p.BeginPath();
                p.MoveTo(new Vector2(Mathf.Max(0f, sparkX - 2.6f), 1.5f));
                p.LineTo(new Vector2(Mathf.Min(w, sparkX + 2.0f), 1.5f));
                p.LineTo(new Vector2(Mathf.Min(w, sparkX + 2.0f), h - 1.5f));
                p.LineTo(new Vector2(Mathf.Max(0f, sparkX - 2.6f), h - 1.5f));
                p.ClosePath();
                p.fillColor = new Color(0.96f, 1.00f, 1.00f, 0.95f);
                p.Fill();
            }

            // 7. Marcações de escala sutis sobre o vidro (mantém leitura técnica AAA)
            p.strokeColor = new Color(0.46f, 0.94f, 1.00f, 0.22f);
            p.lineWidth = 1f;
            const int ticks = 10;
            for (int t = 1; t < ticks; t++)
            {
                float tx = w * (t / (float)ticks);
                float tickLen = (t == 5) ? h * 0.28f : h * 0.16f;
                p.BeginPath();
                p.MoveTo(new Vector2(tx, 1f));
                p.LineTo(new Vector2(tx, 1f + tickLen));
                p.MoveTo(new Vector2(tx, h - 1f));
                p.LineTo(new Vector2(tx, h - 1f - tickLen));
                p.Stroke();
            }
        }

        private static Color EvaluatePlasmaGradient(float u)
        {
            Color c0 = new Color(0.031f, 0.231f, 0.361f, 0.96f); // #083b5c
            Color c1 = new Color(0.051f, 0.533f, 0.710f, 0.98f); // #0d88b5
            Color c2 = new Color(0.208f, 0.910f, 1.000f, 0.99f); // #35e8ff
            Color c3 = new Color(0.831f, 1.000f, 1.000f, 1.00f); // #d4ffff

            if (u < 0.42f) return Color.Lerp(c0, c1, u / 0.42f);
            if (u < 0.85f) return Color.Lerp(c1, c2, (u - 0.42f) / 0.43f);
            return Color.Lerp(c2, c3, (u - 0.85f) / 0.15f);
        }

        private static void DrawChamferedRect(Painter2D p, float x, float y, float w, float h, float bevel)
        {
            p.BeginPath();
            p.MoveTo(new Vector2(x + bevel, y));
            p.LineTo(new Vector2(x + w - bevel, y));
            p.LineTo(new Vector2(x + w, y + h * 0.5f));
            p.LineTo(new Vector2(x + w - bevel, y + h));
            p.LineTo(new Vector2(x + bevel, y + h));
            p.LineTo(new Vector2(x, y + h * 0.5f));
            p.ClosePath();
        }

        private static void DrawSegmentChamfered(Painter2D p, float x0, float y, float x1, float h, float leftBevel, float rightBevel)
        {
            p.BeginPath();
            p.MoveTo(new Vector2(x0 + leftBevel, y));
            p.LineTo(new Vector2(x1 - rightBevel, y));
            if (rightBevel > 0.1f)
                p.LineTo(new Vector2(x1, y + h * 0.5f));
            p.LineTo(new Vector2(x1 - rightBevel, y + h));
            p.LineTo(new Vector2(x0 + leftBevel, y + h));
            if (leftBevel > 0.1f)
                p.LineTo(new Vector2(x0, y + h * 0.5f));
            p.ClosePath();
        }
    }

    /// <summary>
    /// Controlador AAA do Modal Superior de Abate + Barra de XP em Plasma + Popups Flutuantes Agrupados
    /// (zero sobreposição, 100% pooled e responsivo em 1080p / 1440p / 4K).
    /// </summary>
    public sealed class SpaceHardcoreKillHudView
    {
        public const string StyleSheetResourcePath = "UI/SpaceHardcoreKillHud";
        public const string FrameTextureResourcePath = "Textures/UI/SpaceCombat/kill_xp_modal_frame";
        private const float FrameAspectRatio = 1024f / 438f; // 21:9 exato da moldura
        private const float ModalAutoHideSeconds = 3.60f;
        private const float SlamDurationSeconds = 0.34f;
        private const float PopupLifetimeSeconds = 1.85f;
        private const int PopupPoolCapacity = 8;

        private sealed class GroupedKillPopupSlot
        {
            public VisualElement Root;
            public Label HeadlineLbl;
            public Label CoinsLbl;
            public Label XpLbl;
            public Label CritLbl;
            public Label ComboLbl;
            public bool Active;
            public float Age;
            public Vector3 WorldAnchor;
            public Vector2 FallbackPanelPos;
            public bool HasWorldAnchor;
            public Vector2 ScreenJitterPx;
        }

        private readonly VisualElement _hudHost;
        private readonly VisualElement _hudModal;
        private readonly VisualElement _frameEl;
        private readonly Label _tagLbl;
        private readonly Label _targetLbl;
        private readonly Label _coinsLbl;
        private readonly Label _dot1Lbl;
        private readonly Label _xpGainLbl;
        private readonly Label _dot2Lbl;
        private readonly Label _streakLbl;
        private readonly Label _critBadgeLbl;
        private readonly KillXpPlasmaBarElement _xpPlasmaBar;
        private readonly Label _xpMainLbl;
        private readonly Label _xpDeltaLbl;

        private readonly VisualElement _floatLayer;
        private readonly List<GroupedKillPopupSlot> _popupPool = new List<GroupedKillPopupSlot>(PopupPoolCapacity);

        private float _activeRemainingTimer;
        private float _slamAnimAge = 99f;
        private float _critPulseTime;
        private int _popupJitterCursor;

        public StyleSheet LoadedStyleSheet { get; }
        public Texture2D LoadedFrameTexture { get; }
        public bool IsModalVisible => _activeRemainingTimer > 0f;
        public int ActivePopupCount
        {
            get
            {
                int count = 0;
                for (int i = 0; i < _popupPool.Count; i++)
                    if (_popupPool[i].Active) count++;
                return count;
            }
        }
        public int PopupPoolCount => _popupPool.Count;
        public float XpBarTargetFill01 => _xpPlasmaBar != null ? _xpPlasmaBar.TargetFill01 : 0f;
        public float XpBarDisplayedFill01 => _xpPlasmaBar != null ? _xpPlasmaBar.DisplayedFill01 : 0f;
        public string CurrentTargetHeadline => _targetLbl != null ? _targetLbl.text : string.Empty;
        public string CurrentXpLabel => _xpMainLbl != null ? _xpMainLbl.text : string.Empty;

        public SpaceHardcoreKillHudView(VisualElement containerRoot)
        {
            if (containerRoot == null) throw new ArgumentNullException(nameof(containerRoot));

            LoadedStyleSheet = Resources.Load<StyleSheet>(StyleSheetResourcePath);
            if (LoadedStyleSheet != null)
                containerRoot.styleSheets.Add(LoadedStyleSheet);

            LoadedFrameTexture = Resources.Load<Texture2D>(FrameTextureResourcePath);

            // Camada de popups flutuantes agrupados (abaixo do modal superior, acima do 3D)
            _floatLayer = new VisualElement { name = "SpaceHardcoreKillFloatLayer" };
            _floatLayer.pickingMode = PickingMode.Ignore;
            _floatLayer.AddToClassList("kill-float-layer");
            containerRoot.Add(_floatLayer);

            BuildPopupPool();

            // Host central superior do Modal Hardcore de Abate + Barra de XP
            _hudHost = new VisualElement { name = "SpaceHardcoreKillHudHost" };
            _hudHost.pickingMode = PickingMode.Ignore;
            _hudHost.AddToClassList("kill-hud-host");
            containerRoot.Add(_hudHost);

            _hudModal = new VisualElement { name = "SpaceHardcoreKillHudModal" };
            _hudModal.pickingMode = PickingMode.Ignore;
            _hudModal.AddToClassList("kill-hud");
            _hudModal.style.display = DisplayStyle.None;
            _hudHost.Add(_hudModal);

            _frameEl = new VisualElement { name = "SpaceHardcoreKillHudFrame" };
            _frameEl.pickingMode = PickingMode.Ignore;
            _frameEl.AddToClassList("kill-hud__frame");
            if (LoadedFrameTexture != null)
                _frameEl.style.backgroundImage = new StyleBackground(LoadedFrameTexture);
            _hudModal.Add(_frameEl);

            // ZONA 1: Título do Abate
            var titleSlot = new VisualElement { name = "KillHudTitleSlot" };
            titleSlot.pickingMode = PickingMode.Ignore;
            titleSlot.AddToClassList("kill-hud__title-slot");
            _hudModal.Add(titleSlot);

            _tagLbl = new Label("ABATE!");
            _tagLbl.pickingMode = PickingMode.Ignore;
            _tagLbl.AddToClassList("kill-hud__tag");
            titleSlot.Add(_tagLbl);

            _targetLbl = new Label("SNIPER ESTELAR DESTRUÍDO");
            _targetLbl.pickingMode = PickingMode.Ignore;
            _targetLbl.AddToClassList("kill-hud__target");
            titleSlot.Add(_targetLbl);

            // ZONA 2: Recompensas e Sequência
            var rewardSlot = new VisualElement { name = "KillHudRewardSlot" };
            rewardSlot.pickingMode = PickingMode.Ignore;
            rewardSlot.AddToClassList("kill-hud__reward-slot");
            _hudModal.Add(rewardSlot);

            _coinsLbl = new Label("+85 SOBERANOS");
            _coinsLbl.pickingMode = PickingMode.Ignore;
            _coinsLbl.AddToClassList("kill-hud__reward-gold");
            rewardSlot.Add(_coinsLbl);

            _dot1Lbl = new Label("•");
            _dot1Lbl.pickingMode = PickingMode.Ignore;
            _dot1Lbl.AddToClassList("kill-hud__reward-dot");
            rewardSlot.Add(_dot1Lbl);

            _xpGainLbl = new Label("+55 XP");
            _xpGainLbl.pickingMode = PickingMode.Ignore;
            _xpGainLbl.AddToClassList("kill-hud__reward-gold");
            rewardSlot.Add(_xpGainLbl);

            _dot2Lbl = new Label("•");
            _dot2Lbl.pickingMode = PickingMode.Ignore;
            _dot2Lbl.AddToClassList("kill-hud__reward-dot");
            rewardSlot.Add(_dot2Lbl);

            _streakLbl = new Label("SEQUÊNCIA ×1");
            _streakLbl.pickingMode = PickingMode.Ignore;
            _streakLbl.AddToClassList("kill-hud__reward-gold");
            rewardSlot.Add(_streakLbl);

            _critBadgeLbl = new Label("[CRÍTICO]");
            _critBadgeLbl.pickingMode = PickingMode.Ignore;
            _critBadgeLbl.AddToClassList("kill-hud__reward-crit");
            _critBadgeLbl.style.display = DisplayStyle.None;
            rewardSlot.Add(_critBadgeLbl);

            // ZONA 3: Trilha da Barra de XP com Plasma Animado
            var xpTrack = new VisualElement { name = "KillHudXpTrack" };
            xpTrack.pickingMode = PickingMode.Ignore;
            xpTrack.AddToClassList("kill-hud__xp-track");
            _hudModal.Add(xpTrack);

            _xpPlasmaBar = new KillXpPlasmaBarElement();
            xpTrack.Add(_xpPlasmaBar);

            var xpLabelRow = new VisualElement { name = "KillHudXpLabelRow" };
            xpLabelRow.pickingMode = PickingMode.Ignore;
            xpLabelRow.AddToClassList("kill-hud__xp-label-row");
            xpTrack.Add(xpLabelRow);

            _xpMainLbl = new Label("EXP: 0 / 100 [ 0% ]");
            _xpMainLbl.pickingMode = PickingMode.Ignore;
            _xpMainLbl.AddToClassList("kill-hud__xp-main");
            xpLabelRow.Add(_xpMainLbl);

            var xpSep = new Label("•");
            xpSep.pickingMode = PickingMode.Ignore;
            xpSep.AddToClassList("kill-hud__xp-sep");
            xpLabelRow.Add(xpSep);

            _xpDeltaLbl = new Label("+55 XP");
            _xpDeltaLbl.pickingMode = PickingMode.Ignore;
            _xpDeltaLbl.AddToClassList("kill-hud__xp-delta");
            xpLabelRow.Add(_xpDeltaLbl);
        }

        private void BuildPopupPool()
        {
            _popupPool.Clear();
            for (int i = 0; i < PopupPoolCapacity; i++)
            {
                var root = new VisualElement { name = $"HardcoreKillPopup_{i}" };
                root.pickingMode = PickingMode.Ignore;
                root.AddToClassList("kill-popup");
                root.style.display = DisplayStyle.None;

                var head = new Label("ABATE!");
                head.pickingMode = PickingMode.Ignore;
                head.AddToClassList("kill-popup__headline");
                root.Add(head);

                var coins = new Label("+85 SOBERANOS");
                coins.pickingMode = PickingMode.Ignore;
                coins.AddToClassList("kill-popup__sub");
                root.Add(coins);

                var xp = new Label("+55 XP!");
                xp.pickingMode = PickingMode.Ignore;
                xp.AddToClassList("kill-popup__sub");
                root.Add(xp);

                var crit = new Label("[ CRÍTICO! ]");
                crit.pickingMode = PickingMode.Ignore;
                crit.AddToClassList("kill-popup__crit");
                root.Add(crit);

                var combo = new Label("×2 COMBO");
                combo.pickingMode = PickingMode.Ignore;
                combo.AddToClassList("kill-popup__combo");
                root.Add(combo);

                _floatLayer.Add(root);
                _popupPool.Add(new GroupedKillPopupSlot
                {
                    Root = root,
                    HeadlineLbl = head,
                    CoinsLbl = coins,
                    XpLbl = xp,
                    CritLbl = crit,
                    ComboLbl = combo
                });
            }
        }

        /// <summary>
        /// Dispara o Modal Hardcore Superior + Barra de XP em Plasma + Popup Flutuante Agrupado (sem sobreposição).
        /// </summary>
        public void ShowHardcoreKill(SpaceHardcoreKillEvent evt, Vector2? projectedPanelPos = null)
        {
            var ptBr = CultureInfo.GetCultureInfo("pt-BR");
            int safeMaxXp = Mathf.Max(1, evt.MaxXp);
            int safeCurXp = Mathf.Clamp(evt.CurrentXp, 0, safeMaxXp);
            float fill01 = Mathf.Clamp01(safeCurXp / (float)safeMaxXp);
            int pct = Mathf.Clamp(Mathf.RoundToInt(fill01 * 100f), 0, 100);

            _tagLbl.EnableInClassList("kill-hud__tag--boss", evt.IsBoss && !evt.IsPlayerShipBreakup);
            _tagLbl.EnableInClassList("kill-hud__tag--ship-alert", evt.IsPlayerShipBreakup);

            if (evt.IsPlayerShipBreakup)
            {
                _tagLbl.text = LocalizationCatalog.T("CASCO ROMPIDO!", "HULL BREACHED!");
                _targetLbl.text = LocalizationCatalog.T("IA REGENERATIVA RECONSTRUINDO NAVE", "REGEN AI REBUILDING MOTHERSHIP");
                _coinsLbl.text = LocalizationCatalog.T("DESTROÇOS EJETADOS", "DEBRIS EJECTED");
                _xpGainLbl.text = LocalizationCatalog.T("PROTOCOLO EMERGÊNCIA", "EMERGENCY PROTOCOL");
                _streakLbl.text = LocalizationCatalog.T("CASCO ESTABILIZADO", "HULL STABILIZED");
                _critBadgeLbl.style.display = DisplayStyle.None;
            }
            else
            {
                _tagLbl.text = evt.IsBoss
                    ? LocalizationCatalog.T("★ ABATE ÉPICO!", "★ EPIC KILL!")
                    : LocalizationCatalog.T("ABATE!", "KILL!");
                string cleanTarget = string.IsNullOrWhiteSpace(evt.TargetName)
                    ? LocalizationCatalog.T("NAVE HOSTIL", "HOSTILE SHIP")
                    : evt.TargetName.ToUpperInvariant();
                _targetLbl.text = LocalizationCatalog.T($"{cleanTarget} DESTRUÍDO", $"{cleanTarget} DESTROYED");

                _coinsLbl.text = LocalizationCatalog.T($"+{evt.Coins.ToString("N0", ptBr)} SOBERANOS", $"+{evt.Coins:N0} SOVEREIGNS");
                _xpGainLbl.text = $"+{evt.XpGain} XP";
                _streakLbl.text = LocalizationCatalog.T($"SEQUÊNCIA ×{Mathf.Max(1, evt.Streak)}", $"STREAK ×{Mathf.Max(1, evt.Streak)}");
                _critBadgeLbl.text = LocalizationCatalog.T("[CRÍTICO]", "[CRITICAL]");
                _critBadgeLbl.style.display = evt.IsCrit ? DisplayStyle.Flex : DisplayStyle.None;
            }

            string lvPrefix = evt.HeroLevel > 0 ? $"NV.{evt.HeroLevel} · " : "";
            _xpMainLbl.text = $"{lvPrefix}EXP: {safeCurXp.ToString("N0", ptBr)} / {safeMaxXp.ToString("N0", ptBr)} [ {pct}% ]";
            _xpDeltaLbl.text = evt.LevelsGained > 0
                ? LocalizationCatalog.T($"+{evt.XpGain} XP ★ SUBIU NÍVEL!", $"+{evt.XpGain} XP ★ LEVEL UP!")
                : (evt.XpGain > 0 ? $"+{evt.XpGain} XP" : LocalizationCatalog.T("ESCUDOS ATIVOS", "SHIELDS ONLINE"));

            _xpPlasmaBar.SetXpProgress(fill01, triggerImpactPulse: true, leveledUp: evt.LevelsGained > 0);

            _hudModal.style.display = DisplayStyle.Flex;
            _hudModal.AddToClassList("kill-hud--active");
            _activeRemainingTimer = ModalAutoHideSeconds;
            _slamAnimAge = 0f;

            // Spawna o bloco agrupado flutuante sobre a explosão (zero salada de textos!)
            SpawnGroupedKillPopup(evt, projectedPanelPos);
        }

        private void SpawnGroupedKillPopup(SpaceHardcoreKillEvent evt, Vector2? projectedPanelPos)
        {
            GroupedKillPopupSlot slot = null;
            float oldestAge = -1f;
            for (int i = 0; i < _popupPool.Count; i++)
            {
                if (!_popupPool[i].Active)
                {
                    slot = _popupPool[i];
                    break;
                }
                if (_popupPool[i].Age > oldestAge)
                {
                    oldestAge = _popupPool[i].Age;
                    slot = _popupPool[i];
                }
            }
            if (slot == null) return;

            // Padrão determinístico alternado de deslocamento lateral/vertical para evitar empilhamento em abates simultâneos
            int jIdx = (_popupJitterCursor++) % 5;
            float[] jitterX = { 0f, -46f, 46f, -26f, 26f };
            float[] jitterY = { -28f, -54f, -44f, -72f, -64f };

            slot.Active = true;
            slot.Age = 0f;
            slot.WorldAnchor = evt.ExplosionWorldPos;
            slot.HasWorldAnchor = evt.ExplosionWorldPos.sqrMagnitude > 0.001f;
            slot.FallbackPanelPos = projectedPanelPos ?? new Vector2(960f, 460f);
            slot.ScreenJitterPx = new Vector2(jitterX[jIdx], jitterY[jIdx]);

            slot.HeadlineLbl.EnableInClassList("kill-popup__headline--boss", evt.IsBoss || evt.IsPlayerShipBreakup);
            if (evt.IsPlayerShipBreakup)
            {
                slot.HeadlineLbl.text = LocalizationCatalog.T("CASCO CRÍTICO!", "HULL CRITICAL!");
                slot.CoinsLbl.text = LocalizationCatalog.T("DESTROÇOS 3D EJETADOS", "3D DEBRIS SHATTERED");
                slot.CoinsLbl.style.display = DisplayStyle.Flex;
                slot.XpLbl.text = LocalizationCatalog.T("IA REGENERATIVA ATIVA", "REGEN AI ENGAGED");
                slot.XpLbl.style.display = DisplayStyle.Flex;
                slot.CritLbl.style.display = DisplayStyle.None;
                slot.ComboLbl.style.display = DisplayStyle.None;
            }
            else
            {
                slot.HeadlineLbl.text = evt.IsBoss
                    ? LocalizationCatalog.T("★ ABATE ÉPICO!", "★ EPIC KILL!")
                    : LocalizationCatalog.T("ABATE!", "KILL!");
                slot.CoinsLbl.text = LocalizationCatalog.T($"+{evt.Coins} SOBERANOS", $"+{evt.Coins} SOVEREIGNS");
                slot.CoinsLbl.style.display = evt.Coins > 0 ? DisplayStyle.Flex : DisplayStyle.None;
                slot.XpLbl.text = $"+{evt.XpGain} XP!";
                slot.XpLbl.style.display = evt.XpGain > 0 ? DisplayStyle.Flex : DisplayStyle.None;
                slot.CritLbl.text = LocalizationCatalog.T("[ CRÍTICO! ]", "[ CRITICAL! ]");
                slot.CritLbl.style.display = evt.IsCrit ? DisplayStyle.Flex : DisplayStyle.None;
                slot.ComboLbl.text = $"×{evt.Streak} COMBO";
                slot.ComboLbl.style.display = evt.Streak >= 2 ? DisplayStyle.Flex : DisplayStyle.None;
            }

            slot.Root.style.display = DisplayStyle.Flex;
            ApplyPopupTransform(slot, slot.FallbackPanelPos);
        }

        public void HideImmediate()
        {
            _activeRemainingTimer = 0f;
            _slamAnimAge = 99f;
            _hudModal.RemoveFromClassList("kill-hud--active");
            _hudModal.style.display = DisplayStyle.None;
            for (int i = 0; i < _popupPool.Count; i++)
            {
                _popupPool[i].Active = false;
                _popupPool[i].Root.style.display = DisplayStyle.None;
            }
        }

        /// <summary>
        /// Atualiza animações em tempo real (unscaledDeltaTime) para funcionar lindamente inclusive
        /// durante o Slow-Motion 0.20x da Kill Cam!
        /// </summary>
        public void Tick(float unscaledDt, float panelWidth, Func<Vector3, (bool Visible, Vector2 PanelPos)> projectWorldToPanel)
        {
            float dt = Mathf.Clamp(unscaledDt, 0.001f, 0.08f);

            // Escala responsiva mantendo exatamente a proporção 21:9 (1024x438) em 1080p, 1440p e 4K
            if (panelWidth > 320f)
            {
                float targetW = Mathf.Clamp(panelWidth * 0.44f, 540f, 840f);
                float targetH = targetW / FrameAspectRatio;
                _hudModal.style.width = targetW;
                _hudModal.style.height = targetH;
            }

            // 1. Modal superior: slam de impacto + pulsação do selo [CRÍTICO] + auto-hide em 3.6s
            if (_activeRemainingTimer > 0f)
            {
                _activeRemainingTimer -= dt;
                _critPulseTime += dt;
                _xpPlasmaBar.TickAnimation(dt);
                _xpPlasmaBar.MarkDirtyRepaint();

                if (_slamAnimAge < SlamDurationSeconds)
                {
                    _slamAnimAge += dt;
                    float u = Mathf.Clamp01(_slamAnimAge / SlamDurationSeconds);
                    float sc;
                    float ty;
                    if (u < 0.55f)
                    {
                        float k = u / 0.55f;
                        sc = Mathf.Lerp(1.08f, 0.985f, k);
                        ty = Mathf.Lerp(-6f, 2f, k);
                    }
                    else
                    {
                        float k = (u - 0.55f) / 0.45f;
                        sc = Mathf.Lerp(0.985f, 1.0f, k);
                        ty = Mathf.Lerp(2f, 0f, k);
                    }
                    _hudModal.style.scale = new Scale(new Vector3(sc, sc, 1f));
                    _hudModal.style.translate = new Translate(Length.Pixels(0f), Length.Pixels(ty));
                }
                else
                {
                    _hudModal.style.scale = new Scale(Vector3.one);
                    _hudModal.style.translate = new Translate(Length.Pixels(0f), Length.Pixels(0f));
                }

                if (_critBadgeLbl.style.display == DisplayStyle.Flex)
                {
                    float cp = 1.0f + Mathf.Sin(_critPulseTime * 10.5f) * 0.055f;
                    _critBadgeLbl.style.scale = new Scale(new Vector3(cp, cp, 1f));
                }

                if (_activeRemainingTimer <= 0f)
                {
                    _hudModal.RemoveFromClassList("kill-hud--active");
                    _hudModal.style.display = DisplayStyle.None;
                }
                else if (_activeRemainingTimer < 0.35f)
                {
                    _hudModal.style.opacity = Mathf.Clamp01(_activeRemainingTimer / 0.35f);
                }
                else
                {
                    _hudModal.style.opacity = 1f;
                }
            }

            // 2. Popups flutuantes agrupados (curva killPopupLifecycle de 1.85s)
            for (int i = 0; i < _popupPool.Count; i++)
            {
                var slot = _popupPool[i];
                if (!slot.Active) continue;

                slot.Age += dt;
                if (slot.Age >= PopupLifetimeSeconds)
                {
                    slot.Active = false;
                    slot.Root.style.display = DisplayStyle.None;
                    continue;
                }

                Vector2 anchor = slot.FallbackPanelPos;
                if (slot.HasWorldAnchor && projectWorldToPanel != null)
                {
                    var proj = projectWorldToPanel(slot.WorldAnchor);
                    if (proj.Visible)
                    {
                        anchor = proj.PanelPos;
                        slot.FallbackPanelPos = anchor;
                    }
                }
                ApplyPopupTransform(slot, anchor);
            }
        }

        private static void ApplyPopupTransform(GroupedKillPopupSlot slot, Vector2 panelPos)
        {
            float t = Mathf.Clamp01(slot.Age / PopupLifetimeSeconds);

            float opacity;
            float scale;
            float risePx;
            float rotDeg;

            if (t < 0.12f)
            {
                float u = t / 0.12f;
                float ease = 1f - (1f - u) * (1f - u);
                opacity = ease;
                scale = Mathf.Lerp(1.62f, 0.96f, ease);
                risePx = Mathf.Lerp(14f, -14f, ease);
                rotDeg = Mathf.Lerp(-6f, -4f, ease);
            }
            else if (t < 0.20f)
            {
                float u = (t - 0.12f) / 0.08f;
                opacity = 1f;
                scale = Mathf.Lerp(0.96f, 1.03f, u);
                risePx = Mathf.Lerp(-14f, -20f, u);
                rotDeg = -4f;
            }
            else if (t < 0.75f)
            {
                float u = (t - 0.20f) / 0.55f;
                opacity = 1f;
                scale = Mathf.Lerp(1.03f, 1.00f, u);
                risePx = Mathf.Lerp(-20f, -64f, u);
                rotDeg = Mathf.Lerp(-4f, -3f, u);
            }
            else
            {
                float u = (t - 0.75f) / 0.25f;
                opacity = 1f - u;
                scale = Mathf.Lerp(1.00f, 0.93f, u);
                risePx = Mathf.Lerp(-64f, -108f, u);
                rotDeg = Mathf.Lerp(-3f, -2f, u);
            }

            slot.Root.style.left = panelPos.x + slot.ScreenJitterPx.x - 140f;
            slot.Root.style.top = panelPos.y + slot.ScreenJitterPx.y + risePx - 48f;
            slot.Root.style.opacity = opacity;
            slot.Root.style.scale = new Scale(new Vector3(scale, scale, 1f));
            slot.Root.style.rotate = new Rotate(Angle.Degrees(rotDeg));
        }
    }
}
