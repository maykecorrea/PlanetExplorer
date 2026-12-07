using System;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Combat;
using UnityEngine;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// SPEED (t504u) — cartão largo na aba NÍVEL (abaixo dos 7 atributos) + modal orgânico ao clicar:
    ///   • valor total dentro do Vórtice (arte Flow total_vortex_orb, giro/pulso lento);
    ///   • 3 barras orgânicas (trilho de cipó jade/ouro, preenchimento esmeralda→menta, broto luminoso na ponta,
    ///     faíscas) — Fluxo de Movimento, Sintonia Arcana, Ritmo de Colheita &amp; Mineração;
    ///   • segmento-fantasma verde-jade mostrando quanto cada barra sobe ao aplicar os pontos (rascunho ou +1).
    /// Arte: Resources/Textures/UI/Speed/ (moldura 9-slice, banner, ícones hexagonais, vórtice) — todas do Mayke.
    /// Regras e tetos: PlanetDiscover.Core.Combat.SpeedStatRules.
    /// </summary>
    public sealed partial class SplitCharacterModalPanel
    {
        public const string SpeedArtRoot = "Textures/UI/Speed/";
        public const string SpeedArtFrame = "speed_modal_frame";
        public const string SpeedArtCardBanner = "speed_card_banner_flow";
        public const string SpeedArtIconMain = "speed_icon_main";
        public const string SpeedArtIconMovement = "speed_icon_movement";
        public const string SpeedArtIconArcane = "speed_icon_arcane";
        public const string SpeedArtIconHarvest = "speed_icon_harvest";
        public const string SpeedArtVortexOrb = "speed_total_vortex_orb";

        // Moldura 9-slice: cantos chanfrados + cipós ficam intactos em qualquer tamanho (px da textura recortada)
        private const int SpeedFrameSlice = 118;
        private const float SpeedModalDesignWidth = 1180f;  // ≈ proporção da moldura (1234×689): o 9-slice quase não deforma
        private const float SpeedModalDesignHeight = 660f;

        private static readonly Color SpeedJade = new Color(0.247f, 0.878f, 0.690f, 1f);      // #3FE0B0
        private static readonly Color SpeedMint = new Color(0.549f, 1.000f, 0.816f, 1f);      // #8CFFD0
        private static readonly Color SpeedEmerald = new Color(0.039f, 0.478f, 0.318f, 1f);   // #0A7A51
        private static readonly Color SpeedGoldVine = new Color(0.851f, 0.702f, 0.369f, 1f);  // #D9B35E
        private static readonly Color SpeedTrackDark = new Color(0.016f, 0.102f, 0.090f, 0.94f);

        private VisualElement _speedModalBackdrop;
        private VisualElement _speedModalShell;
        private IVisualElementScheduledItem _speedModalTick;
        private VisualElement _speedVortexRing;
        private readonly System.Collections.Generic.List<VisualElement> _speedAnimatedBars = new System.Collections.Generic.List<VisualElement>();
        private float _speedModalTime;
        private float _speedModalLastTick;
        // valores exibidos (suavizados) de cada barra: [0]=movimento [1]=arcano [2]=coleta
        private readonly float[] _speedShownFill = new float[3];
        private readonly float[] _speedShownGhost = new float[3];

        public bool IsSpeedStatModalOpen =>
            _speedModalBackdrop != null && _speedModalBackdrop.style.display == DisplayStyle.Flex;
        public VisualElement SpeedStatModalElement => _speedModalShell;

        private static bool SpeedUiPt => LocalizationCatalog.IsPortuguese(GameSettingsManager.CurrentLanguage);
        private static string ST(string pt, string en) => SpeedUiPt ? pt : en;

        /// <summary>Linha do cartão (microcopy do Mayke).</summary>
        public static string SpeedCardMicrocopy() =>
            LocalizationCatalog.Get("attr.speed.card", GameSettingsManager.CurrentLanguage);

        public static string SpeedBarName(int index)
        {
            switch (index)
            {
                case 0: return ST("Fluxo de Movimento", "Movement Flow");
                case 1: return ST("Sintonia Arcana", "Arcane Attunement");
                default: return ST("Ritmo de Colheita & Mineração", "Harvest & Mining Rhythm");
            }
        }

        public static string SpeedBarDescription(int index)
        {
            switch (index)
            {
                case 0: return ST("Velocidade de movimento do herói (a passada acompanha, sem patinar).",
                                  "Hero movement speed (the stride keeps up, no foot sliding).");
                case 1: return ST("Aprende magias mais rápido: mais JP por vitória e estudo na Academia mais curto.",
                                  "Learn spells faster: more JP per victory and shorter Academy study.");
                default: return ST("Mina e fazenda produzem mais rápido: ciclos da mina e crescimento das plantações.",
                                   "Mine and farm produce faster: mining cycles and crop growth.");
            }
        }

        private static float SpeedBonusPercent(int index, int invested)
        {
            switch (index)
            {
                case 0: return SpeedStatRules.MovementBonusPercent(invested);
                case 1: return SpeedStatRules.ArcaneStudyBonusPercent(invested);
                default: return SpeedStatRules.HarvestBonusPercent(invested);
            }
        }

        private static float SpeedMaxPercent(int index)
        {
            switch (index)
            {
                case 0: return SpeedStatRules.MovementMaxBonusPercent;
                case 1: return SpeedStatRules.ArcaneStudyMaxBonusPercent;
                default: return SpeedStatRules.HarvestMaxBonusPercent;
            }
        }

        private static float SpeedPerPoint(int index)
        {
            switch (index)
            {
                case 0: return SpeedStatRules.MovementPercentPerPoint;
                case 1: return SpeedStatRules.ArcaneStudyPercentPerPoint;
                default: return SpeedStatRules.HarvestPercentPerPoint;
            }
        }

        private static string FormatSpeedPct(float pct)
        {
            bool hasFraction = Mathf.Abs(pct - Mathf.Round(pct)) > 0.04f;
            string n = hasFraction ? pct.ToString("F1", SpeedUiPt ? PtBr : System.Globalization.CultureInfo.InvariantCulture)
                                   : Mathf.RoundToInt(pct).ToString();
            return n + "%";
        }

        private static string FormatSpeedMult(float pct)
        {
            float m = 1f + pct / 100f;
            return "×" + m.ToString("F2", SpeedUiPt ? PtBr : System.Globalization.CultureInfo.InvariantCulture);
        }

        /// <summary>Pontos investidos (acima da base 10) — salvos e atuais (com rascunho).</summary>
        private void GetSpeedInvested(out int committed, out int current)
        {
            if (_unit == null) { committed = 0; current = 0; return; }
            committed = Math.Max(0, _unit.GetCommittedAttribute(CoreAttributeType.Speed) - CombatUnitState.BaseAttributeBaseline);
            current = Math.Max(0, _unit.GetAttribute(CoreAttributeType.Speed) - CombatUnitState.BaseAttributeBaseline);
        }

        /// <summary>Destino do segmento-fantasma: rascunho não salvo, ou +1 ponto se ainda há pontos livres.</summary>
        private int GetSpeedPreviewInvested(int committed, int current)
        {
            if (current > committed) return current;
            int unspent = _unit != null ? _unit.UnspentAttributePoints : 0;
            return unspent > 0 ? current + 1 : current;
        }

        // =========================================================================
        // 1) MODAL
        // =========================================================================
        public void OpenSpeedStatModal()
        {
            if (_overlay == null || _unit == null) return;
            CloseItemContextMenu();
            HideHoverComparisonTooltip();
            _selectedAttribute = CoreAttributeType.Speed;

            if (_speedModalBackdrop == null)
            {
                _speedModalBackdrop = new VisualElement { name = "speed_stat_modal_backdrop" };
                _speedModalBackdrop.style.position = Position.Absolute;
                _speedModalBackdrop.style.left = 0; _speedModalBackdrop.style.top = 0;
                _speedModalBackdrop.style.right = 0; _speedModalBackdrop.style.bottom = 0;
                _speedModalBackdrop.style.backgroundColor = new Color(0.004f, 0.020f, 0.024f, 0.84f);
                _speedModalBackdrop.style.justifyContent = Justify.Center;
                _speedModalBackdrop.style.alignItems = Align.Center;
                _speedModalBackdrop.RegisterCallback<PointerDownEvent>(evt =>
                {
                    if (evt.target == _speedModalBackdrop) { evt.StopPropagation(); CloseSpeedStatModal(); }
                });
                _speedModalBackdrop.RegisterCallback<GeometryChangedEvent>(_ => FitSpeedModalToScreen());
                _overlay.Add(_speedModalBackdrop);
            }

            // Barras começam vazias e "crescem" organicamente até o valor real ao abrir
            for (int i = 0; i < 3; i++) { _speedShownFill[i] = 0f; _speedShownGhost[i] = 0f; }
            _speedModalTime = 0f;
            _speedModalLastTick = Time.realtimeSinceStartup;

            _speedModalBackdrop.style.display = DisplayStyle.Flex;
            _speedModalBackdrop.BringToFront();
            RebuildSpeedStatModal();

            if (_speedModalTick == null)
                _speedModalTick = _speedModalBackdrop.schedule.Execute(TickSpeedStatModal).Every(16);
            else
                _speedModalTick.Resume();
        }

        public void CloseSpeedStatModal()
        {
            if (_speedModalBackdrop != null) _speedModalBackdrop.style.display = DisplayStyle.None;
            _speedModalTick?.Pause();
        }

        private void FitSpeedModalToScreen()
        {
            if (_speedModalShell == null || _speedModalBackdrop == null) return;
            float w = _speedModalBackdrop.layout.width;
            float h = _speedModalBackdrop.layout.height;
            if (w < 10f || h < 10f) return;
            float s = Mathf.Min(1.12f, (w * 0.94f) / SpeedModalDesignWidth, (h * 0.92f) / SpeedModalDesignHeight);
            _speedModalShell.style.scale = new Scale(new Vector3(s, s, 1f));
        }

        private void HandleSpeedStatModalInput()
        {
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (DesktopInputRouter.WasCloseModalPressed()) { CloseSpeedStatModal(); return; }
            if (kb == null) return;
            if (kb.equalsKey.wasPressedThisFrame || kb.numpadPlusKey.wasPressedThisFrame || kb.rightArrowKey.wasPressedThisFrame)
            { TrySpendAttributePoint(CoreAttributeType.Speed, 1); return; }
            if (kb.minusKey.wasPressedThisFrame || kb.numpadMinusKey.wasPressedThisFrame || kb.leftArrowKey.wasPressedThisFrame)
            { TryRefundAttributePoint(CoreAttributeType.Speed, 1); return; }
            if (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame)
            { ConfirmAndSaveAttributeDistribution(); }
        }

        private void TickSpeedStatModal()
        {
            if (!IsSpeedStatModalOpen) return;
            float now = Time.realtimeSinceStartup;
            float dt = Mathf.Clamp(now - _speedModalLastTick, 0f, 0.1f);
            _speedModalLastTick = now;
            _speedModalTime += dt;

            GetSpeedInvested(out int committed, out int current);
            int preview = GetSpeedPreviewInvested(committed, current);
            float k = 1f - Mathf.Exp(-dt * 5.2f); // aproximação exponencial: cresce rápido e assenta macio
            for (int i = 0; i < 3; i++)
            {
                float max = SpeedMaxPercent(i);
                float fillTarget = SpeedBonusPercent(i, committed) / max;
                float ghostTarget = SpeedBonusPercent(i, preview) / max;
                _speedShownFill[i] += (fillTarget - _speedShownFill[i]) * k;
                _speedShownGhost[i] += (ghostTarget - _speedShownGhost[i]) * k;
            }

            if (_speedVortexRing != null)
            {
                // giro lento + respiração orgânica do Vórtice
                float deg = _speedModalTime * 7.5f;
                float pulse = 1f + Mathf.Sin(_speedModalTime * 1.6f) * 0.018f;
                _speedVortexRing.style.rotate = new Rotate(new Angle(deg, AngleUnit.Degree));
                _speedVortexRing.style.scale = new Scale(new Vector3(pulse, pulse, 1f));
            }
            for (int i = 0; i < _speedAnimatedBars.Count; i++)
                _speedAnimatedBars[i]?.MarkDirtyRepaint();
        }

        /// <summary>Reconstrói o conteúdo do modal (após +1/-1/salvar). As barras animam do valor exibido até o novo.</summary>
        public void RebuildSpeedStatModal()
        {
            if (_speedModalBackdrop == null) return;
            _speedModalBackdrop.Clear();
            _speedAnimatedBars.Clear();
            _speedVortexRing = null;

            GetSpeedInvested(out int committed, out int current);
            int preview = GetSpeedPreviewInvested(committed, current);
            int total = _unit != null ? _unit.GetAttribute(CoreAttributeType.Speed) : CombatUnitState.BaseAttributeBaseline;
            int unspent = _unit != null ? _unit.UnspentAttributePoints : 0;
            int pendingDraft = Math.Max(0, current - committed);

            var shell = new VisualElement { name = "speed_stat_modal" };
            _speedModalShell = shell;
            shell.style.width = SpeedModalDesignWidth;
            shell.style.height = SpeedModalDesignHeight;
            shell.style.flexShrink = 0;
            shell.style.flexDirection = FlexDirection.Column;
            shell.style.paddingLeft = 96; shell.style.paddingRight = 96;
            shell.style.paddingTop = 82; shell.style.paddingBottom = 66;
            shell.pickingMode = PickingMode.Position;
            var frameTex = Resources.Load<Texture2D>(SpeedArtRoot + SpeedArtFrame);
            if (frameTex != null)
            {
                PdOrnateFrameStyle.ApplySliced(shell, frameTex, SpeedFrameSlice, SpeedFrameSlice, SpeedFrameSlice, SpeedFrameSlice);
            }
            else
            {
                shell.style.backgroundColor = new Color(0.020f, 0.060f, 0.070f, 0.98f);
                SetBorderWidth(shell.style, 2f);
                SetBorderColor(shell.style, SpeedGoldVine);
                SetBorderRadius(shell.style, 14f);
            }
            shell.RegisterCallback<PointerDownEvent>(evt => evt.StopPropagation());

            // ── Cabeçalho: ícone principal + SPEED + resumo ──
            var header = new VisualElement { name = "speed_modal_header", pickingMode = PickingMode.Ignore };
            header.style.flexDirection = FlexDirection.Row;
            header.style.alignItems = Align.Center;
            header.style.flexShrink = 0;
            header.style.marginBottom = 10;

            var mainIcon = new VisualElement { name = "speed_modal_icon_main", pickingMode = PickingMode.Ignore };
            mainIcon.style.width = 74; mainIcon.style.height = 74;
            mainIcon.style.marginRight = 14;
            mainIcon.style.flexShrink = 0;
            var mainIconTex = Resources.Load<Texture2D>(SpeedArtRoot + SpeedArtIconMain);
            if (mainIconTex != null)
            {
                mainIcon.style.backgroundImage = new StyleBackground(mainIconTex);
                mainIcon.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Contain);
            }
            header.Add(mainIcon);

            var titleCol = new VisualElement { pickingMode = PickingMode.Ignore };
            titleCol.style.flexGrow = 1;
            titleCol.style.flexShrink = 1;
            var title = new Label("SPEED") { name = "speed_modal_title", pickingMode = PickingMode.Ignore };
            title.AddToClassList(PDDesignSystem.TypoFixedClass);
            title.style.fontSize = 34;
            title.style.unityFontStyleAndWeight = FontStyle.Bold;
            title.style.letterSpacing = 4f;
            title.style.color = CosmicTheme.Hex(0xE9FFF4);
            title.style.textShadow = CosmicUi.Glow(SpeedJade, 14f, 0.9f);
            title.style.marginTop = 0; title.style.marginBottom = 0;
            var sub = new Label(SpeedCardMicrocopy()) { name = "speed_modal_microcopy", pickingMode = PickingMode.Ignore };
            sub.style.fontSize = 14;
            sub.style.unityFontStyleAndWeight = FontStyle.Bold;
            sub.style.color = CosmicTheme.Hex(0xF2D38A);
            sub.style.textShadow = CosmicUi.Glow(SpeedGoldVine, 6f, 0.5f);
            sub.style.marginTop = 0; sub.style.marginBottom = 0;
            titleCol.Add(title);
            titleCol.Add(sub);
            header.Add(titleCol);

            var closeBtn = new Button(CloseSpeedStatModal) { name = "speed_modal_close", text = "✕" };
            closeBtn.AddToClassList(PDDesignSystem.TypoFixedClass);
            closeBtn.style.width = 38; closeBtn.style.height = 38;
            closeBtn.style.fontSize = 18;
            closeBtn.style.color = CosmicTheme.Hex(0xCFFFEA);
            closeBtn.style.backgroundColor = new Color(0.02f, 0.10f, 0.09f, 0.85f);
            SetBorderWidth(closeBtn.style, 1.5f);
            SetBorderColor(closeBtn.style, CosmicTheme.WithAlpha(SpeedGoldVine, 0.85f));
            SetBorderRadius(closeBtn.style, 19f);
            SetPadding(closeBtn.style, 0f);
            closeBtn.tooltip = ST("Fechar (Esc)", "Close (Esc)");
            header.Add(closeBtn);
            shell.Add(header);

            // ── Corpo: [Vórtice com total] | [3 barras orgânicas] ──
            var body = new VisualElement { name = "speed_modal_body", pickingMode = PickingMode.Ignore };
            body.style.flexDirection = FlexDirection.Row;
            body.style.flexGrow = 1;
            body.style.alignItems = Align.Center;

            var left = new VisualElement { name = "speed_modal_total_col", pickingMode = PickingMode.Ignore };
            left.style.width = 270;
            left.style.flexShrink = 0;
            left.style.alignItems = Align.Center;
            left.style.justifyContent = Justify.Center;
            left.style.marginRight = 22;

            var orbWrap = new VisualElement { name = "speed_total_orb", pickingMode = PickingMode.Ignore };
            orbWrap.style.width = 236; orbWrap.style.height = 236;
            orbWrap.style.justifyContent = Justify.Center;
            orbWrap.style.alignItems = Align.Center;
            var ring = new VisualElement { name = "speed_total_vortex", pickingMode = PickingMode.Ignore };
            ring.style.position = Position.Absolute;
            ring.style.left = 0; ring.style.top = 0; ring.style.right = 0; ring.style.bottom = 0;
            var vortexTex = Resources.Load<Texture2D>(SpeedArtRoot + SpeedArtVortexOrb);
            if (vortexTex != null)
            {
                ring.style.backgroundImage = new StyleBackground(vortexTex);
                ring.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Contain);
            }
            _speedVortexRing = ring;
            orbWrap.Add(ring);

            var totalLbl = new Label(total.ToString()) { name = "speed_total_value", pickingMode = PickingMode.Ignore };
            totalLbl.AddToClassList(PDDesignSystem.TypoFixedClass);
            totalLbl.style.fontSize = 62;
            totalLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            totalLbl.style.unityTextAlign = TextAnchor.MiddleCenter;
            totalLbl.style.color = pendingDraft > 0 ? CosmicTheme.Hex(0xA8FFD6) : CosmicTheme.Hex(0xF4FFF9);
            totalLbl.style.textShadow = CosmicUi.Glow(SpeedJade, 18f, 0.95f);
            totalLbl.style.marginTop = 0; totalLbl.style.marginBottom = 0;
            orbWrap.Add(totalLbl);
            left.Add(orbWrap);

            var investedLbl = new Label(ST($"{current} ponto(s) investido(s)", $"{current} point(s) invested")) { pickingMode = PickingMode.Ignore };
            investedLbl.style.fontSize = 13;
            investedLbl.style.color = CosmicTheme.Hex(0xBFE9D8);
            investedLbl.style.unityTextAlign = TextAnchor.MiddleCenter;
            investedLbl.style.marginTop = 4; investedLbl.style.marginBottom = 0;
            left.Add(investedLbl);

            if (pendingDraft > 0)
            {
                var draftLbl = new Label(ST($"+{pendingDraft} em rascunho — salve para aplicar", $"+{pendingDraft} in draft — save to apply"))
                { name = "speed_modal_draft", pickingMode = PickingMode.Ignore };
                draftLbl.style.fontSize = 12;
                draftLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
                draftLbl.style.color = SpeedMint;
                draftLbl.style.textShadow = CosmicUi.Glow(SpeedJade, 8f, 0.8f);
                draftLbl.style.marginTop = 2; draftLbl.style.marginBottom = 0;
                left.Add(draftLbl);
            }

            // Controles: [-1] [+1] e SALVAR (mesmo fluxo de rascunho/salvar da aba Nível)
            var ctrl = new VisualElement { name = "speed_modal_controls" };
            ctrl.style.flexDirection = FlexDirection.Row;
            ctrl.style.alignItems = Align.Center;
            ctrl.style.justifyContent = Justify.Center;
            ctrl.style.marginTop = 10;
            ctrl.Add(BuildSpeedStepButton("speed_modal_minus", "-1", pendingDraft > 0, () => TryRefundAttributePoint(CoreAttributeType.Speed, 1),
                ST("Devolver -1 ponto do rascunho (−)", "Refund -1 draft point (−)")));
            var pointsLbl = new Label(ST($"{unspent} livre(s)", $"{unspent} free")) { name = "speed_modal_unspent", pickingMode = PickingMode.Ignore };
            pointsLbl.style.fontSize = 12.5f;
            pointsLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            pointsLbl.style.minWidth = 74;
            pointsLbl.style.unityTextAlign = TextAnchor.MiddleCenter;
            pointsLbl.style.color = unspent > 0 ? CosmicTheme.Gold : CosmicTheme.Hex(0x7F9C93);
            ctrl.Add(pointsLbl);
            ctrl.Add(BuildSpeedStepButton("speed_modal_plus", "+1", unspent > 0, () => TrySpendAttributePoint(CoreAttributeType.Speed, 1),
                ST("Investir +1 ponto em Speed (+)", "Invest +1 point in Speed (+)")));
            left.Add(ctrl);

            int pendingTotal = _unit != null ? _unit.TotalPendingAttributeDraftPoints : 0;
            var saveBtn = new Button(() => ConfirmAndSaveAttributeDistribution())
            {
                name = "speed_modal_save",
                text = pendingTotal > 0 ? ST($"✓ SALVAR PONTOS ({pendingTotal})", $"✓ SAVE POINTS ({pendingTotal})") : ST("✓ SALVO", "✓ SAVED")
            };
            PDDesignSystem.ApplyButtonStyle(saveBtn, pendingTotal > 0 ? PDButtonStyle.Gold : PDButtonStyle.Neutral, height: 34f);
            saveBtn.style.marginTop = 10;
            saveBtn.style.fontSize = 12.5f;
            saveBtn.SetEnabled(pendingTotal > 0);
            saveBtn.style.opacity = pendingTotal > 0 ? 1f : 0.5f;
            left.Add(saveBtn);
            body.Add(left);

            var barsCol = new VisualElement { name = "speed_modal_bars", pickingMode = PickingMode.Ignore };
            barsCol.style.flexGrow = 1;
            barsCol.style.flexShrink = 1;
            barsCol.style.justifyContent = Justify.Center;
            string[] icons = { SpeedArtIconMovement, SpeedArtIconArcane, SpeedArtIconHarvest };
            string[] keys = { "movement", "arcane", "harvest" };
            for (int i = 0; i < 3; i++)
                barsCol.Add(BuildSpeedOrganicBarRow(i, keys[i], icons[i], committed, current, preview));
            body.Add(barsCol);
            shell.Add(body);

            // ── Rodapé: tetos documentados ──
            var caps = new Label(ST(
                $"Tetos: Movimento +{SpeedStatRules.MovementMaxBonusPercent:0}% · Estudo Arcano +{SpeedStatRules.ArcaneStudyMaxBonusPercent:0}% · Coleta & Fazenda +{SpeedStatRules.HarvestMaxBonusPercent:0}%   ·   [+]/[−] distribui · [Enter] salva",
                $"Caps: Movement +{SpeedStatRules.MovementMaxBonusPercent:0}% · Arcane Study +{SpeedStatRules.ArcaneStudyMaxBonusPercent:0}% · Gathering & Farming +{SpeedStatRules.HarvestMaxBonusPercent:0}%   ·   [+]/[−] allocate · [Enter] save"))
            { name = "speed_modal_caps", pickingMode = PickingMode.Ignore };
            caps.style.fontSize = 11.5f;
            caps.style.color = CosmicTheme.Hex(0x8FBFB0);
            caps.style.unityTextAlign = TextAnchor.MiddleCenter;
            caps.style.flexShrink = 0;
            caps.style.marginTop = 6; caps.style.marginBottom = 0;
            shell.Add(caps);

            _speedModalBackdrop.Add(shell);
            FitSpeedModalToScreen();
        }

        private Button BuildSpeedStepButton(string name, string text, bool enabled, Action onClick, string tooltip)
        {
            var b = new Button(() => { onClick?.Invoke(); }) { name = name, text = "" };
            b.style.width = 44; b.style.height = 44;
            b.style.flexShrink = 0;
            b.style.justifyContent = Justify.Center;
            b.style.alignItems = Align.Center;
            b.style.backgroundColor = enabled ? new Color(0.03f, 0.20f, 0.15f, 0.96f) : new Color(0.03f, 0.07f, 0.07f, 0.55f);
            SetBorderWidth(b.style, enabled ? 1.8f : 1f);
            SetBorderColor(b.style, enabled ? SpeedGoldVine : new Color(0.35f, 0.45f, 0.42f, 0.35f));
            SetBorderRadius(b.style, 22f);
            SetPadding(b.style, 0f);
            b.style.opacity = enabled ? 1f : 0.45f;
            b.SetEnabled(enabled);
            b.tooltip = tooltip;
            var lbl = new Label(text) { pickingMode = PickingMode.Ignore };
            lbl.AddToClassList(PDDesignSystem.TypoFixedClass);
            lbl.style.fontSize = 16f;
            lbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            lbl.style.unityTextAlign = TextAnchor.MiddleCenter;
            lbl.style.color = enabled ? CosmicTheme.Hex(0xEFFFF7) : CosmicTheme.Hex(0x6C8A82);
            lbl.style.textShadow = CosmicUi.Glow(enabled ? SpeedJade : Color.black, 8f, 0.9f);
            lbl.style.marginTop = 0; lbl.style.marginBottom = 0;
            b.Add(lbl);
            b.RegisterCallback<PointerEnterEvent>(_ => { if (enabled) b.style.scale = new Scale(new Vector3(1.07f, 1.07f, 1f)); });
            b.RegisterCallback<PointerLeaveEvent>(_ => b.style.scale = new Scale(Vector3.one));
            return b;
        }

        private VisualElement BuildSpeedOrganicBarRow(int index, string key, string iconName, int committed, int current, int preview)
        {
            float now = SpeedBonusPercent(index, current);
            float saved = SpeedBonusPercent(index, committed);
            float next = SpeedBonusPercent(index, preview);
            float max = SpeedMaxPercent(index);
            bool capped = now >= max - 0.001f;

            var row = new VisualElement { name = "speed_bar_row_" + key, pickingMode = PickingMode.Ignore };
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;
            row.style.marginBottom = 14;
            row.tooltip = SpeedBarDescription(index);

            var icon = new VisualElement { name = "speed_bar_icon_" + key, pickingMode = PickingMode.Ignore };
            icon.style.width = 70; icon.style.height = 70;
            icon.style.flexShrink = 0;
            icon.style.marginRight = 14;
            var tex = Resources.Load<Texture2D>(SpeedArtRoot + iconName);
            if (tex != null)
            {
                icon.style.backgroundImage = new StyleBackground(tex);
                icon.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Contain);
            }
            row.Add(icon);

            var col = new VisualElement { pickingMode = PickingMode.Ignore };
            col.style.flexGrow = 1;
            col.style.flexShrink = 1;

            var top = new VisualElement { pickingMode = PickingMode.Ignore };
            top.style.flexDirection = FlexDirection.Row;
            top.style.justifyContent = Justify.SpaceBetween;
            top.style.alignItems = Align.FlexEnd;
            var nameLbl = new Label(SpeedBarName(index).ToUpperInvariant()) { pickingMode = PickingMode.Ignore };
            nameLbl.style.fontSize = 14.5f;
            nameLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            nameLbl.style.letterSpacing = 1.2f;
            nameLbl.style.color = CosmicTheme.Hex(0xE6FFF3);
            nameLbl.style.textShadow = CosmicUi.Glow(SpeedJade, 7f, 0.6f);
            nameLbl.style.marginTop = 0; nameLbl.style.marginBottom = 0;
            var valLbl = new Label(capped
                    ? $"+{FormatSpeedPct(now)} · {FormatSpeedMult(now)} · MAX"
                    : $"+{FormatSpeedPct(now)} · {FormatSpeedMult(now)}")
            { name = "speed_bar_value_" + key, pickingMode = PickingMode.Ignore };
            valLbl.AddToClassList(PDDesignSystem.TypoFixedClass);
            valLbl.style.fontSize = 15f;
            valLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            valLbl.style.color = capped ? CosmicTheme.Gold : CosmicTheme.Hex(0xF4FFF9);
            valLbl.style.marginTop = 0; valLbl.style.marginBottom = 0;
            top.Add(nameLbl);
            top.Add(valLbl);
            col.Add(top);

            var bar = new VisualElement { name = "speed_bar_" + key, pickingMode = PickingMode.Ignore };
            bar.style.height = 30;
            bar.style.marginTop = 3;
            bar.style.marginBottom = 2;
            int idx = index;
            bar.generateVisualContent += ctx =>
                PaintSpeedOrganicBar(ctx.painter2D, bar.layout.size, _speedShownFill[idx], _speedShownGhost[idx], _speedModalTime, idx);
            _speedAnimatedBars.Add(bar);
            col.Add(bar);

            float rise = next - saved;
            string previewText;
            if (rise > 0.001f)
                previewText = current > committed
                    ? ST($"▲ +{FormatSpeedPct(rise)} ao aplicar ({current - committed} pt) → +{FormatSpeedPct(next)}",
                         $"▲ +{FormatSpeedPct(rise)} when applied ({current - committed} pt) → +{FormatSpeedPct(next)}")
                    : ST($"▲ +{FormatSpeedPct(rise)} no próximo ponto → +{FormatSpeedPct(next)}",
                         $"▲ +{FormatSpeedPct(rise)} on the next point → +{FormatSpeedPct(next)}");
            else if (capped)
                previewText = ST($"Teto atingido (+{FormatSpeedPct(max)})", $"Cap reached (+{FormatSpeedPct(max)})");
            else
                previewText = ST($"+{FormatSpeedPct(SpeedPerPoint(index))} por ponto · teto +{FormatSpeedPct(max)}",
                                 $"+{FormatSpeedPct(SpeedPerPoint(index))} per point · cap +{FormatSpeedPct(max)}");
            var prevLbl = new Label(previewText) { name = "speed_bar_preview_" + key, pickingMode = PickingMode.Ignore };
            prevLbl.style.fontSize = 12f;
            prevLbl.style.unityFontStyleAndWeight = rise > 0.001f ? FontStyle.Bold : FontStyle.Normal;
            prevLbl.style.color = rise > 0.001f ? SpeedMint : CosmicTheme.Hex(0x93B8AC);
            prevLbl.style.textShadow = CosmicUi.Glow(rise > 0.001f ? SpeedJade : Color.black, 6f, rise > 0.001f ? 0.7f : 0.2f);
            prevLbl.style.marginTop = 0; prevLbl.style.marginBottom = 0;
            col.Add(prevLbl);

            row.Add(col);
            return row;
        }

        // =========================================================================
        // 2) BARRA ORGÂNICA (Painter2D): trilho de cipó · fantasma jade · fluxo esmeralda→menta · broto · faíscas
        // =========================================================================
        internal static void PaintSpeedOrganicBar(Painter2D p, Vector2 size, float fill, float ghost, float time, int seed)
        {
            float w = size.x, h = size.y;
            if (w < 24f || h < 8f) return;
            fill = Mathf.Clamp01(fill);
            ghost = Mathf.Clamp(ghost, fill, 1f);

            float cy = h * 0.5f;
            float trackH = Mathf.Min(h * 0.56f, 17f);
            float capR = trackH * 0.5f;
            float x0 = capR + 10f;            // espaço para as folhas das pontas
            float x1 = w - capR - 10f;
            float len = Mathf.Max(1f, x1 - x0);

            // 2.1 Trilho: canal de vidro jade escuro com contorno dourado e brilho teal interno
            p.lineCap = LineCap.Round;
            p.lineJoin = LineJoin.Round;
            p.strokeColor = CosmicTheme.WithAlpha(SpeedJade, 0.16f);
            p.lineWidth = trackH + 7f;
            StrokeSpeedLine(p, x0, x1, cy);
            p.strokeColor = CosmicTheme.WithAlpha(SpeedGoldVine, 0.92f);
            p.lineWidth = trackH + 2.6f;
            StrokeSpeedLine(p, x0, x1, cy);
            p.strokeColor = SpeedTrackDark;
            p.lineWidth = trackH;
            StrokeSpeedLine(p, x0, x1, cy);
            p.strokeColor = CosmicTheme.WithAlpha(SpeedJade, 0.20f);
            p.lineWidth = 1.4f;
            StrokeSpeedLine(p, x0, x1, cy - trackH * 0.30f);

            // 2.2 Cipós dourados entrelaçados ao longo do trilho (balanço sutil)
            float sway = Mathf.Sin(time * 0.9f + seed) * 0.6f;
            PaintSpeedVine(p, x0, x1, cy, trackH * 0.62f + sway, 0.055f, seed * 1.7f, CosmicTheme.WithAlpha(SpeedGoldVine, 0.62f), 1.25f);
            PaintSpeedVine(p, x0, x1, cy, trackH * 0.62f - sway, 0.055f, seed * 1.7f + Mathf.PI, CosmicTheme.WithAlpha(SpeedGoldVine, 0.42f), 1.0f);
            // folhinhas nos picos do cipó
            int leaves = Mathf.Max(3, Mathf.FloorToInt(len / 46f));
            for (int i = 0; i < leaves; i++)
            {
                float t = (i + 0.5f) / leaves;
                float lx = x0 + t * len;
                bool up = (i & 1) == 0;
                float ly = cy + (up ? -1f : 1f) * (trackH * 0.62f + 1.5f);
                float ang = (up ? -38f : 38f) + Mathf.Sin(time * 1.3f + i * 0.7f + seed) * 6f;
                PaintSpeedLeaf(p, new Vector2(lx, ly), 5.2f, ang, CosmicTheme.WithAlpha(Color.Lerp(SpeedGoldVine, SpeedJade, 0.35f), 0.78f));
            }
            // pontas em folha
            PaintSpeedLeaf(p, new Vector2(x0 - capR - 1f, cy), 7.5f, 180f, CosmicTheme.WithAlpha(SpeedGoldVine, 0.95f));
            PaintSpeedLeaf(p, new Vector2(x1 + capR + 1f, cy), 7.5f, 0f, CosmicTheme.WithAlpha(SpeedGoldVine, 0.95f));

            float fillX = x0 + fill * len;
            float ghostX = x0 + ghost * len;
            float innerW = trackH - 4f;

            // 2.3 Fantasma verde-jade (quanto sobe ao aplicar), pulsando suave
            if (ghostX > fillX + 0.6f)
            {
                float gp = 0.30f + 0.16f * (0.5f + 0.5f * Mathf.Sin(time * 3.1f));
                p.strokeColor = CosmicTheme.WithAlpha(SpeedMint, gp);
                p.lineWidth = innerW;
                p.BeginPath(); p.MoveTo(new Vector2(fillX, cy)); p.LineTo(new Vector2(ghostX, cy)); p.Stroke();
                p.strokeColor = CosmicTheme.WithAlpha(SpeedMint, gp * 0.55f);
                p.lineWidth = innerW + 5f;
                p.BeginPath(); p.MoveTo(new Vector2(fillX, cy)); p.LineTo(new Vector2(ghostX, cy)); p.Stroke();
            }

            // 2.4 Fluxo vivo: gradiente esmeralda→menta em fatias com cap redondo (sem degraus) + ondulação de energia
            if (fill > 0.004f)
            {
                int slices = Mathf.Clamp(Mathf.CeilToInt((fillX - x0) / 6f), 1, 96);
                float step = (fillX - x0) / slices;
                for (int s = 0; s < slices; s++)
                {
                    float a = x0 + s * step;
                    float b = a + step;
                    float t = (s + 0.5f) / slices;
                    float flow = 0.5f + 0.5f * Mathf.Sin((a * 0.045f) - time * 3.4f + seed);
                    Color c = Color.Lerp(SpeedEmerald, SpeedMint, Mathf.Clamp01(t * 0.85f + flow * 0.18f));
                    p.strokeColor = c;
                    p.lineWidth = innerW;
                    p.BeginPath(); p.MoveTo(new Vector2(a, cy)); p.LineTo(new Vector2(b, cy)); p.Stroke();
                }
                // brilho de vidro na metade de cima
                p.strokeColor = new Color(1f, 1f, 1f, 0.22f);
                p.lineWidth = 1.6f;
                p.BeginPath(); p.MoveTo(new Vector2(x0 + 2f, cy - innerW * 0.26f)); p.LineTo(new Vector2(Mathf.Max(x0 + 2f, fillX - 3f), cy - innerW * 0.26f)); p.Stroke();
                // fio dourado de seiva correndo dentro do fluxo
                PaintSpeedVine(p, x0, fillX, cy, innerW * 0.22f, 0.11f, -time * 2.2f + seed, CosmicTheme.WithAlpha(CosmicTheme.Hex(0xFFE7A6), 0.55f), 1.1f);

                // 2.5 Faíscas douradas viajando pelo fluxo
                for (int i = 0; i < 6; i++)
                {
                    float ph = Mathf.Repeat(time * (0.16f + i * 0.023f) + i * 0.173f + seed * 0.31f, 1f);
                    float sx = x0 + ph * (fillX - x0);
                    float sy = cy + Mathf.Sin(ph * 12.57f + i) * innerW * 0.30f;
                    float alpha = Mathf.Sin(ph * Mathf.PI) * 0.9f;
                    if (alpha > 0.05f)
                        PaintSpeedSparkle(p, new Vector2(sx, sy), 2.6f + (i % 3) * 0.7f, CosmicTheme.WithAlpha(CosmicTheme.Hex(0xFFF1BE), alpha));
                }

                // 2.6 Broto luminoso na ponta (respira)
                float pulse = 0.5f + 0.5f * Mathf.Sin(time * 2.6f + seed);
                Vector2 tip = new Vector2(fillX, cy);
                for (int g = 4; g >= 1; g--)
                {
                    p.fillColor = CosmicTheme.WithAlpha(SpeedMint, 0.08f + 0.05f * pulse);
                    p.BeginPath(); p.Arc(tip, innerW * (0.55f + g * 0.38f) * (0.92f + 0.12f * pulse), 0f, 360f); p.Fill();
                }
                PaintSpeedLeaf(p, tip + new Vector2(1.5f, 0f), innerW * 0.62f, -12f + Mathf.Sin(time * 1.8f) * 8f, CosmicTheme.WithAlpha(new Color(0.85f, 1f, 0.93f, 1f), 0.95f));
                p.fillColor = CosmicTheme.WithAlpha(Color.white, 0.75f + 0.25f * pulse);
                p.BeginPath(); p.Arc(tip, innerW * 0.20f, 0f, 360f); p.Fill();
            }
        }

        private static void StrokeSpeedLine(Painter2D p, float x0, float x1, float y)
        {
            p.BeginPath();
            p.MoveTo(new Vector2(x0, y));
            p.LineTo(new Vector2(x1, y));
            p.Stroke();
        }

        private static void PaintSpeedVine(Painter2D p, float x0, float x1, float cy, float amp, float freq, float phase, Color col, float width)
        {
            if (x1 - x0 < 2f) return;
            p.strokeColor = col;
            p.lineWidth = width;
            p.lineCap = LineCap.Round;
            p.BeginPath();
            const float stepPx = 4f;
            bool first = true;
            for (float x = x0; x <= x1 + 0.01f; x += stepPx)
            {
                float y = cy + Mathf.Sin((x - x0) * freq + phase) * amp;
                if (first) { p.MoveTo(new Vector2(x, y)); first = false; }
                else p.LineTo(new Vector2(x, y));
            }
            p.Stroke();
        }

        /// <summary>Folha em gota (duas curvas) apontando para <paramref name="angleDeg"/>.</summary>
        private static void PaintSpeedLeaf(Painter2D p, Vector2 basePt, float len, float angleDeg, Color col)
        {
            float r = angleDeg * Mathf.Deg2Rad;
            Vector2 dir = new Vector2(Mathf.Cos(r), Mathf.Sin(r));
            Vector2 nrm = new Vector2(-dir.y, dir.x);
            Vector2 tipPt = basePt + dir * len;
            Vector2 c1 = basePt + dir * (len * 0.45f) + nrm * (len * 0.42f);
            Vector2 c2 = basePt + dir * (len * 0.45f) - nrm * (len * 0.42f);
            p.fillColor = col;
            p.BeginPath();
            p.MoveTo(basePt);
            p.QuadraticCurveTo(c1, tipPt);
            p.QuadraticCurveTo(c2, basePt);
            p.ClosePath();
            p.Fill();
            // nervura
            p.strokeColor = CosmicTheme.WithAlpha(Color.white, col.a * 0.35f);
            p.lineWidth = 0.8f;
            p.BeginPath(); p.MoveTo(basePt); p.LineTo(basePt + dir * (len * 0.82f)); p.Stroke();
        }

        private static void PaintSpeedSparkle(Painter2D p, Vector2 c, float r, Color col)
        {
            p.fillColor = CosmicTheme.WithAlpha(col, col.a * 0.28f);
            p.BeginPath(); p.Arc(c, r * 1.25f, 0f, 360f); p.Fill();
            DrawFourPointStar(p, c, r, col);
        }
    }
}
