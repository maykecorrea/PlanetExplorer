using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Localization;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Presentation.Audio;
using PlanetDiscover.Presentation.Party;

namespace PlanetDiscover.Presentation.UI
{
    public sealed partial class DwarfMerchantAndBlacksmithModal
    {
        // =========================================================================
        // ESTADO DO SANTUARIO DAS GEMAS (3 COLUNAS FLEXBOX + 2 MODOS DEDICADOS)
        // =========================================================================
        private enum SanctuaryMode
        {
            Socket = 0,
            Fuse = 1
        }

        private const int SanctuaryVaultFilterAll = -1;
        private const int SanctuaryVaultFilterDestiny = 100;

        private SanctuaryMode _sanctuaryMode = SanctuaryMode.Socket;
        private int _sanctuaryVaultFilter = SanctuaryVaultFilterAll;
        private int _sanctuaryPreviewTier = 1;
        private bool _sanctuaryUseCrystalDust;

        private float _manometerTargetPct = 75f;
        private float _manometerDisplayPct = 75f;
        private float _manometerBasePct = 75f;
        private float _manometerVelocity;
        private bool _manometerIsRisky;

        private enum SanctuaryFusionState
        {
            Idle = 0,
            Charging = 1,
            Imploding = 2,
            SuccessPop = 3,
            FailFracture = 4
        }

        private sealed class SanctuaryFusionResultData
        {
            public bool IsSuccess;
            public GemFamily Family;
            public int PrevTier;
            public int NewTier;
            public string PrevGemId;
            public string ResultGemId;
            public string PrevGemName;
            public string ResultGemName;
            public string PrevStats;
            public string ResultStats;
            public int AppliedChancePct;
            public bool UsedCrystalDust;
            public int CostPaid;
            public string DetailMessage;
        }

        private SanctuaryFusionState _sanctuaryFusionState = SanctuaryFusionState.Idle;
        private float _sanctuaryFusionTimer;
        private string _sanctuaryPendingGemId = "";
        private int _sanctuaryPendingTier;
        private bool _sanctuaryPendingUseDust;

        private SanctuaryFusionResultData _sanctuaryResultModal;
        private float _sanctuaryResultElapsed;

        internal void ResetSanctuaryFusionState()
        {
            _sanctuaryFusionState = SanctuaryFusionState.Idle;
            _sanctuaryFusionTimer = 0f;
            _sanctuaryPendingGemId = "";
            _sanctuaryPendingTier = 0;
            _sanctuaryPendingUseDust = false;
            _sanctuaryResultModal = null;
            _sanctuaryResultElapsed = 0f;
        }

        private void BuildGemSanctuaryAaaView(VisualElement root)
        {
            EnsureGemWorkshopStyleSheet();

            var titleFont = CosmicNameStyle.DisplayFont;
            var bodyFont = PartyUiKit.BodyFont;
            var inv = _session?.Inventory;
            var squad = _session?.PlayerSquad;
            if (squad != null && squad.Count > 0)
                _selectedGemUnitIndex = Mathf.Clamp(_selectedGemUnitIndex, 0, squad.Count - 1);
            var unit = (squad != null && squad.Count > 0) ? squad[_selectedGemUnitIndex] : null;
            var partyUnits = CollectPartyUnitsForDestiny(unit);

            var ownedGems = CollectOwnedGemVaultEntries(inv);
            var ownedCrystals = CollectOwnedDestinyCrystalEntries(inv);

            // Valida selecao atual no Cofre (gema regular ou Cristal do Destino)
            bool selIsCrystal = !string.IsNullOrEmpty(_selectedGemId)
                                && ownedCrystals.Exists(c => string.Equals(c.CrystalId, _selectedGemId, StringComparison.OrdinalIgnoreCase));
            bool selIsRegular = !selIsCrystal
                                && !string.IsNullOrEmpty(_selectedGemId)
                                && ownedGems.Exists(e => string.Equals(e.GemId, _selectedGemId, StringComparison.OrdinalIgnoreCase));

            if (!selIsCrystal && !selIsRegular)
            {
                if (ownedGems.Count > 0)
                {
                    _selectedGemId = ownedGems[0].GemId;
                    selIsRegular = true;
                }
                else if (ownedCrystals.Count > 0)
                {
                    _selectedGemId = ownedCrystals[0].CrystalId;
                    selIsCrystal = true;
                }
                else
                {
                    _selectedGemId = "";
                }
            }

            if (selIsRegular && GemSocketManager.TryParseGemId(_selectedGemId, out var selFam, out int selT) && !_gemAltarShowCodex)
            {
                _selectedCodexGemFamily = selFam;
                _sanctuaryPreviewTier = Mathf.Clamp(selT, 1, GemSocketCatalog.TierCount);
            }

            // Se filtro estava em "Dest." mas o jogador nao tem mais nenhum cristal solto, volta para "Todas"
            if (_sanctuaryVaultFilter == SanctuaryVaultFilterDestiny && ownedCrystals.Count == 0)
                _sanctuaryVaultFilter = SanctuaryVaultFilterAll;

            EnsureValidSelectedGemSlot(unit);

            var pal = GemSanctuaryArt.GetPalette(_selectedCodexGemFamily);
            bool gemMenuLocked = GemVenue == GemWorkbenchVenue.MenuAnywhere && GemWorkbenchAccess.IsMenuLocked();

            int fuseablePairs = 0;
            for (int i = 0; i < ownedGems.Count; i++)
            {
                if (ownedGems[i].Quantity >= 2 && ownedGems[i].Tier < GemSocketCatalog.TierCount)
                    fuseablePairs++;
            }

            int activeFusionTier = Mathf.Clamp(_sanctuaryPreviewTier, 1, GemSocketCatalog.TierCount - 1);
            int baseManometerPct = GemSocketManager.GetFusionSuccessChancePercent(activeFusionTier);
            _manometerBasePct = baseManometerPct;
            if (_sanctuaryFusionState == SanctuaryFusionState.Idle)
            {
                _manometerTargetPct = _manometerBasePct;
                _manometerIsRisky = _manometerBasePct <= 20f;
            }

            // Viewport raiz full-bleed (sem trava 16:9 nem letterbox)
            var viewport = new VisualElement { name = "gem_workshop_root" };
            viewport.AddToClassList("pd-gs-viewport");
            viewport.EnableInClassList("pd-gw--locked", gemMenuLocked);

            viewport.RegisterCallback<GeometryChangedEvent>(e =>
            {
                if (e.newRect.width < 100f) return;
                GemModalFrameArt.ApplyResponsiveClasses(viewport, e.newRect.width);
            });

            var animatedRepaint = new List<VisualElement>();

            // Backdrop sutil + scrim obsidiana + brilho ambiente suave
            var altarBg = new VisualElement { name = "gem_sanctuary_altar_bg", pickingMode = PickingMode.Ignore };
            altarBg.AddToClassList("pd-gs-altar-bg");
            var altarTex = GemSanctuaryArt.LoadSprite(GemSanctuaryArt.TexAltarBg);
            if (altarTex != null)
                altarBg.style.backgroundImage = new StyleBackground(altarTex);
            viewport.Add(altarBg);

            var bgScrim = new VisualElement { name = "gem_sanctuary_bg_scrim", pickingMode = PickingMode.Ignore };
            bgScrim.AddToClassList("pd-gs-bg-scrim");
            viewport.Add(bgScrim);

            var atmosphere = new VisualElement { name = "gem_sanctuary_atmosphere", pickingMode = PickingMode.Ignore };
            atmosphere.AddToClassList("pd-gs-abs-fill");
            atmosphere.generateVisualContent += ctx =>
                GemSanctuaryArt.PaintWorkshopBackdropGlow(
                    ctx, GemModalFrameArt.LocalRect(atmosphere), pal, _gwArtTime, GetSanctuaryCharge01());
            viewport.Add(atmosphere);
            animatedRepaint.Add(atmosphere);

            // Faixa superior compacta de modos + pill de acesso
            viewport.Add(BuildSanctuaryModeRibbon(fuseablePairs, gemMenuLocked, titleFont, bodyFont));

            // Grade principal Flexbox de 3 colunas
            var columns = new VisualElement { name = "gem_sanctuary_columns" };
            columns.AddToClassList("pd-gs-columns");

            var leftPanel = BuildGemSanctuaryLeftColumn(
                squad, unit, inv, partyUnits, titleFont, bodyFont);
            columns.Add(leftPanel);

            VisualElement auraGoldEl = null;
            VisualElement auraCrimsonEl = null;
            VisualElement auraVortexEl = null;
            VisualElement coreGemFloatEl = null;
            VisualElement coreVfxEl = null;

            var centerPanel = BuildGemSanctuaryCenterColumn(
                unit, inv, ownedGems, ownedCrystals, partyUnits, pal, titleFont, bodyFont,
                animatedRepaint,
                out auraGoldEl,
                out auraCrimsonEl,
                out auraVortexEl,
                out coreGemFloatEl,
                out coreVfxEl);
            columns.Add(centerPanel);

            VisualElement gaugeNeedleEl;
            Label gaugePctLbl;
            var rightCol = BuildGemSanctuaryRightColumn(
                unit, inv, ownedGems, ownedCrystals, activeFusionTier, titleFont, bodyFont,
                out gaugeNeedleEl, out gaugePctLbl);
            columns.Add(rightCol);

            viewport.Add(columns);

            // Camada 50: Modal de resultado da fusao (Sucesso / Falha)
            VisualElement modalVfxEl = null;
            VisualElement modalCardEl = null;
            VisualElement modalAuraEl = null;
            if (_sanctuaryResultModal != null)
            {
                var modalOverlay = BuildGemSanctuaryResultModalOverlay(
                    _sanctuaryResultModal, titleFont, bodyFont,
                    out modalVfxEl, out modalCardEl, out modalAuraEl);
                viewport.Add(modalOverlay);
                if (modalVfxEl != null) animatedRepaint.Add(modalVfxEl);
                var modalGemStage = modalOverlay.Q("gem_sanctuary_modal_gem_stage");
                if (modalGemStage != null) animatedRepaint.Add(modalGemStage);
            }

            // Camada de VFX legada (compatibilidade com ApplyForgeVfxVisualState)
            var gemBurst = new VisualElement { name = "GemWorkshopUpgradeVfxLayer", pickingMode = PickingMode.Ignore };
            gemBurst.AddToClassList("pd-gs-abs-fill");
            gemBurst.style.display = DisplayStyle.None;
            viewport.Add(gemBurst);
            _gemBurstOverlay = gemBurst;

            // Ticker unico de animacao (~30 fps)
            _gwArtTicker?.Pause();
            _gwArtTicker = viewport.schedule.Execute(() =>
            {
                const float dt = 0.033f;
                _gwArtTime += dt;

                // 1. Fisica de mola + micro-tremor no ponteiro do manometro
                float force = (_manometerTargetPct - _manometerDisplayPct) * 22f;
                _manometerVelocity = (_manometerVelocity + force * dt) * Mathf.Exp(-6.2f * dt);
                _manometerDisplayPct = Mathf.Clamp(_manometerDisplayPct + _manometerVelocity * dt, 0f, 100f);

                float charge01 = GetSanctuaryCharge01();
                float jitterDeg = 0f;
                if (_manometerIsRisky)
                    jitterDeg += Mathf.Sin(_gwArtTime * 28f) * 1.45f + Mathf.Sin(_gwArtTime * 43f) * 0.55f;
                if (charge01 > 0.01f)
                    jitterDeg += Mathf.Sin(_gwArtTime * 52f) * (3.4f * charge01);

                float rate01 = Mathf.Clamp01(_manometerDisplayPct / 100f);
                float needleDeg = -125f + (1f - rate01) * 250f + jitterDeg;
                if (gaugeNeedleEl != null)
                    gaugeNeedleEl.style.rotate = new StyleRotate(new Rotate(Angle.Degrees(needleDeg)));
                if (gaugePctLbl != null)
                    gaugePctLbl.text = $"{Mathf.RoundToInt(_manometerDisplayPct)}%";

                // 2. Rotacao das auras hexagonais no modo Fusao
                float spinMult = 1f + charge01 * 4.5f;
                Color reactivePrimary = GemSanctuaryArt.ResolveReactivePrimary(pal, _gwArtTime);
                Color reactiveSecondary = GemSanctuaryArt.ResolveReactiveSecondary(pal, _gwArtTime);

                if (auraGoldEl != null)
                {
                    auraGoldEl.style.rotate = new StyleRotate(new Rotate(Angle.Degrees(_gwArtTime * 16f * spinMult)));
                    auraGoldEl.style.unityBackgroundImageTintColor = GemSanctuaryArt.WithA(reactivePrimary, 0.88f + charge01 * 0.12f);
                }
                if (auraCrimsonEl != null)
                {
                    auraCrimsonEl.style.rotate = new StyleRotate(new Rotate(Angle.Degrees(-_gwArtTime * 24f * spinMult)));
                    auraCrimsonEl.style.unityBackgroundImageTintColor = GemSanctuaryArt.WithA(reactiveSecondary, 0.68f + charge01 * 0.28f);
                }
                if (auraVortexEl != null)
                {
                    auraVortexEl.style.rotate = new StyleRotate(new Rotate(Angle.Degrees(_gwArtTime * 36f * spinMult)));
                    auraVortexEl.style.unityBackgroundImageTintColor = GemSanctuaryArt.WithA(Color.Lerp(reactivePrimary, Color.white, 0.35f), 0.56f + charge01 * 0.38f);
                }

                // 3. Coreografia de fusao (~1.4s)
                UpdateSanctuaryFusionChoreography(dt, coreGemFloatEl, coreVfxEl, inv);

                // 4. Animacao de entrada do modal de resultado
                if (_sanctuaryResultModal != null)
                {
                    _sanctuaryResultElapsed += dt;
                    if (modalAuraEl != null)
                        modalAuraEl.style.rotate = new StyleRotate(new Rotate(Angle.Degrees(_gwArtTime * 22f)));
                    if (modalCardEl != null)
                    {
                        float e = _sanctuaryResultElapsed;
                        if (_sanctuaryResultModal.IsSuccess)
                        {
                            float sc = e < 0.24f
                                ? Mathf.Lerp(0.76f, 1.04f, e / 0.24f)
                                : (e < 0.42f ? Mathf.Lerp(1.04f, 1.00f, (e - 0.24f) / 0.18f) : 1f);
                            modalCardEl.style.scale = new StyleScale(new Scale(new Vector3(sc, sc, 1f)));
                        }
                        else
                        {
                            float shake = e < 0.45f ? Mathf.Sin(e * 62f) * 10f * (1f - e / 0.45f) : 0f;
                            float sc = e < 0.20f ? Mathf.Lerp(0.88f, 1.00f, e / 0.20f) : 1f;
                            modalCardEl.style.translate = new StyleTranslate(new Translate(shake, 0f));
                            modalCardEl.style.scale = new StyleScale(new Scale(new Vector3(sc, sc, 1f)));
                        }
                    }
                }

                for (int i = 0; i < animatedRepaint.Count; i++)
                    animatedRepaint[i]?.MarkDirtyRepaint();
            }).Every(33);

            root.Add(viewport);
            ApplyForgeVfxVisualState();
        }

