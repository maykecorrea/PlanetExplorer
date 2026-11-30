using NUnit.Framework;
using PlanetDiscover.Presentation.UI;
using UnityEngine;
using UnityEngine.UI;

namespace PlanetDiscover.Tests.EditMode
{
    public class LiquidVitalBarTests
    {
        private static void Run(LiquidVitalFxModel fx, DelayedVitalBarModel bar, float seconds, bool cheap = false, float dt = 1f / 60f)
        {
            for (float t = 0f; t < seconds; t += dt)
            {
                bar?.Step(dt);
                fx.Step(bar, dt, cheap);
            }
        }

        [Test]
        public void Fx_Damage_TriggersFlashSloshAndShake()
        {
            var bar = new DelayedVitalBarModel(1f);
            var fx = new LiquidVitalFxModel();
            fx.Snap(1f);
            bar.SetTarget(0.55f);
            fx.Step(bar, 1f / 60f, cheap: false);
            Assert.Greater(fx.Flash, 0.7f, "O impacto deve acender o flash.");
            Assert.Greater(fx.Slosh, 0.7f, "O impacto deve agitar a superfície do líquido.");
            Assert.Greater(fx.Shake, 0.7f, "O impacto deve tremer a moldura.");
            Assert.AreEqual(0f, fx.HealShimmer, 0.0001f, "Dano não dispara o brilho de cura.");
        }

        [Test]
        public void Fx_Flash_IsGoneWithin012Seconds()
        {
            var bar = new DelayedVitalBarModel(1f);
            var fx = new LiquidVitalFxModel();
            fx.Snap(1f);
            bar.SetTarget(0.4f);
            fx.Step(bar, 1f / 60f, cheap: false);
            Assert.Greater(fx.Flash, 0.7f);
            Run(fx, bar, LiquidVitalFxModel.FlashDurationSeconds);
            Assert.Less(fx.Flash, 0.05f, "O flash deve sumir em no máximo 0,12 s e não lavar a barra no quadro seguinte.");
        }

        [Test]
        public void Fx_FlashAndSlosh_DecayOverTime()
        {
            var bar = new DelayedVitalBarModel(1f);
            var fx = new LiquidVitalFxModel();
            fx.Snap(1f);
            bar.SetTarget(0.4f);
            fx.Step(bar, 1f / 60f, cheap: false);
            float flash0 = fx.Flash;
            float slosh0 = fx.Slosh;
            Run(fx, bar, 1.2f);
            Assert.Less(fx.Flash, flash0 * 0.15f, "O flash some em fração de segundo.");
            Assert.Less(fx.Slosh, slosh0, "A onda amortece com o tempo.");
            Assert.AreEqual(0f, fx.Shake, 0.05f, "O tremer acaba rápido.");
        }

        [Test]
        public void Fx_Heal_TriggersShimmer_NotFlash()
        {
            var bar = new DelayedVitalBarModel(0.3f);
            var fx = new LiquidVitalFxModel();
            fx.Snap(0.3f);
            bar.SetTarget(0.85f);
            fx.Step(bar, 1f / 60f, cheap: false);
            Assert.Greater(fx.HealShimmer, 0.8f, "A cura acende o brilho ascendente.");
            Assert.AreEqual(0f, fx.Flash, 0.0001f);
            Assert.Greater(fx.Slosh, 0.2f, "A cura também mexe levemente a superfície.");
            Assert.IsTrue(bar.HealPreviewActive);
        }

        [Test]
        public void Fx_LowPulse_WhenBelow25_AndZeroWhenHealthy()
        {
            var bar = new DelayedVitalBarModel(1f) { FrontSharpness = 0f };
            var fx = new LiquidVitalFxModel();
            fx.Snap(1f);
            bar.SetTarget(0.12f);
            bar.Step(1f / 60f); // sharpness 0: a principal salta para 0,12 neste passo
            fx.Step(bar, 1f / 60f, cheap: false);
            Assert.Less(bar.Front, LiquidVitalFxModel.LowThreshold);
            Assert.Greater(fx.LowPulse, 0.05f, "Vida baixa pulsa.");

            bar.Snap(0.8f);
            fx.Snap(0.8f);
            fx.Step(bar, 1f / 60f, cheap: false);
            Assert.AreEqual(0f, fx.LowPulse, 0.0001f, "Acima de 25 % o pulso some.");
        }

        [Test]
        public void Fx_CheapMode_KillsSloshAndShake_KeepsMildLowPulse()
        {
            var bar = new DelayedVitalBarModel(1f) { Cheap = true, FrontSharpness = 0f };
            var fx = new LiquidVitalFxModel();
            fx.Snap(1f);
            bar.SetTarget(0.1f);
            bar.Step(1f / 60f);
            fx.Step(bar, 1f / 60f, cheap: true);
            Assert.AreEqual(0f, fx.Slosh, 0.0001f);
            Assert.AreEqual(0f, fx.Shake, 0.0001f);
            Assert.Greater(fx.Flash, 0.5f, "O flash continua (é só um float no material).");
            Assert.Greater(fx.LowPulse, 0.1f);
            Assert.Less(fx.LowPulse, 0.4f, "No modo leve o pulso é um valor fixo e baixo.");
        }

