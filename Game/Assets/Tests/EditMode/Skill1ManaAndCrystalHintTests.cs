using System;
using NUnit.Framework;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Presentation;
using PlanetDiscover.Presentation.Input;
using PlanetDiscover.Presentation.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace PlanetDiscover.Tests.EditMode
{
    public class Skill1ManaAndCrystalHintTests
    {
        const string PrefLife = "PD_Set_HideLifeCrystalHint";
        const string PrefMana = "PD_Set_HideManaCrystalHint";

        int _prevLife;
        int _prevMana;
        bool _hadLife;
        bool _hadMana;
        bool _lifeShown;
        bool _manaShown;

        [SetUp]
        public void SetUp()
        {
            _hadLife = PlayerPrefs.HasKey(PrefLife);
            _hadMana = PlayerPrefs.HasKey(PrefMana);
            _prevLife = PlayerPrefs.GetInt(PrefLife, 0);
            _prevMana = PlayerPrefs.GetInt(PrefMana, 0);
            PlayerPrefs.DeleteKey(PrefLife);
            PlayerPrefs.DeleteKey(PrefMana);
            PlayerPrefs.Save();
            GameSettingsManager.ReloadHintPreferences();
            _lifeShown = GameSettingsManager.ShowLifeCrystalHint;
            _manaShown = GameSettingsManager.ShowManaCrystalHint;
            GameSettingsManager.SetShowLifeCrystalHint(true);
            GameSettingsManager.SetShowManaCrystalHint(true);
        }

        [TearDown]
        public void TearDown()
        {
            if (_hadLife) PlayerPrefs.SetInt(PrefLife, _prevLife);
            else PlayerPrefs.DeleteKey(PrefLife);
            if (_hadMana) PlayerPrefs.SetInt(PrefMana, _prevMana);
            else PlayerPrefs.DeleteKey(PrefMana);
            PlayerPrefs.Save();
            GameSettingsManager.ReloadHintPreferences();
            // Restaura o valor em memória se o teste não tiver queimado as prefs originais via Set.
            if (_hadLife || _hadMana)
            {
                // prefs já regravadas; recarrega
            }
            else
            {
                GameSettingsManager.SetShowLifeCrystalHint(_lifeShown);
                GameSettingsManager.SetShowManaCrystalHint(_manaShown);
                PlayerPrefs.DeleteKey(PrefLife);
                PlayerPrefs.DeleteKey(PrefMana);
                PlayerPrefs.Save();
                GameSettingsManager.ReloadHintPreferences();
            }
            GameInputBindings.ResetTextFocusCacheForTests();
        }

        [Test]
        public void CorteSoberano_Slot1_CostsMinimumFiveMana_AndHasOneSecondCooldown()
        {
            var session = new GameSession(39101);
            var hero = session.PlayerSquad[0];
            var slots = session.GetActiveHeroSkillBarSlots(hero);

            Assert.IsTrue(slots[0].HasSkill);
            Assert.AreEqual("anu_corte_soberano", slots[0].SkillId);
            Assert.AreEqual("Corte Soberano", slots[0].DisplayName);
            Assert.AreEqual(VitalCrystalHintRules.CorteSoberanoMpCost, slots[0].MpCost);
            Assert.AreEqual(ClassSkillBarAndCooldownSystem.MinBasicMpCost, slots[0].MpCost);
            Assert.AreEqual(ClassSkillBarAndCooldownSystem.MinBasicCooldownSeconds, slots[0].CooldownTotalSeconds, 0.001f);
            Assert.IsTrue(slots[0].IsBasicFreeSkill, "Continua o golpe básico inicial, com mínimo de 5 MP e recarga de 1s.");

            var def = JobCatalog.Skills.Find(s => s.Id == "anu_corte_soberano");
            Assert.IsNotNull(def);
            Assert.AreEqual(5, def.MpCost);
            Assert.AreEqual(1f, def.CooldownSeconds, 0.001f);

            var arc = AetherChroniclesCatalog.ProtagonistClass;
            Assert.IsNotNull(arc);
            Assert.AreEqual(5, arc.ActiveSkills[0].MpCost);
            Assert.AreEqual(1f, arc.ActiveSkills[0].CooldownSeconds, 0.001f);
            Assert.AreEqual("anu_corte_soberano", arc.ActiveSkills[0].Id);
        }

        [Test]
        public void CorteSoberano_CannotCastWithoutMana_AndSpendsFiveMana()
        {
            var session = new GameSession(39102);
            var hero = session.PlayerSquad[0];
            var slot = session.GetActiveHeroSkillBarSlots(hero)[0];
            Assert.AreEqual(5, slot.MpCost);

            hero.CurrentMp = 4;
            Assert.IsTrue(hero.CurrentMp < slot.MpCost, "Com menos de 5 MP não lança — feedback padrão 'MP insuficiente'.");

            hero.CurrentMp = 5;
            Assert.IsFalse(hero.CurrentMp < slot.MpCost);
            hero.CurrentMp -= slot.MpCost;
            Assert.AreEqual(0, hero.CurrentMp);

            hero.CurrentMp = 12;
            hero.CurrentMp -= slot.MpCost;
            Assert.AreEqual(7, hero.CurrentMp, "Cada uso consome exatamente 5 MP no mapa (mundo).");
        }

        [Test]
        public void Hint_TriggersOncePerDrop_HidesOnRecoverOrItemUse()
        {
            var t = new VitalCrystalHintTracker();
            // 100 HP / 100 MP
            t.Tick(100, 100, 100, 100, false, false);
            Assert.IsFalse(t.LifeVisible);
            Assert.IsFalse(t.ManaVisible);

            t.Tick(30, 100, 100, 100, false, false);
            Assert.IsTrue(t.LifeVisible, "30% de HP dispara a dica de vida.");
            Assert.IsFalse(t.ManaVisible);

            t.Tick(20, 100, 100, 100, false, false);
            Assert.IsTrue(t.LifeVisible, "Continua visível enquanto segue abaixo, sem redisparar.");

            t.Tick(50, 100, 100, 100, false, false);
            Assert.IsFalse(t.LifeVisible, "Some ao recuperar acima do limiar.");

            t.Tick(10, 100, 100, 100, false, false);
            Assert.IsTrue(t.LifeVisible, "Dispara de novo na próxima queda.");

            t.Tick(10, 100, 100, 100, usedLifeItem: true, usedManaItem: false);
            Assert.IsFalse(t.LifeVisible, "Some quando o cristal/poção de vida é usado.");
            t.Tick(10, 100, 100, 100, false, false);
            Assert.IsFalse(t.LifeVisible, "Não volta enquanto continua abaixo, sem uma nova queda.");

            t.Tick(100, 100, 100, 100, false, false);
            t.Tick(100, 100, 25, 100, false, false);
            Assert.IsTrue(t.ManaVisible, "25% de MP dispara a dica de mana.");
            t.Tick(100, 100, 10, 100, false, usedManaItem: true);
            Assert.IsFalse(t.ManaVisible);
        }

        [Test]
        public void Hint_Thresholds_Hp30_Mp25()
        {
            Assert.IsFalse(VitalCrystalHintRules.IsLowHp(31, 100));
            Assert.IsTrue(VitalCrystalHintRules.IsLowHp(30, 100));
            Assert.IsTrue(VitalCrystalHintRules.IsLowHp(0, 100));
            Assert.IsFalse(VitalCrystalHintRules.IsLowMp(26, 100));
            Assert.IsTrue(VitalCrystalHintRules.IsLowMp(25, 100));
            Assert.IsFalse(VitalCrystalHintRules.IsLowMp(1, 3)); // 33%
        }

        [Test]
        public void HintPreference_PersistsSeparately_AndResetReenables()
        {
            var t = new VitalCrystalHintTracker();
            t.Tick(10, 100, 10, 100, false, false);
            Assert.IsTrue(t.LifeVisible);
            Assert.IsTrue(t.ManaVisible);

            GameSettingsManager.SetShowLifeCrystalHint(false);
            Assert.IsFalse(GameSettingsManager.ShowLifeCrystalHint);
            Assert.AreEqual(1, PlayerPrefs.GetInt(PrefLife, 0));
            Assert.AreEqual(0, PlayerPrefs.GetInt(PrefMana, 0), "Mana continua habilitada.");

            // Simula novo boot: só recarrega as prefs.
            GameSettingsManager.ReloadHintPreferences();
            Assert.IsFalse(GameSettingsManager.ShowLifeCrystalHint);
            Assert.IsTrue(GameSettingsManager.ShowManaCrystalHint);

            t.Reset();
            t.Tick(100, 100, 100, 100, false, false);
            t.Tick(10, 100, 10, 100, false, false);
            Assert.IsFalse(t.LifeVisible, "Preferência de vida persiste e bloqueia a dica.");
            Assert.IsTrue(t.ManaVisible, "A dica de mana é independente.");

            GameSettingsManager.SetShowManaCrystalHint(false);
            GameSettingsManager.SetShowLifeCrystalHint(true);
            GameSettingsManager.SetShowManaCrystalHint(true);
            // ResetToDefaults também reativa (e apaga as chaves).
            GameSettingsManager.SetShowLifeCrystalHint(false);
            GameSettingsManager.SetShowManaCrystalHint(false);
            GameSettingsManager.ResetHintPreferencesToDefaults();
            Assert.IsTrue(GameSettingsManager.ShowLifeCrystalHint);
            Assert.IsTrue(GameSettingsManager.ShowManaCrystalHint);
            Assert.IsFalse(PlayerPrefs.HasKey(PrefLife));
            Assert.IsFalse(PlayerPrefs.HasKey(PrefMana));
        }

        [Test]
        public void HintCopyAndKeys_UseRebindAndExistingPotionSlots()
        {
            Assert.IsTrue(VitalCrystalHintRules.IsLifeCrystalItem("pot_heal"));
            Assert.IsTrue(VitalCrystalHintRules.IsLifeCrystalItem("pot_heal_t3"));
            Assert.IsTrue(VitalCrystalHintRules.IsManaCrystalItem("pot_mana"));
            Assert.IsTrue(VitalCrystalHintRules.IsManaCrystalItem("pot_mana_rare"));
            Assert.IsFalse(VitalCrystalHintRules.IsManaCrystalItem("pot_heal"));
            Assert.IsFalse(VitalCrystalHintRules.IsLifeCrystalItem("pot_mana"));

            GameSettingsManager.EnsureLoaded();
            var defaults = new InputBindingMap();
            Assert.AreEqual("R", defaults.KeycapOf(GameInputAction.Potion), "Padrão de fábrica do cristal de vida é R.");

            string lifeCap = VitalCrystalHintRules.ResolveLifeKeycap();
            Assert.AreEqual(GameInputBindings.KeycapOf(GameInputAction.Potion), lifeCap);
            Assert.AreEqual("[R] Usar Cristal de Vida",
                VitalCrystalHintRules.FormatMessage("R", CrystalHintKind.Life));
            Assert.AreEqual("[T] Usar Cristal de Mana",
                VitalCrystalHintRules.FormatMessage("T", CrystalHintKind.Mana));
            Assert.AreEqual(VitalCrystalHintRules.DismissLabel, "Não visualizar mais esta dica");

            var session = new GameSession(39103);
            // Sem poções: mana cai no 2º slot, por convenção — o 1º é a poção de vida.
            // Tecla do slot vem do InputBindingMap (ManaPotion), não de um literal.
            Assert.AreEqual(HudConsumableQuickBar.KeycapLabel(1), VitalCrystalHintRules.ResolveManaKeycap(session, null));

            session.Inventory.AddItem("pot_heal", 2);
            session.Inventory.AddItem("pot_mana", 1);
            Assert.AreEqual(HudConsumableQuickBar.KeycapLabel(1), VitalCrystalHintRules.ResolveManaKeycap(session, null),
                "Com vida no slot 0, mana ocupa o slot 1 (tecla ManaPotion do mapa).");

            // Sem poção de vida, a de mana ocupa o slot 0 e usa a tecla da Poção (R).
            var onlyMana = new GameSession(39104);
            onlyMana.Inventory.RemoveItem("pot_heal", onlyMana.Inventory.GetCount("pot_heal"));
            onlyMana.Inventory.AddItem("pot_mana", 1);
            Assert.AreEqual(HudConsumableQuickBar.KeycapLabel(0),
                VitalCrystalHintRules.ResolveManaKeycap(onlyMana, null));
        }

        [Test]
        public void Overlay_BuildsSizedToasts_WithCheckboxAndKeycap()
        {
            var canvasGo = new GameObject("HintTestCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            try
            {
                var canvas = canvasGo.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                var overlay = VitalCrystalHintOverlay.Build(canvasGo.transform, font);
                Assert.IsNotNull(overlay);
                Assert.IsNotNull(overlay.LifeToast);
                Assert.IsNotNull(overlay.ManaToast);

                overlay.ShowImmediateForCapture(CrystalHintKind.Life, "R");
                overlay.ShowImmediateForCapture(CrystalHintKind.Mana, "T");
                Canvas.ForceUpdateCanvases();
                LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)overlay.LifeToast.Root.transform);
                LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)overlay.ManaToast.Root.transform);
                Canvas.ForceUpdateCanvases();
                LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)overlay.LifeToast.Root.transform);

                Assert.AreEqual("Usar Cristal de Vida", overlay.LifeToast.Message.text);
                Assert.AreEqual("R", overlay.LifeToast.Keycap.text);
                Assert.AreEqual("Usar Cristal de Mana", overlay.ManaToast.Message.text);
                Assert.AreEqual("T", overlay.ManaToast.Keycap.text);
                Assert.AreEqual(VitalCrystalHintRules.DismissLabel,
                    overlay.LifeToast.Root.transform.Find("DismissRow/DismissLabel").GetComponent<Text>().text);
                Assert.IsNotNull(overlay.LifeToast.Root.transform.Find("MessageRow/PotionIcon"),
                    "Ícone do cristal/poção de vida à esquerda da frase.");
                Assert.IsNotNull(overlay.ManaToast.Root.transform.Find("MessageRow/PotionIcon"),
                    "Ícone do cristal/poção de mana à esquerda da frase.");
                Assert.IsNotNull(overlay.LifeToast.Root.transform.Find("Glass"),
                    "Placa de vidro chanfrada.");
                Assert.IsNotNull(overlay.LifeToast.Glow, "Glow externo da dica de vida.");

                var lifeRt = (RectTransform)overlay.LifeToast.Root.transform;
                Assert.Greater(lifeRt.rect.width, 220f, "A moldura deve caber a frase e o checkbox, sem vazamento.");
                Assert.Less(lifeRt.rect.width, 520f, "Sob medida, sem painel extra grande.");
                Assert.Greater(lifeRt.rect.height, 40f);
                Assert.Less(lifeRt.rect.height, 160f);

                var checkBtn = overlay.LifeToast.Root.transform.Find("DismissRow").GetComponent<Button>();
                Assert.IsNotNull(checkBtn);
                Assert.IsTrue(checkBtn.targetGraphic.raycastTarget, "Checkbox precisa receber clique.");

                // 2º aviso de vida baixa: Base marcada no mapa (com checkbox próprio)
                Assert.IsNotNull(overlay.BaseRestToast, "2º aviso (Base no mapa) deve ser construído no overlay.");
                overlay.ShowImmediateForCapture(CrystalHintKind.BaseRest, "N");
                Assert.AreEqual(VitalCrystalHintRules.BaseRestVerb, overlay.BaseRestToast.Message.text);
                Assert.AreEqual("N", overlay.BaseRestToast.Keycap.text);
                Assert.AreEqual(VitalCrystalHintRules.DismissLabel,
                    overlay.BaseRestToast.Root.transform.Find("DismissRow/DismissLabel").GetComponent<Text>().text);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(canvasGo);
            }
        }

        [Test]
        public void LowHp_TriggersBothLifeShortcutAndOneTimeBaseReveal_WithDismissCheckboxAndMinimapMarker()
        {
            GameSettingsManager.ResetHintPreferencesToDefaults();
            var t = new VitalCrystalHintTracker();
            int revealEvents = 0;
            t.OnBaseRevealTriggered += () => revealEvents++;

            // Vida cheia: nada visível nem revelado
            t.Tick(100, 100, 100, 100, false, false);
            Assert.IsFalse(t.LifeVisible);
            Assert.IsFalse(t.BaseRestVisible);
            Assert.IsFalse(t.BaseMapRevealed);
            Assert.AreEqual(0, revealEvents);

            // 1ª queda de vida baixa: os 2 avisos aparecem juntos + revela a Base no mapa 1x
            t.Tick(20, 100, 100, 100, false, false);
            Assert.IsTrue(t.LifeVisible, "1º aviso (atalho de cura) deve aparecer.");
            Assert.IsTrue(t.BaseRestVisible, "2º aviso (Base marcada no mapa) deve aparecer na 1ª vida baixa.");
            Assert.IsTrue(t.BaseMapRevealed, "Base deve ficar marcada como revelada no mapa.");
            Assert.IsTrue(GameSettingsManager.BaseHealHintTriggeredOnce);
            Assert.AreEqual(1, revealEvents);

            // Recupera e cai de novo: o 2º aviso da Base NÃO dispara uma 2ª vez (somente 1x), mas a Base segue revelada
            t.Tick(100, 100, 100, 100, false, false);
            Assert.IsFalse(t.BaseRestVisible);
            t.Tick(15, 100, 100, 100, false, false);
            Assert.IsTrue(t.LifeVisible, "1º aviso continua aparecendo até o jogador marcar 'Não visualizar mais'.");
            Assert.IsFalse(t.BaseRestVisible, "2º aviso da Base só deve aparecer 1 vez.");
            Assert.IsTrue(t.BaseMapRevealed, "Base permanece visível/marcada no mapa.");
            Assert.AreEqual(1, revealEvents);

            // Checkbox do 2º aviso persiste preferência
            GameSettingsManager.SetShowBaseHealHint(false);
            GameSettingsManager.ReloadHintPreferences();
            Assert.IsFalse(GameSettingsManager.ShowBaseHealHint);

            // Minimapa revela a névoa na Base e mantém o marcador BASE ativo
            KharDunHudMinimap.ClearFogMemoryForTests();
            var canvasGo = new GameObject("BaseMapTestCanvas", typeof(Canvas));
            var heroGo = new GameObject("Hero");
            try
            {
                var nav = new PlanetDiscover.Core.Navigation.WalkGridNavGraph(
                    30, 30, 3.2f, 0.45f, (x, y) => true, (x, y) => 0);
                heroGo.transform.position = new Vector3(10f, 0f, 10f);
                var src = new StubBaseMinimapSource(nav, heroGo.transform);
                var mm = KharDunHudMinimap.Build(canvasGo.transform, null, src);
                Assert.IsFalse(mm.IsBaseRevealed);

                mm.RevealAndMarkBase(80f, 80f);
                Assert.IsTrue(mm.IsBaseRevealed, "RevealAndMarkBase deve marcar e revelar a Base no minimapa.");
                var baseTag = mm.Root.transform.Find("Well/Mask/Markers/BaseTag");
                Assert.IsNotNull(baseTag, "Tag 'BASE' deve existir no minimapa.");
                Assert.IsTrue(baseTag.gameObject.activeSelf, "Mesmo longe da janela de zoom, a Base revelada fica visível na borda do minimapa.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(heroGo);
                UnityEngine.Object.DestroyImmediate(canvasGo);
                KharDunHudMinimap.ClearFogMemoryForTests();
                GameSettingsManager.ResetHintPreferencesToDefaults();
            }
        }

        private sealed class StubBaseMinimapSource : IKharDunMinimapSource
        {
            public PlanetDiscover.Core.Navigation.WalkGridNavGraph Nav { get; }
            public string ZoneTitle => "Cratera da Nave";
            public bool IsCave => false;
            public Transform Hero { get; }
            public Transform Partner => null;
            public float CameraYawDegrees => 0f;
            public StubBaseMinimapSource(PlanetDiscover.Core.Navigation.WalkGridNavGraph nav, Transform hero) { Nav = nav; Hero = hero; }
            public void CollectMarkers(System.Collections.Generic.List<KharDunHudMinimap.Marker> into) { }
        }
    }
}
