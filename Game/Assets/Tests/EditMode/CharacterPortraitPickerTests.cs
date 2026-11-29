using NUnit.Framework;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Presentation.UI;
using UnityEngine.UIElements;

namespace PlanetDiscover.Tests.EditMode
{
    public class CharacterPortraitPickerTests
    {
        [Test]
        public void Picker_BuildsOrnateCard_WithTitleCloseGridAndHoverName()
        {
            var host = new VisualElement();
            var overlay = CharacterPortraitPicker.Show(
                host, CharacterPortraitCatalog.DefaultMalePortraitId, _ => { });
            Assert.IsNotNull(overlay, "Overlay do seletor");
            Assert.AreSame(overlay, host.Q(CharacterPortraitPicker.OverlayName));

            var card = overlay.Q(CharacterPortraitPicker.CardName);
            Assert.IsNotNull(card, "Cartão ornamentado");
            Assert.IsTrue(card.ClassListContains("pd-frame-card"), "Classe pd-frame-card");
            Assert.AreEqual(CharacterPortraitPicker.FrameSlice, card.style.unitySliceLeft.value, "9-slice da moldura");

            var title = overlay.Q<Label>("PickerTitle");
            Assert.IsNotNull(title);
            Assert.AreEqual(CharacterPortraitPicker.TitleLabel, title.text);

            Assert.IsNotNull(overlay.Q<Button>(CharacterPortraitPicker.CloseButtonName), "Botão ✕");
            Assert.IsNotNull(overlay.Q<Button>("PickerConfirm"), "Botão confirmar");

            var grid = overlay.Q("PortraitPickerGrid");
            Assert.IsNotNull(grid);
            Assert.AreEqual(CharacterPortraitCatalog.AllPortraitIds.Length, grid.childCount, "32 retratos");

            var hover = overlay.Q<Label>(CharacterPortraitPicker.HoverNameLabelName);
            Assert.IsNotNull(hover);
            Assert.AreEqual("Kael", hover.text, "Nome do retrato padrão masculino sob a grade");

            CharacterPortraitPicker.Close(host);
            Assert.IsNull(host.Q(CharacterPortraitPicker.OverlayName));
        }

        [Test]
        public void Picker_FemaleDefault_ShowsAeliraName()
        {
            var host = new VisualElement();
            CharacterPortraitPicker.Show(host, CharacterPortraitCatalog.DefaultFemalePortraitId, _ => { }, isFemaleDefault: true);
            var hover = host.Q<Label>(CharacterPortraitPicker.HoverNameLabelName);
            Assert.AreEqual("Aelira", hover.text);
            CharacterPortraitPicker.Close(host);
        }
  
        [Test]
        public void Portraits_HaveNoDecorativeCircleFrame()
        {
            var tex = CharacterPortraitView.LoadPreferredPlayer(
                CharacterPortraitCatalog.DefaultMalePortraitId, false);
            Assert.IsNotNull(tex);
            Assert.IsTrue(tex.name.EndsWith("_cut"), "Padrão do Kael usa o recorte com alpha");

            var el = CharacterPortraitView.CreateFramedUitk(80, tex);
            var bg = el.style.backgroundImage.value;
            bool hasFrameTex = (bg.texture != null && bg.texture.name.IndexOf("frame_portrait", System.StringComparison.OrdinalIgnoreCase) >= 0)
                || (bg.sprite != null && bg.sprite.name.IndexOf("frame_portrait", System.StringComparison.OrdinalIgnoreCase) >= 0);
            Assert.IsFalse(hasFrameTex, "Sem anel frame_portrait_circle no fundo");
            Assert.IsNotNull(el.Q(CharacterPortraitView.PhotoObjectName));
            CharacterPortraitPicker.ApplyCellChrome(el, true, false);
            Assert.LessOrEqual(el.style.borderTopWidth.value, 2.1f, "Seleção é brilho leve, não moldura grossa");
        }

        [Test]
        public void Picker_GridIsWideEnoughForAllColumns_AndFooterSitsBelow()
        {
            var host = new VisualElement();
            var overlay = CharacterPortraitPicker.Show(
                host, CharacterPortraitCatalog.DefaultMalePortraitId, _ => { });
            var grid = overlay.Q("PortraitPickerGrid");
            var footer = overlay.Q(CharacterPortraitPicker.FooterName);
            Assert.IsNotNull(grid);
            Assert.IsNotNull(footer, "Rodapé próprio (nome + botão) abaixo da grade");
            Assert.AreEqual(CharacterPortraitCatalog.AllPortraitIds.Length, grid.childCount, "32 retratos");

            CharacterPortraitPicker.GetGridMetrics(
                CharacterPortraitCatalog.AllPortraitIds.Length, out int rows, out float needW, out float needH);
            Assert.AreEqual(4, rows, "32 retratos em 8 colunas são 4 fileiras, não 5");
            Assert.GreaterOrEqual(grid.style.width.value.value, needW - 0.01f, "Largura inclui a margem das células");
            Assert.GreaterOrEqual(grid.style.height.value.value, needH - 0.01f, "Altura cabe as 4 fileiras");

            var card = overlay.Q(CharacterPortraitPicker.CardName);
            Assert.IsNotNull(card);
            int footerIndex = card.IndexOf(footer);
            VisualElement gridOrScroll = card.Q(CharacterPortraitPicker.GridScrollName) ?? grid;
            // se a grade está no scroll, o irmão do rodapé é o scroll; senão a própria grade
            var gridSibling = grid.parent == card ? grid : gridOrScroll;
            int gridIndex = card.IndexOf(gridSibling);
            Assert.Greater(footerIndex, gridIndex, "Rodapé vem depois da grade, não atrás dela");
            Assert.Less(
                CharacterPortraitPicker.CardHeightForRows(rows),
                CharacterPortraitPicker.PanelMaxHeight,
                "Painel cabe em 720p sem rolar, com as 4 fileiras + rodapé");

            CharacterPortraitPicker.Close(host);
        }

        [Test]
        public void ApplyCellChrome_SelectedIsGoldenOutline_HoverIsWeakGlowWithoutGoldBorder()
        {
            var sel = new VisualElement();
            var hov = new VisualElement();
            CharacterPortraitPicker.ApplyCellChrome(sel, true, false);
            CharacterPortraitPicker.ApplyCellChrome(hov, false, true);

            Assert.Greater(sel.style.borderTopWidth.value, 0.9f, "Selecionado tem contorno");
            Assert.LessOrEqual(sel.style.borderTopWidth.value, 2.1f, "Contorno fino, não moldura grossa");
            var gold = sel.style.borderTopColor.value;
            Assert.Greater(gold.r, 0.7f, "Contorno dourado (R)");
            Assert.Greater(gold.g, 0.5f, "Contorno dourado (G)");
            Assert.Greater(gold.a, 0.5f, "Contorno dourado visível");

            Assert.Less(hov.style.borderTopWidth.value, 0.6f, "Hover não leva contorno dourado");
            Assert.Greater(hov.style.backgroundColor.value.a, 0.02f, "Hover é um brilho fraco");

            var both = new VisualElement();
            CharacterPortraitPicker.ApplyCellChrome(both, true, true);
            Assert.Greater(both.style.borderTopWidth.value, 0.9f, "Selecionado+hover continua com o contorno dourado");
        }
    }
}
