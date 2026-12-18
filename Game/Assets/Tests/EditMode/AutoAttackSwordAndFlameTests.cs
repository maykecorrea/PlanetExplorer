using System;
using System.Collections.Generic;
using NUnit.Framework;
using PlanetDiscover.Core;
using PlanetDiscover.Presentation;
using PlanetDiscover.Presentation.UI;
using UnityEngine;
using UnityEngine.UI;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Testes EditMode do Medalhão AAA de Ataque Automático (Espada Cósmica + Fogo Tricolor Dourado/Rosa/Azul + 7 Idiomas):
    /// - Catálogo puro <see cref="AutoAttackLocalizationCatalog"/> nos 7 valores de <see cref="GameLanguage"/>;
    /// - Assets RGBA em Resources (<c>icon_auto_attack_sword_aaa</c>, <c>frame_auto_attack_medallion_aaa</c>) e shader
    ///   <c>UI/AutoAttackTricolorFlame</c>;
    /// - Sincronização ao vivo com <see cref="GameSettingsManager.CurrentLanguage"/> sem nunca travar em "AUTO ON";
    /// - Transição OFF → ON do fogo tricolor (Dourado + Rosa + Azul), anel rúnico rotativo e 28 faíscas animadas.
    /// </summary>
    public sealed class AutoAttackSwordAndFlameTests
    {
        private readonly List<GameObject> _spawned = new List<GameObject>();
        private GameLanguage _savedLanguage;
        private bool _savedAutoAttack;

        [SetUp]
        public void SetUp()
        {
            GameSettingsManager.EnsureLoaded();
            _savedLanguage = GameSettingsManager.CurrentLanguage;
            _savedAutoAttack = AutoAttackToggleState.Enabled;
            AutoAttackToggleState.Enabled = false;
            GameSettingsManager.SetLanguage(GameLanguage.BR);
        }

        [TearDown]
        public void TearDown()
        {
            for (int i = 0; i < _spawned.Count; i++)
            {
                if (_spawned[i] != null)
                    UnityEngine.Object.DestroyImmediate(_spawned[i]);
            }
            _spawned.Clear();
            AutoAttackToggleState.Enabled = _savedAutoAttack;
            GameSettingsManager.SetLanguage(_savedLanguage);
            HudSafeArea.ResetForTests();
        }

        private Transform CreateTestCanvas()
        {
            var go = new GameObject("AutoAttackTestCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            _spawned.Add(go);
            go.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var sc = go.GetComponent<CanvasScaler>();
            sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            sc.referenceResolution = new Vector2(1920f, 1080f);
            return go.transform;
        }

        [Test]
        public void LocalizationCatalog_CoversAllSevenGameLanguages_WithExactLabelsAndTooltips()
        {
            var enumValues = (GameLanguage[])Enum.GetValues(typeof(GameLanguage));
            Assert.AreEqual(7, enumValues.Length, "GameLanguage deve conter os 7 idiomas oficiais.");
            Assert.AreEqual(7, AutoAttackLocalizationCatalog.AllLanguages.Count);

            Assert.AreEqual("AUTO ATAQUE", AutoAttackLocalizationCatalog.GetButtonLabel(GameLanguage.BR));
            Assert.AreEqual("AUTO ATAQUE", AutoAttackLocalizationCatalog.GetButtonLabel(GameLanguage.PT));
            Assert.AreEqual("AUTO ATTACK", AutoAttackLocalizationCatalog.GetButtonLabel(GameLanguage.EN));
            Assert.AreEqual("ATTAQUE AUTO", AutoAttackLocalizationCatalog.GetButtonLabel(GameLanguage.FR));
            Assert.AreEqual("AUTO-ANGRIFF", AutoAttackLocalizationCatalog.GetButtonLabel(GameLanguage.AL));
            Assert.AreEqual("自动攻击", AutoAttackLocalizationCatalog.GetButtonLabel(GameLanguage.CH));
            Assert.AreEqual("هجوم تلقائي", AutoAttackLocalizationCatalog.GetButtonLabel(GameLanguage.AR));

            Assert.AreEqual("Ataque Automático [Espaço]", AutoAttackLocalizationCatalog.GetTooltipBase(GameLanguage.BR));
            Assert.AreEqual("Ataque Automático [Espaço]", AutoAttackLocalizationCatalog.GetTooltipBase(GameLanguage.PT));

            foreach (GameLanguage lang in enumValues)
            {
                string label = AutoAttackLocalizationCatalog.GetButtonLabel(lang);
                Assert.IsFalse(string.IsNullOrWhiteSpace(label), $"Label vazio para {lang}");
                Assert.AreNotEqual("AUTO", label, $"Label nunca pode ser 'AUTO' genérico ({lang})");
                Assert.AreNotEqual("AUTO ON", label, $"Label nunca pode travar em 'AUTO ON' ({lang})");

                string tipOn = AutoAttackLocalizationCatalog.GetTooltip(lang, enabled: true);
                string tipOff = AutoAttackLocalizationCatalog.GetTooltip(lang, enabled: false);
                Assert.IsFalse(string.IsNullOrWhiteSpace(tipOn), $"Tooltip ON vazio para {lang}");
                Assert.IsFalse(string.IsNullOrWhiteSpace(tipOff), $"Tooltip OFF vazio para {lang}");
                Assert.AreNotEqual(tipOn, tipOff, $"Tooltip ON e OFF devem diferenciar estado ({lang})");
                Assert.IsTrue(tipOn.Contains(AutoAttackLocalizationCatalog.GetTooltipBase(lang)));
                Assert.IsTrue(tipOff.Contains(AutoAttackLocalizationCatalog.GetTooltipBase(lang)));

                float pillW = AutoAttackLocalizationCatalog.GetPreferredPillWidth(lang);
                Assert.GreaterOrEqual(pillW, 74f, $"Pílula muito estreita para {lang}");
                Assert.LessOrEqual(pillW, 96f, $"Pílula não pode invadir a borda direita da tela para {lang}");
            }

            Assert.IsTrue(AutoAttackLocalizationCatalog.RequiresUnicodeFallbackFont(GameLanguage.CH));
            Assert.IsTrue(AutoAttackLocalizationCatalog.RequiresUnicodeFallbackFont(GameLanguage.AR));
            Assert.IsFalse(AutoAttackLocalizationCatalog.RequiresUnicodeFallbackFont(GameLanguage.BR));
            Assert.IsFalse(AutoAttackLocalizationCatalog.RequiresUnicodeFallbackFont(GameLanguage.EN));
        }

        [Test]
        public void AssetsAndShader_LoadCleanlyFromResources_WithRequiredProperties()
        {
            var swordTex = Resources.Load<Texture2D>(AutoAttackToggleButton.IconResource);
            Assert.IsNotNull(swordTex, "Asset RGBA da espada cósmica deve existir em Resources/Textures/UI/Hud/icon_auto_attack_sword_aaa.png.");
            Assert.GreaterOrEqual(swordTex.width, 256, "Textura da espada deve ter alta resolução.");
            Assert.AreEqual(swordTex.width, swordTex.height, "Textura da espada deve ser quadrada.");

            var medallionTex = Resources.Load<Texture2D>(AutoAttackToggleButton.MedallionFrameResource);
            Assert.IsNotNull(medallionTex, "Asset RGBA da moldura do medalhão deve existir em Resources/Textures/UI/Hud/frame_auto_attack_medallion_aaa.png.");
            Assert.GreaterOrEqual(medallionTex.width, 256);
            Assert.AreEqual(medallionTex.width, medallionTex.height);

            var shader = Resources.Load<Shader>(AutoAttackToggleButton.FlameShaderResource)
                         ?? Shader.Find(AutoAttackToggleButton.FlameShaderName);
            Assert.IsNotNull(shader, "Shader UI/AutoAttackTricolorFlame deve existir em Resources/Shaders/UI/UI_AutoAttackTricolorFlame.shader.");
            Assert.AreEqual(AutoAttackToggleButton.FlameShaderName, shader.name);

            var mat = new Material(shader);
            try
            {
                Assert.IsTrue(mat.HasProperty("_FlameIntensity"), "Shader precisa expor _FlameIntensity.");
                Assert.IsTrue(mat.HasProperty("_AnimTime"), "Shader precisa expor _AnimTime.");
                Assert.IsTrue(mat.HasProperty("_IgniteBurst"), "Shader precisa expor _IgniteBurst.");
                Assert.IsTrue(mat.HasProperty("_ColorGold"), "Shader precisa expor _ColorGold.");
                Assert.IsTrue(mat.HasProperty("_ColorPink"), "Shader precisa expor _ColorPink.");
                Assert.IsTrue(mat.HasProperty("_ColorBlue"), "Shader precisa expor _ColorBlue.");
                Assert.IsTrue(mat.HasProperty("_StencilComp"), "Shader UI precisa suportar Stencil do Canvas.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(mat);
            }
        }

        [Test]
        public void Button_SyncsLiveAcrossAllSevenLanguages_NeverStuckOnAutoOn()
        {
            var canvas = CreateTestCanvas();
            var btn = AutoAttackToggleButton.EnsureAbovePotionDock(canvas, null);
            Assert.IsNotNull(btn);
            Assert.IsTrue(btn.HasSwordTexture, "Botão deve exibir a espada cósmica AAA (jamais círculo vazio).");
            Assert.IsTrue(btn.HasMedallionTexture, "Botão deve carregar a moldura esculpida do medalhão.");
            Assert.IsNotNull(btn.StatusPillText);
            Assert.IsNotNull(btn.TooltipText);

            var languages = new[]
            {
                GameLanguage.BR,
                GameLanguage.EN,
                GameLanguage.PT,
                GameLanguage.FR,
                GameLanguage.AL,
                GameLanguage.CH,
                GameLanguage.AR,
                GameLanguage.BR
            };

            foreach (var lang in languages)
            {
                GameSettingsManager.SetLanguage(lang);
                btn.ForceSyncVisualsForTests(1.25f, 0.016f);

                string expectedPill = AutoAttackLocalizationCatalog.GetButtonLabel(lang);
                Assert.AreEqual(lang, btn.AppliedLanguage);
                Assert.AreEqual(expectedPill, btn.StatusPillText.text, $"Pílula deve atualizar ao vivo para {lang} quando OFF.");
                Assert.AreEqual(AutoAttackLocalizationCatalog.GetTooltip(lang, enabled: false), btn.TooltipText.text);

                // Mesmo quando ativado (ON), NUNCA volta para "AUTO ON"!
                AutoAttackToggleState.Enabled = true;
                btn.ForceSyncVisualsForTests(1.50f, 0.016f);
                Assert.AreEqual(expectedPill, btn.StatusPillText.text, $"Pílula deve manter tradução '{expectedPill}' quando ON ({lang}), nunca 'AUTO ON'.");
                Assert.AreEqual(AutoAttackLocalizationCatalog.GetTooltip(lang, enabled: true), btn.TooltipText.text);

                AutoAttackToggleState.Enabled = false;
            }
        }

        [Test]
        public void Button_TricolorFlameEffect_IgnitesOnActivation_AnimatesEmbersAndRunicRing_AndExtinguishesCleanly()
        {
            var canvas = CreateTestCanvas();
            var btn = AutoAttackToggleButton.EnsureAbovePotionDock(canvas, null);
            Assert.IsNotNull(btn);
            Assert.GreaterOrEqual(btn.ActiveEmberCount, 24, "Deve haver pelo menos 24 faíscas/brasas tricolores animadas.");

            // Estado inicial OFF: chama zerada
            AutoAttackToggleState.Enabled = false;
            btn.ForceSyncVisualsForTests(0.25f, 0f);
            Assert.AreEqual(0f, btn.FlameIntensity, 0.001f);
            if (btn.HasFlameShader)
                Assert.AreEqual(0f, btn.FlameMaterial.GetFloat("_FlameIntensity"), 0.001f);

            // Ativação ON: ignição + rampa até intensidade máxima + anel rúnico girando
            AutoAttackToggleState.Enabled = true;
            btn.ForceSyncVisualsForTests(0.50f, 0.05f);
            Assert.Greater(btn.IgniteBurst, 0f, "Ativação deve disparar onda de ignição.");

            for (int step = 0; step < 12; step++)
                btn.ForceSyncVisualsForTests(0.60f + step * 0.05f, 0.05f);

            Assert.AreEqual(1f, btn.FlameIntensity, 0.01f, "Fogo tricolor deve alcançar intensidade plena 1.0 quando ON.");
            if (btn.HasFlameShader)
                Assert.AreEqual(1f, btn.FlameMaterial.GetFloat("_FlameIntensity"), 0.01f);

            Assert.IsNotNull(btn.RunicRingRect);
            float zRotA = btn.RunicRingRect.localRotation.eulerAngles.z;
            btn.ForceSyncVisualsForTests(2.40f, 0.05f);
            float zRotB = btn.RunicRingRect.localRotation.eulerAngles.z;
            Assert.Greater(Mathf.Abs(Mathf.DeltaAngle(zRotA, zRotB)), 10f, "Anel rúnico deve girar continuamente quando ON.");

            // Verifica paleta tricolor distinta (Dourado, Rosa/Magenta, Azul Elétrico)
            Color goldEmber = AutoAttackToggleButton.EvaluateEmberColor(0, 0.1f);
            Color pinkEmber = AutoAttackToggleButton.EvaluateEmberColor(1, 0.2f);
            Color blueEmber = AutoAttackToggleButton.EvaluateEmberColor(2, 0.2f);
            Assert.Greater(goldEmber.r, 0.90f, "Brasa dourada deve ter canal R alto.");
            Assert.Greater(goldEmber.g, 0.70f, "Brasa dourada deve ter canal G alto.");
            Assert.Greater(pinkEmber.r, 0.85f, "Brasa rosa/magenta deve ter canal R alto.");
            Assert.Greater(pinkEmber.b, 0.65f, "Brasa rosa/magenta deve ter canal B alto.");
            Assert.Less(pinkEmber.g, 0.45f, "Brasa rosa/magenta deve manter magenta saturado.");
            Assert.Greater(blueEmber.b, 0.90f, "Brasa azul elétrica deve ter canal B máximo.");
            Assert.Greater(blueEmber.g, 0.60f, "Brasa azul elétrica deve ter componente ciano luminoso.");

            // Desativação OFF: chama extingue suavemente até 0
            AutoAttackToggleState.Enabled = false;
            for (int step = 0; step < 16; step++)
                btn.ForceSyncVisualsForTests(3.00f + step * 0.05f, 0.05f);

            Assert.AreEqual(0f, btn.FlameIntensity, 0.001f, "Fogo tricolor deve apagar completamente ao desligar.");
        }

        [Test]
        public void Button_PreservesRightRailDimensions_AndStaysWithinViewport()
        {
            Assert.AreEqual(74f, AutoAttackToggleButton.Size, 0.01f);
            Assert.AreEqual(14f, AutoAttackToggleButton.GapAboveDock, 0.01f);
            Assert.AreEqual(108f, AutoAttackToggleButton.ReservedHeight, 0.01f);

            var rect = HudRightRailStyle.AutoAttackRect(1920f, 1080f, 0f);
            float centerX = rect.Left + rect.Width * 0.5f;
            foreach (var lang in AutoAttackLocalizationCatalog.AllLanguages)
            {
                float halfPill = AutoAttackLocalizationCatalog.GetPreferredPillWidth(lang) * 0.5f;
                Assert.LessOrEqual(centerX + halfPill, 1916f, $"Pílula em {lang} não pode ultrapassar a borda direita de 1920px.");
            }
        }
    }
}