        [Test]
        public void Fx_Snap_ClearsMotion_AndNegativeDtIsIgnored()
        {
            var bar = new DelayedVitalBarModel(1f);
            var fx = new LiquidVitalFxModel();
            fx.Snap(1f);
            bar.SetTarget(0.2f);
            fx.Step(bar, 1f / 60f, cheap: false);
            Assert.Greater(fx.Flash, 0.5f);
            fx.Step(bar, -1f, cheap: false);
            Assert.Greater(fx.Flash, 0.5f, "dt negativo não reverte nem apaga o estado.");
            fx.Snap(0.5f);
            Assert.AreEqual(0f, fx.Flash, 0.0001f);
            Assert.AreEqual(0f, fx.Slosh, 0.0001f);
            Assert.AreEqual(0f, fx.Shake, 0.0001f);
            Assert.AreEqual(0f, fx.HealShimmer, 0.0001f);
        }

        [Test]
        public void Fx_ShakeOffset_ScalesWithShake_AndZeroWhenIdle()
        {
            var bar = new DelayedVitalBarModel(1f);
            var fx = new LiquidVitalFxModel();
            fx.Snap(1f);
            fx.ShakeOffset(4f, out float x0, out float y0);
            Assert.AreEqual(0f, x0, 0.0001f);
            Assert.AreEqual(0f, y0, 0.0001f);
            bar.SetTarget(0.5f);
            fx.Step(bar, 1f / 60f, cheap: false);
            fx.ShakeOffset(4f, out float x, out float y);
            Assert.Greater(Mathf.Abs(x) + Mathf.Abs(y), 0.2f);
        }

        [Test]
        public void Assets_ShaderMaterialAndFrame_AreReady()
        {
            var shader = Shader.Find(LiquidVitalBarView.ShaderName);
            Assert.IsNotNull(shader, "Shader UI/LiquidVitalBar precisa entrar no projeto (e no material em Resources).");
            var mat = Resources.Load<Material>(LiquidVitalBarView.MaterialResource);
            Assert.IsNotNull(mat, "Resources/UI/LiquidVitalBar.mat ancora o shader no build.");
            var tex = Resources.Load<Texture2D>(LiquidVitalBarView.FrameResource);
            Assert.IsNotNull(tex, "A moldura oficial precisa estar em Resources.");
            Assert.AreEqual(915, tex.width);
            Assert.AreEqual(121, tex.height);
            Assert.AreEqual(0f, tex.GetPixel(0, 0).a, 0.001f, "Canto deve ser alfa 0 (sem checker).");
            Assert.AreEqual(0f, tex.GetPixel(tex.width - 1, 0).a, 0.001f);
            Assert.AreEqual(0f, tex.GetPixel(0, tex.height - 1).a, 0.001f);
            Assert.AreEqual(0f, tex.GetPixel(tex.width - 1, tex.height - 1).a, 0.001f);
            var mid = tex.GetPixel(tex.width / 2, tex.height / 2);
            Assert.Greater(mid.a, 0.95f, "O centro do tubo é opaco.");
            Assert.Less(mid.maxColorComponent, 0.40f, "O interior é metal escuro, não o cinza do checkerboard.");
            // Filete ciano no topo da cavidade (por volta de y=10..20 na arte; Texture2D y=0 é a base).
            var rim = tex.GetPixel(tex.width / 2, tex.height - 12);
            Assert.Greater(rim.a, 0.8f);
            Assert.Greater(rim.b, rim.r + 0.15f, "O filete superior é ciano, não residual do fundo.");
        }

