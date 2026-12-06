using NUnit.Framework;
using PlanetDiscover.Backend;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Presentation;
using PlanetDiscover.Presentation.UI;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.UIElements;

namespace PlanetDiscover.Tests.EditMode
{
    public sealed class EnglishLocalizationCompletenessTests
    {
        private GameLanguage _savedLang;

        [SetUp]
        public void SetUp()
        {
            GameSettingsManager.EnsureLoaded();
            _savedLang = GameSettingsManager.CurrentLanguage;
        }

        [TearDown]
        public void TearDown()
        {
            GameSettingsManager.SetLanguage(_savedLang);
            LocalizationCatalog.ActiveLanguage = _savedLang;
        }

        [Test]
        public void LocalizationCatalog_UsesSovereignsAndSyncsWithSettingsAndSession()
        {
            Assert.AreEqual("Sovereigns", LocalizationCatalog.Get("inventory.gold", GameLanguage.EN),
                "English currency must always be Sovereigns, never Gold.");

            GameSettingsManager.SetLanguage(GameLanguage.EN);
            Assert.AreEqual(GameLanguage.EN, LocalizationCatalog.ActiveLanguage);
            Assert.IsTrue(LocalizationCatalog.IsEnglishActive);
            Assert.AreEqual("HOSTILE ORBIT", PlanetConquestManager.GetStageLabel(PlanetConquestStage.OrbitalContested));
            Assert.AreEqual("SPEAR (+15% ATK)", OrbitalBattleSimulation.GetFormationDisplayName(OrbitalFleetFormation.Spearhead));
            Assert.AreEqual("QUANTUM SIPHON (ORBITAL PARASITE)", OrbitalEventDirector.GetDisplayTitle(OrbitalDynamicEventKind.QuantumSiphon));

            var session = new GameSession(42);
            session.SetLanguage(GameLanguage.BR);
            Assert.AreEqual(GameLanguage.BR, LocalizationCatalog.ActiveLanguage);
            Assert.IsFalse(LocalizationCatalog.IsEnglishActive);
            Assert.AreEqual("ÓRBITA HOSTIL", PlanetConquestManager.GetStageLabel(PlanetConquestStage.OrbitalContested));
        }

        [Test]
        public void EnglishTextCatalog_TranslatesAllCoreScreensAndParameterizedTemplates()
        {
            Assert.AreEqual("SIGN IN", EnglishTextCatalog.Translate("ENTRAR"));
            Assert.AreEqual("CREATE ACCOUNT", EnglishTextCatalog.Translate("CRIAR CONTA"));
            Assert.AreEqual("CONTINUE JOURNEY  ▸", EnglishTextCatalog.Translate("CONTINUAR JORNADA  ▸"));
            Assert.AreEqual("NEW GAME (STORY)", EnglishTextCatalog.Translate("NOVO JOGO (HISTÓRIA)"));
            Assert.AreEqual("CREATE THE BEARER OF ANU", EnglishTextCatalog.Translate("CRIAÇÃO DO PORTADOR DE ANU"));
            Assert.AreEqual("SETTINGS", EnglishTextCatalog.Translate("CONFIGURAÇÕES"));
            Assert.AreEqual("LAUNCH INTO 3D SPACE", EnglishTextCatalog.Translate("DECOLAR NO ESPAÇO 3D"));
            Assert.AreEqual("COSMIC COMBAT", EnglishTextCatalog.Translate("COMBATE CÓSMICO"));
            Assert.AreEqual("CONQUER 1ST BASE", EnglishTextCatalog.Translate("CONQUISTAR 1ª BASE"));
            Assert.AreEqual("THE CEILING IS COLLAPSING! DECIDE IN UNDER 7 SECONDS!",
                EnglishTextCatalog.Translate("O TETO ESTÁ DESABANDO! DECIDA EM MENOS DE 7 SEGUNDOS!"));

            // Parameterized templates & dynamic strings
            Assert.AreEqual("Party (2/5)", EnglishTextCatalog.Translate("Grupo (2/5)"));
            Assert.AreEqual("HP: 137 / 140", EnglishTextCatalog.Translate("Vida: 137 / 140"));
            Assert.AreEqual("10:45:09  ·  Day 2", EnglishTextCatalog.Translate("10:45:09 · Dia 2"));
            Assert.AreEqual("+450 Sovereigns", EnglishTextCatalog.Translate("+450 Soberanos"));
            Assert.AreEqual("QUANTUM ENERGY: 60/100  (Triangle Kills: 3)",
                EnglishTextCatalog.Translate("ENERGIA QUÂNTICA: 60/100 (Triângulo Abates: 3)"));
            Assert.AreEqual("COSMIC VICTORY AT PYROS IV!",
                EnglishTextCatalog.Translate("VITÓRIA CÓSMICA EM PYROS IV!"));
            Assert.AreEqual("COLONIAL EMPIRE: 3/10 Planets Conquered",
                EnglishTextCatalog.Translate("IMPÉRIO COLONIAL: 3/10 Planetas Conquistados"));

            // Rich text tag preservation
            string rich = "<color=#FFD54F>Soberanos</color>: 150";
            string richEn = EnglishTextCatalog.Translate(rich);
            Assert.AreEqual("<color=#FFD54F>Sovereigns</color>: 150", richEn);
        }

