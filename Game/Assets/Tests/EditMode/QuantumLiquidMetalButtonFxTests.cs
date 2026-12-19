using NUnit.Framework;
using PlanetDiscover.Presentation.UI;
using UnityEngine.UIElements;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>Efeito "Azul Metálico Líquido Quântico": texto preservado, liga/desliga limpo e animação segura.</summary>
    public class QuantumLiquidMetalButtonFxTests
    {
        [Test]
        public void Attach_MovesTextToTopLabel_AndStartsInactive()
        {
            var button = new Button { text = "✦  CONTINUAR" };
            var fx = QuantumLiquidMetalButtonFx.Attach(button);

            Assert.IsNotNull(fx);
            Assert.AreEqual(string.Empty, button.text, "Texto nativo do botão desenharia por baixo das camadas.");
            Assert.AreEqual("✦  CONTINUAR", fx.Text);
            Assert.AreSame(fx.Label, button.Q<Label>(QuantumLiquidMetalButtonFx.LabelName));
            Assert.AreSame(fx.Label, button[button.childCount - 1], "Label precisa ficar acima de todas as camadas.");
            Assert.IsFalse(fx.IsActive);
            Assert.IsFalse(button.ClassListContains(QuantumLiquidMetalButtonFx.ActiveClass));
            Assert.IsNull(QuantumLiquidMetalButtonFx.Attach(null));
        }

        [Test]
        public void SetActive_TogglesClass_AndTickNeverThrows()
        {
            var button = new Button { text = "A" };
            var fx = QuantumLiquidMetalButtonFx.Attach(button);

            fx.SetActive(true);
            Assert.IsTrue(button.ClassListContains(QuantumLiquidMetalButtonFx.ActiveClass));
            Assert.IsNotNull(button.Q<VisualElement>("QlmTextScrim"), "Lente central de contraste QlmTextScrim deve existir atrás do texto.");
            Assert.GreaterOrEqual(fx.Label.style.color.value.r, 0.90f, "Texto QLM ativo deve ser branco luminoso de alto contraste.");
            Assert.GreaterOrEqual(fx.Label.style.unityTextOutlineWidth.value, 1.0f, "Texto QLM ativo deve ter contorno escuro legível.");
            Assert.DoesNotThrow(() => { for (int i = 0; i < 240; i++) fx.Tick(i / 60f); });

            fx.Text = "✦  CONTINUAR JORNADA";
            Assert.AreEqual("✦  CONTINUAR JORNADA", fx.Label.text);

            fx.SetActive(false);
            Assert.IsFalse(button.ClassListContains(QuantumLiquidMetalButtonFx.ActiveClass));
            Assert.DoesNotThrow(() => fx.Tick(5f));
            fx.Text = null;
            Assert.AreEqual(string.Empty, fx.Text);
        }
    }
}
