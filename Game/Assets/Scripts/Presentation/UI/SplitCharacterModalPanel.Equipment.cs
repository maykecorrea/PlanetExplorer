using System;
using System.Collections.Generic;
using System.Text;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Presentation;
using PlanetDiscover.Core.Items;
using UnityEngine;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation.UI
{
    public sealed class EquipmentProjectedStatLine
    {
        public string Label;
        public int CurrentValue;
        public int ProjectedValue;
        public int Delta => ProjectedValue - CurrentValue;
        public bool IsPercent;

        public string FormatDeltaText()
        {
            if (Delta == 0)
                return IsPercent ? $"{Label} {CurrentValue}%" : $"{Label} {CurrentValue}";
            string sign = Delta > 0 ? "+" : "";
            return IsPercent
                ? $"{Label} {CurrentValue}% → {ProjectedValue}% ({sign}{Delta}%)"
                : $"{Label} {CurrentValue} → {ProjectedValue} ({sign}{Delta})";
        }
    }

    public sealed class EquipmentSetProgressInfo
    {
        public string SetId;
        public string SetName;
        public int Tier = 1;
        public string ArchetypeLabel = "Média";
        public int EquippedPieces;
        public int TotalPieces = ArmorSetCatalog.FullSetPieceCount;
        public string TwoPieceBonus;
        public bool TwoPieceActive;
        public string ThreePieceBonus;
        public bool ThreePieceActive;
        public string FourPieceBonus;
        public bool FourPieceActive;
        public string FivePieceBonus;
        public bool FivePieceActive;
        public ArmorSetSlotStatus[] Slots;
        public List<ActiveArmorSetState> AllSets;
    }

    /// <summary>
    /// Aba AAA "EQUIP." — Lista Vertical de 11 Linhas Largas Luminosas (fiel à referência oficial, sem riscos laterais):
    /// - Cabeçalho "EQUIPAMENTOS DO HERÓI (11 ESPAÇOS)" + 6 pílulas coloridas (HP, MP, ATQ, MAG, DEF, VEL) com delta ao vivo.
    /// - 11 barras horizontais em lista limpa: ícone+texto à esquerda, silhueta holográfica ciano centralizada no meio,
    ///   destaque iluminado do item equipado + badge de Conjunto + mini-atributos à direita.
    /// - Clique esquerdo numa linha abre a gaveta contextual da mochila para equipar/comparar; clique direito desequipa.
    /// - Rodapé AAA interativo com progresso do Conjunto (X/5 · 2p/3p/5p + 5 gemas de espaço + expansor de bônus) + Resistências Elementais.
    /// - Coluna da direita fica 100% dedicada ao Personagem 3D em cima da plataforma com a mandala atrás de tudo.
    /// </summary>
    public sealed partial class SplitCharacterModalPanel
    {
        public const string EquipArtRoot = "Textures/UI/Equipment/";

        private EquipmentSlot _selectedEquipSlot = EquipmentSlot.Weapon;
        private bool _equipFilterBySlot;
        private bool _equipSlotDrawerOpen;
        private bool _equipShowGemsSubView;
        private bool _equipSetPanelExpanded;
        private string _selectedEquipCandidateId = "";
        private string _hoveredEquipCandidateId = "";

        private VisualElement _orbitalLeftCol;
        private VisualElement _orbitalRightCol;
        private VisualElement _equipStatsBarHost;
        private VisualElement _equipSetPanelHost;
        private VisualElement _equipResistancesHost;
        private VisualElement _equipSidePickerHost;
        private VisualElement _equipGemsDockHost;
        private VisualElement _heroPedestalPulseOverlay;
        private float _pedestalPulseStartTime = -10f;
        private const float PedestalPulseDurationSeconds = 0.65f;

        private static readonly (EquipmentSlot Slot, string DisplayTitle, string ArtKey)[] EquipmentRowDefinitions =
        {
            (EquipmentSlot.Weapon,      "Mão Direita (Arma)",               "weapon"),
            (EquipmentSlot.Shield,      "Mão Esquerda (Escudo / Secundária)", "shield"),
            (EquipmentSlot.Armor,       "Peitoral (Armadura)",              "armor"),
            (EquipmentSlot.Headpiece,   "Cabeça (Cocar / Capacete)",        "head"),
            (EquipmentSlot.Gloves,      "Luvas / Manoplas",                 "gloves"),
            (EquipmentSlot.LegShinKnee, "Pernas / Calça",                   "legs"),
            (EquipmentSlot.Feet,        "Botas / Pés",                      "boots"),
            (EquipmentSlot.Ring,        "Anel 1",                           "ring1"),
            (EquipmentSlot.Ring2,       "Anel 2",                           "ring2"),
            (EquipmentSlot.Necklace,    "Colar / Amuleto de Habilidade",    "necklace"),
            (EquipmentSlot.Pet,         "Pet Companheiro",                  "pet")
        };

        private static readonly Color EquipPanelDarkBg = new Color(0.024f, 0.040f, 0.088f, 0.86f);
        private static readonly Color EquipCardDarkBg = new Color(0.032f, 0.054f, 0.116f, 0.84f);
        private static readonly Color EquipSubtleBorder = new Color(0.28f, 0.56f, 0.82f, 0.36f);
        private static readonly Color DeltaGainColor = new Color(0.26f, 0.94f, 0.58f, 1f);
        private static readonly Color DeltaLossColor = new Color(1.00f, 0.42f, 0.48f, 1f);

        public EquipmentSlot SelectedEquipSlot => _selectedEquipSlot;
        public bool IsEquipFilterBySlotActive => _equipFilterBySlot;
        public bool IsEquipSlotDrawerOpen => _equipSlotDrawerOpen;
        public bool IsPedestalPulseActive => (Time.unscaledTime - _pedestalPulseStartTime) < PedestalPulseDurationSeconds;

        public void TriggerPedestalEnergyPulse(EquipmentSlot slot)
        {
            _pedestalPulseStartTime = Time.unscaledTime;
            _heroStage?.TriggerEquipReaction(slot);
            _heroPedestalPulseOverlay?.MarkDirtyRepaint();
        }

        public void SelectOrbitalEquipmentSlot(EquipmentSlot slot, bool enableContextualFilter = true)
        {
            _selectedEquipSlot = slot;
            _equipFilterBySlot = enableContextualFilter;
            _equipSlotDrawerOpen = enableContextualFilter;
            _equipShowGemsSubView = false;
            _hoveredEquipCandidateId = "";
            _selectedEquipCandidateId = "";
            if (IsOpen && _activeTab == CharacterModalTab.Equipment)
                RefreshActiveTabContent();
        }

        /// <summary>
        /// Coluna da direita agora exibe SOMENTE o personagem 3D (sem slots orbitais ao redor dele).
        /// Mantido como helper seguro para compatibilidade de chamadas internas.
        /// </summary>
        private void SyncOrbitalEquipmentColumns(bool visible)
        {
            if (_orbitalLeftCol != null) _orbitalLeftCol.style.display = DisplayStyle.None;
            if (_orbitalRightCol != null) _orbitalRightCol.style.display = DisplayStyle.None;
        }

        // =========================================================================
        // CÁLCULO TÁTICO PURO: DELTA DE ATRIBUTOS & BÔNUS DE CONJUNTO (TESTÁVEL)
        // =========================================================================
        public static List<EquipmentProjectedStatLine> ComputeEquipPreviewStatLines(
            CombatUnitState unit,
            ItemDefinition candidateDef,
            out int projectedElemResistDelta)
        {
            projectedElemResistDelta = 0;
            var list = new List<EquipmentProjectedStatLine>(6);
            if (unit == null) return list;

            ItemDefinition currentDef = null;
            if (candidateDef != null && candidateDef.EquipSlot != EquipmentSlot.None)
            {
                string curId = EquipmentManager.GetEquippedItemId(unit, candidateDef.EquipSlot);
                if (!string.IsNullOrEmpty(curId) && !string.Equals(curId, candidateDef.Id, StringComparison.OrdinalIgnoreCase))
                    currentDef = ItemCatalog.Get(curId);
                else if (string.Equals(curId, candidateDef.Id, StringComparison.OrdinalIgnoreCase))
                    candidateDef = null;
            }

            var setDelta = ArmorSetEvaluator.ComputeProjectedBonusDelta(unit, candidateDef);

            int dAtk = (candidateDef?.BonusAtk ?? 0) - (currentDef?.BonusAtk ?? 0)
                     + ((candidateDef?.BonusStr ?? 0) - (currentDef?.BonusStr ?? 0)) * 2
                     + setDelta.BonusAtk;
            int dMag = (candidateDef?.BonusMag ?? 0) - (currentDef?.BonusMag ?? 0)
                     + ((candidateDef?.BonusInt ?? 0) - (currentDef?.BonusInt ?? 0)) * 2
                     + setDelta.BonusMag;
            int dDef = (candidateDef?.BonusDef ?? 0) - (currentDef?.BonusDef ?? 0)
                     + ((candidateDef?.BonusSta ?? 0) - (currentDef?.BonusSta ?? 0))
                     + setDelta.BonusDef;
            int dSpd = (candidateDef?.BonusSpeed ?? 0) - (currentDef?.BonusSpeed ?? 0)
                     + setDelta.BonusSpeed;
            int dHp  = (candidateDef?.BonusMaxHp ?? 0) - (currentDef?.BonusMaxHp ?? 0)
                     + ((candidateDef?.BonusSta ?? 0) - (currentDef?.BonusSta ?? 0)) * 8
                     + setDelta.BonusMaxHp;
            int dMp  = (candidateDef?.BonusMaxMp ?? 0) - (currentDef?.BonusMaxMp ?? 0)
                     + ((candidateDef?.BonusInt ?? 0) - (currentDef?.BonusInt ?? 0)) * 4
                     + setDelta.BonusMaxMp;

            float dResPct = ((candidateDef?.BonusElementalResistPercent ?? 0f) - (currentDef?.BonusElementalResistPercent ?? 0f)
                           + setDelta.BonusElementalResistPercent) * 100f;
            projectedElemResistDelta = Mathf.RoundToInt(dResPct);

            list.Add(new EquipmentProjectedStatLine { Label = "HP",  CurrentValue = unit.MaxHp,          ProjectedValue = Mathf.Max(1, unit.MaxHp + dHp) });
            list.Add(new EquipmentProjectedStatLine { Label = "MP",  CurrentValue = unit.MaxMp,          ProjectedValue = Mathf.Max(0, unit.MaxMp + dMp) });
            list.Add(new EquipmentProjectedStatLine { Label = "ATQ", CurrentValue = unit.EffectiveAtk,   ProjectedValue = Mathf.Max(0, unit.EffectiveAtk + dAtk) });
            list.Add(new EquipmentProjectedStatLine { Label = "MAG", CurrentValue = unit.EffectiveMag,   ProjectedValue = Mathf.Max(0, unit.EffectiveMag + dMag) });
            list.Add(new EquipmentProjectedStatLine { Label = "DEF", CurrentValue = unit.EffectiveDef,   ProjectedValue = Mathf.Max(0, unit.EffectiveDef + dDef) });
            list.Add(new EquipmentProjectedStatLine { Label = "VEL", CurrentValue = unit.EffectiveSpeed, ProjectedValue = Mathf.Max(1, unit.EffectiveSpeed + dSpd) });
            return list;
        }

        public static EquipmentSetProgressInfo EvaluateEquippedSetProgress(CombatUnitState unit)
        {
            var allSets = ArmorSetEvaluator.EvaluateAllSets(unit);
            if (allSets.Count == 0)
            {
                ArmorSetCatalog.GetThresholds(1, ArmorWeightClass.Medium, out var def2, out var def3, out var def5);
                var emptySlots = new ArmorSetSlotStatus[ArmorSetCatalog.FullSetPieceCount];
                for (int i = 0; i < emptySlots.Length; i++)
                {
                    emptySlots[i] = new ArmorSetSlotStatus
                    {
                        Slot = ArmorSetCatalog.ArmorSetSlots[i],
                        SlotShortNamePt = ArmorSetCatalog.GetSlotShortNamePt(ArmorSetCatalog.ArmorSetSlots[i])
                    };
                }
                return new EquipmentSetProgressInfo
                {
                    SetId = "set_t1",
                    SetName = ArmorSetCatalog.GetCanonicalTierSetName(1),
                    Tier = 1,
                    ArchetypeLabel = "Média",
                    EquippedPieces = 0,
                    TotalPieces = ArmorSetCatalog.FullSetPieceCount,
                    TwoPieceBonus = def2.SummaryPt,
                    TwoPieceActive = false,
                    ThreePieceBonus = def3.SummaryPt,
                    ThreePieceActive = false,
                    FourPieceBonus = def5.SummaryPt,
                    FourPieceActive = false,
                    FivePieceBonus = def5.SummaryPt,
                    FivePieceActive = false,
                    Slots = emptySlots,
                    AllSets = allSets
                };
            }

            var primary = allSets[0];
            return new EquipmentSetProgressInfo
            {
                SetId = primary.SetId,
                SetName = primary.SetName,
                Tier = primary.Tier,
                ArchetypeLabel = primary.ArchetypeLabelPt,
                EquippedPieces = primary.EquippedPieces,
                TotalPieces = primary.TotalPieces,
                TwoPieceBonus = primary.TwoPiece.SummaryPt,
                TwoPieceActive = primary.TwoPieceActive,
                ThreePieceBonus = primary.ThreePiece.SummaryPt,
                ThreePieceActive = primary.ThreePieceActive,
                FourPieceBonus = primary.FivePiece.SummaryPt,
                FourPieceActive = primary.FivePieceActive,
                FivePieceBonus = primary.FivePiece.SummaryPt,
                FivePieceActive = primary.FivePieceActive,
                Slots = primary.Slots,
                AllSets = allSets
            };
        }

        private static string ResolveSetDisplayName(ItemDefinition armor)
        {
            int tier = armor != null ? Math.Max(1, Math.Min(6, (int)armor.RarityTier)) : 1;
            return ArmorSetCatalog.ResolveSetDisplayName(tier, armor);
        }

        // =========================================================================
        // 4. ABA DE EQUIPAMENTOS — 11 LINHAS LARGAS LUMINOSAS (SEM RISCOS DE RAIOS)
        // =========================================================================
        private void BuildEquipmentView(VisualElement root)
        {
            SyncOrbitalEquipmentColumns(visible: false);

            var workspace = new VisualElement { name = "equip_tactical_workspace" };
            workspace.style.flexDirection = FlexDirection.Column;
            workspace.style.flexGrow = 1;
            workspace.style.flexShrink = 1;
            workspace.style.minHeight = 0;
            workspace.style.position = Position.Relative;
            workspace.style.paddingRight = 4;

            // Fundo espacial suave atrás das 11 linhas (carrega PNG se existir, ou nebulosa sutil via Painter2D)
            var bgTex = Resources.Load<Texture2D>(EquipArtRoot + "bg_equipment_nebula");
            var nebulaLayer = new VisualElement { name = "equip_nebula_backdrop", pickingMode = PickingMode.Ignore };
            nebulaLayer.style.position = Position.Absolute;
            nebulaLayer.style.left = 0; nebulaLayer.style.top = 0; nebulaLayer.style.right = 0; nebulaLayer.style.bottom = 0;
            if (bgTex != null)
            {
                nebulaLayer.style.backgroundImage = new StyleBackground(bgTex);
                nebulaLayer.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Cover);
                nebulaLayer.style.opacity = 0.55f;
            }
            else
            {
                nebulaLayer.generateVisualContent += ctx => PaintSubtleEquipmentSpaceBackdrop(ctx.painter2D, nebulaLayer.contentRect);
            }
            workspace.Add(nebulaLayer);

            // 1) Cabeçalho: "EQUIPAMENTOS DO HERÓI (11 ESPAÇOS)" (atalho visual de GEMAS agora fica no topo-esquerdo do palco 3D)
            var topHeader = new VisualElement { name = "equip_header_row" };
            topHeader.style.flexDirection = FlexDirection.Row;
            topHeader.style.justifyContent = Justify.SpaceBetween;
            topHeader.style.alignItems = Align.Center;
            topHeader.style.flexShrink = 0;
            topHeader.style.marginBottom = 6;

            var titleLbl = new Label(_equipShowGemsSubView ? "GEMAS E RUNAS DO HERÓI" : "EQUIPAMENTOS DO HERÓI (11 ESPAÇOS)");
            titleLbl.style.fontSize = 14.5f;
            titleLbl.style.letterSpacing = 1.1f;
            titleLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            titleLbl.style.color = CosmicTheme.TextTitle;

            var rightActions = new VisualElement();
            rightActions.style.flexDirection = FlexDirection.Row;
            rightActions.style.alignItems = Align.Center;

            if (_equipShowGemsSubView)
            {
                var backBtn = CreateCompactEquipTabChip(
                    "← VOLTAR AOS 11 ESPAÇOS",
                    active: true,
                    onClick: () =>
                    {
                        _equipShowGemsSubView = false;
                        RefreshActiveTabContent();
                    });
                rightActions.Add(backBtn);
            }

            topHeader.Add(titleLbl);
            topHeader.Add(rightActions);
            workspace.Add(topHeader);

            // 2) Faixa de 6 pílulas coloridas (HP | MP | ATQ | MAG | DEF | VEL) exatamente sob o título
            _equipStatsBarHost = new VisualElement { name = "equip_live_stats_bar" };
            _equipStatsBarHost.style.flexDirection = FlexDirection.Row;
            _equipStatsBarHost.style.flexWrap = Wrap.Wrap;
            _equipStatsBarHost.style.alignItems = Align.Center;
            _equipStatsBarHost.style.flexShrink = 0;
            _equipStatsBarHost.style.marginBottom = 8;
            workspace.Add(_equipStatsBarHost);

            if (_equipShowGemsSubView)
            {
                BuildGemsWorkshopSubView(workspace);
            }
            else
            {
                // 3) Lista vertical das 11 linhas largas horizontais (sem scroll em 1080p, com fallback ScrollView em telas menores)
                var listScroll = new ScrollView(ScrollViewMode.Vertical) { name = "equip_11_rows_scroll" };
                listScroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
                listScroll.verticalScrollerVisibility = ScrollerVisibility.Auto;
                listScroll.style.flexGrow = 1;
                listScroll.style.flexShrink = 1;
                listScroll.style.minHeight = 0;

                var rowsContainer = new VisualElement { name = "equip_11_rows_list" };
                rowsContainer.style.flexDirection = FlexDirection.Column;
                rowsContainer.style.flexGrow = 1;
                rowsContainer.style.paddingRight = 2;
                rowsContainer.style.paddingTop = 3;   // folga p/ a arte da 1ª linha sobressair 3% sem recorte do ScrollView

                var rowTexEmpty = Resources.Load<Texture2D>(EquipArtRoot + "row_frame_empty");
                var rowTexCyan = Resources.Load<Texture2D>(EquipArtRoot + "row_frame_equipped_cyan");
                var rowTexGold = Resources.Load<Texture2D>(EquipArtRoot + "row_frame_equipped_gold");

                for (int i = 0; i < EquipmentRowDefinitions.Length; i++)
                {
                    var defRow = EquipmentRowDefinitions[i];
                    rowsContainer.Add(BuildWideEquipmentSlotRow(
                        defRow.Slot,
                        defRow.DisplayTitle,
                        defRow.ArtKey,
                        rowTexEmpty,
                        rowTexCyan,
                        rowTexGold));
                }

                listScroll.Add(rowsContainer);
                workspace.Add(listScroll);
            }

            // 5) Rodapé compacto único: Conjunto (X/4) + 5 Resistências Elementais
            var footer = BuildCompactSetAndResistancesFooter();
            workspace.Add(footer);

            root.Add(workspace);
            SyncRightSideGemsShortcutDock();
            SyncRightSideEquipPickerOverlay();
            RefreshEquipmentLivePreview();
        }

        /// <summary>Largura reservada à arte equipada (esquerda) e quanto ela sobressai da moldura (% da altura da linha, por lado).</summary>
        public const float EquipRowArtSlotWidth = 84f;
        public const float EquipRowArtOverhangPct = 3f;

        private VisualElement BuildWideEquipmentSlotRow(
            EquipmentSlot slot,
            string displayTitle,
            string artKey,
            Texture2D texEmpty,
            Texture2D texCyan,
            Texture2D texGold)
        {
            string equippedId = _unit != null ? EquipmentManager.GetEquippedItemId(_unit, slot) : "";
            var def = !string.IsNullOrEmpty(equippedId) ? ItemCatalog.Get(equippedId) : null;
            bool isEquipped = def != null;
            bool isSelected = _equipSlotDrawerOpen && _selectedEquipSlot == slot;
            // SELEÇÃO ÚNICA: só a linha selecionada usa o destaque dourado. Antes, Peitoral e qualquer item Lendário+
            // ficavam dourados e as demais equipadas ficavam azuis — várias linhas "acesas" ao mesmo tempo.
            // Equipadas e não selecionadas usam o estilo calmo/normal (moldura neutra); o conteúdo (arte + bônus) continua visível.
            bool useGoldStyle = isSelected;

            int bagMatches = CountEquippableBagMatchesForSlot(slot);

            var row = new VisualElement { name = $"equip_slot_row_{slot}" };
            row.style.position = Position.Relative;
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;
            row.style.justifyContent = Justify.SpaceBetween;
            row.style.minHeight = isEquipped ? 78 : 48;
            row.style.flexGrow = 1;
            row.style.flexShrink = 0;
            row.style.marginBottom = 5;
            row.style.paddingLeft = 8;
            row.style.paddingRight = 10;
            row.style.paddingTop = isEquipped ? 3 : 4;
            row.style.paddingBottom = isEquipped ? 3 : 4;
            // Equipado: a arte da esquerda "sobressai" ~3% da altura além da moldura => sem recorte na linha.
            row.style.overflow = isEquipped ? Overflow.Visible : Overflow.Hidden;
            SetBorderRadius(row.style, 7f);

            // Fundo & Moldura estilo Print 1 (PNG 9-slice se existir, senão Painter2D fiel sem riscos externos)
            bool hovered = false;
            Texture2D chosenTex = isSelected ? (texGold ?? texCyan ?? texEmpty) : texEmpty;
            if (chosenTex != null)
            {
                row.style.backgroundImage = new StyleBackground(chosenTex);
                row.style.backgroundSize = new BackgroundSize(Length.Percent(100), Length.Percent(100));
            }
            var rowPaint = new VisualElement { pickingMode = PickingMode.Ignore };
            rowPaint.style.position = Position.Absolute;
            rowPaint.style.left = 0; rowPaint.style.top = 0; rowPaint.style.right = 0; rowPaint.style.bottom = 0;
            rowPaint.generateVisualContent += ctx =>
            {
                PaintWideEquipRowBackdrop(ctx.painter2D, rowPaint.contentRect, isSelected, useGoldStyle, isSelected, hovered, chosenTex != null);
            };
            row.Add(rowPaint);

            // ----- ZONA ESQUERDA: quadradinho de ícone + Título do Espaço + Nome/Stats ou "— vazio —" -----
            var leftZone = new VisualElement { pickingMode = PickingMode.Ignore };
            leftZone.style.flexDirection = FlexDirection.Row;
            leftZone.style.alignItems = Align.Center;
            leftZone.style.flexGrow = 1;
            leftZone.style.flexShrink = 1;
            leftZone.style.minWidth = 0;
            leftZone.style.paddingRight = 12;

            // Slot da arte: largura fixa (reserva espaço no layout); a caixa visível é absoluta e ocupa
            // 106% da altura da linha (3% além da moldura em cima e embaixo) -> arte maior e levemente fora do menu.
            var thumbSlot = new VisualElement { name = $"equip_slot_thumb_slot_{slot}", pickingMode = PickingMode.Ignore };
            thumbSlot.style.width = EquipRowArtSlotWidth;   // mesmo tamanho de slot esquerdo para linhas cheias e vazias
            thumbSlot.style.height = Length.Percent(100);
            thumbSlot.style.marginRight = 12;
            thumbSlot.style.flexShrink = 0;
            thumbSlot.style.position = Position.Relative;
            thumbSlot.style.overflow = Overflow.Visible;

            var thumbBox = new VisualElement { name = $"equip_slot_thumb_{slot}", pickingMode = PickingMode.Ignore };
            thumbBox.style.justifyContent = Justify.Center;
            thumbBox.style.alignItems = Align.Center;
            thumbBox.style.backgroundColor = new Color(0.025f, 0.042f, 0.092f, 1f);
            SetBorderWidth(thumbBox.style, isEquipped ? 1.6f : 1.4f);
            SetBorderColor(thumbBox.style, isSelected
                ? CosmicTheme.Gold
                : (isEquipped ? new Color(0.36f, 0.58f, 0.80f, 0.70f) : new Color(0.32f, 0.46f, 0.68f, 0.48f)));
            SetBorderRadius(thumbBox.style, 7f);
            thumbBox.style.position = Position.Absolute;
            thumbBox.style.left = 0;
            thumbBox.style.right = 0;
            thumbBox.style.top = Length.Percent(-EquipRowArtOverhangPct);
            thumbBox.style.bottom = Length.Percent(-EquipRowArtOverhangPct);
            // (sem halo/disco atrás da arte da peça equipada: arte limpa sobre o fundo sólido; a seleção já é marcada pela borda dourada)

            if (isEquipped)
            {
                var tex = ResolveItemIconForHolder(equippedId, _unit);
                if (tex != null)
                {
                    var img = new VisualElement { name = $"equip_slot_thumb_img_{slot}", pickingMode = PickingMode.Ignore };
                    img.style.position = Position.Absolute;
                    img.style.left = 3; img.style.right = 3; img.style.top = 3; img.style.bottom = 3;
                    img.style.backgroundImage = new StyleBackground(tex);
                    img.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Contain);
                    thumbBox.Add(img);
                }
            }
            thumbSlot.Add(thumbBox);
            leftZone.Add(thumbSlot);

            var textCol = new VisualElement { pickingMode = PickingMode.Ignore };
            textCol.style.flexDirection = FlexDirection.Column;
            textCol.style.justifyContent = Justify.Center;
            textCol.style.flexShrink = 1;
            textCol.style.minWidth = 0;

            int equippedWpnLv = (isEquipped && BlacksmithEnchantAndDismantleSystem.IsWeaponOrShield(def))
                ? (ResolveSession()?.WeaponEnchants?.GetEnhanceLevel(equippedId) ?? 0)
                : 0;
            string titleText = isEquipped
                ? (equippedWpnLv > 0 ? $"{displayTitle} — {def.Name} +{equippedWpnLv}" : $"{displayTitle} — {def.Name}")
                : displayTitle;
            var slotTitle = new Label(titleText) { pickingMode = PickingMode.Ignore };
            slotTitle.style.fontSize = 12;
            slotTitle.style.unityFontStyleAndWeight = FontStyle.Bold;
            slotTitle.style.color = isSelected ? CosmicTheme.Gold : isEquipped ? CosmicTheme.TextTitle : new Color(0.84f, 0.90f, 0.98f, 0.92f);
            slotTitle.style.whiteSpace = WhiteSpace.NoWrap;
            slotTitle.style.overflow = Overflow.Hidden;
            slotTitle.style.textOverflow = TextOverflow.Ellipsis;

            string detailStr = isEquipped
                ? BuildItemShortBonusText(def)
                : (bagMatches > 0 ? $"— vazio —   ({bagMatches} na mochila)" : "— vazio —");

            var slotDetail = new Label(detailStr) { pickingMode = PickingMode.Ignore };
            slotDetail.style.fontSize = 10.5f;
            slotDetail.style.color = isEquipped
                ? (isSelected ? new Color(1.00f, 0.90f, 0.56f, 0.96f) : new Color(0.74f, 0.86f, 0.98f, 0.92f))
                : (bagMatches > 0 ? new Color(0.45f, 0.86f, 0.96f, 0.85f) : new Color(0.56f, 0.66f, 0.78f, 0.78f));
            slotDetail.style.whiteSpace = WhiteSpace.NoWrap;
            slotDetail.style.overflow = Overflow.Hidden;
            slotDetail.style.textOverflow = TextOverflow.Ellipsis;

            textCol.Add(slotTitle);
            textCol.Add(slotDetail);
            if (isEquipped && BlacksmithEnchantAndDismantleSystem.IsWeaponOrShield(def))
            {
                var rowMicroBar = WeaponMasteryXpBarView.Build(ResolveSession()?.WeaponEnchants, def, WeaponMasteryBarSize.MicroStrip);
                if (rowMicroBar != null)
                {
                    rowMicroBar.style.marginTop = 3;
                    rowMicroBar.style.maxWidth = 172;
                    textCol.Add(rowMicroBar);
                }
            }
            if (isEquipped) AppendGemSocketPipsToEquipRow(textCol, slot, def, row); // encaixes de gema (GemSockets.cs)
            leftZone.Add(textCol);
            row.Add(leftZone);

            // ----- Silhueta holográfica: DENTRO do slot esquerdo (esmaecida), nunca no meio da linha -----
            var centerWrap = new VisualElement { name = $"equip_slot_silhouette_{slot}", pickingMode = PickingMode.Ignore };
            centerWrap.style.position = Position.Absolute;
            centerWrap.style.left = 0; centerWrap.style.right = 0; centerWrap.style.top = 0; centerWrap.style.bottom = 0;
            centerWrap.style.justifyContent = Justify.Center;
            centerWrap.style.alignItems = Align.Center;
            centerWrap.style.display = isEquipped ? DisplayStyle.None : DisplayStyle.Flex;
            centerWrap.style.opacity = 0.55f;

            if (!isEquipped)
            {
                var silTex = Resources.Load<Texture2D>(EquipArtRoot + "silhouette_" + artKey);
                if (silTex != null)
                {
                    var silImg = new VisualElement { pickingMode = PickingMode.Ignore };
                    silImg.style.width = Length.Percent(62); silImg.style.height = Length.Percent(62);
                    silImg.style.backgroundImage = new StyleBackground(silTex);
                    silImg.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Contain);
                    centerWrap.Add(silImg);
                }
                else
                {
                    var silVec = new VisualElement { pickingMode = PickingMode.Ignore };
                    silVec.style.width = 36; silVec.style.height = 36;
                    silVec.generateVisualContent += ctx =>
                        PaintHolographicSlotSilhouette(ctx.painter2D, silVec.contentRect, slot, 0.88f);
                    centerWrap.Add(silVec);
                }
            }
            thumbBox.Add(centerWrap);

            // ----- ZONA DIREITA: Apenas o desenho ampliado da peça equipada (sem textos de status repetidos!) -----
            var rightZone = new VisualElement { pickingMode = PickingMode.Ignore };
            rightZone.style.flexDirection = FlexDirection.Row;
            rightZone.style.alignItems = Align.Center;
            rightZone.style.justifyContent = Justify.FlexEnd;
            rightZone.style.flexShrink = 0;
            rightZone.style.minWidth = isEquipped ? 0 : 94;

            // (equipado: sem segunda arte à direita — exibe badge discreto do Conjunto quando peça de armadura)
            if (isEquipped && ArmorSetCatalog.IsArmorSetSlot(slot) && _unit != null)
            {
                string rowSetId = ArmorSetCatalog.ResolveArmorSetId(def);
                if (!string.IsNullOrEmpty(rowSetId))
                {
                    var allUnitSets = ArmorSetEvaluator.EvaluateAllSets(_unit);
                    var matchingSet = allUnitSets.Find(s => string.Equals(s.SetId, rowSetId, StringComparison.OrdinalIgnoreCase));
                    if (matchingSet != null)
                    {
                        bool active = matchingSet.TwoPieceActive;
                        var badge = new VisualElement { name = $"equip_slot_set_badge_{slot}", pickingMode = PickingMode.Ignore };
                        badge.style.flexDirection = FlexDirection.Row;
                        badge.style.alignItems = Align.Center;
                        badge.style.paddingLeft = 7;
                        badge.style.paddingRight = 7;
                        badge.style.paddingTop = 2;
                        badge.style.paddingBottom = 2;
                        badge.style.backgroundColor = active
                            ? new Color(0.18f, 0.14f, 0.04f, 0.90f)
                            : new Color(0.04f, 0.07f, 0.14f, 0.86f);
                        SetBorderWidth(badge.style, 1f);
                        SetBorderColor(badge.style, active
                            ? new Color(0.98f, 0.80f, 0.34f, 0.78f)
                            : new Color(0.32f, 0.62f, 0.86f, 0.42f));
                        SetBorderRadius(badge.style, 5f);

                        var badgeLbl = new Label($"◆ T{matchingSet.Tier} · {matchingSet.EquippedPieces}/{matchingSet.TotalPieces}") { pickingMode = PickingMode.Ignore };
                        badgeLbl.style.fontSize = 9.5f;
                        badgeLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
                        badgeLbl.style.color = active ? CosmicTheme.Gold : new Color(0.64f, 0.82f, 0.96f, 0.90f);
                        badge.Add(badgeLbl);
                        rightZone.Add(badge);
                    }
                }
            }
            else if (!isEquipped && bagMatches > 0)
            {
                var equipHint = new Label("EQUIPAR ▸") { pickingMode = PickingMode.Ignore };
                equipHint.style.fontSize = 10.5f;
                equipHint.style.unityFontStyleAndWeight = FontStyle.Bold;
                equipHint.style.color = new Color(0.45f, 0.88f, 1.00f, 0.92f);
                rightZone.Add(equipHint);
            }
            row.Add(rightZone);

            row.tooltip = isEquipped
                ? $"{def.Name} — Clique para trocar | Clique direito para desequipar"
                : $"{displayTitle} — Clique para equipar da mochila";

            // Interações: hover com card AAA de comparação + clique esq. abre/fecha seleção da mochila + clique dir. desequipa rápido
            row.RegisterCallback<PointerEnterEvent>(evt =>
            {
                hovered = true;
                rowPaint.MarkDirtyRepaint();
                if (isEquipped && def != null && !IsItemContextMenuOpen)
                    ShowHoverComparisonTooltip(def, 1, evt.position);
            });
            row.RegisterCallback<PointerMoveEvent>(evt =>
            {
                if (isEquipped && _hoverCompareTooltip != null && _hoverCompareTooltip.style.display == DisplayStyle.Flex)
                    PositionHoverTooltip(evt.position);
            });
            row.RegisterCallback<PointerLeaveEvent>(_ =>
            {
                hovered = false;
                rowPaint.MarkDirtyRepaint();
                HideHoverComparisonTooltip();
            });
            row.RegisterCallback<PointerDownEvent>(evt =>
            {
                HideHoverComparisonTooltip();
                if (evt.button == 1 && isEquipped)
                {
                    evt.StopPropagation();
                    UnequipSlotWithOrbitalFeedback(slot);
                    return;
                }
                if (evt.button == 0)
                {
                    evt.StopPropagation();
                    if (_equipSlotDrawerOpen && _selectedEquipSlot == slot)
                    {
                        _equipSlotDrawerOpen = false;
                        _equipFilterBySlot = false;
                    }
                    else
                    {
                        _selectedEquipSlot = slot;
                        _equipFilterBySlot = true;
                        _equipSlotDrawerOpen = true;
                    }
                    _hoveredEquipCandidateId = "";
                    _selectedEquipCandidateId = "";
                    RefreshActiveTabContent();
                }
            });

            return row;
        }

        private void CloseRightSideEquipPicker()
        {
            _equipSlotDrawerOpen = false;
            _equipFilterBySlot = false;
            _hoveredEquipCandidateId = "";
            if (_equipSidePickerHost != null)
                _equipSidePickerHost.style.display = DisplayStyle.None;
            if (IsOpen && _activeTab == CharacterModalTab.Equipment)
                RefreshActiveTabContent();
        }

        /// <summary>
        /// Atalho visual de Gemas no canto superior esquerdo do palco 3D (ao lado da divisória da aba Equipamentos):
        /// arte quadrada customizada da gema cósmica + legenda "GEMAS" centralizada logo abaixo (traduzida nos 7 idiomas).
        /// </summary>
        private void SyncRightSideGemsShortcutDock()
        {
            if (_rightHeroContainer == null) return;

            if (_equipGemsDockHost == null || _equipGemsDockHost.parent != _rightHeroContainer)
            {
                _equipGemsDockHost = new VisualElement { name = "equip_gems_shortcut_dock" };
                _equipGemsDockHost.AddToClassList(CosmicThemeApplier.SkipClass);
                _equipGemsDockHost.style.position = Position.Absolute;
                _equipGemsDockHost.style.left = 16;
                _equipGemsDockHost.style.top = 14;
                _equipGemsDockHost.style.flexDirection = FlexDirection.Column;
                _equipGemsDockHost.style.alignItems = Align.Center;
                _rightHeroContainer.Add(_equipGemsDockHost);
            }

            bool showDock = _activeTab == CharacterModalTab.Equipment;
            _equipGemsDockHost.style.display = showDock ? DisplayStyle.Flex : DisplayStyle.None;
            _equipGemsDockHost.Clear();
            if (!showDock) return;

            bool active = _equipShowGemsSubView;
            Color idleBorder = new Color(0.32f, 0.84f, 1.00f, 0.78f);
            Color hoverBorder = new Color(0.58f, 0.96f, 1.00f, 1.00f);
            Color activeBorder = CosmicTheme.Gold;
            Color idlePillBg = new Color(0.022f, 0.044f, 0.098f, 0.92f);
            Color activePillBg = new Color(0.14f, 0.10f, 0.035f, 0.96f);

            var tileBtn = new VisualElement { name = "equip_gems_shortcut_btn" };
            tileBtn.AddToClassList(CosmicThemeApplier.SkipClass);
            tileBtn.pickingMode = PickingMode.Position;
            tileBtn.style.flexDirection = FlexDirection.Column;
            tileBtn.style.alignItems = Align.Center;
            tileBtn.tooltip = active ? "← VOLTAR AOS 11 ESPAÇOS" : "Abrir Gemas e Runas do Herói";

            // Quadro superior quadrado com arte oficial da gema cósmica
            var artFrame = new VisualElement { name = "equip_gems_shortcut_art_frame", pickingMode = PickingMode.Ignore };
            artFrame.style.width = 88;
            artFrame.style.height = 88;
            artFrame.style.overflow = Overflow.Hidden;
            artFrame.style.alignItems = Align.Center;
            artFrame.style.justifyContent = Justify.Center;
            artFrame.style.backgroundColor = new Color(0.028f, 0.052f, 0.116f, 0.96f);
            SetBorderWidth(artFrame.style, active ? 2.2f : 1.7f);
            SetBorderColor(artFrame.style, active ? activeBorder : idleBorder);
            SetBorderRadius(artFrame.style, 12f);

            var gemTex = Resources.Load<Texture2D>(EquipArtRoot + "icon_gems_shortcut");
            if (gemTex != null)
            {
                var gemImg = new Image
                {
                    name = "equip_gems_shortcut_art_img",
                    image = gemTex,
                    scaleMode = ScaleMode.ScaleAndCrop,
                    pickingMode = PickingMode.Ignore
                };
                gemImg.style.width = Length.Percent(100);
                gemImg.style.height = Length.Percent(100);
                artFrame.Add(gemImg);
            }
            else
            {
                artFrame.Add(CosmicUi.CosmicOurosIcon(44f, "equip_gems_shortcut_ouros"));
            }

            // Plaqueta de legenda logo abaixo: "GEMAS" (traduzida automaticamente nos 7 idiomas)
            var captionPill = new VisualElement { name = "equip_gems_shortcut_label_pill", pickingMode = PickingMode.Ignore };
            captionPill.style.minWidth = 88;
            captionPill.style.marginTop = 6;
            captionPill.style.paddingLeft = 10;
            captionPill.style.paddingRight = 10;
            captionPill.style.paddingTop = 4;
            captionPill.style.paddingBottom = 4;
            captionPill.style.alignItems = Align.Center;
            captionPill.style.justifyContent = Justify.Center;
            captionPill.style.backgroundColor = active ? activePillBg : idlePillBg;
            SetBorderWidth(captionPill.style, active ? 1.5f : 1.2f);
            SetBorderColor(captionPill.style, active
                ? new Color(CosmicTheme.Gold.r, CosmicTheme.Gold.g, CosmicTheme.Gold.b, 0.92f)
                : new Color(0.32f, 0.78f, 1.00f, 0.62f));
            SetBorderRadius(captionPill.style, 7f);

            var captionLbl = new Label("GEMAS")
            {
                name = "equip_gems_shortcut_label",
                pickingMode = PickingMode.Ignore
            };
            captionLbl.style.fontSize = 12f;
            captionLbl.style.letterSpacing = 1.2f;
            captionLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            captionLbl.style.unityTextAlign = TextAnchor.MiddleCenter;
            captionLbl.style.color = active ? CosmicTheme.Hex(0xFFE7A4) : new Color(0.88f, 0.96f, 1.00f, 1f);
            captionLbl.style.textShadow = new TextShadow
            {
                offset = new Vector2(0f, 1f),
                blurRadius = 3f,
                color = new Color(0f, 0f, 0f, 0.85f)
            };
            captionPill.Add(captionLbl);

            tileBtn.Add(artFrame);
            tileBtn.Add(captionPill);

            tileBtn.RegisterCallback<PointerEnterEvent>(_ =>
            {
                SetBorderColor(artFrame.style, active ? CosmicTheme.Hex(0xFFE9A8) : hoverBorder);
                SetBorderWidth(artFrame.style, 2.2f);
                SetBorderColor(captionPill.style, active ? CosmicTheme.Hex(0xFFE9A8) : hoverBorder);
                captionPill.style.backgroundColor = active
                    ? new Color(0.19f, 0.14f, 0.045f, 0.98f)
                    : new Color(0.045f, 0.11f, 0.22f, 0.96f);
                captionLbl.style.color = active ? Color.white : CosmicTheme.Hex(0xB8F8FF);
            });
            tileBtn.RegisterCallback<PointerLeaveEvent>(_ =>
            {
                SetBorderColor(artFrame.style, active ? activeBorder : idleBorder);
                SetBorderWidth(artFrame.style, active ? 2.2f : 1.7f);
                SetBorderColor(captionPill.style, active
                    ? new Color(CosmicTheme.Gold.r, CosmicTheme.Gold.g, CosmicTheme.Gold.b, 0.92f)
                    : new Color(0.32f, 0.78f, 1.00f, 0.62f));
                captionPill.style.backgroundColor = active ? activePillBg : idlePillBg;
                captionLbl.style.color = active ? CosmicTheme.Hex(0xFFE7A4) : new Color(0.88f, 0.96f, 1.00f, 1f);
            });
            tileBtn.RegisterCallback<ClickEvent>(evt =>
            {
                evt.StopPropagation();
                _equipShowGemsSubView = !_equipShowGemsSubView;
                if (_equipShowGemsSubView)
                {
                    _equipSlotDrawerOpen = false;
                    _equipFilterBySlot = false;
                }
                RefreshActiveTabContent();
            });

            _equipGemsDockHost.Add(tileBtn);
        }

        private void SyncRightSideEquipPickerOverlay()
        {
            if (_rightHeroContainer == null) return;

            if (_equipSidePickerHost == null || _equipSidePickerHost.parent != _rightHeroContainer)
            {
                _equipSidePickerHost = new VisualElement { name = "equip_side_picker_overlay" };
                _equipSidePickerHost.style.position = Position.Absolute;
                _equipSidePickerHost.style.left = 0;
                _equipSidePickerHost.style.top = 0;
                _equipSidePickerHost.style.right = 0;
                _equipSidePickerHost.style.bottom = 0;
                _equipSidePickerHost.style.paddingLeft = 14;
                _equipSidePickerHost.style.paddingRight = 18;
                _equipSidePickerHost.style.paddingTop = 18;
                _equipSidePickerHost.style.paddingBottom = 18;
                _equipSidePickerHost.style.justifyContent = Justify.Center;
                _equipSidePickerHost.style.alignItems = Align.FlexStart;
                _equipSidePickerHost.style.backgroundColor = new Color(0.01f, 0.02f, 0.05f, 0.42f);
                _equipSidePickerHost.RegisterCallback<PointerDownEvent>(evt =>
                {
                    if (evt.target == _equipSidePickerHost)
                    {
                        evt.StopPropagation();
                        CloseRightSideEquipPicker();
                    }
                });
                _rightHeroContainer.Add(_equipSidePickerHost);
            }

            _equipSidePickerHost.Clear();
            bool shouldShow = _activeTab == CharacterModalTab.Equipment && _equipSlotDrawerOpen && !_equipShowGemsSubView;
            _equipSidePickerHost.style.display = shouldShow ? DisplayStyle.Flex : DisplayStyle.None;
            if (!shouldShow) return;

            _equipSidePickerHost.Add(BuildInlineSlotBagDrawer());
            _equipSidePickerHost.BringToFront();
        }

        private VisualElement BuildInlineSlotBagDrawer()
        {
            var drawer = CreateReadableDarkBox("equip_contextual_inventory");
            drawer.style.width = 468;
            drawer.style.maxWidth = Length.Percent(96);
            drawer.style.maxHeight = Length.Percent(90);
            drawer.style.paddingTop = 12;
            drawer.style.paddingBottom = 12;
            drawer.style.paddingLeft = 14;
            drawer.style.paddingRight = 14;
            drawer.style.backgroundColor = new Color(0.020f, 0.036f, 0.082f, 0.96f);
            SetBorderWidth(drawer.style, 1.6f);
            SetBorderColor(drawer.style, new Color(0.36f, 0.86f, 1.00f, 0.82f));
            SetBorderRadius(drawer.style, 10f);

            var hdr = new VisualElement();
            hdr.style.flexDirection = FlexDirection.Row;
            hdr.style.justifyContent = Justify.SpaceBetween;
            hdr.style.alignItems = Align.Center;
            hdr.style.marginBottom = 10;

            string slotName = EquipmentManager.GetSlotDisplayName(_selectedEquipSlot);
            var title = new Label($"EQUIPAR · {slotName.ToUpperInvariant()}");
            title.style.fontSize = 13;
            title.style.unityFontStyleAndWeight = FontStyle.Bold;
            title.style.color = CosmicTheme.Cyan;

            var btnRow = new VisualElement();
            btnRow.style.flexDirection = FlexDirection.Row;
            btnRow.style.alignItems = Align.Center;

            string equippedId = _unit != null ? EquipmentManager.GetEquippedItemId(_unit, _selectedEquipSlot) : "";
            if (!string.IsNullOrEmpty(equippedId))
            {
                var unequipBtn = new Button(() => UnequipSlotWithOrbitalFeedback(_selectedEquipSlot)) { text = "DESEQUIPAR" };
                unequipBtn.style.height = 26;
                unequipBtn.style.fontSize = 10;
                unequipBtn.style.unityFontStyleAndWeight = FontStyle.Bold;
                unequipBtn.style.paddingLeft = 10; unequipBtn.style.paddingRight = 10;
                unequipBtn.style.marginRight = 6;
                unequipBtn.style.color = DeltaLossColor;
                unequipBtn.style.backgroundColor = new Color(0.24f, 0.06f, 0.09f, 0.94f);
                SetBorderWidth(unequipBtn.style, 1f);
                SetBorderColor(unequipBtn.style, new Color(0.95f, 0.36f, 0.42f, 0.78f));
                SetBorderRadius(unequipBtn.style, 5f);
                btnRow.Add(unequipBtn);
            }

            var closeDrawerBtn = new Button(CloseRightSideEquipPicker) { text = "✕" };
            closeDrawerBtn.style.width = 26;
            closeDrawerBtn.style.height = 26;
            closeDrawerBtn.style.fontSize = 12;
            closeDrawerBtn.style.unityFontStyleAndWeight = FontStyle.Bold;
            closeDrawerBtn.style.color = CosmicTheme.TextTitle;
            closeDrawerBtn.style.backgroundColor = new Color(0.06f, 0.10f, 0.19f, 0.94f);
            SetBorderWidth(closeDrawerBtn.style, 1f);
            SetBorderColor(closeDrawerBtn.style, EquipSubtleBorder);
            SetBorderRadius(closeDrawerBtn.style, 5f);
            btnRow.Add(closeDrawerBtn);

            hdr.Add(title);
            hdr.Add(btnRow);
            drawer.Add(hdr);

            // Exibe item atualmente equipado no topo para comparação prática
            if (!string.IsNullOrEmpty(equippedId))
            {
                var curDef = ItemCatalog.Get(equippedId);
                if (curDef != null)
                {
                    var curBox = new VisualElement();
                    curBox.style.flexDirection = FlexDirection.Row;
                    curBox.style.alignItems = Align.Center;
                    curBox.style.marginBottom = 10;
                    curBox.style.paddingTop = 6; curBox.style.paddingBottom = 6;
                    curBox.style.paddingLeft = 8; curBox.style.paddingRight = 8;
                    curBox.style.backgroundColor = new Color(0.11f, 0.09f, 0.04f, 0.82f);
                    SetBorderWidth(curBox.style, 1f);
                    SetBorderColor(curBox.style, new Color(0.94f, 0.78f, 0.36f, 0.65f));
                    SetBorderRadius(curBox.style, 6f);

                    curBox.Add(BuildMiniEquipIcon(equippedId, curDef, 42f));
                    var curInfo = new VisualElement();
                    curInfo.style.flexGrow = 1; curInfo.style.flexShrink = 1; curInfo.style.minWidth = 0;
                    int curEqLv = BlacksmithEnchantAndDismantleSystem.IsWeaponOrShield(curDef)
                        ? (ResolveSession()?.WeaponEnchants?.GetEnhanceLevel(equippedId) ?? 0)
                        : 0;
                    var curTag = new Label(curEqLv > 0 ? $"EQUIPADO: {curDef.Name} +{curEqLv}" : $"EQUIPADO: {curDef.Name}");
                    curTag.style.fontSize = 11.5f; curTag.style.unityFontStyleAndWeight = FontStyle.Bold;
                    curTag.style.color = CosmicTheme.Gold;
                    curTag.style.whiteSpace = WhiteSpace.NoWrap; curTag.style.overflow = Overflow.Hidden; curTag.style.textOverflow = TextOverflow.Ellipsis;
                    var curStats = new Label(BuildItemShortBonusText(curDef));
                    curStats.style.fontSize = 10; curStats.style.color = new Color(0.88f, 0.90f, 0.96f);
                    curStats.style.whiteSpace = WhiteSpace.Normal;
                    curInfo.Add(curTag); curInfo.Add(curStats);
                    var curMastery = WeaponMasteryXpBarView.Build(ResolveSession()?.WeaponEnchants, curDef, WeaponMasteryBarSize.Compact);
                    if (curMastery != null) curInfo.Add(curMastery);

                    var equipSess = ResolveSession();
                    if (equipSess != null && BlacksmithEnchantAndDismantleSystem.IsWeaponOrShield(curDef))
                    {
                        bool isMaxLv = curEqLv >= BlacksmithEnchantAndDismantleSystem.MaxEnhanceLevel;
                        int dustCost = isMaxLv ? 0 : BlacksmithEnchantAndDismantleSystem.GetCrystalDustCostToLevelUpWeapon(equipSess.WeaponEnchants, equippedId);
                        int haveDust = equipSess.CrystalDust;
                        bool canAffordDust = !isMaxLv && dustCost > 0 && haveDust >= dustCost;

                        string eqCapId = equippedId;
                        EquipmentSlot eqCapSlot = curDef.EquipSlot;
                        var lvlUpBtn = new Button(() =>
                        {
                            var res = equipSess.TryLevelUpWeaponWithCrystalDust(eqCapId);
                            if (res.Ok)
                            {
                                _feedback?.ShowToast(res.Message, CombatFeedbackStyle.AchievementToast, 2.4f);
                                TriggerPedestalEnergyPulse(eqCapSlot);
                                _heroStage?.RefreshEquippedLoadout(_unit);
                                NotifyUnitEquipmentChanged();
                                RefreshHeaderResourceIndicators();
                                RebuildLeftContent();
                            }
                            else
                            {
                                _feedback?.ShowToast(res.Message, CombatFeedbackStyle.NormalDamage, 2.2f);
                            }
                        })
                        {
                            name = "equip_btn_levelup_weapon_dust",
                            text = isMaxLv
                                ? $"★ ARMA NO NÍVEL MÁXIMO (+{BlacksmithEnchantAndDismantleSystem.MaxEnhanceLevel})"
                                : (canAffordDust
                                    ? $"✦ EVOLUIR PARA +{curEqLv + 1} · {dustCost:N0} PÓ DE ESTRELA"
                                    : $"✦ EVOLUIR PARA +{curEqLv + 1} · {haveDust:N0}/{dustCost:N0} PÓ DE ESTRELA")
                        };
                        lvlUpBtn.style.marginTop = 6;
                        lvlUpBtn.style.height = 30;
                        lvlUpBtn.style.fontSize = 11f;
                        lvlUpBtn.style.unityFontStyleAndWeight = FontStyle.Bold;
                        lvlUpBtn.style.color = canAffordDust ? new Color(0.96f, 0.88f, 1.00f) : new Color(0.76f, 0.68f, 0.84f);
                        lvlUpBtn.style.backgroundColor = canAffordDust ? new Color(0.28f, 0.12f, 0.48f, 0.94f) : new Color(0.11f, 0.08f, 0.18f, 0.88f);
                        SetBorderWidth(lvlUpBtn.style, 1.3f);
                        SetBorderColor(lvlUpBtn.style, canAffordDust ? CosmicTheme.Hex(0xC27BFF) : new Color(0.45f, 0.34f, 0.58f, 0.72f));
                        SetBorderRadius(lvlUpBtn.style, 6f);
                        lvlUpBtn.SetEnabled(!isMaxLv);
                        curInfo.Add(lvlUpBtn);
                    }

                    curBox.Add(curInfo);
                    drawer.Add(curBox);
                }
            }

            var candidates = CollectContextualEquippableItems();
            if (candidates.Count == 0)
            {
                var emptyLbl = new Label($"Nenhum item de {slotName} disponível na mochila.");
                emptyLbl.style.fontSize = 12;
                emptyLbl.style.color = CosmicTheme.TextMuted;
                emptyLbl.style.marginTop = 6;
                drawer.Add(emptyLbl);
                return drawer;
            }

            var subHint = new Label("Clique no item para equipar imediatamente:");
            subHint.style.fontSize = 10.5f;
            subHint.style.color = CosmicTheme.TextMuted;
            subHint.style.marginBottom = 6;
            drawer.Add(subHint);

            var scroll = new ScrollView(ScrollViewMode.Vertical);
            scroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            scroll.verticalScrollerVisibility = ScrollerVisibility.Auto;
            scroll.style.maxHeight = 420;

            var list = new VisualElement();
            list.style.flexDirection = FlexDirection.Column;

            for (int i = 0; i < candidates.Count; i++)
            {
                var (itemId, def, qty) = candidates[i];
                string capId = itemId;
                Color tierColor = GetTierHighlightColor(def.RarityTier);

                var card = new VisualElement { name = $"equip_bag_card_{itemId}" };
                card.style.flexDirection = FlexDirection.Row;
                card.style.alignItems = Align.Center;
                card.style.marginBottom = 6;
                card.style.paddingTop = 6; card.style.paddingBottom = 6;
                card.style.paddingLeft = 8; card.style.paddingRight = 10;
                card.style.backgroundColor = EquipCardDarkBg;
                SetBorderWidth(card.style, 1.2f);
                SetBorderColor(card.style, def.RarityTier >= EquipmentRarityTier.Legendary ? tierColor : EquipSubtleBorder);
                SetBorderRadius(card.style, 7f);

                card.Add(BuildMiniEquipIcon(itemId, def, 44f));

                var info = new VisualElement();
                info.style.flexGrow = 1; info.style.flexShrink = 1; info.style.minWidth = 0;
                int candLv = BlacksmithEnchantAndDismantleSystem.IsWeaponOrShield(def)
                    ? (ResolveSession()?.WeaponEnchants?.GetEnhanceLevel(itemId) ?? 0)
                    : 0;
                string candTitle = candLv > 0 ? $"{def.Name} +{candLv}" : def.Name;
                var nLbl = new Label(qty > 1 ? $"{candTitle} x{qty}" : candTitle);
                nLbl.style.fontSize = 12; nLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
                nLbl.style.color = def.RarityTier >= EquipmentRarityTier.Legendary ? tierColor : CosmicTheme.TextTitle;
                nLbl.style.whiteSpace = WhiteSpace.Normal;   // nome completo (quebra em 2 linhas) em vez de reticências; o card tem altura automática
                var sLbl = new Label(BuildItemShortBonusText(def));
                sLbl.style.fontSize = 10; sLbl.style.color = new Color(0.72f, 0.88f, 0.98f);
                sLbl.style.whiteSpace = WhiteSpace.Normal;
                info.Add(nLbl); info.Add(sLbl);
                var candMastery = WeaponMasteryXpBarView.Build(ResolveSession()?.WeaponEnchants, def, WeaponMasteryBarSize.Compact);
                if (candMastery != null) info.Add(candMastery);
                card.Add(info);

                var eqBadge = new Label("EQUIPAR") { pickingMode = PickingMode.Ignore };
                eqBadge.style.fontSize = 10;
                eqBadge.style.unityFontStyleAndWeight = FontStyle.Bold;
                eqBadge.style.color = CosmicTheme.Cyan;
                eqBadge.style.marginLeft = 8;
                eqBadge.style.flexShrink = 0;
                card.Add(eqBadge);

                card.RegisterCallback<PointerEnterEvent>(evt =>
                {
                    _hoveredEquipCandidateId = capId;
                    SetBorderColor(card.style, CosmicTheme.Cyan);
                    card.style.backgroundColor = new Color(0.06f, 0.14f, 0.24f, 0.95f);
                    RefreshEquipmentLivePreview();
                    if (def != null && !IsItemContextMenuOpen)
                        ShowHoverComparisonTooltip(def, qty, evt.position);
                });
                card.RegisterCallback<PointerMoveEvent>(evt =>
                {
                    if (_hoverCompareTooltip != null && _hoverCompareTooltip.style.display == DisplayStyle.Flex)
                        PositionHoverTooltip(evt.position);
                });
                card.RegisterCallback<PointerLeaveEvent>(_ =>
                {
                    if (string.Equals(_hoveredEquipCandidateId, capId, StringComparison.OrdinalIgnoreCase))
                        _hoveredEquipCandidateId = "";
                    SetBorderColor(card.style, def.RarityTier >= EquipmentRarityTier.Legendary ? tierColor : EquipSubtleBorder);
                    card.style.backgroundColor = EquipCardDarkBg;
                    RefreshEquipmentLivePreview();
                    HideHoverComparisonTooltip();
                });
                card.RegisterCallback<PointerDownEvent>(evt =>
                {
                    HideHoverComparisonTooltip();
                    if (evt.button == 0 || evt.button == 1)
                    {
                        evt.StopPropagation();
                        EquipItemWithOrbitalFeedback(capId);
                    }
                });

                list.Add(card);
            }

            scroll.Add(list);
            drawer.Add(scroll);
            return drawer;
        }

        private VisualElement BuildCompactSetAndResistancesFooter()
        {
            var bar = new VisualElement { name = "equip_resistances_footer" };
            bar.style.flexDirection = FlexDirection.Column;
            bar.style.flexShrink = 0;
            bar.style.marginTop = 5;
            bar.style.paddingTop = 6;
            bar.style.paddingBottom = 5;
            bar.style.paddingLeft = 9;
            bar.style.paddingRight = 9;
            bar.style.backgroundColor = new Color(0.020f, 0.036f, 0.082f, 0.90f);
            SetBorderWidth(bar.style, 1f);
            SetBorderColor(bar.style, new Color(0.28f, 0.56f, 0.86f, 0.38f));
            SetBorderRadius(bar.style, 7f);

            // 1. PAINEL AAA DE CONJUNTOS DE ARMADURA (5 gemas + pílulas 2p/3p/5p + expansor de detalhes + multi-set)
            _equipSetPanelHost = new VisualElement { name = "equip_set_bonus_panel" };
            _equipSetPanelHost.style.flexDirection = FlexDirection.Column;
            _equipSetPanelHost.style.marginBottom = 5;
            bar.Add(_equipSetPanelHost);

            // 2. LINHA DE RESISTÊNCIAS ELEMENTAIS
            var resRow = new VisualElement { pickingMode = PickingMode.Ignore };
            resRow.style.flexDirection = FlexDirection.Row;
            resRow.style.flexWrap = Wrap.Wrap;
            resRow.style.alignItems = Align.Center;
            resRow.style.justifyContent = Justify.SpaceBetween;
            resRow.style.borderTopWidth = 1f;
            resRow.style.borderTopColor = new Color(0.26f, 0.52f, 0.80f, 0.22f);
            resRow.style.paddingTop = 4;

            var resTitle = new Label("RESISTÊNCIAS") { pickingMode = PickingMode.Ignore };
            resTitle.style.fontSize = 9.5f;
            resTitle.style.unityFontStyleAndWeight = FontStyle.Bold;
            resTitle.style.color = new Color(0.56f, 0.76f, 0.94f, 0.88f);
            resTitle.style.marginRight = 8;
            resRow.Add(resTitle);

            _equipResistancesHost = new VisualElement { name = "equip_resistances_pills" };
            _equipResistancesHost.style.flexDirection = FlexDirection.Row;
            _equipResistancesHost.style.flexWrap = Wrap.Wrap;
            _equipResistancesHost.style.alignItems = Align.Center;
            resRow.Add(_equipResistancesHost);

            bar.Add(resRow);
            RebuildEquipmentSetPanel(_equipSetPanelHost, null);
            return bar;
        }

        private void RebuildEquipmentSetPanel(VisualElement host, ItemDefinition hoveredCandidate)
        {
            if (host == null) return;
            host.Clear();

            var setInfo = EvaluateEquippedSetProgress(_unit);
            var candidatePreview = hoveredCandidate != null ? ArmorSetEvaluator.BuildCandidatePreview(_unit, hoveredCandidate) : null;

            bool anyBonusActive = setInfo.TwoPieceActive || (setInfo.AllSets != null && setInfo.AllSets.Exists(s => s.TwoPieceActive));
            bool previewImproves = candidatePreview != null && candidatePreview.ProjectedPieces > candidatePreview.CurrentPieces;

            // --- Cabeçalho clicável do Conjunto ---
            var headerBtn = new VisualElement { name = "equip_set_header_row" };
            headerBtn.style.flexDirection = FlexDirection.Row;
            headerBtn.style.flexWrap = Wrap.Wrap;
            headerBtn.style.alignItems = Align.Center;
            headerBtn.style.justifyContent = Justify.SpaceBetween;
            headerBtn.style.paddingTop = 2;
            headerBtn.style.paddingBottom = 2;
            headerBtn.RegisterCallback<PointerDownEvent>(evt =>
            {
                if (evt.button != 0) return;
                _equipSetPanelExpanded = !_equipSetPanelExpanded;
                RebuildEquipmentSetPanel(host, hoveredCandidate);
                evt.StopPropagation();
            });

            var titleWrap = new VisualElement { pickingMode = PickingMode.Ignore };
            titleWrap.style.flexDirection = FlexDirection.Row;
            titleWrap.style.alignItems = Align.Center;
            titleWrap.style.flexShrink = 1;

            string displayName = candidatePreview != null ? candidatePreview.SetName : setInfo.SetName;
            string archetype = candidatePreview != null ? candidatePreview.ArchetypeLabelPt : setInfo.ArchetypeLabel;
            int curP = candidatePreview != null ? candidatePreview.CurrentPieces : setInfo.EquippedPieces;
            int projP = candidatePreview != null ? candidatePreview.ProjectedPieces : curP;
            int totP = setInfo.TotalPieces;
            string countText = (candidatePreview != null && projP != curP)
                ? $"({curP}/{totP} → {projP}/{totP})"
                : $"({curP}/{totP})";

            var titleLbl = new Label($"◆ {displayName} · {archetype} {countText}") { name = "equip_set_title_label", pickingMode = PickingMode.Ignore };
            titleLbl.style.fontSize = 10.5f;
            titleLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            titleLbl.style.color = previewImproves
                ? DeltaGainColor
                : (anyBonusActive ? CosmicTheme.Gold : new Color(0.70f, 0.82f, 0.94f, 0.92f));
            titleLbl.style.marginRight = 8;
            titleWrap.Add(titleLbl);

            // 5 gemas luminosas dos espaços (Cabeça / Peitoral / Luvas / Pernas / Botas)
            var pipsRow = new VisualElement { name = "equip_set_slot_pips", pickingMode = PickingMode.Ignore };
            pipsRow.style.flexDirection = FlexDirection.Row;
            pipsRow.style.alignItems = Align.Center;
            pipsRow.style.marginRight = 8;

            var slotsToShow = candidatePreview != null ? candidatePreview.Slots : setInfo.Slots;
            if (slotsToShow != null)
            {
                for (int i = 0; i < slotsToShow.Length; i++)
                {
                    var sl = slotsToShow[i];
                    var pip = new VisualElement { name = $"equip_set_pip_{sl.Slot}", pickingMode = PickingMode.Ignore };
                    pip.style.width = 9;
                    pip.style.height = 9;
                    pip.style.marginRight = 3;
                    SetBorderRadius(pip.style, 2f);
                    SetBorderWidth(pip.style, 1f);
                    if (sl.IsCandidateSlot && !sl.IsEquippedInSet)
                    {
                        pip.style.backgroundColor = DeltaGainColor;
                        SetBorderColor(pip.style, new Color(0.75f, 1.00f, 0.88f, 1f));
                    }
                    else if (sl.IsEquippedInSet)
                    {
                        pip.style.backgroundColor = anyBonusActive ? CosmicTheme.Gold : new Color(0.36f, 0.86f, 1.00f, 0.95f);
                        SetBorderColor(pip.style, new Color(1.00f, 0.94f, 0.70f, 0.95f));
                    }
                    else
                    {
                        pip.style.backgroundColor = new Color(0.09f, 0.14f, 0.24f, 0.85f);
                        SetBorderColor(pip.style, new Color(0.30f, 0.46f, 0.66f, 0.45f));
                    }
                    pipsRow.Add(pip);
                }
            }
            titleWrap.Add(pipsRow);
            headerBtn.Add(titleWrap);

            // Pílulas de patamar (2p) (3p) (5p) + seta de expansão
            var milestonesRow = new VisualElement { name = "equip_set_milestone_pills", pickingMode = PickingMode.Ignore };
            milestonesRow.style.flexDirection = FlexDirection.Row;
            milestonesRow.style.alignItems = Align.Center;

            AddSetMilestonePill(milestonesRow, "2p",
                candidatePreview != null ? candidatePreview.TwoPieceState : (setInfo.TwoPieceActive ? ArmorSetThresholdPreviewState.Active : ArmorSetThresholdPreviewState.Inactive));
            AddSetMilestonePill(milestonesRow, "3p",
                candidatePreview != null ? candidatePreview.ThreePieceState : (setInfo.ThreePieceActive ? ArmorSetThresholdPreviewState.Active : ArmorSetThresholdPreviewState.Inactive));
            AddSetMilestonePill(milestonesRow, "5p",
                candidatePreview != null ? candidatePreview.FivePieceState : (setInfo.FivePieceActive ? ArmorSetThresholdPreviewState.Active : ArmorSetThresholdPreviewState.Inactive));

            var toggleLbl = new Label(_equipSetPanelExpanded ? "▾" : "▸") { name = "equip_set_expand_arrow", pickingMode = PickingMode.Ignore };
            toggleLbl.style.fontSize = 11f;
            toggleLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            toggleLbl.style.color = new Color(0.62f, 0.84f, 1.00f, 0.92f);
            toggleLbl.style.marginLeft = 5;
            milestonesRow.Add(toggleLbl);

            headerBtn.Add(milestonesRow);
            headerBtn.tooltip = $"(2 peças): {setInfo.TwoPieceBonus}\n(3 peças): {setInfo.ThreePieceBonus}\n(5 peças): {setInfo.FivePieceBonus}";
            host.Add(headerBtn);

            // --- Resumo compacto do próximo / ativo patamar (sempre visível em 1 linha) ---
            string activeLine;
            Color activeCol;
            if (candidatePreview != null)
            {
                if (candidatePreview.FivePieceState == ArmorSetThresholdPreviewState.WillActivate)
                {
                    activeLine = $"▲ ATIVA (5 peças): {candidatePreview.FivePiece.SummaryPt}";
                    activeCol = DeltaGainColor;
                }
                else if (candidatePreview.ThreePieceState == ArmorSetThresholdPreviewState.WillActivate)
                {
                    activeLine = $"▲ ATIVA (3 peças): {candidatePreview.ThreePiece.SummaryPt}";
                    activeCol = DeltaGainColor;
                }
                else if (candidatePreview.TwoPieceState == ArmorSetThresholdPreviewState.WillActivate)
                {
                    activeLine = $"▲ ATIVA (2 peças): {candidatePreview.TwoPiece.SummaryPt}";
                    activeCol = DeltaGainColor;
                }
                else if (candidatePreview.LostOtherSetNotes.Count > 0)
                {
                    activeLine = candidatePreview.LostOtherSetNotes[0];
                    activeCol = DeltaLossColor;
                }
                else
                {
                    activeLine = $"(2 peças): {candidatePreview.TwoPiece.SummaryPt}";
                    activeCol = candidatePreview.CurrentPieces >= 2 ? CosmicTheme.Gold : new Color(0.62f, 0.74f, 0.86f, 0.88f);
                }
            }
            else if (setInfo.FivePieceActive)
            {
                activeLine = $"★ COMPLETO (5 peças): {setInfo.FivePieceBonus}";
                activeCol = CosmicTheme.Gold;
            }
            else if (setInfo.ThreePieceActive)
            {
                activeLine = $"✓ (3 peças): {setInfo.ThreePieceBonus}";
                activeCol = CosmicTheme.Gold;
            }
            else if (setInfo.TwoPieceActive)
            {
                activeLine = $"✓ (2 peças): {setInfo.TwoPieceBonus}";
                activeCol = CosmicTheme.Gold;
            }
            else
            {
                activeLine = $"○ (2 peças): {setInfo.TwoPieceBonus}";
                activeCol = new Color(0.58f, 0.70f, 0.84f, 0.84f);
            }

            var summaryLbl = new Label(activeLine) { name = "equip_set_active_summary", pickingMode = PickingMode.Ignore };
            summaryLbl.style.fontSize = 9.5f;
            summaryLbl.style.color = activeCol;
            summaryLbl.style.whiteSpace = WhiteSpace.Normal;
            summaryLbl.style.marginTop = 2;
            host.Add(summaryLbl);

            // --- Inspetor expandido de Conjuntos (todas as 5 peças + 2p/3p/5p + multi-set) ---
            if (_equipSetPanelExpanded)
            {
                var inspector = new VisualElement { name = "equip_set_inspector_body" };
                inspector.style.flexDirection = FlexDirection.Column;
                inspector.style.marginTop = 5;
                inspector.style.paddingTop = 6;
                inspector.style.paddingBottom = 5;
                inspector.style.paddingLeft = 8;
                inspector.style.paddingRight = 8;
                inspector.style.backgroundColor = new Color(0.015f, 0.028f, 0.068f, 0.94f);
                SetBorderWidth(inspector.style, 1f);
                SetBorderColor(inspector.style, new Color(0.95f, 0.78f, 0.34f, 0.36f));
                SetBorderRadius(inspector.style, 6f);

                if (setInfo.AllSets != null && setInfo.AllSets.Count > 0)
                {
                    for (int s = 0; s < setInfo.AllSets.Count; s++)
                    {
                        var st = setInfo.AllSets[s];
                        if (s > 0)
                        {
                            var sep = new VisualElement { pickingMode = PickingMode.Ignore };
                            sep.style.height = 1;
                            sep.style.marginTop = 5;
                            sep.style.marginBottom = 5;
                            sep.style.backgroundColor = new Color(0.32f, 0.60f, 0.88f, 0.25f);
                            inspector.Add(sep);
                        }

                        var stHead = new Label($"◆ {st.SetName} · {st.ArchetypeLabelPt} ({st.EquippedPieces}/{st.TotalPieces})") { pickingMode = PickingMode.Ignore };
                        stHead.style.fontSize = 10f;
                        stHead.style.unityFontStyleAndWeight = FontStyle.Bold;
                        stHead.style.color = st.TwoPieceActive ? CosmicTheme.Gold : new Color(0.74f, 0.86f, 0.98f, 0.95f);
                        stHead.style.marginBottom = 3;
                        inspector.Add(stHead);

                        // Chips dos 5 espaços (Cabeça / Peitoral / Luvas / Pernas / Botas)
                        var slotChips = new VisualElement { pickingMode = PickingMode.Ignore };
                        slotChips.style.flexDirection = FlexDirection.Row;
                        slotChips.style.flexWrap = Wrap.Wrap;
                        slotChips.style.marginBottom = 4;
                        for (int k = 0; k < st.Slots.Length; k++)
                        {
                            var sl = st.Slots[k];
                            var chip = new Label(sl.IsEquippedInSet ? $"✓ {sl.SlotShortNamePt}" : $"○ {sl.SlotShortNamePt}") { pickingMode = PickingMode.Ignore };
                            chip.style.fontSize = 9f;
                            chip.style.unityFontStyleAndWeight = sl.IsEquippedInSet ? FontStyle.Bold : FontStyle.Normal;
                            chip.style.color = sl.IsEquippedInSet ? new Color(0.46f, 0.96f, 0.76f, 0.98f) : new Color(0.50f, 0.60f, 0.74f, 0.78f);
                            chip.style.marginRight = 6;
                            chip.style.marginBottom = 2;
                            slotChips.Add(chip);
                        }
                        inspector.Add(slotChips);

                        AddExpandedThresholdLine(inspector, 2, st.TwoPiece.SummaryPt, st.TwoPieceActive);
                        AddExpandedThresholdLine(inspector, 3, st.ThreePiece.SummaryPt, st.ThreePieceActive);
                        AddExpandedThresholdLine(inspector, 5, st.FivePiece.SummaryPt, st.FivePieceActive);
                    }
                }
                else
                {
                    AddExpandedThresholdLine(inspector, 2, setInfo.TwoPieceBonus, false);
                    AddExpandedThresholdLine(inspector, 3, setInfo.ThreePieceBonus, false);
                    AddExpandedThresholdLine(inspector, 5, setInfo.FivePieceBonus, false);
                }

                host.Add(inspector);
            }
        }

        private static void AddSetMilestonePill(VisualElement parent, string tag, ArmorSetThresholdPreviewState state)
        {
            var pill = new VisualElement { pickingMode = PickingMode.Ignore };
            pill.style.paddingLeft = 5;
            pill.style.paddingRight = 5;
            pill.style.paddingTop = 1;
            pill.style.paddingBottom = 1;
            pill.style.marginLeft = 3;
            SetBorderRadius(pill.style, 4f);
            SetBorderWidth(pill.style, 1f);

            Color textCol;
            if (state == ArmorSetThresholdPreviewState.WillActivate)
            {
                pill.style.backgroundColor = new Color(0.06f, 0.26f, 0.16f, 0.94f);
                SetBorderColor(pill.style, DeltaGainColor);
                textCol = DeltaGainColor;
            }
            else if (state == ArmorSetThresholdPreviewState.Active)
            {
                pill.style.backgroundColor = new Color(0.22f, 0.16f, 0.04f, 0.94f);
                SetBorderColor(pill.style, CosmicTheme.Gold);
                textCol = CosmicTheme.Gold;
            }
            else if (state == ArmorSetThresholdPreviewState.WillDeactivate)
            {
                pill.style.backgroundColor = new Color(0.26f, 0.06f, 0.08f, 0.94f);
                SetBorderColor(pill.style, DeltaLossColor);
                textCol = DeltaLossColor;
            }
            else
            {
                pill.style.backgroundColor = new Color(0.05f, 0.08f, 0.15f, 0.85f);
                SetBorderColor(pill.style, new Color(0.28f, 0.42f, 0.62f, 0.38f));
                textCol = new Color(0.50f, 0.62f, 0.76f, 0.78f);
            }

            var lbl = new Label(tag) { pickingMode = PickingMode.Ignore };
            lbl.style.fontSize = 9f;
            lbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            lbl.style.color = textCol;
            pill.Add(lbl);
            parent.Add(pill);
        }

        private static void AddExpandedThresholdLine(VisualElement parent, int requiredPieces, string summaryPt, bool active)
        {
            var lbl = new Label($"{(active ? "✓" : "○")} ({requiredPieces} peças): {summaryPt}") { pickingMode = PickingMode.Ignore };
            lbl.style.fontSize = 9.5f;
            lbl.style.unityFontStyleAndWeight = active ? FontStyle.Bold : FontStyle.Normal;
            lbl.style.color = active ? new Color(0.98f, 0.86f, 0.42f, 1f) : new Color(0.56f, 0.66f, 0.78f, 0.82f);
            lbl.style.whiteSpace = WhiteSpace.Normal;
            lbl.style.marginBottom = 2;
            parent.Add(lbl);
        }

        private int CountEquippableBagMatchesForSlot(EquipmentSlot slot)
        {
            if (_inventory?.GridPlacements == null) return 0;
            int count = 0;
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < _inventory.GridPlacements.Count; i++)
            {
                var p = _inventory.GridPlacements[i];
                if (p == null || string.IsNullOrEmpty(p.ItemId) || p.Quantity <= 0) continue;
                if (!seen.Add(p.ItemId)) continue;
                var def = ItemCatalog.Get(p.ItemId);
                if (def != null && DoesItemMatchSlotFilter(def.EquipSlot, slot))
                    count++;
            }
            return count;
        }

        private List<(string itemId, ItemDefinition def, int qty)> CollectContextualEquippableItems()
        {
            var result = new List<(string, ItemDefinition, int)>();
            if (_inventory?.GridPlacements == null) return result;
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            for (int i = 0; i < _inventory.GridPlacements.Count; i++)
            {
                var p = _inventory.GridPlacements[i];
                if (p == null || string.IsNullOrEmpty(p.ItemId) || p.Quantity <= 0) continue;
                if (!seen.Add(p.ItemId)) continue;
                var def = ItemCatalog.Get(p.ItemId);
                if (def == null || def.EquipSlot == EquipmentSlot.None || def.EquipSlot == EquipmentSlot.Backpack) continue;
                if (_equipFilterBySlot && !DoesItemMatchSlotFilter(def.EquipSlot, _selectedEquipSlot)) continue;
                result.Add((p.ItemId, def, _inventory.GetCount(p.ItemId)));
            }
            return result;
        }

        private static bool DoesItemMatchSlotFilter(EquipmentSlot itemSlot, EquipmentSlot filterSlot)
        {
            if (itemSlot == filterSlot) return true;
            if ((filterSlot == EquipmentSlot.Ring || filterSlot == EquipmentSlot.Ring2)
                && (itemSlot == EquipmentSlot.Ring || itemSlot == EquipmentSlot.Ring2))
                return true;
            return false;
        }

        private void RefreshEquipmentLivePreview()
        {
            string activeCandidateId = !string.IsNullOrEmpty(_hoveredEquipCandidateId)
                ? _hoveredEquipCandidateId
                : _selectedEquipCandidateId;
            ItemDefinition candidateDef = !string.IsNullOrEmpty(activeCandidateId)
                ? ItemCatalog.Get(activeCandidateId)
                : null;

            var statLines = ComputeEquipPreviewStatLines(_unit, candidateDef, out int elemResistDelta);
            if (_equipStatsBarHost != null)
                RebuildEquipmentLiveStatsBar(_equipStatsBarHost, statLines);
            if (_equipSetPanelHost != null)
                RebuildEquipmentSetPanel(_equipSetPanelHost, candidateDef);
            if (_equipResistancesHost != null)
                RebuildEquipmentResistancesFooter(_equipResistancesHost, elemResistDelta);
        }

        private void RebuildEquipmentLiveStatsBar(VisualElement host, List<EquipmentProjectedStatLine> lines)
        {
            host.Clear();
            Color[] pillBorders =
            {
                new Color(0.88f, 0.34f, 0.42f, 0.65f), // HP
                new Color(0.30f, 0.72f, 0.98f, 0.65f), // MP
                new Color(0.92f, 0.44f, 0.36f, 0.65f), // ATQ
                new Color(0.46f, 0.62f, 0.98f, 0.65f), // MAG
                new Color(0.32f, 0.84f, 0.64f, 0.65f), // DEF
                new Color(0.92f, 0.76f, 0.34f, 0.65f)  // VEL
            };

            for (int i = 0; i < lines.Count; i++)
            {
                var st = lines[i];
                var pill = new VisualElement { name = $"equip_stat_pill_{st.Label.ToLowerInvariant()}" };
                pill.style.flexDirection = FlexDirection.Row;
                pill.style.alignItems = Align.Center;
                pill.style.marginRight = 6;
                pill.style.marginBottom = 3;
                pill.style.paddingLeft = 8;
                pill.style.paddingRight = 8;
                pill.style.paddingTop = 3;
                pill.style.paddingBottom = 3;
                pill.style.backgroundColor = new Color(0.032f, 0.052f, 0.105f, 0.90f);
                SetBorderWidth(pill.style, 1f);
                SetBorderColor(pill.style, st.Delta > 0
                    ? DeltaGainColor
                    : (st.Delta < 0 ? DeltaLossColor : pillBorders[i % pillBorders.Length]));
                SetBorderRadius(pill.style, 5f);

                string text;
                if (st.Delta != 0)
                    text = st.FormatDeltaText();
                else if (st.Label == "HP" && _unit != null)
                    text = $"HP {_unit.CurrentHp}/{_unit.MaxHp}";
                else if (st.Label == "MP" && _unit != null)
                    text = $"MP {_unit.CurrentMp}/{_unit.MaxMp}";
                else
                    text = $"{st.Label} {st.CurrentValue}";

                var lbl = new Label(text);
                lbl.style.fontSize = 11;
                lbl.style.unityFontStyleAndWeight = FontStyle.Bold;
                lbl.style.color = st.Delta > 0 ? DeltaGainColor : (st.Delta < 0 ? DeltaLossColor : CosmicTheme.TextTitle);
                pill.Add(lbl);
                host.Add(pill);
            }
        }

        private void RebuildEquipmentResistancesFooter(VisualElement host, int elemResistDeltaPct)
        {
            host.Clear();
            string deltaStr = elemResistDeltaPct > 0 ? $"+{elemResistDeltaPct}%" : (elemResistDeltaPct < 0 ? $"{elemResistDeltaPct}%" : null);
            bool hl = elemResistDeltaPct != 0;

            float fFire = _unit != null ? _unit.GetEffectiveElementalResistancePercent(ElementalResistanceSlot.Fire, includeEquipmentAllBonus: true) : 0f;
            float fIce = _unit != null ? _unit.GetEffectiveElementalResistancePercent(ElementalResistanceSlot.Ice, includeEquipmentAllBonus: true) : 0f;
            float fPoison = _unit != null ? _unit.GetEffectiveElementalResistancePercent(ElementalResistanceSlot.Poison, includeEquipmentAllBonus: true) : 0f;
            float fLightning = _unit != null ? _unit.GetEffectiveElementalResistancePercent(ElementalResistanceSlot.Lightning, includeEquipmentAllBonus: true) : 0f;
            float fCosmic = _unit != null ? _unit.GetEffectiveElementalResistancePercent(ElementalResistanceSlot.Cosmic, includeEquipmentAllBonus: true) : 0f;

            AddCosmicStatPill(host, StatMicroIconKind.Fire, ElementalColorPalette.ForResistance(ElementalResistanceSlot.Fire), "Fogo", FormatResistancePercent(fFire), deltaStr, hl);
            AddCosmicStatPill(host, StatMicroIconKind.Ice, ElementalColorPalette.ForResistance(ElementalResistanceSlot.Ice), "Gelo", FormatResistancePercent(fIce), deltaStr, hl);
            AddCosmicStatPill(host, StatMicroIconKind.Poison, ElementalColorPalette.ForResistance(ElementalResistanceSlot.Poison), "Veneno", FormatResistancePercent(fPoison), deltaStr, hl);
            AddCosmicStatPill(host, StatMicroIconKind.Lightning, ElementalColorPalette.ForResistance(ElementalResistanceSlot.Lightning), "Raio", FormatResistancePercent(fLightning), deltaStr, hl);
            AddCosmicStatPill(host, StatMicroIconKind.Cosmic, ElementalColorPalette.ForResistance(ElementalResistanceSlot.Cosmic), "Cósmico", FormatResistancePercent(fCosmic), deltaStr, hl);
        }

        // =========================================================================
        // AÇÕES DE EQUIPAR / DESEQUIPAR + PULSO NO PEDESTAL E REAÇÃO DO KAEL
        // =========================================================================
        private void EquipItemWithOrbitalFeedback(string itemId)
        {
            if (_unit == null || string.IsNullOrEmpty(itemId)) return;
            var def = ItemCatalog.Get(itemId);
            if (def == null) return;

            if (TryEquipItemWithStatBanner(itemId, out string msg))
            {
                _selectedEquipSlot = def.EquipSlot;
                _selectedEquipCandidateId = "";
                _hoveredEquipCandidateId = "";
                _equipSlotDrawerOpen = false;
                _equipFilterBySlot = false;
                _heroStage?.RefreshEquippedLoadout(_unit);
                RefreshActiveTabContent();
            }
            else if (!string.IsNullOrEmpty(msg))
            {
                _feedback?.ShowToast(msg, CombatFeedbackStyle.NormalDamage, 2.0f);
            }
        }

        private void UnequipSlotWithOrbitalFeedback(EquipmentSlot slot)
        {
            if (_unit == null) return;
            if (EquipmentManager.UnequipSlot(_unit, slot, _inventory, out string msg))
            {
                ResolveSession()?.SyncSquadWeaponMasteryBonuses();
                _selectedEquipCandidateId = "";
                _hoveredEquipCandidateId = "";
                _heroStage?.RefreshEquippedLoadout(_unit);
                NotifyUnitEquipmentChanged();
                TriggerPedestalEnergyPulse(slot);
                RefreshActiveTabContent();
            }
            else if (!string.IsNullOrEmpty(msg))
            {
                _feedback?.ShowToast(msg, CombatFeedbackStyle.NormalDamage, 2.0f);
            }
        }

        // =========================================================================
        // SUB-VISÃO DE GEMAS (ACESSADA PELO BOTÃO "✦ GEMAS" NO TOPO)
        // =========================================================================
        private void BuildGemsWorkshopSubView(VisualElement parent)
        {
            var scroll = new ScrollView(ScrollViewMode.Vertical) { name = "equip_gems_scroll" };
            scroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            scroll.verticalScrollerVisibility = ScrollerVisibility.Auto;
            scroll.style.flexGrow = 1;
            scroll.style.flexShrink = 1;
            scroll.style.minHeight = 0;

            var box = CreateReadableDarkBox("equip_gems_box");
            BuildGemSocketHostsSection(box); // engaste por item equipado (GemSockets.cs)
            int beforeBag = box.childCount;
            BuildDestinyCrystalBagSection(box); // Cristais do Destino na bolsa (GemSockets.cs)
            BuildGemInventoryAndFusionSection(box);
            // Sem gemas na bolsa a seção da bolsa não desenha nada: antes o painel ficava em branco sob o título "11 ESPAÇOS",
            // parecendo que os espaços tinham sumido ao voltar da aba de gemas. Mostra sempre um estado vazio explicativo
            // (abaixo da lista de encaixes, que sempre desenha o próprio título).
            if (box.childCount == beforeBag) box.Add(BuildGemsEmptyState());
            scroll.Add(box);
            parent.Add(scroll);
        }

        private VisualElement BuildGemsEmptyState()
        {
            var wrap = new VisualElement { name = "equip_gems_empty_state" };
            wrap.style.alignItems = Align.Center;
            wrap.style.justifyContent = Justify.Center;
            wrap.style.paddingTop = 28;
            wrap.style.paddingBottom = 28;
            wrap.style.paddingLeft = 18;
            wrap.style.paddingRight = 18;

            var glyph = CosmicUi.CosmicOurosIcon(52f, "equip_gems_empty_ouros");
            glyph.style.marginBottom = 8;
            wrap.Add(glyph);

            var title = new Label(GT("Nenhuma gema ou Cristal do Destino na bolsa", "No gems or Destiny Crystals in your bag"));
            title.name = "equip_gems_empty_title";
            title.style.fontSize = 16;
            title.style.unityFontStyleAndWeight = FontStyle.Bold;
            title.style.color = CosmicTheme.TextTitle;
            title.style.unityTextAlign = TextAnchor.MiddleCenter;
            title.style.marginBottom = 8;
            wrap.Add(title);

            var body = new Label(GT("Gemas e runas caem de monstros, baús e missões. Com 2 gemas iguais você combina 2→1 aqui e encaixa nos espaços dos seus equipamentos.\n◆ Os 7 Cristais do Destino são concedidos pela história e vão nos 7 encaixes do destino da Espada do Destino.",
                                    "Gems and runes drop from monsters, chests and quests. Combine 2 identical gems 2→1 here and set them into your equipment sockets.\n◆ The 7 Destiny Crystals are granted by the story and go into the Sword of Destiny's 7 Destiny sockets."));
            body.name = "equip_gems_empty_body";
            body.style.fontSize = 12.5f;
            body.style.whiteSpace = WhiteSpace.Normal;
            body.style.unityTextAlign = TextAnchor.MiddleCenter;
            body.style.color = new Color(0.80f, 0.90f, 0.98f, 1f);
            body.style.marginBottom = 10;
            wrap.Add(body);

            var hint = new Label(GT("Use ← VOLTAR AOS 11 ESPAÇOS para trocar equipamentos.", "Use ← BACK TO 11 SLOTS to swap equipment."));
            hint.style.fontSize = 11f;
            hint.style.unityTextAlign = TextAnchor.MiddleCenter;
            hint.style.color = new Color(0.45f, 0.94f, 1.00f, 1f);
            wrap.Add(hint);
            return wrap;
        }

        // =========================================================================
        // HELPERS VISUAIS & PAINTER2D (FIEL AO PRINT 1, SEM RISCOS DE RAIOS)
        // =========================================================================
        private static VisualElement CreateReadableDarkBox(string name)
        {
            var box = new VisualElement { name = name };
            box.style.backgroundColor = EquipPanelDarkBg;
            box.style.paddingTop = 8;
            box.style.paddingBottom = 8;
            box.style.paddingLeft = 10;
            box.style.paddingRight = 10;
            SetBorderWidth(box.style, 1f);
            SetBorderColor(box.style, EquipSubtleBorder);
            SetBorderRadius(box.style, 8f);
            return box;
        }

        private VisualElement BuildMiniEquipIcon(string itemId, ItemDefinition def, float size)
        {
            var box = new VisualElement();
            box.style.width = size;
            box.style.height = size;
            box.style.marginRight = 8;
            box.style.flexShrink = 0;
            box.style.backgroundColor = new Color(0.025f, 0.040f, 0.092f, 0.94f);
            box.style.justifyContent = Justify.Center;
            box.style.alignItems = Align.Center;
            SetBorderWidth(box.style, 1f);
            SetBorderColor(box.style, def != null && def.RarityTier >= EquipmentRarityTier.Legendary
                ? GetTierHighlightColor(def.RarityTier)
                : EquipSubtleBorder);
            SetBorderRadius(box.style, 6f);

            var tex = ResolveItemIconForHolder(itemId, _unit);
            if (tex != null)
            {
                var img = new VisualElement();
                img.style.width = size - 6f;
                img.style.height = size - 6f;
                img.style.backgroundImage = new StyleBackground(tex);
                img.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Contain);
                img.pickingMode = PickingMode.Ignore;
                box.Add(img);
            }
            return box;
        }

        private static Button CreateCompactEquipTabChip(string label, bool active, Action onClick)
        {
            var btn = new Button(onClick) { text = label };
            btn.style.height = 24;
            btn.style.paddingLeft = 10;
            btn.style.paddingRight = 10;
            btn.style.fontSize = 10;
            btn.style.unityFontStyleAndWeight = FontStyle.Bold;
            btn.style.color = active ? CosmicTheme.Gold : CosmicTheme.TextTitle;
            btn.style.backgroundColor = active
                ? new Color(0.14f, 0.14f, 0.05f, 0.94f)
                : new Color(0.045f, 0.075f, 0.155f, 0.90f);
            SetBorderWidth(btn.style, 1f);
            SetBorderColor(btn.style, active ? CosmicTheme.Gold : EquipSubtleBorder);
            SetBorderRadius(btn.style, 6f);
            return btn;
        }

        private static void PaintSubtleEquipmentSpaceBackdrop(Painter2D p, Rect r)
        {
            // Mantém o fundo limpo (sem círculos concêntricos atrás das 11 barras de equipamento).
        }

        private static void PaintWideEquipRowBackdrop(
            Painter2D p, Rect r, bool equipped, bool goldStyle, bool selected, bool hovered, bool hasCustomTex)
        {
            if (r.width < 16f || r.height < 10f) return;

            if (!hasCustomTex)
            {
                // Fundo base escuro 100% opaco (texto nunca sobre fundo translúcido)
                Color baseFill = equipped
                    ? (goldStyle ? new Color(0.10f, 0.16f, 0.24f, 1f) : new Color(0.06f, 0.16f, 0.28f, 1f))
                    : (hovered ? new Color(0.05f, 0.10f, 0.20f, 1f) : new Color(0.024f, 0.044f, 0.095f, 1f));
                p.fillColor = baseFill;
                p.BeginPath();
                p.MoveTo(new Vector2(6f, 0f));
                p.LineTo(new Vector2(r.width - 6f, 0f));
                p.LineTo(new Vector2(r.width, 6f));
                p.LineTo(new Vector2(r.width, r.height - 6f));
                p.LineTo(new Vector2(r.width - 6f, r.height));
                p.LineTo(new Vector2(6f, r.height));
                p.LineTo(new Vector2(0f, r.height - 6f));
                p.LineTo(new Vector2(0f, 6f));
                p.ClosePath();
                p.Fill();

                // Faixa de brilho interno suave nas linhas equipadas ou em hover (estilo Print 1, sem raios externos)
                if (equipped || selected || hovered)
                {
                    Color glowCol = goldStyle ? new Color(0.95f, 0.78f, 0.34f, 1f) : new Color(0.24f, 0.84f, 1.00f, 1f);
                    float peak = equipped ? 0.16f : (selected ? 0.13f : 0.08f);
                    p.fillColor = new Color(glowCol.r, glowCol.g, glowCol.b, peak * 0.48f);
                    p.BeginPath();
                    p.MoveTo(new Vector2(2f, 2f));
                    p.LineTo(new Vector2(r.width - 2f, 2f));
                    p.LineTo(new Vector2(r.width - 2f, r.height - 2f));
                    p.LineTo(new Vector2(2f, r.height - 2f));
                    p.ClosePath();
                    p.Fill();

                    // Linha de brilho sutil na base e topo interno
                    p.fillColor = new Color(glowCol.r, glowCol.g, glowCol.b, peak);
                    p.BeginPath();
                    p.MoveTo(new Vector2(12f, r.height - 4f));
                    p.LineTo(new Vector2(r.width - 12f, r.height - 4f));
                    p.LineTo(new Vector2(r.width - 12f, r.height - 1f));
                    p.LineTo(new Vector2(12f, r.height - 1f));
                    p.ClosePath();
                    p.Fill();
                }
            }

            // Quando a arte oficial Flow está aplicada, só pinta contorno extra se estiver selecionado ou em hover.
            if (hasCustomTex && !selected && !hovered) return;

            Color border = (selected || (equipped && goldStyle))
                ? new Color(0.94f, 0.78f, 0.36f, 0.94f)
                : (equipped
                    ? new Color(0.32f, 0.86f, 1.00f, 0.90f)
                    : (hovered ? new Color(0.42f, 0.86f, 1.00f, 0.72f) : new Color(0.26f, 0.50f, 0.76f, 0.38f)));

            p.lineWidth = (equipped || selected || hovered) ? 1.6f : 1.0f;
            p.strokeColor = border;
            p.BeginPath();
            p.MoveTo(new Vector2(7f, 1f));
            p.LineTo(new Vector2(r.width - 7f, 1f));
            p.LineTo(new Vector2(r.width - 1f, 7f));
            p.LineTo(new Vector2(r.width - 1f, r.height - 7f));
            p.LineTo(new Vector2(r.width - 7f, r.height - 1f));
            p.LineTo(new Vector2(7f, r.height - 1f));
            p.LineTo(new Vector2(1f, r.height - 7f));
            p.LineTo(new Vector2(1f, 7f));
            p.ClosePath();
            p.Stroke();
        }

        /// <summary>
        /// Silhuetas holográficas ciano centralizadas em cada uma das 11 linhas (fallback vetorial fiel ao Print 1
        /// até o diretor opcionalmente enviar os PNGs em Resources/Textures/UI/Equipment/silhouette_*.png).
        /// </summary>
        private static void PaintHolographicSlotSilhouette(Painter2D p, Rect r, EquipmentSlot slot, float opacity)
        {
            if (r.width <= 6f || r.height <= 6f) return;
            float w = r.width, h = r.height, cx = w * 0.5f, cy = h * 0.5f;
            Color cyan = new Color(0.36f, 0.88f, 1.00f, opacity);
            Color halo = new Color(0.22f, 0.78f, 1.00f, opacity * 0.28f);

            void DrawPath(bool isGlow)
            {
                p.lineCap = LineCap.Round;
                p.lineJoin = LineJoin.Round;
                p.lineWidth = isGlow ? 4.4f : 1.7f;
                p.strokeColor = isGlow ? halo : cyan;
                p.BeginPath();
                switch (slot)
                {
                    case EquipmentSlot.Weapon:
                        p.MoveTo(new Vector2(w * 0.22f, h * 0.80f)); p.LineTo(new Vector2(w * 0.80f, h * 0.20f));
                        p.MoveTo(new Vector2(w * 0.25f, h * 0.56f)); p.LineTo(new Vector2(w * 0.45f, h * 0.76f));
                        break;
                    case EquipmentSlot.Shield:
                        p.MoveTo(new Vector2(cx, h * 0.12f));
                        p.LineTo(new Vector2(w * 0.82f, h * 0.26f));
                        p.LineTo(new Vector2(w * 0.74f, h * 0.66f));
                        p.LineTo(new Vector2(cx, h * 0.88f));
                        p.LineTo(new Vector2(w * 0.26f, h * 0.66f));
                        p.LineTo(new Vector2(w * 0.18f, h * 0.26f));
                        p.ClosePath();
                        break;
                    case EquipmentSlot.Armor:
                        p.MoveTo(new Vector2(w * 0.30f, h * 0.16f)); p.LineTo(new Vector2(w * 0.70f, h * 0.16f));
                        p.LineTo(new Vector2(w * 0.86f, h * 0.38f)); p.LineTo(new Vector2(w * 0.72f, h * 0.48f));
                        p.LineTo(new Vector2(w * 0.68f, h * 0.86f)); p.LineTo(new Vector2(w * 0.32f, h * 0.86f));
                        p.LineTo(new Vector2(w * 0.28f, h * 0.48f)); p.LineTo(new Vector2(w * 0.14f, h * 0.38f));
                        p.ClosePath();
                        break;
                    case EquipmentSlot.Headpiece:
                        p.Arc(new Vector2(cx, h * 0.48f), w * 0.30f, 180f, 360f);
                        p.LineTo(new Vector2(w * 0.80f, h * 0.78f));
                        p.LineTo(new Vector2(w * 0.60f, h * 0.78f));
                        p.LineTo(new Vector2(cx, h * 0.58f));
                        p.LineTo(new Vector2(w * 0.40f, h * 0.78f));
                        p.LineTo(new Vector2(w * 0.20f, h * 0.78f));
                        p.ClosePath();
                        break;
                    case EquipmentSlot.Gloves:
                        // Par de luvas estilizadas
                        p.MoveTo(new Vector2(w * 0.24f, h * 0.82f)); p.LineTo(new Vector2(w * 0.20f, h * 0.42f));
                        p.LineTo(new Vector2(w * 0.36f, h * 0.22f)); p.LineTo(new Vector2(w * 0.46f, h * 0.46f));
                        p.LineTo(new Vector2(w * 0.42f, h * 0.82f)); p.ClosePath();
                        p.MoveTo(new Vector2(w * 0.58f, h * 0.82f)); p.LineTo(new Vector2(w * 0.54f, h * 0.46f));
                        p.LineTo(new Vector2(w * 0.64f, h * 0.22f)); p.LineTo(new Vector2(w * 0.80f, h * 0.42f));
                        p.LineTo(new Vector2(w * 0.76f, h * 0.82f)); p.ClosePath();
                        break;
                    case EquipmentSlot.LegShinKnee:
                        // Calças / Grevas
                        p.MoveTo(new Vector2(w * 0.26f, h * 0.16f)); p.LineTo(new Vector2(w * 0.74f, h * 0.16f));
                        p.LineTo(new Vector2(w * 0.76f, h * 0.86f)); p.LineTo(new Vector2(w * 0.56f, h * 0.86f));
                        p.LineTo(new Vector2(cx, h * 0.46f)); p.LineTo(new Vector2(w * 0.44f, h * 0.86f));
                        p.LineTo(new Vector2(w * 0.24f, h * 0.86f)); p.ClosePath();
                        break;
                    case EquipmentSlot.Feet:
                        // Par de botas
                        p.MoveTo(new Vector2(w * 0.24f, h * 0.20f)); p.LineTo(new Vector2(w * 0.42f, h * 0.20f));
                        p.LineTo(new Vector2(w * 0.42f, h * 0.68f)); p.LineTo(new Vector2(w * 0.52f, h * 0.82f));
                        p.LineTo(new Vector2(w * 0.20f, h * 0.82f)); p.ClosePath();
                        p.MoveTo(new Vector2(w * 0.58f, h * 0.20f)); p.LineTo(new Vector2(w * 0.76f, h * 0.20f));
                        p.LineTo(new Vector2(w * 0.80f, h * 0.82f)); p.LineTo(new Vector2(w * 0.52f, h * 0.82f));
                        p.LineTo(new Vector2(w * 0.58f, h * 0.68f)); p.ClosePath();
                        break;
                    case EquipmentSlot.Ring:
                    case EquipmentSlot.Ring2:
                        p.Arc(new Vector2(cx, cy + 3f), w * 0.27f, 0f, 360f);
                        p.MoveTo(new Vector2(cx - 5f, h * 0.24f));
                        p.LineTo(new Vector2(cx, h * 0.12f));
                        p.LineTo(new Vector2(cx + 5f, h * 0.24f));
                        p.ClosePath();
                        break;
                    case EquipmentSlot.Necklace:
                        p.Arc(new Vector2(cx, h * 0.34f), w * 0.28f, 15f, 165f);
                        p.MoveTo(new Vector2(cx, h * 0.60f)); p.LineTo(new Vector2(cx + 6f, h * 0.74f));
                        p.LineTo(new Vector2(cx, h * 0.88f)); p.LineTo(new Vector2(cx - 6f, h * 0.74f)); p.ClosePath();
                        break;
                    default: // Pet (silhueta de pata / companheiro)
                        p.Arc(new Vector2(cx, h * 0.64f), w * 0.18f, 0f, 360f);
                        p.Arc(new Vector2(w * 0.30f, h * 0.38f), w * 0.08f, 0f, 360f);
                        p.Arc(new Vector2(cx, h * 0.28f), w * 0.08f, 0f, 360f);
                        p.Arc(new Vector2(w * 0.70f, h * 0.38f), w * 0.08f, 0f, 360f);
                        break;
                }
                p.Stroke();
            }

            DrawPath(isGlow: true);
            DrawPath(isGlow: false);
        }

        private void PaintPedestalEquipEnergyPulse(MeshGenerationContext ctx, Rect rect)
        {
            float elapsed = Time.unscaledTime - _pedestalPulseStartTime;
            if (elapsed < 0f || elapsed >= PedestalPulseDurationSeconds || rect.width <= 8f || rect.height <= 8f)
                return;

            float t = elapsed / PedestalPulseDurationSeconds;
            float alpha = Mathf.Sin(t * Mathf.PI);
            var p = ctx.painter2D;
            p.lineCap = LineCap.Round;

            float cx = rect.width * 0.5f;
            float baseY = rect.height * 0.76f;
            float riseY = Mathf.Lerp(baseY, rect.height * 0.16f, t);

            float rx = rect.width * Mathf.Lerp(0.32f, 0.20f, t);
            float ry = rx * 0.26f;

            p.lineWidth = 6f;
            p.strokeColor = new Color(0.24f, 0.94f, 1.00f, alpha * 0.36f);
            PaintHorizontalRing(p, cx, riseY, rx, ry);

            p.lineWidth = 2.2f;
            p.strokeColor = new Color(1.00f, 0.86f, 0.42f, alpha * 0.92f);
            PaintHorizontalRing(p, cx, riseY, rx, ry);

            for (int i = -2; i <= 2; i++)
            {
                float x = cx + i * (rx * 0.36f);
                float y0 = baseY - (t * rect.height * 0.14f);
                float y1 = riseY - (12f + (2 - Mathf.Abs(i)) * 10f);
                p.lineWidth = 2.0f;
                p.strokeColor = new Color(0.35f, 0.95f, 1.00f, alpha * 0.62f);
                p.BeginPath();
                p.MoveTo(new Vector2(x, y0));
                p.LineTo(new Vector2(x, y1));
                p.Stroke();
            }
        }

        private static void PaintHorizontalRing(Painter2D p, float cx, float cy, float rx, float ry)
        {
            const int segs = 28;
            p.BeginPath();
            for (int i = 0; i <= segs; i++)
            {
                float a = (i / (float)segs) * Mathf.PI * 2f;
                var pt = new Vector2(cx + Mathf.Cos(a) * rx, cy + Mathf.Sin(a) * ry);
                if (i == 0) p.MoveTo(pt); else p.LineTo(pt);
            }
            p.ClosePath();
            p.Stroke();
        }
    }
}
