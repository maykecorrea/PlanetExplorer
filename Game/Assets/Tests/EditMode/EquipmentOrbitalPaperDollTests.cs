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

                // Todas as abas preservadas ocupando 100% da ponte (sem botões [Q] e [E] comprimindo os rótulos)
                var tabs = panel.Q("character_sidebar_tabs");
                Assert.AreEqual(SplitCharacterModalPanel.TotalCharacterModalTabs, tabs.childCount);
                Assert.IsNull(panel.Q("character_tab_shortcut_q"));
                Assert.IsNull(panel.Q("character_tab_shortcut_e"));

                // Coluna da direita limpa: SOMENTE o personagem 3D (zero colunas orbitais ao redor do Kael)
                Assert.IsNull(panel.Q("equip_orbital_left"), "Coluna do personagem não deve ter slots orbitais.");
                Assert.IsNull(panel.Q("equip_orbital_right"), "Coluna do personagem não deve ter slots orbitais.");

                // Z-Order do palco full-bleed responsivo: Santuário + Mandala ATRÁS -> Plataforma -> Personagem 3D -> Pulso/Placa
                var stage = panel.Q("hero_preview_stage");
                Assert.AreEqual(LengthUnit.Percent, stage.style.width.value.unit);
                Assert.AreEqual(100f, stage.style.width.value.value, 0.01f);
                Assert.AreEqual(LengthUnit.Percent, stage.style.height.value.unit);
                Assert.AreEqual(100f, stage.style.height.value.value, 0.01f);
                Assert.IsNotNull(stage.Q("hero_stage_sanctuary_bg"), "Fundo cósmico full-bleed responsivo deve existir.");
                var mandala = stage.Q("hero_cosmic_constellation_ring");
                var platform = stage.Q("hero_pedestal_platform_layer");
                var heroRt = stage.Q("hero_preview_rt");
                Assert.IsNotNull(mandala);
                Assert.IsNotNull(platform);
                Assert.IsNotNull(heroRt);
                // Mandala + plataforma vivem na camada de cenário (escala/gira com o zoom da câmera), que fica ATRÁS do herói.
                var envBack = stage.Q("hero_stage_env_back");
                Assert.IsNotNull(envBack);
                Assert.AreSame(envBack, mandala.parent);
                Assert.AreSame(envBack, platform.parent);
                Assert.Less(envBack.IndexOf(mandala), envBack.IndexOf(platform), "Mandala deve ficar ATRÁS da plataforma.");
                Assert.Less(stage.IndexOf(envBack), stage.IndexOf(heroRt), "Plataforma e mandala ficam ATRÁS do personagem 3D.");
                var envFront = stage.Q("hero_stage_env_front");
                Assert.IsNotNull(envFront);
                Assert.Less(stage.IndexOf(heroRt), stage.IndexOf(envFront), "Pulso e placa ficam NA FRENTE do personagem.");
                Assert.LessOrEqual(Hero3DInspectionStage.FeetViewportFromTop, 0.77f, "Pés do Kael pousam no centro do disco da plataforma.");
                Assert.IsNotNull(panel.Q("hero_pedestal_energy_pulse"));

                // Painel esquerdo: pílulas de status + 11 linhas largas com silhuetas centrais + conjunto + resistências
                Assert.IsNotNull(panel.Q("equip_live_stats_bar"));
                var rowsList = panel.Q("equip_11_rows_list");
                Assert.IsNotNull(rowsList);
                Assert.AreEqual(11, rowsList.childCount, "Todos os 11 espaços de equipamento em lista vertical larga.");
                var weaponSil = panel.Q("equip_slot_silhouette_Weapon");
                var armorSil = panel.Q("equip_slot_silhouette_Armor");
                Assert.IsNotNull(weaponSil);
                Assert.IsNotNull(armorSil);
                Assert.AreEqual(DisplayStyle.Flex, weaponSil.style.display.value, "Espaço vazio deve exibir a silhueta (dentro do slot esquerdo).");
                Assert.AreEqual("equip_slot_thumb_Weapon", weaponSil.parent.name, "Silhueta fica DENTRO do slot esquerdo, nunca no meio da linha.");
                Assert.AreEqual(panel.Q("equip_slot_thumb_Armor").resolvedStyle.width, weaponSil.parent.resolvedStyle.width, 0.5f, "Slot vazio com o mesmo tamanho do slot preenchido.");
                Assert.AreEqual(DisplayStyle.None, armorSil.style.display.value, "Espaço equipado deve ocultar a miniatura/silhueta central.");
                // Arte única: só a da esquerda (ampliada, ~3% além da moldura); a 2ª arte da direita foi removida.
                Assert.IsNull(panel.Q("equip_slot_showcase_Armor"), "A segunda arte (direita) do item equipado foi removida.");
                var armorThumb = panel.Q("equip_slot_thumb_Armor");
                Assert.IsNotNull(armorThumb, "Espaço equipado exibe a arte na esquerda.");
                Assert.IsNotNull(panel.Q("equip_slot_thumb_img_Armor"));
                Assert.AreEqual(-SplitCharacterModalPanel.EquipRowArtOverhangPct, armorThumb.style.top.value.value, 0.001f, "Arte sobressai ~3% acima da moldura.");
                Assert.AreEqual(-SplitCharacterModalPanel.EquipRowArtOverhangPct, armorThumb.style.bottom.value.value, 0.001f, "Arte sobressai ~3% abaixo da moldura.");
                Assert.IsNotNull(panel.Q("equip_set_bonus_panel"));
                Assert.IsNotNull(panel.Q("equip_resistances_footer"));

                // Gaveta contextual ao selecionar um espaço (ex.: Cabeça) — abre à direita, em cima da área do 3D!
                modal.SelectOrbitalEquipmentSlot(EquipmentSlot.Headpiece, enableContextualFilter: true);
                Assert.IsTrue(modal.IsEquipFilterBySlotActive);
                Assert.AreEqual(EquipmentSlot.Headpiece, modal.SelectedEquipSlot);
                var rightCol = panel.Q("character_hero_showcase_column");
                Assert.IsNotNull(rightCol.Q("equip_contextual_inventory"), "Modal de equipar deve abrir na coluna direita sobre a imagem 3D.");
                Assert.IsNotNull(rightCol.Q("equip_bag_card_eq_head_cocar_tech"));

                // Modal esquerdo mais compacto lateralmente + Espada do Destino inicial cadastrada com miniatura e status
                var leftCol = panel.Q("character_sidebar_content");
                Assert.LessOrEqual(leftCol.style.maxWidth.value.value, 760f, "Largura lateral da aba de Equipamentos deve ficar mais compacta.");
                var starterSword = ItemCatalog.Get("wpn_espada_do_destino");
                Assert.IsNotNull(starterSword, "Espada do Destino inicial deve estar cadastrada no ItemCatalog.");
                Assert.Greater(starterSword.BonusAtk, 0, "Espada do Destino deve conceder bônus real de ATQ.");
                Assert.IsNotNull(Resources.Load<Texture2D>(starterSword.ThumbnailResourcePath), "Miniatura da Espada do Destino deve existir em Resources.");
                Assert.IsNotNull(Resources.Load<Texture2D>(SplitCharacterModalPanel.EquipArtRoot + "row_frame_empty"));
                Assert.IsNotNull(Resources.Load<Texture2D>(SplitCharacterModalPanel.EquipArtRoot + "row_frame_equipped_gold"));
                Assert.IsNotNull(Resources.Load<Texture2D>(SplitCharacterModalPanel.EquipArtRoot + "row_frame_equipped_cyan"));
                Assert.IsNotNull(Resources.Load<Texture2D>(SplitCharacterModalPanel.EquipArtRoot + "silhouette_weapon"));

                // 100% PT-BR sem vazamento de inglês
                foreach (var te in panel.Query<TextElement>().ToList())
                {
                    string txt = Regex.Replace(te.text ?? "", "<[^>]+>", "");
                    Assert.IsFalse(EnglishUiWords.IsMatch(txt), $"Texto em inglês na tela de Equipamentos: '{txt}'");
                }

                // Troca de abas via [Q] / [E]
                modal.SelectPreviousTab();
                Assert.AreEqual(CharacterModalTab.Inventory, modal.ActiveTab);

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

            // Conjunto do Explorador Estelar (1/5 -> 2/5 destravando bônus de 2 peças)
            unit.EquippedArmorId = "eq_t1_md_explorador";
            var set1 = SplitCharacterModalPanel.EvaluateEquippedSetProgress(unit);
            Assert.AreEqual(1, set1.EquippedPieces);
            Assert.AreEqual(5, set1.TotalPieces);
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

        [TestCase("hero_princess_anu")]
        [TestCase("hero_prince_anu")]
        public void StarterShieldOfDestiny_ExistsAsRealItem_EquippedAndSyncedIn3D_ForBothMaleAndFemale(string profileId)
        {
            var shieldDef = ItemCatalog.Get("eq_escudo_do_destino");
            Assert.IsNotNull(shieldDef, "Escudo do Destino deve estar cadastrado no ItemCatalog.");
            Assert.AreEqual(EquipmentSlot.Shield, shieldDef.EquipSlot);
            Assert.AreEqual(1, shieldDef.RequiredLevel);
            Assert.Greater(shieldDef.BonusDef, 0);
            Assert.IsNotNull(Resources.Load<Texture2D>(shieldDef.ThumbnailResourcePath), "Miniatura do Escudo do Destino deve existir em Resources.");
            Assert.IsNotNull(Resources.Load<GameObject>(shieldDef.ResourceModelPath), "Modelo 3D do Escudo do Destino deve existir em Resources.");

            var session = new PlanetDiscover.Backend.GameSession(4242);
            var hero = session.PlayerSquad[0];
            Assert.AreEqual("eq_escudo_do_destino", hero.EquippedShieldOrOffhandId,
                "Protagonista (masculino e feminino) deve iniciar com o item real Escudo do Destino equipado.");

            // Equipado: o modelo 3D aparece para ambos os gêneros
            PlanetDiscover.Presentation.CharacterWeaponAttachmentController.ResolveLoadoutForUnit(
                hero, profileId, session.WeaponEnchants, out _, out _, out string offPathEquipped, out _, out _);
            Assert.AreEqual(shieldDef.ResourceModelPath, offPathEquipped);

            // Desequipado: vai para o inventário e o escudo 3D SOME da mão (sem escudo fantasma!)
            Assert.IsTrue(EquipmentManager.UnequipSlot(hero, EquipmentSlot.Shield, session.Inventory, out _));
            Assert.IsNull(hero.EquippedShieldOrOffhandId);
            Assert.AreEqual(1, session.Inventory.GetCount("eq_escudo_do_destino"),
                "Ao desequipar, o Escudo do Destino deve aparecer na bolsa do inventário.");

            PlanetDiscover.Presentation.CharacterWeaponAttachmentController.ResolveLoadoutForUnit(
                hero, profileId, session.WeaponEnchants, out _, out _, out string offPathUnequipped, out _, out _);
            Assert.IsNull(offPathUnequipped, $"Sem escudo equipado no slot Shield, {profileId} não pode exibir escudo 3D fantasma.");

            // Migração de save não re-equipa se o escudo já está na bolsa
            session.EnsureProtagonistStarterGear();
            Assert.IsNull(hero.EquippedShieldOrOffhandId);

            // Migração de save antigo sem nenhum escudo no inventário nem equipado -> recebe o Escudo do Destino
            session.Inventory.RemoveItem("eq_escudo_do_destino", 1);
            session.EnsureProtagonistStarterGear();
            Assert.AreEqual("eq_escudo_do_destino", hero.EquippedShieldOrOffhandId);
        }

        [Test]
        public void ProtagonistStarterPet_MigratesLegacySaveWithoutReEquippingUnequippedPet()
        {
            var session = new PlanetDiscover.Backend.GameSession(4243);
            var hero = session.PlayerSquad[0];
            Assert.AreEqual(PlanetDiscover.Backend.GameSession.StarterPetItemId, hero.EquippedPetId);

            // Desequipar pet para a bolsa: EnsureProtagonistStarterGear NÃO força re-equipar
            Assert.IsTrue(EquipmentManager.UnequipSlot(hero, EquipmentSlot.Pet, session.Inventory, out _));
            Assert.IsNull(hero.EquippedPetId);
            session.EnsureProtagonistStarterGear();
            Assert.IsNull(hero.EquippedPetId, "Desequipar pet voluntariamente deve ser preservado.");

            // Save legado sem NENHUM pet equipado nem na bolsa -> restaura Pastor Alemão inicial
            session.Inventory.RemoveItem("pet_partoralemao", 1);
            session.Inventory.RemoveItem("pet_pug", 1);
            session.Inventory.RemoveItem("pet_roundrover", 1);
            session.Inventory.RemoveItem("pet_spacesgip", 1);
            session.EnsureProtagonistStarterGear();
            Assert.AreEqual(PlanetDiscover.Backend.GameSession.StarterPetItemId, hero.EquippedPetId,
                "Save legado sem nenhum pet deve receber o Pastor Alemão inicial equipado.");
        }
    }
}
