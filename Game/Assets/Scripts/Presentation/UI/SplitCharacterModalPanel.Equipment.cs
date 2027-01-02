using System;
using System.Collections.Generic;
using System.Text;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Presentation;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Localization;
using PlanetDiscover.Core.Story;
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
        private string _equipDrawerErrorMessage = "";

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

        private static readonly Color EquipPanelDarkBg = new Color(0f, 0f, 0f, 0.86f);
        private static readonly Color EquipCardDarkBg = new Color(0.024f, 0.024f, 0.024f, 0.84f);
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
            out int projectedElemResistDelta,
            EquipmentSlot forcedTargetSlot = EquipmentSlot.None)
        {
            projectedElemResistDelta = 0;
            var list = new List<EquipmentProjectedStatLine>(6);
            if (unit == null) return list;

            ItemDefinition currentDef = null;
            ItemDefinition extraRemovedDef = null;
            if (candidateDef != null && candidateDef.EquipSlot != EquipmentSlot.None)
            {
                EquipmentSlot effectiveSlot = forcedTargetSlot != EquipmentSlot.None
                    ? forcedTargetSlot
                    : candidateDef.EquipSlot;
                string curId = EquipmentManager.GetEquippedItemId(unit, effectiveSlot);
                string trimmedCurId = curId != null ? curId.Trim() : "";
                if (!string.IsNullOrEmpty(trimmedCurId) && !string.Equals(trimmedCurId, candidateDef.Id, StringComparison.OrdinalIgnoreCase))
                    currentDef = ResolveEquipCatalogItem(trimmedCurId);
                else if (string.Equals(trimmedCurId, candidateDef.Id, StringComparison.OrdinalIgnoreCase))
                    candidateDef = null;

                // Considera também eventual item removido na outra mão (arma 2M, escudo 2M ou arma secundária incompatível)
                if (candidateDef != null)
                {
                    if (effectiveSlot == EquipmentSlot.Weapon && !string.IsNullOrEmpty(unit.EquippedShieldOrOffhandId))
                    {
                        var offDef = ResolveEquipCatalogItem(unit.EquippedShieldOrOffhandId);
                        bool incompatibleOff = EquipmentManager.IsOneHandWeapon(offDef)
                            && (!EquipmentManager.IsOneHandWeapon(candidateDef)
                                || !EquipmentManager.AreDualWieldCompatible(candidateDef, offDef));
                        if (EquipmentManager.OccupiesBothHands(candidateDef) || EquipmentManager.OccupiesBothHands(offDef) || incompatibleOff)
                            extraRemovedDef = offDef;
                    }
                    else if (effectiveSlot == EquipmentSlot.Shield && !string.IsNullOrEmpty(unit.EquippedWeaponId))
                    {
                        var mainDef = ResolveEquipCatalogItem(unit.EquippedWeaponId);
                        if (EquipmentManager.OccupiesBothHands(candidateDef) || EquipmentManager.OccupiesBothHands(mainDef))
                            extraRemovedDef = mainDef;
                    }
                }
            }

            var setDelta = ArmorSetEvaluator.ComputeProjectedBonusDelta(unit, candidateDef);

            int holderLevel = unit.Level;

            int remAtk = UniqueWeaponScalingSystem.ScaleIntBonus(currentDef, currentDef?.BonusAtk ?? 0, holderLevel)
                       + UniqueWeaponScalingSystem.ScaleIntBonus(extraRemovedDef, extraRemovedDef?.BonusAtk ?? 0, holderLevel);
            int remStr = UniqueWeaponScalingSystem.ScaleIntBonus(currentDef, currentDef?.BonusStr ?? 0, holderLevel)
                       + UniqueWeaponScalingSystem.ScaleIntBonus(extraRemovedDef, extraRemovedDef?.BonusStr ?? 0, holderLevel);
            int remMag = UniqueWeaponScalingSystem.ScaleIntBonus(currentDef, currentDef?.BonusMag ?? 0, holderLevel)
                       + UniqueWeaponScalingSystem.ScaleIntBonus(extraRemovedDef, extraRemovedDef?.BonusMag ?? 0, holderLevel);
            int remInt = UniqueWeaponScalingSystem.ScaleIntBonus(currentDef, currentDef?.BonusInt ?? 0, holderLevel)
                       + UniqueWeaponScalingSystem.ScaleIntBonus(extraRemovedDef, extraRemovedDef?.BonusInt ?? 0, holderLevel);
            int remDef = UniqueWeaponScalingSystem.ScaleIntBonus(currentDef, currentDef?.BonusDef ?? 0, holderLevel)
                       + UniqueWeaponScalingSystem.ScaleIntBonus(extraRemovedDef, extraRemovedDef?.BonusDef ?? 0, holderLevel);
            int remSta = UniqueWeaponScalingSystem.ScaleIntBonus(currentDef, currentDef?.BonusSta ?? 0, holderLevel)
                       + UniqueWeaponScalingSystem.ScaleIntBonus(extraRemovedDef, extraRemovedDef?.BonusSta ?? 0, holderLevel);
            int remSpd = UniqueWeaponScalingSystem.ScaleIntBonus(currentDef, currentDef?.BonusSpeed ?? 0, holderLevel)
                       + UniqueWeaponScalingSystem.ScaleIntBonus(extraRemovedDef, extraRemovedDef?.BonusSpeed ?? 0, holderLevel);
            int remHp  = UniqueWeaponScalingSystem.ScaleIntBonus(currentDef, currentDef?.BonusMaxHp ?? 0, holderLevel)
                       + UniqueWeaponScalingSystem.ScaleIntBonus(extraRemovedDef, extraRemovedDef?.BonusMaxHp ?? 0, holderLevel);
            int remMp  = UniqueWeaponScalingSystem.ScaleIntBonus(currentDef, currentDef?.BonusMaxMp ?? 0, holderLevel)
                       + UniqueWeaponScalingSystem.ScaleIntBonus(extraRemovedDef, extraRemovedDef?.BonusMaxMp ?? 0, holderLevel);
            float remRes = UniqueWeaponScalingSystem.ScaleFloatBonus(currentDef, currentDef?.BonusElementalResistPercent ?? 0f, holderLevel)
                         + UniqueWeaponScalingSystem.ScaleFloatBonus(extraRemovedDef, extraRemovedDef?.BonusElementalResistPercent ?? 0f, holderLevel);

            int candAtk = UniqueWeaponScalingSystem.ScaleIntBonus(candidateDef, candidateDef?.BonusAtk ?? 0, holderLevel);
            int candStr = UniqueWeaponScalingSystem.ScaleIntBonus(candidateDef, candidateDef?.BonusStr ?? 0, holderLevel);
            int candMag = UniqueWeaponScalingSystem.ScaleIntBonus(candidateDef, candidateDef?.BonusMag ?? 0, holderLevel);
            int candInt = UniqueWeaponScalingSystem.ScaleIntBonus(candidateDef, candidateDef?.BonusInt ?? 0, holderLevel);
            int candDef = UniqueWeaponScalingSystem.ScaleIntBonus(candidateDef, candidateDef?.BonusDef ?? 0, holderLevel);
            int candSta = UniqueWeaponScalingSystem.ScaleIntBonus(candidateDef, candidateDef?.BonusSta ?? 0, holderLevel);
            int candSpd = UniqueWeaponScalingSystem.ScaleIntBonus(candidateDef, candidateDef?.BonusSpeed ?? 0, holderLevel);
            int candHp  = UniqueWeaponScalingSystem.ScaleIntBonus(candidateDef, candidateDef?.BonusMaxHp ?? 0, holderLevel);
            int candMp  = UniqueWeaponScalingSystem.ScaleIntBonus(candidateDef, candidateDef?.BonusMaxMp ?? 0, holderLevel);
            float candRes = UniqueWeaponScalingSystem.ScaleFloatBonus(candidateDef, candidateDef?.BonusElementalResistPercent ?? 0f, holderLevel);

            int dAtk = candAtk - remAtk
                     + (candStr - remStr) * 2
                     + setDelta.BonusAtk;
            int dMag = candMag - remMag
                     + (candInt - remInt) * 2
                     + setDelta.BonusMag;
            int dDef = candDef - remDef
                     + (candSta - remSta)
                     + setDelta.BonusDef;
            int dSpd = candSpd - remSpd
                     + setDelta.BonusSpeed;
            int dHp  = candHp - remHp
                     + (candSta - remSta) * 8
                     + setDelta.BonusMaxHp;
            int dMp  = candMp - remMp
                     + (candInt - remInt) * 4
                     + setDelta.BonusMaxMp;

            float dResPct = (candRes - remRes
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

        private static ItemDefinition ResolveEquipCatalogItem(string itemId)
        {
            if (string.IsNullOrEmpty(itemId)) return null;
            return ItemCatalog.Get(itemId) ?? ItemCatalog.Get(itemId.Trim().ToLowerInvariant());
        }

        private static string PickEquipLang(
            GameLanguage lang,
            string br,
            string pt,
            string en,
            string fr,
            string al,
            string ch,
            string ar)
        {
            switch (lang)
            {
                case GameLanguage.BR: return br;
                case GameLanguage.PT: return pt;
                case GameLanguage.EN: return en;
                case GameLanguage.FR: return fr;
                case GameLanguage.AL: return al;
                case GameLanguage.CH: return ch;
                case GameLanguage.AR: return ar;
                default:              return br;
            }
        }

        private static string FormatPetSlotDisplayTitle(GameLanguage lang)
        {
            return PickEquipLang(
                lang,
                "Pet Companheiro",
                "Pet Companheiro",
                "Companion Pet",
                "Compagnon familier",
                "Begleiter-Haustier",
                "伙伴宠物",
                "الرفيق الأليف");
        }

        private static string FormatEmptySlotText(GameLanguage lang)
        {
            return PickEquipLang(
                lang,
                "— vazio —",
                "— vazio —",
                "— empty —",
                "— vide —",
                "— leer —",
                "— 空 —",
                "— فارغ —");
        }

        private static string FormatPetEmptyWithCollectionCount(GameLanguage lang, int count)
        {
            return PickEquipLang(
                lang,
                $"— vazio —   ({count} na coleção)",
                $"— vazio —   ({count} na coleção)",
                $"— empty —   ({count} in collection)",
                $"— vide —   ({count} dans la collection)",
                $"— leer —   ({count} in der Sammlung)",
                $"— 空 —   （收藏中 {count} 只）",
                $"— فارغ —   ({count} في المجموعة)");
        }

        private static string FormatEquippedRowTooltip(string itemName, GameLanguage lang)
        {
            return PickEquipLang(
                lang,
                $"{itemName} — Clique para trocar | Clique direito para desequipar",
                $"{itemName} — Clique para trocar | Clique direito para desequipar",
                $"{itemName} — Click to swap | Right-click to unequip",
                $"{itemName} — Cliquer pour changer | Clic droit pour déséquiper",
                $"{itemName} — Klicken zum Wechseln | Rechtsklick zum Ablegen",
                $"{itemName} — 点击更换 | 右键卸下",
                $"{itemName} — انقر للتبديل | انقر بزر الفأرة الأيمن لإلغاء التجهيز");
        }

        private static string FormatEmptyPetRowTooltip(string slotDisplayTitle, GameLanguage lang)
        {
            return PickEquipLang(
                lang,
                $"{slotDisplayTitle} — Clique para equipar da coleção",
                $"{slotDisplayTitle} — Clique para equipar da coleção",
                $"{slotDisplayTitle} — Click to equip from collection",
                $"{slotDisplayTitle} — Cliquer pour équiper depuis la collection",
                $"{slotDisplayTitle} — Klicken, um aus der Sammlung auszurüsten",
                $"{slotDisplayTitle} — 点击从收藏中装备",
                $"{slotDisplayTitle} — انقر للتجهيز من المجموعة");
        }

        private static string FormatEquipHintChip(GameLanguage lang)
        {
            return PickEquipLang(
                lang,
                "EQUIPAR ▸",
                "EQUIPAR ▸",
                "EQUIP ▸",
                "ÉQUIPER ▸",
                "AUSRÜSTEN ▸",
                "装备 ▸",
                "تجهيز ▸");
        }

        private static string FormatEquipDrawerPetTitle(GameLanguage lang)
        {
            return PickEquipLang(
                lang,
                "EQUIPAR · PET COMPANHEIRO",
                "EQUIPAR · PET COMPANHEIRO",
                "EQUIP · COMPANION PET",
                "ÉQUIPER · COMPAGNON FAMILIER",
                "AUSRÜSTEN · BEGLEITER-HAUSTIER",
                "装备 · 伙伴宠物",
                "تجهيز · الرفيق الأليف");
        }

        private static string FormatEquippedColonPrefix(GameLanguage lang)
        {
            string badge = PetsTabLocalization.GetEquippedBadge(lang);
            switch (lang)
            {
                case GameLanguage.FR: return badge + " : ";
                case GameLanguage.CH: return badge + "：";
                default:              return badge + ": ";
            }
        }

        private static string FormatNoPetAvailableInCollection(GameLanguage lang)
        {
            return PickEquipLang(
                lang,
                "Nenhum pet disponível na coleção.",
                "Nenhum pet disponível na coleção.",
                "No pets available in your collection.",
                "Aucun familier disponible dans votre collection.",
                "Kein Begleiter in deiner Sammlung verfügbar.",
                "收藏中没有可装备的宠物。",
                "لا يوجد مرافقون متاحون في مجموعتك.");
        }

        private static string FormatClickToEquipImmediately(GameLanguage lang)
        {
            return PickEquipLang(
                lang,
                "Clique no item para equipar imediatamente:",
                "Clique no item para equipar imediatamente:",
                "Click an item to equip immediately:",
                "Cliquez sur un objet pour l'équiper immédiatement :",
                "Klicke auf einen Gegenstand, um ihn sofort auszurüsten:",
                "点击物品以立即装备：",
                "انقر على العنصر لتجهيزه فوراً:");
        }

        private static string FormatEquipActionWord(GameLanguage lang)
        {
            return PickEquipLang(
                lang,
                "EQUIPAR",
                "EQUIPAR",
                "EQUIP",
                "ÉQUIPER",
                "AUSRÜSTEN",
                "装备",
                "تجهيز");
        }

        private static string BuildEquipSlotPetShortBonusText(ItemDefinition def, GameLanguage lang)
        {
            return BuildEquipSlotPetShortBonusText(def, lang, UniqueWeaponScalingSystem.MaxCharacterLevel);
        }

        private static string BuildEquipSlotPetShortBonusText(ItemDefinition def, GameLanguage lang, int holderLevel)
        {
            if (def == null) return "";
            if (lang == GameLanguage.BR)
                return BuildItemShortBonusText(def, holderLevel);

            var sb = new StringBuilder();
            int atk = UniqueWeaponScalingSystem.ScaleIntBonus(def, def.BonusAtk, holderLevel);
            int mag = UniqueWeaponScalingSystem.ScaleIntBonus(def, def.BonusMag, holderLevel);
            int d = UniqueWeaponScalingSystem.ScaleIntBonus(def, def.BonusDef, holderLevel);
            int md = UniqueWeaponScalingSystem.ScaleIntBonus(def, def.BonusMDef, holderLevel);
            int spd = UniqueWeaponScalingSystem.ScaleIntBonus(def, def.BonusSpeed, holderLevel);
            int hp = UniqueWeaponScalingSystem.ScaleIntBonus(def, def.BonusMaxHp, holderLevel);
            int mp = UniqueWeaponScalingSystem.ScaleIntBonus(def, def.BonusMaxMp, holderLevel);
            float atkSpd = UniqueWeaponScalingSystem.ScaleFloatBonus(def, def.BonusAttackSpeedPercent, holderLevel);
            float elemRes = UniqueWeaponScalingSystem.ScaleFloatBonus(def, def.BonusElementalResistPercent, holderLevel);
            float debuffRes = UniqueWeaponScalingSystem.ScaleFloatBonus(def, def.BonusDebuffResistPercent, holderLevel);
            if (atk != 0) sb.Append($"{PetsTabLocalization.GetStatShortLabel(lang, "ATQ")} +{atk}  ");
            if (mag != 0) sb.Append($"{PetsTabLocalization.GetStatShortLabel(lang, "MAG")} +{mag}  ");
            if (d != 0) sb.Append($"{PetsTabLocalization.GetStatShortLabel(lang, "DEF")} +{d}  ");
            if (md != 0) sb.Append($"{PetsTabLocalization.GetStatShortLabel(lang, "DEF.M")} +{md}  ");
            if (spd != 0) sb.Append($"{PetsTabLocalization.GetStatShortLabel(lang, "VEL")} +{spd}  ");
            if (hp != 0) sb.Append($"{PetsTabLocalization.GetStatShortLabel(lang, "HP")} +{hp}  ");
            if (mp != 0) sb.Append($"{PetsTabLocalization.GetStatShortLabel(lang, "MP")} +{mp}  ");
            if (atkSpd > 0f)
                sb.Append($"{PetsTabLocalization.GetStatShortLabel(lang, "VEL.ATQ")} {AttackSpeedRules.FormatSigned(AttackSpeedRules.PercentBonusAsAttacksPerSecond(atkSpd), lang)}  ");
            if (elemRes > 0f)
                sb.Append($"{PickEquipLang(lang, "Res. Elem.", "Res. Elem.", "Elem. Res.", "Rés. Élém.", "Elementarres.", "元素抗性", "مقاومة العناصر")} +{(int)Math.Round(elemRes * 100f)}%  ");
            if (debuffRes > 0f)
                sb.Append($"{PickEquipLang(lang, "Res. Efeitos", "Res. Efeitos", "Debuff Res.", "Rés. Malus", "Debuff-Res.", "减益抗性", "مقاومة التأثيرات السلبية")} +{(int)Math.Round(debuffRes * 100f)}%  ");
            if (def.BoostedSkillPowerBonusPercent > 0f)
                sb.Append($"{PickEquipLang(lang, "Habilidade", "Habilidade", "Skill", "Compétence", "Fähigkeit", "技能", "مهارة")} +{(int)Math.Round(def.BoostedSkillPowerBonusPercent * 100f)}%  ");
            if (!string.IsNullOrEmpty(def.UniqueArmorAbilityName))
                sb.Append($"✦ {MultiLanguageTextCatalog.Translate(def.UniqueArmorAbilityName, lang)}");
            return sb.ToString().Trim();
        }

        private VisualElement BuildWideEquipmentSlotRow(
            EquipmentSlot slot,
            string displayTitle,
            string artKey,
            Texture2D texEmpty,
            Texture2D texCyan,
            Texture2D texGold)
        {
            string equippedId = _unit != null ? EquipmentManager.GetEquippedItemId(_unit, slot) : "";
            var def = ResolveEquipCatalogItem(equippedId);
            bool isEquipped = def != null;
            string canonicalEquippedId = isEquipped ? def.Id : (equippedId ?? "");
            var lang = UiLang;
            bool markPreLocalized = lang != GameLanguage.BR;
            bool isEquippedPet = isEquipped && HistoricalItemRules.IsPet(def);
            bool isPetRow = slot == EquipmentSlot.Pet || isEquippedPet;
            bool isSelected = _equipSlotDrawerOpen && _selectedEquipSlot == slot;
            bool useGoldStyle = isSelected;

            // Ressonância Irmã de Conjunto: peças do mesmo conjunto brilham na mesma cor cósmica;
            // quando todas as peças de armadura equipadas pertencem ao mesmo conjunto, todas acendem como irmãs em uníssono!
            bool hasSiblingGlow = false;
            bool isUnifiedSiblingFull = false;
            Color siblingColor = CosmicTheme.Cyan;
            Color siblingGlowColor = CosmicTheme.Cyan;
            Color siblingFillColor = new Color(0.024f, 0.024f, 0.024f, 0.94f);
            ActiveArmorSetState matchingSet = null;
            if (isEquipped && ArmorSetCatalog.IsArmorSetSlot(slot) && _unit != null)
            {
                string rowSetId = ArmorSetCatalog.ResolveArmorSetId(def);
                if (!string.IsNullOrEmpty(rowSetId))
                {
                    var resonance = ArmorSetEvaluator.EvaluateSiblingResonance(_unit);
                    var allUnitSets = ArmorSetEvaluator.EvaluateAllSets(_unit);
                    matchingSet = allUnitSets.Find(s => string.Equals(s.SetId, rowSetId, StringComparison.OrdinalIgnoreCase));
                    if (resonance != null && resonance.TryGetSlotSibling(rowSetId, out var pal, out _, out bool unified))
                    {
                        hasSiblingGlow = true;
                        isUnifiedSiblingFull = unified;
                        siblingColor = CosmicTheme.Hex((int)pal.PrimaryHex);
                        siblingGlowColor = CosmicTheme.Hex((int)pal.GlowHex);
                        siblingFillColor = CosmicTheme.Hex((int)pal.FillHex);
                    }
                }
            }

            int bagMatches = CountEquippableBagMatchesForSlot(slot);

            var row = new VisualElement { name = $"equip_slot_row_{slot}" };
            row.AddToClassList("pd-equip-sibling-row");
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
            row.style.overflow = isEquipped ? Overflow.Visible : Overflow.Hidden;
            SetBorderRadius(row.style, 7f);

            // Fundo & Moldura estilo Print 1 + aura limpa irmã de conjunto quando peças compartilham o mesmo conjunto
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
                PaintWideEquipRowBackdrop(
                    ctx.painter2D,
                    rowPaint.contentRect,
                    isSelected,
                    useGoldStyle,
                    isSelected,
                    hovered,
                    chosenTex != null,
                    hasSiblingGlow,
                    isUnifiedSiblingFull,
                    siblingColor,
                    siblingGlowColor);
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

            var thumbSlot = new VisualElement { name = $"equip_slot_thumb_slot_{slot}", pickingMode = PickingMode.Ignore };
            thumbSlot.style.width = EquipRowArtSlotWidth;
            thumbSlot.style.height = Length.Percent(100);
            thumbSlot.style.marginRight = 12;
            thumbSlot.style.flexShrink = 0;
            thumbSlot.style.position = Position.Relative;
            thumbSlot.style.overflow = Overflow.Visible;

            bool isHistoricalEquipped = isEquipped && def.IsHistorical;
            Color histEquippedRose = new Color(HistoricalItemRules.ColorR, HistoricalItemRules.ColorG, HistoricalItemRules.ColorB, 1f);
            Color histEquippedGold = new Color(HistoricalItemRules.AccentR, HistoricalItemRules.AccentG, HistoricalItemRules.AccentB, 1f);

            var thumbBox = new VisualElement { name = $"equip_slot_thumb_{slot}", pickingMode = PickingMode.Ignore };
            thumbBox.AddToClassList("pd-equip-sibling-thumb");
            thumbBox.style.justifyContent = Justify.Center;
            thumbBox.style.alignItems = Align.Center;
            thumbBox.style.backgroundColor = hasSiblingGlow
                ? Color.Lerp(new Color(0f, 0f, 0f, 1f), siblingFillColor, isUnifiedSiblingFull ? 0.65f : 0.35f)
                : new Color(0f, 0f, 0f, 1f);
            SetBorderWidth(thumbBox.style, isSelected ? 2.2f : (isUnifiedSiblingFull ? 2.1f : (hasSiblingGlow ? 1.8f : (isHistoricalEquipped ? 1.9f : (isEquipped ? 1.6f : 1.4f)))));
            SetBorderColor(thumbBox.style, isSelected
                ? CosmicTheme.Gold
                : (hasSiblingGlow
                    ? CosmicTheme.WithAlpha(isUnifiedSiblingFull ? siblingGlowColor : siblingColor, isUnifiedSiblingFull ? 0.98f : 0.78f)
                    : (isEquipped
                        ? (isHistoricalEquipped ? histEquippedRose : new Color(0.36f, 0.58f, 0.80f, 0.70f))
                        : new Color(0.32f, 0.46f, 0.68f, 0.48f))));
            SetBorderRadius(thumbBox.style, 7f);
            thumbBox.style.position = Position.Absolute;
            thumbBox.style.left = 0;
            thumbBox.style.right = 0;
            thumbBox.style.top = Length.Percent(-EquipRowArtOverhangPct);
            thumbBox.style.bottom = Length.Percent(-EquipRowArtOverhangPct);

            if (isEquipped)
            {
                var tex = ResolveItemIconForHolder(canonicalEquippedId, _unit);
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
                ? (ResolveSession()?.WeaponEnchants?.GetEnhanceLevel(canonicalEquippedId) ?? 0)
                : 0;
            string localizedDisplayTitle = isPetRow && lang != GameLanguage.BR
                ? (slot == EquipmentSlot.Pet
                    ? FormatPetSlotDisplayTitle(lang)
                    : MultiLanguageTextCatalog.Translate(displayTitle, lang))
                : displayTitle;
            string equippedDisplayName = isEquipped
                ? (isEquippedPet
                    ? PetsTabLocalization.ResolveLocalizedPetDisplayName(def, lang)
                    : def.Name)
                : string.Empty;
            string titleText = isEquipped
                ? (equippedWpnLv > 0
                    ? $"{localizedDisplayTitle} — {equippedDisplayName} +{equippedWpnLv}"
                    : $"{localizedDisplayTitle} — {equippedDisplayName}")
                : localizedDisplayTitle;
            var slotTitle = new Label(titleText) { pickingMode = PickingMode.Ignore };
            if (isPetRow && markPreLocalized)
                slotTitle.userData = PreLocalizedText.Marker;
            slotTitle.style.fontSize = 12;
            slotTitle.style.unityFontStyleAndWeight = FontStyle.Bold;
            slotTitle.style.color = isSelected
                ? CosmicTheme.Gold
                : (isUnifiedSiblingFull
                    ? Color.Lerp(Color.white, siblingGlowColor, 0.48f)
                    : (isHistoricalEquipped
                        ? histEquippedRose
                        : (isEquipped ? CosmicTheme.TextTitle : new Color(0.84f, 0.90f, 0.98f, 0.92f))));
            slotTitle.style.whiteSpace = WhiteSpace.NoWrap;
            slotTitle.style.overflow = Overflow.Hidden;
            slotTitle.style.textOverflow = TextOverflow.Ellipsis;

            string detailStr;
            if (isEquipped)
            {
                int holderLevel = _unit != null ? _unit.Level : UniqueWeaponScalingSystem.MaxCharacterLevel;
                detailStr = isEquippedPet
                    ? BuildEquipSlotPetShortBonusText(def, lang, holderLevel)
                    : BuildItemShortBonusText(def, holderLevel);
            }
            else if (bagMatches > 0)
            {
                detailStr = slot == EquipmentSlot.Pet
                    ? FormatPetEmptyWithCollectionCount(lang, bagMatches)
                    : $"— vazio —   ({bagMatches} na mochila)";
            }
            else
            {
                detailStr = slot == EquipmentSlot.Pet
                    ? FormatEmptySlotText(lang)
                    : "— vazio —";
            }

            var slotDetail = new Label(detailStr) { pickingMode = PickingMode.Ignore };
            if (isPetRow && markPreLocalized)
                slotDetail.userData = PreLocalizedText.Marker;
            slotDetail.style.fontSize = 10.5f;
            slotDetail.style.color = isEquipped
                ? (isSelected
                    ? new Color(1.00f, 0.90f, 0.56f, 0.96f)
                    : (isUnifiedSiblingFull
                        ? Color.Lerp(new Color(0.84f, 0.92f, 1.00f, 0.95f), siblingGlowColor, 0.30f)
                        : new Color(0.74f, 0.86f, 0.98f, 0.92f)))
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

            // ----- ZONA DIREITA: Badge cósmico sincronizado do Conjunto (ou "EQUIPAR ▸") -----
            var rightZone = new VisualElement { pickingMode = PickingMode.Ignore };
            rightZone.style.flexDirection = FlexDirection.Row;
            rightZone.style.alignItems = Align.Center;
            rightZone.style.justifyContent = Justify.FlexEnd;
            rightZone.style.flexShrink = 0;
            rightZone.style.minWidth = isEquipped ? 0 : 94;

            if (isHistoricalEquipped)
            {
                var histBadge = new VisualElement { name = $"equip_slot_historical_badge_{slot}", pickingMode = PickingMode.Ignore };
                histBadge.style.flexDirection = FlexDirection.Row;
                histBadge.style.alignItems = Align.Center;
                histBadge.style.paddingLeft = 7; histBadge.style.paddingRight = 7;
                histBadge.style.paddingTop = 2; histBadge.style.paddingBottom = 2;
                histBadge.style.marginRight = matchingSet != null ? 5 : 0;
                histBadge.style.backgroundColor = new Color(0.03f, 0.03f, 0.03f, 0.96f);
                SetBorderWidth(histBadge.style, 1.2f);
                SetBorderColor(histBadge.style, histEquippedGold);
                SetBorderRadius(histBadge.style, 4f);
                var histLbl = new Label("◆ " + HistoricalItemRules.TierLabel(UiLang)) { pickingMode = PickingMode.Ignore };
                histLbl.style.fontSize = 9f;
                histLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
                histLbl.style.color = histEquippedRose;
                histBadge.Add(histLbl);
                rightZone.Add(histBadge);
            }
            else if (isEquipped && def != null && BossUniqueItemRules.IsBossExclusive(def))
            {
                var bossBadge = new VisualElement { name = $"equip_slot_boss_badge_{slot}", pickingMode = PickingMode.Ignore };
                bossBadge.style.flexDirection = FlexDirection.Row;
                bossBadge.style.alignItems = Align.Center;
                bossBadge.style.paddingLeft = 7; bossBadge.style.paddingRight = 7;
                bossBadge.style.paddingTop = 2; bossBadge.style.paddingBottom = 2;
                bossBadge.style.marginRight = matchingSet != null ? 5 : 0;
                bossBadge.style.backgroundColor = new Color(BossUniqueItemRules.BgR, BossUniqueItemRules.BgG, BossUniqueItemRules.BgB, 0.95f);
                SetBorderWidth(bossBadge.style, 1.2f);
                SetBorderColor(bossBadge.style, new Color(BossUniqueItemRules.PrimaryR, BossUniqueItemRules.PrimaryG, BossUniqueItemRules.PrimaryB, 0.96f));
                SetBorderRadius(bossBadge.style, 4f);
                var bossLbl = new Label(BossUniqueItemRules.TierBadgePt) { pickingMode = PickingMode.Ignore };
                bossLbl.style.fontSize = 9f;
                bossLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
                bossLbl.style.color = new Color(BossUniqueItemRules.GoldAccentR, BossUniqueItemRules.GoldAccentG, BossUniqueItemRules.GoldAccentB, 1f);
                bossBadge.Add(bossLbl);
                rightZone.Add(bossBadge);
            }

            if (isEquipped && matchingSet != null)
            {
                bool active = matchingSet.TwoPieceActive;
                var badge = new VisualElement { name = $"equip_slot_set_badge_{slot}", pickingMode = PickingMode.Ignore };
                badge.AddToClassList("pd-equip-sibling-badge");
                badge.style.flexDirection = FlexDirection.Row;
                badge.style.alignItems = Align.Center;
                badge.style.backgroundColor = hasSiblingGlow
                    ? CosmicTheme.WithAlpha(siblingFillColor, isUnifiedSiblingFull ? 0.96f : 0.88f)
                    : new Color(0.024f, 0.024f, 0.024f, 0.86f);
                SetBorderWidth(badge.style, isUnifiedSiblingFull ? 1.4f : 1f);
                SetBorderColor(badge.style, hasSiblingGlow
                    ? CosmicTheme.WithAlpha(isUnifiedSiblingFull ? siblingGlowColor : siblingColor, isUnifiedSiblingFull ? 0.96f : 0.72f)
                    : new Color(0.32f, 0.62f, 0.86f, 0.42f));

                string labelStr = isUnifiedSiblingFull
                    ? (matchingSet.FivePieceActive
                        ? $"✦ IRMÃOS · 5/5"
                        : $"✦ IRMÃOS · {matchingSet.EquippedPieces}/{matchingSet.TotalPieces}")
                    : $"◆ T{matchingSet.Tier} · {matchingSet.EquippedPieces}/{matchingSet.TotalPieces}";
                var badgeLbl = new Label(labelStr) { pickingMode = PickingMode.Ignore };
                badgeLbl.style.fontSize = 9.5f;
                badgeLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
                badgeLbl.style.color = hasSiblingGlow
                    ? (isUnifiedSiblingFull ? siblingGlowColor : siblingColor)
                    : (active ? CosmicTheme.Gold : new Color(0.64f, 0.82f, 0.96f, 0.90f));
                badge.Add(badgeLbl);
                rightZone.Add(badge);
            }
            else if (!isEquipped && bagMatches > 0)
            {
                string equipHintText = slot == EquipmentSlot.Pet && lang != GameLanguage.BR
                    ? FormatEquipHintChip(lang)
                    : "EQUIPAR ▸";
                var equipHint = new Label(equipHintText) { pickingMode = PickingMode.Ignore };
                if (slot == EquipmentSlot.Pet && markPreLocalized)
                    equipHint.userData = PreLocalizedText.Marker;
                equipHint.style.fontSize = 10.5f;
                equipHint.style.unityFontStyleAndWeight = FontStyle.Bold;
                equipHint.style.color = new Color(0.45f, 0.88f, 1.00f, 0.92f);
                rightZone.Add(equipHint);
            }
            row.Add(rightZone);

            if (isPetRow)
            {
                row.tooltip = isEquipped
                    ? FormatEquippedRowTooltip(
                        BlacksmithEnchantAndDismantleSystem.FormatWeaponNameWithEnhance(equippedDisplayName, equippedWpnLv),
                        lang)
                    : FormatEmptyPetRowTooltip(localizedDisplayTitle, lang);
                if (markPreLocalized)
                    row.userData = PreLocalizedText.Marker;
            }
            else
            {
                row.tooltip = isEquipped
                    ? $"{BlacksmithEnchantAndDismantleSystem.FormatWeaponNameWithEnhance(def.Name, equippedWpnLv)} — Clique para trocar | Clique direito para desequipar"
                    : $"{displayTitle} — Clique para equipar da mochila";
            }

            // Interações: hover com card AAA de comparação + clique esq. abre/fecha seleção da mochila + clique dir. desequipa rápido
            row.RegisterCallback<PointerEnterEvent>(evt =>
            {
                hovered = true;
                rowPaint.MarkDirtyRepaint();
                if (isEquipped && def != null && !IsItemContextMenuOpen)
                    ShowHoverComparisonTooltipForSlot(def, 1, evt.position, slot);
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
                    _equipDrawerErrorMessage = "";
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
            _equipDrawerErrorMessage = "";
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
            Color idlePillBg = new Color(0.020f, 0.020f, 0.020f, 0.92f);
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
            artFrame.style.backgroundColor = new Color(0f, 0f, 0f, 0.96f);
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
                    : new Color(0.060f, 0.060f, 0.060f, 0.96f);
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
                _equipSidePickerHost.style.backgroundColor = new Color(0f, 0f, 0f, 0.42f);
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
            drawer.style.backgroundColor = new Color(0.020f, 0.020f, 0.020f, 0.96f);
            SetBorderWidth(drawer.style, 1.6f);
            SetBorderColor(drawer.style, new Color(0.36f, 0.86f, 1.00f, 0.82f));
            SetBorderRadius(drawer.style, 10f);

            var hdr = new VisualElement();
            hdr.style.flexDirection = FlexDirection.Row;
            hdr.style.justifyContent = Justify.SpaceBetween;
            hdr.style.alignItems = Align.Center;
            hdr.style.marginBottom = 10;

            var lang = UiLang;
            bool markPreLocalized = lang != GameLanguage.BR;
            bool isPetDrawer = _selectedEquipSlot == EquipmentSlot.Pet;

            string slotName = EquipmentManager.GetSlotDisplayName(_selectedEquipSlot);
            string drawerTitleText = isPetDrawer && lang != GameLanguage.BR
                ? FormatEquipDrawerPetTitle(lang)
                : $"EQUIPAR · {slotName.ToUpperInvariant()}";
            var title = new Label(drawerTitleText);
            if (isPetDrawer && markPreLocalized)
                title.userData = PreLocalizedText.Marker;
            title.style.fontSize = 13;
            title.style.unityFontStyleAndWeight = FontStyle.Bold;
            title.style.color = CosmicTheme.Cyan;

            var btnRow = new VisualElement();
            btnRow.style.flexDirection = FlexDirection.Row;
            btnRow.style.alignItems = Align.Center;

            string equippedId = _unit != null ? EquipmentManager.GetEquippedItemId(_unit, _selectedEquipSlot) : "";
            if (!string.IsNullOrEmpty(equippedId))
            {
                EquipmentSlot unequipTargetSlot = _selectedEquipSlot;
                var unequipBtn = new Button(() => UnequipSlotWithOrbitalFeedback(unequipTargetSlot))
                {
                    name = "equip_drawer_unequip_btn",
                    text = isPetDrawer ? PetsTabLocalization.GetUnequipButtonLabel(lang) : "DESEQUIPAR"
                };
                if (isPetDrawer && markPreLocalized)
                    unequipBtn.userData = PreLocalizedText.Marker;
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
            closeDrawerBtn.style.backgroundColor = new Color(0.055f, 0.055f, 0.055f, 0.94f);
            SetBorderWidth(closeDrawerBtn.style, 1f);
            SetBorderColor(closeDrawerBtn.style, EquipSubtleBorder);
            SetBorderRadius(closeDrawerBtn.style, 5f);
            btnRow.Add(closeDrawerBtn);

            hdr.Add(title);
            hdr.Add(btnRow);
            drawer.Add(hdr);

            if (!string.IsNullOrEmpty(_equipDrawerErrorMessage))
            {
                var errBanner = new Label(_equipDrawerErrorMessage) { name = "equip_drawer_error_banner" };
                errBanner.style.fontSize = 11f;
                errBanner.style.unityFontStyleAndWeight = FontStyle.Bold;
                errBanner.style.color = new Color(1.00f, 0.62f, 0.66f, 1f);
                errBanner.style.backgroundColor = new Color(0.28f, 0.05f, 0.08f, 0.94f);
                errBanner.style.whiteSpace = WhiteSpace.Normal;
                errBanner.style.paddingTop = 6; errBanner.style.paddingBottom = 6;
                errBanner.style.paddingLeft = 8; errBanner.style.paddingRight = 8;
                errBanner.style.marginBottom = 8;
                SetBorderWidth(errBanner.style, 1f);
                SetBorderColor(errBanner.style, new Color(0.96f, 0.36f, 0.42f, 0.85f));
                SetBorderRadius(errBanner.style, 6f);
                drawer.Add(errBanner);
            }

            // Exibe item atualmente equipado no topo para comparação prática
            if (!string.IsNullOrEmpty(equippedId))
            {
                var curDef = ResolveEquipCatalogItem(equippedId);
                if (curDef != null)
                {
                    bool curIsHist = curDef.IsHistorical;
                    bool curIsPet = HistoricalItemRules.IsPet(curDef);
                    Color curHistRose = new Color(HistoricalItemRules.ColorR, HistoricalItemRules.ColorG, HistoricalItemRules.ColorB, 1f);
                    var curBox = new VisualElement();
                    curBox.style.flexDirection = FlexDirection.Row;
                    curBox.style.alignItems = Align.Center;
                    curBox.style.marginBottom = 10;
                    curBox.style.paddingTop = 6; curBox.style.paddingBottom = 6;
                    curBox.style.paddingLeft = 8; curBox.style.paddingRight = 8;
                    curBox.style.backgroundColor = curIsHist ? new Color(0.03f, 0.03f, 0.03f, 0.94f) : new Color(0.11f, 0.09f, 0.04f, 0.82f);
                    SetBorderWidth(curBox.style, 1f);
                    SetBorderColor(curBox.style, curIsHist ? curHistRose : new Color(0.94f, 0.78f, 0.36f, 0.65f));
                    SetBorderRadius(curBox.style, 6f);

                    curBox.Add(BuildMiniEquipIcon(curDef.Id, curDef, 42f));
                    var curInfo = new VisualElement();
                    curInfo.style.flexGrow = 1; curInfo.style.flexShrink = 1; curInfo.style.minWidth = 0;
                    int curEqLv = BlacksmithEnchantAndDismantleSystem.IsWeaponOrShield(curDef)
                        ? (ResolveSession()?.WeaponEnchants?.GetEnhanceLevel(curDef.Id) ?? 0)
                        : 0;
                    string curTagText;
                    if (curIsPet)
                    {
                        string curPetName = PetsTabLocalization.ResolveLocalizedPetDisplayName(curDef, lang);
                        string eqPrefix = FormatEquippedColonPrefix(lang);
                        curTagText = curEqLv > 0 ? $"{eqPrefix}{curPetName} +{curEqLv}" : $"{eqPrefix}{curPetName}";
                    }
                    else
                    {
                        curTagText = curEqLv > 0 ? $"EQUIPADO: {curDef.Name} +{curEqLv}" : $"EQUIPADO: {curDef.Name}";
                    }
                    var curTag = new Label(curTagText);
                    if (curIsPet && markPreLocalized)
                        curTag.userData = PreLocalizedText.Marker;
                    curTag.style.fontSize = 11.5f; curTag.style.unityFontStyleAndWeight = FontStyle.Bold;
                    curTag.style.color = curIsHist ? curHistRose : CosmicTheme.Gold;
                    curTag.style.whiteSpace = WhiteSpace.NoWrap; curTag.style.overflow = Overflow.Hidden; curTag.style.textOverflow = TextOverflow.Ellipsis;
                    int curHolderLevel = _unit != null ? _unit.Level : UniqueWeaponScalingSystem.MaxCharacterLevel;
                    var curStats = new Label(curIsPet
                        ? BuildEquipSlotPetShortBonusText(curDef, lang, curHolderLevel)
                        : BuildItemShortBonusText(curDef, curHolderLevel));
                    if (curIsPet && markPreLocalized)
                        curStats.userData = PreLocalizedText.Marker;
                    curStats.style.fontSize = 10; curStats.style.color = new Color(0.88f, 0.90f, 0.96f);
                    curStats.style.whiteSpace = WhiteSpace.Normal;
                    curInfo.Add(curTag); curInfo.Add(curStats);
                    var curMastery = WeaponMasteryXpBarView.Build(ResolveSession()?.WeaponEnchants, curDef, WeaponMasteryBarSize.Compact);
                    if (curMastery != null) curInfo.Add(curMastery);

                    if (BlacksmithEnchantAndDismantleSystem.IsWeaponOrShield(curDef))
                    {
                        var dwarfHint = new VisualElement
                        {
                            name = "equip_hint_upgrade_dwarf_only",
                            pickingMode = PickingMode.Ignore
                        };
                        dwarfHint.style.flexDirection = FlexDirection.Row;
                        dwarfHint.style.alignItems = Align.Center;
                        dwarfHint.style.flexShrink = 1;
                        dwarfHint.style.marginTop = 6;
                        dwarfHint.style.paddingTop = 5;
                        dwarfHint.style.paddingBottom = 5;
                        dwarfHint.style.paddingLeft = 8;
                        dwarfHint.style.paddingRight = 8;
                        dwarfHint.style.backgroundColor = new Color(0.05f, 0.05f, 0.05f, 0.94f);
                        SetBorderWidth(dwarfHint.style, 1f);
                        SetBorderColor(dwarfHint.style, new Color(0.92f, 0.74f, 0.32f, 0.45f));
                        SetBorderRadius(dwarfHint.style, 6f);

                        var dwarfHintLabel = new Label(ShipDwarfWorkshopTutorialCatalog.GetDwarfOnlyUpgradeHint(UiLang))
                        {
                            name = "equip_hint_upgrade_dwarf_only_label",
                            pickingMode = PickingMode.Ignore
                        };
                        dwarfHintLabel.style.fontSize = 10.5f;
                        dwarfHintLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
                        dwarfHintLabel.style.color = new Color(0.94f, 0.80f, 0.46f, 0.92f);
                        dwarfHintLabel.style.whiteSpace = WhiteSpace.Normal;
                        dwarfHintLabel.style.flexShrink = 1;
                        dwarfHint.Add(dwarfHintLabel);
                        curInfo.Add(dwarfHint);
                    }

                    curBox.Add(curInfo);
                    drawer.Add(curBox);
                }
            }

            string offhandRequiredFamilyName = null;
            if (_selectedEquipSlot == EquipmentSlot.Shield)
            {
                var mainWeaponDef = _unit != null && !string.IsNullOrEmpty(_unit.EquippedWeaponId)
                    ? ItemCatalog.Get(_unit.EquippedWeaponId)
                    : null;
                string ruleText;
                if (EquipmentManager.IsOneHandWeapon(mainWeaponDef))
                {
                    offhandRequiredFamilyName = EquipmentManager.GetDualWieldGroupDisplayName(mainWeaponDef);
                    ruleText = $"Mão Esquerda: aceita Escudo ou qualquer {offhandRequiredFamilyName} (duplo-clique 2× na mochila também equipa aqui).";
                }
                else if (EquipmentManager.OccupiesBothHands(mainWeaponDef))
                {
                    ruleText = "Mão Esquerda: aceita Escudo ou Arma de 1 Mão (guardará a arma de 2 mãos).";
                }
                else
                {
                    ruleText = "Mão Esquerda: aceita Escudo ou qualquer Arma de 1 Mão.";
                }

                var ruleHint = new Label(ruleText) { name = "equip_offhand_rule_hint" };
                ruleHint.style.fontSize = 10.5f;
                ruleHint.style.color = new Color(0.72f, 0.92f, 1.00f, 0.92f);
                ruleHint.style.whiteSpace = WhiteSpace.Normal;
                ruleHint.style.marginBottom = 6;
                drawer.Add(ruleHint);
            }

            if (_selectedEquipSlot == EquipmentSlot.Pet)
            {
                var inv = _inventory ?? ResolveSession()?.Inventory;
                inv?.MigratePetsFromBag();

                var petBanner = new VisualElement { name = "equip_pet_exclusive_banner" };
                petBanner.style.flexDirection = FlexDirection.Row;
                petBanner.style.flexWrap = Wrap.Wrap;
                petBanner.style.alignItems = Align.Center;
                petBanner.style.justifyContent = Justify.SpaceBetween;
                petBanner.style.marginBottom = 8;
                petBanner.style.paddingTop = 7;
                petBanner.style.paddingBottom = 7;
                petBanner.style.paddingLeft = 9;
                petBanner.style.paddingRight = 9;
                petBanner.style.backgroundColor = new Color(0.035f, 0.035f, 0.035f, 0.96f);
                SetBorderWidth(petBanner.style, 1f);
                SetBorderColor(petBanner.style, new Color(0.949f, 0.792f, 0.400f, 0.78f));
                SetBorderRadius(petBanner.style, 7f);

                var petHintRow = new VisualElement { pickingMode = PickingMode.Ignore };
                petHintRow.style.flexDirection = FlexDirection.Row;
                petHintRow.style.alignItems = Align.Center;
                petHintRow.style.flexGrow = 1;
                petHintRow.style.flexShrink = 1;
                petHintRow.style.minWidth = 0;
                petHintRow.style.marginRight = 8;

                var petIcon = CosmicUi.CreateInlineImageIcon("Textures/UI/Tabs/tab_pets_icon", 18f, "equip_pet_banner_icon");
                if (petIcon != null)
                {
                    petIcon.style.marginRight = 6;
                    petHintRow.Add(petIcon);
                }

                var petHintLbl = new Label(PetsTabLocalization.GetEquipmentSlotPetHint(lang))
                {
                    name = "equip_pet_slot_hint_label",
                    pickingMode = PickingMode.Ignore
                };
                if (markPreLocalized) petHintLbl.userData = PreLocalizedText.Marker;
                petHintLbl.style.fontSize = 10.5f;
                petHintLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
                petHintLbl.style.color = new Color(0.96f, 0.86f, 0.54f, 1f);
                petHintLbl.style.whiteSpace = WhiteSpace.Normal;
                petHintLbl.style.flexShrink = 1;
                petHintRow.Add(petHintLbl);
                petBanner.Add(petHintRow);

                var openPetsBtn = new Button(() => SelectTab(CharacterModalTab.Pets))
                {
                    name = "btn_equip_open_pets_tab",
                    text = PetsTabLocalization.GetOpenPetsTabButtonLabel(lang)
                };
                if (markPreLocalized) openPetsBtn.userData = PreLocalizedText.Marker;
                openPetsBtn.style.flexShrink = 0;
                openPetsBtn.style.height = 28;
                openPetsBtn.style.paddingLeft = 10;
                openPetsBtn.style.paddingRight = 10;
                openPetsBtn.style.paddingTop = 0;
                openPetsBtn.style.paddingBottom = 0;
                openPetsBtn.style.fontSize = 10.5f;
                openPetsBtn.style.unityFontStyleAndWeight = FontStyle.Bold;
                openPetsBtn.style.color = new Color(1.00f, 0.90f, 0.56f, 1f);
                openPetsBtn.style.whiteSpace = WhiteSpace.NoWrap;
                openPetsBtn.style.backgroundColor = new Color(0.075f, 0.068f, 0.045f, 0.96f);
                SetBorderWidth(openPetsBtn.style, 1.2f);
                SetBorderColor(openPetsBtn.style, new Color(0.949f, 0.792f, 0.400f, 0.88f));
                SetBorderRadius(openPetsBtn.style, 6f);
                openPetsBtn.RegisterCallback<PointerEnterEvent>(_ =>
                {
                    openPetsBtn.style.backgroundColor = new Color(0.13f, 0.11f, 0.06f, 0.98f);
                    SetBorderColor(openPetsBtn.style, CosmicTheme.Gold);
                });
                openPetsBtn.RegisterCallback<PointerLeaveEvent>(_ =>
                {
                    openPetsBtn.style.backgroundColor = new Color(0.075f, 0.068f, 0.045f, 0.96f);
                    SetBorderColor(openPetsBtn.style, new Color(0.949f, 0.792f, 0.400f, 0.88f));
                });
                petBanner.Add(openPetsBtn);

                drawer.Add(petBanner);
            }

            var candidates = CollectContextualEquippableItems();
            if (candidates.Count == 0)
            {
                string emptyText = _selectedEquipSlot == EquipmentSlot.Shield
                    ? (!string.IsNullOrEmpty(offhandRequiredFamilyName)
                        ? $"Nenhum Escudo ou {offhandRequiredFamilyName} disponível na mochila."
                        : "Nenhum Escudo ou Arma de 1 Mão disponível na mochila.")
                    : (isPetDrawer
                        ? FormatNoPetAvailableInCollection(lang)
                        : $"Nenhum item de {slotName} disponível na mochila.");
                var emptyLbl = new Label(emptyText);
                if (isPetDrawer && markPreLocalized)
                    emptyLbl.userData = PreLocalizedText.Marker;
                emptyLbl.style.fontSize = 12;
                emptyLbl.style.color = CosmicTheme.TextMuted;
                emptyLbl.style.whiteSpace = WhiteSpace.Normal;
                emptyLbl.style.marginTop = 6;
                drawer.Add(emptyLbl);
                return drawer;
            }

            string subHintText = isPetDrawer && lang != GameLanguage.BR
                ? FormatClickToEquipImmediately(lang)
                : "Clique no item para equipar imediatamente:";
            var subHint = new Label(subHintText);
            if (isPetDrawer && markPreLocalized)
                subHint.userData = PreLocalizedText.Marker;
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

            EquipmentSlot drawerTargetSlot = _equipFilterBySlot ? _selectedEquipSlot : EquipmentSlot.None;

            for (int i = 0; i < candidates.Count; i++)
            {
                var (itemId, def, qty) = candidates[i];
                string capId = itemId;
                bool isHistorical = def != null && def.IsHistorical;
                bool isBossUnique = !isHistorical && BossUniqueItemRules.IsBossExclusive(def);
                Color histRose = new Color(HistoricalItemRules.ColorR, HistoricalItemRules.ColorG, HistoricalItemRules.ColorB, 1f);
                Color histGold = new Color(HistoricalItemRules.AccentR, HistoricalItemRules.AccentG, HistoricalItemRules.AccentB, 1f);
                Color bossCrimson = new Color(BossUniqueItemRules.PrimaryR, BossUniqueItemRules.PrimaryG, BossUniqueItemRules.PrimaryB, 1f);
                Color bossGold = new Color(BossUniqueItemRules.GoldAccentR, BossUniqueItemRules.GoldAccentG, BossUniqueItemRules.GoldAccentB, 1f);
                Color tierColor = isHistorical ? histRose : (isBossUnique ? bossCrimson : GetTierHighlightColor(def.RarityTier));
                bool hasTierAccent = isHistorical || isBossUnique || def.RarityTier >= EquipmentRarityTier.Legendary;
                ItemComparisonType compType = _unit != null
                    ? ItemHoverComparisonEngine.ResolveInventoryComparisonType(def, _unit, drawerTargetSlot)
                    : ItemComparisonType.None;
                Color idleBorderColor = hasTierAccent ? tierColor : ResolveEquipmentCardCompareBorder(compType);

                var card = new VisualElement { name = $"equip_bag_card_{itemId}" };
                card.style.flexDirection = FlexDirection.Row;
                card.style.alignItems = Align.Center;
                card.style.marginBottom = 6;
                card.style.paddingTop = 6; card.style.paddingBottom = 6;
                card.style.paddingLeft = 8; card.style.paddingRight = 10;
                card.style.backgroundColor = isBossUnique
                    ? new Color(BossUniqueItemRules.BgR, BossUniqueItemRules.BgG, BossUniqueItemRules.BgB, 0.92f)
                    : EquipCardDarkBg;
                SetBorderWidth(card.style, (isHistorical || isBossUnique) ? 1.5f : 1.2f);
                SetBorderColor(card.style, idleBorderColor);
                SetBorderRadius(card.style, 7f);

                card.Add(BuildMiniEquipIcon(itemId, def, 44f, showCompareArrow: true, compareSlot: drawerTargetSlot));

                var info = new VisualElement();
                info.style.flexGrow = 1; info.style.flexShrink = 1; info.style.minWidth = 0;
                int candLv = BlacksmithEnchantAndDismantleSystem.IsWeaponOrShield(def)
                    ? (ResolveSession()?.WeaponEnchants?.GetEnhanceLevel(itemId) ?? 0)
                    : 0;
                bool isPetCandidate = def != null && HistoricalItemRules.IsPet(def);
                string rawCandName = isPetCandidate
                    ? PetsTabLocalization.ResolveLocalizedPetDisplayName(def, lang)
                    : def.Name;
                string candTitle = candLv > 0 ? $"{rawCandName} +{candLv}" : rawCandName;
                var nLbl = new Label(qty > 1 ? $"{candTitle} x{qty}" : candTitle);
                if (isPetCandidate && markPreLocalized)
                    nLbl.userData = PreLocalizedText.Marker;
                nLbl.style.fontSize = 12; nLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
                nLbl.style.color = isHistorical ? histRose : (isBossUnique ? bossGold : (def.RarityTier >= EquipmentRarityTier.Legendary ? tierColor : CosmicTheme.TextTitle));
                nLbl.style.whiteSpace = WhiteSpace.Normal;   // nome completo (quebra em 2 linhas) em vez de reticências; o card tem altura automática
                info.Add(nLbl);
                if (isHistorical)
                {
                    var histPill = new Label("◆ " + HistoricalItemRules.TierLabel(UiLang)) { name = $"equip_bag_historical_badge_{itemId}", pickingMode = PickingMode.Ignore };
                    histPill.style.alignSelf = Align.FlexStart;
                    histPill.style.fontSize = 9;
                    histPill.style.unityFontStyleAndWeight = FontStyle.Bold;
                    histPill.style.color = histRose;
                    histPill.style.backgroundColor = new Color(0.03f, 0.03f, 0.03f, 0.95f);
                    histPill.style.paddingLeft = 6; histPill.style.paddingRight = 6;
                    histPill.style.paddingTop = 1; histPill.style.paddingBottom = 1;
                    histPill.style.marginTop = 2; histPill.style.marginBottom = 2;
                    SetBorderWidth(histPill.style, 1f);
                    SetBorderColor(histPill.style, histGold);
                    SetBorderRadius(histPill.style, 4f);
                    info.Add(histPill);
                }
                else if (isBossUnique)
                {
                    var bossPill = new Label(BossUniqueItemRules.TierBadgePt) { name = $"equip_bag_boss_badge_{itemId}", pickingMode = PickingMode.Ignore };
                    bossPill.style.alignSelf = Align.FlexStart;
                    bossPill.style.fontSize = 9;
                    bossPill.style.unityFontStyleAndWeight = FontStyle.Bold;
                    bossPill.style.color = bossGold;
                    bossPill.style.backgroundColor = new Color(0.42f, 0.06f, 0.14f, 0.95f);
                    bossPill.style.paddingLeft = 6; bossPill.style.paddingRight = 6;
                    bossPill.style.paddingTop = 1; bossPill.style.paddingBottom = 1;
                    bossPill.style.marginTop = 2; bossPill.style.marginBottom = 2;
                    SetBorderWidth(bossPill.style, 1f);
                    SetBorderColor(bossPill.style, bossCrimson);
                    SetBorderRadius(bossPill.style, 4f);
                    info.Add(bossPill);
                }
                int candHolderLevel = _unit != null ? _unit.Level : UniqueWeaponScalingSystem.MaxCharacterLevel;
                var sLbl = new Label(isPetCandidate
                    ? BuildEquipSlotPetShortBonusText(def, lang, candHolderLevel)
                    : BuildItemShortBonusText(def, candHolderLevel));
                if (isPetCandidate && markPreLocalized)
                    sLbl.userData = PreLocalizedText.Marker;
                sLbl.style.fontSize = 10; sLbl.style.color = new Color(0.72f, 0.88f, 0.98f);
                sLbl.style.whiteSpace = WhiteSpace.Normal;
                info.Add(sLbl);
                var candMastery = WeaponMasteryXpBarView.Build(ResolveSession()?.WeaponEnchants, def, WeaponMasteryBarSize.Compact);
                if (candMastery != null) info.Add(candMastery);
                card.Add(info);

                var rightCol = new VisualElement { pickingMode = PickingMode.Ignore };
                rightCol.style.flexDirection = FlexDirection.Column;
                rightCol.style.alignItems = Align.FlexEnd;
                rightCol.style.justifyContent = Justify.Center;
                rightCol.style.marginLeft = 8;
                rightCol.style.flexShrink = 0;

                if (compType != ItemComparisonType.None)
                {
                    var cmpPill = BuildEquipmentDrawerComparisonPill(itemId, compType, lang);
                    if (cmpPill != null)
                    {
                        cmpPill.style.marginBottom = 4;
                        rightCol.Add(cmpPill);
                    }
                }

                string eqBadgeText = isPetCandidate && lang != GameLanguage.BR
                    ? FormatEquipActionWord(lang)
                    : "EQUIPAR";
                var eqBadge = new Label(eqBadgeText) { name = $"equip_bag_action_{itemId}", pickingMode = PickingMode.Ignore };
                if (isPetCandidate && markPreLocalized)
                    eqBadge.userData = PreLocalizedText.Marker;
                eqBadge.style.fontSize = 10;
                eqBadge.style.unityFontStyleAndWeight = FontStyle.Bold;
                eqBadge.style.color = isHistorical ? histRose : CosmicTheme.Cyan;
                rightCol.Add(eqBadge);
                card.Add(rightCol);

                card.RegisterCallback<PointerEnterEvent>(evt =>
                {
                    _hoveredEquipCandidateId = capId;
                    SetBorderColor(card.style, CosmicTheme.Cyan);
                    card.style.backgroundColor = new Color(0.065f, 0.065f, 0.065f, 0.95f);
                    RefreshEquipmentLivePreview();
                    if (def != null && !IsItemContextMenuOpen)
                        ShowHoverComparisonTooltipForSlot(def, qty, evt.position, drawerTargetSlot);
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
                    SetBorderColor(card.style, idleBorderColor);
                    card.style.backgroundColor = isBossUnique
                        ? new Color(BossUniqueItemRules.BgR, BossUniqueItemRules.BgG, BossUniqueItemRules.BgB, 0.92f)
                        : EquipCardDarkBg;
                    RefreshEquipmentLivePreview();
                    HideHoverComparisonTooltip();
                });
                card.RegisterCallback<PointerDownEvent>(evt =>
                {
                    HideHoverComparisonTooltip();
                    if (evt.button == 0 || evt.button == 1)
                    {
                        evt.StopPropagation();
                        EquipItemWithOrbitalFeedback(capId, drawerTargetSlot);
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
            bar.style.backgroundColor = new Color(0f, 0f, 0f, 0.96f);
            SetBorderWidth(bar.style, 1f);
            SetBorderColor(bar.style, new Color(1f, 1f, 1f, 0.14f));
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
            resRow.style.borderTopColor = new Color(1f, 1f, 1f, 0.10f);
            resRow.style.paddingTop = 4;

            var resTitle = new Label("RESISTÊNCIAS") { pickingMode = PickingMode.Ignore };
            resTitle.style.fontSize = 9.5f;
            resTitle.style.unityFontStyleAndWeight = FontStyle.Bold;
            resTitle.style.color = new Color(0.84f, 0.84f, 0.84f, 0.92f);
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
            var setInfo = EvaluateEquippedSetProgress(_unit);
            ArmorSetBonusesPanelView.Rebuild(
                host,
                _unit,
                setInfo,
                hoveredCandidate,
                _equipSetPanelExpanded,
                () =>
                {
                    _equipSetPanelExpanded = !_equipSetPanelExpanded;
                    RebuildEquipmentSetPanel(host, hoveredCandidate);
                });
        }

        private int CountEquippableBagMatchesForSlot(EquipmentSlot slot)
        {
            if (_inventory == null) return 0;
            int count = 0;
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            if (slot == EquipmentSlot.Pet)
            {
                _inventory.MigratePetsFromBag();
                var ownedPets = _inventory.GetDistinctOwnedPetIds();
                if (ownedPets != null)
                {
                    for (int i = 0; i < ownedPets.Count; i++)
                    {
                        string petId = ownedPets[i];
                        if (string.IsNullOrEmpty(petId)) continue;
                        string normId = petId.Trim();
                        var def = ItemCatalog.Get(normId) ?? ItemCatalog.Get(normId.ToLowerInvariant());
                        if (def == null || def.EquipSlot != EquipmentSlot.Pet) continue;
                        if (!seen.Add(def.Id)) continue;
                        if (DoesItemMatchSlotFilter(def, slot, _unit))
                            count++;
                    }
                }
            }

            if (_inventory.HistoricalStacks != null)
            {
                for (int i = 0; i < _inventory.HistoricalStacks.Count; i++)
                {
                    var st = _inventory.HistoricalStacks[i];
                    if (st == null || string.IsNullOrEmpty(st.ItemId) || st.Quantity <= 0) continue;
                    var def = ItemCatalog.Get(st.ItemId) ?? ItemCatalog.Get(st.ItemId.ToLowerInvariant());
                    if (def == null || def.EquipSlot == EquipmentSlot.None || def.EquipSlot == EquipmentSlot.Backpack) continue;
                    string canonicalId = def.Id;
                    if (!seen.Add(canonicalId)) continue;
                    if (DoesItemMatchSlotFilter(def, slot, _unit))
                        count++;
                }
            }

            if (_inventory.GridPlacements != null)
            {
                for (int i = 0; i < _inventory.GridPlacements.Count; i++)
                {
                    var p = _inventory.GridPlacements[i];
                    if (p == null || string.IsNullOrEmpty(p.ItemId) || p.Quantity <= 0) continue;
                    if (!seen.Add(p.ItemId)) continue;
                    var def = ItemCatalog.Get(p.ItemId);
                    if (def != null && DoesItemMatchSlotFilter(def, slot, _unit))
                        count++;
                }
            }
            return count;
        }

        private List<(string itemId, ItemDefinition def, int qty)> CollectContextualEquippableItems()
        {
            var result = new List<(string, ItemDefinition, int)>();
            if (_inventory == null) return result;
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            if (!_equipFilterBySlot || _selectedEquipSlot == EquipmentSlot.Pet)
            {
                _inventory.MigratePetsFromBag();
                var ownedPets = _inventory.GetDistinctOwnedPetIds();
                if (ownedPets != null)
                {
                    for (int i = 0; i < ownedPets.Count; i++)
                    {
                        string petId = ownedPets[i];
                        if (string.IsNullOrEmpty(petId)) continue;
                        string normId = petId.Trim();
                        var def = ItemCatalog.Get(normId) ?? ItemCatalog.Get(normId.ToLowerInvariant());
                        if (def == null || def.EquipSlot != EquipmentSlot.Pet) continue;
                        string canonicalId = def.Id;
                        if (!seen.Add(canonicalId)) continue;
                        if (_equipFilterBySlot && !DoesItemMatchSlotFilter(def, _selectedEquipSlot, _unit)) continue;
                        int qty = _inventory.GetCount(canonicalId);
                        if (qty > 0)
                            result.Add((canonicalId, def, qty));
                    }
                }
            }

            if (_inventory.HistoricalStacks != null)
            {
                for (int i = 0; i < _inventory.HistoricalStacks.Count; i++)
                {
                    var st = _inventory.HistoricalStacks[i];
                    if (st == null || string.IsNullOrEmpty(st.ItemId) || st.Quantity <= 0) continue;
                    var def = ItemCatalog.Get(st.ItemId) ?? ItemCatalog.Get(st.ItemId.ToLowerInvariant());
                    if (def == null || def.EquipSlot == EquipmentSlot.None || def.EquipSlot == EquipmentSlot.Backpack) continue;
                    string canonicalId = def.Id;
                    if (!seen.Add(canonicalId)) continue;
                    if (_equipFilterBySlot && !DoesItemMatchSlotFilter(def, _selectedEquipSlot, _unit)) continue;
                    int qty = _inventory.GetCount(canonicalId);
                    if (qty > 0)
                        result.Add((canonicalId, def, qty));
                }
            }

            if (_inventory.GridPlacements != null)
            {
                for (int i = 0; i < _inventory.GridPlacements.Count; i++)
                {
                    var p = _inventory.GridPlacements[i];
                    if (p == null || string.IsNullOrEmpty(p.ItemId) || p.Quantity <= 0) continue;
                    if (!seen.Add(p.ItemId)) continue;
                    var def = ItemCatalog.Get(p.ItemId);
                    if (def == null || def.EquipSlot == EquipmentSlot.None || def.EquipSlot == EquipmentSlot.Backpack) continue;
                    if (_equipFilterBySlot && !DoesItemMatchSlotFilter(def, _selectedEquipSlot, _unit)) continue;
                    result.Add((p.ItemId, def, _inventory.GetCount(p.ItemId)));
                }
            }
            return result;
        }

        private static bool DoesItemMatchSlotFilter(ItemDefinition def, EquipmentSlot filterSlot, CombatUnitState unit)
        {
            if (def == null) return false;
            if (filterSlot == EquipmentSlot.Shield)
                return EquipmentManager.CanEquipInSlot(unit, def, EquipmentSlot.Shield, out _);
            if (def.EquipSlot == filterSlot) return true;
            if ((filterSlot == EquipmentSlot.Ring || filterSlot == EquipmentSlot.Ring2)
                && (def.EquipSlot == EquipmentSlot.Ring || def.EquipSlot == EquipmentSlot.Ring2 || def.EquipSlot == EquipmentSlot.Accessory))
                return true;
            return false;
        }

        private void RefreshEquipmentLivePreview()
        {
            string activeCandidateId = !string.IsNullOrEmpty(_hoveredEquipCandidateId)
                ? _hoveredEquipCandidateId
                : _selectedEquipCandidateId;
            ItemDefinition candidateDef = ResolveEquipCatalogItem(activeCandidateId);

            EquipmentSlot previewTargetSlot = _equipFilterBySlot ? _selectedEquipSlot : EquipmentSlot.None;
            var statLines = ComputeEquipPreviewStatLines(_unit, candidateDef, out int elemResistDelta, previewTargetSlot);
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
                pill.style.backgroundColor = new Color(0.024f, 0.024f, 0.024f, 0.90f);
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
        private void EquipItemWithOrbitalFeedback(string itemId, EquipmentSlot targetSlot = EquipmentSlot.None)
        {
            if (_unit == null || string.IsNullOrEmpty(itemId)) return;
            var def = ResolveEquipCatalogItem(itemId);
            if (def == null) return;

            if (TryEquipItemWithStatBanner(itemId, out string msg, targetSlot))
            {
                _selectedEquipSlot = targetSlot != EquipmentSlot.None ? targetSlot : def.EquipSlot;
                _selectedEquipCandidateId = "";
                _hoveredEquipCandidateId = "";
                _equipDrawerErrorMessage = "";
                _equipSlotDrawerOpen = false;
                _equipFilterBySlot = false;
                _heroStage?.RefreshEquippedLoadout(_unit);
                RefreshActiveTabContent();
            }
            else
            {
                string errMsg = string.IsNullOrEmpty(msg)
                    ? PlanetDiscover.Core.LocalizationCatalog.T("Não foi possível equipar este item.", "Could not equip this item.")
                    : msg;
                _equipDrawerErrorMessage = errMsg;
                PotionActivationAlertModal.ShowEquipmentActionBlocked(def, _unit, _inventory ?? ResolveSession()?.Inventory, errMsg, isUnequip: false);
                _feedback?.ShowToast(errMsg, CombatFeedbackStyle.NormalDamage, 2.2f);
                RefreshActiveTabContent();
            }
        }

        private void UnequipSlotWithOrbitalFeedback(EquipmentSlot slot)
        {
            if (_unit == null) return;
            var inv = _inventory ?? ResolveSession()?.Inventory;
            string currentEquippedId = EquipmentManager.GetEquippedItemId(_unit, slot);
            if (EquipmentManager.UnequipSlot(_unit, slot, inv, out string msg))
            {
                _equipDrawerErrorMessage = "";
                ResolveSession()?.SyncSquadWeaponMasteryBonuses();
                _selectedEquipCandidateId = "";
                _hoveredEquipCandidateId = "";
                _heroStage?.RefreshEquippedLoadout(_unit);
                NotifyUnitEquipmentChanged();
                TriggerPedestalEnergyPulse(slot);
                if (!string.IsNullOrEmpty(msg))
                    _feedback?.ShowToast(msg, CombatFeedbackStyle.AchievementToast, 1.8f);
                RefreshActiveTabContent();
            }
            else
            {
                string errMsg = string.IsNullOrEmpty(msg)
                    ? PlanetDiscover.Core.LocalizationCatalog.T("Não foi possível desequipar este item.", "Could not unequip this item.")
                    : msg;
                _equipDrawerErrorMessage = errMsg;
                PotionActivationAlertModal.ShowEquipmentActionBlocked(
                    !string.IsNullOrEmpty(currentEquippedId)
                        ? (ItemCatalog.Get(currentEquippedId) ?? ItemCatalog.Get(currentEquippedId.Trim().ToLowerInvariant()))
                        : null,
                    _unit, inv, errMsg, isUnequip: true);
                _feedback?.ShowToast(errMsg, CombatFeedbackStyle.NormalDamage, 2.4f);
                RefreshActiveTabContent();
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

        private static Color ResolveEquipmentBorderAccentColor(ItemDefinition def)
        {
            if (def == null) return EquipSubtleBorder;
            if (def.IsHistorical)
                return new Color(HistoricalItemRules.ColorR, HistoricalItemRules.ColorG, HistoricalItemRules.ColorB, 1f);
            if (BossUniqueItemRules.IsBossExclusive(def))
                return new Color(BossUniqueItemRules.PrimaryR, BossUniqueItemRules.PrimaryG, BossUniqueItemRules.PrimaryB, 1f);
            if (def.RarityTier >= EquipmentRarityTier.Legendary)
                return GetTierHighlightColor(def.RarityTier);
            return EquipSubtleBorder;
        }

        private VisualElement BuildMiniEquipIcon(string itemId, ItemDefinition def, float size, bool showCompareArrow = false, EquipmentSlot compareSlot = EquipmentSlot.None)
        {
            var box = new VisualElement();
            box.style.width = size;
            box.style.height = size;
            box.style.marginRight = 8;
            box.style.flexShrink = 0;
            box.style.position = Position.Relative;
            box.style.overflow = Overflow.Hidden;
            box.style.backgroundColor = new Color(0f, 0f, 0f, 0.94f);
            box.style.justifyContent = Justify.Center;
            box.style.alignItems = Align.Center;
            SetBorderWidth(box.style, (def != null && def.IsHistorical) ? 1.4f : 1f);
            SetBorderColor(box.style, ResolveEquipmentBorderAccentColor(def));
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
            if (showCompareArrow)
            {
                TryAttachEquipComparisonArrow(box, def, _unit, isLargeTile: false, compareSlot: compareSlot, compactOverlay: true);
            }
            return box;
        }

        private static Color ResolveEquipmentCardCompareBorder(ItemComparisonType compType)
        {
            switch (compType)
            {
                case ItemComparisonType.Better:
                    return new Color(0.24f, 0.88f, 0.52f, 0.52f);
                case ItemComparisonType.Equal:
                    return new Color(0.98f, 0.78f, 0.28f, 0.54f);
                case ItemComparisonType.Worse:
                    return new Color(0.92f, 0.36f, 0.42f, 0.46f);
                default:
                    return EquipSubtleBorder;
            }
        }

        private static VisualElement BuildEquipmentDrawerComparisonPill(
            string itemId,
            ItemComparisonType compType,
            GameLanguage lang)
        {
            if (compType == ItemComparisonType.None)
                return null;

            string shortLabel = ItemComparisonLocalization.GetComparisonTypeShortLabel(compType, lang);
            if (string.IsNullOrEmpty(shortLabel))
                return null;

            Color borderColor;
            Color bgColor;
            Color textColor;
            switch (compType)
            {
                case ItemComparisonType.Better:
                    borderColor = new Color(0.24f, 0.96f, 0.56f, 0.80f);
                    bgColor = new Color(0.04f, 0.10f, 0.04f, 0.94f);
                    textColor = new Color(0.32f, 0.98f, 0.64f, 1.00f);
                    break;
                case ItemComparisonType.Worse:
                    borderColor = new Color(1.00f, 0.36f, 0.44f, 0.80f);
                    bgColor = new Color(0.11f, 0.03f, 0.04f, 0.94f);
                    textColor = new Color(1.00f, 0.48f, 0.54f, 1.00f);
                    break;
                case ItemComparisonType.Equal:
                default:
                    borderColor = new Color(1.00f, 0.80f, 0.28f, 0.84f);
                    bgColor = new Color(0.10f, 0.08f, 0.02f, 0.94f);
                    textColor = new Color(1.00f, 0.84f, 0.36f, 1.00f);
                    break;
            }

            var pill = new VisualElement
            {
                name = $"equip_bag_compare_pill_{itemId}",
                pickingMode = PickingMode.Ignore
            };
            pill.style.flexDirection = FlexDirection.Row;
            pill.style.alignItems = Align.Center;
            pill.style.justifyContent = Justify.Center;
            pill.style.backgroundColor = bgColor;
            pill.style.paddingLeft = 6f;
            pill.style.paddingRight = 6f;
            pill.style.paddingTop = 2f;
            pill.style.paddingBottom = 2f;
            SetBorderWidth(pill.style, 1f);
            SetBorderColor(pill.style, borderColor);
            SetBorderRadius(pill.style, 4f);

            var iconTex = GetEquipCompareBadgeTexture(compType);
            if (iconTex != null)
            {
                var iconImg = new Image
                {
                    image = iconTex,
                    scaleMode = ScaleMode.ScaleToFit,
                    pickingMode = PickingMode.Ignore
                };
                iconImg.style.width = 11f;
                iconImg.style.height = 11f;
                iconImg.style.marginRight = 4f;
                iconImg.style.flexShrink = 0;
                iconImg.style.backgroundColor = Color.clear;
                pill.Add(iconImg);
            }

            var lbl = new Label(shortLabel)
            {
                name = $"equip_bag_compare_label_{itemId}",
                pickingMode = PickingMode.Ignore,
                userData = lang != GameLanguage.BR ? PreLocalizedText.Marker : null
            };
            lbl.style.fontSize = 9.5f;
            lbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            lbl.style.color = textColor;
            lbl.style.whiteSpace = WhiteSpace.NoWrap;
            pill.Add(lbl);
            return pill;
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
                : new Color(0.032f, 0.032f, 0.032f, 0.90f);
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
            Painter2D p,
            Rect r,
            bool equipped,
            bool goldStyle,
            bool selected,
            bool hovered,
            bool hasCustomTex,
            bool hasSiblingGlow = false,
            bool isUnifiedSiblingFull = false,
            Color siblingColor = default,
            Color siblingGlowColor = default)
        {
            if (r.width < 16f || r.height < 10f) return;

            if (!hasCustomTex)
            {
                // Fundo base escuro 100% opaco (texto nunca sobre fundo translúcido)
                Color baseFill = equipped
                    ? (goldStyle ? new Color(0.10f, 0.16f, 0.24f, 1f) : new Color(0.06f, 0.16f, 0.28f, 1f))
                    : (hovered ? new Color(0.060f, 0.060f, 0.060f, 1f) : new Color(0.020f, 0.020f, 0.020f, 1f));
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

                // Faixa de brilho interno suave nas linhas equipadas ou em hover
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

            // Ressonância Irmã limpa & cósmica: quando peças compartilham o mesmo conjunto,
            // desenha aura harmônica interna + filetes de luz sincronizados na cor assinatura do conjunto.
            if (hasSiblingGlow && !selected)
            {
                Color sib = isUnifiedSiblingFull ? siblingGlowColor : siblingColor;
                float washAlpha = isUnifiedSiblingFull ? (hovered ? 0.18f : 0.13f) : (hovered ? 0.11f : 0.065f);
                p.fillColor = new Color(sib.r, sib.g, sib.b, washAlpha);
                p.BeginPath();
                p.MoveTo(new Vector2(7f, 2f));
                p.LineTo(new Vector2(r.width - 7f, 2f));
                p.LineTo(new Vector2(r.width - 2f, 7f));
                p.LineTo(new Vector2(r.width - 2f, r.height - 7f));
                p.LineTo(new Vector2(r.width - 7f, r.height - 2f));
                p.LineTo(new Vector2(7f, r.height - 2f));
                p.LineTo(new Vector2(2f, r.height - 7f));
                p.LineTo(new Vector2(2f, 7f));
                p.ClosePath();
                p.Fill();

                // Filete energético esquerdo + brilho fino no rodapé (efeito irmãos clean)
                p.fillColor = new Color(sib.r, sib.g, sib.b, isUnifiedSiblingFull ? 0.92f : 0.62f);
                p.BeginPath();
                p.MoveTo(new Vector2(2f, 9f));
                p.LineTo(new Vector2(5.2f, 9f));
                p.LineTo(new Vector2(5.2f, r.height - 9f));
                p.LineTo(new Vector2(2f, r.height - 9f));
                p.ClosePath();
                p.Fill();

                if (isUnifiedSiblingFull)
                {
                    p.fillColor = new Color(sib.r, sib.g, sib.b, 0.55f);
                    p.BeginPath();
                    p.MoveTo(new Vector2(16f, r.height - 3.2f));
                    p.LineTo(new Vector2(r.width - 16f, r.height - 3.2f));
                    p.LineTo(new Vector2(r.width - 16f, r.height - 1.2f));
                    p.LineTo(new Vector2(16f, r.height - 1.2f));
                    p.ClosePath();
                    p.Fill();
                }
            }

            if (hasCustomTex && !selected && !hovered && !hasSiblingGlow) return;

            Color border;
            if (selected || (equipped && goldStyle))
                border = new Color(0.94f, 0.78f, 0.36f, 0.96f);
            else if (hasSiblingGlow)
                border = CosmicTheme.WithAlpha(isUnifiedSiblingFull ? siblingGlowColor : siblingColor, isUnifiedSiblingFull ? 0.94f : 0.66f);
            else if (equipped)
                border = new Color(0.32f, 0.86f, 1.00f, 0.90f);
            else if (hovered)
                border = new Color(0.42f, 0.86f, 1.00f, 0.72f);
            else
                border = new Color(0.26f, 0.50f, 0.76f, 0.38f);

            p.lineWidth = (selected || isUnifiedSiblingFull) ? 1.9f : ((equipped || hasSiblingGlow || hovered) ? 1.5f : 1.0f);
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