        [Test]
        public void ValeriusEncounterDialogue_ReturnsNativeEnglishLinesWhenEnglishActive()
        {
            GameSettingsManager.SetLanguage(GameLanguage.EN);
            var lines = ValeriusEncounterDialogue.BuildLines("Kael");
            Assert.IsNotEmpty(lines);
            Assert.IsTrue(lines[0].Text.Contains("seven scouts"), "Opening Valerius line must be in English.");
            Assert.AreEqual(EncounterSpeakerRole.Narrator, ValeriusEncounterDialogue.RoleOf(lines[lines.Count - 1]),
                "Chronicles of ANU narrator role must still match in English.");
        }

        [Test]
        public void RuntimeEnglishTextTranslator_TranslatesAndRestoresBothUiToolkitAndUguiLosslessly()
        {
            // 1. UI Toolkit tree + TextField protection + StartupLanguageSelectionRoot skip
            var root = new VisualElement();
            var btn = new UnityEngine.UIElements.Button { text = "CONTINUAR JORNADA  ▸", tooltip = "Abrir ficha do herói  [C]" };
            var lbl = new Label("NAVE-MÃE · NÍVEL 1 — PONTE DE COMANDO (MAPA ESTELAR)");
            var tf = new TextField("SENHA") { value = "MinhaSenhaSecreta" };
            var langGate = new VisualElement { name = "StartupLanguageSelectionRoot" };
            var langLbl = new Label("ENTRAR");
            langGate.Add(langLbl);

            root.Add(btn);
            root.Add(lbl);
            root.Add(tf);
            root.Add(langGate);

            RuntimeEnglishTextTranslator.ApplyToVisualTree(root, GameLanguage.EN);
            Assert.AreEqual("CONTINUE JOURNEY  ▸", btn.text);
            Assert.AreEqual("Open character sheet  [C]", btn.tooltip);
            Assert.AreEqual("MOTHERSHIP · DECK 1 — COMMAND BRIDGE (STAR MAP)", lbl.text);
            Assert.AreEqual("PASSWORD", tf.labelElement.text);
            Assert.AreEqual("MinhaSenhaSecreta", tf.value, "User typed input must NEVER be translated.");
            Assert.AreEqual("ENTRAR", langLbl.text, "StartupLanguageSelectionRoot must stay untouched.");

            // Switch back to Portuguese -> lossless restoration
            RuntimeEnglishTextTranslator.ApplyToVisualTree(root, GameLanguage.BR);
            Assert.AreEqual("CONTINUAR JORNADA  ▸", btn.text);
            Assert.AreEqual("Abrir ficha do herói  [C]", btn.tooltip);
            Assert.AreEqual("NAVE-MÃE · NÍVEL 1 — PONTE DE COMANDO (MAPA ESTELAR)", lbl.text);
            Assert.AreEqual("SENHA", tf.labelElement.text);

            // 2. UGUI Text
            var host = new GameObject("UguiTranslatorTest");
            try
            {
                var txt = host.AddComponent<Text>();
                txt.text = "ENFRENTAR GUARDIÃO (1/2)";

                RuntimeEnglishTextTranslator.ApplyToTextComponent(txt, GameLanguage.EN);
                Assert.AreEqual("FIGHT GUARDIAN (1/2)", txt.text);

                RuntimeEnglishTextTranslator.ApplyToTextComponent(txt, GameLanguage.BR);
                Assert.AreEqual("ENFRENTAR GUARDIÃO (1/2)", txt.text);
            }
            finally
            {
                Object.DestroyImmediate(host);
            }
        }

