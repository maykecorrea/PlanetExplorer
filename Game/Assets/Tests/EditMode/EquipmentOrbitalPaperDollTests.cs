using System.Text.RegularExpressions;
using NUnit.Framework;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Presentation.Audio;
using PlanetDiscover.Presentation.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace PlanetDiscover.Tests.EditMode
{
    public sealed class EquipmentOrbitalPaperDollTests
    {
        private static readonly Regex EnglishUiWords = new Regex(
            @"\b(Strength|Intelligence|Dexterity|Stamina|Points?|Remaining|Rank|Level|Name|Req'd|Details|Next|Power|Max|Buffs|Skill|Swap|SLOTS?|Shield|Protect|Shell|Reraise|Haste|Immune|Knockback|Melee|ATK|SPD|MDEF|ASPD|CRIT|ResElem|ResDebuff|Off)\b");

        [Test]
        public void EquipmentTab_UsesOrbitalPaperDollAroundHero_With11Slots_SetBonus_AndResistancesFooter()
        {
            var holder = new GameObject("OrbitalEquipTestHolder");
            try
            {
                var uiMgr = holder.AddComponent<UIThemeAndPanelManager>();
                uiMgr.EnsureInitialized();
                var inv = new InventorySystem(180f);
                inv.AddItem("eq_t1_md_explorador", 1);
                inv.AddItem("eq_head_cocar_tech", 1);

                var modal = holder.AddComponent<SplitCharacterModalPanel>();
                modal.Initialize(uiMgr, inventory: inv);

                var hero = modal.CurrentUnit;
                EquipmentManager.EquipItem(hero, "eq_t1_md_explorador", inv, out _);

                modal.Open(CharacterModalTab.Equipment);
                var panel = uiMgr.Root.Q("character_sidebar_panel");

                // 5 abas preservadas + indicadores [Q] e [E]
                var tabs = panel.Q("character_sidebar_tabs");
                Assert.AreEqual(5, tabs.childCount);
                Assert.IsNotNull(panel.Q("character_tab_shortcut_q"));
                Assert.IsNotNull(panel.Q("character_tab_shortcut_e"));

                // Colunas orbitais com os 11 espaços abraçando Kael (6 armaduras/pet + 5 armas/acessórios)
                var orbLeft = panel.Q("equip_orbital_left");
                var orbRight = panel.Q("equip_orbital_right");
                Assert.IsNotNull(orbLeft);
                Assert.IsNotNull(orbRight);
                Assert.AreEqual(DisplayStyle.Flex, orbLeft.style.display.value);
                Assert.AreEqual(DisplayStyle.Flex, orbRight.style.display.value);
                Assert.AreEqual(6, orbLeft.childCount);
                Assert.AreEqual(5, orbRight.childCount);

                // Palco quadrado 1:1 preservado + overlay de pulso das runas
                var stage = panel.Q("hero_preview_stage");
                Assert.AreEqual(stage.style.width.value.value, stage.style.height.value.value, 0.01f);
                Assert.IsNotNull(panel.Q("hero_pedestal_energy_pulse"));

                // Painel esquerdo: delta bar, comparação, inventário contextual, conjunto e rodapé de resistências
                Assert.IsNotNull(panel.Q("equip_live_stats_bar"));
                Assert.IsNotNull(panel.Q("equip_comparison_panel"));
                Assert.IsNotNull(panel.Q("equip_contextual_inventory"));
                Assert.IsNotNull(panel.Q("equip_set_bonus_panel"));
                Assert.IsNotNull(panel.Q("equip_resistances_footer"));

                // Filtro contextual ao clicar num espaço orbital
                modal.SelectOrbitalEquipmentSlot(EquipmentSlot.Headpiece, enableContextualFilter: true);
                Assert.IsTrue(modal.IsEquipFilterBySlotActive);
                Assert.AreEqual(EquipmentSlot.Headpiece, modal.SelectedEquipSlot);
                Assert.IsNotNull(panel.Q("equip_bag_card_eq_head_cocar_tech"));

                // 100% PT-BR sem vazamento de inglês
                foreach (var te in panel.Query<TextElement>().ToList())
                {
                    string txt = Regex.Replace(te.text ?? "", "<[^>]+>", "");
                    Assert.IsFalse(EnglishUiWords.IsMatch(txt), $"Texto em inglês na tela de Equipamentos: '{txt}'");
                }

                // Ao trocar para Inventário via [Q], colunas orbitais se escondem
                modal.SelectPreviousTab();
                Assert.AreEqual(CharacterModalTab.Inventory, modal.ActiveTab);
                Assert.AreEqual(DisplayStyle.None, orbLeft.style.display.value);
                Assert.AreEqual(DisplayStyle.None, orbRight.style.display.value);

                modal.SelectNextTab();
                Assert.AreEqual(CharacterModalTab.Equipment, modal.ActiveTab);
                modal.Close();
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(holder);
                PlanetDiscover.Presentation.HudSafeArea.ResetForTests();
                PlanetDiscover.Presentation.GameCursorTheme.ResetUiPointerForTests();
            }
        }

        [Test]
        public void EquipDeltaPreview_AndSetBonusProgress_ComputeAccurateGainsLossesAndPieces()
        {
            var unit = new CombatUnitState
            {
                UnitId = "delta_hero",
                Name = "Kael",
                IsPlayerTeam = true,
                BaseAtk = 40,
                BaseSpeed = 13,
                BaseDef = 16
            };

            var candidate = new ItemDefinition
            {
                Id = "test_heavy_blade",
                Name = "Espada Pesada de Teste",
                Category = ItemCategory.Equipment,
                EquipSlot = EquipmentSlot.Weapon,
                BonusAtk = 6,
                BonusSpeed = -1,
                BonusElementalResistPercent = 0.08f
            };

            var lines = SplitCharacterModalPanel.ComputeEquipPreviewStatLines(unit, candidate, out int elemDelta);
            var atkLine = lines.Find(l => l.Label == "ATQ");
            var velLine = lines.Find(l => l.Label == "VEL");
            Assert.IsNotNull(atkLine);
            Assert.IsNotNull(velLine);
            Assert.AreEqual(6, atkLine.Delta);
            Assert.AreEqual(-1, velLine.Delta);
            StringAssert.Contains("→", atkLine.FormatDeltaText());
            StringAssert.Contains("(+6)", atkLine.FormatDeltaText());
            StringAssert.Contains("(-1)", velLine.FormatDeltaText());
            Assert.AreEqual(8, elemDelta);

            // Conjunto do Explorador Estelar (1/4 -> 2/4 destravando bônus de 2 peças)
            unit.EquippedArmorId = "eq_t1_md_explorador";
            var set1 = SplitCharacterModalPanel.EvaluateEquippedSetProgress(unit);
            Assert.AreEqual(1, set1.EquippedPieces);
            Assert.AreEqual(4, set1.TotalPieces);
            Assert.IsFalse(set1.TwoPieceActive);
            StringAssert.Contains("Explorador Estelar", set1.SetName);

            unit.EquippedHeadpieceId = "eq_head_cocar_tech";
            var set2 = SplitCharacterModalPanel.EvaluateEquippedSetProgress(unit);
            Assert.GreaterOrEqual(set2.EquippedPieces, 2);
            Assert.IsTrue(set2.TwoPieceActive);
        }

        [Test]
        public void DiscreetMusicPill_AndPedestalPulse_RespondToModalAndEquip()
        {
            var holder = new GameObject("MicroInteractionHolder");
            try
            {
                var audio = holder.AddComponent<GameAudioManager>();
                var player = BgmMusicPlayerOverlay.Ensure(audio);
                player.ExpandCard(resetTimer: false);
                Assert.IsTrue(player.IsExpanded);

                player.SetDiscreetModalMode(true);
                Assert.IsTrue(player.IsDiscreetModalMode);
                Assert.IsFalse(player.IsExpanded, "Ao abrir a ficha, o player de música recolhe para pílula discreta.");

                player.SetDiscreetModalMode(false);
                Assert.IsFalse(player.IsDiscreetModalMode);

                var stage = holder.AddComponent<Hero3DInspectionStage>();
                stage.TriggerEquipReaction(EquipmentSlot.Weapon);
                Assert.IsTrue(stage.IsEquipPulseActive, "Equipar arma deve disparar o pulso luminoso do palco 3D.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(holder);
            }
        }
    }
}
