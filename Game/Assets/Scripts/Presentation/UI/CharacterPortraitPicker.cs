using System;
using PlanetDiscover.Core.Story;
using UnityEngine;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Seletor de retrato do jogador em moldura ornamentada 9-slice (frame_panel_main),
    /// no mesmo estilo dos modais Atalhos / Pilar / IA do grupo. A grade cabe no painel,
    /// com título dourado, destaque no selecionado, brilho no hover, nome embaixo e fechar (✕ / Esc).
    /// </summary>
    public static class CharacterPortraitPicker
    {
        public const string OverlayName = "CharacterPortraitPickerOverlay";
        public const string CardName = "PortraitPickerCard";
        public const string CloseButtonName = "PickerClose";
        public const string HoverNameLabelName = "PickerHoverName";
        public const string TitleLabel = "ESCOLHER RETRATO";
        public const string ConfirmLabel = "USAR ESTE RETRATO";

        public const int Columns = 8;
        public const float CellSize = 80f;
        public const float CellGap = 6f;
        public const int FrameSlice = 44;
        public const int FramePadX = 52;
        public const int FramePadTop = 56;
        public const int FramePadBottom = 52;

        public static readonly Color TitleGold = new Color(1f, 0.90f, 0.58f, 1f);
        public static readonly Color SelectedGold = new Color(0.98f, 0.85f, 0.40f, 1f);
        public static readonly Color HoverGold = new Color(0.98f, 0.88f, 0.55f, 0.85f);
        public static readonly Color IdleBorder = new Color(0.40f, 0.44f, 0.52f, 0.40f);

        public static VisualElement Show(VisualElement host, string currentPortraitId, Action<string> onPicked, bool isFemaleDefault = false)
        {
            if (host == null) return null;
            Close(host);
            string selected = CharacterPortraitCatalog.SanitizePortraitId(currentPortraitId, isFemaleDefault);

            var overlay = new VisualElement { name = OverlayName, focusable = true };
            overlay.style.position = Position.Absolute;
            overlay.style.left = 0;
            overlay.style.top = 0;
            overlay.style.right = 0;
            overlay.style.bottom = 0;
            overlay.style.backgroundColor = new Color(0.02f, 0.03f, 0.06f, 0.72f);
            overlay.style.alignItems = Align.Center;
            overlay.style.justifyContent = Justify.Center;
            overlay.pickingMode = PickingMode.Position;

            float gridW = Columns * CellSize + (Columns - 1) * CellGap;
            int rows = (CharacterPortraitCatalog.AllPortraitIds.Length + Columns - 1) / Columns;
            float gridH = rows * CellSize + (rows - 1) * CellGap;

            var card = new VisualElement { name = CardName };
            ApplyOrnatePanel(card);
            card.style.width = gridW + FramePadX * 2;
            card.style.paddingLeft = FramePadX;
            card.style.paddingRight = FramePadX;
            card.style.paddingTop = FramePadTop;
            card.style.paddingBottom = FramePadBottom;

            var titleRow = new VisualElement { name = "PickerTitleRow" };
            titleRow.style.flexDirection = FlexDirection.Row;
            titleRow.style.justifyContent = Justify.Center;
            titleRow.style.alignItems = Align.Center;
            titleRow.style.height = 36;
            titleRow.style.marginBottom = 8;
            titleRow.style.flexShrink = 0;
            titleRow.style.position = Position.Relative;

            var title = new Label(TitleLabel);
            title.name = "PickerTitle";
            title.style.flexGrow = 1;
            title.style.fontSize = 22;
            title.style.unityFontStyleAndWeight = FontStyle.Bold;
            title.style.color = TitleGold;
            title.style.unityTextAlign = TextAnchor.MiddleCenter;
            titleRow.Add(title);

            var close = new Button(() => Close(host)) { text = "\u2715", name = CloseButtonName, tooltip = "Fechar (Esc)" };
            close.style.width = 32;
            close.style.height = 32;
            close.style.position = Position.Absolute;
            close.style.right = 0;
            close.style.top = 0;
            close.style.backgroundColor = new Color(0.10f, 0.08f, 0.05f, 0.55f);
            close.style.color = TitleGold;
            close.style.fontSize = 18;
            close.style.unityFontStyleAndWeight = FontStyle.Bold;
            close.style.unityTextAlign = TextAnchor.MiddleCenter;
            close.style.borderTopWidth = 0;
            close.style.borderBottomWidth = 0;
            close.style.borderLeftWidth = 0;
            close.style.borderRightWidth = 0;
            close.style.paddingTop = 0;
            close.style.paddingBottom = 0;
            close.style.paddingLeft = 0;
            close.style.paddingRight = 0;
            titleRow.Add(close);
            card.Add(titleRow);

            var grid = new VisualElement { name = "PortraitPickerGrid" };
            grid.style.flexDirection = FlexDirection.Row;
            grid.style.flexWrap = Wrap.Wrap;
            grid.style.justifyContent = Justify.Center;
            grid.style.alignItems = Align.Center;
            grid.style.width = gridW;
            grid.style.height = gridH;
            grid.style.flexShrink = 0;
            grid.style.alignSelf = Align.Center;

            var hoverName = new Label(" ");
            hoverName.name = HoverNameLabelName;
            hoverName.style.fontSize = 16;
            hoverName.style.unityFontStyleAndWeight = FontStyle.Bold;
            hoverName.style.color = TitleGold;
            hoverName.style.unityTextAlign = TextAnchor.MiddleCenter;
            hoverName.style.height = 26;
            hoverName.style.marginTop = 8;
            hoverName.style.marginBottom = 4;
            hoverName.style.flexShrink = 0;

            VisualElement[] cells = new VisualElement[CharacterPortraitCatalog.AllPortraitIds.Length];

            void RefreshBorders()
            {
                for (int k = 0; k < cells.Length; k++)
                    ApplyCellChrome(cells[k], CharacterPortraitCatalog.AllPortraitIds[k] == selected, false);
            }

            for (int i = 0; i < CharacterPortraitCatalog.AllPortraitIds.Length; i++)
            {
                string id = CharacterPortraitCatalog.AllPortraitIds[i];
                var tex = CharacterPortraitView.LoadPreferredPlayer(id, false);
                var cell = new VisualElement { name = "PickerCell_" + id };
                cell.style.width = CellSize;
                cell.style.height = CellSize;
                cell.style.marginTop = CellGap * 0.5f;
                cell.style.marginBottom = CellGap * 0.5f;
                cell.style.marginLeft = CellGap * 0.5f;
                cell.style.marginRight = CellGap * 0.5f;
                cell.style.alignItems = Align.Center;
                cell.style.justifyContent = Justify.Center;
                ApplyCellChrome(cell, id == selected, false);

                string captured = id;
                var portrait = CharacterPortraitView.CreateFramedUitk(CellSize - 8f, tex, () =>
                {
                    selected = captured;
                    hoverName.text = CharacterPortraitCatalog.DisplayNameForPortraitId(captured);
                    RefreshBorders();
                    ApplyCellChrome(cell, true, false);
                });
                cell.Add(portrait);
                cell.RegisterCallback<PointerEnterEvent>(_ =>
                {
                    hoverName.text = CharacterPortraitCatalog.DisplayNameForPortraitId(captured);
                    if (captured != selected) ApplyCellChrome(cell, false, true);
                });
                cell.RegisterCallback<PointerLeaveEvent>(_ =>
                {
                    if (captured != selected) ApplyCellChrome(cell, false, false);
                    if (hoverName.text == CharacterPortraitCatalog.DisplayNameForPortraitId(captured))
                        hoverName.text = CharacterPortraitCatalog.DisplayNameForPortraitId(selected);
                });
                cells[i] = cell;
                grid.Add(cell);
            }
            card.Add(grid);

            hoverName.text = CharacterPortraitCatalog.DisplayNameForPortraitId(selected);
            card.Add(hoverName);

            var confirm = new Button(() =>
            {
                onPicked?.Invoke(selected);
                Close(host);
            }) { text = ConfirmLabel, name = "PickerConfirm" };
            var goldTex = Resources.Load<Texture2D>("Textures/UI/Login/btn_login_gold_primary")
                          ?? Resources.Load<Texture2D>("Textures/UI/panels/btn_primary_9slice");
            if (goldTex != null)
                PdOrnateFrameStyle.ApplyGoldButton(confirm, goldTex);
            else
            {
                confirm.style.height = 52;
                confirm.style.backgroundColor = new Color(0.42f, 0.30f, 0.10f);
                confirm.style.color = new Color(0.98f, 0.88f, 0.48f);
                confirm.style.unityFontStyleAndWeight = FontStyle.Bold;
                confirm.style.fontSize = 16;
            }
            confirm.style.alignSelf = Align.Center;
            confirm.style.marginTop = 6;
            confirm.style.minWidth = 280;
            confirm.style.flexShrink = 0;
            card.Add(confirm);

            overlay.Add(card);
            overlay.RegisterCallback<ClickEvent>(evt =>
            {
                if (evt.target == overlay) Close(host);
            });
            overlay.RegisterCallback<KeyDownEvent>(evt =>
            {
                if (evt.keyCode == KeyCode.Escape)
                {
                    Close(host);
                    evt.StopImmediatePropagation();
                }
            });
            host.Add(overlay);
            overlay.BringToFront();
            overlay.Focus();
            return overlay;
        }

        public static void Close(VisualElement host)
        {
            if (host == null) return;
            var existing = host.Q<VisualElement>(OverlayName);
            if (existing != null && existing.parent != null)
                existing.parent.Remove(existing);
        }

        public static void ApplyOrnatePanel(VisualElement card)
        {
            if (card == null) return;
            var tex = Resources.Load<Texture2D>(HudUiKit.TexPanelMain)
                      ?? Resources.Load<Texture2D>("Textures/UI/Login/frame_login_glass_card");
            if (tex != null)
            {
                PdOrnateFrameStyle.ApplySliced(card, tex, FrameSlice, FrameSlice, FrameSlice, FrameSlice);
                card.AddToClassList("pd-frame-card");
                card.AddToClassList("pd-has-art-bg");
                card.style.backgroundColor = Color.clear;
            }
            else
            {
                card.style.backgroundColor = new Color(0.05f, 0.045f, 0.03f, 0.96f);
            }
            card.style.borderTopWidth = 0;
            card.style.borderBottomWidth = 0;
            card.style.borderLeftWidth = 0;
            card.style.borderRightWidth = 0;
            card.style.borderTopLeftRadius = 0;
            card.style.borderTopRightRadius = 0;
            card.style.borderBottomLeftRadius = 0;
            card.style.borderBottomRightRadius = 0;
        }

        public static void ApplyCellChrome(VisualElement cell, bool selected, bool hovered)
        {
            if (cell == null) return;
            // Sem moldura: só um brilho/contorno leve no selecionado e no hover.
            float bw = (selected || hovered) ? 1.5f : 0f;
            cell.style.borderTopWidth = bw;
            cell.style.borderBottomWidth = bw;
            cell.style.borderLeftWidth = bw;
            cell.style.borderRightWidth = bw;
            Color border = selected
                ? new Color(SelectedGold.r, SelectedGold.g, SelectedGold.b, 0.70f)
                : (hovered ? new Color(HoverGold.r, HoverGold.g, HoverGold.b, 0.45f) : Color.clear);
            cell.style.borderTopColor = border;
            cell.style.borderBottomColor = border;
            cell.style.borderLeftColor = border;
            cell.style.borderRightColor = border;
            if (selected)
                cell.style.backgroundColor = new Color(0.98f, 0.88f, 0.50f, 0.14f);
            else if (hovered)
                cell.style.backgroundColor = new Color(1f, 1f, 1f, 0.08f);
            else
                cell.style.backgroundColor = Color.clear;
            cell.style.borderTopLeftRadius = 10;
            cell.style.borderTopRightRadius = 10;
            cell.style.borderBottomLeftRadius = 10;
            cell.style.borderBottomRightRadius = 10;
        }
    }
}
