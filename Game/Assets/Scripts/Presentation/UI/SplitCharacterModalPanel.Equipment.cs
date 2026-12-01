using System;
using System.Collections.Generic;
using System.Text;
using PlanetDiscover.Core.Combat;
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
        public string SetName;
        public int EquippedPieces;
        public int TotalPieces = 4;
        public string TwoPieceBonus;
        public bool TwoPieceActive;
        public string FourPieceBonus;
        public bool FourPieceActive;
    }

    /// <summary>
    /// Aba AAA "EQUIP." em formato Orbital / Paper Doll:
    /// - 11 espaços hexagonais/chanfrados abraçando o Kael em 2 colunas finas (Armaduras à esquerda, Armas &amp; Acessórios à direita), zero scroll.
    /// - Painel esquerdo com fundo escuro contido (~86% opacidade) para máxima legibilidade, reservando a nebulosa ao palco 3D.
    /// - Inventário contextual filtrado pelo espaço clicado, Cartão de Comparação Equipado vs. Selecionado/Hover com Delta colorido (ex.: ATQ 40 → 46 (+6)),
    ///   bloco discreto de Bônus de Conjunto (1/4 Equipadas) e Rodapé Fixo de Resistências Elementais.
    /// </summary>
    public sealed partial class SplitCharacterModalPanel
    {
        private EquipmentSlot _selectedEquipSlot = EquipmentSlot.Weapon;
        private bool _equipFilterBySlot;
        private bool _equipShowGemsSubView;
        private string _selectedEquipCandidateId = "";
        private string _hoveredEquipCandidateId = "";

        private VisualElement _orbitalLeftCol;
        private VisualElement _orbitalRightCol;
        private VisualElement _equipStatsBarHost;
        private VisualElement _equipComparisonHost;
        private VisualElement _equipResistancesHost;
        private VisualElement _heroPedestalPulseOverlay;
        private float _pedestalPulseStartTime = -10f;
        private const float PedestalPulseDurationSeconds = 0.65f;

        private static readonly (EquipmentSlot Slot, string ShortLabel)[] OrbitalLeftArmorSlots =
        {
            (EquipmentSlot.Headpiece,   "Cabeça"),
            (EquipmentSlot.Armor,       "Peitoral"),
            (EquipmentSlot.Gloves,      "Luvas"),
            (EquipmentSlot.LegShinKnee, "Pernas"),
            (EquipmentSlot.Feet,        "Botas"),
            (EquipmentSlot.Pet,         "Pet")
        };

        private static readonly (EquipmentSlot Slot, string ShortLabel)[] OrbitalRightGearSlots =
        {
            (EquipmentSlot.Weapon,   "Arma"),
            (EquipmentSlot.Shield,   "Escudo"),
            (EquipmentSlot.Necklace, "Colar"),
            (EquipmentSlot.Ring,     "Anel 1"),
            (EquipmentSlot.Ring2,    "Anel 2")
        };

        // Fundo escuro de leitura contida (sem ruído de nebulosa competindo com texto)
        private static readonly Color EquipPanelDarkBg = new Color(0.028f, 0.044f, 0.095f, 0.87f);
        private static readonly Color EquipCardDarkBg = new Color(0.040f, 0.062f, 0.125f, 0.86f);
        private static readonly Color EquipSubtleBorder = new Color(0.28f, 0.42f, 0.64f, 0.42f);
        private static readonly Color DeltaGainColor = new Color(0.26f, 0.94f, 0.58f, 1f);
        private static readonly Color DeltaLossColor = new Color(1.00f, 0.42f, 0.48f, 1f);

        public EquipmentSlot SelectedEquipSlot => _selectedEquipSlot;
        public bool IsEquipFilterBySlotActive => _equipFilterBySlot;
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
            _equipShowGemsSubView = false;
            _hoveredEquipCandidateId = "";
            _selectedEquipCandidateId = "";
            if (IsOpen && _activeTab == CharacterModalTab.Equipment)
                RefreshActiveTabContent();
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
                    candidateDef = null; // já equipado no mesmo espaço
            }

            int dAtk = (candidateDef?.BonusAtk ?? 0) - (currentDef?.BonusAtk ?? 0)
                     + ((candidateDef?.BonusStr ?? 0) - (currentDef?.BonusStr ?? 0)) * 2;
            int dMag = (candidateDef?.BonusMag ?? 0) - (currentDef?.BonusMag ?? 0)
                     + ((candidateDef?.BonusInt ?? 0) - (currentDef?.BonusInt ?? 0)) * 2;
            int dDef = (candidateDef?.BonusDef ?? 0) - (currentDef?.BonusDef ?? 0)
                     + ((candidateDef?.BonusSta ?? 0) - (currentDef?.BonusSta ?? 0));
            int dSpd = (candidateDef?.BonusSpeed ?? 0) - (currentDef?.BonusSpeed ?? 0);
            int dHp  = (candidateDef?.BonusMaxHp ?? 0) - (currentDef?.BonusMaxHp ?? 0)
                     + ((candidateDef?.BonusSta ?? 0) - (currentDef?.BonusSta ?? 0)) * 8;
            int dMp  = (candidateDef?.BonusMaxMp ?? 0) - (currentDef?.BonusMaxMp ?? 0)
                     + ((candidateDef?.BonusInt ?? 0) - (currentDef?.BonusInt ?? 0)) * 4;

            float dResPct = ((candidateDef?.BonusElementalResistPercent ?? 0f) - (currentDef?.BonusElementalResistPercent ?? 0f)) * 100f;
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
            if (unit == null)
            {
                return new EquipmentSetProgressInfo
                {
                    SetName = "Conjunto do Explorador Estelar",
                    EquippedPieces = 0,
                    TotalPieces = 4,
                    TwoPieceBonus = "+6% ATQ e +6% DEF em combate",
                    TwoPieceActive = false,
                    FourPieceBonus = "+12% Resistência Elemental e +10% Ganho de TP",
                    FourPieceActive = false
                };
            }

            EquipmentSlot[] armorSetSlots =
            {
                EquipmentSlot.Headpiece,
                EquipmentSlot.Armor,
                EquipmentSlot.Gloves,
                EquipmentSlot.LegShinKnee,
                EquipmentSlot.Feet
            };

            ItemDefinition anchorArmor = !string.IsNullOrEmpty(unit.EquippedArmorId)
                ? ItemCatalog.Get(unit.EquippedArmorId)
                : null;

            string setName = ResolveSetDisplayName(anchorArmor);
            int targetTier = anchorArmor != null ? (int)anchorArmor.RarityTier : 1;
            ArmorWeightClass targetWeight = anchorArmor != null ? anchorArmor.WeightClass : ArmorWeightClass.Medium;

            int count = 0;
            for (int i = 0; i < armorSetSlots.Length; i++)
            {
                string id = EquipmentManager.GetEquippedItemId(unit, armorSetSlots[i]);
                if (string.IsNullOrEmpty(id)) continue;
                var d = ItemCatalog.Get(id);
                if (d == null) continue;
                if (d == anchorArmor || (int)d.RarityTier == targetTier || (targetWeight != ArmorWeightClass.None && d.WeightClass == targetWeight))
                    count++;
            }
            count = Mathf.Clamp(count, 0, 4);

            string twoBonus;
            string fourBonus;
            switch (targetWeight)
            {
                case ArmorWeightClass.Heavy:
                    twoBonus = "+8% DEF e +40 HP Máximo";
                    fourBonus = "-10% dano físico recebido e firmeza contra empurrão";
                    break;
                case ArmorWeightClass.Light:
                    twoBonus = "+8% MAG e +5% Crítico";
                    fourBonus = "+14% dano elemental e -10% custo de MP";
                    break;
                default:
                    twoBonus = "+6% ATQ e +6% DEF em combate";
                    fourBonus = "+12% Resistência Elemental e +10% Ganho de TP";
                    break;
            }

            return new EquipmentSetProgressInfo
            {
                SetName = setName,
                EquippedPieces = count,
                TotalPieces = 4,
                TwoPieceBonus = twoBonus,
                TwoPieceActive = count >= 2,
                FourPieceBonus = fourBonus,
                FourPieceActive = count >= 4
            };
        }

        private static string ResolveSetDisplayName(ItemDefinition armor)
        {
            if (armor == null || string.IsNullOrEmpty(armor.Name))
                return "Conjunto do Explorador Estelar";

            string n = armor.Name;
            int idxDe = n.IndexOf(" do ", StringComparison.OrdinalIgnoreCase);
            if (idxDe > 0) return "Conjunto" + n.Substring(idxDe);
            int idxDa = n.IndexOf(" da ", StringComparison.OrdinalIgnoreCase);
            if (idxDa > 0) return "Conjunto" + n.Substring(idxDa);
            int idxDe2 = n.IndexOf(" de ", StringComparison.OrdinalIgnoreCase);
            if (idxDe2 > 0) return "Conjunto" + n.Substring(idxDe2);
            return "Conjunto · " + n;
        }

        // =========================================================================
        // 4. ABA DE EQUIPAMENTOS — LAYOUT ORBITAL / PAPER DOLL + LEITURA TÁTICA AAA
        // =========================================================================
        private void BuildEquipmentView(VisualElement root)
        {
            SyncOrbitalEquipmentColumns(visible: true);

            var workspace = new VisualElement { name = "equip_tactical_workspace" };
            workspace.style.flexDirection = FlexDirection.Column;
            workspace.style.flexGrow = 1;
            workspace.style.flexShrink = 1;
            workspace.style.minHeight = 0;
            workspace.style.paddingLeft = workspace.style.paddingRight = 4;

            // --- 1. Cabeçalho + Barra de Atributos com Prévia de Delta ---
            var topBlock = CreateReadableDarkBox("equip_top_stats_block");
            topBlock.style.marginBottom = CosmicTheme.Space8;
            topBlock.style.flexShrink = 0;

            var topHeader = new VisualElement();
            topHeader.style.flexDirection = FlexDirection.Row;
            topHeader.style.justifyContent = Justify.SpaceBetween;
            topHeader.style.alignItems = Align.Center;
            topHeader.style.marginBottom = 6;

            var title = new Label("EQUIPAMENTOS & COMPARAÇÃO TÁTICA");
            title.AddToClassList("pd-title");
            title.style.fontSize = 15;
            title.style.color = CosmicTheme.TextTitle;
            title.style.unityFontStyleAndWeight = FontStyle.Bold;
            title.style.marginBottom = 0;

            var slotHint = new Label(_equipFilterBySlot
                ? $"Filtro ativo: {EquipmentManager.GetSlotDisplayName(_selectedEquipSlot)}"
                : "Clique num espaço ao redor do herói para filtrar");
            slotHint.style.fontSize = 10.5f;
            slotHint.style.color = _equipFilterBySlot ? CosmicTheme.Cyan : CosmicTheme.TextMuted;

            topHeader.Add(title);
            topHeader.Add(slotHint);
            topBlock.Add(topHeader);

            _equipStatsBarHost = new VisualElement { name = "equip_live_stats_bar" };
            _equipStatsBarHost.style.flexDirection = FlexDirection.Row;
            _equipStatsBarHost.style.flexWrap = Wrap.Wrap;
            topBlock.Add(_equipStatsBarHost);
            workspace.Add(topBlock);

            // --- 2. Cartão de Comparação Lado a Lado (Equipado vs. Selecionado/Hover) ---
            _equipComparisonHost = CreateReadableDarkBox("equip_comparison_panel");
            _equipComparisonHost.style.marginBottom = CosmicTheme.Space8;
            _equipComparisonHost.style.flexShrink = 0;
            workspace.Add(_equipComparisonHost);

            // --- 3. Inventário Contextual Filtrado (meio flexível com scroll limpo só se precisar) ---
            var bagSection = CreateReadableDarkBox("equip_contextual_inventory");
            bagSection.style.flexGrow = 1;
            bagSection.style.flexShrink = 1;
            bagSection.style.minHeight = 110;
            bagSection.style.marginBottom = CosmicTheme.Space8;
            BuildContextualEquipmentInventory(bagSection);
            workspace.Add(bagSection);

            // --- 4. Bloco Discreto de Bônus de Conjunto (Set Bonus) ---
            var setBox = BuildSetBonusPanel();
            setBox.style.marginBottom = CosmicTheme.Space8;
            setBox.style.flexShrink = 0;
            workspace.Add(setBox);

            // --- 5. Rodapé Fixo de Resistências Elementais + Atalhos Visíveis ---
            var footerBox = CreateReadableDarkBox("equip_resistances_footer");
            footerBox.style.flexShrink = 0;
            footerBox.style.paddingTop = 6;
            footerBox.style.paddingBottom = 6;

            _equipResistancesHost = new VisualElement { name = "equip_resistances_row" };
            _equipResistancesHost.style.flexDirection = FlexDirection.Row;
            _equipResistancesHost.style.flexWrap = Wrap.Wrap;
            _equipResistancesHost.style.alignItems = Align.Center;
            footerBox.Add(_equipResistancesHost);

            var shortcutHint = new Label("[Q]/[E] Alternar abas  ·  Clique dir.: Equipar / Desequipar rápido  ·  [ESC] Fechar");
            shortcutHint.name = "equip_shortcuts_footer_hint";
            shortcutHint.style.fontSize = 9.5f;
            shortcutHint.style.color = CosmicTheme.TextMuted;
            shortcutHint.style.marginTop = 3;
            footerBox.Add(shortcutHint);

            workspace.Add(footerBox);
            root.Add(workspace);

            // Popula os 3 blocos dinâmicos (Stats Delta, Comparação e Resistências)
            RefreshEquipmentLivePreview();
        }

        private static VisualElement CreateReadableDarkBox(string name)
        {
            var box = new VisualElement { name = name };
            box.style.backgroundColor = EquipPanelDarkBg;
            box.style.paddingLeft = box.style.paddingRight = CosmicTheme.Space12;
            box.style.paddingTop = box.style.paddingBottom = CosmicTheme.Space8;
            SetBorderWidth(box.style, 1f);
            SetBorderColor(box.style, EquipSubtleBorder);
            SetBorderRadius(box.style, 8f);
            return box;
        }

        private string ResolveActivePreviewCandidateId()
        {
            if (!string.IsNullOrEmpty(_hoveredEquipCandidateId)) return _hoveredEquipCandidateId;
            if (!string.IsNullOrEmpty(_selectedEquipCandidateId)) return _selectedEquipCandidateId;
            return "";
        }

        private void RefreshEquipmentLivePreview()
        {
            if (_unit == null) return;

            string candId = ResolveActivePreviewCandidateId();
            var candDef = !string.IsNullOrEmpty(candId) ? ItemCatalog.Get(candId) : null;
            EquipmentSlot focusSlot = candDef != null && candDef.EquipSlot != EquipmentSlot.None
                ? candDef.EquipSlot
                : _selectedEquipSlot;

            var projectedLines = ComputeEquipPreviewStatLines(_unit, candDef, out int elemResDelta);

            // 1. Atualiza barra de atributos com prévia de Delta (verde/vermelho)
            if (_equipStatsBarHost != null)
            {
                _equipStatsBarHost.Clear();
                for (int i = 0; i < projectedLines.Count; i++)
                {
                    var line = projectedLines[i];
                    var pill = new VisualElement { name = $"equip_stat_pill_{line.Label.ToLowerInvariant()}" };
                    pill.style.flexDirection = FlexDirection.Row;
                    pill.style.alignItems = Align.Center;
                    pill.style.paddingLeft = pill.style.paddingRight = 8;
                    pill.style.paddingTop = pill.style.paddingBottom = 3;
                    pill.style.marginRight = 6;
                    pill.style.marginBottom = 4;
                    pill.style.backgroundColor = new Color(0.055f, 0.085f, 0.165f, 0.92f);
                    SetBorderWidth(pill.style, 1f);
                    SetBorderColor(pill.style, line.Delta > 0
                        ? new Color(0.24f, 0.88f, 0.56f, 0.78f)
                        : (line.Delta < 0 ? new Color(0.96f, 0.38f, 0.44f, 0.78f) : new Color(0.25f, 0.38f, 0.58f, 0.48f)));
                    SetBorderRadius(pill.style, 6f);

                    var lbl = new Label(line.FormatDeltaText());
                    lbl.style.fontSize = 11;
                    lbl.style.unityFontStyleAndWeight = FontStyle.Bold;
                    lbl.style.color = line.Delta > 0 ? DeltaGainColor : (line.Delta < 0 ? DeltaLossColor : CosmicTheme.TextTitle);
                    lbl.style.marginTop = lbl.style.marginBottom = 0;
                    pill.Add(lbl);
                    _equipStatsBarHost.Add(pill);
                }
            }

            // 2. Atualiza Cartão de Comparação Equipado vs. Selecionado
            if (_equipComparisonHost != null)
                RebuildEquipmentComparisonContent(_equipComparisonHost, focusSlot, candDef, projectedLines);

            // 3. Atualiza Rodapé Fixo de Resistências Elementais (com delta se houver)
            if (_equipResistancesHost != null)
                RebuildEquipmentResistancesFooter(_equipResistancesHost, elemResDelta);
        }

        private void RebuildEquipmentComparisonContent(
            VisualElement host,
            EquipmentSlot focusSlot,
            ItemDefinition candidateDef,
            List<EquipmentProjectedStatLine> projectedLines)
        {
            host.Clear();
            host.style.flexDirection = FlexDirection.Row;
            host.style.alignItems = Align.Stretch;

            string equippedId = EquipmentManager.GetEquippedItemId(_unit, focusSlot);
            var equippedDef = !string.IsNullOrEmpty(equippedId) ? ItemCatalog.Get(equippedId) : null;

            // --- Metade Esquerda: Item Equipado no Espaço ---
            var leftPane = new VisualElement { name = "equip_compare_equipped" };
            leftPane.style.flexGrow = 1;
            leftPane.style.flexShrink = 1;
            leftPane.style.flexBasis = 0;
            leftPane.style.paddingRight = CosmicTheme.Space12;
            leftPane.style.borderRightWidth = 1;
            leftPane.style.borderRightColor = new Color(0.26f, 0.40f, 0.62f, 0.35f);

            var eqHeader = new Label($"EQUIPADO · {EquipmentManager.GetSlotDisplayName(focusSlot).ToUpperInvariant()}");
            eqHeader.style.fontSize = 9.5f;
            eqHeader.style.unityFontStyleAndWeight = FontStyle.Bold;
            eqHeader.style.color = CosmicTheme.TextMuted;
            eqHeader.style.marginBottom = 4;
            leftPane.Add(eqHeader);

            var eqRow = new VisualElement();
            eqRow.style.flexDirection = FlexDirection.Row;
            eqRow.style.alignItems = Align.Center;

            var eqThumb = BuildMiniEquipIcon(equippedId, equippedDef, 42f);
            eqRow.Add(eqThumb);

            var eqInfo = new VisualElement();
            eqInfo.style.flexGrow = 1;
            eqInfo.style.flexShrink = 1;
            eqInfo.style.minWidth = 0;

            var eqName = new Label(equippedDef != null ? equippedDef.Name : "Espaço vazio");
            eqName.style.fontSize = 12;
            eqName.style.unityFontStyleAndWeight = FontStyle.Bold;
            eqName.style.color = equippedDef != null ? GetTierHighlightColor(equippedDef.RarityTier) : CosmicTheme.TextMuted;
            eqName.style.whiteSpace = WhiteSpace.Normal;

            string eqBonus = equippedDef != null ? BuildItemShortBonusText(equippedDef) : "Clique num item abaixo para equipar.";
            var eqBonusLbl = new Label(eqBonus);
            eqBonusLbl.style.fontSize = 10;
            eqBonusLbl.style.color = new Color(0.76f, 0.86f, 0.94f);
            eqBonusLbl.style.whiteSpace = WhiteSpace.Normal;

            eqInfo.Add(eqName);
            eqInfo.Add(eqBonusLbl);
            eqRow.Add(eqInfo);

            if (!string.IsNullOrEmpty(equippedId) && _inventory != null)
            {
                EquipmentSlot capSlot = focusSlot;
                var unBtn = new Button(() => UnequipSlotWithFeedback(capSlot)) { text = "DESEQUIPAR" };
                unBtn.AddToClassList("pd-btn-secondary");
                unBtn.style.fontSize = 9.5f;
                unBtn.style.height = 26;
                unBtn.style.marginLeft = 6;
                unBtn.style.flexShrink = 0;
                eqRow.Add(unBtn);
            }
            leftPane.Add(eqRow);

            // Faixa de Gemas (0→5) do item equipado no espaço selecionado
            if (!string.IsNullOrEmpty(equippedId))
            {
                int maxGemSlots = GemSocketManager.GetMaxPossibleSlotCount(_unit, focusSlot);
                int unlockedGemSlots = GemSocketManager.GetUnlockedSlotCount(_unit, focusSlot);
                if (maxGemSlots > 0)
                    leftPane.Add(BuildEquipmentGemSocketStrip(focusSlot, unlockedGemSlots, maxGemSlots));
            }

            // --- Metade Direita: Item Selecionado / Prévia com Deltas ---
            var rightPane = new VisualElement { name = "equip_compare_candidate" };
            rightPane.style.flexGrow = 1;
            rightPane.style.flexShrink = 1;
            rightPane.style.flexBasis = 0;
            rightPane.style.paddingLeft = CosmicTheme.Space12;

            var candHeader = new Label(candidateDef != null ? "PRÉVIA DE TROCA (SELECIONADO)" : "COMPARAÇÃO");
            candHeader.style.fontSize = 9.5f;
            candHeader.style.unityFontStyleAndWeight = FontStyle.Bold;
            candHeader.style.color = candidateDef != null ? CosmicTheme.Cyan : CosmicTheme.TextMuted;
            candHeader.style.marginBottom = 4;
            rightPane.Add(candHeader);

            if (candidateDef == null)
            {
                var hintLbl = new Label("Passe o mouse ou clique em um equipamento da bolsa para ver os ganhos e perdas antes de equipar.");
                hintLbl.style.fontSize = 10.5f;
                hintLbl.style.color = CosmicTheme.TextMuted;
                hintLbl.style.whiteSpace = WhiteSpace.Normal;
                rightPane.Add(hintLbl);
            }
            else
            {
                var cRow = new VisualElement();
                cRow.style.flexDirection = FlexDirection.Row;
                cRow.style.alignItems = Align.Center;

                cRow.Add(BuildMiniEquipIcon(candidateDef.Id, candidateDef, 42f));

                var cInfo = new VisualElement();
                cInfo.style.flexGrow = 1;
                cInfo.style.flexShrink = 1;
                cInfo.style.minWidth = 0;

                var cName = new Label(candidateDef.Name);
                cName.style.fontSize = 12;
                cName.style.unityFontStyleAndWeight = FontStyle.Bold;
                cName.style.color = GetTierHighlightColor(candidateDef.RarityTier);
                cName.style.whiteSpace = WhiteSpace.Normal;
                cInfo.Add(cName);

                var deltaFlow = new VisualElement();
                deltaFlow.style.flexDirection = FlexDirection.Row;
                deltaFlow.style.flexWrap = Wrap.Wrap;
                deltaFlow.style.marginTop = 2;

                bool anyDelta = false;
                for (int i = 0; i < projectedLines.Count; i++)
                {
                    var dl = projectedLines[i];
                    if (dl.Delta == 0) continue;
                    anyDelta = true;
                    var dLbl = new Label(dl.FormatDeltaText());
                    dLbl.style.fontSize = 10;
                    dLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
                    dLbl.style.color = dl.Delta > 0 ? DeltaGainColor : DeltaLossColor;
                    dLbl.style.marginRight = 8;
                    deltaFlow.Add(dLbl);
                }
                if (!anyDelta)
                {
                    var sameLbl = new Label(BuildItemShortBonusText(candidateDef));
                    sameLbl.style.fontSize = 10;
                    sameLbl.style.color = new Color(0.76f, 0.86f, 0.94f);
                    deltaFlow.Add(sameLbl);
                }
                cInfo.Add(deltaFlow);
                cRow.Add(cInfo);

                string capId = candidateDef.Id;
                var eqBtn = new Button(() => EquipItemWithOrbitalFeedback(capId)) { text = "EQUIPAR" };
                eqBtn.AddToClassList("pd-btn-gold");
                eqBtn.style.fontSize = 10;
                eqBtn.style.height = 28;
                eqBtn.style.marginLeft = 6;
                eqBtn.style.flexShrink = 0;
                cRow.Add(eqBtn);

                rightPane.Add(cRow);
            }

            host.Add(leftPane);
            host.Add(rightPane);
        }

        private void BuildContextualEquipmentInventory(VisualElement parent)
        {
            // Barra de filtros contextuais
            var filterRow = new VisualElement { name = "equip_filter_row" };
            filterRow.style.flexDirection = FlexDirection.Row;
            filterRow.style.alignItems = Align.Center;
            filterRow.style.flexWrap = Wrap.Wrap;
            filterRow.style.marginBottom = CosmicTheme.Space8;
            filterRow.style.flexShrink = 0;

            var allBtn = CreateCompactFilterChip(
                "Todos os Equipáveis",
                !_equipFilterBySlot && !_equipShowGemsSubView,
                () =>
                {
                    _equipFilterBySlot = false;
                    _equipShowGemsSubView = false;
                    RefreshActiveTabContent();
                });
            allBtn.name = "equip_filter_all";
            filterRow.Add(allBtn);

            var slotFilterBtn = CreateCompactFilterChip(
                EquipmentManager.GetSlotDisplayName(_selectedEquipSlot),
                _equipFilterBySlot && !_equipShowGemsSubView,
                () =>
                {
                    _equipFilterBySlot = true;
                    _equipShowGemsSubView = false;
                    RefreshActiveTabContent();
                });
            slotFilterBtn.name = "equip_filter_slot";
            filterRow.Add(slotFilterBtn);

            var gemsBtn = CreateCompactFilterChip(
                "Gemas & Fusão",
                _equipShowGemsSubView,
                () =>
                {
                    _equipShowGemsSubView = !_equipShowGemsSubView;
                    RefreshActiveTabContent();
                });
            gemsBtn.name = "equip_filter_gems";
            filterRow.Add(gemsBtn);

            parent.Add(filterRow);

            var scroll = new ScrollView(ScrollViewMode.Vertical);
            scroll.name = "equip_contextual_scroll";
            scroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            scroll.verticalScrollerVisibility = ScrollerVisibility.Auto;
            scroll.style.flexGrow = 1;
            scroll.style.flexShrink = 1;
            scroll.style.minHeight = 0;

            if (_equipShowGemsSubView)
            {
                BuildGemInventoryAndFusionSection(scroll);
                parent.Add(scroll);
                return;
            }

            var items = CollectContextualEquippableItems();
            if (items.Count == 0)
            {
                var emptyLbl = new Label(_equipFilterBySlot
                    ? $"Nenhum equipamento para \"{EquipmentManager.GetSlotDisplayName(_selectedEquipSlot)}\" na bolsa."
                    : "Nenhum equipamento sobressalente na bolsa no momento.");
                emptyLbl.style.fontSize = 11.5f;
                emptyLbl.style.color = CosmicTheme.TextMuted;
                emptyLbl.style.marginTop = 8;
                emptyLbl.style.whiteSpace = WhiteSpace.Normal;
                scroll.Add(emptyLbl);
                parent.Add(scroll);
                return;
            }

            var grid = new VisualElement { name = "equip_contextual_grid" };
            grid.style.flexDirection = FlexDirection.Row;
            grid.style.flexWrap = Wrap.Wrap;
            grid.style.justifyContent = Justify.SpaceBetween;

            for (int i = 0; i < items.Count; i++)
            {
                var (itemId, def, qty) = items[i];
                string capId = itemId;
                var capDef = def;
                bool isSelected = string.Equals(_selectedEquipCandidateId, itemId, StringComparison.OrdinalIgnoreCase);
                bool isHighRarity = def.RarityTier >= EquipmentRarityTier.Legendary;
                Color tierColor = GetTierHighlightColor(def.RarityTier);

                var card = new VisualElement { name = $"equip_bag_card_{itemId}" };
                card.style.width = Length.Percent(49f);
                card.style.flexDirection = FlexDirection.Row;
                card.style.alignItems = Align.Center;
                card.style.paddingLeft = card.style.paddingRight = 8;
                card.style.paddingTop = card.style.paddingBottom = 6;
                card.style.marginBottom = 6;
                card.style.backgroundColor = isSelected
                    ? new Color(0.08f, 0.14f, 0.26f, 0.94f)
                    : EquipCardDarkBg;
                SetBorderWidth(card.style, isSelected || isHighRarity ? 1.5f : 1f);
                SetBorderColor(card.style, isSelected
                    ? CosmicTheme.Cyan
                    : (isHighRarity ? tierColor : EquipSubtleBorder));
                SetBorderRadius(card.style, 7f);

                card.Add(BuildMiniEquipIcon(itemId, def, 38f));

                var info = new VisualElement();
                info.style.flexGrow = 1;
                info.style.flexShrink = 1;
                info.style.minWidth = 0;

                var nameLbl = new Label(qty > 1 ? $"{def.Name} x{qty}" : def.Name);
                nameLbl.style.fontSize = 11;
                nameLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
                nameLbl.style.color = isHighRarity ? tierColor : CosmicTheme.TextTitle;
                nameLbl.style.whiteSpace = WhiteSpace.Normal;

                var subLbl = new Label($"{EquipmentManager.GetSlotDisplayName(def.EquipSlot)} · {BuildItemShortBonusText(def)}");
                subLbl.style.fontSize = 9.5f;
                subLbl.style.color = CosmicTheme.TextMuted;
                subLbl.style.whiteSpace = WhiteSpace.Normal;

                info.Add(nameLbl);
                info.Add(subLbl);
                card.Add(info);

                // Hover: brilho apenas como informação + prévia imediata de Delta sem reconstruir a lista
                card.RegisterCallback<PointerEnterEvent>(_ =>
                {
                    _hoveredEquipCandidateId = capId;
                    SetBorderColor(card.style, CosmicTheme.Cyan);
                    card.style.backgroundColor = new Color(0.08f, 0.15f, 0.28f, 0.95f);
                    RefreshEquipmentLivePreview();
                });
                card.RegisterCallback<PointerLeaveEvent>(_ =>
                {
                    if (string.Equals(_hoveredEquipCandidateId, capId, StringComparison.OrdinalIgnoreCase))
                        _hoveredEquipCandidateId = "";
                    bool selNow = string.Equals(_selectedEquipCandidateId, capId, StringComparison.OrdinalIgnoreCase);
                    SetBorderColor(card.style, selNow ? CosmicTheme.Cyan : (isHighRarity ? tierColor : EquipSubtleBorder));
                    card.style.backgroundColor = selNow ? new Color(0.08f, 0.14f, 0.26f, 0.94f) : EquipCardDarkBg;
                    RefreshEquipmentLivePreview();
                });
                card.RegisterCallback<PointerDownEvent>(evt =>
                {
                    if (evt.button == 1)
                    {
                        evt.StopPropagation();
                        EquipItemWithOrbitalFeedback(capId);
                        return;
                    }
                    if (evt.button == 0)
                    {
                        evt.StopPropagation();
                        if (string.Equals(_selectedEquipCandidateId, capId, StringComparison.OrdinalIgnoreCase) && evt.clickCount >= 2)
                        {
                            EquipItemWithOrbitalFeedback(capId);
                            return;
                        }
                        _selectedEquipCandidateId = capId;
                        _selectedEquipSlot = capDef.EquipSlot;
                        RefreshActiveTabContent();
                    }
                });

                grid.Add(card);
            }

            scroll.Add(grid);
            parent.Add(scroll);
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

        private VisualElement BuildSetBonusPanel()
        {
            var setInfo = EvaluateEquippedSetProgress(_unit);
            var box = CreateReadableDarkBox("equip_set_bonus_panel");
            box.style.paddingTop = 6;
            box.style.paddingBottom = 6;

            var hdr = new VisualElement();
            hdr.style.flexDirection = FlexDirection.Row;
            hdr.style.justifyContent = Justify.SpaceBetween;
            hdr.style.alignItems = Align.Center;
            hdr.style.marginBottom = 3;

            var titleLbl = new Label($"{setInfo.SetName} ({setInfo.EquippedPieces}/{setInfo.TotalPieces} Equipadas)");
            titleLbl.name = "equip_set_bonus_title";
            titleLbl.style.fontSize = 11.5f;
            titleLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            titleLbl.style.color = setInfo.TwoPieceActive ? CosmicTheme.Gold : new Color(0.86f, 0.90f, 0.96f);

            var gear = _unit != null ? GearPassiveEffectsEngine.Evaluate(_unit) : null;
            string passiveSummary = gear != null ? BuildGearPassiveSummaryText(gear) : "";
            hdr.Add(titleLbl);
            box.Add(hdr);

            var bonusesRow = new VisualElement();
            bonusesRow.style.flexDirection = FlexDirection.Row;
            bonusesRow.style.flexWrap = Wrap.Wrap;

            var b2 = new Label($"{(setInfo.TwoPieceActive ? "◆" : "◇")} (2 peças): {setInfo.TwoPieceBonus}");
            b2.style.fontSize = 10;
            b2.style.color = setInfo.TwoPieceActive ? DeltaGainColor : CosmicTheme.TextMuted;
            b2.style.marginRight = 14;

            var b4 = new Label($"{(setInfo.FourPieceActive ? "◆" : "◇")} (4 peças): {setInfo.FourPieceBonus}");
            b4.style.fontSize = 10;
            b4.style.color = setInfo.FourPieceActive ? CosmicTheme.Gold : CosmicTheme.TextMuted;

            bonusesRow.Add(b2);
            bonusesRow.Add(b4);
            box.Add(bonusesRow);

            if (!string.IsNullOrEmpty(passiveSummary))
            {
                var pLbl = new Label(passiveSummary);
                pLbl.style.fontSize = 10;
                pLbl.style.color = new Color(0.45f, 0.94f, 0.78f);
                pLbl.style.whiteSpace = WhiteSpace.Normal;
                pLbl.style.marginTop = 2;
                box.Add(pLbl);
            }
            return box;
        }

        private void RebuildEquipmentResistancesFooter(VisualElement host, int elemResistDeltaPct)
        {
            host.Clear();
            var r = _unit != null ? _unit.Resistances : new ElementalResistanceProfile();
            int baseBonus = _unit != null ? Mathf.RoundToInt(_unit.EquippedAllElementalResistBonusPercent * 100f) : 0;

            var tag = new Label("RESISTÊNCIAS:");
            tag.style.fontSize = 10;
            tag.style.unityFontStyleAndWeight = FontStyle.Bold;
            tag.style.color = CosmicTheme.TextMuted;
            tag.style.marginRight = 8;
            tag.style.marginBottom = 4;
            host.Add(tag);

            string deltaStr = elemResistDeltaPct > 0 ? $"+{elemResistDeltaPct}%" : (elemResistDeltaPct < 0 ? $"{elemResistDeltaPct}%" : null);
            bool hl = elemResistDeltaPct != 0;

            AddCosmicStatPill(host, StatMicroIconKind.Fire, CosmicTheme.Hex(0xFF6B35), "Fogo", $"{r.Fire + baseBonus}%", deltaStr, hl);
            AddCosmicStatPill(host, StatMicroIconKind.Ice, CosmicTheme.Hex(0x52D6FF), "Gelo", $"{r.Ice + baseBonus}%", deltaStr, hl);
            AddCosmicStatPill(host, StatMicroIconKind.Poison, CosmicTheme.Hex(0x7AE552), "Veneno", $"{r.Poison + baseBonus}%", deltaStr, hl);
            AddCosmicStatPill(host, StatMicroIconKind.Lightning, CosmicTheme.Hex(0xA77BFF), "Raio", $"{r.Lightning + baseBonus}%", deltaStr, hl);
            AddCosmicStatPill(host, StatMicroIconKind.Cosmic, CosmicTheme.Magenta, "Cósmico", $"{r.Cosmic + baseBonus}%", deltaStr, hl);
        }

        // =========================================================================
        // COLUNAS ORBITAIS (PAPER DOLL) ABRAÇANDO O KAEL NO PALCO 3D
        // =========================================================================
        private void SyncOrbitalEquipmentColumns(bool visible)
        {
            if (_orbitalLeftCol == null || _orbitalRightCol == null) return;
            _orbitalLeftCol.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
            _orbitalRightCol.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
            if (!visible) return;

            PopulateOrbitalSlotColumn(_orbitalLeftCol, OrbitalLeftArmorSlots);
            PopulateOrbitalSlotColumn(_orbitalRightCol, OrbitalRightGearSlots);
        }

        private void PopulateOrbitalSlotColumn(VisualElement col, (EquipmentSlot Slot, string ShortLabel)[] defs)
        {
            col.Clear();
            for (int i = 0; i < defs.Length; i++)
            {
                var (slot, shortLabel) = defs[i];
                col.Add(BuildOrbitalSlotMedallion(slot, shortLabel));
            }
        }

        private VisualElement BuildOrbitalSlotMedallion(EquipmentSlot slot, string shortLabel)
        {
            string equippedId = _unit != null ? EquipmentManager.GetEquippedItemId(_unit, slot) : null;
            var def = !string.IsNullOrEmpty(equippedId) ? ItemCatalog.Get(equippedId) : null;
            bool isSelected = _selectedEquipSlot == slot;
            bool isHighRarity = def != null && def.RarityTier >= EquipmentRarityTier.Legendary;
            Color tierColor = def != null ? GetTierHighlightColor(def.RarityTier) : EquipSubtleBorder;
            Color activeBorder = isSelected ? CosmicTheme.Cyan : (isHighRarity ? tierColor : (def != null ? new Color(0.55f, 0.72f, 0.92f, 0.78f) : EquipSubtleBorder));

            var wrap = new VisualElement { name = $"equip_orbital_slot_{slot}" };
            wrap.style.flexDirection = FlexDirection.Column;
            wrap.style.alignItems = Align.Center;
            wrap.style.marginBottom = 6;
            wrap.style.width = 66;
            wrap.tooltip = def != null
                ? $"{shortLabel}: {def.Name}\n{BuildItemShortBonusText(def)}\nClique esq.: filtrar · Clique dir.: desequipar"
                : $"{shortLabel}: vazio\nClique para filtrar itens compatíveis";

            var box = new VisualElement();
            box.style.width = 56;
            box.style.height = 56;
            box.style.position = Position.Relative;
            box.style.alignItems = Align.Center;
            box.style.justifyContent = Justify.Center;
            box.style.backgroundColor = EquipPanelDarkBg;
            SetBorderRadius(box.style, 8f);

            bool hovered = false;
            var frameEl = new VisualElement { pickingMode = PickingMode.Ignore };
            frameEl.style.position = Position.Absolute;
            frameEl.style.left = -2; frameEl.style.top = -2; frameEl.style.right = -2; frameEl.style.bottom = -2;
            frameEl.generateVisualContent += ctx =>
            {
                PaintOrbitalSlotFrame(ctx.painter2D, frameEl.contentRect, activeBorder, isSelected, hovered, isHighRarity);
            };
            box.Add(frameEl);

            Texture2D tex = ResolveItemIconTexture(equippedId);
            if (tex != null)
            {
                var img = new Image { image = tex, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                img.style.width = 44;
                img.style.height = 44;
                box.Add(img);
                if (def != null && (def.EquipSlot == EquipmentSlot.Necklace || def.RarityTier >= EquipmentRarityTier.Rare))
                {
                    int tierNum = Mathf.Clamp((int)def.RarityTier, 1, 6);
                    var pill = new Label(tierNum == 6 ? "T6★" : $"T{tierNum}") { pickingMode = PickingMode.Ignore };
                    pill.style.position = Position.Absolute;
                    pill.style.left = 2;
                    pill.style.top = 2;
                    pill.style.fontSize = 8;
                    pill.style.unityFontStyleAndWeight = FontStyle.Bold;
                    pill.style.color = tierNum >= 4 ? new Color(0.05f, 0.05f, 0.10f) : Color.white;
                    pill.style.backgroundColor = tierColor;
                    pill.style.paddingLeft = pill.style.paddingRight = 3;
                    SetBorderRadius(pill.style, 3f);
                    box.Add(pill);
                }
            }
            else
            {
                var sil = new VisualElement { pickingMode = PickingMode.Ignore };
                sil.style.width = 30;
                sil.style.height = 30;
                EquipmentSlot capSil = slot;
                sil.generateVisualContent += ctx => PaintOrbitalEmptySlotSilhouette(ctx.painter2D, sil.contentRect, capSil);
                box.Add(sil);
            }

            EquipmentSlot capSlot = slot;
            box.RegisterCallback<PointerEnterEvent>(_ => { hovered = true; frameEl.MarkDirtyRepaint(); });
            box.RegisterCallback<PointerLeaveEvent>(_ => { hovered = false; frameEl.MarkDirtyRepaint(); });
            box.RegisterCallback<PointerDownEvent>(evt =>
            {
                if (evt.button == 1)
                {
                    evt.StopPropagation();
                    if (!string.IsNullOrEmpty(equippedId))
                        UnequipSlotWithFeedback(capSlot);
                    return;
                }
                if (evt.button == 0)
                {
                    evt.StopPropagation();
                    bool toggleOff = _equipFilterBySlot && _selectedEquipSlot == capSlot;
                    SelectOrbitalEquipmentSlot(capSlot, enableContextualFilter: !toggleOff);
                }
            });

            var lbl = new Label(shortLabel) { pickingMode = PickingMode.Ignore };
            lbl.style.fontSize = 9;
            lbl.style.marginTop = 2;
            lbl.style.unityTextAlign = TextAnchor.MiddleCenter;
            lbl.style.unityFontStyleAndWeight = isSelected ? FontStyle.Bold : FontStyle.Normal;
            lbl.style.color = isSelected ? CosmicTheme.Cyan : (def != null ? CosmicTheme.TextTitle : CosmicTheme.TextMuted);

            wrap.Add(box);
            wrap.Add(lbl);
            return wrap;
        }

        private void EquipItemWithOrbitalFeedback(string itemId)
        {
            if (string.IsNullOrEmpty(itemId) || _unit == null) return;
            var def = ItemCatalog.Get(itemId);
            if (TryEquipItemWithStatBanner(itemId, out string msg))
            {
                _hoveredEquipCandidateId = "";
                _selectedEquipCandidateId = "";
                if (def != null && def.EquipSlot != EquipmentSlot.None)
                    _selectedEquipSlot = def.EquipSlot;
                _heroStage?.RefreshEquippedLoadout(_unit);
                TriggerPedestalEnergyPulse(def != null ? def.EquipSlot : EquipmentSlot.Weapon);
                RefreshActiveTabContent();
            }
            else
            {
                _feedback?.ShowToast(msg, CombatFeedbackStyle.NormalDamage, 2.0f);
            }
        }

        private void UnequipSlotWithFeedback(EquipmentSlot slot)
        {
            if (_unit == null || _inventory == null) return;
            if (EquipmentManager.UnequipSlot(_unit, slot, _inventory, out string msg))
            {
                _feedback?.ShowToast(msg, CombatFeedbackStyle.AchievementToast, 1.8f);
                _heroStage?.RefreshEquippedLoadout(_unit);
                TriggerPedestalEnergyPulse(slot);
                RefreshActiveTabContent();
            }
            else
            {
                _feedback?.ShowToast(msg, CombatFeedbackStyle.NormalDamage, 1.8f);
            }
        }

        private static VisualElement BuildMiniEquipIcon(string itemId, ItemDefinition def, float size)
        {
            var thumb = new VisualElement();
            thumb.style.width = size;
            thumb.style.height = size;
            thumb.style.marginRight = 8;
            thumb.style.flexShrink = 0;
            thumb.style.position = Position.Relative;
            thumb.style.backgroundColor = new Color(0.03f, 0.05f, 0.11f, 0.96f);
            SetBorderWidth(thumb.style, 1f);
            SetBorderColor(thumb.style, def != null ? GetTierHighlightColor(def.RarityTier) : EquipSubtleBorder);
            SetBorderRadius(thumb.style, 6f);

            Texture2D tex = ResolveItemIconTexture(itemId);
            if (tex != null)
            {
                var img = new Image { image = tex, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                img.style.width = Length.Percent(100);
                img.style.height = Length.Percent(100);
                thumb.Add(img);
            }
            return thumb;
        }

        private static Button CreateCompactFilterChip(string text, bool active, Action onClick)
        {
            var btn = new Button(onClick) { text = text };
            btn.style.height = 24;
            btn.style.paddingLeft = btn.style.paddingRight = 10;
            btn.style.marginRight = 6;
            btn.style.marginBottom = 2;
            btn.style.fontSize = 10;
            btn.style.unityFontStyleAndWeight = FontStyle.Bold;
            btn.style.backgroundColor = active
                ? new Color(0.08f, 0.22f, 0.34f, 0.95f)
                : new Color(0.04f, 0.07f, 0.14f, 0.88f);
            btn.style.color = active ? CosmicTheme.Cyan : CosmicTheme.TextMuted;
            SetBorderWidth(btn.style, 1f);
            SetBorderColor(btn.style, active ? CosmicTheme.Cyan : EquipSubtleBorder);
            SetBorderRadius(btn.style, 6f);
            return btn;
        }

        private static void PaintOrbitalSlotFrame(Painter2D p, Rect r, Color border, bool selected, bool hovered, bool highRarity)
        {
            if (r.width <= 4f || r.height <= 4f) return;
            float pad = 3f;
            var box = new Rect(pad, pad, r.width - pad * 2f, r.height - pad * 2f);
            float c = 9f;

            void TraceHexChamfer()
            {
                p.BeginPath();
                p.MoveTo(new Vector2(box.xMin + c, box.yMin));
                p.LineTo(new Vector2(box.xMax - c, box.yMin));
                p.LineTo(new Vector2(box.xMax, box.yMin + c));
                p.LineTo(new Vector2(box.xMax, box.yMax - c));
                p.LineTo(new Vector2(box.xMax - c, box.yMax));
                p.LineTo(new Vector2(box.xMin + c, box.yMax));
                p.LineTo(new Vector2(box.xMin, box.yMax - c));
                p.LineTo(new Vector2(box.xMin, box.yMin + c));
                p.ClosePath();
            }

            // Brilho apenas como informação (hover, selecionado ou lendário/único)
            if (selected || hovered || highRarity)
            {
                p.lineWidth = selected ? 5.0f : 3.8f;
                Color glowCol = selected ? CosmicTheme.Cyan : (hovered ? CosmicTheme.Gold : border);
                p.strokeColor = new Color(glowCol.r, glowCol.g, glowCol.b, selected ? 0.42f : 0.28f);
                TraceHexChamfer();
                p.Stroke();
            }

            p.lineWidth = selected || hovered ? 2.0f : 1.2f;
            p.strokeColor = hovered ? CosmicTheme.Gold : border;
            TraceHexChamfer();
            p.Stroke();
        }

        private static void PaintOrbitalEmptySlotSilhouette(Painter2D p, Rect r, EquipmentSlot slot)
        {
            if (r.width <= 4f || r.height <= 4f) return;
            p.lineCap = LineCap.Round;
            p.lineJoin = LineJoin.Round;
            p.lineWidth = 1.6f;
            p.strokeColor = new Color(0.45f, 0.62f, 0.85f, 0.46f);

            float w = r.width, h = r.height, cx = w * 0.5f, cy = h * 0.5f;
            p.BeginPath();
            switch (slot)
            {
                case EquipmentSlot.Weapon:
                    p.MoveTo(new Vector2(w * 0.22f, h * 0.78f)); p.LineTo(new Vector2(w * 0.80f, h * 0.20f));
                    p.MoveTo(new Vector2(w * 0.24f, h * 0.56f)); p.LineTo(new Vector2(w * 0.44f, h * 0.76f));
                    break;
                case EquipmentSlot.Shield:
                    p.MoveTo(new Vector2(cx, h * 0.14f));
                    p.LineTo(new Vector2(w * 0.80f, h * 0.28f));
                    p.LineTo(new Vector2(w * 0.74f, h * 0.64f));
                    p.LineTo(new Vector2(cx, h * 0.86f));
                    p.LineTo(new Vector2(w * 0.26f, h * 0.64f));
                    p.LineTo(new Vector2(w * 0.20f, h * 0.28f));
                    p.ClosePath();
                    break;
                case EquipmentSlot.Headpiece:
                    p.Arc(new Vector2(cx, cy), w * 0.30f, 180f, 360f);
                    p.LineTo(new Vector2(w * 0.80f, h * 0.74f));
                    p.LineTo(new Vector2(w * 0.20f, h * 0.74f));
                    p.ClosePath();
                    break;
                case EquipmentSlot.Armor:
                    p.MoveTo(new Vector2(w * 0.28f, h * 0.18f)); p.LineTo(new Vector2(w * 0.72f, h * 0.18f));
                    p.LineTo(new Vector2(w * 0.82f, h * 0.40f)); p.LineTo(new Vector2(w * 0.70f, h * 0.84f));
                    p.LineTo(new Vector2(w * 0.30f, h * 0.84f)); p.LineTo(new Vector2(w * 0.18f, h * 0.40f));
                    p.ClosePath();
                    break;
                case EquipmentSlot.Ring:
                case EquipmentSlot.Ring2:
                    p.Arc(new Vector2(cx, cy + 2f), w * 0.27f, 0f, 360f);
                    p.MoveTo(new Vector2(cx - 4f, h * 0.22f)); p.LineTo(new Vector2(cx, h * 0.12f)); p.LineTo(new Vector2(cx + 4f, h * 0.22f));
                    break;
                case EquipmentSlot.Necklace:
                    p.Arc(new Vector2(cx, h * 0.34f), w * 0.28f, 15f, 165f);
                    p.MoveTo(new Vector2(cx, h * 0.62f)); p.LineTo(new Vector2(cx + 5f, h * 0.74f));
                    p.LineTo(new Vector2(cx, h * 0.86f)); p.LineTo(new Vector2(cx - 5f, h * 0.74f)); p.ClosePath();
                    break;
                default:
                    p.Arc(new Vector2(cx, cy), w * 0.28f, 0f, 360f);
                    break;
            }
            p.Stroke();
        }

        private void PaintPedestalEquipEnergyPulse(MeshGenerationContext ctx, Rect rect)
        {
            float elapsed = Time.unscaledTime - _pedestalPulseStartTime;
            if (elapsed < 0f || elapsed >= PedestalPulseDurationSeconds || rect.width <= 8f || rect.height <= 8f)
                return;

            float t = elapsed / PedestalPulseDurationSeconds; // 0 -> 1 subindo pelo pedestal
            float alpha = Mathf.Sin(t * Mathf.PI);
            var p = ctx.painter2D;
            p.lineCap = LineCap.Round;

            float cx = rect.width * 0.5f;
            float baseY = rect.height * 0.84f;
            float riseY = Mathf.Lerp(baseY, rect.height * 0.18f, t);

            // Anel elíptico ascendente saindo das runas do pedestal
            float rx = rect.width * Mathf.Lerp(0.32f, 0.20f, t);
            float ry = rx * 0.26f;

            p.lineWidth = 6f;
            p.strokeColor = new Color(0.24f, 0.94f, 1.00f, alpha * 0.36f);
            PaintHorizontalRing(p, cx, riseY, rx, ry);

            p.lineWidth = 2.2f;
            p.strokeColor = new Color(1.00f, 0.86f, 0.42f, alpha * 0.92f);
            PaintHorizontalRing(p, cx, riseY, rx, ry);

            // 5 feixes verticais de energia subindo das runas
            for (int i = -2; i <= 2; i++)
            {
                float x = cx + i * (rx * 0.36f);
                float y0 = baseY - (t * rect.height * 0.16f);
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
