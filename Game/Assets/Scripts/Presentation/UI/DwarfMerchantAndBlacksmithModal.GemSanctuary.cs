using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Localization;
using PlanetDiscover.Presentation.Audio;
using PlanetDiscover.Presentation.Party;

namespace PlanetDiscover.Presentation.UI
{
    public sealed partial class DwarfMerchantAndBlacksmithModal
    {
        // =========================================================================
        // ESTADO DO SANTUÁRIO DAS GEMAS AAA (ALTAR 16:9 + MANÔMETRO + MODAIS AAA)
        // =========================================================================
        private int _sanctuaryPreviewTier = 6;
        private bool _sanctuaryUseCrystalDust;
        private float _manometerTargetPct = 75f;
        private float _manometerDisplayPct = 75f;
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

        private VisualElement BuildGemSanctuaryTopTrapezoidPlaque(Font titleFont)
        {
            var plaque = new VisualElement { name = "gem_sanctuary_top_plaque", pickingMode = PickingMode.Ignore };
            plaque.AddToClassList("pd-gs-top-plaque");
            var plaqueTex = GemSanctuaryArt.LoadSprite(GemSanctuaryArt.TexFrameTopPlaque);
            if (plaqueTex != null)
                plaque.style.backgroundImage = new StyleBackground(plaqueTex);

            var l1 = new Label("CRUCÍBULO DE RESSONÂNCIA PRISMÁTICA") { pickingMode = PickingMode.Ignore };
            l1.AddToClassList("pd-gs-top-plaque-main");
            ApplyHubFont(l1, titleFont);
            plaque.Add(l1);

            var l2 = new Label("& CONDUTO DE ÉTER VIVO") { pickingMode = PickingMode.Ignore };
            l2.AddToClassList("pd-gs-top-plaque-sub");
            ApplyHubFont(l2, titleFont);
            plaque.Add(l2);

            return plaque;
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

            var ownedGems = CollectOwnedGemVaultEntries(inv);
            if (ownedGems.Count > 0)
            {
                bool selValid = !string.IsNullOrEmpty(_selectedGemId)
                                && ownedGems.Exists(e => string.Equals(e.GemId, _selectedGemId, StringComparison.OrdinalIgnoreCase));
                if (!selValid)
                    _selectedGemId = ownedGems[0].GemId;

                if (GemSocketManager.TryParseGemId(_selectedGemId, out var selFam, out int selT) && !_gemAltarShowCodex)
                {
                    _selectedCodexGemFamily = selFam;
                    _sanctuaryPreviewTier = selT;
                }
            }
            else
            {
                _selectedGemId = "";
            }

            EnsureValidSelectedGemSlot(unit);

            var pal = GemSanctuaryArt.GetPalette(_selectedCodexGemFamily);
            bool gemMenuLocked = GemVenue == GemWorkbenchVenue.MenuAnywhere && GemWorkbenchAccess.IsMenuLocked();

            GemVaultEntry activeVaultEntry = default;
            bool hasActiveVaultGem = false;
            for (int i = 0; i < ownedGems.Count; i++)
            {
                if (string.Equals(ownedGems[i].GemId, _selectedGemId, StringComparison.OrdinalIgnoreCase))
                {
                    activeVaultEntry = ownedGems[i];
                    hasActiveVaultGem = true;
                    break;
                }
            }

            int activeFusionTier = hasActiveVaultGem
                ? Mathf.Clamp(activeVaultEntry.Tier, 1, GemSocketCatalog.TierCount - 1)
                : Mathf.Clamp(_sanctuaryPreviewTier, 1, GemSocketCatalog.TierCount - 1);
            int defaultManometerPct = GemSocketManager.GetFusionSuccessChancePercent(activeFusionTier);
            if (_sanctuaryFusionState == SanctuaryFusionState.Idle)
            {
                _manometerTargetPct = defaultManometerPct;
                _manometerIsRisky = defaultManometerPct <= 20;
            }

            // Viewport raiz + Palco 16:9 travado em proporção exata
            var viewport = new VisualElement { name = "gem_workshop_root" };
            viewport.AddToClassList("pd-gs-viewport");
            viewport.EnableInClassList("pd-gw--locked", gemMenuLocked);

            var stage = new VisualElement { name = "gem_sanctuary_stage" };
            stage.AddToClassList("pd-gs-stage");

            viewport.RegisterCallback<GeometryChangedEvent>(e =>
            {
                float vw = e.newRect.width;
                float vh = e.newRect.height;
                if (vw < 100f || vh < 100f) return;
                float targetW = vh * (16f / 9f);
                if (vw > targetW + 8f)
                {
                    stage.style.width = targetW;
                    stage.style.height = vh;
                    stage.style.alignSelf = Align.Center;
                }
                else
                {
                    stage.style.width = vw;
                    stage.style.height = Mathf.Min(vh, vw * (9f / 16f));
                    stage.style.alignSelf = Align.Center;
                }
                GemModalFrameArt.ApplyResponsiveClasses(viewport, vw);
            });

            var animatedRepaint = new List<VisualElement>();

            // CAMADA 0: Arte real 16:9 do Altar da Forja (altar_clean_bg.png)
            var altarBg = new VisualElement { name = "gem_sanctuary_altar_bg", pickingMode = PickingMode.Ignore };
            altarBg.AddToClassList("pd-gs-altar-bg");
            var altarTex = GemSanctuaryArt.LoadSprite(GemSanctuaryArt.TexAltarBg);
            if (altarTex != null)
                altarBg.style.backgroundImage = new StyleBackground(altarTex);
            stage.Add(altarBg);

            // CAMADA 10: Atmosfera Viva Neon (halo reativo + canais neon + 18 brasas + vinheta)
            var atmosphere = new VisualElement { name = "gem_sanctuary_atmosphere", pickingMode = PickingMode.Ignore };
            atmosphere.AddToClassList("pd-gs-abs-fill");
            atmosphere.generateVisualContent += ctx =>
                GemSanctuaryArt.PaintAltarAtmosphereNeon(
                    ctx, GemModalFrameArt.LocalRect(atmosphere), pal, _gwArtTime, GetSanctuaryCharge01());
            stage.Add(atmosphere);
            animatedRepaint.Add(atmosphere);

            // Estruturas para os Condutos Dinâmicos de Éter Neon em 45°
            var socketNodes = new List<(VisualElement Node, bool IsActive, bool IsFilled)>();
            VisualElement coreAnchorEl = null;

            // CAMADA 20: Condutos Dinâmicos de Éter Neon em 45° (tripla camada + pulsos duplos)
            var conduitOverlay = new VisualElement { name = "gem_sanctuary_aether_conduits", pickingMode = PickingMode.Ignore };
            conduitOverlay.AddToClassList("pd-gs-abs-fill");
            conduitOverlay.generateVisualContent += ctx =>
            {
                if (coreAnchorEl == null || socketNodes.Count == 0) return;
                Rect stageRect = GemModalFrameArt.LocalRect(conduitOverlay);
                if (stageRect.width < 120f || stageRect.height < 120f) return;

                Vector2 coreLocal = conduitOverlay.WorldToLocal(coreAnchorEl.worldBound.center);
                if (float.IsNaN(coreLocal.x) || float.IsNaN(coreLocal.y)) return;

                var eps = new List<GemSanctuaryArt.ConduitEndpoint>(socketNodes.Count);
                for (int i = 0; i < socketNodes.Count; i++)
                {
                    var sn = socketNodes[i];
                    if (sn.Node == null) continue;
                    Rect wb = sn.Node.worldBound;
                    if (wb.width < 2f || wb.height < 2f) continue;
                    Vector2 loc = conduitOverlay.WorldToLocal(wb.center);
                    if (loc.y < stageRect.yMin + 36f || loc.y > stageRect.yMax - 16f) continue;
                    eps.Add(new GemSanctuaryArt.ConduitEndpoint
                    {
                        Start = loc,
                        IsActive = sn.IsActive,
                        IsFilled = sn.IsFilled
                    });
                }

                GemSanctuaryArt.PaintAetherConduitsNeon(
                    ctx, stageRect, eps, coreLocal, pal, _gwArtTime, GetSanctuaryCharge01());
            };
            stage.Add(conduitOverlay);
            animatedRepaint.Add(conduitOverlay);

            // CAMADA 30: Altar Interativo ancorado em % exatas sobre os nichos, núcleo e pedestais de pedra!
            VisualElement auraGoldEl, auraCrimsonEl, auraVortexEl, coreGemFloatEl, coreVfxEl;
            var altarLayer = BuildGemSanctuaryInteractiveAltarLayer(
                inv, ownedGems, hasActiveVaultGem, activeVaultEntry, pal, titleFont, bodyFont,
                animatedRepaint,
                out coreAnchorEl,
                out auraGoldEl,
                out auraCrimsonEl,
                out auraVortexEl,
                out coreGemFloatEl,
                out coreVfxEl);
            stage.Add(altarLayer);

            // CAMADA 40: Subcabeçalho + Painéis Laterais HUD com Molduras 9-Slice Reais
            var hudLayer = new VisualElement { name = "gem_sanctuary_hud_layer", pickingMode = PickingMode.Ignore };
            hudLayer.AddToClassList("pd-gs-hud-layer");

            // Subcabeçalho: SANTUÁRIO DAS GEMAS à esquerda + pill verde neon à direita
            var subHeader = new VisualElement { name = "gem_sanctuary_subheader", pickingMode = PickingMode.Ignore };
            subHeader.AddToClassList("pd-gs-subheader");

            var shLeft = new VisualElement { pickingMode = PickingMode.Ignore };
            shLeft.AddToClassList("pd-gs-subheader-left");
            var shTitle = new Label("SANTUÁRIO DAS GEMAS") { pickingMode = PickingMode.Ignore };
            shTitle.AddToClassList("pd-gs-title");
            ApplyHubFont(shTitle, titleFont);
            shLeft.Add(shTitle);

            var shSub = new Label(GemVenue == GemWorkbenchVenue.DwarfWorkshop
                ? "OFICINA DO ANÃO · SALA DE MÁQUINAS · DECK 02"
                : "MENU DO HERÓI · ENGASTE REMOTO") { pickingMode = PickingMode.Ignore };
            shSub.AddToClassList("pd-gs-subtitle");
            ApplyHubFont(shSub, bodyFont);
            shLeft.Add(shSub);
            subHeader.Add(shLeft);

            var accessPill = new Label(GemVenue == GemWorkbenchVenue.DwarfWorkshop
                ? "• ANÃO - ACESSO LIVRE"
                : (gemMenuLocked ? "• MENU REMOTO — PREMIUM" : "• MENU REMOTO — ATIVO"))
            { pickingMode = PickingMode.Ignore };
            accessPill.AddToClassList("pd-gs-access-pill");
            var pillGreenTex = GemSanctuaryArt.LoadSprite(GemSanctuaryArt.TexPillGreenNeon);
            if (!gemMenuLocked && pillGreenTex != null)
                accessPill.style.backgroundImage = new StyleBackground(pillGreenTex);
            if (gemMenuLocked) accessPill.AddToClassList("pd-gs-access-pill--locked");
            ApplyHubFont(accessPill, bodyFont);
            subHeader.Add(accessPill);
            hudLayer.Add(subHeader);

            // Row das 2 colunas laterais (centro livre 100% clicável para o Altar!)
            var sideRow = new VisualElement { pickingMode = PickingMode.Ignore };
            sideRow.AddToClassList("pd-gs-side-row");

            var leftPanel = BuildGemSanctuaryLeftColumn(
                squad, unit, inv, pal, titleFont, bodyFont, socketNodes);
            sideRow.Add(leftPanel);

            var centerSpacer = new VisualElement { pickingMode = PickingMode.Ignore };
            centerSpacer.style.flexGrow = 1f;
            sideRow.Add(centerSpacer);

            VisualElement gaugeNeedleEl;
            Label gaugePctLbl;
            var rightCol = BuildGemSanctuaryRightColumn(
                inv, ownedGems, pal, titleFont, bodyFont,
                out gaugeNeedleEl, out gaugePctLbl);
            sideRow.Add(rightCol);

            hudLayer.Add(sideRow);
            stage.Add(hudLayer);

            // CAMADA 50: Modal Cinematográfico AAA de SUCESSO / FALHA da Fusão
            VisualElement modalVfxEl = null;
            VisualElement modalCardEl = null;
            VisualElement modalAuraEl = null;
            if (_sanctuaryResultModal != null)
            {
                var modalOverlay = BuildGemSanctuaryResultModalOverlay(
                    _sanctuaryResultModal, titleFont, bodyFont,
                    out modalVfxEl, out modalCardEl, out modalAuraEl);
                stage.Add(modalOverlay);
                if (modalVfxEl != null) animatedRepaint.Add(modalVfxEl);
                var modalGemStage = modalOverlay.Q("gem_sanctuary_modal_gem_stage");
                if (modalGemStage != null) animatedRepaint.Add(modalGemStage);
            }

            // Camada de VFX legada (compatibilidade)
            var gemBurst = new VisualElement { name = "GemWorkshopUpgradeVfxLayer", pickingMode = PickingMode.Ignore };
            gemBurst.AddToClassList("pd-gs-abs-fill");
            gemBurst.style.display = DisplayStyle.None;
            stage.Add(gemBurst);
            _gemBurstOverlay = gemBurst;

            viewport.Add(stage);

            // Ticker único de animação (~30 fps)
            _gwArtTicker?.Pause();
            _gwArtTicker = stage.schedule.Execute(() =>
            {
                const float dt = 0.033f;
                _gwArtTime += dt;

                // 1. Física de mola + micro-tremor de pressão no ponteiro real do Manômetro de Bronze
                float force = (_manometerTargetPct - _manometerDisplayPct) * 22f;
                _manometerVelocity = (_manometerVelocity + force * dt) * Mathf.Exp(-6.2f * dt);
                _manometerDisplayPct = Mathf.Clamp(_manometerDisplayPct + _manometerVelocity * dt, 0f, 100f);

                float charge01 = GetSanctuaryCharge01();
                float jitterDeg = 0f;
                if (_manometerIsRisky)
                    jitterDeg += Mathf.Sin(_gwArtTime * 28f) * 1.45f + Mathf.Sin(_gwArtTime * 43f) * 0.55f;
                if (charge01 > 0.01f)
                    jitterDeg += Mathf.Sin(_gwArtTime * 52f) * (3.4f * charge01);

                // gauge_arc.png vai de ciano (-125°) a vermelho (+125°); mapeamos 100% -> -125° (ciano/seguro) ou 0% -> +125° (vermelho/risco)
                // Para ficar intuitivo com o arco (ciano esquerda = seguro, vermelho direita = arriscado):
                float rate01 = Mathf.Clamp01(_manometerDisplayPct / 100f);
                float needleDeg = -125f + (1f - rate01) * 250f + jitterDeg;
                if (gaugeNeedleEl != null)
                    gaugeNeedleEl.style.rotate = new StyleRotate(new Rotate(Angle.Degrees(needleDeg)));
                if (gaugePctLbl != null)
                    gaugePctLbl.text = $"{Mathf.RoundToInt(_manometerDisplayPct)}%";

                // 2. Rotação das auras hexagonais reais + Modo Iridescente exclusivo da Opala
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

                // 3. Coreografia de Fusão (~1.4s)
                UpdateSanctuaryFusionChoreography(dt, coreGemFloatEl, coreVfxEl, inv);

                // 4. Animação de entrada do Modal Cinematográfico AAA de Sucesso / Falha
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
                                ? Mathf.Lerp(0.72f, 1.05f, e / 0.24f)
                                : (e < 0.42f ? Mathf.Lerp(1.05f, 1.00f, (e - 0.24f) / 0.18f) : 1f);
                            modalCardEl.style.scale = new StyleScale(new Scale(new Vector3(sc, sc, 1f)));
                        }
                        else
                        {
                            float shake = e < 0.45f ? Mathf.Sin(e * 62f) * 11f * (1f - e / 0.45f) : 0f;
                            float sc = e < 0.20f ? Mathf.Lerp(0.86f, 1.00f, e / 0.20f) : 1f;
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
        // CAMADA 30 — ALTAR INTERATIVO ANCORADO EM % EXATAS SOBRE altar_clean_bg.png
        // =========================================================================
        private VisualElement BuildGemSanctuaryInteractiveAltarLayer(
            InventorySystem inv,
            List<GemVaultEntry> ownedGems,
            bool hasActiveVaultGem,
            GemVaultEntry activeVaultEntry,
            GemSanctuaryArt.GemSanctuaryPalette pal,
            Font titleFont,
            Font bodyFont,
            List<VisualElement> animatedRepaint,
            out VisualElement coreAnchorEl,
            out VisualElement auraGoldEl,
            out VisualElement auraCrimsonEl,
            out VisualElement auraVortexEl,
            out VisualElement coreGemFloatEl,
            out VisualElement coreVfxEl)
        {
            var layer = new VisualElement { name = "gem_sanctuary_altar_layer", pickingMode = PickingMode.Ignore };
            layer.AddToClassList("pd-gs-abs-fill");

            // 1. AS 6 GEMAS MESTRAS ANCORADAS EXATAMENTE SOBRE OS 6 NICHOS HEXAGONAIS DO ARCO
            for (int i = 0; i < GemSanctuaryArt.ArcOrder.Length; i++)
            {
                var fam = GemSanctuaryArt.ArcOrder[i];
                var fPal = GemSanctuaryArt.GetPalette(fam);
                bool isSel = fam == _selectedCodexGemFamily;
                Vector2 anchor = GemSanctuaryArt.AltarArchAnchors[i];

                var nodeBtn = new Button(() =>
                {
                    _selectedCodexGemFamily = fam;
                    var match = ownedGems.Find(e => e.Family == fam);
                    if (!string.IsNullOrEmpty(match.GemId))
                    {
                        _selectedGemId = match.GemId;
                        _sanctuaryPreviewTier = match.Tier;
                        _gemAltarShowCodex = false;
                    }
                    else
                    {
                        _gemAltarShowCodex = true;
                        _sanctuaryPreviewTier = 6;
                    }
                    RebuildView();
                })
                { name = $"gem_sanctuary_arc_{fam}" };
                nodeBtn.AddToClassList("pd-gs-arc-pin");
                if (isSel) nodeBtn.AddToClassList("pd-gs-arc-pin--selected");
                nodeBtn.style.left = Length.Percent(anchor.x * 100f);
                nodeBtn.style.top = Length.Percent(anchor.y * 100f);

                // Rótulo neon acima do nicho
                var lblStack = new VisualElement { pickingMode = PickingMode.Ignore };
                lblStack.AddToClassList("pd-gs-arc-pin-labels");
                var fTitle = new Label(fPal.DisplayName) { pickingMode = PickingMode.Ignore };
                fTitle.AddToClassList("pd-gs-arc-name");
                fTitle.style.color = fPal.Primary;
                ApplyHubFont(fTitle, titleFont);
                lblStack.Add(fTitle);

                var fStats = new Label(fPal.StatSummary) { pickingMode = PickingMode.Ignore };
                fStats.AddToClassList("pd-gs-arc-stats");
                ApplyHubFont(fStats, bodyFont);
                lblStack.Add(fStats);
                nodeBtn.Add(lblStack);

                // Gema mestra real assentada dentro do nicho hexagonal de pedra
                var masterTex = GemSanctuaryArt.LoadMasterGemTexture(fam);
                if (masterTex != null)
                {
                    var gImg = new Image { image = masterTex, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                    gImg.AddToClassList("pd-gs-arc-gem-img");
                    nodeBtn.Add(gImg);
                }

                layer.Add(nodeBtn);
            }

            // 2. BANNER ENCICLOPÉDIA DE LAPIDAÇÃO (usando frame_banner_horiz.png real)
            var encBanner = new VisualElement { pickingMode = PickingMode.Ignore };
            encBanner.AddToClassList("pd-gs-enc-pin");
            var bannerTex = GemSanctuaryArt.LoadSprite(GemSanctuaryArt.TexFrameBannerHoriz);
            if (bannerTex != null)
                encBanner.style.backgroundImage = new StyleBackground(bannerTex);

            var encTitle = new Label("ENCICLOPÉDIA DE LAPIDAÇÃO") { pickingMode = PickingMode.Ignore };
            encTitle.AddToClassList("pd-gs-enc-title");
            ApplyHubFont(encTitle, titleFont);
            encBanner.Add(encTitle);

            var encFam = new Label($"FAMÍLIA {pal.DisplayName} — T1 A T6  {pal.BracketSummary}") { pickingMode = PickingMode.Ignore };
            encFam.AddToClassList("pd-gs-enc-fam-inline");
            encFam.style.color = Color.Lerp(pal.Primary, Color.white, 0.35f);
            ApplyHubFont(encFam, bodyFont);
            encBanner.Add(encFam);
            layer.Add(encBanner);

            // 3. NÚCLEO HEXAGONAL CENTRAL ANCORADO EM (50.0%, 55.6%)
            var coreWrap = new VisualElement { name = "gem_sanctuary_core_wrap", pickingMode = PickingMode.Ignore };
            coreWrap.AddToClassList("pd-gs-core-pin");
            coreWrap.style.left = Length.Percent(GemSanctuaryArt.AltarCoreAnchor.x * 100f);
            coreWrap.style.top = Length.Percent(GemSanctuaryArt.AltarCoreAnchor.y * 100f);
            coreAnchorEl = coreWrap;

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

            int coreTier = hasActiveVaultGem && activeVaultEntry.Family == _selectedCodexGemFamily
                ? activeVaultEntry.Tier
                : Mathf.Clamp(_sanctuaryPreviewTier, 1, GemSocketCatalog.TierCount);
            var coreTex = GemSanctuaryArt.LoadCoreGemTexture(_selectedCodexGemFamily, coreTier);

            coreGemFloatEl = new VisualElement { pickingMode = PickingMode.Ignore };
            coreGemFloatEl.AddToClassList("pd-gs-core-gem-float");
            if (coreTex != null)
            {
                var cImg = new Image { image = coreTex, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                cImg.AddToClassList("pd-gs-core-gem-img");
                coreGemFloatEl.Add(cImg);
            }
            coreWrap.Add(coreGemFloatEl);
            layer.Add(coreWrap);

            // 4. RÓTULO EVOLUÇÃO + 6 PEDESTAIS T1–T6 ANCORADOS EXATAMENTE SOBRE OS 6 PEDESTAIS DE PEDRA
            var evoBadge = new VisualElement { pickingMode = PickingMode.Ignore };
            evoBadge.AddToClassList("pd-gs-evo-pin");
            var evoTitle = new Label($"EVOLUÇÃO {pal.DisplayName}  (T1 BRUTA → T6 CÓSMICA DE ANU)") { pickingMode = PickingMode.Ignore };
            evoTitle.AddToClassList("pd-gs-evo-title");
            ApplyHubFont(evoTitle, titleFont);
            evoBadge.Add(evoTitle);
            layer.Add(evoBadge);

            for (int t = 1; t <= GemSocketCatalog.TierCount; t++)
            {
                int capT = t;
                string tid = GemSocketCatalog.BuildGemId(_selectedCodexGemFamily, t);
                int ownedQty = inv != null ? inv.GetCount(tid) : 0;
                bool isSelTier = (_sanctuaryPreviewTier == t)
                    || (hasActiveVaultGem && string.Equals(activeVaultEntry.GemId, tid, StringComparison.OrdinalIgnoreCase));
                Vector2 pAnchor = GemSanctuaryArt.AltarPedestalAnchors[t - 1];

                float hoverAnim = 0f;
                bool isHovered = false;

                var pedBtn = new Button(() =>
                {
                    _sanctuaryPreviewTier = capT;
                    if (ownedQty > 0)
                    {
                        _selectedGemId = tid;
                        _gemAltarShowCodex = false;
                    }
                    else
                    {
                        _gemAltarShowCodex = true;
                    }
                    int previewChance = GemSocketManager.GetFusionSuccessChancePercent(Mathf.Clamp(capT, 1, GemSocketCatalog.TierCount - 1));
                    _manometerTargetPct = previewChance;
                    _manometerIsRisky = previewChance <= 20;
                    RebuildView();
                })
                { name = $"gem_sanctuary_pedestal_t{t}" };
                pedBtn.AddToClassList("pd-gs-pedestal-pin");
                if (isSelTier) pedBtn.AddToClassList("pd-gs-pedestal-pin--selected");
                pedBtn.style.left = Length.Percent(pAnchor.x * 100f);
                pedBtn.style.top = Length.Percent(pAnchor.y * 100f);

                pedBtn.RegisterCallback<PointerEnterEvent>(_ =>
                {
                    isHovered = true;
                    hoverAnim = 0.02f;
                    int previewChance = GemSocketManager.GetFusionSuccessChancePercent(Mathf.Clamp(capT, 1, GemSocketCatalog.TierCount - 1));
                    _manometerTargetPct = previewChance;
                    _manometerIsRisky = previewChance <= 20;
                });
                pedBtn.RegisterCallback<PointerLeaveEvent>(_ => { isHovered = false; });

                pedBtn.generateVisualContent += ctx =>
                {
                    if (isHovered && hoverAnim < 1f) hoverAnim = Mathf.Min(1f, hoverAnim + 0.08f);
                    else if (!isHovered && hoverAnim > 0f) hoverAnim = Mathf.Max(0f, hoverAnim - 0.10f);
                    GemSanctuaryArt.PaintSpecularGlintOverlay(
                        ctx, GemModalFrameArt.LocalRect(pedBtn), hoverAnim, pal.Primary, isSelTier, 0.44f);
                };
                animatedRepaint.Add(pedBtn);

                var pTex = GemSanctuaryArt.LoadTierGemTexture(_selectedCodexGemFamily, t);
                if (pTex != null)
                {
                    var pImg = new Image { image = pTex, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                    pImg.AddToClassList("pd-gs-pedestal-gem");
                    pedBtn.Add(pImg);
                }

                var tLbl = new Label($"T{t}") { pickingMode = PickingMode.Ignore };
                tLbl.AddToClassList("pd-gs-pedestal-tier");
                ApplyHubFont(tLbl, titleFont);
                pedBtn.Add(tLbl);

                if (ownedQty > 0)
                {
                    var qLbl = new Label($"×{ownedQty}") { pickingMode = PickingMode.Ignore };
                    qLbl.AddToClassList("pd-gs-pedestal-qty");
                    ApplyHubFont(qLbl, bodyFont);
                    pedBtn.Add(qLbl);
                }

                layer.Add(pedBtn);
            }

            // 5. COMPARATIVO T1 → T6 + BOTÃO DOURADO REAL (btn_gold_cta.png) NO PATAMAR INFERIOR DO ALTAR
            var t1Def = ItemCatalog.Get(GemSocketCatalog.BuildGemId(_selectedCodexGemFamily, 1));
            var t6Def = ItemCatalog.Get(GemSocketCatalog.BuildGemId(_selectedCodexGemFamily, GemSocketCatalog.TierCount));
            string cmpTxt = $"T1: {(t1Def != null ? GemSocketManager.BuildGemShortBonusText(t1Def) : "")}   →   T6: {(t6Def != null ? GemSocketManager.BuildGemShortBonusText(t6Def) : "")}";
            var cmpBar = new Label(cmpTxt) { pickingMode = PickingMode.Ignore };
            cmpBar.AddToClassList("pd-gs-compare-pin");
            if (bannerTex != null) cmpBar.style.backgroundImage = new StyleBackground(bannerTex);
            ApplyHubFont(cmpBar, bodyFont);
            layer.Add(cmpBar);

            var ctaRow = new VisualElement();
            ctaRow.AddToClassList("pd-gs-cta-pin");

            bool canFuseSelected = hasActiveVaultGem
                && activeVaultEntry.Tier < GemSocketCatalog.TierCount
                && activeVaultEntry.Quantity >= 2;
            int ctaTier = hasActiveVaultGem ? Mathf.Clamp(activeVaultEntry.Tier, 1, GemSocketCatalog.TierCount - 1) : 1;
            int sobCost = GemSocketManager.GetFusionSovereignCost(ctaTier);
            int dustCost = GemSocketManager.GetFusionDustCost(ctaTier);
            int chancePct = GemSocketManager.GetFusionSuccessChancePercent(ctaTier);
            bool hasCurrency = _sanctuaryUseCrystalDust
                ? (_session != null && _session.CrystalDust >= dustCost)
                : (inv != null && inv.Gold >= sobCost);
            bool ctaReady = canFuseSelected && hasCurrency && _sanctuaryFusionState == SanctuaryFusionState.Idle;

            float ctaHoverAnim = 0f;
            bool ctaHovered = false;
            string capFuseGemId = hasActiveVaultGem ? activeVaultEntry.GemId : "";

            var ctaBtn = new Button(() =>
            {
                if (!hasActiveVaultGem)
                {
                    _feedback?.ShowToast("Selecione uma gema com 2+ unidades no Cofre à direita para fundir (2 → 1).", CombatFeedbackStyle.NormalDamage, 2.2f);
                    return;
                }
                if (activeVaultEntry.Tier >= GemSocketCatalog.TierCount)
                {
                    _feedback?.ShowToast("Esta gema já atingiu o Tier máximo (T6 Cósmica de Anu)!", CombatFeedbackStyle.NormalDamage, 2.2f);
                    return;
                }
                if (activeVaultEntry.Quantity < 2)
                {
                    _feedback?.ShowToast($"Você precisa de 2× {activeVaultEntry.Def?.Name ?? activeVaultEntry.GemId} no Cofre para tentar a fusão.", CombatFeedbackStyle.NormalDamage, 2.2f);
                    return;
                }
                bool canPayNow = _sanctuaryUseCrystalDust
                    ? (_session != null && _session.CrystalDust >= dustCost)
                    : (inv != null && inv.Gold >= sobCost);
                if (!canPayNow)
                {
                    string needed = _sanctuaryUseCrystalDust
                        ? $"{dustCost:N0} Pó de Estrela"
                        : $"{sobCost:N0} SOB";
                    _feedback?.ShowToast($"Recursos insuficientes! Você precisa de {needed} para tentar a fusão.", CombatFeedbackStyle.NormalDamage, 2.2f);
                    return;
                }
                BeginSanctuaryFusionChoreography(capFuseGemId, activeVaultEntry.Tier, _sanctuaryUseCrystalDust);
            })
            { name = "btn_gem_fuse_cta" };
            ctaBtn.AddToClassList("pd-gs-cta-btn");
            var ctaTex = GemSanctuaryArt.LoadSprite(GemSanctuaryArt.TexBtnGoldCta);
            if (ctaTex != null) ctaBtn.style.backgroundImage = new StyleBackground(ctaTex);
            if (!ctaReady) ctaBtn.style.opacity = 0.88f;

            ctaBtn.RegisterCallback<PointerEnterEvent>(_ => { ctaHovered = true; ctaHoverAnim = 0.02f; });
            ctaBtn.RegisterCallback<PointerLeaveEvent>(_ => { ctaHovered = false; });
            ctaBtn.generateVisualContent += ctx =>
            {
                if (ctaHovered && ctaHoverAnim < 1f) ctaHoverAnim = Mathf.Min(1f, ctaHoverAnim + 0.075f);
                else if (!ctaHovered && ctaHoverAnim > 0f) ctaHoverAnim = Mathf.Max(0f, ctaHoverAnim - 0.10f);
                float sweep = ctaHoverAnim > 0.01f ? ctaHoverAnim : (ctaReady ? Mathf.Repeat(_gwArtTime * 0.24f, 2.4f) : 0f);
                GemSanctuaryArt.PaintSpecularGlintOverlay(ctx, GemModalFrameArt.LocalRect(ctaBtn), sweep, GemSanctuaryArt.GoldBright, false, 0.52f);
            };
            animatedRepaint.Add(ctaBtn);

            var ctaMain = new Label("LAPIDAR & FUNDIR GEMA") { pickingMode = PickingMode.Ignore };
            ctaMain.AddToClassList("pd-gs-cta-main");
            ApplyHubFont(ctaMain, titleFont);
            ctaBtn.Add(ctaMain);

            string ctaSubTxt = canFuseSelected
                ? (_sanctuaryUseCrystalDust
                    ? $"2× T{ctaTier} → T{ctaTier + 1} · {dustCost:N0} Pó · {chancePct}%"
                    : $"2× T{ctaTier} → T{ctaTier + 1} · {sobCost:N0} SOB · {chancePct}%")
                : "Selecione 2 gemas iguais no Cofre (2 → 1)";
            var ctaSub = new Label(ctaSubTxt) { pickingMode = PickingMode.Ignore };
            ctaSub.AddToClassList("pd-gs-cta-sub");
            ApplyHubFont(ctaSub, bodyFont);
            ctaBtn.Add(ctaSub);
            ctaRow.Add(ctaBtn);

            var modeBtn = new Button(() =>
            {
                _sanctuaryUseCrystalDust = !_sanctuaryUseCrystalDust;
                RebuildView();
            })
            {
                name = "btn_gem_fuse_currency_toggle",
                text = _sanctuaryUseCrystalDust ? "✦ PÓ" : "● SOB"
            };
            modeBtn.AddToClassList("pd-gs-currency-toggle");
            if (_sanctuaryUseCrystalDust) modeBtn.AddToClassList("pd-gs-currency-toggle--dust");
            var pillDarkTex = GemSanctuaryArt.LoadSprite(GemSanctuaryArt.TexPillDark);
            if (pillDarkTex != null) modeBtn.style.backgroundImage = new StyleBackground(pillDarkTex);
            ApplyHubFont(modeBtn, bodyFont);
            ctaRow.Add(modeBtn);

            layer.Add(ctaRow);
            return layer;
        }

        // =========================================================================
        // COREOGRAFIA DE FUSÃO (~1.4s) + DISPARO DOS MODAIS AAA DE SUCESSO / FALHA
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
            if (coreGemFloatEl == null) return;

            if (_sanctuaryFusionState == SanctuaryFusionState.Idle)
            {
                float hoverY = Mathf.Sin(_gwArtTime * 2.1f) * 5.5f;
                coreGemFloatEl.style.translate = new StyleTranslate(new Translate(0f, hoverY));
                coreGemFloatEl.style.scale = new StyleScale(new Scale(Vector3.one));
                return;
            }

            _sanctuaryFusionTimer += dt;

            switch (_sanctuaryFusionState)
            {
                case SanctuaryFusionState.Charging:
                {
                    float u = Mathf.Clamp01(_sanctuaryFusionTimer / 0.65f);
                    float amp = 1.8f + u * 3.4f;
                    coreGemFloatEl.style.translate = new StyleTranslate(new Translate(
                        Mathf.Sin(_gwArtTime * 68f) * amp,
                        Mathf.Cos(_gwArtTime * 81f) * amp));
                    float sc = 1f + u * 0.09f;
                    coreGemFloatEl.style.scale = new StyleScale(new Scale(new Vector3(sc, sc, 1f)));
                    if (_sanctuaryFusionTimer >= 0.65f)
                    {
                        _sanctuaryFusionState = SanctuaryFusionState.Imploding;
                        _sanctuaryFusionTimer = 0f;
                    }
                    break;
                }
                case SanctuaryFusionState.Imploding:
                {
                    float u = Mathf.Clamp01(_sanctuaryFusionTimer / 0.20f);
                    float sc = Mathf.Lerp(1.09f, 0.68f, u);
                    coreGemFloatEl.style.translate = new StyleTranslate(new Translate(0f, 0f));
                    coreGemFloatEl.style.scale = new StyleScale(new Scale(new Vector3(sc, sc, 1f)));
                    if (_sanctuaryFusionTimer >= 0.20f)
                        ResolveSanctuaryPendingFusion(inv);
                    break;
                }
                case SanctuaryFusionState.SuccessPop:
                {
                    float u = Mathf.Clamp01(_sanctuaryFusionTimer / 0.55f);
                    float sc = u < 0.55f
                        ? Mathf.Lerp(0.72f, 1.18f, u / 0.55f)
                        : Mathf.Lerp(1.18f, 1.00f, (u - 0.55f) / 0.45f);
                    coreGemFloatEl.style.translate = new StyleTranslate(new Translate(0f, -5f * (1f - u)));
                    coreGemFloatEl.style.scale = new StyleScale(new Scale(new Vector3(sc, sc, 1f)));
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
                    float u = Mathf.Clamp01(_sanctuaryFusionTimer / 0.55f);
                    float sx = Mathf.Sin(u * Mathf.PI * 6f) * 10f * (1f - u);
                    coreGemFloatEl.style.translate = new StyleTranslate(new Translate(sx, 0f));
                    coreGemFloatEl.style.scale = new StyleScale(new Scale(Vector3.one));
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
        // CAMADA 50 — MODAIS CINEMATOGRÁFICOS AAA DE SUCESSO & FALHA DA FUSÃO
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

            // Bloom atmosférico feathered atrás do card (zero polígonos chapados)
            vfxLayer = new VisualElement { pickingMode = PickingMode.Ignore };
            vfxLayer.AddToClassList("pd-gs-abs-fill");
            var vfxLayerLocal = vfxLayer;
            vfxLayerLocal.generateVisualContent += ctx =>
                GemSanctuaryArt.PaintFusionResultModalBackdropGlow(
                    ctx, GemModalFrameArt.LocalRect(vfxLayerLocal), pal, data.IsSuccess, _sanctuaryResultElapsed, _gwArtTime);
            overlay.Add(vfxLayer);

            // Cartão principal com moldura 9-slice real + borda neon
            cardEl = new VisualElement { name = "gem_sanctuary_result_modal_card" };
            cardEl.AddToClassList("pd-gs-modal-card");
            cardEl.AddToClassList(data.IsSuccess ? "pd-gs-modal-card--success" : "pd-gs-modal-card--fail");
            var frameTex = GemSanctuaryArt.LoadSprite(GemSanctuaryArt.TexFramePanelVertical);
            if (frameTex != null)
                cardEl.style.backgroundImage = new StyleBackground(frameTex);

            if (data.IsSuccess)
            {
                var kicker = new Label("✦  RESSONÂNCIA PRISMÁTICA ALCANÇADA  ✦");
                kicker.AddToClassList("pd-gs-modal-kicker");
                kicker.style.color = new Color(0.42f, 0.98f, 0.68f, 1f);
                ApplyHubFont(kicker, bodyFont);
                cardEl.Add(kicker);
            }
            else
            {
                var kickerRow = new VisualElement { pickingMode = PickingMode.Ignore };
                kickerRow.style.flexDirection = FlexDirection.Row;
                kickerRow.style.alignItems = Align.Center;
                kickerRow.style.justifyContent = Justify.Center;
                kickerRow.style.marginBottom = 5f;
                var warnTex = Resources.Load<Texture2D>("Textures/UI/Icons/icon_ui_warning_overload");
                if (warnTex != null)
                {
                    var warnIcon = new VisualElement { pickingMode = PickingMode.Ignore };
                    warnIcon.style.width = 16f;
                    warnIcon.style.height = 16f;
                    warnIcon.style.marginRight = 6f;
                    warnIcon.style.flexShrink = 0f;
                    warnIcon.style.backgroundImage = new StyleBackground(warnTex);
                    warnIcon.style.unityBackgroundScaleMode = ScaleMode.ScaleToFit;
                    kickerRow.Add(warnIcon);
                }
                var kicker = new Label("INSTABILIDADE NO CRUCÍBULO DE ÉTER");
                kicker.AddToClassList("pd-gs-modal-kicker");
                kicker.style.color = new Color(1.00f, 0.42f, 0.34f, 1f);
                kicker.style.marginBottom = 0f;
                ApplyHubFont(kicker, bodyFont);
                kickerRow.Add(kicker);
                cardEl.Add(kickerRow);
            }

            var title = new Label(data.IsSuccess ? "FUSÃO PRISMÁTICA CONCLUÍDA!" : "FUSÃO FALHOU — CRISTAL FRATURADO");
            title.AddToClassList("pd-gs-modal-title");
            title.style.color = data.IsSuccess ? GemSanctuaryArt.GoldBright : new Color(1.00f, 0.56f, 0.44f, 1f);
            ApplyHubFont(title, titleFont);
            cardEl.Add(title);

            // Palco central da gema: bloom gaussiano suave + sprites reais de aura/flare + micro-partículas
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
                ? $"{data.ResultGemName.ToUpperInvariant()}  ·  TIER {data.NewTier}"
                : $"{data.PrevGemName.ToUpperInvariant()}  ·  TIER {data.PrevTier}");
            gemNameLbl.AddToClassList("pd-gs-modal-gem-name");
            ApplyHubFont(gemNameLbl, titleFont);
            cardEl.Add(gemNameLbl);

            // Comparativo de atributos (Sucesso) ou resumo de instabilidade (Falha)
            var detailBox = new VisualElement();
            detailBox.AddToClassList("pd-gs-modal-detail-box");
            if (!data.IsSuccess) detailBox.AddToClassList("pd-gs-modal-detail-box--fail");

            if (data.IsSuccess)
            {
                var tierFlow = new Label($"EVOLUÇÃO:  T{data.PrevTier}  →  T{data.NewTier}  ({data.AppliedChancePct}% de chance)");
                tierFlow.AddToClassList("pd-gs-modal-detail-head");
                ApplyHubFont(tierFlow, bodyFont);
                detailBox.Add(tierFlow);

                var prevLine = new Label($"Antes (T{data.PrevTier}):  {data.PrevStats}");
                prevLine.AddToClassList("pd-gs-modal-stat-prev");
                ApplyHubFont(prevLine, bodyFont);
                detailBox.Add(prevLine);

                var newLine = new Label($"✦ Novo (T{data.NewTier}):  {data.ResultStats}");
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
                    ? $"A ressonância rompeu no pico da fusão ({costStr}). Tente novamente com novas gemas do Cofre."
                    : $"{data.DetailMessage}\n({costStr})");
                failBody.AddToClassList("pd-gs-modal-stat-prev");
                ApplyHubFont(failBody, bodyFont);
                detailBox.Add(failBody);
            }
            cardEl.Add(detailBox);

            // Botão dourado real (btn_gold_cta.png) para fechar/coletar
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
            var ctaTex = GemSanctuaryArt.LoadSprite(GemSanctuaryArt.TexBtnGoldCta);
            if (ctaTex != null) closeBtn.style.backgroundImage = new StyleBackground(ctaTex);
            ApplyHubFont(closeBtn, titleFont);
            cardEl.Add(closeBtn);

            overlay.Add(cardEl);
            return overlay;
        }

        // =========================================================================
        // COLUNA ESQUERDA — EQUIPAMENTO & ENCAIXES (MOLDURAS 9-SLICE + HEX REAIS)
        // =========================================================================
        private VisualElement BuildGemSanctuaryLeftColumn(
            IReadOnlyList<CombatUnitState> squad,
            CombatUnitState unit,
            InventorySystem inv,
            GemSanctuaryArt.GemSanctuaryPalette pal,
            Font titleFont,
            Font bodyFont,
            List<(VisualElement Node, bool IsActive, bool IsFilled)> socketNodes)
        {
            var panel = new VisualElement { name = "gem_sanctuary_equip_panel" };
            panel.AddToClassList("pd-gs-panel");
            panel.AddToClassList("pd-gs-col-left");
            var panelTex = GemSanctuaryArt.LoadSprite(GemSanctuaryArt.TexFramePanelVertical);
            if (panelTex != null)
                panel.style.backgroundImage = new StyleBackground(panelTex);

            var bonusTotals = unit != null ? GemSocketRules.AggregateActiveGemBonuses(unit) : new GemBonusTotals();

            var head = new VisualElement();
            head.AddToClassList("pd-gs-panel-head");
            var headTitles = new VisualElement();
            headTitles.AddToClassList("pd-gs-panel-head-stack");
            var hTitle = new Label("EQUIPAMENTO");
            hTitle.AddToClassList("pd-gs-panel-title");
            ApplyHubFont(hTitle, titleFont);
            headTitles.Add(hTitle);
            var hSub = new Label("ENCAIXES");
            hSub.AddToClassList("pd-gs-panel-kicker");
            ApplyHubFont(hSub, bodyFont);
            headTitles.Add(hSub);
            head.Add(headTitles);

            var activeChip = new Label($"{bonusTotals.Count} GEMA{(bonusTotals.Count == 1 ? "" : "S")} ATIVA{(bonusTotals.Count == 1 ? "" : "S")}");
            activeChip.AddToClassList("pd-gs-count-chip");
            var pillDarkTex = GemSanctuaryArt.LoadSprite(GemSanctuaryArt.TexPillDark);
            if (pillDarkTex != null) activeChip.style.backgroundImage = new StyleBackground(pillDarkTex);
            ApplyHubFont(activeChip, bodyFont);
            head.Add(activeChip);
            panel.Add(head);

            // Seletor de Herói com btn_dropdown.png real
            if (unit != null)
            {
                var heroBtn = new Button(() =>
                {
                    if (squad != null && squad.Count > 1)
                    {
                        _selectedGemUnitIndex = (_selectedGemUnitIndex + 1) % squad.Count;
                        RebuildView();
                    }
                })
                { name = "gem_sanctuary_hero_selector" };
                heroBtn.AddToClassList("pd-gs-hero-selector");
                var dropTex = GemSanctuaryArt.LoadSprite(GemSanctuaryArt.TexBtnDropdown);
                if (dropTex != null) heroBtn.style.backgroundImage = new StyleBackground(dropTex);

                var portTex = ResolveGemWorkshopHeroPortrait(unit);
                if (portTex != null)
                {
                    var pImg = new Image { image = portTex, scaleMode = ScaleMode.ScaleAndCrop, pickingMode = PickingMode.Ignore };
                    pImg.AddToClassList("pd-gs-hero-portrait");
                    heroBtn.Add(pImg);
                }

                var heroLbl = new Label($"{unit.Name} · Nv.{unit.Level}") { pickingMode = PickingMode.Ignore };
                heroLbl.AddToClassList("pd-gs-hero-name");
                ApplyHubFont(heroLbl, bodyFont);
                heroBtn.Add(heroLbl);
                panel.Add(heroBtn);
            }

            var bonusBox = new VisualElement();
            bonusBox.AddToClassList("pd-gs-bonus-box");
            var bHead = new Label($"+ BÔNUS ATIVO DE GEMAS — {(unit != null ? unit.Name.ToUpperInvariant() : "HERÓI")}");
            bHead.AddToClassList("pd-gs-bonus-head");
            ApplyHubFont(bHead, bodyFont);
            bonusBox.Add(bHead);

            string bonusTxt = bonusTotals.Count > 0
                ? BuildGemWorkshopBonusSummaryText(bonusTotals)
                : "Nenhuma gema engastada neste herói ainda. Selecione uma gema no Cofre ou explore o Códice ao centro.";
            var bBody = new Label(bonusTxt);
            bBody.AddToClassList("pd-gs-bonus-body");
            ApplyHubFont(bBody, bodyFont);
            bonusBox.Add(bBody);
            panel.Add(bonusBox);

            var scroll = new ScrollView(ScrollViewMode.Vertical);
            scroll.AddToClassList("pd-gs-scroll");
            scroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;

            var cardFrameTex = GemSanctuaryArt.LoadSprite(GemSanctuaryArt.TexFrameEquipCard);
            var hexGoldTex = GemSanctuaryArt.LoadSprite(GemSanctuaryArt.TexHexSocketGold);
            var hexIronTex = GemSanctuaryArt.LoadSprite(GemSanctuaryArt.TexHexSocketIron);
            var socketRingTex = GemSanctuaryArt.LoadSprite(GemSanctuaryArt.TexSocketRing);
            bool hasSelectedBagGem = !string.IsNullOrEmpty(_selectedGemId) && inv != null && inv.GetCount(_selectedGemId) > 0;
            GameLanguage lang = LocalizationCatalog.ActiveLanguage;
            int cardsBuilt = 0;

            if (unit != null)
            {
                for (int s = 0; s < GemSocketRules.SocketableSlots.Length; s++)
                {
                    var slot = GemSocketRules.SocketableSlots[s];
                    string eqId = EquipmentManager.GetEquippedItemId(unit, slot);
                    if (string.IsNullOrEmpty(eqId)) continue;

                    var eqDef = ItemCatalog.Get(eqId)
                                ?? (!string.IsNullOrEmpty(eqId) ? ItemCatalog.Get(eqId.Trim().ToLowerInvariant()) : null);
                    bool isHistorical = HistoricalItemRules.IsHistorical(eqDef);
                    var socketViews = GemSocketRules.GetSocketViews(unit, slot);
                    int unlocked = GemSocketManager.GetUnlockedSlotCount(unit, slot);
                    int filled = 0;
                    for (int i = 0; i < socketViews.Count; i++)
                        if (socketViews[i].Unlocked && !socketViews[i].IsEmpty) filled++;

                    bool isSelectedCard = slot == _selectedGemSlot;
                    var capSlot = slot;

                    var card = new VisualElement { name = $"gem_sanctuary_eq_card_{slot}" };
                    card.AddToClassList("pd-gs-eq-card");
                    if (isSelectedCard) card.AddToClassList("pd-gs-eq-card--active");
                    if (cardFrameTex != null)
                        card.style.backgroundImage = new StyleBackground(cardFrameTex);
                    if (isHistorical)
                    {
                        Color histCardBorder = new Color(
                            HistoricalItemRules.ColorR,
                            HistoricalItemRules.ColorG,
                            HistoricalItemRules.ColorB,
                            isSelectedCard ? 0.90f : 0.45f);
                        SetForgeBorder(card, isSelectedCard ? 1.4f : 1.0f, histCardBorder, 5f);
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
                        SetForgeBorder(iconWrap, isSelectedCard ? 1.5f : 1.2f, histIconBorder, 4f);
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
                    string localizedEqName = eqDef != null
                        ? (isHistorical
                            ? HistoricalInventoryLocalization.GetItemName(eqDef, lang)
                            : LocalizationCatalog.TranslateText(eqDef.Name ?? eqId, lang))
                        : eqId;
                    if (string.IsNullOrEmpty(localizedEqName))
                        localizedEqName = eqDef?.Name ?? eqId;
                    var eqName = new Label(localizedEqName.ToUpperInvariant());
                    if (lang != GameLanguage.BR)
                        eqName.userData = PreLocalizedText.Marker;
                    eqName.AddToClassList("pd-gs-eq-name");
                    if (isHistorical)
                        eqName.style.color = new StyleColor(new Color(HistoricalItemRules.ColorR, HistoricalItemRules.ColorG, HistoricalItemRules.ColorB));
                    ApplyHubFont(eqName, titleFont);
                    meta.Add(eqName);

                    string slotLbl = GetSanctuarySlotLabel(slot, lang);
                    string tierTag = isHistorical
                        ? $" · {HistoricalItemRules.TierLabel(lang)}"
                        : (eqDef != null && (int)eqDef.RarityTier > 0 ? $" · T{(int)eqDef.RarityTier}" : "");
                    var eqSub = new Label($"{slotLbl}{tierTag}\n{filled}/{unlocked} {GetSanctuarySocketsWord(lang)}");
                    if (lang != GameLanguage.BR)
                        eqSub.userData = PreLocalizedText.Marker;
                    eqSub.AddToClassList("pd-gs-eq-sub");
                    ApplyHubFont(eqSub, bodyFont);
                    meta.Add(eqSub);
                    topRow.Add(meta);

                    bool capFilled = filled > 0;
                    var hexBtn = new Button(() =>
                    {
                        _selectedGemSlot = capSlot;
                        _selectedGemSocketIndex = FindFirstPreferredSocketIndex(unit, capSlot);
                        RebuildView();
                    })
                    { name = $"gem_sanctuary_hex_{slot}" };
                    hexBtn.AddToClassList("pd-gs-hex-socket");
                    var hexTex = (isSelectedCard || capFilled) ? hexGoldTex : hexIronTex;
                    if (hexTex != null)
                        hexBtn.style.backgroundImage = new StyleBackground(hexTex);

                    if ((isSelectedCard || capFilled) && socketRingTex != null)
                    {
                        var flare = new VisualElement { pickingMode = PickingMode.Ignore };
                        flare.AddToClassList("pd-gs-hex-flare");
                        flare.style.backgroundImage = new StyleBackground(socketRingTex);
                        flare.style.unityBackgroundImageTintColor = GemSanctuaryArt.WithA(pal.Primary, isSelectedCard ? 0.78f : 0.45f);
                        hexBtn.Add(flare);
                    }

                    topRow.Add(hexBtn);
                    card.Add(topRow);
                    socketNodes.Add((hexBtn, isSelectedCard, capFilled));

                    var sockRow = new VisualElement();
                    sockRow.AddToClassList("pd-gs-eq-sockets");

                    if (socketViews.Count == 0)
                    {
                        var lck = new Label("Sem sockets despertos nesta peça.");
                        lck.AddToClassList("pd-gs-sock-pill--locked");
                        ApplyHubFont(lck, bodyFont);
                        sockRow.Add(lck);
                    }
                    else
                    {
                        for (int i = 0; i < socketViews.Count; i++)
                        {
                            var sv = socketViews[i];
                            if (!sv.Unlocked)
                            {
                                string lt = sv.UnlockLevel > 0 ? $"Socket {sv.DisplayNumber} · Nv.{sv.UnlockLevel}" : $"Socket {sv.DisplayNumber} · Bloqueado";
                                var lck = new Label(lt);
                                lck.AddToClassList("pd-gs-sock-pill--locked");
                                ApplyHubFont(lck, bodyFont);
                                sockRow.Add(lck);
                                continue;
                            }

                            int capSock = sv.Index;
                            string sockGemId = sv.GemItemId;
                            bool hasGem = !string.IsNullOrEmpty(sockGemId);

                            var sBtn = new Button(() =>
                            {
                                _selectedGemSlot = capSlot;
                                _selectedGemSocketIndex = capSock;
                                if (hasGem)
                                {
                                    if (!PassGemWorkbenchGate(GemWorkbenchOperation.Unsocket)) { RebuildView(); return; }
                                    bool ok = GemSocketManager.UnsocketGem(unit, capSlot, capSock, inv, out string msg);
                                    if (ok)
                                    {
                                        GameAudioManager.PlaySfxResourceGlobal("Audio/SFX/mystic_general/gen_ui_gem_unsocket", 0.85f);
                                        GemWorkbenchAccess.RecordMutation(GemVenue);
                                        _session?.NotifyStateChanged();
                                        _session?.TryAutoPersistActiveCampaignSlot();
                                        _selectedGemId = sockGemId;
                                        _gemAltarShowCodex = false;
                                        OnForgeActionPerformed?.Invoke(false);
                                    }
                                    _feedback?.ShowToast(msg, ok ? CombatFeedbackStyle.AchievementToast : CombatFeedbackStyle.NormalDamage, 2.0f);
                                }
                                else if (hasSelectedBagGem)
                                {
                                    if (!PassGemWorkbenchGate(GemWorkbenchOperation.Socket)) { RebuildView(); return; }
                                    bool ok = GemSocketManager.SocketGem(unit, capSlot, capSock, _selectedGemId, inv, out string msg);
                                    if (ok)
                                    {
                                        GameAudioManager.PlaySfxResourceGlobal(
                                            DestinyCrystalGems.IsDestinySocketIndex(capSock)
                                                ? "Audio/SFX/mystic_general/gen_ui_gem_destiny_socket"
                                                : "Audio/SFX/mystic_general/gen_ui_gem_socket",
                                            0.90f);
                                        GemWorkbenchAccess.RecordMutation(GemVenue);
                                        _session?.NotifyStateChanged();
                                        _session?.TryAutoPersistActiveCampaignSlot();
                                    }
                                    _feedback?.ShowToast(msg, ok ? CombatFeedbackStyle.AchievementToast : CombatFeedbackStyle.NormalDamage, 2.2f);
                                    if (ok) OnForgeActionPerformed?.Invoke(true);
                                }
                                else
                                {
                                    _feedback?.ShowToast("Selecione uma gema no Cofre à direita para engastar neste socket.", CombatFeedbackStyle.NormalDamage, 1.9f);
                                }
                                RebuildView();
                            })
                            { name = $"gem_socket_btn_{slot}_{sv.Index}" };

                            sBtn.AddToClassList("pd-gs-sock-pill");
                            if (hasGem) sBtn.AddToClassList("pd-gs-sock-pill--filled");
                            else if (hasSelectedBagGem) sBtn.AddToClassList("pd-gs-sock-pill--ready");
                            sBtn.style.flexDirection = FlexDirection.Row;
                            sBtn.style.alignItems = Align.Center;

                            var sockTex = Resources.Load<Texture2D>(
                                hasGem || hasSelectedBagGem
                                    ? "Textures/UI/GemSanctuary/hex_socket_gold"
                                    : "Textures/UI/GemSanctuary/hex_socket_iron");
                            if (sockTex != null)
                            {
                                var sockIcon = new VisualElement { pickingMode = PickingMode.Ignore };
                                sockIcon.style.width = 14f;
                                sockIcon.style.height = 14f;
                                sockIcon.style.marginRight = 5f;
                                sockIcon.style.flexShrink = 0f;
                                sockIcon.style.backgroundImage = new StyleBackground(sockTex);
                                sockIcon.style.unityBackgroundScaleMode = ScaleMode.ScaleToFit;
                                sBtn.Add(sockIcon);
                            }

                            string pTxt = hasGem
                                ? $"{ItemCatalog.Get(sockGemId)?.Name ?? sockGemId}  (remover)"
                                : (hasSelectedBagGem ? $"Socket {sv.DisplayNumber} · + ENGASTAR" : $"Socket {sv.DisplayNumber} · Livre");
                            var pLbl = new Label(pTxt) { pickingMode = PickingMode.Ignore };
                            pLbl.AddToClassList("pd-gs-sock-pill-txt");
                            ApplyHubFont(pLbl, bodyFont);
                            sBtn.Add(pLbl);
                            sockRow.Add(sBtn);
                        }
                    }

                    card.Add(sockRow);
                    scroll.Add(card);
                    cardsBuilt++;
                }
            }

            if (cardsBuilt == 0)
            {
                var emptyEq = new Label("Nenhum equipamento com encaixe de gema equipado neste herói.");
                emptyEq.AddToClassList("pd-gs-bonus-body");
                ApplyHubFont(emptyEq, bodyFont);
                scroll.Add(emptyEq);
            }

            panel.Add(scroll);
            return panel;
        }

        // =========================================================================
        // COLUNA DIREITA — MOCHILA CRISTAL (COFRE REAL) + REATOR (MANÔMETRO REAL 3 PEÇAS)
        // =========================================================================
        private VisualElement BuildGemSanctuaryRightColumn(
            InventorySystem inv,
            List<GemVaultEntry> ownedGems,
            GemSanctuaryArt.GemSanctuaryPalette pal,
            Font titleFont,
            Font bodyFont,
            out VisualElement gaugeNeedleEl,
            out Label gaugePctLbl)
        {
            var col = new VisualElement { name = "gem_sanctuary_right_col" };
            col.AddToClassList("pd-gs-col-right");

            var panelTex = GemSanctuaryArt.LoadSprite(GemSanctuaryArt.TexFramePanelVertical);
            var pillDarkTex = GemSanctuaryArt.LoadSprite(GemSanctuaryArt.TexPillDark);

            var vaultPanel = new VisualElement { name = "gem_sanctuary_vault_panel" };
            vaultPanel.AddToClassList("pd-gs-panel");
            vaultPanel.AddToClassList("pd-gs-vault-panel");
            if (panelTex != null) vaultPanel.style.backgroundImage = new StyleBackground(panelTex);

            int totalGems = 0;
            for (int i = 0; i < ownedGems.Count; i++) totalGems += ownedGems[i].Quantity;

            var vHead = new VisualElement();
            vHead.AddToClassList("pd-gs-panel-head");
            var vTitles = new VisualElement();
            vTitles.AddToClassList("pd-gs-panel-head-stack");
            var vTitle = new Label("MOCHILA CRISTAL");
            vTitle.AddToClassList("pd-gs-panel-title");
            ApplyHubFont(vTitle, titleFont);
            vTitles.Add(vTitle);
            var vSub = new Label("COFRE DE GEMAS");
            vSub.AddToClassList("pd-gs-panel-kicker");
            ApplyHubFont(vSub, bodyFont);
            vTitles.Add(vSub);
            vHead.Add(vTitles);

            var vChip = new Label($"{totalGems} GEMA{(totalGems == 1 ? "" : "S")}");
            vChip.AddToClassList("pd-gs-count-chip");
            if (pillDarkTex != null) vChip.style.backgroundImage = new StyleBackground(pillDarkTex);
            ApplyHubFont(vChip, bodyFont);
            vHead.Add(vChip);
            vaultPanel.Add(vHead);

            if (ownedGems.Count == 0)
            {
                var emptyVault = new VisualElement { name = "gem_sanctuary_empty_vault" };
                emptyVault.AddToClassList("pd-gs-empty-vault");
                var vaultTex = GemSanctuaryArt.LoadSprite(GemSanctuaryArt.TexFrameVault4Slots);
                if (vaultTex != null)
                    emptyVault.style.backgroundImage = new StyleBackground(vaultTex);

                var eTitle = new Label("COFRE SEM GEMAS SOLTAS");
                eTitle.AddToClassList("pd-gs-empty-vault-title");
                ApplyHubFont(eTitle, titleFont);
                emptyVault.Add(eTitle);

                var eDesc = new Label("Derrote Chefes, abra Baús do Tesouro ou remova uma gema engastada para lapidar e fundir aqui.");
                eDesc.AddToClassList("pd-gs-empty-vault-desc");
                ApplyHubFont(eDesc, bodyFont);
                emptyVault.Add(eDesc);

                vaultPanel.Add(emptyVault);
            }
            else
            {
                var vScroll = new ScrollView(ScrollViewMode.Vertical);
                vScroll.AddToClassList("pd-gs-scroll");
                vScroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;

                for (int i = 0; i < ownedGems.Count; i++)
                {
                    var entry = ownedGems[i];
                    bool isSel = string.Equals(entry.GemId, _selectedGemId, StringComparison.OrdinalIgnoreCase);
                    Color famCol = GetGemFamilyAccentColor(entry.Family);
                    bool canFuse = entry.Quantity >= 2 && entry.Tier < GemSocketCatalog.TierCount;
                    string capId = entry.GemId;
                    var capFam = entry.Family;
                    int capT = entry.Tier;

                    var rowBtn = new Button(() =>
                    {
                        _selectedGemId = capId;
                        _selectedCodexGemFamily = capFam;
                        _sanctuaryPreviewTier = capT;
                        _gemAltarShowCodex = false;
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
                    var nLbl = new Label($"{entry.Def?.Name ?? entry.GemId}  (T{entry.Tier})") { pickingMode = PickingMode.Ignore };
                    nLbl.AddToClassList("pd-gs-vault-name");
                    ApplyHubFont(nLbl, bodyFont);
                    info.Add(nLbl);

                    string bStr = entry.Def != null ? GemSocketManager.BuildGemShortBonusText(entry.Def) : "";
                    if (canFuse) bStr += $" · ✦ FUSÃO ({GemSocketManager.GetFusionSuccessChancePercent(entry.Tier)}%)";
                    var bLbl = new Label(bStr) { pickingMode = PickingMode.Ignore };
                    bLbl.AddToClassList("pd-gs-vault-bonus");
                    ApplyHubFont(bLbl, bodyFont);
                    info.Add(bLbl);
                    rowBtn.Add(info);

                    var qLbl = new Label($"×{entry.Quantity}") { pickingMode = PickingMode.Ignore };
                    qLbl.AddToClassList("pd-gs-vault-qty");
                    ApplyHubFont(qLbl, titleFont);
                    rowBtn.Add(qLbl);

                    vScroll.Add(rowBtn);
                }

                vaultPanel.Add(vScroll);
            }
            col.Add(vaultPanel);

            var reactorPanel = new VisualElement { name = "gem_sanctuary_reactor_panel" };
            reactorPanel.AddToClassList("pd-gs-panel");
            reactorPanel.AddToClassList("pd-gs-reactor-panel");
            if (panelTex != null) reactorPanel.style.backgroundImage = new StyleBackground(panelTex);

            var rHead = new VisualElement();
            rHead.AddToClassList("pd-gs-panel-head");
            var rTitles = new VisualElement();
            rTitles.AddToClassList("pd-gs-panel-head-stack");
            var rTitle = new Label("REATOR DE FUSÃO");
            rTitle.AddToClassList("pd-gs-panel-title");
            ApplyHubFont(rTitle, titleFont);
            rTitles.Add(rTitle);
            var rSub = new Label("TABELA OFICIAL DE FUSÃO");
            rSub.AddToClassList("pd-gs-panel-kicker");
            ApplyHubFont(rSub, bodyFont);
            rTitles.Add(rSub);
            rHead.Add(rTitles);

            var reactorEmblemTex = GemSanctuaryArt.LoadSprite(GemSanctuaryArt.TexIconReactorEmblem);
            if (reactorEmblemTex != null)
            {
                var rIcon = new Image { image = reactorEmblemTex, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                rIcon.AddToClassList("pd-gs-reactor-emblem");
                rHead.Add(rIcon);
            }
            reactorPanel.Add(rHead);

            var reactorBody = new VisualElement();
            reactorBody.AddToClassList("pd-gs-reactor-body");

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

            gaugePctLbl = new Label($"{Mathf.RoundToInt(_manometerDisplayPct)}%") { pickingMode = PickingMode.Ignore };
            gaugePctLbl.AddToClassList("pd-gs-manometer-readout");
            ApplyHubFont(gaugePctLbl, titleFont);
            manoBox.Add(gaugePctLbl);
            reactorBody.Add(manoBox);

            var tableCol = new VisualElement();
            tableCol.AddToClassList("pd-gs-fusion-table");

            Color[] barColors =
            {
                new Color(0.26f, 0.94f, 0.54f, 1f),
                new Color(0.64f, 0.92f, 0.34f, 1f),
                new Color(0.98f, 0.76f, 0.24f, 1f),
                new Color(0.98f, 0.48f, 0.22f, 1f),
                new Color(0.98f, 0.28f, 0.26f, 1f)
            };

            for (int t = 1; t < GemSocketCatalog.TierCount; t++)
            {
                int pct = GemSocketManager.GetFusionSuccessChancePercent(t);
                int sob = GemSocketManager.GetFusionSovereignCost(t);
                int dust = GemSocketManager.GetFusionDustCost(t);
                Color bCol = barColors[Mathf.Clamp(t - 1, 0, barColors.Length - 1)];

                var row = new VisualElement();
                row.AddToClassList("pd-gs-ft-row");

                int capPct = pct;
                row.RegisterCallback<PointerEnterEvent>(_ =>
                {
                    _manometerTargetPct = capPct;
                    _manometerIsRisky = capPct <= 20;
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

            reactorBody.Add(tableCol);
            reactorPanel.Add(reactorBody);
            col.Add(reactorPanel);

            return col;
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

        private static string GetSanctuarySocketsWord(GameLanguage lang) =>
            PickSlotLang(lang, "ENCAIXES", "SOCKETS", "EMPLACEMENTS", "FASSUNGEN", "镶孔", "المقابس");
    }
}
