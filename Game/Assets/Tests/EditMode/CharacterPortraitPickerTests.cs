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
    }
}