        // =========================================================================
        // FAIXA SUPERIOR DE MODOS (ENGASTAR | FUNDIR 2→1 | STATUS DE ACESSO)
        // =========================================================================
        private VisualElement BuildSanctuaryModeRibbon(
            int fuseablePairs,
            bool gemMenuLocked,
            Font titleFont,
            Font bodyFont)
        {
            var ribbon = new VisualElement { name = "gem_sanctuary_mode_ribbon" };
            ribbon.AddToClassList("pd-gs-mode-ribbon");

            var tabs = new VisualElement();
            tabs.AddToClassList("pd-gs-mode-tabs");

            var socketTab = new Button(() =>
            {
                if (_sanctuaryMode == SanctuaryMode.Socket) return;
                _sanctuaryMode = SanctuaryMode.Socket;
                RebuildView();
            })
            { name = "btn_gem_mode_socket" };
            socketTab.AddToClassList("pd-gs-mode-tab");
            if (_sanctuaryMode == SanctuaryMode.Socket) socketTab.AddToClassList("pd-gs-mode-tab--active");
            AddSanctuarySpriteIcon(socketTab, GemSanctuaryArt.TexIconTabGems, "pd-gs-mode-tab-icon");
            var socketLbl = new Label("ENGASTAR GEMAS") { pickingMode = PickingMode.Ignore };
            socketLbl.AddToClassList("pd-gs-mode-tab-lbl");
            ApplyHubFont(socketLbl, titleFont);
            socketTab.Add(socketLbl);
            tabs.Add(socketTab);

            var fuseTab = new Button(() =>
            {
                if (_sanctuaryMode == SanctuaryMode.Fuse) return;
                _sanctuaryMode = SanctuaryMode.Fuse;
                RebuildView();
            })
            { name = "btn_gem_mode_fuse" };
            fuseTab.AddToClassList("pd-gs-mode-tab");
            if (_sanctuaryMode == SanctuaryMode.Fuse) fuseTab.AddToClassList("pd-gs-mode-tab--active");
            AddSanctuarySpriteIcon(fuseTab, GemSanctuaryArt.TexIconReactorEmblem, "pd-gs-mode-tab-icon");
            var fuseLbl = new Label("FUNDIR GEMAS (2→1)") { pickingMode = PickingMode.Ignore };
            fuseLbl.AddToClassList("pd-gs-mode-tab-lbl");
            ApplyHubFont(fuseLbl, titleFont);
            fuseTab.Add(fuseLbl);
            if (fuseablePairs > 0)
            {
                var badge = new Label(fuseablePairs.ToString()) { pickingMode = PickingMode.Ignore };
                badge.AddToClassList("pd-gs-mode-badge");
                ApplyHubFont(badge, bodyFont);
                fuseTab.Add(badge);
            }
            tabs.Add(fuseTab);

            ribbon.Add(tabs);

            string accessTxt = GemVenue == GemWorkbenchVenue.DwarfWorkshop
                ? "OFICINA DO ANÃO · ACESSO LIVRE"
                : (gemMenuLocked ? "MENU REMOTO · PREMIUM" : "MENU REMOTO · ATIVO");
            var accessPill = new Label(accessTxt) { pickingMode = PickingMode.Ignore };
            accessPill.AddToClassList("pd-gs-access-pill");
            if (gemMenuLocked) accessPill.AddToClassList("pd-gs-access-pill--locked");
            ApplyHubFont(accessPill, bodyFont);
            ribbon.Add(accessPill);

            return ribbon;
        }

