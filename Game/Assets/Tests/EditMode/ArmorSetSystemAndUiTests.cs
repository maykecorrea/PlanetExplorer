using System.Text.RegularExpressions;
using NUnit.Framework;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Presentation.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace PlanetDiscover.Tests.EditMode
{
    public sealed class ArmorSetSystemAndUiTests
    {
        private static readonly Regex ForbiddenPtUiEnglish = new Regex(
            @"\b(Strength|Intelligence|Dexterity|Stamina|Points?|Remaining|Rank|Level|Name|Req'd|Details|Next|Power|Max|Buffs|Skill|Swap|SLOTS?|Shield|Protect|Shell|Reraise|Haste|Immune|Knockback|Melee|ATK|SPD|MDEF|ASPD|CRIT|ResElem|ResDebuff|Off)\b");

        [Test]
        public void ArmorSetSystem_2p_3p_5p_ApplyRealCombatStats_AndGearPassives_AcrossArchetypes()
        {
            var unit = new CombatUnitState
            {
                UnitId = "set_hero",
                Name = "Kael",
                IsPlayerTeam = true,
                BaseMaxHp = 220,
                BaseMaxMp = 80,
                BaseAtk = 24,
                BaseMag = 18,
                BaseDef = 12,
                BaseSpeed = 10
            };

            // Peça 1 (Peitoral Pesado T2) -> 1/5 (nenhum bônus de conjunto ainda)
            unit.EquippedArmorId = "eq_t2_hv_colosso";
            Assert.AreEqual("set_t2", ItemCatalog.Get("eq_t2_hv_colosso").ArmorSetId);
            int def1 = unit.EffectiveDef;
            int hp1 = unit.MaxHp;

            // Peça 2 (Elmo T2) -> 2/5 ativa (2 peças Pesada T2: +12 DEF, +95 HP) + stats próprios do elmo (+12 DEF, +30 HP)
            unit.EquippedHeadpieceId = "elm_t2_elmo_prismático";
            Assert.AreEqual(def1 + 12 + 12, unit.EffectiveDef);
            Assert.AreEqual(hp1 + 30 + 95, unit.MaxHp);

            // Peça 3 (Luvas T2) -> 3/5 ativa (3 peças Pesada T2: +9% Res. Elemental, +12% Res. Efeitos)
            unit.EquippedGlovesId = "luv_t2_manoplas_titanio";
            Assert.AreEqual(0.09f, unit.EquippedAllElementalResistBonusPercent, 0.001f);
            Assert.AreEqual(0.12f, unit.EquippedDebuffResistPercent, 0.001f);

            // Peças 4 e 5 (Calças T2 + Botas T2) -> 5/5 ativa passiva completa no GearPassiveEffectsEngine
            unit.EquippedLegShinKneeId = "cal_t2_grevas_obsidiana";
            unit.EquippedFeetId = "bot_t2_botas_cineticas";
            var passives = GearPassiveEffectsEngine.Evaluate(unit);
            Assert.IsTrue(passives.ImmuneKnockback, "5p Pesada T2 deve conceder firmeza contra empurrão.");
            Assert.GreaterOrEqual(passives.PercentHpRegenPerRound, 0.029f, "5p Pesada T2 deve conceder +3% HP/turno.");
            Assert.Less(passives.PhysicalDamageTakenMult, 0.91f, "5p Pesada T2 deve reduzir dano físico recebido.");

            // Multi-set: trocar Pernas + Botas para T1 ativa 3p T2 + 2p T1 simultaneamente!
            unit.EquippedLegShinKneeId = "cal_t1_calcas_colono";
            unit.EquippedFeetId = "bot_t1_grevas_campo";
            var sets = ArmorSetEvaluator.EvaluateAllSets(unit);
            Assert.AreEqual(2, sets.Count);
            Assert.IsTrue(sets[0].ThreePieceActive);
            Assert.IsTrue(sets[1].TwoPieceActive);
        }

        [Test]
        public void EquipmentTabAndHoverTooltip_RenderAaaSetPanel_5Pips_Milestones_AndSetPreviewBox()
        {
            var holder = new GameObject("ArmorSetUiTestHolder");
            try
            {
                var uiMgr = holder.AddComponent<UIThemeAndPanelManager>();
                uiMgr.EnsureInitialized();

                var inv = new InventorySystem(180f);
                inv.AddItem("eq_t2_hv_colosso", 1);
                inv.AddItem("elm_t2_elmo_prismático", 1);
                inv.AddItem("luv_t2_manoplas_titanio", 1);

                var modal = holder.AddComponent<SplitCharacterModalPanel>();
                modal.Initialize(uiMgr, inventory: inv);
                var hero = modal.CurrentUnit;

                // Equipa 2 peças T2 e verifica salto no EquipStatSnapshot do banner
                var snapBefore = EquipmentEquipBannerOverlay.EquipStatSnapshot.Capture(hero);
                EquipmentManager.EquipItem(hero, "eq_t2_hv_colosso", inv, out _);
                EquipmentManager.EquipItem(hero, "elm_t2_elmo_prismático", inv, out _);
                var snapAfter = EquipmentEquipBannerOverlay.EquipStatSnapshot.Capture(hero);
                Assert.GreaterOrEqual(snapAfter.MaxHp - snapBefore.MaxHp, 95, "Banner deve incluir o +95 HP do bônus 2p Pesada T2.");

                modal.Open(CharacterModalTab.Equipment);
                var panel = uiMgr.Root.Q("character_sidebar_panel");
                Assert.IsNotNull(panel.Q("equip_set_bonus_panel"));
                Assert.IsNotNull(panel.Q("equip_set_slot_pips"));
                Assert.AreEqual(5, panel.Q("equip_set_slot_pips").childCount, "Painel de Conjunto deve exibir 5 gemas (Cabeça/Peitoral/Luvas/Pernas/Botas).");
                Assert.IsNotNull(panel.Q("equip_set_milestone_pills"));
                Assert.IsNotNull(panel.Q("equip_slot_set_badge_Armor"), "Linha equipada de Peitoral deve exibir badge do Conjunto.");
                Assert.IsNotNull(panel.Q("equip_slot_set_badge_Headpiece"), "Linha equipada de Cabeça deve exibir badge do Conjunto.");

                // Preview ao vivo deve incluir o +9% de Resistência Elemental ao pairar a 3ª peça (Luvas T2)
                var gloveDef = ItemCatalog.Get("luv_t2_manoplas_titanio");
                SplitCharacterModalPanel.ComputeEquipPreviewStatLines(hero, gloveDef, out int elemDelta);
                Assert.AreEqual(9, elemDelta, "Pairar a 3ª peça T2 deve projetar +9% de Resistência Elemental do bônus 3p.");

                // Tooltip de hover deve conter o bloco #hover_tooltip_set_box com os 5 espaços e alerta de ativação 3p
                var comp = ItemHoverComparisonEngine.BuildComparison(gloveDef, hero);
                Assert.IsNotNull(comp.SetPreview);
                Assert.AreEqual(2, comp.SetPreview.CurrentPieces);
                Assert.AreEqual(3, comp.SetPreview.ProjectedPieces);
                Assert.AreEqual(ArmorSetThresholdPreviewState.WillActivate, comp.SetPreview.ThreePieceState);

                // PT-BR limpo (sem vazamentos de palavras proibidas em inglês)
                foreach (var te in panel.Query<TextElement>().ToList())
                {
                    string txt = Regex.Replace(te.text ?? "", "<[^>]+>", "");
                    Assert.IsFalse(ForbiddenPtUiEnglish.IsMatch(txt), $"Palavra inglesa vazada na UI de Conjunto: '{txt}'");
                }

                // EN completo para todos os 6 tiers × 3 arquétipos
                for (int t = 1; t <= 6; t++)
                {
                    foreach (var w in new[] { ArmorWeightClass.Heavy, ArmorWeightClass.Medium, ArmorWeightClass.Light })
                    {
                        ArmorSetCatalog.GetThresholds(t, w, out var p2, out var p3, out var p5);
                        foreach (var th in new[] { p2, p3, p5 })
                        {
                            string en = EnglishTextCatalog.Translate($"({th.RequiredPieces} peças): {th.SummaryPt}");
                            StringAssert.StartsWith($"({th.RequiredPieces}-piece):", en);
                        }
                    }
                }

                modal.Close();
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(holder);
                PlanetDiscover.Presentation.HudSafeArea.ResetForTests();
                PlanetDiscover.Presentation.GameCursorTheme.ResetUiPointerForTests();
            }
        }
    }
}
