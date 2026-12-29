using System;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Combat;
using UnityEngine;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Bloco "RESUMO DA MUDANÇA" da aba Atributos (t509u): ao somar +1 num atributo, mostra o resumo COMPLETO do atributo
    /// (todos os efeitos, não só os que mudam), agregado em todos os pontos de rascunho, com "antes → depois (+delta)"
    /// e o bônus total já investido, que continua visível depois de SALVAR.
    /// </summary>
    public sealed partial class SplitCharacterModalPanel
    {
        private static readonly Color SummaryJade = new Color(0.435f, 1f, 0.659f, 1f); // 0x6FFFA8
        private static readonly Color SummaryGold = new Color(1f, 0.85f, 0.45f, 1f);

        private static GameLanguage SummaryLang => GameSettingsManager.CurrentLanguage;

        private VisualElement BuildAttributeChangeSummaryBlock(CoreAttributeType attr)
        {
            var lang = SummaryLang;
            ResolveAttributePalette(attr, out Color primaryCol, out _, out _);
            var summary = AttributeChangeSummary.Build(_unit, attr);

            var card = new VisualElement { name = "levelup_change_summary" };
            card.style.flexDirection = FlexDirection.Column;
            card.style.flexShrink = 0;
            card.style.marginTop = 4;
            card.style.marginBottom = 10;
            CosmicUi.SetPadding(card, 12f, 16f);
            var skin = CosmicSkin.Attach(card, CosmicSurface.Panel, CosmicTheme.Gold);
            skin.Accent2 = primaryCol;
            skin.Chamfer = 10f;
            skin.GlowPad = 6f;

            // ── Cabeçalho: kicker + "ATRIBUTO  12 → 13" + selos (salvos / rascunho) ──
            var head = new VisualElement { name = "levelup_change_summary_head", pickingMode = PickingMode.Ignore };
            head.style.flexDirection = FlexDirection.Row;
            head.style.alignItems = Align.Center;
            head.style.justifyContent = Justify.SpaceBetween;
            head.style.flexWrap = Wrap.Wrap;
            head.style.marginBottom = 6;

            var titleCol = new VisualElement { pickingMode = PickingMode.Ignore };
            titleCol.style.flexDirection = FlexDirection.Column;
            var kicker = new Label(LocalizationCatalog.T("✦  RESUMO DA MUDANÇA", "✦  CHANGE SUMMARY", lang));
            kicker.style.fontSize = 10.5f;
            kicker.style.unityFontStyleAndWeight = FontStyle.Bold;
            kicker.style.letterSpacing = 1.2f;
            kicker.style.color = CosmicTheme.Hex(0xFFE6A3);
            kicker.style.marginTop = kicker.style.marginBottom = 0;
            titleCol.Add(kicker);

            var titleRow = new VisualElement { pickingMode = PickingMode.Ignore };
            titleRow.style.flexDirection = FlexDirection.Row;
            titleRow.style.alignItems = Align.Center;
            var nameLbl = new Label(AttributeChangeSummary.AttributeLabel(attr, lang).ToUpperInvariant()) { name = "levelup_change_summary_title" };
            nameLbl.style.fontSize = 19f;
            nameLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            nameLbl.style.letterSpacing = 1.0f;
            nameLbl.style.color = CosmicTheme.Hex(0xFFF1BD);
            nameLbl.style.textShadow = CosmicUi.Glow(primaryCol, 7f, 0.6f);
            nameLbl.style.marginTop = 2; nameLbl.style.marginBottom = 0; nameLbl.style.marginRight = 12;
            titleRow.Add(nameLbl);

            string valueText = summary.HasDraft
                ? $"{summary.CommittedValue}  →  {summary.CurrentValue}"
                : summary.CurrentValue.ToString();
            var valueLbl = new Label(valueText) { name = "levelup_change_summary_value" };
            valueLbl.style.fontSize = 19f;
            valueLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            valueLbl.style.color = summary.HasDraft ? SummaryJade : Color.white;
            valueLbl.style.textShadow = CosmicUi.Glow(summary.HasDraft ? SummaryJade : primaryCol, 7f, 0.6f);
            valueLbl.style.marginTop = 2; valueLbl.style.marginBottom = 0;
            titleRow.Add(valueLbl);
            titleCol.Add(titleRow);
            head.Add(titleCol);

            var chips = new VisualElement { pickingMode = PickingMode.Ignore };
            chips.style.flexDirection = FlexDirection.Row;
            chips.style.alignItems = Align.Center;
            if (summary.SavedPoints > 0)
                chips.Add(MakeSummaryChip("levelup_change_summary_saved", $"+{summary.SavedPoints}",
                    LocalizationCatalog.T("SALVOS", "SAVED", lang), SummaryGold));
            if (summary.HasDraft)
                chips.Add(MakeSummaryChip("levelup_change_summary_draft", $"+{summary.DraftPoints}",
                    LocalizationCatalog.T("RASCUNHO", "DRAFT", lang), SummaryJade));
            head.Add(chips);
            card.Add(head);

            var divider = new VisualElement { pickingMode = PickingMode.Ignore };
            divider.style.height = 1.5f;
            divider.style.backgroundColor = CosmicTheme.WithAlpha(primaryCol, 0.40f);
            divider.style.marginBottom = 6;
            card.Add(divider);

            // ── TODAS as linhas de efeito do atributo (mudando ou não) ──
            var grid = new VisualElement { name = "levelup_change_summary_lines", pickingMode = PickingMode.Ignore };
            grid.style.flexDirection = FlexDirection.Row;
            grid.style.flexWrap = Wrap.Wrap;
            if (summary.Lines.Count == 0)
            {
                var none = new Label(LocalizationCatalog.T(
                    "+0,5% de resistência a um elemento aleatório por ponto investido.",
                    "+0.5% resistance to a random element per point invested.", lang));
                none.style.fontSize = 12f;
                none.style.color = CosmicTheme.TextMuted;
                none.style.whiteSpace = WhiteSpace.Normal;
                grid.Add(none);
            }
            for (int i = 0; i < summary.Lines.Count; i++)
                grid.Add(BuildSummaryEffectRow(summary.Lines[i], summary.HasDraft, lang));
            card.Add(grid);

            // ── Rodapé: rascunho agregado por atributo (clicável) ──
            var drafts = AttributeChangeSummary.DraftPointsByAttribute(_unit);
            var foot = new VisualElement { name = "levelup_change_summary_drafts" };
            foot.style.flexDirection = FlexDirection.Row;
            foot.style.alignItems = Align.Center;
            foot.style.flexWrap = Wrap.Wrap;
            foot.style.marginTop = 6;
            var footLbl = new Label(drafts.Count > 0
                ? LocalizationCatalog.T("RASCUNHO TOTAL:", "TOTAL DRAFT:", lang)
                : LocalizationCatalog.T("Nenhum ponto em rascunho — pontos salvos são permanentes.", "No draft points — saved points are permanent.", lang));
            footLbl.pickingMode = PickingMode.Ignore;
            footLbl.style.fontSize = 11f;
            footLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            footLbl.style.color = drafts.Count > 0 ? SummaryJade : CosmicTheme.TextMuted;
            footLbl.style.marginRight = 8; footLbl.style.marginTop = footLbl.style.marginBottom = 0;
            foot.Add(footLbl);
            for (int i = 0; i < drafts.Count; i++)
            {
                var da = drafts[i].Key;
                var chip = new Label($"{AttributeChangeSummary.AttributeShort(da, lang)} +{drafts[i].Value}")
                {
                    name = "levelup_change_summary_draft_" + AttributeKey(da)
                };
                chip.style.fontSize = 11.5f;
                chip.style.unityFontStyleAndWeight = FontStyle.Bold;
                chip.style.color = da == attr ? CosmicTheme.Hex(0x0B1A12) : SummaryJade;
                chip.style.backgroundColor = da == attr ? SummaryJade : new Color(0.06f, 0.24f, 0.16f, 0.92f);
                SetBorderWidth(chip.style, 1f);
                SetBorderColor(chip.style, SummaryJade);
                SetBorderRadius(chip.style, 6f);
                chip.style.paddingLeft = chip.style.paddingRight = 7;
                chip.style.paddingTop = chip.style.paddingBottom = 2;
                chip.style.marginRight = 6; chip.style.marginTop = chip.style.marginBottom = 2;
                chip.tooltip = AttributeChangeSummary.AttributeLabel(da, lang);
                chip.RegisterCallback<ClickEvent>(evt =>
                {
                    if (_selectedAttribute != da)
                    {
                        _selectedAttribute = da;
                        RefreshActiveTabContent();
                    }
                    evt.StopPropagation();
                });
                foot.Add(chip);
            }
            card.Add(foot);
            return card;
        }

        private static VisualElement MakeSummaryChip(string name, string big, string small, Color col)
        {
            var chip = new VisualElement { name = name, pickingMode = PickingMode.Ignore };
            chip.style.flexDirection = FlexDirection.Row;
            chip.style.alignItems = Align.Center;
            chip.style.marginLeft = 8;
            chip.style.paddingLeft = chip.style.paddingRight = 8;
            chip.style.paddingTop = chip.style.paddingBottom = 3;
            chip.style.backgroundColor = new Color(col.r * 0.16f, col.g * 0.16f, col.b * 0.14f, 0.92f);
            SetBorderWidth(chip.style, 1f);
            SetBorderColor(chip.style, CosmicTheme.WithAlpha(col, 0.9f));
            SetBorderRadius(chip.style, 7f);
            var b = new Label(big) { pickingMode = PickingMode.Ignore };
            b.style.fontSize = 15f; b.style.unityFontStyleAndWeight = FontStyle.Bold; b.style.color = col;
            b.style.textShadow = CosmicUi.Glow(col, 5f, 0.6f);
            b.style.marginTop = b.style.marginBottom = 0; b.style.marginRight = 5;
            var s = new Label(small) { pickingMode = PickingMode.Ignore };
            s.style.fontSize = 9.5f; s.style.unityFontStyleAndWeight = FontStyle.Bold; s.style.letterSpacing = 1f;
            s.style.color = CosmicTheme.WithAlpha(col, 0.9f);
            s.style.marginTop = s.style.marginBottom = 0;
            chip.Add(b); chip.Add(s);
            return chip;
        }

        private static VisualElement BuildSummaryEffectRow(AttributeEffectLine line, bool hasDraft, GameLanguage lang)
        {
            bool resist = line.Kind == AttributeStatKind.Resistance;
            string label = resist
                ? $"{AttributeChangeSummary.KindLabel(line.Kind, lang)}: {AttributeChangeSummary.SlotLabel(line.Slot, lang)}"
                : AttributeChangeSummary.KindLabel(line.Kind, lang);
            // O valor mostrado é o do STATUS INTEIRO (já com equipamento): "Dano Mágico 40 → 42 (+2)".
            bool changed = line.Changed;

            var row = new VisualElement { name = "levelup_change_row_" + (resist ? "res_" + line.Slot : line.Kind.ToString()) };
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;
            row.style.flexGrow = 1;
            row.style.flexBasis = Length.Percent(46);
            row.style.minWidth = 250;
            row.style.minHeight = 30;
            row.style.marginRight = 8;
            row.style.marginBottom = 4;
            row.style.paddingLeft = 10; row.style.paddingRight = 10;
            row.style.paddingTop = 3; row.style.paddingBottom = 3;
            row.style.backgroundColor = changed ? new Color(0.06f, 0.20f, 0.14f, 0.86f) : new Color(0.024f, 0.024f, 0.024f, 0.70f);
            row.style.borderLeftWidth = changed ? 3.5f : 2.5f;
            row.style.borderLeftColor = changed ? SummaryJade : CosmicTheme.WithAlpha(CosmicTheme.Cyan, 0.55f);
            SetBorderRadius(row.style, 6f);

            var col = new VisualElement { pickingMode = PickingMode.Ignore };
            col.style.flexDirection = FlexDirection.Column;
            col.style.flexGrow = 1; col.style.flexShrink = 1;
            var nameLbl = new Label(label) { pickingMode = PickingMode.Ignore };
            nameLbl.style.fontSize = 13f;
            nameLbl.style.unityFontStyleAndWeight = changed ? FontStyle.Bold : FontStyle.Normal;
            nameLbl.style.color = changed ? CosmicTheme.Hex(0xFFF3CF) : CosmicTheme.Hex(0xD4E3F7);
            nameLbl.style.marginTop = nameLbl.style.marginBottom = 0;
            col.Add(nameLbl);
            var perLbl = new Label(AttributeChangeSummary.FormatPerPoint(line, lang)) { pickingMode = PickingMode.Ignore };
            perLbl.style.fontSize = 10f;
            perLbl.style.color = CosmicTheme.TextMuted;
            perLbl.style.marginTop = perLbl.style.marginBottom = 0;
            col.Add(perLbl);
            row.Add(col);

            string beforeTxt = AttributeChangeSummary.FormatValue(line.Kind, line.Before, lang);
            string afterTxt = AttributeChangeSummary.FormatValue(line.Kind, line.After, lang);
            var valLbl = new Label(hasDraft ? $"{beforeTxt} → {afterTxt}" : afterTxt) { name = "levelup_change_row_value", pickingMode = PickingMode.Ignore };
            valLbl.style.fontSize = 14.5f;
            valLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            valLbl.style.color = changed ? SummaryJade : Color.white;
            valLbl.style.textShadow = changed ? CosmicUi.Glow(SummaryJade, 5f, 0.6f) : default;
            valLbl.style.marginTop = valLbl.style.marginBottom = 0; valLbl.style.marginLeft = 8;
            row.Add(valLbl);

            if (changed)
            {
                var d = new Label($" ({AttributeChangeSummary.FormatDelta(line.Kind, line.Delta, lang)})") { name = "levelup_change_row_delta", pickingMode = PickingMode.Ignore };
                d.style.fontSize = 13f;
                d.style.unityFontStyleAndWeight = FontStyle.Bold;
                d.style.color = line.Delta < 0f ? CosmicTheme.Hex(0xFF7B8E) : SummaryJade;
                d.style.marginTop = d.style.marginBottom = 0;
                row.Add(d);
            }

            // Bônus TOTAL que o atributo já dá (permanece depois de SALVAR): "+6 do atributo"
            if (line.InvestedBonus > 0.0001f)
            {
                var tot = new Label($"{AttributeChangeSummary.FormatDelta(line.Kind, line.InvestedBonus, lang)} total")
                { name = "levelup_change_row_total", pickingMode = PickingMode.Ignore };
                tot.style.fontSize = 10.5f;
                tot.style.unityFontStyleAndWeight = FontStyle.Bold;
                tot.style.color = SummaryGold;
                tot.style.marginLeft = 8; tot.style.marginTop = tot.style.marginBottom = 0;
                row.Add(tot);
            }
            return row;
        }
    }
}