        // =========================================================================
        // COLUNA ESQUERDA — HEROI, RESUMO DE BONUS E EQUIPAMENTOS COM ENCAIXES
        // =========================================================================
        private VisualElement BuildGemSanctuaryLeftColumn(
            IReadOnlyList<CombatUnitState> squad,
            CombatUnitState unit,
            InventorySystem inv,
            List<CombatUnitState> partyUnits,
            Font titleFont,
            Font bodyFont)
        {
            var panel = new VisualElement { name = "gem_sanctuary_equip_panel" };
            panel.AddToClassList("pd-gs-panel");
            panel.AddToClassList("pd-gs-col-left");

            var bonusTotals = unit != null ? GemSocketRules.AggregateActiveGemBonuses(unit) : new GemBonusTotals();

            var head = new VisualElement();
            head.AddToClassList("pd-gs-panel-head");
            var headTitles = new VisualElement();
            headTitles.AddToClassList("pd-gs-panel-head-stack");
            var hTitle = new Label("HERÓI & EQUIPAMENTOS");
            hTitle.AddToClassList("pd-gs-panel-title");
            ApplyHubFont(hTitle, titleFont);
            headTitles.Add(hTitle);
            var hSub = new Label("SELECIONE UM ENCAIXE");
            hSub.AddToClassList("pd-gs-panel-kicker");
            ApplyHubFont(hSub, bodyFont);
            headTitles.Add(hSub);
            head.Add(headTitles);

            var activeChip = new Label($"{bonusTotals.Count} ATIVA(S)");
            activeChip.AddToClassList("pd-gs-count-chip");
            ApplyHubFont(activeChip, bodyFont);
            head.Add(activeChip);
            panel.Add(head);

            // Barra de selecao de herois do grupo
            if (squad != null && squad.Count > 0)
            {
                var heroBar = new VisualElement();
                heroBar.AddToClassList("pd-gs-hero-bar");
                for (int i = 0; i < squad.Count; i++)
                {
                    var u = squad[i];
                    if (u == null) continue;
                    int capIdx = i;
                    bool isActiveHero = i == _selectedGemUnitIndex;

                    var pill = new Button(() =>
                    {
                        if (_selectedGemUnitIndex == capIdx) return;
                        _selectedGemUnitIndex = capIdx;
                        _selectedGemSocketIndex = 0;
                        RebuildView();
                    })
                    { name = $"gem_sanctuary_hero_{i}" };
                    pill.AddToClassList("pd-gs-hero-pill");
                    if (isActiveHero) pill.AddToClassList("pd-gs-hero-pill--active");

                    var portTex = ResolveGemWorkshopHeroPortrait(u);
                    if (portTex != null)
                    {
                        var pImg = new Image { image = portTex, scaleMode = ScaleMode.ScaleAndCrop, pickingMode = PickingMode.Ignore };
                        pImg.AddToClassList("pd-gs-hero-portrait");
                        pill.Add(pImg);
                    }

                    var meta = new VisualElement { pickingMode = PickingMode.Ignore };
                    meta.AddToClassList("pd-gs-hero-meta");
                    var nLbl = new Label(u.Name ?? "Herói") { pickingMode = PickingMode.Ignore };
                    nLbl.AddToClassList("pd-gs-hero-name");
                    ApplyHubFont(nLbl, bodyFont);
                    meta.Add(nLbl);
                    var lvLbl = new Label($"Nv.{u.Level}") { pickingMode = PickingMode.Ignore };
                    lvLbl.AddToClassList("pd-gs-hero-sub");
                    ApplyHubFont(lvLbl, bodyFont);
                    meta.Add(lvLbl);
                    pill.Add(meta);
                    heroBar.Add(pill);
                }
                panel.Add(heroBar);
            }

            // Resumo consolidado de bonus ativos no heroi
            var bonusBox = new VisualElement();
            bonusBox.AddToClassList("pd-gs-bonus-box");
            var bHead = new Label($"BÔNUS ATIVO — {(unit != null ? (unit.Name ?? "Herói").ToUpperInvariant() : "HERÓI")}");
            bHead.AddToClassList("pd-gs-bonus-head");
            ApplyHubFont(bHead, bodyFont);
            bonusBox.Add(bHead);
            var bBody = new Label(BuildGemWorkshopBonusSummaryText(bonusTotals));
            bBody.AddToClassList("pd-gs-bonus-body");
            ApplyHubFont(bBody, bodyFont);
            bonusBox.Add(bBody);
            panel.Add(bonusBox);

            var scroll = new ScrollView(ScrollViewMode.Vertical);
            scroll.AddToClassList("pd-gs-scroll");
            scroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;

            GameLanguage lang = LocalizationCatalog.ActiveLanguage;
            var hexGoldTex = GemSanctuaryArt.LoadSprite(GemSanctuaryArt.TexHexSocketGold);
            var hexIronTex = GemSanctuaryArt.LoadSprite(GemSanctuaryArt.TexHexSocketIron);

            var socketableItems = new List<EquipmentSlot>();
            var noSocketItems = new List<EquipmentSlot>();

            if (unit != null)
            {
                for (int s = 0; s < GemSocketRules.SocketableSlots.Length; s++)
                {
                    var slot = GemSocketRules.SocketableSlots[s];
                    string eqId = EquipmentManager.GetEquippedItemId(unit, slot);
                    if (string.IsNullOrEmpty(eqId)) continue;
                    int maxNormal = GemSocketManager.GetMaxPossibleSlotCount(unit, slot);
                    bool isSword = slot == EquipmentSlot.Weapon && DestinyCrystalGems.IsSwordOfDestiny(eqId);
                    if (maxNormal > 0 || isSword)
                        socketableItems.Add(slot);
                    else
                        noSocketItems.Add(slot);
                }
            }

            for (int idx = 0; idx < socketableItems.Count; idx++)
            {
                var slot = socketableItems[idx];
                string eqId = EquipmentManager.GetEquippedItemId(unit, slot);
                var eqDef = ItemCatalog.Get(eqId)
                            ?? ItemCatalog.Get(eqId.Trim().ToLowerInvariant());
                bool isHistorical = HistoricalItemRules.IsHistorical(eqDef);
                bool isSwordOfDestiny = slot == EquipmentSlot.Weapon && DestinyCrystalGems.IsSwordOfDestiny(eqId);

                var socketViews = GemSocketRules.GetSocketViews(unit, slot);
                int unlocked = GemSocketManager.GetUnlockedSlotCount(unit, slot);
                int filled = 0;
                for (int i = 0; i < socketViews.Count; i++)
                    if (socketViews[i].Unlocked && !socketViews[i].IsEmpty) filled++;

                bool isSelectedCard = slot == _selectedGemSlot;
                var card = new VisualElement { name = $"gem_sanctuary_eq_card_{slot}" };
                card.AddToClassList("pd-gs-eq-card");
                if (isSelectedCard) card.AddToClassList("pd-gs-eq-card--active");
                if (isHistorical)
                {
                    Color histBorder = new Color(
                        HistoricalItemRules.ColorR,
                        HistoricalItemRules.ColorG,
                        HistoricalItemRules.ColorB,
                        isSelectedCard ? 0.90f : 0.45f);
                    SetForgeBorder(card, isSelectedCard ? 1.4f : 1.0f, histBorder, 6f);
                }

                var topRow = new VisualElement();
                topRow.AddToClassList("pd-gs-eq-top");

                var iconWrap = new VisualElement();
                iconWrap.AddToClassList("pd-gs-eq-icon-wrap");
                if (isHistorical)
                {
                    Color histIconBorder = new Color(
                        HistoricalItemRules.ColorR,
                        HistoricalItemRules.ColorG,
                        HistoricalItemRules.ColorB,
                        isSelectedCard ? 0.95f : 0.72f);
                    SetForgeBorder(iconWrap, isSelectedCard ? 1.5f : 1.2f, histIconBorder, 5f);
                }
                var eqTex = SplitCharacterModalPanel.ResolveItemIconTexture(eqId) ?? GemSanctuaryArt.LoadFallbackEquipIcon(slot);
                if (eqTex != null)
                {
                    var eqImg = new Image { image = eqTex, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                    eqImg.AddToClassList("pd-gs-eq-icon");
                    iconWrap.Add(eqImg);
                }
                topRow.Add(iconWrap);

                var meta = new VisualElement();
                meta.AddToClassList("pd-gs-eq-meta");
                string eqNameTxt = ResolveLocalizedEquipmentName(eqDef, eqId, isHistorical, lang);
                var eqName = new Label(eqNameTxt.ToUpperInvariant());
                if (lang != GameLanguage.BR) eqName.userData = PreLocalizedText.Marker;
                eqName.AddToClassList("pd-gs-eq-name");
                if (isHistorical)
                    eqName.style.color = new StyleColor(new Color(HistoricalItemRules.ColorR, HistoricalItemRules.ColorG, HistoricalItemRules.ColorB));
                ApplyHubFont(eqName, titleFont);
                meta.Add(eqName);

                string slotLbl = GetSanctuarySlotLabel(slot, lang);
                string tierTag = isHistorical
                    ? $" · {HistoricalItemRules.TierLabel(lang)}"
                    : (eqDef != null && (int)eqDef.RarityTier > 0 ? $" · T{(int)eqDef.RarityTier}" : "");
                var eqSub = new Label($"{slotLbl}{tierTag}");
                if (lang != GameLanguage.BR) eqSub.userData = PreLocalizedText.Marker;
                eqSub.AddToClassList("pd-gs-eq-sub");
                ApplyHubFont(eqSub, bodyFont);
                meta.Add(eqSub);
                topRow.Add(meta);

                var countChip = new Label($"{filled}/{unlocked}");
                countChip.AddToClassList("pd-gs-eq-count");
                ApplyHubFont(countChip, bodyFont);
                topRow.Add(countChip);
                card.Add(topRow);

                // Encaixes normais (clicar apenas seleciona o encaixe e entra no modo Engastar!)
                if (socketViews.Count > 0)
                {
                    var grid = new VisualElement();
                    grid.AddToClassList("pd-gs-socket-grid");
                    for (int i = 0; i < socketViews.Count; i++)
                    {
                        var sv = socketViews[i];
                        if (!sv.Unlocked)
                        {
                            var lockedChip = new VisualElement();
                            lockedChip.AddToClassList("pd-gs-sock-chip--locked");
                            string lt = sv.UnlockLevel > 0 ? $"Enc. {sv.DisplayNumber} · Nv.{sv.UnlockLevel}" : $"Enc. {sv.DisplayNumber} · Bloq.";
                            var lLbl = new Label(lt);
                            lLbl.AddToClassList("pd-gs-sock-chip-txt");
                            ApplyHubFont(lLbl, bodyFont);
                            lockedChip.Add(lLbl);
                            grid.Add(lockedChip);
                            continue;
                        }

                        var capSlot = slot;
                        int capSock = sv.Index;
                        bool isFilled = !sv.IsEmpty;
                        bool isSelectedSock = isSelectedCard && _selectedGemSocketIndex == sv.Index;

                        var chip = new Button(() =>
                        {
                            _selectedGemSlot = capSlot;
                            _selectedGemSocketIndex = capSock;
                            _sanctuaryMode = SanctuaryMode.Socket;
                            RebuildView();
                        })
                        { name = $"gem_socket_btn_{slot}_{sv.Index}" };
                        chip.AddToClassList("pd-gs-sock-chip");
                        chip.AddToClassList(isFilled ? "pd-gs-sock-chip--filled" : "pd-gs-sock-chip--empty");
                        if (isSelectedSock) chip.AddToClassList("pd-gs-sock-chip--selected");

                        Texture2D chipTex = null;
                        string chipText;
                        if (isFilled && GemSocketManager.TryParseGemId(sv.GemItemId, out var gFam, out int gTier))
                        {
                            chipTex = GemSanctuaryArt.LoadTierGemTexture(gFam, gTier);
                            chipText = $"{GetFamilyShortName(gFam)} T{gTier}";
                        }
                        else if (isFilled)
                        {
                            chipTex = SplitCharacterModalPanel.ResolveItemIconTexture(sv.GemItemId) ?? hexGoldTex;
                            chipText = GemSocketRules.GemName(sv.GemItemId, LocalizationCatalog.IsPortuguese(lang));
                        }
                        else
                        {
                            chipTex = isSelectedSock ? hexGoldTex : hexIronTex;
                            chipText = $"Enc. {sv.DisplayNumber} · Livre";
                        }

                        if (chipTex != null)
                        {
                            var cImg = new Image { image = chipTex, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                            cImg.AddToClassList("pd-gs-sock-chip-icon");
                            chip.Add(cImg);
                        }
                        var cLbl = new Label(chipText) { pickingMode = PickingMode.Ignore };
                        cLbl.AddToClassList("pd-gs-sock-chip-txt");
                        ApplyHubFont(cLbl, bodyFont);
                        chip.Add(cLbl);
                        grid.Add(chip);
                    }
                    card.Add(grid);
                }

                // Cristais do Destino (quando a Espada do Destino esta equipada)
                if (isSwordOfDestiny)
                {
                    var dViews = GemSocketRules.GetDestinySocketViews(unit, inv, partyUnits);
                    if (dViews.Count > 0)
                    {
                        int filledD = 0;
                        for (int i = 0; i < dViews.Count; i++)
                            if (!dViews[i].IsEmpty) filledD++;

                        var dHead = new Label($"CRISTAIS DO DESTINO ({filledD}/{dViews.Count})");
                        dHead.AddToClassList("pd-gs-destiny-head");
                        ApplyHubFont(dHead, bodyFont);
                        card.Add(dHead);

                        var dGrid = new VisualElement();
                        dGrid.AddToClassList("pd-gs-socket-grid");
                        for (int i = 0; i < dViews.Count; i++)
                        {
                            var dv = dViews[i];
                            bool isFilledD = !dv.IsEmpty;
                            bool isObtained = dv.DestinyObtained || isFilledD;
                            string dName = DestinyCrystalGems.NameOf(dv.DestinyCrystalId, LocalizationCatalog.IsPortuguese(lang));
                            string shortD = $"#{dv.DestinyFragmentNumber} {ShortenLabel(dName, 12)}";

                            if (!isObtained)
                            {
                                var lockedD = new VisualElement();
                                lockedD.AddToClassList("pd-gs-sock-chip--locked");
                                var lLbl = new Label($"#{dv.DestinyFragmentNumber} · Não obt.");
                                lLbl.AddToClassList("pd-gs-sock-chip-txt");
                                ApplyHubFont(lLbl, bodyFont);
                                lockedD.Add(lLbl);
                                dGrid.Add(lockedD);
                                continue;
                            }

                            var capSlot = slot;
                            int capSock = dv.Index;
                            string capCrystalId = dv.DestinyCrystalId;
                            bool isSelectedD = isSelectedCard && _selectedGemSocketIndex == dv.Index;

                            var dChip = new Button(() =>
                            {
                                _selectedGemSlot = capSlot;
                                _selectedGemSocketIndex = capSock;
                                _sanctuaryMode = SanctuaryMode.Socket;
                                if (!string.IsNullOrEmpty(capCrystalId) && inv != null && inv.GetCount(capCrystalId) > 0)
                                    _selectedGemId = capCrystalId;
                                RebuildView();
                            })
                            { name = $"gem_destiny_btn_{dv.Index}" };
                            dChip.AddToClassList("pd-gs-sock-chip");
                            dChip.AddToClassList("pd-gs-sock-chip--destiny");
                            dChip.AddToClassList(isFilledD ? "pd-gs-sock-chip--filled" : "pd-gs-sock-chip--empty");
                            if (isSelectedD) dChip.AddToClassList("pd-gs-sock-chip--selected");

                            var dTex = SplitCharacterModalPanel.ResolveItemIconTexture(dv.DestinyCrystalId)
                                       ?? (isFilledD ? hexGoldTex : hexIronTex);
                            if (dTex != null)
                            {
                                var dImg = new Image { image = dTex, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                                dImg.AddToClassList("pd-gs-sock-chip-icon");
                                dChip.Add(dImg);
                            }
                            var dLbl = new Label(isFilledD ? $"{shortD} ✓" : shortD) { pickingMode = PickingMode.Ignore };
                            dLbl.AddToClassList("pd-gs-sock-chip-txt");
                            ApplyHubFont(dLbl, bodyFont);
                            dChip.Add(dLbl);
                            dGrid.Add(dChip);
                        }
                        card.Add(dGrid);
                    }
                }

                scroll.Add(card);
            }

            if (socketableItems.Count == 0)
            {
                var emptyEq = new VisualElement();
                emptyEq.AddToClassList("pd-gs-eq-card");
                emptyEq.AddToClassList("pd-gs-eq-card--muted");
                var eLbl = new Label("Nenhum equipamento com encaixe equipado neste herói.");
                eLbl.AddToClassList("pd-gs-bonus-body");
                ApplyHubFont(eLbl, bodyFont);
                emptyEq.Add(eLbl);
                scroll.Add(emptyEq);
            }

            // Grupo discreto para itens equipados sem encaixes
            if (noSocketItems.Count > 0)
            {
                var divLbl = new Label($"SEM ENCAIXE ({noSocketItems.Count})");
                divLbl.AddToClassList("pd-gs-section-divider");
                ApplyHubFont(divLbl, bodyFont);
                scroll.Add(divLbl);

                for (int i = 0; i < noSocketItems.Count; i++)
                {
                    var slot = noSocketItems[i];
                    string eqId = EquipmentManager.GetEquippedItemId(unit, slot);
                    var eqDef = ItemCatalog.Get(eqId) ?? ItemCatalog.Get(eqId.Trim().ToLowerInvariant());
                    bool isHist = HistoricalItemRules.IsHistorical(eqDef);

                    var mutedCard = new VisualElement();
                    mutedCard.AddToClassList("pd-gs-eq-card");
                    mutedCard.AddToClassList("pd-gs-eq-card--muted");

                    var row = new VisualElement();
                    row.AddToClassList("pd-gs-eq-top");
                    var iconWrap = new VisualElement();
                    iconWrap.AddToClassList("pd-gs-eq-icon-wrap");
                    var eqTex = SplitCharacterModalPanel.ResolveItemIconTexture(eqId) ?? GemSanctuaryArt.LoadFallbackEquipIcon(slot);
                    if (eqTex != null)
                    {
                        var img = new Image { image = eqTex, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                        img.AddToClassList("pd-gs-eq-icon");
                        iconWrap.Add(img);
                    }
                    row.Add(iconWrap);

                    var meta = new VisualElement();
                    meta.AddToClassList("pd-gs-eq-meta");
                    var nLbl = new Label(ResolveLocalizedEquipmentName(eqDef, eqId, isHist, lang));
                    if (lang != GameLanguage.BR) nLbl.userData = PreLocalizedText.Marker;
                    nLbl.AddToClassList("pd-gs-eq-name");
                    ApplyHubFont(nLbl, bodyFont);
                    meta.Add(nLbl);
                    var sLbl = new Label($"{GetSanctuarySlotLabel(slot, lang)} · 0 encaixes");
                    if (lang != GameLanguage.BR) sLbl.userData = PreLocalizedText.Marker;
                    sLbl.AddToClassList("pd-gs-eq-sub");
                    ApplyHubFont(sLbl, bodyFont);
                    meta.Add(sLbl);
                    row.Add(meta);
                    mutedCard.Add(row);
                    scroll.Add(mutedCard);
                }
            }

            panel.Add(scroll);
            return panel;
        }

        // =========================================================================
        // COLUNA CENTRAL — MODO ENGASTAR | MODO FUNDIR (2→1)
        // =========================================================================
        private VisualElement BuildGemSanctuaryCenterColumn(
            CombatUnitState unit,
            InventorySystem inv,
            List<GemVaultEntry> ownedGems,
            List<DestinyCrystalVaultEntry> ownedCrystals,
            List<CombatUnitState> partyUnits,
            GemSanctuaryArt.GemSanctuaryPalette pal,
            Font titleFont,
            Font bodyFont,
            List<VisualElement> animatedRepaint,
            out VisualElement auraGoldEl,
            out VisualElement auraCrimsonEl,
            out VisualElement auraVortexEl,
            out VisualElement coreGemFloatEl,
            out VisualElement coreVfxEl)
        {
            auraGoldEl = null;
            auraCrimsonEl = null;
            auraVortexEl = null;
            coreGemFloatEl = null;
            coreVfxEl = null;

            var panel = new VisualElement { name = "gem_sanctuary_center_panel" };
            panel.AddToClassList("pd-gs-panel");
            panel.AddToClassList("pd-gs-col-center");

            if (_sanctuaryMode == SanctuaryMode.Fuse)
            {
                BuildSanctuaryFuseWorkbench(
                    panel, inv, ownedGems, pal, titleFont, bodyFont, animatedRepaint,
                    out auraGoldEl, out auraCrimsonEl, out auraVortexEl, out coreGemFloatEl, out coreVfxEl);
            }
            else
            {
                BuildSanctuarySocketWorkbench(
                    panel, unit, inv, ownedGems, ownedCrystals, partyUnits, titleFont, bodyFont);
            }

            return panel;
        }

        private void BuildSanctuarySocketWorkbench(
            VisualElement panel,
            CombatUnitState unit,
            InventorySystem inv,
            List<GemVaultEntry> ownedGems,
            List<DestinyCrystalVaultEntry> ownedCrystals,
            List<CombatUnitState> partyUnits,
            Font titleFont,
            Font bodyFont)
        {
            GameLanguage lang = LocalizationCatalog.ActiveLanguage;
            bool pt = LocalizationCatalog.IsPortuguese(lang);

            string eqId = unit != null ? EquipmentManager.GetEquippedItemId(unit, _selectedGemSlot) : null;
            bool isDestinySocket = DestinyCrystalGems.IsDestinySocketIndex(_selectedGemSocketIndex);
            bool isSwordEquipped = _selectedGemSlot == EquipmentSlot.Weapon && DestinyCrystalGems.IsSwordOfDestiny(eqId);
            int unlockedNormal = unit != null && !string.IsNullOrEmpty(eqId)
                ? GemSocketManager.GetUnlockedSlotCount(unit, _selectedGemSlot)
                : 0;
            bool hasValidSocket = unit != null && !string.IsNullOrEmpty(eqId) && (
                (isDestinySocket && isSwordEquipped)
                || (!isDestinySocket && _selectedGemSocketIndex >= 0 && _selectedGemSocketIndex < unlockedNormal));

            // Cabecalho contextual
            var head = new VisualElement();
            head.AddToClassList("pd-gs-ws-head");

            var eqTex = !string.IsNullOrEmpty(eqId)
                ? (SplitCharacterModalPanel.ResolveItemIconTexture(eqId) ?? GemSanctuaryArt.LoadFallbackEquipIcon(_selectedGemSlot))
                : GemSanctuaryArt.LoadSprite(GemSanctuaryArt.TexIconTabGems);
            var itemWrap = new VisualElement();
            itemWrap.AddToClassList("pd-gs-ws-item-wrap");
            if (eqTex != null)
            {
                var iImg = new Image { image = eqTex, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                iImg.AddToClassList("pd-gs-ws-item-icon");
                itemWrap.Add(iImg);
            }
            head.Add(itemWrap);

            var titles = new VisualElement();
            titles.AddToClassList("pd-gs-ws-titles");
            var eqDef = !string.IsNullOrEmpty(eqId) ? ItemCatalog.Get(eqId) : null;
            bool eqHist = HistoricalItemRules.IsHistorical(eqDef);
            string headTitleTxt = unit != null && !string.IsNullOrEmpty(eqId)
                ? ResolveLocalizedEquipmentName(eqDef, eqId, eqHist, lang)
                : "BANCADA DE ENGASTE";
            var wsTitle = new Label(headTitleTxt.ToUpperInvariant());
            wsTitle.AddToClassList("pd-gs-ws-title");
            ApplyHubFont(wsTitle, titleFont);
            titles.Add(wsTitle);

            string subTxt = unit != null
                ? $"{unit.Name} · {GetSanctuarySlotLabel(_selectedGemSlot, lang)}"
                : "Nenhum herói selecionado";
            var wsSub = new Label(subTxt);
            wsSub.AddToClassList("pd-gs-ws-sub");
            ApplyHubFont(wsSub, bodyFont);
            titles.Add(wsSub);
            head.Add(titles);

            string currentGemId = hasValidSocket ? GemSocketRules.GetActiveGemId(unit, _selectedGemSlot, _selectedGemSocketIndex) : null;
            bool hasCurrentGem = !string.IsNullOrEmpty(currentGemId);

            string badgeTxt;
            if (!hasValidSocket)
                badgeTxt = "Sem encaixe";
            else if (isDestinySocket)
                badgeTxt = $"Cristal do Destino #{_selectedGemSocketIndex - DestinyCrystalGems.DestinySocketBase + 1}";
            else
                badgeTxt = hasCurrentGem
                    ? $"Encaixe #{_selectedGemSocketIndex + 1} · Ocupado"
                    : $"Encaixe #{_selectedGemSocketIndex + 1} · Livre";

            var badge = new Label(badgeTxt);
            badge.AddToClassList("pd-gs-ws-status-badge");
            ApplyHubFont(badge, bodyFont);
            head.Add(badge);
            panel.Add(head);

            if (!hasValidSocket)
            {
                var emptyState = new VisualElement();
                emptyState.AddToClassList("pd-gs-empty-vault");
                AddSanctuarySpriteIcon(emptyState, GemSanctuaryArt.TexIconTabGems, "pd-gs-empty-vault-icon");
                var et = new Label("NENHUM ENCAIXE DISPONÍVEL");
                et.AddToClassList("pd-gs-empty-vault-title");
                ApplyHubFont(et, titleFont);
                emptyState.Add(et);
                var ed = new Label("Equipe um item com encaixes de gema no herói selecionado, ou alterne para o modo FUNDIR GEMAS (2→1).");
                ed.AddToClassList("pd-gs-empty-vault-desc");
                ApplyHubFont(ed, bodyFont);
                emptyState.Add(ed);
                panel.Add(emptyState);
                return;
            }

            // Verifica compatibilidade da gema/cristal selecionado no Cofre
            bool hasBagSelection = !string.IsNullOrEmpty(_selectedGemId) && inv != null && inv.GetCount(_selectedGemId) > 0;
            bool selIsCrystal = hasBagSelection && DestinyCrystalGems.IsDestinyCrystal(_selectedGemId);
            DestinyCrystalDefinition expectedCrystal = isDestinySocket ? DestinyCrystalGems.ExpectedCrystalForSocket(_selectedGemSocketIndex) : null;
            bool isSameAsCurrent = hasCurrentGem && hasBagSelection && string.Equals(currentGemId, _selectedGemId, StringComparison.OrdinalIgnoreCase);

            bool compatible = false;
            string compatHint = "Selecione uma gema no Cofre à direita para engastar neste encaixe.";
            if (hasBagSelection)
            {
                if (isDestinySocket)
                {
                    if (!selIsCrystal)
                    {
                        string expName = expectedCrystal != null ? DestinyCrystalGems.NameOf(expectedCrystal.CrystalId, pt) : "Cristal do Destino";
                        compatHint = $"Este Encaixe do Destino aceita apenas {expName}.";
                    }
                    else if (expectedCrystal == null || !string.Equals(expectedCrystal.CrystalId, _selectedGemId, StringComparison.OrdinalIgnoreCase))
                    {
                        string expName = expectedCrystal != null ? DestinyCrystalGems.NameOf(expectedCrystal.CrystalId, pt) : "outro cristal";
                        compatHint = $"Este encaixe aceita apenas {expName}.";
                    }
                    else if (isSameAsCurrent)
                    {
                        compatHint = "Este Cristal do Destino já está engastado aqui.";
                    }
                    else
                    {
                        compatible = true;
                    }
                }
                else
                {
                    if (selIsCrystal)
                    {
                        compatHint = "Cristais do Destino só encaixam na Espada do Destino.";
                    }
                    else if (isSameAsCurrent)
                    {
                        compatHint = "Esta mesma gema já está neste encaixe.";
                    }
                    else if (GemSocketManager.IsGem(_selectedGemId))
                    {
                        compatible = true;
                    }
                }
            }
            else if (isDestinySocket && expectedCrystal != null)
            {
                string expName = DestinyCrystalGems.NameOf(expectedCrystal.CrystalId, pt);
                compatHint = hasCurrentGem
                    ? $"{expName} já está ativo neste encaixe."
                    : $"Selecione {expName} no Cofre (filtro Dest.) para engastar.";
            }

            // Linha de comparacao lado a lado (Atual -> Selecionada)
            var cmpRow = new VisualElement();
            cmpRow.AddToClassList("pd-gs-compare-row");

            cmpRow.Add(BuildSocketCompareCard(
                "ATUAL NO ENCAIXE",
                currentGemId,
                isTargetCard: false,
                fallbackHint: isDestinySocket ? "Encaixe do Destino vazio" : "Encaixe Vazio",
                pt: pt,
                titleFont: titleFont,
                bodyFont: bodyFont));

            var arrow = new Label("→") { pickingMode = PickingMode.Ignore };
            arrow.AddToClassList("pd-gs-cmp-arrow");
            ApplyHubFont(arrow, titleFont);
            cmpRow.Add(arrow);

            cmpRow.Add(BuildSocketCompareCard(
                "SELECIONADA NO COFRE",
                compatible ? _selectedGemId : null,
                isTargetCard: true,
                fallbackHint: compatHint,
                pt: pt,
                titleFont: titleFont,
                bodyFont: bodyFont));

            panel.Add(cmpRow);

            // Previa ao vivo de atributos (GemSocketRules.PreviewChange)
            var previewBox = new VisualElement();
            previewBox.AddToClassList("pd-gs-preview-box");

            bool showPreview = compatible || hasCurrentGem;
            string previewTargetId = compatible ? _selectedGemId : null;
            string previewModeTitle = compatible
                ? (hasCurrentGem ? "PRÉVIA DE ATRIBUTOS — AO TROCAR" : "PRÉVIA DE ATRIBUTOS — AO ENGASTAR")
                : "PRÉVIA DE ATRIBUTOS — AO REMOVER";

            var pHead = new Label(showPreview ? previewModeTitle : "PRÉVIA DE ATRIBUTOS");
            pHead.AddToClassList("pd-gs-preview-head");
            ApplyHubFont(pHead, bodyFont);
            previewBox.Add(pHead);

            if (showPreview)
            {
                var lines = GemSocketRules.PreviewChange(unit, _selectedGemSlot, _selectedGemSocketIndex, previewTargetId);
                var pGrid = new VisualElement();
                pGrid.AddToClassList("pd-gs-preview-grid");
                int changedCount = 0;
                for (int i = 0; i < lines.Count; i++)
                {
                    var ln = lines[i];
                    if (!ln.HasChange) continue;
                    changedCount++;
                    string unitSfx = ln.IsPercent ? "%" : "";
                    string curStr = ln.IsPercent ? $"{ln.Current:0.#}" : $"{Mathf.RoundToInt(ln.Current)}";
                    string proStr = ln.IsPercent ? $"{ln.Projected:0.#}" : $"{Mathf.RoundToInt(ln.Projected)}";
                    string dSign = ln.Delta > 0f ? "+" : "";
                    string dStr = ln.IsPercent ? $"{dSign}{ln.Delta:0.#}%" : $"{dSign}{Mathf.RoundToInt(ln.Delta)}";

                    var pill = new Label($"{ln.Label}: {curStr}{unitSfx} → {proStr}{unitSfx} ({dStr})");
                    pill.AddToClassList("pd-gs-delta-pill");
                    pill.AddToClassList(ln.Delta > 0f ? "pd-gs-delta-pos" : "pd-gs-delta-neg");
                    ApplyHubFont(pill, bodyFont);
                    pGrid.Add(pill);
                }

                if (changedCount > 0)
                {
                    previewBox.Add(pGrid);
                }
                else
                {
                    var noneLbl = new Label("Sem alteração líquida de atributos nesta comparação.");
                    noneLbl.AddToClassList("pd-gs-delta-empty");
                    ApplyHubFont(noneLbl, bodyFont);
                    previewBox.Add(noneLbl);
                }
            }
            else
            {
                var hintLbl = new Label("Selecione uma gema no Cofre ao lado para ver o ganho exato.");
                hintLbl.AddToClassList("pd-gs-delta-empty");
                ApplyHubFont(hintLbl, bodyFont);
                previewBox.Add(hintLbl);
            }
            panel.Add(previewBox);

            // Nota clara de seguranca
            var ruleNote = new Label("Troca e remoção são gratuitas. A gema anterior sempre retorna intacta para a bolsa.");
            ruleNote.AddToClassList("pd-gs-rule-note");
            ApplyHubFont(ruleNote, bodyFont);
            panel.Add(ruleNote);

            // Acoes principais
            var actionRow = new VisualElement();
            actionRow.AddToClassList("pd-gs-action-row");

            string capGemToSocket = _selectedGemId;
            var capSlot = _selectedGemSlot;
            int capSocketIdx = _selectedGemSocketIndex;
            string capCurrentGem = currentGemId;

            var socketBtn = new Button(() =>
            {
                if (!compatible)
                {
                    _feedback?.ShowToast(compatHint, CombatFeedbackStyle.NormalDamage, 2.2f);
                    return;
                }
                if (!PassGemWorkbenchGate(GemWorkbenchOperation.Socket)) return;

                var result = GemSocketRules.TrySocket(unit, capSlot, capSocketIdx, capGemToSocket, inv);
                string formatted = GemSocketRules.FormatResult(result, lang);
                if (result.Success)
                {
                    GameAudioManager.PlaySfxResourceGlobal(
                        DestinyCrystalGems.IsDestinySocketIndex(capSocketIdx)
                            ? "Audio/SFX/mystic_general/gen_ui_gem_destiny_socket"
                            : "Audio/SFX/mystic_general/gen_ui_gem_socket",
                        0.90f);
                    GemWorkbenchAccess.RecordMutation(GemVenue);
                    _session?.NotifyStateChanged();
                    _session?.TryAutoPersistActiveCampaignSlot();
                    OnForgeActionPerformed?.Invoke(true);
                }
                _feedback?.ShowToast(formatted, result.Success ? CombatFeedbackStyle.AchievementToast : CombatFeedbackStyle.NormalDamage, 2.4f);
                RebuildView();
            })
            { name = "btn_gem_socket_cta" };
            socketBtn.AddToClassList("pd-gs-cta-btn");
            socketBtn.SetEnabled(compatible);
            if (!compatible) socketBtn.style.opacity = 0.55f;

            var ctaMain = new Label(hasCurrentGem ? "TROCAR GEMA" : "ENGASTAR GEMA") { pickingMode = PickingMode.Ignore };
            ctaMain.AddToClassList("pd-gs-cta-main");
            ApplyHubFont(ctaMain, titleFont);
            socketBtn.Add(ctaMain);

            string ctaSubTxt = compatible
                ? (hasCurrentGem ? "Substituição atômica · grátis" : "Consome 1 unidade do Cofre")
                : (isDestinySocket ? "Requer Cristal do Destino correto" : "Selecione uma gema compatível");
            var ctaSub = new Label(ctaSubTxt) { pickingMode = PickingMode.Ignore };
            ctaSub.AddToClassList("pd-gs-cta-sub");
            ApplyHubFont(ctaSub, bodyFont);
            socketBtn.Add(ctaSub);
            actionRow.Add(socketBtn);

            if (hasCurrentGem)
            {
                var unsocketBtn = new Button(() =>
                {
                    if (!PassGemWorkbenchGate(GemWorkbenchOperation.Unsocket)) return;
                    var result = GemSocketRules.TryUnsocket(unit, capSlot, capSocketIdx, inv);
                    string formatted = GemSocketRules.FormatResult(result, lang);
                    if (result.Success)
                    {
                        GameAudioManager.PlaySfxResourceGlobal("Audio/SFX/mystic_general/gen_ui_gem_unsocket", 0.85f);
                        GemWorkbenchAccess.RecordMutation(GemVenue);
                        _session?.NotifyStateChanged();
                        _session?.TryAutoPersistActiveCampaignSlot();
                        _selectedGemId = !string.IsNullOrEmpty(result.GemItemId) ? result.GemItemId : capCurrentGem;
                        _gemAltarShowCodex = false;
                        OnForgeActionPerformed?.Invoke(false);
                    }
                    _feedback?.ShowToast(formatted, result.Success ? CombatFeedbackStyle.AchievementToast : CombatFeedbackStyle.NormalDamage, 2.2f);
                    RebuildView();
                })
                {
                    name = "btn_gem_unsocket_cta",
                    text = "REMOVER P/ BOLSA"
                };
                unsocketBtn.AddToClassList("pd-gs-sec-btn");
                unsocketBtn.AddToClassList("pd-gs-sec-btn--warn");
                ApplyHubFont(unsocketBtn, titleFont);
                actionRow.Add(unsocketBtn);
            }

            // Atalho rapido para fusao quando a gema selecionada no Cofre tem par fundivel
            if (hasBagSelection && !selIsCrystal && GemSocketManager.TryParseGemId(_selectedGemId, out _, out int selTier)
                && selTier < GemSocketCatalog.TierCount && inv.GetCount(_selectedGemId) >= 2)
            {
                var goFuseBtn = new Button(() =>
                {
                    _gemAltarShowCodex = false;
                    _sanctuaryMode = SanctuaryMode.Fuse;
                    RebuildView();
                })
                {
                    name = "btn_gem_go_fuse",
                    text = "FUNDIR 2→1"
                };
                goFuseBtn.AddToClassList("pd-gs-sec-btn");
                ApplyHubFont(goFuseBtn, titleFont);
                actionRow.Add(goFuseBtn);
            }

            panel.Add(actionRow);
        }

        private VisualElement BuildSocketCompareCard(
            string kickerTxt,
            string gemId,
            bool isTargetCard,
            string fallbackHint,
            bool pt,
            Font titleFont,
            Font bodyFont)
        {
            var card = new VisualElement();
            card.AddToClassList("pd-gs-cmp-card");
            if (isTargetCard) card.AddToClassList("pd-gs-cmp-card--target");

            var kicker = new Label(kickerTxt);
            kicker.AddToClassList("pd-gs-cmp-kicker");
            ApplyHubFont(kicker, bodyFont);
            card.Add(kicker);

            var wrap = new VisualElement();
            wrap.AddToClassList("pd-gs-cmp-gem-wrap");

            if (!string.IsNullOrEmpty(gemId))
            {
                bool isCrystal = DestinyCrystalGems.IsDestinyCrystal(gemId);
                Texture2D gTex = null;
                string tierTxt;
                string statsTxt;

                if (isCrystal)
                {
                    gTex = SplitCharacterModalPanel.ResolveItemIconTexture(gemId);
                    tierTxt = "CRISTAL DO DESTINO";
                    var cLines = DestinyCrystalGems.EffectLines(gemId, pt);
                    statsTxt = cLines.Count > 0 ? string.Join(" · ", cLines) : DestinyCrystalGems.LoreSummary(gemId, pt);
                }
                else if (GemSocketManager.TryParseGemId(gemId, out var fam, out int tier))
                {
                    gTex = GemSanctuaryArt.LoadTierGemTexture(fam, tier);
                    var def = ItemCatalog.Get(gemId);
                    tierTxt = $"TIER {tier} · {GetFamilyShortName(fam).ToUpperInvariant()}";
                    statsTxt = def != null ? GemSocketManager.BuildGemShortBonusText(def) : "";
                }
                else
                {
                    gTex = SplitCharacterModalPanel.ResolveItemIconTexture(gemId);
                    tierTxt = "GEMA";
                    statsTxt = "";
                }

                if (gTex != null)
                {
                    var img = new Image { image = gTex, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                    img.AddToClassList("pd-gs-cmp-gem-img");
                    wrap.Add(img);
                }
                card.Add(wrap);

                var nLbl = new Label(GemSocketRules.GemName(gemId, pt));
                nLbl.AddToClassList("pd-gs-cmp-name");
                ApplyHubFont(nLbl, titleFont);
                card.Add(nLbl);

                var tLbl = new Label(tierTxt);
                tLbl.AddToClassList("pd-gs-cmp-tier");
                ApplyHubFont(tLbl, bodyFont);
                card.Add(tLbl);

                if (!string.IsNullOrEmpty(statsTxt))
                {
                    var sLbl = new Label(statsTxt);
                    sLbl.AddToClassList("pd-gs-cmp-stats");
                    ApplyHubFont(sLbl, bodyFont);
                    card.Add(sLbl);
                }
            }
            else
            {
                var ironTex = GemSanctuaryArt.LoadSprite(GemSanctuaryArt.TexHexSocketIron);
                if (ironTex != null)
                {
                    var img = new Image { image = ironTex, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                    img.AddToClassList("pd-gs-cmp-gem-img");
                    img.style.opacity = 0.55f;
                    wrap.Add(img);
                }
                card.Add(wrap);

                var nLbl = new Label(isTargetCard ? "AGUARDANDO SELEÇÃO" : "ENCAIXE VAZIO");
                nLbl.AddToClassList("pd-gs-cmp-name");
                ApplyHubFont(nLbl, titleFont);
                card.Add(nLbl);

                var sLbl = new Label(fallbackHint);
                sLbl.AddToClassList("pd-gs-cmp-stats");
                ApplyHubFont(sLbl, bodyFont);
                card.Add(sLbl);
            }

            return card;
        }

        private void BuildSanctuaryFuseWorkbench(
            VisualElement panel,
            InventorySystem inv,
            List<GemVaultEntry> ownedGems,
            GemSanctuaryArt.GemSanctuaryPalette pal,
            Font titleFont,
            Font bodyFont,
            List<VisualElement> animatedRepaint,
            out VisualElement auraGoldEl,
            out VisualElement auraCrimsonEl,
            out VisualElement auraVortexEl,
            out VisualElement coreGemFloatEl,
            out VisualElement coreVfxEl)
        {
            // 1. Barra de 6 familias
            var famBar = new VisualElement();
            famBar.AddToClassList("pd-gs-fam-bar");
            for (int i = 0; i < GemSanctuaryArt.ArcOrder.Length; i++)
            {
                var fam = GemSanctuaryArt.ArcOrder[i];
                var fPal = GemSanctuaryArt.GetPalette(fam);
                bool isActiveFam = fam == _selectedCodexGemFamily;

                var fBtn = new Button(() =>
                {
                    _selectedCodexGemFamily = fam;
                    GemVaultEntry best = default;
                    bool found = false;
                    for (int k = 0; k < ownedGems.Count; k++)
                    {
                        var e = ownedGems[k];
                        if (e.Family != fam) continue;
                        if (!found || e.Tier > best.Tier)
                        {
                            best = e;
                            found = true;
                        }
                    }
                    if (found)
                    {
                        _selectedGemId = best.GemId;
                        _sanctuaryPreviewTier = Mathf.Clamp(best.Tier, 1, GemSocketCatalog.TierCount);
                        _gemAltarShowCodex = false;
                    }
                    else
                    {
                        _gemAltarShowCodex = true;
                    }
                    int tierForChance = Mathf.Clamp(_sanctuaryPreviewTier, 1, GemSocketCatalog.TierCount - 1);
                    int ch = GemSocketManager.GetFusionSuccessChancePercent(tierForChance);
                    _manometerBasePct = ch;
                    _manometerTargetPct = ch;
                    _manometerIsRisky = ch <= 20;
                    RebuildView();
                })
                { name = $"gem_sanctuary_arc_{fam}" };
                fBtn.AddToClassList("pd-gs-fam-btn");
                if (isActiveFam)
                {
                    fBtn.AddToClassList("pd-gs-fam-btn--active");
                    fBtn.style.borderBottomColor = fPal.Primary;
                }

                var mTex = GemSanctuaryArt.LoadMasterGemTexture(fam);
                if (mTex != null)
                {
                    var mImg = new Image { image = mTex, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                    mImg.AddToClassList("pd-gs-fam-icon");
                    fBtn.Add(mImg);
                }
                var fLbl = new Label(GetFamilyShortName(fam)) { pickingMode = PickingMode.Ignore };
                fLbl.AddToClassList("pd-gs-fam-lbl");
                ApplyHubFont(fLbl, bodyFont);
                fBtn.Add(fLbl);
                famBar.Add(fBtn);
            }
            panel.Add(famBar);

            var famSummary = new Label($"FAMÍLIA {pal.DisplayName}  ·  {pal.BracketSummary}");
            famSummary.AddToClassList("pd-gs-fam-summary");
            famSummary.style.color = Color.Lerp(pal.Primary, Color.white, 0.30f);
            ApplyHubFont(famSummary, bodyFont);
            panel.Add(famSummary);

            int selectedTier = Mathf.Clamp(_sanctuaryPreviewTier, 1, GemSocketCatalog.TierCount);
            bool isMaxTier = selectedTier >= GemSocketCatalog.TierCount;
            int fuseTier = Mathf.Clamp(selectedTier, 1, GemSocketCatalog.TierCount - 1);
            string inputGemId = GemSocketCatalog.BuildGemId(_selectedCodexGemFamily, selectedTier);
            var inputDef = ItemCatalog.Get(inputGemId);
            int ownedQty = inv != null ? inv.GetCount(inputGemId) : 0;

            string outputGemId = isMaxTier ? inputGemId : GemSocketCatalog.BuildGemId(_selectedCodexGemFamily, selectedTier + 1);
            var outputDef = ItemCatalog.Get(outputGemId);

            // 2. Crisol visual de fusao: 2x Entrada | Nucleo Animado | 1x Resultado
            var crucibleRow = new VisualElement();
            crucibleRow.AddToClassList("pd-gs-crucible-row");

            // Entrada esquerda
            var inCard = new VisualElement();
            inCard.AddToClassList("pd-gs-fuse-side-card");
            var inKicker = new Label(isMaxTier ? "GEMA SELECIONADA" : "2× ENTRADA");
            inKicker.AddToClassList("pd-gs-fuse-kicker");
            ApplyHubFont(inKicker, bodyFont);
            inCard.Add(inKicker);
            var inTex = GemSanctuaryArt.LoadTierGemTexture(_selectedCodexGemFamily, selectedTier);
            if (inTex != null)
            {
                var img = new Image { image = inTex, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                img.AddToClassList("pd-gs-fuse-gem-img");
                inCard.Add(img);
            }
            var inName = new Label(inputDef?.Name ?? inputGemId);
            inName.AddToClassList("pd-gs-fuse-name");
            ApplyHubFont(inName, titleFont);
            inCard.Add(inName);
            var inMeta = new Label($"No Cofre: {ownedQty}");
            inMeta.AddToClassList("pd-gs-fuse-meta");
            inMeta.AddToClassList(ownedQty >= 2 ? "pd-gs-fuse-meta--ok" : "pd-gs-fuse-meta--low");
            ApplyHubFont(inMeta, bodyFont);
            inCard.Add(inMeta);
            crucibleRow.Add(inCard);

            // Nucleo hexagonal animado (preserva coreografia de 1.4s)
            var coreWrap = new VisualElement { name = "gem_sanctuary_core_wrap", pickingMode = PickingMode.Ignore };
            coreWrap.AddToClassList("pd-gs-core-wrap");

            auraGoldEl = new VisualElement { pickingMode = PickingMode.Ignore };
            auraGoldEl.AddToClassList("pd-gs-core-aura-gold");
            var goldAuraTex = GemSanctuaryArt.LoadSprite(GemSanctuaryArt.TexAuraHexGold);
            if (goldAuraTex != null) auraGoldEl.style.backgroundImage = new StyleBackground(goldAuraTex);
            coreWrap.Add(auraGoldEl);

            auraCrimsonEl = new VisualElement { pickingMode = PickingMode.Ignore };
            auraCrimsonEl.AddToClassList("pd-gs-core-aura-crimson");
            var crimsonAuraTex = GemSanctuaryArt.LoadSprite(GemSanctuaryArt.TexAuraHexCrimson);
            if (crimsonAuraTex != null) auraCrimsonEl.style.backgroundImage = new StyleBackground(crimsonAuraTex);
            coreWrap.Add(auraCrimsonEl);

            auraVortexEl = new VisualElement { pickingMode = PickingMode.Ignore };
            auraVortexEl.AddToClassList("pd-gs-core-aura-vortex");
            var vortexTex = GemSanctuaryArt.LoadSprite(GemSanctuaryArt.TexSocketVortexStar);
            if (vortexTex != null) auraVortexEl.style.backgroundImage = new StyleBackground(vortexTex);
            coreWrap.Add(auraVortexEl);

            coreVfxEl = new VisualElement { pickingMode = PickingMode.Ignore };
            coreVfxEl.AddToClassList("pd-gs-core-bezel");
            var coreVfxLocal = coreVfxEl;
            coreVfxLocal.generateVisualContent += ctx =>
                GemSanctuaryArt.PaintCentralCoreVfx(
                    ctx,
                    GemModalFrameArt.LocalRect(coreVfxLocal),
                    pal,
                    _gwArtTime,
                    GetSanctuaryCharge01(),
                    GetSanctuaryShockwave01(),
                    GetSanctuaryFail01());
            coreWrap.Add(coreVfxEl);
            animatedRepaint.Add(coreVfxEl);

            var coreTex = GemSanctuaryArt.LoadCoreGemTexture(_selectedCodexGemFamily, selectedTier);
            coreGemFloatEl = new VisualElement { pickingMode = PickingMode.Ignore };
            coreGemFloatEl.AddToClassList("pd-gs-core-gem-float");
            if (coreTex != null)
            {
                var cImg = new Image { image = coreTex, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                cImg.AddToClassList("pd-gs-core-gem-img");
                coreGemFloatEl.Add(cImg);
            }
            coreWrap.Add(coreGemFloatEl);
            crucibleRow.Add(coreWrap);

            // Saida direita
            var outCard = new VisualElement();
            outCard.AddToClassList("pd-gs-fuse-side-card");
            outCard.AddToClassList("pd-gs-fuse-side-card--out");
            var outKicker = new Label(isMaxTier ? "TIER MÁXIMO" : $"1× RESULTADO (T{selectedTier + 1})");
            outKicker.AddToClassList("pd-gs-fuse-kicker");
            ApplyHubFont(outKicker, bodyFont);
            outCard.Add(outKicker);

            var outTex = GemSanctuaryArt.LoadCoreGemTexture(_selectedCodexGemFamily, isMaxTier ? GemSocketCatalog.TierCount : selectedTier + 1);
            if (outTex != null)
            {
                var img = new Image { image = outTex, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                img.AddToClassList("pd-gs-fuse-gem-img");
                outCard.Add(img);
            }
            var outName = new Label(isMaxTier ? "Cósmica de ANU (T6)" : (outputDef?.Name ?? outputGemId));
            outName.AddToClassList("pd-gs-fuse-name");
            ApplyHubFont(outName, titleFont);
            outCard.Add(outName);
            string outBonus = outputDef != null ? GemSocketManager.BuildGemShortBonusText(outputDef) : "";
            var outMeta = new Label(outBonus);
            outMeta.AddToClassList("pd-gs-fuse-meta");
            outMeta.AddToClassList("pd-gs-fuse-meta--ok");
            ApplyHubFont(outMeta, bodyFont);
            outCard.Add(outMeta);
            crucibleRow.Add(outCard);

            panel.Add(crucibleRow);

            // 3. Faixa evolutiva T1 -> T6
            var evoStrip = new VisualElement();
            evoStrip.AddToClassList("pd-gs-evo-strip");
            for (int t = 1; t <= GemSocketCatalog.TierCount; t++)
            {
                int capT = t;
                string tid = GemSocketCatalog.BuildGemId(_selectedCodexGemFamily, t);
                int tQty = inv != null ? inv.GetCount(tid) : 0;
                bool isSelTier = selectedTier == t;

                var eBtn = new Button(() =>
                {
                    _sanctuaryPreviewTier = capT;
                    if (tQty > 0)
                    {
                        _selectedGemId = tid;
                        _gemAltarShowCodex = false;
                    }
                    else
                    {
                        _gemAltarShowCodex = true;
                    }
                    int ch = GemSocketManager.GetFusionSuccessChancePercent(Mathf.Clamp(capT, 1, GemSocketCatalog.TierCount - 1));
                    _manometerBasePct = ch;
                    _manometerTargetPct = ch;
                    _manometerIsRisky = ch <= 20;
                    RebuildView();
                })
                { name = $"gem_sanctuary_pedestal_t{t}" };
                eBtn.AddToClassList("pd-gs-evo-card");
                if (isSelTier) eBtn.AddToClassList("pd-gs-evo-card--active");

                int hoverChance = GemSocketManager.GetFusionSuccessChancePercent(Mathf.Clamp(capT, 1, GemSocketCatalog.TierCount - 1));
                eBtn.RegisterCallback<PointerEnterEvent>(_ =>
                {
                    _manometerTargetPct = hoverChance;
                    _manometerIsRisky = hoverChance <= 20;
                });
                eBtn.RegisterCallback<PointerLeaveEvent>(_ =>
                {
                    _manometerTargetPct = _manometerBasePct;
                    _manometerIsRisky = _manometerBasePct <= 20f;
                });

                var pTex = GemSanctuaryArt.LoadTierGemTexture(_selectedCodexGemFamily, t);
                if (pTex != null)
                {
                    var pImg = new Image { image = pTex, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                    pImg.AddToClassList("pd-gs-evo-gem");
                    eBtn.Add(pImg);
                }
                var tLbl = new Label($"T{t}") { pickingMode = PickingMode.Ignore };
                tLbl.AddToClassList("pd-gs-evo-tier");
                ApplyHubFont(tLbl, titleFont);
                eBtn.Add(tLbl);
                if (tQty > 0)
                {
                    var qLbl = new Label($"×{tQty}") { pickingMode = PickingMode.Ignore };
                    qLbl.AddToClassList("pd-gs-evo-qty");
                    ApplyHubFont(qLbl, bodyFont);
                    eBtn.Add(qLbl);
                }
                evoStrip.Add(eBtn);
            }
            panel.Add(evoStrip);

            // 4. Rodape de custo, chance e botao principal de fusao
            var footer = new VisualElement();
            footer.AddToClassList("pd-gs-fuse-footer");

            int chancePct = GemSocketManager.GetFusionSuccessChancePercent(fuseTier);
            int sobCost = GemSocketManager.GetFusionSovereignCost(fuseTier);
            int dustCost = GemSocketManager.GetFusionDustCost(fuseTier);
            int curGold = inv != null ? inv.Gold : 0;
            int curDust = _session != null ? _session.CrystalDust : 0;

            var costRow = new VisualElement();
            costRow.AddToClassList("pd-gs-fuse-cost-row");

            Color chanceColor = GetFusionChanceColor(chancePct);
            var chancePill = new Label(isMaxTier ? "MÁX (T6)" : $"Chance: {chancePct}%");
            chancePill.AddToClassList("pd-gs-chance-pill");
            chancePill.style.color = isMaxTier ? GemSanctuaryArt.GoldBright : chanceColor;
            Color chanceBorder = GemSanctuaryArt.WithA(isMaxTier ? GemSanctuaryArt.GoldBright : chanceColor, 0.65f);
            chancePill.style.borderTopColor = chanceBorder;
            chancePill.style.borderRightColor = chanceBorder;
            chancePill.style.borderBottomColor = chanceBorder;
            chancePill.style.borderLeftColor = chanceBorder;
            ApplyHubFont(chancePill, titleFont);
            costRow.Add(chancePill);

            var sobBtn = new Button(() =>
            {
                if (!_sanctuaryUseCrystalDust) return;
                _sanctuaryUseCrystalDust = false;
                RebuildView();
            })
            { name = "btn_gem_fuse_pay_sob" };
            sobBtn.AddToClassList("pd-gs-curr-btn");
            if (!_sanctuaryUseCrystalDust) sobBtn.AddToClassList("pd-gs-curr-btn--active");
            AddSanctuarySpriteIcon(sobBtn, GemSanctuaryArt.TexIconSob, "pd-gs-curr-icon");
            var sobTxt = new Label($"SOB: {sobCost:N0} (tem {curGold:N0})") { pickingMode = PickingMode.Ignore };
            sobTxt.AddToClassList("pd-gs-curr-txt");
            ApplyHubFont(sobTxt, bodyFont);
            sobBtn.Add(sobTxt);
            costRow.Add(sobBtn);

            var dustBtn = new Button(() =>
            {
                if (_sanctuaryUseCrystalDust) return;
                _sanctuaryUseCrystalDust = true;
                RebuildView();
            })
            { name = "btn_gem_fuse_pay_dust" };
            dustBtn.AddToClassList("pd-gs-curr-btn");
            if (_sanctuaryUseCrystalDust) dustBtn.AddToClassList("pd-gs-curr-btn--active");
            AddSanctuarySpriteIcon(dustBtn, GemSanctuaryArt.TexIconStardust, "pd-gs-curr-icon");
            var dustTxt = new Label($"Pó: {dustCost:N0} (tem {curDust:N0})") { pickingMode = PickingMode.Ignore };
            dustTxt.AddToClassList("pd-gs-curr-txt");
            ApplyHubFont(dustTxt, bodyFont);
            dustBtn.Add(dustTxt);
            costRow.Add(dustBtn);

            footer.Add(costRow);

            var fuseRule = new Label("Em caso de falha: 1 gema permanece intacta; consome apenas 1 gema e o custo.");
            fuseRule.AddToClassList("pd-gs-rule-note");
            ApplyHubFont(fuseRule, bodyFont);
            footer.Add(fuseRule);

            bool canPay = _sanctuaryUseCrystalDust ? curDust >= dustCost : curGold >= sobCost;
            bool canFuse = !isMaxTier && ownedQty >= 2 && canPay && _sanctuaryFusionState == SanctuaryFusionState.Idle;

            string capInputGemId = inputGemId;
            int capFuseTier = fuseTier;

            var fuseBtn = new Button(() =>
            {
                if (isMaxTier)
                {
                    _feedback?.ShowToast("Esta gema já atingiu o Tier máximo (T6 Cósmica de Anu)!", CombatFeedbackStyle.NormalDamage, 2.2f);
                    return;
                }
                if (ownedQty < 2)
                {
                    _feedback?.ShowToast($"Você precisa de 2× {inputDef?.Name ?? inputGemId} no Cofre para tentar a fusão.", CombatFeedbackStyle.NormalDamage, 2.2f);
                    return;
                }
                if (!canPay)
                {
                    string needed = _sanctuaryUseCrystalDust ? $"{dustCost:N0} Pó de Estrela" : $"{sobCost:N0} SOB";
                    _feedback?.ShowToast($"Recursos insuficientes! Você precisa de {needed}.", CombatFeedbackStyle.NormalDamage, 2.2f);
                    return;
                }
                BeginSanctuaryFusionChoreography(capInputGemId, capFuseTier, _sanctuaryUseCrystalDust);
            })
            { name = "btn_gem_fuse_cta" };
            fuseBtn.AddToClassList("pd-gs-cta-btn");
            if (!canFuse) fuseBtn.style.opacity = 0.65f;

            string fuseMainTxt = isMaxTier
                ? "TIER MÁXIMO ALCANÇADO (T6)"
                : $"FUNDIR 2× T{fuseTier} → T{fuseTier + 1}";
            var fuseMain = new Label(fuseMainTxt) { pickingMode = PickingMode.Ignore };
            fuseMain.AddToClassList("pd-gs-cta-main");
            ApplyHubFont(fuseMain, titleFont);
            fuseBtn.Add(fuseMain);

            string fuseSubTxt;
            if (isMaxTier) fuseSubTxt = "Cósmica de ANU não pode ser fundida";
            else if (ownedQty < 2) fuseSubTxt = $"Requer 2 unidades no Cofre (possui {ownedQty})";
            else if (!canPay) fuseSubTxt = _sanctuaryUseCrystalDust ? $"Saldo insuficiente: requer {dustCost:N0} Pó" : $"Saldo insuficiente: requer {sobCost:N0} SOB";
            else fuseSubTxt = _sanctuaryUseCrystalDust
                ? $"{dustCost:N0} Pó de Estrela · {chancePct}% de sucesso"
                : $"{sobCost:N0} SOB · {chancePct}% de sucesso";

            var fuseSub = new Label(fuseSubTxt) { pickingMode = PickingMode.Ignore };
            fuseSub.AddToClassList("pd-gs-cta-sub");
            ApplyHubFont(fuseSub, bodyFont);
            fuseBtn.Add(fuseSub);
            footer.Add(fuseBtn);

            panel.Add(footer);
        }

        // =========================================================================
        // COLUNA DIREITA — COFRE DE GEMAS (FILTROS + DESTINO) + REATOR EMPILHADO
        // =========================================================================
        private VisualElement BuildGemSanctuaryRightColumn(
            CombatUnitState unit,
            InventorySystem inv,
            List<GemVaultEntry> ownedGems,
            List<DestinyCrystalVaultEntry> ownedCrystals,
            int activeFusionTier,
            Font titleFont,
            Font bodyFont,
            out VisualElement gaugeNeedleEl,
            out Label gaugePctLbl)
        {
            var col = new VisualElement { name = "gem_sanctuary_right_col" };
            col.AddToClassList("pd-gs-col-right");

            bool pt = LocalizationCatalog.IsPortuguese(LocalizationCatalog.ActiveLanguage);

            // TOPO: COFRE DE GEMAS
            var vaultPanel = new VisualElement { name = "gem_sanctuary_vault_panel" };
            vaultPanel.AddToClassList("pd-gs-panel");
            vaultPanel.AddToClassList("pd-gs-vault-panel");

            int totalGems = 0;
            for (int i = 0; i < ownedGems.Count; i++) totalGems += ownedGems[i].Quantity;
            for (int i = 0; i < ownedCrystals.Count; i++) totalGems += ownedCrystals[i].Quantity;

            var vHead = new VisualElement();
            vHead.AddToClassList("pd-gs-panel-head");
            var vTitles = new VisualElement();
            vTitles.AddToClassList("pd-gs-panel-head-stack");
            var vTitle = new Label("COFRE DE GEMAS");
            vTitle.AddToClassList("pd-gs-panel-title");
            ApplyHubFont(vTitle, titleFont);
            vTitles.Add(vTitle);
            var vSub = new Label("BOLSA DISPONÍVEL");
            vSub.AddToClassList("pd-gs-panel-kicker");
            ApplyHubFont(vSub, bodyFont);
            vTitles.Add(vSub);
            vHead.Add(vTitles);

            var vChip = new Label($"{totalGems} GEMA{(totalGems == 1 ? "" : "S")}");
            vChip.AddToClassList("pd-gs-count-chip");
            ApplyHubFont(vChip, bodyFont);
            vHead.Add(vChip);
            vaultPanel.Add(vHead);

            // Filtros por familia (+ Dest. quando o jogador possui algum Cristal do Destino)
            var filterBar = new VisualElement();
            filterBar.AddToClassList("pd-gs-filter-bar");
            AddVaultFilterPill(filterBar, SanctuaryVaultFilterAll, "Todas", bodyFont);
            for (int i = 0; i < GemSanctuaryArt.ArcOrder.Length; i++)
            {
                var fam = GemSanctuaryArt.ArcOrder[i];
                AddVaultFilterPill(filterBar, (int)fam, GetFamilyShortName(fam), bodyFont);
            }
            if (ownedCrystals.Count > 0)
                AddVaultFilterPill(filterBar, SanctuaryVaultFilterDestiny, "Dest.", bodyFont);
            vaultPanel.Add(filterBar);

            bool showRegular = _sanctuaryVaultFilter != SanctuaryVaultFilterDestiny;
            bool showDestiny = _sanctuaryVaultFilter == SanctuaryVaultFilterAll || _sanctuaryVaultFilter == SanctuaryVaultFilterDestiny;

            var filteredGems = new List<GemVaultEntry>();
            if (showRegular)
            {
                for (int i = 0; i < ownedGems.Count; i++)
                {
                    if (_sanctuaryVaultFilter == SanctuaryVaultFilterAll || (int)ownedGems[i].Family == _sanctuaryVaultFilter)
                        filteredGems.Add(ownedGems[i]);
                }
            }

            int shownCount = filteredGems.Count + (showDestiny ? ownedCrystals.Count : 0);

            if (ownedGems.Count == 0 && ownedCrystals.Count == 0)
            {
                var emptyVault = new VisualElement { name = "gem_sanctuary_empty_vault" };
                emptyVault.AddToClassList("pd-gs-empty-vault");
                AddSanctuarySpriteIcon(emptyVault, GemSanctuaryArt.TexIconTabGems, "pd-gs-empty-vault-icon");

                var eTitle = new Label("COFRE SEM GEMAS SOLTAS");
                eTitle.AddToClassList("pd-gs-empty-vault-title");
                ApplyHubFont(eTitle, titleFont);
                emptyVault.Add(eTitle);

                var eDesc = new Label("Derrote chefes, abra baús ou remova uma gema engastada para lapidar e fundir aqui.");
                eDesc.AddToClassList("pd-gs-empty-vault-desc");
                ApplyHubFont(eDesc, bodyFont);
                emptyVault.Add(eDesc);
                vaultPanel.Add(emptyVault);
            }
            else if (shownCount == 0)
            {
                var emptyFilter = new VisualElement { name = "gem_sanctuary_empty_filter" };
                emptyFilter.AddToClassList("pd-gs-empty-vault");
                var eDesc = new Label("Nenhuma gema desta família disponível no Cofre.");
                eDesc.AddToClassList("pd-gs-empty-vault-desc");
                ApplyHubFont(eDesc, bodyFont);
                emptyFilter.Add(eDesc);
                vaultPanel.Add(emptyFilter);
            }
            else
            {
                var vScroll = new ScrollView(ScrollViewMode.Vertical);
                vScroll.AddToClassList("pd-gs-scroll");
                vScroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;

                // Cristais do Destino no topo quando visiveis
                if (showDestiny)
                {
                    for (int i = 0; i < ownedCrystals.Count; i++)
                    {
                        var cEntry = ownedCrystals[i];
                        bool isSel = string.Equals(cEntry.CrystalId, _selectedGemId, StringComparison.OrdinalIgnoreCase);
                        string capCrystalId = cEntry.CrystalId;

                        var rowBtn = new Button(() =>
                        {
                            _selectedGemId = capCrystalId;
                            _sanctuaryMode = SanctuaryMode.Socket;
                            if (unit != null && DestinyCrystalGems.IsSwordOfDestiny(EquipmentManager.GetEquippedItemId(unit, EquipmentSlot.Weapon)))
                            {
                                var cd = DestinyCrystalCatalog.GetById(capCrystalId);
                                if (cd != null)
                                {
                                    _selectedGemSlot = EquipmentSlot.Weapon;
                                    _selectedGemSocketIndex = DestinyCrystalGems.SocketIndexFor(cd);
                                }
                            }
                            RebuildView();
                        })
                        { name = $"gem_sanctuary_vault_crystal_{cEntry.CrystalId}" };
                        rowBtn.AddToClassList("pd-gs-vault-row");
                        rowBtn.AddToClassList("pd-gs-vault-row--destiny");
                        if (isSel) rowBtn.AddToClassList("pd-gs-vault-row--selected");

                        var cTex = SplitCharacterModalPanel.ResolveItemIconTexture(cEntry.CrystalId)
                                   ?? GemSanctuaryArt.LoadSprite(GemSanctuaryArt.TexHexSocketGold);
                        if (cTex != null)
                        {
                            var img = new Image { image = cTex, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                            img.AddToClassList("pd-gs-vault-icon");
                            rowBtn.Add(img);
                        }

                        var info = new VisualElement { pickingMode = PickingMode.Ignore };
                        info.AddToClassList("pd-gs-vault-info");
                        var nLbl = new Label(DestinyCrystalGems.NameOf(cEntry.CrystalId, pt)) { pickingMode = PickingMode.Ignore };
                        nLbl.AddToClassList("pd-gs-vault-name");
                        ApplyHubFont(nLbl, bodyFont);
                        info.Add(nLbl);

                        var bLbl = new Label($"CRISTAL DO DESTINO · #{cEntry.FragmentNumber}/7") { pickingMode = PickingMode.Ignore };
                        bLbl.AddToClassList("pd-gs-vault-bonus");
                        bLbl.style.color = GemSanctuaryArt.GoldBright;
                        ApplyHubFont(bLbl, bodyFont);
                        info.Add(bLbl);
                        rowBtn.Add(info);

                        var rightBox = new VisualElement { pickingMode = PickingMode.Ignore };
                        rightBox.AddToClassList("pd-gs-vault-right");
                        var qLbl = new Label($"×{cEntry.Quantity}") { pickingMode = PickingMode.Ignore };
                        qLbl.AddToClassList("pd-gs-vault-qty");
                        ApplyHubFont(qLbl, titleFont);
                        rightBox.Add(qLbl);
                        var tag = new Label("ÚNICO") { pickingMode = PickingMode.Ignore };
                        tag.AddToClassList("pd-gs-vault-tag");
                        ApplyHubFont(tag, bodyFont);
                        rightBox.Add(tag);
                        rowBtn.Add(rightBox);

                        vScroll.Add(rowBtn);
                    }
                }

                // Gemas regulares
                for (int i = 0; i < filteredGems.Count; i++)
                {
                    var entry = filteredGems[i];
                    bool isSel = string.Equals(entry.GemId, _selectedGemId, StringComparison.OrdinalIgnoreCase);
                    Color famCol = GetGemFamilyAccentColor(entry.Family);
                    bool canFusePair = entry.Quantity >= 2 && entry.Tier < GemSocketCatalog.TierCount;
                    string capId = entry.GemId;
                    var capFam = entry.Family;
                    int capT = entry.Tier;

                    var rowBtn = new Button(() =>
                    {
                        _selectedGemId = capId;
                        _selectedCodexGemFamily = capFam;
                        _sanctuaryPreviewTier = capT;
                        _gemAltarShowCodex = false;
                        int ch = GemSocketManager.GetFusionSuccessChancePercent(Mathf.Clamp(capT, 1, GemSocketCatalog.TierCount - 1));
                        _manometerBasePct = ch;
                        _manometerTargetPct = ch;
                        _manometerIsRisky = ch <= 20;
                        RebuildView();
                    })
                    { name = $"gem_sanctuary_vault_item_{entry.GemId}" };
                    rowBtn.AddToClassList("pd-gs-vault-row");
                    if (isSel) rowBtn.AddToClassList("pd-gs-vault-row--selected");
                    rowBtn.style.borderLeftWidth = 3f;
                    rowBtn.style.borderLeftColor = famCol;

                    var gTex = GemSanctuaryArt.LoadTierGemTexture(entry.Family, entry.Tier);
                    if (gTex != null)
                    {
                        var gImg = new Image { image = gTex, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                        gImg.AddToClassList("pd-gs-vault-icon");
                        rowBtn.Add(gImg);
                    }

                    var info = new VisualElement { pickingMode = PickingMode.Ignore };
                    info.AddToClassList("pd-gs-vault-info");
                    var nLbl = new Label($"{entry.Def?.Name ?? entry.GemId} (T{entry.Tier})") { pickingMode = PickingMode.Ignore };
                    nLbl.AddToClassList("pd-gs-vault-name");
                    ApplyHubFont(nLbl, bodyFont);
                    info.Add(nLbl);

                    string bStr = entry.Def != null ? GemSocketManager.BuildGemShortBonusText(entry.Def) : "";
                    var bLbl = new Label(bStr) { pickingMode = PickingMode.Ignore };
                    bLbl.AddToClassList("pd-gs-vault-bonus");
                    ApplyHubFont(bLbl, bodyFont);
                    info.Add(bLbl);
                    rowBtn.Add(info);

                    var rightBox = new VisualElement { pickingMode = PickingMode.Ignore };
                    rightBox.AddToClassList("pd-gs-vault-right");
                    var qLbl = new Label($"×{entry.Quantity}") { pickingMode = PickingMode.Ignore };
                    qLbl.AddToClassList("pd-gs-vault-qty");
                    ApplyHubFont(qLbl, titleFont);
                    rightBox.Add(qLbl);
                    if (canFusePair)
                    {
                        var fTag = new Label($"✦ {GemSocketManager.GetFusionSuccessChancePercent(entry.Tier)}%") { pickingMode = PickingMode.Ignore };
                        fTag.AddToClassList("pd-gs-vault-tag");
                        ApplyHubFont(fTag, bodyFont);
                        rightBox.Add(fTag);
                    }
                    rowBtn.Add(rightBox);

                    vScroll.Add(rowBtn);
                }

                vaultPanel.Add(vScroll);
            }
            col.Add(vaultPanel);

            // BASE: REATOR DE FUSAO EMPILHADO (MANOMETRO + TABELA FULL-WIDTH)
            var reactorPanel = new VisualElement { name = "gem_sanctuary_reactor_panel" };
            reactorPanel.AddToClassList("pd-gs-panel");
            reactorPanel.AddToClassList("pd-gs-reactor-panel");

            var reactorTop = new VisualElement();
            reactorTop.AddToClassList("pd-gs-reactor-top");

            var manoBox = new VisualElement { name = "gem_sanctuary_manometer" };
            manoBox.AddToClassList("pd-gs-manometer");

            var housingEl = new VisualElement { pickingMode = PickingMode.Ignore };
            housingEl.AddToClassList("pd-gs-gauge-housing");
            var housingTex = GemSanctuaryArt.LoadSprite(GemSanctuaryArt.TexGaugeHousing);
            if (housingTex != null) housingEl.style.backgroundImage = new StyleBackground(housingTex);
            manoBox.Add(housingEl);

            var arcEl = new VisualElement { pickingMode = PickingMode.Ignore };
            arcEl.AddToClassList("pd-gs-gauge-arc");
            var arcTex = GemSanctuaryArt.LoadSprite(GemSanctuaryArt.TexGaugeArc);
            if (arcTex != null) arcEl.style.backgroundImage = new StyleBackground(arcTex);
            manoBox.Add(arcEl);

            gaugeNeedleEl = new VisualElement { pickingMode = PickingMode.Ignore };
            gaugeNeedleEl.AddToClassList("pd-gs-gauge-needle");
            var needleTex = GemSanctuaryArt.LoadSprite(GemSanctuaryArt.TexGaugeNeedle);
            if (needleTex != null) gaugeNeedleEl.style.backgroundImage = new StyleBackground(needleTex);
            manoBox.Add(gaugeNeedleEl);
            reactorTop.Add(manoBox);

            var readoutCol = new VisualElement();
            readoutCol.AddToClassList("pd-gs-reactor-readout-col");
            var rTitle = new Label("REATOR DE FUSÃO");
            rTitle.AddToClassList("pd-gs-panel-title");
            ApplyHubFont(rTitle, titleFont);
            readoutCol.Add(rTitle);
            var rSub = new Label("TAXAS OFICIAIS 2→1");
            rSub.AddToClassList("pd-gs-reactor-sub");
            ApplyHubFont(rSub, bodyFont);
            readoutCol.Add(rSub);
            gaugePctLbl = new Label($"{Mathf.RoundToInt(_manometerDisplayPct)}%") { pickingMode = PickingMode.Ignore };
            gaugePctLbl.AddToClassList("pd-gs-manometer-readout");
            gaugePctLbl.style.color = GetFusionChanceColor(Mathf.RoundToInt(_manometerBasePct));
            ApplyHubFont(gaugePctLbl, titleFont);
            readoutCol.Add(gaugePctLbl);
            reactorTop.Add(readoutCol);

            reactorPanel.Add(reactorTop);

            var tableCol = new VisualElement();
            tableCol.AddToClassList("pd-gs-fusion-table");

            for (int t = 1; t < GemSocketCatalog.TierCount; t++)
            {
                int pct = GemSocketManager.GetFusionSuccessChancePercent(t);
                int sob = GemSocketManager.GetFusionSovereignCost(t);
                int dust = GemSocketManager.GetFusionDustCost(t);
                Color bCol = GetFusionChanceColor(pct);

                var row = new VisualElement();
                row.AddToClassList("pd-gs-ft-row");
                if (t == activeFusionTier) row.AddToClassList("pd-gs-ft-row--active");

                int capPct = pct;
                row.RegisterCallback<PointerEnterEvent>(_ =>
                {
                    _manometerTargetPct = capPct;
                    _manometerIsRisky = capPct <= 20;
                });
                row.RegisterCallback<PointerLeaveEvent>(_ =>
                {
                    _manometerTargetPct = _manometerBasePct;
                    _manometerIsRisky = _manometerBasePct <= 20f;
                });

                var topLine = new VisualElement { pickingMode = PickingMode.Ignore };
                topLine.AddToClassList("pd-gs-ft-top");

                var tierLbl = new Label($"T{t} → T{t + 1}") { pickingMode = PickingMode.Ignore };
                tierLbl.AddToClassList("pd-gs-ft-tier");
                ApplyHubFont(tierLbl, titleFont);
                topLine.Add(tierLbl);

                var costLbl = new Label($"{sob:N0} SOB · {dust} Pó") { pickingMode = PickingMode.Ignore };
                costLbl.AddToClassList("pd-gs-ft-cost");
                ApplyHubFont(costLbl, bodyFont);
                topLine.Add(costLbl);

                var pctLbl = new Label($"{pct}%") { pickingMode = PickingMode.Ignore };
                pctLbl.AddToClassList("pd-gs-ft-pct");
                pctLbl.style.color = bCol;
                ApplyHubFont(pctLbl, titleFont);
                topLine.Add(pctLbl);
                row.Add(topLine);

                var barTrack = new VisualElement { pickingMode = PickingMode.Ignore };
                barTrack.AddToClassList("pd-gs-ft-track");
                var barFill = new VisualElement { pickingMode = PickingMode.Ignore };
                barFill.AddToClassList("pd-gs-ft-fill");
                barFill.style.width = Length.Percent(pct);
                barFill.style.backgroundColor = bCol;
                barTrack.Add(barFill);
                row.Add(barTrack);

                tableCol.Add(row);
            }

            reactorPanel.Add(tableCol);
            col.Add(reactorPanel);
            return col;
        }

        private void AddVaultFilterPill(VisualElement bar, int filterKey, string labelTxt, Font bodyFont)
        {
            var pill = new Button(() =>
            {
                if (_sanctuaryVaultFilter == filterKey) return;
                _sanctuaryVaultFilter = filterKey;
                RebuildView();
            })
            {
                name = $"btn_gem_filter_{filterKey}",
                text = labelTxt
            };
            pill.AddToClassList("pd-gs-filter-pill");
            if (_sanctuaryVaultFilter == filterKey) pill.AddToClassList("pd-gs-filter-pill--active");
            ApplyHubFont(pill, bodyFont);
            bar.Add(pill);
        }

        // =========================================================================
        // COREOGRAFIA DE FUSAO (~1.4s) + DISPARO DO MODAL DE RESULTADO
        // =========================================================================
        private float GetSanctuaryCharge01()
        {
            if (_sanctuaryFusionState == SanctuaryFusionState.Charging)
                return Mathf.Clamp01(_sanctuaryFusionTimer / 0.65f);
            if (_sanctuaryFusionState == SanctuaryFusionState.Imploding)
                return 1f;
            return 0f;
        }

        private float GetSanctuaryShockwave01() =>
            _sanctuaryFusionState == SanctuaryFusionState.SuccessPop ? Mathf.Clamp01(_sanctuaryFusionTimer / 0.55f) : 0f;

        private float GetSanctuaryFail01() =>
            _sanctuaryFusionState == SanctuaryFusionState.FailFracture ? Mathf.Clamp01(_sanctuaryFusionTimer / 0.55f) : 0f;

        private void BeginSanctuaryFusionChoreography(string sourceGemId, int tier, bool useCrystalDust)
        {
            if (_sanctuaryFusionState != SanctuaryFusionState.Idle) return;
            if (!PassGemWorkbenchGate(GemWorkbenchOperation.Fuse)) return;

            _sanctuaryPendingGemId = sourceGemId;
            _sanctuaryPendingTier = tier;
            _sanctuaryPendingUseDust = useCrystalDust;
            _sanctuaryFusionState = SanctuaryFusionState.Charging;
            _sanctuaryFusionTimer = 0f;
        }

        private void UpdateSanctuaryFusionChoreography(
            float dt,
            VisualElement coreGemFloatEl,
            VisualElement coreVfxEl,
            InventorySystem inv)
        {
            if (_sanctuaryFusionState == SanctuaryFusionState.Idle)
            {
                if (coreGemFloatEl != null)
                {
                    float hoverY = Mathf.Sin(_gwArtTime * 2.1f) * 4.5f;
                    coreGemFloatEl.style.translate = new StyleTranslate(new Translate(0f, hoverY));
                    coreGemFloatEl.style.scale = new StyleScale(new Scale(Vector3.one));
                }
                return;
            }

            _sanctuaryFusionTimer += dt;

            switch (_sanctuaryFusionState)
            {
                case SanctuaryFusionState.Charging:
                {
                    if (coreGemFloatEl != null)
                    {
                        float u = Mathf.Clamp01(_sanctuaryFusionTimer / 0.65f);
                        float amp = 1.8f + u * 3.4f;
                        coreGemFloatEl.style.translate = new StyleTranslate(new Translate(
                            Mathf.Sin(_gwArtTime * 68f) * amp,
                            Mathf.Cos(_gwArtTime * 81f) * amp));
                        float sc = 1f + u * 0.09f;
                        coreGemFloatEl.style.scale = new StyleScale(new Scale(new Vector3(sc, sc, 1f)));
                    }
                    if (_sanctuaryFusionTimer >= 0.65f)
                    {
                        _sanctuaryFusionState = SanctuaryFusionState.Imploding;
                        _sanctuaryFusionTimer = 0f;
                    }
                    break;
                }
                case SanctuaryFusionState.Imploding:
                {
                    if (coreGemFloatEl != null)
                    {
                        float u = Mathf.Clamp01(_sanctuaryFusionTimer / 0.20f);
                        float sc = Mathf.Lerp(1.09f, 0.68f, u);
                        coreGemFloatEl.style.translate = new StyleTranslate(new Translate(0f, 0f));
                        coreGemFloatEl.style.scale = new StyleScale(new Scale(new Vector3(sc, sc, 1f)));
                    }
                    if (_sanctuaryFusionTimer >= 0.20f)
                        ResolveSanctuaryPendingFusion(inv);
                    break;
                }
                case SanctuaryFusionState.SuccessPop:
                {
                    if (coreGemFloatEl != null)
                    {
                        float u = Mathf.Clamp01(_sanctuaryFusionTimer / 0.55f);
                        float sc = u < 0.55f
                            ? Mathf.Lerp(0.72f, 1.18f, u / 0.55f)
                            : Mathf.Lerp(1.18f, 1.00f, (u - 0.55f) / 0.45f);
                        coreGemFloatEl.style.translate = new StyleTranslate(new Translate(0f, -5f * (1f - u)));
                        coreGemFloatEl.style.scale = new StyleScale(new Scale(new Vector3(sc, sc, 1f)));
                    }
                    if (_sanctuaryFusionTimer >= 0.55f)
                    {
                        _sanctuaryFusionState = SanctuaryFusionState.Idle;
                        _sanctuaryFusionTimer = 0f;
                        RebuildView();
                    }
                    break;
                }
                case SanctuaryFusionState.FailFracture:
                {
                    if (coreGemFloatEl != null)
                    {
                        float u = Mathf.Clamp01(_sanctuaryFusionTimer / 0.55f);
                        float sx = Mathf.Sin(u * Mathf.PI * 6f) * 10f * (1f - u);
                        coreGemFloatEl.style.translate = new StyleTranslate(new Translate(sx, 0f));
                        coreGemFloatEl.style.scale = new StyleScale(new Scale(Vector3.one));
                    }
                    if (_sanctuaryFusionTimer >= 0.55f)
                    {
                        _sanctuaryFusionState = SanctuaryFusionState.Idle;
                        _sanctuaryFusionTimer = 0f;
                        RebuildView();
                    }
                    break;
                }
            }
        }

        private void ResolveSanctuaryPendingFusion(InventorySystem inv)
        {
            string sourceGemId = _sanctuaryPendingGemId;
            int tier = _sanctuaryPendingTier;
            bool useCrystalDust = _sanctuaryPendingUseDust;

            int chancePct = GemSocketManager.GetFusionSuccessChancePercent(tier);
            int costPaid = useCrystalDust
                ? GemSocketManager.GetFusionDustCost(tier)
                : GemSocketManager.GetFusionSovereignCost(tier);

            var prevDef = ItemCatalog.Get(sourceGemId);
            GemFamily fam = _selectedCodexGemFamily;
            if (GemSocketManager.TryParseGemId(sourceGemId, out var parsedFam, out _))
                fam = parsedFam;

            string upgradedId;
            string msg;
            GemFusionOutcome outcome;

            if (useCrystalDust)
            {
                int dust = _session != null ? _session.CrystalDust : 0;
                outcome = GemSocketManager.TryFuseTwoGemsWithDust(sourceGemId, inv, ref dust, out upgradedId, out msg);
                if (_session != null) _session.CrystalDust = dust;
            }
            else
            {
                outcome = GemSocketManager.TryFuseTwoGems(sourceGemId, inv, out upgradedId, out msg);
            }

            bool ok = outcome == GemFusionOutcome.Succeeded;
            if (outcome != GemFusionOutcome.Invalid)
            {
                GemWorkbenchAccess.RecordMutation(GemVenue);
                _session?.NotifyStateChanged();
                _session?.TryAutoPersistActiveCampaignSlot();
            }

            if (ok && !string.IsNullOrEmpty(upgradedId))
            {
                GameAudioManager.PlaySfxResourceGlobal("Audio/SFX/mystic_general/gen_ui_gem_fuse_success", 0.92f);
                _selectedGemId = upgradedId;
                _gemAltarShowCodex = false;
                _sanctuaryPreviewTier = Mathf.Clamp(tier + 1, 1, GemSocketCatalog.TierCount);
                _manometerBasePct = GemSocketManager.GetFusionSuccessChancePercent(Mathf.Clamp(_sanctuaryPreviewTier, 1, GemSocketCatalog.TierCount - 1));
                _sanctuaryFusionState = SanctuaryFusionState.SuccessPop;
                _sanctuaryFusionTimer = 0f;

                var upDef = ItemCatalog.Get(upgradedId);
                _sanctuaryResultModal = new SanctuaryFusionResultData
                {
                    IsSuccess = true,
                    Family = fam,
                    PrevTier = tier,
                    NewTier = tier + 1,
                    PrevGemId = sourceGemId,
                    ResultGemId = upgradedId,
                    PrevGemName = prevDef?.Name ?? sourceGemId,
                    ResultGemName = upDef?.Name ?? upgradedId,
                    PrevStats = prevDef != null ? GemSocketManager.BuildGemShortBonusText(prevDef) : "",
                    ResultStats = upDef != null ? GemSocketManager.BuildGemShortBonusText(upDef) : "",
                    AppliedChancePct = chancePct,
                    UsedCrystalDust = useCrystalDust,
                    CostPaid = costPaid,
                    DetailMessage = msg
                };
                _sanctuaryResultElapsed = 0f;
            }
            else if (outcome == GemFusionOutcome.Failed)
            {
                GameAudioManager.PlaySfxResourceGlobal("Audio/SFX/mystic_general/gen_ui_gem_fuse_fail", 0.85f);
                _sanctuaryFusionState = SanctuaryFusionState.FailFracture;
                _sanctuaryFusionTimer = 0f;
                _manometerVelocity -= 180f;

                _sanctuaryResultModal = new SanctuaryFusionResultData
                {
                    IsSuccess = false,
                    Family = fam,
                    PrevTier = tier,
                    NewTier = tier,
                    PrevGemId = sourceGemId,
                    ResultGemId = sourceGemId,
                    PrevGemName = prevDef?.Name ?? sourceGemId,
                    ResultGemName = prevDef?.Name ?? sourceGemId,
                    PrevStats = prevDef != null ? GemSocketManager.BuildGemShortBonusText(prevDef) : "",
                    ResultStats = "",
                    AppliedChancePct = chancePct,
                    UsedCrystalDust = useCrystalDust,
                    CostPaid = costPaid,
                    DetailMessage = msg
                };
                _sanctuaryResultElapsed = 0f;
            }
            else
            {
                _sanctuaryFusionState = SanctuaryFusionState.Idle;
                _sanctuaryFusionTimer = 0f;
            }

            _feedback?.ShowToast(msg, ok ? CombatFeedbackStyle.AchievementToast : CombatFeedbackStyle.NormalDamage, 2.4f);
            if (outcome != GemFusionOutcome.Invalid)
                OnForgeActionPerformed?.Invoke(ok);
        }

        // =========================================================================
        // CAMADA 50 — MODAL DE RESULTADO DA FUSAO (OBSIDIANA LIMPA + PNG REAL)
        // =========================================================================
        private VisualElement BuildGemSanctuaryResultModalOverlay(
            SanctuaryFusionResultData data,
            Font titleFont,
            Font bodyFont,
            out VisualElement vfxLayer,
            out VisualElement cardEl,
            out VisualElement auraEl)
        {
            var pal = GemSanctuaryArt.GetPalette(data.Family);

            var overlay = new VisualElement { name = "gem_sanctuary_result_modal_overlay" };
            overlay.AddToClassList("pd-gs-modal-overlay");

            vfxLayer = new VisualElement { pickingMode = PickingMode.Ignore };
            vfxLayer.AddToClassList("pd-gs-abs-fill");
            var vfxLayerLocal = vfxLayer;
            vfxLayerLocal.generateVisualContent += ctx =>
                GemSanctuaryArt.PaintFusionResultModalBackdropGlow(
                    ctx, GemModalFrameArt.LocalRect(vfxLayerLocal), pal, data.IsSuccess, _sanctuaryResultElapsed, _gwArtTime);
            overlay.Add(vfxLayer);

            cardEl = new VisualElement { name = "gem_sanctuary_result_modal_card" };
            cardEl.AddToClassList("pd-gs-modal-card");
            cardEl.AddToClassList(data.IsSuccess ? "pd-gs-modal-card--success" : "pd-gs-modal-card--fail");

            var kickerRow = new VisualElement { pickingMode = PickingMode.Ignore };
            kickerRow.AddToClassList("pd-gs-modal-kicker-row");
            if (data.IsSuccess)
            {
                AddSanctuarySpriteIcon(kickerRow, GemSanctuaryArt.TexIconTabGems, "pd-gs-modal-kicker-icon");
                var kicker = new Label("RESSONÂNCIA PRISMÁTICA ALCANÇADA");
                kicker.AddToClassList("pd-gs-modal-kicker");
                kicker.style.color = new Color(0.42f, 0.98f, 0.68f, 1f);
                ApplyHubFont(kicker, bodyFont);
                kickerRow.Add(kicker);
            }
            else
            {
                var warnTex = Resources.Load<Texture2D>("Textures/UI/Icons/icon_ui_warning_overload");
                if (warnTex != null)
                {
                    var warnIcon = new Image { image = warnTex, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                    warnIcon.AddToClassList("pd-gs-modal-kicker-icon");
                    kickerRow.Add(warnIcon);
                }
                var kicker = new Label("INSTABILIDADE NO CRUCÍBULO DE ÉTER");
                kicker.AddToClassList("pd-gs-modal-kicker");
                kicker.style.color = new Color(1.00f, 0.42f, 0.34f, 1f);
                ApplyHubFont(kicker, bodyFont);
                kickerRow.Add(kicker);
            }
            cardEl.Add(kickerRow);

            var title = new Label(data.IsSuccess ? "FUSÃO PRISMÁTICA CONCLUÍDA!" : "FUSÃO FALHOU — CRISTAL FRATURADO");
            title.AddToClassList("pd-gs-modal-title");
            title.style.color = data.IsSuccess ? GemSanctuaryArt.GoldBright : new Color(1.00f, 0.56f, 0.44f, 1f);
            ApplyHubFont(title, titleFont);
            cardEl.Add(title);

            var gemStage = new VisualElement { name = "gem_sanctuary_modal_gem_stage", pickingMode = PickingMode.Ignore };
            gemStage.AddToClassList("pd-gs-modal-gem-stage");
            gemStage.generateVisualContent += ctx =>
                GemSanctuaryArt.PaintFusionResultGemStageVfx(
                    ctx, GemModalFrameArt.LocalRect(gemStage), pal, data.IsSuccess, _sanctuaryResultElapsed, _gwArtTime);

            auraEl = new VisualElement { pickingMode = PickingMode.Ignore };
            auraEl.AddToClassList("pd-gs-modal-gem-aura");
            var auraTex = GemSanctuaryArt.LoadSprite(data.IsSuccess ? GemSanctuaryArt.TexAuraHexGold : GemSanctuaryArt.TexAuraHexCrimson);
            if (auraTex != null)
            {
                auraEl.style.backgroundImage = new StyleBackground(auraTex);
                auraEl.style.unityBackgroundImageTintColor = data.IsSuccess
                    ? GemSanctuaryArt.WithA(Color.Lerp(GemSanctuaryArt.GoldBright, pal.Primary, 0.45f), 0.78f)
                    : new Color(0.92f, 0.22f, 0.18f, 0.68f);
            }
            gemStage.Add(auraEl);

            var flareEl = new VisualElement { pickingMode = PickingMode.Ignore };
            flareEl.AddToClassList("pd-gs-modal-gem-flare");
            var flareTex = GemSanctuaryArt.LoadSprite(data.IsSuccess ? GemSanctuaryArt.TexFlareStar : GemSanctuaryArt.TexFlareBurst);
            if (flareTex != null)
            {
                flareEl.style.backgroundImage = new StyleBackground(flareTex);
                flareEl.style.unityBackgroundImageTintColor = data.IsSuccess
                    ? GemSanctuaryArt.WithA(GemSanctuaryArt.GoldBright, 0.45f)
                    : new Color(0.90f, 0.26f, 0.18f, 0.35f);
            }
            gemStage.Add(flareEl);

            var gemTex = GemSanctuaryArt.LoadCoreGemTexture(data.Family, data.IsSuccess ? data.NewTier : data.PrevTier);
            if (gemTex != null)
            {
                var gImg = new Image { image = gemTex, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                gImg.AddToClassList("pd-gs-modal-gem-img");
                if (!data.IsSuccess)
                    gImg.tintColor = new Color(0.72f, 0.62f, 0.62f, 0.90f);
                gemStage.Add(gImg);
            }
            cardEl.Add(gemStage);

            var gemNameLbl = new Label(data.IsSuccess
                ? $"{data.ResultGemName.ToUpperInvariant()} · TIER {data.NewTier}"
                : $"{data.PrevGemName.ToUpperInvariant()} · TIER {data.PrevTier}");
            gemNameLbl.AddToClassList("pd-gs-modal-gem-name");
            ApplyHubFont(gemNameLbl, titleFont);
            cardEl.Add(gemNameLbl);

            var detailBox = new VisualElement();
            detailBox.AddToClassList("pd-gs-modal-detail-box");
            if (!data.IsSuccess) detailBox.AddToClassList("pd-gs-modal-detail-box--fail");

            if (data.IsSuccess)
            {
                var tierFlow = new Label($"EVOLUÇÃO: T{data.PrevTier} → T{data.NewTier} ({data.AppliedChancePct}% de chance)");
                tierFlow.AddToClassList("pd-gs-modal-detail-head");
                ApplyHubFont(tierFlow, bodyFont);
                detailBox.Add(tierFlow);

                var prevLine = new Label($"Antes (T{data.PrevTier}): {data.PrevStats}");
                prevLine.AddToClassList("pd-gs-modal-stat-prev");
                ApplyHubFont(prevLine, bodyFont);
                detailBox.Add(prevLine);

                var newLine = new Label($"✦ Novo (T{data.NewTier}): {data.ResultStats}");
                newLine.AddToClassList("pd-gs-modal-stat-new");
                ApplyHubFont(newLine, titleFont);
                detailBox.Add(newLine);
            }
            else
            {
                var failHead = new Label($"PRESSÃO INSTÁVEL · TAXA DA RECEITA: {data.AppliedChancePct}%");
                failHead.AddToClassList("pd-gs-modal-detail-head--fail");
                ApplyHubFont(failHead, bodyFont);
                detailBox.Add(failHead);

                string costStr = data.UsedCrystalDust
                    ? $"{data.CostPaid:N0} Pó de Estrela consumidos"
                    : $"{data.CostPaid:N0} SOB consumidos";
                var failBody = new Label(string.IsNullOrEmpty(data.DetailMessage)
                    ? $"A ressonância rompeu no pico da fusão ({costStr}). 1 gema permaneceu intacta."
                    : $"{data.DetailMessage}\n({costStr})");
                failBody.AddToClassList("pd-gs-modal-stat-prev");
                ApplyHubFont(failBody, bodyFont);
                detailBox.Add(failBody);
            }
            cardEl.Add(detailBox);

            var closeBtn = new Button(() =>
            {
                _sanctuaryResultModal = null;
                RebuildView();
            })
            {
                name = "btn_gem_sanctuary_result_close",
                text = data.IsSuccess ? "COLETAR & CONTINUAR" : "CONTINUAR"
            };
            closeBtn.AddToClassList("pd-gs-modal-cta");
            ApplyHubFont(closeBtn, titleFont);
            cardEl.Add(closeBtn);

            overlay.Add(cardEl);
            return overlay;
        }

        // =========================================================================
        // HELPERS LOCAIS
        // =========================================================================
        private List<CombatUnitState> CollectPartyUnitsForDestiny(CombatUnitState activeUnit)
        {
            var list = new List<CombatUnitState>();
            if (_session?.PlayerSquad != null)
            {
                for (int i = 0; i < _session.PlayerSquad.Count; i++)
                {
                    var u = _session.PlayerSquad[i];
                    if (u != null && !list.Contains(u)) list.Add(u);
                }
            }
            if (_session?.ReserveSquad != null)
            {
                for (int i = 0; i < _session.ReserveSquad.Count; i++)
                {
                    var u = _session.ReserveSquad[i];
                    if (u != null && !list.Contains(u)) list.Add(u);
                }
            }
            if (activeUnit != null && !list.Contains(activeUnit))
                list.Add(activeUnit);
            return list;
        }

        private static void AddSanctuarySpriteIcon(VisualElement parent, string spriteName, string className)
        {
            var tex = GemSanctuaryArt.LoadSprite(spriteName);
            if (tex == null || parent == null) return;
            var img = new Image { image = tex, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
            img.AddToClassList(className);
            parent.Add(img);
        }

        private static string ResolveLocalizedEquipmentName(ItemDefinition def, string eqId, bool isHistorical, GameLanguage lang)
        {
            string localized = def != null
                ? (isHistorical
                    ? HistoricalInventoryLocalization.GetItemName(def, lang)
                    : LocalizationCatalog.TranslateText(def.Name ?? eqId, lang))
                : eqId;
            return string.IsNullOrEmpty(localized) ? (def?.Name ?? eqId) : localized;
        }

        private static Color GetFusionChanceColor(int pct)
        {
            if (pct >= 70) return new Color(0.26f, 0.94f, 0.54f, 1f);
            if (pct >= 55) return new Color(0.64f, 0.92f, 0.34f, 1f);
            if (pct >= 40) return new Color(0.98f, 0.76f, 0.24f, 1f);
            if (pct >= 20) return new Color(0.98f, 0.48f, 0.22f, 1f);
            return new Color(0.98f, 0.28f, 0.26f, 1f);
        }

        private static string GetFamilyShortName(GemFamily family)
        {
            switch (family)
            {
                case GemFamily.Safira: return "Safira";
                case GemFamily.Esmeralda: return "Esmeralda";
                case GemFamily.Diamante: return "Diamante";
                case GemFamily.Ametista: return "Ametista";
                case GemFamily.Opala: return "Opala";
                default: return "Rubi";
            }
        }

        private static string ShortenLabel(string text, int maxLen)
        {
            if (string.IsNullOrEmpty(text) || text.Length <= maxLen) return text ?? "";
            return text.Substring(0, maxLen - 1) + ".";
        }

        private static string GetSanctuarySlotLabel(EquipmentSlot slot) =>
            GetSanctuarySlotLabel(slot, LocalizationCatalog.ActiveLanguage);

        private static string GetSanctuarySlotLabel(EquipmentSlot slot, GameLanguage lang)
        {
            switch (slot)
            {
                case EquipmentSlot.Weapon:       return PickSlotLang(lang, "ARMA", "WEAPON", "ARME", "WAFFE", "武器", "سلاح");
                case EquipmentSlot.Shield:       return PickSlotLang(lang, "SECUNDÁRIA", "OFF-HAND", "MAIN SEC.", "NEBENHAND", "副手", "يد ثانوية");
                case EquipmentSlot.Headpiece:    return PickSlotLang(lang, "ELMO", "HELMET", "CASQUE", "HELM", "头盔", "خوذة");
                case EquipmentSlot.Armor:        return PickSlotLang(lang, "ARMADURA", "ARMOR", "ARMURE", "RÜSTUNG", "护甲", "درع");
                case EquipmentSlot.Forearm:      return PickSlotLang(lang, "ANTEBRAÇO", "FOREARM", "AVANT-BRAS", "UNTERARM", "前臂", "ساعد");
                case EquipmentSlot.Arm:          return PickSlotLang(lang, "BRAÇADEIRA", "ARM", "BRAS", "ARM", "臂甲", "ذراع");
                case EquipmentSlot.LegShinKnee:  return PickSlotLang(lang, "PERNEIRA", "LEGS", "JAMBES", "BEINE", "护腿", "ساقان");
                case EquipmentSlot.Feet:         return PickSlotLang(lang, "BOTAS", "BOOTS", "BOTTES", "STIEFEL", "战靴", "أحذية");
                case EquipmentSlot.Gloves:       return PickSlotLang(lang, "LUVAS", "GLOVES", "GANTS", "HANDSCHUHE", "手套", "قفازات");
                case EquipmentSlot.Necklace:     return PickSlotLang(lang, "COLAR", "NECKLACE", "COLLIER", "HALSKETTE", "项链", "قلادة");
                case EquipmentSlot.Ring:         return PickSlotLang(lang, "ANEL", "RING", "ANNEAU", "RING", "戒指", "خاتم");
                case EquipmentSlot.Ring2:        return PickSlotLang(lang, "ANEL II", "RING II", "ANNEAU II", "RING II", "戒指 II", "خاتم II");
                case EquipmentSlot.HiddenWeapon: return PickSlotLang(lang, "ARMA OCULTA", "HIDDEN WEAPON", "ARME CACHÉE", "VERSTECKTE WAFFE", "暗器", "سلاح خفي");
                case EquipmentSlot.Pet:          return PickSlotLang(lang, "COMPANHEIRO", "COMPANION", "COMPAGNON", "BEGLEITER", "伙伴", "مرافق");
                default:                         return slot.ToString().ToUpperInvariant();
            }
        }

        private static string PickSlotLang(GameLanguage lang, string pt, string en, string fr, string al, string ch, string ar)
        {
            switch (lang)
            {
                case GameLanguage.EN: return en;
                case GameLanguage.FR: return fr;
                case GameLanguage.AL: return al;
                case GameLanguage.CH: return ch;
                case GameLanguage.AR: return ar;
                default:              return pt;
            }
        }
    }
}