        [Test]
        public void View_Build_PushesFillGhostAndKindColorsToMaterial()
        {
            var canvasGo = new GameObject("LiquidBarTestCanvas", typeof(Canvas));
            try
            {
                var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                var view = LiquidVitalBarView.Build(canvasGo.transform, "Hp",
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                    Vector2.zero, LiquidVitalBarView.SizeForWidth(400f),
                    LiquidVitalKind.Health, font, 12);
                Assert.IsNotNull(view.LiquidMaterial, "A view precisa de um material instanciado do shader.");
                var bar = new DelayedVitalBarModel(1f);
                var fx = new LiquidVitalFxModel();
                bar.SetTarget(0.5f);
                bar.Step(0f); // mantém Front em 1, Ghost em 1, Target 0.5 — queremos um rastro visível
                // Força um estado conhecido: snap 0.8, perde para 0.4, um passo.
                bar.Snap(0.8f);
                bar.SetTarget(0.4f);
                fx.Snap(0.8f);
                fx.Step(bar, 1f / 60f, cheap: false);
                view.Apply(bar, fx, "400 / 1000", cheap: false);
                Assert.AreEqual("400 / 1000", view.ValueText.text);
                Assert.AreEqual(bar.Front, view.LiquidMaterial.GetFloat("_Fill"), 0.0001f);
                Assert.AreEqual(bar.Ghost, view.LiquidMaterial.GetFloat("_GhostFill"), 0.0001f);
                Assert.Greater(view.LiquidMaterial.GetFloat("_Flash"), 0.5f);
                var liq = view.LiquidMaterial.GetColor("_LiquidColor");
                Assert.Greater(liq.r, liq.b, "HP usa o líquido carmesim.");
                var ghost = view.LiquidMaterial.GetColor("_GhostColor");
                Assert.Less(ghost.maxColorComponent, 0.55f, "O rastro de HP é vinho escuro, não um bloco bege.");
                Assert.Less(ghost.a, 0.8f, "O rastro é translúcido.");
                Assert.GreaterOrEqual(LiquidVitalBarView.BarGapPx, 4f);
                Assert.LessOrEqual(LiquidVitalBarView.BarGapPx, 6f);
            }
            finally
            {
                Object.DestroyImmediate(canvasGo);
            }
        }
        [Test]
        public void View_SmallBar_CapsScaleWithHeight_LiquidAndTextClippedInsideCavity()
        {
            var canvasGo = new GameObject("LiquidBarCavityCanvas", typeof(Canvas));
            try
            {
                var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                Vector2 size = LiquidVitalBarView.SizeForWidth(250f); // ~33 px de altura, como no dock do HUD
                var view = LiquidVitalBarView.Build(canvasGo.transform, "Mp",
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                    Vector2.zero, size, LiquidVitalKind.Mana, font, 11);
                view.RefreshInsets();
                float s = size.y / LiquidVitalBarView.NativeHeight;
                var frame = view.transform.Find("Frame").GetComponent<Image>();
                if (frame.sprite != null)
                {
                    float capPx = frame.sprite.border.x * (100f / frame.sprite.pixelsPerUnit) / frame.pixelsPerUnitMultiplier;
                    Assert.AreEqual(LiquidVitalBarView.BorderLeft * s, capPx, 0.6f,
                        "A tampa dourada do 9-slice precisa escalar com a altura (antes ficava em 98 px e o líquido estourava por cima).");
                }
                var host = (RectTransform)view.transform.Find("LiquidHost");
                Assert.IsNotNull(host.GetComponent<RectMask2D>(), "O líquido é recortado exatamente na cavidade.");
                Assert.GreaterOrEqual(host.offsetMin.x, 80f * s - 0.5f, "O líquido começa depois da tampa esquerda.");
                Assert.GreaterOrEqual(-host.offsetMax.x, 80f * s - 0.5f, "O líquido termina antes da tampa direita.");
                Assert.GreaterOrEqual(host.offsetMin.y, 20f * s, "Não vaza pelo filete inferior.");
                Assert.GreaterOrEqual(-host.offsetMax.y, 20f * s, "Não vaza pelo filete superior.");
                var trt = view.ValueText.rectTransform;
                Assert.AreEqual(host.offsetMin, trt.offsetMin, "Os números ficam centrados na cavidade.");
                Assert.AreEqual(host.offsetMax, trt.offsetMax);
                Assert.AreEqual(TextAnchor.MiddleCenter, view.ValueText.alignment);
                Assert.IsNotNull(view.ValueText.GetComponent<Shadow>());
                float inner = size.y - (LiquidVitalBarView.InsetTop + LiquidVitalBarView.InsetBottom) * s;
                Assert.LessOrEqual(view.ValueText.fontSize, inner + 2f, "A fonte cabe na altura interna do tubo.");
                Assert.GreaterOrEqual(view.ValueText.fontSize, 9);
                var liq = view.LiquidMaterial.GetColor("_LiquidColor");
                Assert.Greater(liq.b, liq.r + 0.4f, "MP usa líquido safira.");
                foreach (float f in new[] { 1f, 0.5f, 0.05f, 0f })
                {
                    var bar = new DelayedVitalBarModel(f);
                    var fx = new LiquidVitalFxModel();
                    fx.Snap(f);
                    fx.Step(bar, 1f / 60f, cheap: false);
                    view.Apply(bar, fx, "2 / 44", cheap: false);
                    Assert.AreEqual(f, view.LiquidMaterial.GetFloat("_Fill"), 0.0001f);
                }
            }
            finally
            {
                Object.DestroyImmediate(canvasGo);
            }
        }

        [Test]
        public void View_FrameMultiplierAndFont_Helpers()
        {
            Assert.AreEqual(1f, LiquidVitalBarView.FrameBorderMultiplier(LiquidVitalBarView.NativeHeight), 1e-4f);
            Assert.AreEqual(121f / 33f, LiquidVitalBarView.FrameBorderMultiplier(33f), 1e-3f);
            Assert.AreEqual(1f, LiquidVitalBarView.FrameBorderMultiplier(0f), 1e-4f);
            int f33 = LiquidVitalBarView.ValueFontSize(33f, 11);
            Assert.That(f33, Is.InRange(9, 14));
            Assert.LessOrEqual(LiquidVitalBarView.ValueFontSize(121f, 30), 17);
        }
    }
}
