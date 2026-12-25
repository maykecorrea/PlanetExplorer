using System.Collections.Generic;
using System.Text.RegularExpressions;
using NUnit.Framework;
using PlanetDiscover.Backend;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Presentation;
using PlanetDiscover.Presentation.Input;
using PlanetDiscover.Presentation.Party;
using PlanetDiscover.Presentation.UI;
using UnityEngine;
using UnityEngine.InputSystem;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>Barra de habilidades livre: skill não é fixa no slot (t514u).</summary>
    public sealed class SkillHotbarBindingsTests
    {
        private const string Corte = "anu_corte_soberano";
        private const string Lamina = "anu_lamina_astral";
        private const string Passo = "anu_passo_dimensional";
        private const string Olho = "anu_terceiro_olho";
        private const string Casulo = "anu_quebra_casulo";

        private static string[] BoundIds(GameSession s)
        {
            var slots = s.GetActiveHeroSkillBarSlots(s.PlayerSquad[0]);
            var ids = new string[slots.Count];
            for (int i = 0; i < slots.Count; i++) ids[i] = slots[i].HasSkill ? slots[i].SkillId : "";
            return ids;
        }

        private static void Learn(CombatUnitState u, params string[] ids)
        {
            foreach (var id in ids) u.SetSkillRank(id, 1);
        }

        [TearDown]
        public void TearDown()
        {
            SkillHotbarInput.ResetForTests();
            PartyUiInputGate.ResetForTests();
        }

        // ===== bindings: auto / assign / swap =====
        [Test]
        public void NewHero_StartsWithLearnedSkillsOnly_AndEmptySlotsHaveNoPlaceholderText()
        {
            var s = new GameSession(51401);
            var ids = BoundIds(s);
            Assert.AreEqual(Corte, ids[0]);
            Assert.AreEqual(Lamina, ids[1]);
            for (int i = 2; i < 8; i++) Assert.AreEqual("", ids[i], $"slot {i + 1} deve começar livre");

            var slots = s.GetActiveHeroSkillBarSlots(s.PlayerSquad[0]);
            for (int i = 2; i < 8; i++)
            {
                Assert.IsFalse(slots[i].HasSkill);
                Assert.AreEqual("", slots[i].ShortLabel, "slot livre não mostra rótulo/JP/Lv.");
                Assert.IsFalse(slots[i].RequiresSkillTreeUnlock);
            }
        }

        [Test]
        public void LearningSkill_GoesToNextFreeSlot_Automatically()
        {
            var s = new GameSession(51402);
            var hero = s.PlayerSquad[0];
            Assert.AreEqual(Corte, BoundIds(s)[0]);

            Learn(hero, Passo);
            Assert.AreEqual(Passo, BoundIds(s)[2]);
            Learn(hero, Olho);
            Assert.AreEqual(Olho, BoundIds(s)[3]);
            Assert.AreEqual(Corte, BoundIds(s)[0], "as que já estavam não mudam de lugar");
        }

        [Test]
        public void Assign_ToOccupiedSlot_SwapsWhenAlreadyBound_AndMovesIntoEmptySlot()
        {
            var s = new GameSession(51403);
            var hero = s.PlayerSquad[0];
            Learn(hero, Passo);
            BoundIds(s); // sync: [corte, lamina, passo, -, -, -, -, -]

            Assert.IsTrue(s.AssignHotbarSlot(1, Corte, hero).Ok);
            var ids = BoundIds(s);
            Assert.AreEqual(Corte, ids[1]);
            Assert.AreEqual(Lamina, ids[0], "trocou de lugar com a que estava no slot 2");

            Assert.IsTrue(s.AssignHotbarSlot(6, Passo, hero).Ok);
            ids = BoundIds(s);
            Assert.AreEqual(Passo, ids[6]);
            Assert.AreEqual("", ids[2], "mover para slot livre esvazia o slot de origem");
            Assert.AreEqual(1, System.Array.FindAll(ids, x => x == Passo).Length, "nunca duplica");
        }

        [Test]
        public void Assign_LockedSkill_IsRejected_AndClearedSlotDoesNotComeBackBySelf()
        {
            var s = new GameSession(51404);
            var hero = s.PlayerSquad[0];
            Assert.IsFalse(s.AssignHotbarSlot(4, Casulo, hero).Ok, "skill não aprendida não entra na barra");
            Assert.AreEqual("", BoundIds(s)[4]);

            Learn(hero, Passo);
            BoundIds(s);
            Assert.IsTrue(s.ClearHotbarSlot(2, hero).Ok);
            Assert.AreEqual("", BoundIds(s)[2], "tirada de propósito: não volta sozinha");
            Assert.AreEqual(Passo, s.GetUnlockedHotbarSkills(hero).Find(d => d.SkillId == Passo).SkillId);
            Assert.AreEqual(-1, s.GetUnlockedHotbarSkills(hero).Find(d => d.SkillId == Passo).SlotIndex, "continua aprendida, fora da barra");
        }

        [Test]
        public void ResolveUnlockedSkills_ListsAllLearned_WithCostCooldownAndCurrentSlot()
        {
            var s = new GameSession(51405);
            var hero = s.PlayerSquad[0];
            Learn(hero, Passo, Olho, Casulo);
            hero.SetSkillRank("passive_jp_boost", 1); // passiva: NUNCA aparece na barra/seletor
            var list = s.GetUnlockedHotbarSkills(hero);
            Assert.IsTrue(list.Exists(d => d.SkillId == "skill_first_aid"), "Magia de cura (Bio-Cura) deve aparecer para selecionar na barra.");
            Assert.IsFalse(list.Exists(d => d.SkillId == "passive_jp_boost"), "Passivas nunca devem aparecer no seletor da barra.");
            Assert.AreEqual(6, list.Count);
            var passo = list.Find(d => d.SkillId == Passo);
            Assert.AreEqual(10, passo.MpCost);
            Assert.AreEqual(10f, passo.CooldownTotalSeconds, 0.01f);
            Assert.AreEqual(3, passo.RequiredLevel);
            Assert.AreEqual(2, passo.SlotIndex);

            // Magia de cura pode ser colocada normalmente no Slot 5
            Assert.IsTrue(s.AssignHotbarSlot(4, "skill_first_aid", hero).Ok);
            Assert.AreEqual("skill_first_aid", BoundIds(s)[4]);
        }

        [Test]
        public void ClassChange_DropsForeignBindings_AndBasicStrikeFillsFirstFreeSlot()
        {
            var s = new GameSession(51406);
            var hero = s.PlayerSquad[0];
            hero.Level = 50;
            BoundIds(s);
            hero.ArcanaClassId = "vanguarda";
            var ids = BoundIds(s);
            Assert.AreEqual("skill_basic_strike", ids[0]);
            foreach (var id in ids) Assert.IsFalse(id.StartsWith("anu_"), "nada do Herdeiro de ANU vaza para outra classe");
        }

        // ===== migração e persistência =====
        [Test]
        public void OldSave_FixedOrderBecomesInitialBindings_OnlyUnlockedSkills()
        {
            var u = new CombatUnitState { UnitId = "old", Level = 40, ArcanaClassId = ClassSkillBarAndCooldownSystem.ProtagonistClassId };
            Learn(u, Lamina, Casulo); // ordem antiga: corte(0) lamina(1) ... casulo(4)
            Assert.AreEqual(0, u.HotbarVersion);

            var slots = ClassSkillBarAndCooldownSystem.ResolveSkillBarSlots(u);
            Assert.AreEqual(1, u.HotbarVersion);
            Assert.AreEqual(Corte, slots[0].SkillId);
            Assert.AreEqual(Lamina, slots[1].SkillId);
            Assert.IsFalse(slots[2].HasSkill);
            Assert.IsFalse(slots[3].HasSkill);
            Assert.AreEqual(Casulo, slots[4].SkillId, "mantém a posição antiga (hábito de tecla)");

            // aprender depois ocupa o menor slot livre
            Learn(u, Passo);
            Assert.AreEqual(Passo, ClassSkillBarAndCooldownSystem.ResolveSkillBarSlots(u)[2].SkillId);
        }

        [Test]
        public void Bindings_PersistInSave_AndSaveWithoutHotbarFieldsMigrates()
        {
            var s = new GameSession(51407);
            var hero = s.PlayerSquad[0];
            Learn(hero, Passo, Casulo);
            BoundIds(s);
            Assert.IsTrue(s.AssignHotbarSlot(7, Passo, hero).Ok);
            Assert.IsTrue(s.AssignHotbarSlot(0, Lamina, hero).Ok); // troca com o corte

            var repo = new LocalJsonSaveRepository();
            string json = repo.SerializeToJson(s);
            var restored = new GameSession(1);
            repo.DeserializeFromJson(restored, json);
            var ids = BoundIds(restored);
            Assert.AreEqual(Lamina, ids[0]);
            Assert.AreEqual(Corte, ids[1]);
            Assert.AreEqual(Passo, ids[7]);
            Assert.AreEqual(Casulo, ids[3], "casulo entrou no 1º livre depois que o passo foi p/ o slot 8");

            // save de antes da barra livre: sem os campos novos -> vira a ordem fixa antiga só com o aprendido
            string legacy = Regex.Replace(json, "\"HotbarSkillIds\":\\[[^\\]]*\\],?", "");
            legacy = Regex.Replace(legacy, "\"HotbarKnownSkillIds\":\\[[^\\]]*\\],?", "");
            legacy = Regex.Replace(legacy, "\"HotbarVersion\":\\d+,?", "");
            StringAssert.DoesNotContain("HotbarSkillIds", legacy);
            var old = new GameSession(2);
            repo.DeserializeFromJson(old, legacy);
            var legacyIds = BoundIds(old);
            Assert.AreEqual(Corte, legacyIds[0]);
            Assert.AreEqual(Lamina, legacyIds[1]);
            Assert.AreEqual(Passo, legacyIds[2]);
            Assert.AreEqual(Casulo, legacyIds[4]);
        }

        // ===== hotbar -> mesma rota da tecla =====
        [Test]
        public void ArenaCast_UsesBoundSkill_NotTheTreeOrder()
        {
            var s = new GameSession(51408);
            var hero = s.PlayerSquad[0];
            Assert.IsTrue(s.AssignHotbarSlot(0, Lamina, hero).Ok); // lamina no slot 1, corte no 2
            s.StartFreeRoamArenaEncounter(isBossEncounter: false);
            s.TryExecuteClassBarSlotInArena(1, out var executed);
            Assert.IsNotNull(executed);
            Assert.AreEqual(Corte, executed.SkillId, "slot 2 agora é o Corte Soberano");
        }

        [Test]
        public void ClickCast_RoutesThroughRegisteredHotkeyPath()
        {
            int got = -1;
            System.Func<int, bool> caster = i => { got = i; return true; };
            Assert.IsFalse(SkillHotbarInput.TryCast(3), "sem combate ouvindo, nada acontece");
            SkillHotbarInput.Register(caster);
            Assert.IsTrue(SkillHotbarInput.TryCast(3));
            Assert.AreEqual(3, got);
            SkillHotbarInput.Unregister(caster);
            Assert.IsFalse(SkillHotbarInput.TryCast(3));

            // o combate usa o mesmo TryUseSlot da tecla (nível/MP/recarga/alvo/silêncio)
            var m = typeof(KharDunWorldCombatController).GetMethod("TryUseSlot",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            Assert.IsNotNull(m);
            var go = new GameObject("combat_hotbar_test");
            try
            {
                var ctrl = go.AddComponent<KharDunWorldCombatController>();
                Assert.IsFalse(ctrl.TryCastHotbarSlot(0), "sem cena/herói: não lança nem quebra");
                Assert.IsFalse(ctrl.TryCastHotbarSlot(99));
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void WorldClick_IsSuppressedOverHotbar_AndWhilePickerOpen()
        {
            var gate = new UIInputGateState();
            Assert.IsTrue(gate.IsWorldPointerBlocked(10, 1f, pressedThisFrame: true, held: true, overUi: true), "clique no slot não anda/ataca");
            gate.Reset();
            Assert.IsFalse(gate.IsWorldPointerBlocked(20, 2f, pressedThisFrame: true, held: true, overUi: false));

            PartyUiInputGate.Set(SkillHotbarPickerModal.GateOwner, true);
            Assert.IsTrue(PartyUiInputGate.IsBlocking, "modal de escolha segura o input do mundo");
            PartyUiInputGate.Set(SkillHotbarPickerModal.GateOwner, false);
            Assert.IsFalse(PartyUiInputGate.IsBlocking);
        }

        [Test]
        public void HotbarSlotHitTest_FindsSlotUnderPointer()
        {
            var parent = new GameObject("hb_parent", typeof(RectTransform));
            try
            {
                var roots = new List<RectTransform>();
                for (int i = 0; i < 3; i++)
                {
                    var g = new GameObject("slot" + i, typeof(RectTransform));
                    g.transform.SetParent(parent.transform, false);
                    var rt = (RectTransform)g.transform;
                    rt.sizeDelta = new Vector2(50f, 50f);
                    rt.position = new Vector3(100f + i * 60f, 100f, 0f);
                    roots.Add(rt);
                }
                Assert.AreEqual(1, CompactSceneVitalsAndClassBarHud.FindSlotAt(roots, new Vector2(165f, 105f), null));
                Assert.AreEqual(-1, CompactSceneVitalsAndClassBarHud.FindSlotAt(roots, new Vector2(500f, 500f), null));
            }
            finally { Object.DestroyImmediate(parent); }
        }

        // ===== rótulos e árvore =====
        [Test]
        public void ShortLabels_AreProperNames_NotTruncated_PtAndEn()
        {
            var s = new GameSession(51409);
            var hero = s.PlayerSquad[0];
            foreach (var e in ClassSkillBarAndCooldownSystem.ResolveSkillPool(hero, null, out _, out _)) hero.SetSkillRank(e.Id, 1);
            var slots = s.GetActiveHeroSkillBarSlots(hero);
            var pt = new[] { "CORTE", "LÂMINA", "PASSO", "3º OLHO", "CASULO", "CRISTAL", "JULGAMENTO", "BORBOLETA" };
            var en = new[] { "SLASH", "BLADE", "STEP", "3RD EYE", "COCOON", "CRYSTAL", "JUDGMENT", "BUTTERFLY" };
            for (int i = 0; i < 8; i++)
            {
                Assert.AreEqual(pt[i], slots[i].ShortLabel);
                Assert.AreEqual(en[i], slots[i].ShortLabelEn);
                StringAssert.DoesNotContain("…", slots[i].ShortLabel);
            }
            Assert.AreNotEqual("SOBERAN", slots[0].ShortLabel);
            Assert.AreEqual("GOLPE", ClassSkillBarAndCooldownSystem.MakeShortLabel("Golpe Sombrio de Fogo"));
            Assert.AreEqual("SOMBRIO", ClassSkillBarAndCooldownSystem.MakeShortLabel("A Sombrio"));
        }

        [Test]
        public void TreeRightClick_LearnedOpensHotkeyPicker_UnlearnedKeepsLearnConfirm()
        {
            Assert.AreEqual(SkillTreeRightClickAction.OpenLearnConfirm, SplitCharacterModalPanel.DecideRightClick(0, true));
            Assert.AreEqual(SkillTreeRightClickAction.OpenLearnConfirm, SplitCharacterModalPanel.DecideRightClick(0, false));
            Assert.AreEqual(SkillTreeRightClickAction.OpenHotkeyPicker, SplitCharacterModalPanel.DecideRightClick(1, true));
            Assert.AreEqual(SkillTreeRightClickAction.OpenHotkeyPicker, SplitCharacterModalPanel.DecideRightClick(5, true));
            Assert.AreEqual(SkillTreeRightClickAction.NotOnHotbar, SplitCharacterModalPanel.DecideRightClick(2, false));
        }

        [Test]
        public void HotbarLocalizationKeys_ExistInPtAndEn()
        {
            foreach (var key in new[] { "hotbar.assign.title", "hotbar.assign.subtitle", "hotbar.assign.cancel", "hotbar.assign.done",
                         "hotbar.picker.title", "hotbar.picker.stats", "hotbar.slot.empty_title", "hotbar.slot.rclick",
                         "hotbar.tactical_only" })
            {
                string pt = LocalizationCatalog.Get(key, GameLanguage.BR);
                string en = LocalizationCatalog.Get(key, GameLanguage.EN);
                Assert.IsNotEmpty(pt, key);
                Assert.IsNotEmpty(en, key);
                Assert.AreNotEqual(pt, en, key);
            }
        }

        [Test]
        public void Keys1To8_AllMapToHotbarSlots_AndGenesisRootsUsesFreeX()
        {
            Assert.AreEqual(8, SkillHotbarInput.SlotActions.Length);
            for (int i = 0; i < 8; i++)
                Assert.AreEqual(SkillHotbarInput.SlotActions[i], SkillHotbarInput.ActionForSlot(i));

            var map = new InputBindingMap();
            Assert.AreEqual(Key.Digit1, map.GetKey(GameInputAction.Skill1));
            Assert.AreEqual(Key.Digit5, map.GetKey(GameInputAction.Skill5), "5 é o slot 5 da barra, não a relíquia");
            Assert.AreEqual(Key.Digit8, map.GetKey(GameInputAction.Skill8));
            Assert.AreEqual(Key.X, map.GetKey(GameInputAction.GenesisRoots));
            Assert.AreEqual(Key.X, map.GetKey(GameInputAction.Crouch));
            Assert.IsFalse(InputBindingMap.ContextsOverlap(GameInputAction.GenesisRoots, GameInputAction.Crouch),
                "X da relíquia é só WorldCombat; Agachar é só PlanetSurface");
            Assert.AreEqual(0, InputBindingMap.CountDefaultContextConflicts());

            var world = GameInputContext.WorldCombat | GameInputContext.TacticalArena | GameInputContext.StarMap;
            for (int i = 0; i < 8; i++)
            {
                var info = InputBindingMap.InfoOf(SkillHotbarInput.ActionForSlot(i));
                Assert.AreEqual(world, info.Context & world, "slot " + (i + 1) + " deve valer no mundo");
                StringAssert.DoesNotContain("Relíquia", info.Label);
                StringAssert.DoesNotContain("relíquia", info.Description);
            }
            var relic = InputBindingMap.InfoOf(GameInputAction.GenesisRoots);
            Assert.AreEqual(GameInputContext.WorldCombat, relic.Context);
            StringAssert.Contains("Gênese", relic.Label);
            Assert.AreEqual("X", TutorialKeyLabels.GetDefault(TutorialKeyAction.GenesisRoots));
            Assert.AreEqual((int)GameInputAction.GenesisRoots, (int)TutorialKeyAction.GenesisRoots);
        }

        [Test]
        public void TacticalOnlySkill_InExploration_ReturnsLocalizedToastInsteadOfSilentFail()
        {
            var open = new ClassSkillBarSlotData { HasSkill = true, SkillId = Corte, IsTacticalOnly = false };
            Assert.IsFalse(ClassSkillBarAndCooldownSystem.IsTacticalOnly(open));
            Assert.IsNull(ClassSkillBarAndCooldownSystem.WorldUseBlockReason(open, GameLanguage.BR));

            var blocked = new ClassSkillBarSlotData { HasSkill = true, SkillId = "test_tactical_only", IsTacticalOnly = true };
            Assert.IsTrue(ClassSkillBarAndCooldownSystem.IsTacticalOnly(blocked));
            Assert.AreEqual("Só em combate tático", ClassSkillBarAndCooldownSystem.WorldUseBlockReason(blocked, GameLanguage.BR));
            Assert.AreEqual("Tactical combat only", ClassSkillBarAndCooldownSystem.WorldUseBlockReason(blocked, GameLanguage.EN));

            var s = new GameSession(51410);
            var hero = s.PlayerSquad[0];
            foreach (var e in ClassSkillBarAndCooldownSystem.ResolveSkillPool(hero, null, out _, out _))
                Assert.IsFalse(ClassSkillBarAndCooldownSystem.IsTacticalOnlySkill(e.Id), e.Id);
        }

        [Test]
        public void GenesisRootsUnlockToast_UsesDedicatedKeycap_NotSlot5()
        {
            string pt = GenesisRootsSkill.FormatUnlockToast(false, "X");
            string en = GenesisRootsSkill.FormatUnlockToast(true, "X");
            StringAssert.Contains("[X]", pt);
            StringAssert.Contains("[X]", en);
            StringAssert.DoesNotContain("[5]", pt);
            StringAssert.DoesNotContain("[5]", en);
            StringAssert.Contains("Vael-Mora", pt);
            StringAssert.Contains("Vael-Mora", en);
        }

        [Test]
        public void GenesisRoots_EntersNormalHotbarSlots_AndRespectsManualClear()
        {
            var s = new GameSession(51499);
            var hero = s.PlayerSquad[0];
            Assert.IsFalse(s.GetUnlockedHotbarSkills(hero).Exists(d => d.SkillId == GenesisRootsSkill.SkillId));

            // Coleta do Cristal da Gênese Viva -> entra direto no 1º slot livre (slot 3 / índice 2)
            Assert.IsTrue(GenesisRootsSkill.GrantFromCenarioBPedestal(hero, s.Inventory));
            var slots = s.GetActiveHeroSkillBarSlots(hero);
            Assert.AreEqual(GenesisRootsSkill.SkillId, slots[2].SkillId);
            Assert.IsTrue(slots[2].IsUnlocked);
            Assert.AreEqual(GenesisRootsSkill.MpCost, slots[2].MpCost);
            Assert.AreEqual(GenesisRootsSkill.CooldownSeconds, slots[2].CooldownTotalSeconds, 0.01f);
            Assert.AreEqual(GenesisRootsSkill.PowerMultiplier, slots[2].PowerMultiplier, 0.01f);
            Assert.AreEqual("RAÍZES", slots[2].ShortLabel);
            Assert.AreEqual("ROOTS", slots[2].ShortLabelEn);
            Assert.IsTrue(slots[2].IsAreaOfEffect);
            Assert.AreEqual(0f, slots[2].BaseCastSeconds, 0.001f);
            Assert.AreEqual(GenesisRootsSkill.SkillId, slots[2].IconKey);

            // Remover manualmente não faz voltar sozinha, mas segue listada no seletor
            Assert.IsTrue(s.ClearHotbarSlot(2, hero).Ok);
            Assert.IsFalse(s.GetActiveHeroSkillBarSlots(hero)[2].HasSkill);
            var unlocked = s.GetUnlockedHotbarSkills(hero).Find(d => d.SkillId == GenesisRootsSkill.SkillId);
            Assert.IsNotNull(unlocked);
            Assert.AreEqual(-1, unlocked.SlotIndex);

            // Pode mover para qualquer slot normal (ex.: slot 7 / índice 6)
            Assert.IsTrue(s.AssignHotbarSlot(6, GenesisRootsSkill.SkillId, hero).Ok);
            Assert.AreEqual(GenesisRootsSkill.SkillId, s.GetActiveHeroSkillBarSlots(hero)[6].SkillId);

            // Save antigo (já tinha em UnlockedSkillIds, sem conhecer na barra) -> entra sozinho no 1º slot livre
            var legacy = new GameSession(51500);
            var legacyHero = legacy.PlayerSquad[0];
            legacyHero.UnlockedSkillIds.Add(GenesisRootsSkill.SkillId);
            Assert.AreEqual(GenesisRootsSkill.SkillId, legacy.GetActiveHeroSkillBarSlots(legacyHero)[2].SkillId);
        }

        [Test]
        public void LockIcon_IsDrawnSprite_NotAFontGlyph()
        {
            var sprite = HudUiKit.CreateLockSprite(32);
            Assert.IsNotNull(sprite);
            Assert.IsNotNull(sprite.texture);
            Assert.AreEqual(32, sprite.texture.width);
            var pixels = sprite.texture.GetPixels();
            int opaque = 0;
            bool hasBody = false, hasClear = false;
            for (int i = 0; i < pixels.Length; i++)
            {
                if (pixels[i].a < 0.05f) { hasClear = true; continue; }
                opaque++;
                if (pixels[i].r > 0.5f && pixels[i].b > 0.5f) hasBody = true;
            }
            Assert.Greater(opaque, 40, "o cadeado precisa de pixels desenhados");
            Assert.IsTrue(hasBody && hasClear, "forma de cadeado (corpo + fundo transparente), não um glifo");
        }
    }
}
