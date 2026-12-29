using System;
using System.Collections.Generic;
using System.Text;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Items;
using UnityEngine;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Painel redesenhado de Bônus de Conjuntos de Armadura (obsidiana #000000, zero duplicação quando expandido,
    /// grade responsiva 1/2/3+ colunas e micro-ícones PNG transparentes reais sem glifos Unicode quebrados).
    /// </summary>
    public static class ArmorSetBonusesPanelView
    {
        public const string SetPanelArtRoot = "Textures/UI/Equipment/SetPanel/";
        public const string StyleSheetResourcePath = "UI/ArmorSetBonusesPanel";

        public const string IconCrestGold = "icon_set_crest_gold";
        public const string IconCrownComplete = "icon_set_crown_complete";
        public const string IconCrestSlate = "icon_set_crest_slate";
        public const string IconCheckEmerald = "icon_set_check_emerald";
        public const string IconDotHollow = "icon_set_dot_hollow";
        public const string IconChevronRight = "icon_set_chevron_right";
        public const string IconArrowUp = "icon_set_arrow_up";
        public const string IconArrowDown = "icon_set_arrow_down";

        private static readonly Dictionary<string, Texture2D> IconCache =
            new Dictionary<string, Texture2D>(StringComparer.Ordinal);

        private static StyleSheet s_cachedStyleSheet;

        public static string ResolveCardLayoutClass(int setCount)
        {
            if (setCount >= 3) return "asb-card--multi";
            if (setCount == 2) return "asb-card--pair";
            return "asb-card--single";
        }

        public static string ResolveHeaderDisplayTitle(
            EquipmentSetProgressInfo setInfo,
            ArmorSetCandidatePreview candidatePreview,
            bool expanded,
            int activeBonusSetsCount)
        {
            if (expanded && candidatePreview == null && setInfo?.AllSets != null && setInfo.AllSets.Count > 1)
                return $"Conjuntos Equipados ({setInfo.AllSets.Count})";

            string rawName = candidatePreview != null ? candidatePreview.SetName : setInfo?.SetName;
            string cleaned = SanitizeUiText(rawName);
            return string.IsNullOrEmpty(cleaned) ? "Conjunto" : cleaned;
        }

        public static bool ShouldShowSummaryRow(bool expanded, ArmorSetCandidatePreview candidatePreview)
        {
            return !expanded || candidatePreview != null;
        }

        public static void Rebuild(
            VisualElement host,
            CombatUnitState unit,
            EquipmentSetProgressInfo setInfo,
            ItemDefinition hoveredCandidate,
            bool expanded,
            Action onToggleExpanded)
        {
            if (host == null) return;
            host.Clear();
            if (setInfo == null) return;

            AttachStyleSheetOnce(host);

            var candidatePreview = hoveredCandidate != null
                ? ArmorSetEvaluator.BuildCandidatePreview(unit, hoveredCandidate)
                : null;

            bool isMultiExpanded = expanded && candidatePreview == null && setInfo.AllSets != null && setInfo.AllSets.Count > 1;
            int activeBonusSetsCount = CountActiveBonusSets(setInfo);
            bool anyTwoActive = setInfo.TwoPieceActive || activeBonusSetsCount > 0;
            bool anyThreeActive = setInfo.ThreePieceActive || HasAnySetMeeting(setInfo, s => s.ThreePieceActive);
            bool anyFiveActive = setInfo.FivePieceActive || HasAnySetMeeting(setInfo, s => s.FivePieceActive);
            bool headerHasActive = candidatePreview != null ? candidatePreview.CurrentPieces >= 2 : anyTwoActive;
            bool previewImproves = candidatePreview != null && candidatePreview.ProjectedPieces > candidatePreview.CurrentPieces;
            bool headerHasLoss = candidatePreview != null
                && (candidatePreview.TwoPieceState == ArmorSetThresholdPreviewState.WillDeactivate
                    || candidatePreview.ThreePieceState == ArmorSetThresholdPreviewState.WillDeactivate
                    || candidatePreview.FivePieceState == ArmorSetThresholdPreviewState.WillDeactivate
                    || (candidatePreview.LostOtherSetNotes != null && candidatePreview.LostOtherSetNotes.Count > 0));

            var root = new VisualElement { pickingMode = PickingMode.Ignore };
            root.AddToClassList("asb-root");
            host.Add(root);

            // --- Cabeçalho clicável compacto ---
            var headerBtn = new VisualElement { name = "equip_set_header_row" };
            headerBtn.AddToClassList("asb-header");
            if (headerHasActive || previewImproves)
                headerBtn.AddToClassList("asb-header--active");
            if (expanded)
                headerBtn.AddToClassList("asb-header--expanded");

            headerBtn.RegisterCallback<PointerDownEvent>(evt =>
            {
                if (evt.button != 0) return;
                onToggleExpanded?.Invoke();
                evt.StopPropagation();
            });

            var headerLeft = new VisualElement { pickingMode = PickingMode.Ignore };
            headerLeft.AddToClassList("asb-header-left");

            string headerCrestKey = ResolveCrestIconKey(
                isMultiExpanded ? anyTwoActive : (candidatePreview != null ? candidatePreview.ProjectedPieces >= 2 : setInfo.TwoPieceActive),
                isMultiExpanded ? anyFiveActive : (candidatePreview != null ? candidatePreview.ProjectedPieces >= 5 : setInfo.FivePieceActive));
            var headerCrest = CreateIcon(headerCrestKey, "asb-crest-icon");
            headerLeft.Add(headerCrest);

            string titleText = ResolveHeaderDisplayTitle(setInfo, candidatePreview, expanded, activeBonusSetsCount);
            var titleLbl = new Label(titleText) { name = "equip_set_title_label", pickingMode = PickingMode.Ignore };
            titleLbl.AddToClassList("asb-title-label");
            if (previewImproves)
                titleLbl.AddToClassList("asb-title-label--gain");
            else if (headerHasActive)
                titleLbl.AddToClassList("asb-title-label--active");
            else
                titleLbl.AddToClassList("asb-title-label--neutral");
            headerLeft.Add(titleLbl);

            string archetype = candidatePreview != null ? candidatePreview.ArchetypeLabelPt : setInfo.ArchetypeLabel;
            int curP = candidatePreview != null ? candidatePreview.CurrentPieces : setInfo.EquippedPieces;
            int projP = candidatePreview != null ? candidatePreview.ProjectedPieces : curP;
            int totP = candidatePreview != null
                ? Math.Max(1, candidatePreview.TotalPieces)
                : Math.Max(1, setInfo.TotalPieces);

            if (isMultiExpanded)
            {
                string activeLabel = activeBonusSetsCount == 1
                    ? "1 bônus ativo"
                    : (activeBonusSetsCount > 1 ? $"{activeBonusSetsCount} bônus ativos" : "Nenhum bônus ativo");
                var setsPill = new Label(activeLabel) { pickingMode = PickingMode.Ignore };
                setsPill.AddToClassList("asb-sets-count-pill");
                headerLeft.Add(setsPill);
            }
            else
            {
                if (!string.IsNullOrEmpty(archetype))
                {
                    var weightPill = new Label(archetype) { pickingMode = PickingMode.Ignore };
                    weightPill.AddToClassList("asb-weight-pill");
                    headerLeft.Add(weightPill);
                }

                string countText = (candidatePreview != null && projP != curP)
                    ? $"{curP}/{totP} → {projP}/{totP}"
                    : $"{curP}/{totP}";
                var countPill = new Label(countText) { pickingMode = PickingMode.Ignore };
                countPill.AddToClassList("asb-count-pill");
                if (previewImproves)
                    countPill.AddToClassList("asb-count-pill--gain");
                else if (candidatePreview != null ? candidatePreview.CurrentPieces >= 2 : setInfo.TwoPieceActive)
                    countPill.AddToClassList("asb-count-pill--active");
                else
                    countPill.AddToClassList("asb-count-pill--neutral");
                headerLeft.Add(countPill);
            }

            // 5 segmentos de progresso (sempre 5 filhos no visual tree para contrato de testes)
            var pipsRow = new VisualElement { name = "equip_set_slot_pips", pickingMode = PickingMode.Ignore };
            pipsRow.AddToClassList("asb-pips-row");
            if (isMultiExpanded)
                pipsRow.style.display = DisplayStyle.None;

            var slotsToShow = candidatePreview != null ? candidatePreview.Slots : setInfo.Slots;
            bool pipGoldMode = candidatePreview != null ? candidatePreview.CurrentPieces >= 2 : anyTwoActive;
            BuildHeaderPips(pipsRow, slotsToShow, pipGoldMode);
            headerLeft.Add(pipsRow);
            headerBtn.Add(headerLeft);

            // Direita: pílulas 2p / 3p / 5p + chevron PNG rotacionável
            var headerRight = new VisualElement { pickingMode = PickingMode.Ignore };
            headerRight.AddToClassList("asb-header-right");

            var milestonesRow = new VisualElement { name = "equip_set_milestone_pills", pickingMode = PickingMode.Ignore };
            milestonesRow.AddToClassList("asb-milestone-row");

            ArmorSetThresholdPreviewState p2State;
            ArmorSetThresholdPreviewState p3State;
            ArmorSetThresholdPreviewState p5State;
            if (candidatePreview != null)
            {
                p2State = candidatePreview.TwoPieceState;
                p3State = candidatePreview.ThreePieceState;
                p5State = candidatePreview.FivePieceState;
            }
            else if (isMultiExpanded)
            {
                p2State = anyTwoActive ? ArmorSetThresholdPreviewState.Active : ArmorSetThresholdPreviewState.Inactive;
                p3State = anyThreeActive ? ArmorSetThresholdPreviewState.Active : ArmorSetThresholdPreviewState.Inactive;
                p5State = anyFiveActive ? ArmorSetThresholdPreviewState.Active : ArmorSetThresholdPreviewState.Inactive;
            }
            else
            {
                p2State = setInfo.TwoPieceActive ? ArmorSetThresholdPreviewState.Active : ArmorSetThresholdPreviewState.Inactive;
                p3State = setInfo.ThreePieceActive ? ArmorSetThresholdPreviewState.Active : ArmorSetThresholdPreviewState.Inactive;
                p5State = setInfo.FivePieceActive ? ArmorSetThresholdPreviewState.Active : ArmorSetThresholdPreviewState.Inactive;
            }

            AddMilestonePill(milestonesRow, "2p", p2State);
            AddMilestonePill(milestonesRow, "3p", p3State);
            AddMilestonePill(milestonesRow, "5p", p5State);
            headerRight.Add(milestonesRow);

            var arrowWrap = new VisualElement { name = "equip_set_expand_arrow", pickingMode = PickingMode.Ignore };
            arrowWrap.AddToClassList("asb-chevron-wrap");
            var chevronImg = CreateIcon(IconChevronRight, "asb-chevron-icon");
            if (expanded)
                chevronImg.AddToClassList("asb-chevron-icon--expanded");
            chevronImg.style.rotate = new Rotate(Angle.Degrees(expanded ? 90f : 0f));
            arrowWrap.Add(chevronImg);
            headerRight.Add(arrowWrap);

            headerBtn.Add(headerRight);

            if (isMultiExpanded)
            {
                headerBtn.tooltip = BuildMultiSetsTooltip(setInfo.AllSets);
            }
            else
            {
                string tip2 = candidatePreview != null ? (candidatePreview.TwoPiece?.SummaryPt ?? "") : (setInfo.TwoPieceBonus ?? "");
                string tip3 = candidatePreview != null ? (candidatePreview.ThreePiece?.SummaryPt ?? "") : (setInfo.ThreePieceBonus ?? "");
                string tip5 = candidatePreview != null ? (candidatePreview.FivePiece?.SummaryPt ?? "") : (setInfo.FivePieceBonus ?? "");
                headerBtn.tooltip = BuildThresholdsTooltip(tip2, tip3, tip5);
            }
            root.Add(headerBtn);

            // --- Linha de resumo ativo (oculta quando expandido sem hover para zero duplicação) ---
            var summaryRow = BuildSummaryRow(setInfo, candidatePreview, expanded, headerHasLoss);
            root.Add(summaryRow);

            // --- Grade expandida responsiva de Conjuntos ---
            if (expanded)
            {
                var inspector = BuildExpandedInspectorGrid(setInfo, candidatePreview, hoveredCandidate != null);
                root.Add(inspector);
            }
        }

        private static void BuildHeaderPips(VisualElement pipsRow, ArmorSetSlotStatus[] slotsToShow, bool goldWhenEquipped)
        {
            for (int i = 0; i < ArmorSetCatalog.FullSetPieceCount; i++)
            {
                bool hasSlotData = slotsToShow != null && i < slotsToShow.Length;
                EquipmentSlot slot = hasSlotData ? slotsToShow[i].Slot : ArmorSetCatalog.ArmorSetSlots[i];
                bool isEquipped = hasSlotData && slotsToShow[i].IsEquippedInSet;
                bool isCandidate = hasSlotData && slotsToShow[i].IsCandidateSlot;

                var pip = new VisualElement { name = $"equip_set_pip_{slot}", pickingMode = PickingMode.Position };
                pip.AddToClassList("asb-pip");
                if (i == ArmorSetCatalog.FullSetPieceCount - 1)
                    pip.AddToClassList("asb-pip--last");
                if (isCandidate && !isEquipped)
                    pip.AddToClassList("asb-pip--candidate");
                else if (isEquipped)
                    pip.AddToClassList(goldWhenEquipped ? "asb-pip--gold" : "asb-pip--cyan");

                string shortName = hasSlotData && !string.IsNullOrEmpty(slotsToShow[i].SlotShortNamePt)
                    ? slotsToShow[i].SlotShortNamePt
                    : ArmorSetCatalog.GetSlotShortNamePt(slot);
                pip.tooltip = hasSlotData && !string.IsNullOrEmpty(slotsToShow[i].EquippedItemName)
                    ? $"{shortName}: {slotsToShow[i].EquippedItemName}"
                    : shortName;
                pipsRow.Add(pip);
            }
        }

        private static void AddMilestonePill(VisualElement parent, string tag, ArmorSetThresholdPreviewState state)
        {
            var pill = new Label(tag) { pickingMode = PickingMode.Ignore };
            pill.AddToClassList("asb-milestone-pill");
            switch (state)
            {
                case ArmorSetThresholdPreviewState.WillActivate:
                    pill.AddToClassList("asb-milestone-pill--will-activate");
                    break;
                case ArmorSetThresholdPreviewState.Active:
                    pill.AddToClassList("asb-milestone-pill--active");
                    break;
                case ArmorSetThresholdPreviewState.WillDeactivate:
                    pill.AddToClassList("asb-milestone-pill--will-deactivate");
                    break;
            }
            parent.Add(pill);
        }

        private static VisualElement BuildSummaryRow(
            EquipmentSetProgressInfo setInfo,
            ArmorSetCandidatePreview candidatePreview,
            bool expanded,
            bool hasLoss)
        {
            var row = new VisualElement { name = "equip_set_active_summary", pickingMode = PickingMode.Ignore };
            row.AddToClassList("asb-summary-row");

            if (!ShouldShowSummaryRow(expanded, candidatePreview))
            {
                row.style.display = DisplayStyle.None;
                return row;
            }

            row.style.display = DisplayStyle.Flex;

            string iconKey = IconDotHollow;
            string summaryText;
            string rowMod = null;
            string textMod = null;

            if (candidatePreview != null)
            {
                bool willActivate = false;
                if (candidatePreview.FivePieceState == ArmorSetThresholdPreviewState.WillActivate)
                {
                    iconKey = IconArrowUp;
                    summaryText = $"ATIVA (5 peças): {candidatePreview.FivePiece?.SummaryPt ?? ""}";
                    rowMod = "asb-summary-row--gain";
                    textMod = "asb-summary-text--gain";
                    willActivate = true;
                }
                else if (candidatePreview.ThreePieceState == ArmorSetThresholdPreviewState.WillActivate)
                {
                    iconKey = IconArrowUp;
                    summaryText = $"ATIVA (3 peças): {candidatePreview.ThreePiece?.SummaryPt ?? ""}";
                    rowMod = "asb-summary-row--gain";
                    textMod = "asb-summary-text--gain";
                    willActivate = true;
                }
                else if (candidatePreview.TwoPieceState == ArmorSetThresholdPreviewState.WillActivate)
                {
                    iconKey = IconArrowUp;
                    summaryText = $"ATIVA (2 peças): {candidatePreview.TwoPiece?.SummaryPt ?? ""}";
                    rowMod = "asb-summary-row--gain";
                    textMod = "asb-summary-text--gain";
                    willActivate = true;
                }
                else if (candidatePreview.LostOtherSetNotes != null && candidatePreview.LostOtherSetNotes.Count > 0)
                {
                    iconKey = IconArrowDown;
                    summaryText = SanitizeUiText(candidatePreview.LostOtherSetNotes[0]);
                    rowMod = "asb-summary-row--loss";
                    textMod = "asb-summary-text--loss";
                }
                else if (hasLoss)
                {
                    iconKey = IconArrowDown;
                    summaryText = BuildDeactivationFallbackText(candidatePreview);
                    rowMod = "asb-summary-row--loss";
                    textMod = "asb-summary-text--loss";
                }
                else if (candidatePreview.CurrentPieces >= 5)
                {
                    iconKey = IconCrownComplete;
                    summaryText = $"COMPLETO (5 peças): {candidatePreview.FivePiece?.SummaryPt ?? ""}";
                    rowMod = "asb-summary-row--active";
                    textMod = "asb-summary-text--complete";
                }
                else if (candidatePreview.CurrentPieces >= 3)
                {
                    iconKey = IconCheckEmerald;
                    summaryText = $"(3 peças): {candidatePreview.ThreePiece?.SummaryPt ?? ""}";
                    rowMod = "asb-summary-row--active";
                    textMod = "asb-summary-text--active";
                }
                else if (candidatePreview.CurrentPieces >= 2)
                {
                    iconKey = IconCheckEmerald;
                    summaryText = $"(2 peças): {candidatePreview.TwoPiece?.SummaryPt ?? ""}";
                    rowMod = "asb-summary-row--active";
                    textMod = "asb-summary-text--active";
                }
                else
                {
                    iconKey = IconDotHollow;
                    summaryText = $"(2 peças): {candidatePreview.TwoPiece?.SummaryPt ?? ""}";
                }

                if (willActivate && candidatePreview.LostOtherSetNotes != null && candidatePreview.LostOtherSetNotes.Count > 0)
                {
                    string lostNote = SanitizeUiText(candidatePreview.LostOtherSetNotes[0]);
                    if (!string.IsNullOrEmpty(lostNote))
                        summaryText += "  |  " + lostNote;
                }
            }
            else if (setInfo.FivePieceActive)
            {
                iconKey = IconCrownComplete;
                summaryText = $"COMPLETO (5 peças): {setInfo.FivePieceBonus ?? ""}";
                rowMod = "asb-summary-row--active";
                textMod = "asb-summary-text--complete";
            }
            else if (setInfo.ThreePieceActive)
            {
                iconKey = IconCheckEmerald;
                summaryText = $"(3 peças): {setInfo.ThreePieceBonus ?? ""}";
                rowMod = "asb-summary-row--active";
                textMod = "asb-summary-text--active";
            }
            else if (setInfo.TwoPieceActive)
            {
                iconKey = IconCheckEmerald;
                summaryText = $"(2 peças): {setInfo.TwoPieceBonus ?? ""}";
                rowMod = "asb-summary-row--active";
                textMod = "asb-summary-text--active";
            }
            else
            {
                iconKey = IconDotHollow;
                summaryText = $"(2 peças): {setInfo.TwoPieceBonus ?? ""}";
            }

            if (!string.IsNullOrEmpty(rowMod))
                row.AddToClassList(rowMod);

            row.Add(CreateIcon(iconKey, "asb-icon-sm"));

            var textLbl = new Label(summaryText) { pickingMode = PickingMode.Ignore };
            textLbl.AddToClassList("asb-summary-text");
            if (!string.IsNullOrEmpty(textMod))
                textLbl.AddToClassList(textMod);
            row.Add(textLbl);

            return row;
        }

        private static VisualElement BuildExpandedInspectorGrid(
            EquipmentSetProgressInfo setInfo,
            ArmorSetCandidatePreview candidatePreview,
            bool hasHoveredCandidate)
        {
            var grid = new VisualElement { name = "equip_set_inspector_body", pickingMode = PickingMode.Ignore };
            grid.AddToClassList("asb-inspector-grid");

            var cardsToRender = new List<ActiveArmorSetState>();
            bool hasCandidateMatch = false;

            if (setInfo.AllSets != null && setInfo.AllSets.Count > 0)
            {
                for (int i = 0; i < setInfo.AllSets.Count; i++)
                {
                    var st = setInfo.AllSets[i];
                    if (st == null) continue;
                    if (candidatePreview != null
                        && !string.IsNullOrEmpty(candidatePreview.SetId)
                        && string.Equals(st.SetId, candidatePreview.SetId, StringComparison.OrdinalIgnoreCase))
                    {
                        hasCandidateMatch = true;
                    }
                    cardsToRender.Add(st);
                }
            }

            if (hasHoveredCandidate
                && candidatePreview != null
                && !string.IsNullOrEmpty(candidatePreview.SetId)
                && !hasCandidateMatch)
            {
                cardsToRender.Add(CreatePreviewSetState(candidatePreview));
            }

            if (cardsToRender.Count > 0)
            {
                int totalCards = cardsToRender.Count;
                string layoutClass = ResolveCardLayoutClass(totalCards);
                bool singleSplit = totalCards == 1;

                for (int i = 0; i < totalCards; i++)
                {
                    var st = cardsToRender[i];
                    bool isCandidateCard = candidatePreview != null
                        && !string.IsNullOrEmpty(candidatePreview.SetId)
                        && string.Equals(st.SetId, candidatePreview.SetId, StringComparison.OrdinalIgnoreCase);

                    var card = BuildSetCard(
                        setName: st.SetName,
                        archetypeLabel: st.ArchetypeLabelPt,
                        curPieces: isCandidateCard ? candidatePreview.CurrentPieces : st.EquippedPieces,
                        projPieces: isCandidateCard ? candidatePreview.ProjectedPieces : st.EquippedPieces,
                        totalPieces: st.TotalPieces,
                        slots: isCandidateCard ? candidatePreview.Slots : st.Slots,
                        twoSummary: isCandidateCard ? (candidatePreview.TwoPiece?.SummaryPt ?? st.TwoPiece?.SummaryPt) : st.TwoPiece?.SummaryPt,
                        threeSummary: isCandidateCard ? (candidatePreview.ThreePiece?.SummaryPt ?? st.ThreePiece?.SummaryPt) : st.ThreePiece?.SummaryPt,
                        fiveSummary: isCandidateCard ? (candidatePreview.FivePiece?.SummaryPt ?? st.FivePiece?.SummaryPt) : st.FivePiece?.SummaryPt,
                        twoState: isCandidateCard
                            ? candidatePreview.TwoPieceState
                            : (st.TwoPieceActive ? ArmorSetThresholdPreviewState.Active : ArmorSetThresholdPreviewState.Inactive),
                        threeState: isCandidateCard
                            ? candidatePreview.ThreePieceState
                            : (st.ThreePieceActive ? ArmorSetThresholdPreviewState.Active : ArmorSetThresholdPreviewState.Inactive),
                        fiveState: isCandidateCard
                            ? candidatePreview.FivePieceState
                            : (st.FivePieceActive ? ArmorSetThresholdPreviewState.Active : ArmorSetThresholdPreviewState.Inactive),
                        isCandidateCard: isCandidateCard,
                        layoutClass: layoutClass,
                        singleSplit: singleSplit);

                    grid.Add(card);
                }
            }
            else
            {
                var emptyCard = BuildSetCard(
                    setName: string.IsNullOrEmpty(setInfo.SetName) ? ArmorSetCatalog.GetCanonicalTierSetName(1) : setInfo.SetName,
                    archetypeLabel: string.IsNullOrEmpty(setInfo.ArchetypeLabel) ? "Média" : setInfo.ArchetypeLabel,
                    curPieces: 0,
                    projPieces: 0,
                    totalPieces: Math.Max(1, setInfo.TotalPieces),
                    slots: setInfo.Slots,
                    twoSummary: setInfo.TwoPieceBonus,
                    threeSummary: setInfo.ThreePieceBonus,
                    fiveSummary: setInfo.FivePieceBonus,
                    twoState: ArmorSetThresholdPreviewState.Inactive,
                    threeState: ArmorSetThresholdPreviewState.Inactive,
                    fiveState: ArmorSetThresholdPreviewState.Inactive,
                    isCandidateCard: false,
                    layoutClass: ResolveCardLayoutClass(1),
                    singleSplit: true);

                grid.Add(emptyCard);
            }

            return grid;
        }

        private static VisualElement BuildSetCard(
            string setName,
            string archetypeLabel,
            int curPieces,
            int projPieces,
            int totalPieces,
            ArmorSetSlotStatus[] slots,
            string twoSummary,
            string threeSummary,
            string fiveSummary,
            ArmorSetThresholdPreviewState twoState,
            ArmorSetThresholdPreviewState threeState,
            ArmorSetThresholdPreviewState fiveState,
            bool isCandidateCard,
            string layoutClass,
            bool singleSplit)
        {
            bool twoActive = twoState == ArmorSetThresholdPreviewState.Active || twoState == ArmorSetThresholdPreviewState.WillDeactivate;
            bool fiveActive = fiveState == ArmorSetThresholdPreviewState.Active || fiveState == ArmorSetThresholdPreviewState.WillDeactivate;
            bool cardGain = isCandidateCard && projPieces > curPieces;
            int totP = Math.Max(1, totalPieces);

            var card = new VisualElement { pickingMode = PickingMode.Ignore };
            card.AddToClassList("asb-card");
            card.AddToClassList(layoutClass);
            if (fiveActive)
                card.AddToClassList("asb-card--complete");
            else if (twoActive)
                card.AddToClassList("asb-card--active");
            if (isCandidateCard)
                card.AddToClassList("asb-card--candidate");

            var infoContainer = singleSplit ? new VisualElement { pickingMode = PickingMode.Ignore } : card;
            var tiersContainer = singleSplit ? new VisualElement { pickingMode = PickingMode.Ignore } : card;
            if (singleSplit)
            {
                infoContainer.AddToClassList("asb-single-left");
                tiersContainer.AddToClassList("asb-single-right");
            }

            // Cabeçalho do card
            var cardTop = new VisualElement { pickingMode = PickingMode.Ignore };
            cardTop.AddToClassList("asb-card-top");

            var titleWrap = new VisualElement { pickingMode = PickingMode.Ignore };
            titleWrap.AddToClassList("asb-card-title-wrap");
            titleWrap.Add(CreateIcon(ResolveCrestIconKey(twoActive, fiveActive), "asb-crest-icon"));

            var cardTitle = new Label(SanitizeUiText(setName)) { pickingMode = PickingMode.Ignore };
            cardTitle.AddToClassList("asb-card-title");
            if (twoActive)
                cardTitle.AddToClassList("asb-card-title--active");
            titleWrap.Add(cardTitle);
            cardTop.Add(titleWrap);

            var badges = new VisualElement { pickingMode = PickingMode.Ignore };
            badges.AddToClassList("asb-card-badges");

            if (!string.IsNullOrEmpty(archetypeLabel))
            {
                var weightPill = new Label(archetypeLabel) { pickingMode = PickingMode.Ignore };
                weightPill.AddToClassList("asb-weight-pill");
                badges.Add(weightPill);
            }

            string countStr = (isCandidateCard && projPieces != curPieces)
                ? $"{curPieces}/{totP} → {projPieces}/{totP}"
                : $"{curPieces}/{totP}";
            var countPill = new Label(countStr) { pickingMode = PickingMode.Ignore };
            countPill.AddToClassList("asb-count-pill");
            countPill.style.marginRight = 0;
            if (cardGain)
                countPill.AddToClassList("asb-count-pill--gain");
            else if (twoActive)
                countPill.AddToClassList("asb-count-pill--active");
            else
                countPill.AddToClassList("asb-count-pill--neutral");
            badges.Add(countPill);

            cardTop.Add(badges);
            infoContainer.Add(cardTop);

            // Barra de progresso de 5 segmentos
            var segBar = new VisualElement { pickingMode = PickingMode.Ignore };
            segBar.AddToClassList("asb-seg-bar");
            for (int i = 0; i < ArmorSetCatalog.FullSetPieceCount; i++)
            {
                bool hasSlot = slots != null && i < slots.Length;
                bool isEquipped = hasSlot && slots[i].IsEquippedInSet;
                bool isCandSlot = isCandidateCard && hasSlot && slots[i].IsCandidateSlot;

                var seg = new VisualElement { pickingMode = PickingMode.Ignore };
                seg.AddToClassList("asb-seg");
                if (i == ArmorSetCatalog.FullSetPieceCount - 1)
                    seg.AddToClassList("asb-seg--last");

                if (isCandSlot && !isEquipped)
                    seg.AddToClassList("asb-seg--candidate");
                else if (isEquipped)
                    seg.AddToClassList(twoActive ? "asb-seg--gold" : "asb-seg--cyan");

                segBar.Add(seg);
            }
            infoContainer.Add(segBar);

            // Chips dos 5 espaços (Cabeça / Peitoral / Luvas / Pernas / Botas)
            var chipsRow = new VisualElement { pickingMode = PickingMode.Ignore };
            chipsRow.AddToClassList("asb-slots-row");
            for (int i = 0; i < ArmorSetCatalog.FullSetPieceCount; i++)
            {
                bool hasSlot = slots != null && i < slots.Length;
                EquipmentSlot slot = hasSlot ? slots[i].Slot : ArmorSetCatalog.ArmorSetSlots[i];
                bool isEquipped = hasSlot && slots[i].IsEquippedInSet;
                bool isCandSlot = isCandidateCard && hasSlot && slots[i].IsCandidateSlot;
                string shortName = hasSlot && !string.IsNullOrEmpty(slots[i].SlotShortNamePt)
                    ? slots[i].SlotShortNamePt
                    : ArmorSetCatalog.GetSlotShortNamePt(slot);

                var chip = new VisualElement { pickingMode = PickingMode.Position };
                chip.AddToClassList("asb-slot-chip");
                string chipIconKey;
                string labelMod = null;
                if (isCandSlot && !isEquipped)
                {
                    chip.AddToClassList("asb-slot-chip--candidate");
                    chipIconKey = IconArrowUp;
                    labelMod = "asb-slot-label--candidate";
                }
                else if (isEquipped)
                {
                    chip.AddToClassList("asb-slot-chip--equipped");
                    chipIconKey = IconCheckEmerald;
                    labelMod = "asb-slot-label--equipped";
                }
                else
                {
                    chipIconKey = IconDotHollow;
                }

                chip.Add(CreateIcon(chipIconKey, "asb-icon-xs"));
                var chipLbl = new Label(shortName) { pickingMode = PickingMode.Ignore };
                chipLbl.AddToClassList("asb-slot-label");
                if (!string.IsNullOrEmpty(labelMod))
                    chipLbl.AddToClassList(labelMod);
                chip.Add(chipLbl);

                if (hasSlot && !string.IsNullOrEmpty(slots[i].EquippedItemName))
                    chip.tooltip = $"{shortName}: {slots[i].EquippedItemName}";
                else
                    chip.tooltip = shortName;

                chipsRow.Add(chip);
            }
            infoContainer.Add(chipsRow);

            // Coluna dos 3 patamares (2p / 3p / 5p)
            var tiersCol = new VisualElement { pickingMode = PickingMode.Ignore };
            tiersCol.AddToClassList("asb-tiers-col");
            tiersCol.Add(BuildTierRow(2, twoSummary, twoState));
            tiersCol.Add(BuildTierRow(3, threeSummary, threeState));
            tiersCol.Add(BuildTierRow(5, fiveSummary, fiveState));
            tiersContainer.Add(tiersCol);

            if (singleSplit)
            {
                card.Add(infoContainer);
                card.Add(tiersContainer);
            }

            return card;
        }

        private static VisualElement BuildTierRow(int requiredPieces, string summaryPt, ArmorSetThresholdPreviewState state)
        {
            string cleanSummary = summaryPt ?? "";
            var row = new VisualElement
            {
                pickingMode = PickingMode.Position,
                tooltip = $"({requiredPieces} peças): {cleanSummary}"
            };
            row.AddToClassList("asb-tier-row");

            var badge = new Label($"{requiredPieces}p") { pickingMode = PickingMode.Ignore };
            badge.AddToClassList("asb-tier-badge");

            var textLbl = new Label(cleanSummary) { pickingMode = PickingMode.Ignore };
            textLbl.AddToClassList("asb-tier-text");

            string iconKey;
            switch (state)
            {
                case ArmorSetThresholdPreviewState.WillActivate:
                    row.AddToClassList("asb-tier-row--will-activate");
                    badge.AddToClassList("asb-tier-badge--will-activate");
                    textLbl.AddToClassList("asb-tier-text--will-activate");
                    iconKey = IconArrowUp;
                    break;
                case ArmorSetThresholdPreviewState.WillDeactivate:
                    row.AddToClassList("asb-tier-row--will-deactivate");
                    badge.AddToClassList("asb-tier-badge--will-deactivate");
                    textLbl.AddToClassList("asb-tier-text--will-deactivate");
                    iconKey = IconArrowDown;
                    break;
                case ArmorSetThresholdPreviewState.Active:
                    row.AddToClassList("asb-tier-row--active");
                    badge.AddToClassList("asb-tier-badge--active");
                    textLbl.AddToClassList("asb-tier-text--active");
                    iconKey = requiredPieces >= 5 ? IconCrownComplete : IconCheckEmerald;
                    break;
                default:
                    iconKey = IconDotHollow;
                    break;
            }

            row.Add(badge);
            row.Add(CreateIcon(iconKey, state == ArmorSetThresholdPreviewState.Active && requiredPieces >= 5 ? "asb-icon-sm" : "asb-icon-xs"));
            row.Add(textLbl);
            return row;
        }

        private static string ResolveCrestIconKey(bool twoActive, bool fiveActive)
        {
            if (fiveActive) return IconCrownComplete;
            if (twoActive) return IconCrestGold;
            return IconCrestSlate;
        }

        private static int CountActiveBonusSets(EquipmentSetProgressInfo setInfo)
        {
            if (setInfo?.AllSets == null || setInfo.AllSets.Count == 0)
                return setInfo != null && setInfo.TwoPieceActive ? 1 : 0;

            int count = 0;
            for (int i = 0; i < setInfo.AllSets.Count; i++)
            {
                if (setInfo.AllSets[i] != null && setInfo.AllSets[i].TwoPieceActive)
                    count++;
            }
            return count;
        }

        private static bool HasAnySetMeeting(EquipmentSetProgressInfo setInfo, Predicate<ActiveArmorSetState> predicate)
        {
            if (setInfo?.AllSets == null || predicate == null) return false;
            for (int i = 0; i < setInfo.AllSets.Count; i++)
            {
                var st = setInfo.AllSets[i];
                if (st != null && predicate(st))
                    return true;
            }
            return false;
        }

        private static ActiveArmorSetState CreatePreviewSetState(ArmorSetCandidatePreview preview)
        {
            var state = new ActiveArmorSetState
            {
                SetId = preview.SetId,
                SetName = preview.SetName,
                Tier = preview.Tier,
                Archetype = preview.Archetype,
                ArchetypeLabelPt = preview.ArchetypeLabelPt,
                EquippedPieces = preview.CurrentPieces,
                TotalPieces = Math.Max(1, preview.TotalPieces),
                TwoPiece = preview.TwoPiece,
                ThreePiece = preview.ThreePiece,
                FivePiece = preview.FivePiece
            };

            if (preview.Slots != null)
            {
                int copyLen = Math.Min(state.Slots.Length, preview.Slots.Length);
                for (int i = 0; i < copyLen; i++)
                    state.Slots[i] = preview.Slots[i];
            }

            return state;
        }

        private static string BuildMultiSetsTooltip(IList<ActiveArmorSetState> sets)
        {
            if (sets == null || sets.Count == 0) return "";
            var sb = new StringBuilder();
            for (int i = 0; i < sets.Count; i++)
            {
                var st = sets[i];
                if (st == null) continue;
                if (sb.Length > 0) sb.Append('\n');

                string name = SanitizeUiText(st.SetName);
                if (string.IsNullOrEmpty(name)) name = "Conjunto";
                int tot = Math.Max(1, st.TotalPieces);
                sb.Append(name).Append(" (").Append(st.EquippedPieces).Append('/').Append(tot).Append(')');

                if (st.FivePieceActive)
                {
                    sb.Append(" - 5p ativo");
                    if (!string.IsNullOrEmpty(st.FivePiece?.SummaryPt))
                        sb.Append(": ").Append(SanitizeUiText(st.FivePiece.SummaryPt));
                }
                else if (st.ThreePieceActive)
                {
                    sb.Append(" - 3p ativo");
                    if (!string.IsNullOrEmpty(st.ThreePiece?.SummaryPt))
                        sb.Append(": ").Append(SanitizeUiText(st.ThreePiece.SummaryPt));
                }
                else if (st.TwoPieceActive)
                {
                    sb.Append(" - 2p ativo");
                    if (!string.IsNullOrEmpty(st.TwoPiece?.SummaryPt))
                        sb.Append(": ").Append(SanitizeUiText(st.TwoPiece.SummaryPt));
                }
            }
            return sb.ToString();
        }

        private static string BuildThresholdsTooltip(string two, string three, string five)
        {
            return $"(2 peças): {two}\n(3 peças): {three}\n(5 peças): {five}";
        }

        private static string BuildDeactivationFallbackText(ArmorSetCandidatePreview preview)
        {
            if (preview.FivePieceState == ArmorSetThresholdPreviewState.WillDeactivate)
                return $"Perde (5 peças) de {SanitizeUiText(preview.SetName)}";
            if (preview.ThreePieceState == ArmorSetThresholdPreviewState.WillDeactivate)
                return $"Perde (3 peças) de {SanitizeUiText(preview.SetName)}";
            return $"Perde (2 peças) de {SanitizeUiText(preview.SetName)}";
        }

        private static string SanitizeUiText(string text)
        {
            if (string.IsNullOrEmpty(text)) return "";
            int start = 0;
            while (start < text.Length)
            {
                char c = text[start];
                int cp = c;
                if (char.IsWhiteSpace(c)
                    || cp == 0x25C6
                    || cp == 0x25CB
                    || cp == 0x2713
                    || cp == 0x25A1
                    || cp == 0x25A0
                    || cp == 0x25BE
                    || cp == 0x25B8
                    || cp == 0x25B2
                    || cp == 0x25BC
                    || cp == 0x2605)
                {
                    start++;
                }
                else
                {
                    break;
                }
            }
            return start > 0 ? text.Substring(start).TrimEnd() : text;
        }

        private static void AttachStyleSheetOnce(VisualElement host)
        {
            if (host == null) return;
            if (s_cachedStyleSheet == null)
                s_cachedStyleSheet = Resources.Load<StyleSheet>(StyleSheetResourcePath);
            if (s_cachedStyleSheet != null && !host.styleSheets.Contains(s_cachedStyleSheet))
                host.styleSheets.Add(s_cachedStyleSheet);
        }

        private static Image CreateIcon(string iconKey, string sizeClass)
        {
            var img = new Image { pickingMode = PickingMode.Ignore, scaleMode = ScaleMode.ScaleToFit };
            if (!string.IsNullOrEmpty(sizeClass))
                img.AddToClassList(sizeClass);

            var tex = LoadIcon(iconKey);
            if (tex != null)
                img.image = tex;
            return img;
        }

        private static Texture2D LoadIcon(string iconKey)
        {
            if (string.IsNullOrEmpty(iconKey)) return null;
            if (IconCache.TryGetValue(iconKey, out var cached) && cached != null)
                return cached;

            var loaded = Resources.Load<Texture2D>(SetPanelArtRoot + iconKey);
            if (loaded != null)
                IconCache[iconKey] = loaded;
            return loaded;
        }
    }
}
