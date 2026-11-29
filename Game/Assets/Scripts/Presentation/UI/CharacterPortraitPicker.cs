using System;
using PlanetDiscover.Core.Story;
using UnityEngine;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Seletor de retrato do jogador em moldura ornamentada (frame_panel_main).
    /// 32 faces de ICONES PERSONAGENS; a escolha é aplicada no callback (e persistida pela sessão).
    /// </summary>
    public static class CharacterPortraitPicker
    {
        public const string OverlayName = "CharacterPortraitPickerOverlay";

        public static VisualElement Show(VisualElement host, string currentPortraitId, Action<string> onPicked, bool isFemaleDefault = false)
        {
            if (host == null) return null;
            Close(host);
            string selected = CharacterPortraitCatalog.SanitizePortraitId(currentPortraitId, isFemaleDefault);

            var overlay = new VisualElement { name = OverlayName };
            overlay.style.position = Position.Absolute;
            overlay.style.left = 0;
            overlay.style.top = 0;
            overlay.style.right = 0;
            overlay.style.bottom = 0;
            overlay.style.backgroundColor = new Color(0.02f, 0.03f, 0.06f, 0.72f);
            overlay.style.alignItems = Align.Center;
            overlay.style.justifyContent = Justify.Center;
            overlay.pickingMode = PickingMode.Position;

            var card = new VisualElement { name = "PortraitPickerCard" };
            card.style.width = 760;
            card.style.maxHeight = 640;
            card.style.paddingTop = 22;
            card.style.paddingBottom = 18;
            card.style.paddingLeft = 22;
            card.style.paddingRight = 22;
            card.style.backgroundColor = new Color(0.05f, 0.06f, 0.10f, 0.96f);
            card.style.borderTopLeftRadius = 8;
            card.style.borderTopRightRadius = 8;
            card.style.borderBottomLeftRadius = 8;
            card.style.borderBottomRightRadius = 8;
            var frameTex = Resources.Load<Texture2D>("Textures/UI/panels/frame_panel_main")
                           ?? Resources.Load<Texture2D>("Textures/UI/Panels/frame_panel_main");
            if (frameTex != null)
            {
                card.style.backgroundImage = new StyleBackground(frameTex);
                card.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Contain);
                card.style.unityBackgroundImageTintColor = Color.white;
            }

            var title = new Label("ESCOLHER RETRATO");
            title.style.fontSize = 22;
            title.style.unityFontStyleAndWeight = FontStyle.Bold;
            title.style.color = new Color(0.98f, 0.85f, 0.40f);
            title.style.unityTextAlign = TextAnchor.MiddleCenter;
            title.style.marginBottom = 4;
            card.Add(title);

            var sub = new Label("Toque numa face para o Portador de ANU. O retrato fica salvo no perfil.");
            sub.style.fontSize = 13;
            sub.style.color = new Color(0.78f, 0.84f, 0.92f);
            sub.style.unityTextAlign = TextAnchor.MiddleCenter;
            sub.style.whiteSpace = WhiteSpace.Normal;
            sub.style.marginBottom = 12;
            card.Add(sub);

            var grid = new VisualElement { name = "PortraitPickerGrid" };
            grid.style.flexDirection = FlexDirection.Row;
            grid.style.flexWrap = Wrap.Wrap;
            grid.style.justifyContent = Justify.Center;
            grid.style.alignItems = Align.Center;

            VisualElement[] cells = new VisualElement[CharacterPortraitCatalog.AllPortraitIds.Length];
            for (int i = 0; i < CharacterPortraitCatalog.AllPortraitIds.Length; i++)
            {
                string id = CharacterPortraitCatalog.AllPortraitIds[i];
                var tex = CharacterPortraitView.LoadPlayerTexture(id, false);
                var cell = new VisualElement();
                cell.name = "PickerCell_" + id;
                cell.style.width = 82;
                cell.style.height = 82;
                cell.style.marginTop = 4;
                cell.style.marginBottom = 4;
                cell.style.marginLeft = 4;
                cell.style.marginRight = 4;
                cell.style.alignItems = Align.Center;
                cell.style.justifyContent = Justify.Center;
                cell.style.borderTopWidth = 2;
                cell.style.borderBottomWidth = 2;
                cell.style.borderLeftWidth = 2;
                cell.style.borderRightWidth = 2;
                cell.style.borderTopLeftRadius = 8;
                cell.style.borderTopRightRadius = 8;
                cell.style.borderBottomLeftRadius = 8;
                cell.style.borderBottomRightRadius = 8;
                ApplyCellBorder(cell, id == selected);

                string captured = id;
                var portrait = CharacterPortraitView.CreateFramedUitk(74, tex, () =>
                {
                    selected = captured;
                    for (int k = 0; k < cells.Length; k++)
                        ApplyCellBorder(cells[k], CharacterPortraitCatalog.AllPortraitIds[k] == selected);
                });
                cell.Add(portrait);
                cells[i] = cell;
                grid.Add(cell);
            }
            card.Add(grid);

            var actions = new VisualElement();
            actions.style.flexDirection = FlexDirection.Row;
            actions.style.justifyContent = Justify.SpaceBetween;
            actions.style.marginTop = 16;

            var cancel = new Button(() => Close(host)) { text = "FECHAR" };
            StyleActionButton(cancel, new Color(0.16f, 0.18f, 0.24f), new Color(0.86f, 0.90f, 0.96f));
            cancel.style.width = Length.Percent(38);
            actions.Add(cancel);

            var confirm = new Button(() =>
            {
                onPicked?.Invoke(selected);
                Close(host);
            }) { text = "USAR ESTE RETRATO" };
            StyleActionButton(confirm, new Color(0.42f, 0.30f, 0.10f), new Color(0.98f, 0.88f, 0.48f));
            confirm.style.width = Length.Percent(58);
            actions.Add(confirm);

            card.Add(actions);
            overlay.Add(card);
            overlay.RegisterCallback<ClickEvent>(evt =>
            {
                if (evt.target == overlay) Close(host);
            });
            host.Add(overlay);
            overlay.BringToFront();
            return overlay;
        }

        public static void Close(VisualElement host)
        {
            if (host == null) return;
            var existing = host.Q<VisualElement>(OverlayName);
            if (existing != null && existing.parent != null)
                existing.parent.Remove(existing);
        }

        private static void ApplyCellBorder(VisualElement cell, bool selected)
        {
            if (cell == null) return;
            Color c = selected ? new Color(0.98f, 0.85f, 0.40f, 1f) : new Color(0.40f, 0.44f, 0.52f, 0.55f);
            cell.style.borderTopColor = c;
            cell.style.borderBottomColor = c;
            cell.style.borderLeftColor = c;
            cell.style.borderRightColor = c;
            cell.style.backgroundColor = selected ? new Color(0.18f, 0.14f, 0.06f, 0.55f) : Color.clear;
        }

        private static void StyleActionButton(Button btn, Color bg, Color fg)
        {
            btn.style.height = 42;
            btn.style.backgroundColor = bg;
            btn.style.color = fg;
            btn.style.unityFontStyleAndWeight = FontStyle.Bold;
            btn.style.fontSize = 14;
            btn.style.borderTopLeftRadius = 6;
            btn.style.borderTopRightRadius = 6;
            btn.style.borderBottomLeftRadius = 6;
            btn.style.borderBottomRightRadius = 6;
        }
    }
}
