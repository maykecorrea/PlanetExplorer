using System;
using NUnit.Framework;
using PlanetDiscover.Core;
using PlanetDiscover.Presentation.UI;
using UnityEngine.UIElements;

namespace PlanetDiscover.Tests.EditMode
{
    public class MultiLanguageLocalizationTests
    {
        private static readonly GameLanguage[] AllLanguages =
        {
            GameLanguage.BR,
            GameLanguage.EN,
            GameLanguage.PT,
            GameLanguage.FR,
            GameLanguage.AL,
            GameLanguage.CH,
            GameLanguage.AR
        };

        [Test]
        public void AllSevenLanguages_TranslateCoreUiStrings()
        {
            string[] coreSamples =
            {
                "ENTRAR",
                "CONFIGURAÇÕES",
                "INVENTÁRIO",
                "CONTINUAR JORNADA  ▸",
                "SUPER BAÚ DO TESOURO",
                "Soberanos",
                "Força",
                "ÁRVORE DE HABILIDADES"
            };

            foreach (GameLanguage lang in AllLanguages)
            {
                foreach (string src in coreSamples)
                {
                    string translated = LocalizationCatalog.TranslateText(src, lang);
                    Assert.IsFalse(string.IsNullOrWhiteSpace(translated), $"Empty translation for '{src}' in {lang}");

                    if (lang == GameLanguage.BR)
                    {
                        Assert.AreEqual(src, translated, $"BR must preserve verbatim source for '{src}'");
                    }
                    else if (lang != GameLanguage.PT)
                    {
                        Assert.AreNotEqual(src, translated, $"Expected translated string for '{src}' in {lang}");
                    }
                }
            }
        }

        [Test]
        public void AllSevenLanguages_TranslateParameterizedTemplates()
        {
            Assert.AreEqual("Groupe (2/5)", LocalizationCatalog.TranslateText("Grupo (2/5)", GameLanguage.FR));
            Assert.AreEqual("Gruppe (2/5)", LocalizationCatalog.TranslateText("Grupo (2/5)", GameLanguage.AL));
            Assert.AreEqual("队伍 (2/5)", LocalizationCatalog.TranslateText("Grupo (2/5)", GameLanguage.CH));
            Assert.AreEqual("الفريق (2/5)", LocalizationCatalog.TranslateText("Grupo (2/5)", GameLanguage.AR));

            Assert.AreEqual("PV : 137 / 140", LocalizationCatalog.TranslateText("Vida: 137 / 140", GameLanguage.FR));
            Assert.AreEqual("Leben: 137 / 140", LocalizationCatalog.TranslateText("Vida: 137 / 140", GameLanguage.AL));
            Assert.AreEqual("生命：137 / 140", LocalizationCatalog.TranslateText("Vida: 137 / 140", GameLanguage.CH));
            Assert.AreEqual("الصحة: 137 / 140", LocalizationCatalog.TranslateText("Vida: 137 / 140", GameLanguage.AR));

            Assert.AreEqual("+450 Souverains", LocalizationCatalog.TranslateText("+450 Soberanos", GameLanguage.FR));
            Assert.AreEqual("+450 Souveräne", LocalizationCatalog.TranslateText("+450 Soberanos", GameLanguage.AL));
            Assert.AreEqual("+450 君主币", LocalizationCatalog.TranslateText("+450 Soberanos", GameLanguage.CH));
            Assert.AreEqual("+450 سوفرين", LocalizationCatalog.TranslateText("+450 Soberanos", GameLanguage.AR));

            Assert.AreEqual("Niv. 7", LocalizationCatalog.TranslateText("Nv. 7", GameLanguage.FR));
            Assert.AreEqual("St. 7", LocalizationCatalog.TranslateText("Nv. 7", GameLanguage.AL));
            Assert.AreEqual("等级 7", LocalizationCatalog.TranslateText("Nv. 7", GameLanguage.CH));
            Assert.AreEqual("مستوى 7", LocalizationCatalog.TranslateText("Nv. 7", GameLanguage.AR));
        }

        [Test]
        public void AllSevenLanguages_PreserveRichTextTags()
        {
            const string rich = "<color=#FFD54F>Soberanos</color>: 150";
            foreach (GameLanguage lang in AllLanguages)
            {
                string result = LocalizationCatalog.TranslateText(rich, lang);
                StringAssert.Contains("<color=#FFD54F>", result, $"Opening tag lost in {lang}");
                StringAssert.Contains("</color>", result, $"Closing tag lost in {lang}");
                StringAssert.Contains("150", result, $"Numeric value lost in {lang}");
            }
        }

        [Test]
        public void AllGameplayKeys_ResolveNonEmptyAcrossAllSevenLanguages()
        {
            foreach (GameLanguage lang in AllLanguages)
            {
                foreach (string key in LocalizationCatalog.AllGameplayKeys)
                {
                    string value = LocalizationCatalog.Get(key, lang);
                    Assert.IsFalse(string.IsNullOrWhiteSpace(value), $"Key '{key}' empty for {lang}");
                    Assert.AreNotEqual(key, value, $"Key '{key}' fell back to raw key for {lang}");
                }
            }
        }

        [Test]
        public void RuntimeTranslator_SwitchesLosslesslyAcrossAllSevenLanguages()
        {
            var root = new VisualElement();
            var btn = new Button { text = "CONFIGURAÇÕES" };
            var lbl = new Label("Vida: 100 / 120") { tooltip = "Soberanos" };
            var input = new TextField("USUÁRIO") { value = "PlayerName123" };
            root.Add(btn);
            root.Add(lbl);
            root.Add(input);

            GameLanguage[] sequence =
            {
                GameLanguage.EN,
                GameLanguage.FR,
                GameLanguage.AL,
                GameLanguage.CH,
                GameLanguage.AR,
                GameLanguage.PT,
                GameLanguage.BR
            };

            foreach (GameLanguage lang in sequence)
            {
                RuntimeEnglishTextTranslator.ApplyToVisualTree(root, lang);
                Assert.AreEqual("PlayerName123", input.value, $"User input must never be translated in {lang}");
            }

            // Final step is BR: must restore verbatim original PT-BR without corruption
            Assert.AreEqual("CONFIGURAÇÕES", btn.text);
            Assert.AreEqual("Vida: 100 / 120", lbl.text);
            Assert.AreEqual("Soberanos", lbl.tooltip);
            Assert.AreEqual("USUÁRIO", input.labelElement.text);
        }
    }
}