        [Test]
        public void EnglishTextCatalog_TranslatesAttributeDraftAndCheckpointStrings_AndRuntimeCheckpointRadiiValid()
        {
            Assert.AreEqual("🧪 POTION OF OBLIVION (x2)", EnglishTextCatalog.Translate("🧪 POÇÃO DO ESQUECIMENTO (x2)"));
            Assert.AreEqual("✓ SAVE POINTS (3)", EnglishTextCatalog.Translate("✓ SALVAR PONTOS (3)"));
            Assert.AreEqual("✓ SAVED", EnglishTextCatalog.Translate("✓ SALVO"));
            Assert.AreEqual("↺ REDO", EnglishTextCatalog.Translate("↺ REFAZER"));
            Assert.AreEqual("Potion of Oblivion", EnglishTextCatalog.Translate("Poção do Esquecimento"));
            Assert.AreEqual(
                "✦ Checkpoint activated & auto-saved to Slot 1! ([F] or click for 4 Slots)",
                EnglishTextCatalog.Translate("✦ Checkpoint ativado e salvo no Slot 1! ([F] ou clique p/ 4 Slots)"));

            Assert.GreaterOrEqual(PlanetDiscover.Presentation.KharDunSceneRuntimeController.CheckpointAutoTriggerRadiusMeters, 2.5f);
            Assert.Greater(
                PlanetDiscover.Presentation.KharDunSceneRuntimeController.CheckpointRearmRadiusMeters,
                PlanetDiscover.Presentation.KharDunSceneRuntimeController.CheckpointAutoTriggerRadiusMeters);
        }
        [Test]
        public void EquippableItemNames_HaveEnglishDisplayNames_NoPortugueseLeft()
        {
            ItemCatalog.EnsureAllSkillNecklacesLoaded();
            var leftovers = new System.Collections.Generic.List<string>();
            foreach (var d in ItemCatalog.All)
            {
                if (d == null || d.EquipSlot == EquipmentSlot.None) continue;
                string en = EnglishTextCatalog.Translate(d.Name ?? "");
                if (LooksLikePortugueseItemName(en))
                    leftovers.Add(d.Id + ": \"" + d.Name + "\" => \"" + en + "\"");
            }
            Assert.IsEmpty(leftovers,
                leftovers.Count + " equippable item(s) still show a Portuguese name in EN.\n" +
                string.Join("\n", leftovers.GetRange(0, System.Math.Min(40, leftovers.Count))));
        }

        [Test]
        public void ItemDescriptionsAndSetBonusesAndModalChrome_HaveEnglishCopy_NoPortugueseLeft()
        {
            ItemCatalog.EnsureAllSkillNecklacesLoaded();
            var leftovers = new System.Collections.Generic.List<string>();

            foreach (var d in ItemCatalog.All)
            {
                if (d == null) continue;
                CheckFlavor(leftovers, "desc:" + d.Id, d.Description);
                CheckFlavor(leftovers, "spec:" + d.Id, d.SpecialEffect);
                CheckFlavor(leftovers, "uan:" + d.Id, d.UniqueArmorAbilityName);
            }

            string[] setAndChrome =
            {
                "+6% ATQ e +6% DEF em combate",
                "+12% Resistência Elemental e +10% Ganho de TP",
                "+8% DEF e +40 HP Máximo",
                "-10% dano físico recebido e firmeza contra empurrão",
                "+8% MAG e +5% Crítico",
                "+14% dano elemental e -10% custo de MP",
                "(2 peças): +6% ATQ e +6% DEF em combate",
                "(4 peças): +12% Resistência Elemental e +10% Ganho de TP",
                "(2 peças): +8% DEF e +40 HP Máximo",
                "(4 peças): -10% dano físico recebido e firmeza contra empurrão",
                "(2 peças): +8% MAG e +5% Crítico",
                "(4 peças): +14% dano elemental e -10% custo de MP",
                "◂  Girar",
                "↺  Frente",
                "Girar  ▸",
                "◂ Girar",
                "↺ Frente",
                "Girar ▸",
                "Girar esquerda",
                "Girar direita",
                "Centralizar frente",
                "Peso da mochila",
                "Arraste para girar o personagem 3D",
                "Arma Principal",
                "Escudo / Mão Sec.",
                "Armadura (Corpo)",
                "ARMADURA (CORPO)",
                "EQUIPAR · ARMADURA (CORPO)",
                "Armadura (Ombro)",
                "Armadura (Antebraço)",
                "Armadura (Braço)",
                "Armadura (Perna/Caneleira/Joelho)",
                "Armadura (Pés)",
                "Armadura (Luvas / Manoplas)",
                "Acessório (Cabeça)",
                "Acessório (Colar 1)",
                "Acessório (Anel 1)",
                "Acessório (Anel 2)",
                "Acessório (Arma Oculta)",
                "Mochila de Cura",
            };
            foreach (var raw in setAndChrome)
                CheckFlavor(leftovers, "chrome", raw);

            Assert.IsEmpty(leftovers,
                leftovers.Count + " description/set/chrome string(s) still show Portuguese in EN.\n" +
                string.Join("\n", leftovers.GetRange(0, System.Math.Min(40, leftovers.Count))));
        }

        private static void CheckFlavor(System.Collections.Generic.List<string> leftovers, string tag, string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return;
            string en = EnglishTextCatalog.Translate(raw);
            if (LooksLikePortugueseItemName(en))
                leftovers.Add(tag + ": \"" + raw + "\" => \"" + en + "\"");
        }

        /// <summary>Detecta restos de PT-BR em um nome já traduzido. Permite o antropônimo Tupã e o topônimo Khar-Dûn.</summary>
        private static bool LooksLikePortugueseItemName(string s)
        {
            if (string.IsNullOrEmpty(s)) return false;
            string stripped = s.Replace("Tupã", "").Replace("Khar-Dûn", "");
            for (int i = 0; i < stripped.Length; i++)
            {
                char c = stripped[i];
                if ("áàâãéêíóôõúçÁÀÂÃÉÊÍÓÔÕÚÇ".IndexOf(c) >= 0)
                    return true;
            }
            // Palavras-função, chrome da modal e substantivos típicos de equipamento / efeito que só existem em PT.
            return System.Text.RegularExpressions.Regex.IsMatch(s,
                @"\b(de|da|do|das|dos|para|com|uma|espada|colar|anel|traje|couraça|calças|cocar|elmo|manoplas|peitoral|escudo|botas|armadura|veste|manto|placa|cajado|lâmina|capacete|luvas|mochila|poção|épico|lendário|raro|frente|girar|esquerda|direita|peças|potência|recupera|restaura|concede|habilidade|engastável|sofrido|recebido|corpo|ombro|antebraço|caneleira)\b",
                System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.CultureInvariant);
        }

    }
}
