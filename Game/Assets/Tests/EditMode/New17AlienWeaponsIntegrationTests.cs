using System;
using NUnit.Framework;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Presentation;
using PlanetDiscover.Presentation.UI;
using PlanetDiscover.Presentation.Vfx;
using UnityEngine;

namespace PlanetDiscover.Tests.EditMode
{
    public class New17AlienWeaponsIntegrationTests
    {
        private static readonly string[] Expected17ItemIds =
        {
            // Bloco 1 — 1H Melee
            "w1m_t1_lamina_titanio",
            "w1m_t2_sabre_foton",
            "w1m_t3_katana_prisma",
            // Bloco 2 — 1H Ranged / Magic
            "w1r_t1_pistola_pulso",
            "w1r_t2_orbe_safira",
            "w1r_t3_pistolas_quanticas",
            "w1r_t4_grimorio_singular",
            // Bloco 3 — 2H Melee
            "w2m_t1_machado_orbital",
            "w2m_t3_machado_plasma",
            // Bloco 4 — 2H Ranged / Magic
            "w2r_t1_arco_composto",
            "w2r_t2_cajado_eter",
            "w2r_t3_rifle_pulso_pesado",
            "w2r_t5_arco_nebula_eterna",
            // Bloco 5 — Shields
            "esc_t1_broquel_titanio",
            "esc_t2_escudo_safira",
            "esc_t3_egide_obsidiana",
            "esc_t6_baluarte_eterno"
        };

        [Test]
        public void All17AlienWeaponsAndShields_Have3DFbx_PbrTextures_And2DThumbnails()
        {
            Assert.AreEqual(23, CharacterWeaponAttachmentController.All23CalibratedWeaponResourcePaths.Length);
            Assert.AreEqual(17, CharacterWeaponAttachmentController.All17AlienEquipmentWeaponResourcePaths.Length);
            Assert.AreEqual(40, CharacterWeaponAttachmentController.All40CalibratedWeaponResourcePaths.Length);

            foreach (string id in Expected17ItemIds)
            {
                var def = ItemCatalog.Get(id);
                Assert.IsNotNull(def, $"Item não encontrado no ItemCatalog: {id}");
                Assert.AreEqual($"Models/Weapons/{id}", def.ResourceModelPath,
                    $"ResourceModelPath incorreto para {id}");
                Assert.AreEqual($"Textures/UI/Items/{id}", def.ThumbnailResourcePath,
                    $"ThumbnailResourcePath incorreto para {id}");

                var prefab = Resources.Load<GameObject>(def.ResourceModelPath);
                Assert.IsNotNull(prefab, $"FBX 3D não encontrado em Resources: {def.ResourceModelPath}");
                Assert.Greater(prefab.GetComponentsInChildren<Renderer>(true).Length, 0,
                    $"FBX 3D sem Renderer válido: {def.ResourceModelPath}");

                var albedo = Resources.Load<Texture2D>($"Textures/Weapons/{id}_albedo");
                var normal = Resources.Load<Texture2D>($"Textures/Weapons/{id}_normal");
                Assert.IsNotNull(albedo, $"Textura PBR albedo ausente: Textures/Weapons/{id}_albedo.png");
                Assert.IsNotNull(normal, $"Textura PBR normal ausente: Textures/Weapons/{id}_normal.png");

                var thumb = Resources.Load<Texture2D>(def.ThumbnailResourcePath);
                Assert.IsNotNull(thumb, $"Thumbnail 2D ausente: {def.ThumbnailResourcePath}.png");
                var resolvedThumb = SplitCharacterModalPanel.ResolveItemIconTexture(id);
                Assert.IsNotNull(resolvedThumb, $"ResolveItemIconTexture retornou nulo para {id}");
            }
        }

        [Test]
        public void New17AlienWeapons_MountCleanly_WithBowstringVfx_DualPistols_HoverRelics_AndShields()
        {
            var heroPrefab = Resources.Load<GameObject>("Models/Characters/Hero_Male_Base");
            Assert.IsNotNull(heroPrefab, "Hero_Male_Base.fbx precisa estar em Resources/Models/Characters/");

            var go = UnityEngine.Object.Instantiate(heroPrefab);
            try
            {
                var ctrl = go.AddComponent<CharacterWeaponAttachmentController>();
                var unit = new CombatUnitState { UnitId = "hero_prince_anu", ArcanaClassId = "hero_prince_anu" };

                // 1) Ambos os arcos montam na mão esquerda com VFX procedural de corda de energia
                string[] bows = { "w2r_t1_arco_composto", "w2r_t5_arco_nebula_eterna" };
                foreach (string bowId in bows)
                {
                    unit.EquippedWeaponId = bowId;
                    unit.EquippedShieldOrOffhandId = null;
                    ctrl.ApplyLoadoutForUnit(unit, "hero_prince_anu");

                    Assert.IsNotNull(ctrl.RightHandWeapon, $"Arco {bowId} não instanciado.");
                    Assert.IsTrue(ctrl.RightHandWeapon.transform.parent.name.IndexOf("LeftHand", StringComparison.OrdinalIgnoreCase) >= 0,
                        $"Arco {bowId} deve acoplar na mão esquerda (LeftHand).");
                    Assert.IsNotNull(ctrl.RightBowstringVfx, $"Arco {bowId} precisa do WeaponEnergyBowstringVfx.");
                    Assert.IsTrue(ctrl.RightBowstringVfx.IsConfigured, $"Corda de energia do arco {bowId} não configurada.");
                    Assert.Greater(Vector3.Distance(ctrl.RightBowstringVfx.UpperTipLocal, ctrl.RightBowstringVfx.LowerTipLocal), 0.5f,
                        $"Pontas da corda de energia inválidas em {bowId}.");
                    Assert.DoesNotThrow(() => ctrl.TriggerWeaponSwingTrail(0.28f));
                }

                // 2) Pistolas Quânticas Gêmeas equipam nas DUAS mãos
                unit.EquippedWeaponId = "w1r_t3_pistolas_quanticas";
                unit.EquippedShieldOrOffhandId = null;
                ctrl.ApplyLoadoutForUnit(unit, "hero_prince_anu");
                Assert.IsNotNull(ctrl.RightHandWeapon, "Pistola direita não instanciada.");
                Assert.IsNotNull(ctrl.LeftHandWeaponOrShield, "Pistola esquerda não instanciada em Dual Wield.");
                Assert.IsTrue(ctrl.LeftHandWeaponOrShield.transform.parent.name.IndexOf("LeftHand", StringComparison.OrdinalIgnoreCase) >= 0);

                // 3) Orbe Flutuante Safira e Grimório da Singularidade recebem animação de levitação
                string[] relics = { "w1r_t2_orbe_safira", "w1r_t4_grimorio_singular" };
                foreach (string relicId in relics)
                {
                    unit.EquippedWeaponId = relicId;
                    unit.EquippedShieldOrOffhandId = null;
                    ctrl.ApplyLoadoutForUnit(unit, "hero_prince_anu");
                    Assert.IsNotNull(ctrl.RightHandWeapon);
                    Assert.IsNotNull(ctrl.RightHandWeapon.GetComponent<WeaponRelicHoverAnimator>(),
                        $"Relíquia {relicId} deve possuir WeaponRelicHoverAnimator.");
                }

                // 4) Todos os 4 novos escudos acoplam no antebraço esquerdo (LeftForeArm)
                unit.EquippedWeaponId = "w1m_t1_lamina_titanio";
                string[] shields = { "esc_t1_broquel_titanio", "esc_t2_escudo_safira", "esc_t3_egide_obsidiana", "esc_t6_baluarte_eterno" };
                foreach (string shieldId in shields)
                {
                    unit.EquippedShieldOrOffhandId = shieldId;
                    ctrl.ApplyLoadoutForUnit(unit, "hero_prince_anu");
                    Assert.IsNotNull(ctrl.LeftHandWeaponOrShield, $"Escudo {shieldId} não instanciado.");
                    Assert.IsTrue(ctrl.LeftHandWeaponOrShield.transform.parent.name.IndexOf("LeftForeArm", StringComparison.OrdinalIgnoreCase) >= 0,
                        $"Escudo {shieldId} deve acoplar no antebraço esquerdo (LeftForeArm).");
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void New17AlienWeapons_ResolveMotionStyles_AndBasicAttackProjectileDynamics()
        {
            // 1H Melee
            Assert.AreEqual(WeaponMotionStyle.OneHandBlade, WeaponMotionStyleCatalog.ResolveStyleForWeapon("Models/Weapons/w1m_t1_lamina_titanio", false));
            Assert.AreEqual(WeaponMotionStyle.OneHandBlade, WeaponMotionStyleCatalog.ResolveStyleForWeapon("Models/Weapons/w1m_t2_sabre_foton", false));
            Assert.AreEqual(WeaponMotionStyle.OneHandBlade, WeaponMotionStyleCatalog.ResolveStyleForWeapon("Models/Weapons/w1m_t3_katana_prisma", false));
            Assert.AreEqual(WeaponMotionStyle.SwordAndShield, WeaponMotionStyleCatalog.ResolveStyleForWeapon("Models/Weapons/w1m_t1_lamina_titanio", true));

            // 2H Melee Axes
            Assert.AreEqual(WeaponMotionStyle.TwoHandHeavy, WeaponMotionStyleCatalog.ResolveStyleForWeapon("Models/Weapons/w2m_t1_machado_orbital", false));
            Assert.AreEqual(WeaponMotionStyle.TwoHandHeavy, WeaponMotionStyleCatalog.ResolveStyleForWeapon("Models/Weapons/w2m_t3_machado_plasma", false));

            // Bows -> Arrow
            foreach (string bowId in new[] { "w2r_t1_arco_composto", "w2r_t5_arco_nebula_eterna" })
            {
                var p = WeaponBasicAttackDynamics.ResolveForItem(ItemCatalog.Get(bowId));
                Assert.AreEqual(WeaponBasicProjectileKind.Arrow, p.ProjectileKind, bowId);
                Assert.AreEqual(WeaponMotionStyle.RangedRifleOrBow, WeaponMotionStyleCatalog.ResolveStyleForWeapon($"Models/Weapons/{bowId}", false));
            }

            // Pistols & Rifle -> PlasmaBolt
            foreach (string gunId in new[] { "w1r_t1_pistola_pulso", "w1r_t3_pistolas_quanticas", "w2r_t3_rifle_pulso_pesado" })
            {
                var p = WeaponBasicAttackDynamics.ResolveForItem(ItemCatalog.Get(gunId));
                Assert.AreEqual(WeaponBasicProjectileKind.PlasmaBolt, p.ProjectileKind, gunId);
                Assert.AreEqual(WeaponMotionStyle.RangedRifleOrBow, WeaponMotionStyleCatalog.ResolveStyleForWeapon($"Models/Weapons/{gunId}", false));
            }

            // Staff, Orb & Grimoire -> ArcanePlasmaOrb
            foreach (string magId in new[] { "w2r_t2_cajado_eter", "w1r_t2_orbe_safira", "w1r_t4_grimorio_singular" })
            {
                var p = WeaponBasicAttackDynamics.ResolveForItem(ItemCatalog.Get(magId));
                Assert.AreEqual(WeaponBasicProjectileKind.ArcanePlasmaOrb, p.ProjectileKind, magId);
                Assert.IsTrue(p.UsesMagicStat, magId);
                Assert.AreEqual(WeaponMotionStyle.ArcaneStaffOrOrb, WeaponMotionStyleCatalog.ResolveStyleForWeapon($"Models/Weapons/{magId}", false));
            }
        }

        [Test]
        public void All38New2DIcons_And12GroupELinks_ResolveValidTextures_AndPreserveFallbacks()
        {
            var expectedIconMappings = new (string itemId, string expectedThumbPath)[]
            {
                // Grupo A — 6 Elmos (elm_t2_elmo_prismático preserva Id com acento, mas PNG sem acento!)
                ("elm_t1_visor_explorador", "Textures/UI/Items/elm_t1_visor_explorador"),
                ("elm_t2_elmo_prismático", "Textures/UI/Items/elm_t2_elmo_prismatico"),
                ("elm_t3_diadema_astral", "Textures/UI/Items/elm_t3_diadema_astral"),
                ("elm_t4_coroa_estelar", "Textures/UI/Items/elm_t4_coroa_estelar"),
                ("elm_t5_mascara_singularidade", "Textures/UI/Items/elm_t5_mascara_singularidade"),
                ("elm_t6_cocar_divino_anu", "Textures/UI/Items/elm_t6_cocar_divino_anu"),
                // Grupo A — 6 Luvas
                ("luv_t1_luvas_taticas", "Textures/UI/Items/luv_t1_luvas_taticas"),
                ("luv_t2_manoplas_titanio", "Textures/UI/Items/luv_t2_manoplas_titanio"),
                ("luv_t3_luvas_conduite", "Textures/UI/Items/luv_t3_luvas_conduite"),
                ("luv_t4_manoplas_ouro_solar", "Textures/UI/Items/luv_t4_manoplas_ouro_solar"),
                ("luv_t5_luvas_arquiteto", "Textures/UI/Items/luv_t5_luvas_arquiteto"),
                ("luv_t6_manoplas_chi_primordial", "Textures/UI/Items/luv_t6_manoplas_chi_primordial"),
                // Grupo A — 6 Calças
                ("cal_t1_calcas_colono", "Textures/UI/Items/cal_t1_calcas_colono"),
                ("cal_t2_grevas_obsidiana", "Textures/UI/Items/cal_t2_grevas_obsidiana"),
                ("cal_t3_calcas_grav_estavel", "Textures/UI/Items/cal_t3_calcas_grav_estavel"),
                ("cal_t4_grevas_guardiao", "Textures/UI/Items/cal_t4_grevas_guardiao"),
                ("cal_t5_calcas_constelacao", "Textures/UI/Items/cal_t5_calcas_constelacao"),
                ("cal_t6_calcas_soberano_anu", "Textures/UI/Items/cal_t6_calcas_soberano_anu"),
                // Grupo A — 6 Botas
                ("bot_t1_grevas_campo", "Textures/UI/Items/bot_t1_grevas_campo"),
                ("bot_t2_botas_cineticas", "Textures/UI/Items/bot_t2_botas_cineticas"),
                ("bot_t3_botas_antigrav", "Textures/UI/Items/bot_t3_botas_antigrav"),
                ("bot_t4_passos_estrela", "Textures/UI/Items/bot_t4_passos_estrela"),
                ("bot_t5_botas_taquion", "Textures/UI/Items/bot_t5_botas_taquion"),
                ("bot_t6_botas_van_helsing_anu", "Textures/UI/Items/bot_t6_botas_van_helsing_anu"),
                // Grupo B — 7 Itens da Nave
                ("ship_wpn_twin_laser", "Textures/UI/Items/ship_wpn_twin_laser"),
                ("ship_wpn_heavy_torpedo", "Textures/UI/Items/ship_wpn_heavy_torpedo"),
                ("ship_wpn_rail_missiles", "Textures/UI/Items/ship_wpn_rail_missiles"),
                ("ship_arm_titanium_plate", "Textures/UI/Items/ship_arm_titanium_plate"),
                ("ship_arm_deflector_hull", "Textures/UI/Items/ship_arm_deflector_hull"),
                ("ship_mod_ion_thruster", "Textures/UI/Items/ship_mod_ion_thruster"),
                ("ship_mod_marshal_radar", "Textures/UI/Items/ship_mod_marshal_radar"),
                // Grupo C — 3 Recursos da Colônia
                ("res_metals", "Textures/UI/Items/res_metals"),
                ("res_organic", "Textures/UI/Items/res_organic"),
                ("res_minerals", "Textures/UI/Items/res_minerals"),
                // Grupo D — 4 Sementes
                ("seed_turnip", "Textures/UI/Items/seed_turnip"),
                ("seed_moonwheat", "Textures/UI/Items/seed_moonwheat"),
                ("seed_solarpepper", "Textures/UI/Items/seed_solarpepper"),
                ("seed_crystalberry", "Textures/UI/Items/seed_crystalberry"),
                // Grupo E — 6 Colares + 6 Armaduras (PNGs já existentes)
                ("col_t1_pingente_eter", "Textures/UI/Items/col_t1_pingente_eter"),
                ("col_t2_colar_prisma_azul", "Textures/UI/Items/col_t2_colar_prisma_azul"),
                ("col_t3_amuleto_constelacao", "Textures/UI/Items/col_t3_amuleto_constelacao"),
                ("col_t4_colar_coracao_estrela", "Textures/UI/Items/col_t4_colar_coracao_estrela"),
                ("col_t5_colar_espiral_tempo", "Textures/UI/Items/col_t5_colar_espiral_tempo"),
                ("col_t6_medalhao_borboleta_anu", "Textures/UI/Items/col_t6_medalhao_borboleta_anu"),
                ("arm_t1_traje_orbital", "Textures/UI/Items/eq_t1_md_explorador"),
                ("arm_t2_couraca_safira", "Textures/UI/Items/eq_t2_hv_colosso"),
                ("arm_t3_exoplaca_quantica", "Textures/UI/Items/eq_t3_md_arconte"),
                ("arm_t4_manto_solar_anu", "Textures/UI/Items/eq_t4_hv_tita_solar"),
                ("arm_t5_veste_horizonte", "Textures/UI/Items/eq_t5_md_infinito"),
                ("arm_t6_regalia_primordial", "Textures/UI/Items/eq_t6_md_borboleta"),
            };

            foreach (var (itemId, expectedThumbPath) in expectedIconMappings)
            {
                var def = ItemCatalog.Get(itemId);
                Assert.IsNotNull(def, $"Item não encontrado no ItemCatalog: {itemId}");
                Assert.AreEqual(expectedThumbPath, def.ThumbnailResourcePath, $"ThumbnailResourcePath incorreto para {itemId}");
                Assert.IsNotNull(Resources.Load<Texture2D>(expectedThumbPath), $"Texture2D ausente em Resources: {expectedThumbPath}");
                Assert.IsNotNull(SplitCharacterModalPanel.ResolveItemIconTexture(itemId), $"ResolveItemIconTexture nulo para {itemId}");
            }

            // Garante que os fallbacks genéricos e colheitas antigas foram preservados na pasta
            foreach (string fallback in new[]
            {
                "Textures/UI/Items/eq_head_cocar_tech",
                "Textures/UI/Items/eq_forearm_bracer",
                "Textures/UI/Items/eq_leg_greaves",
                "Textures/UI/Items/eq_feet_boots",
                "Textures/UI/Items/eq_necklace_crystal",
                "Textures/UI/Items/eq_exoarmor",
                "Textures/UI/Items/crop_turnip",
                "Textures/UI/Items/crop_moonwheat",
                "Textures/UI/Items/crop_solarpepper",
                "Textures/UI/Items/crop_crystalberry"
            })
            {
                Assert.IsNotNull(Resources.Load<Texture2D>(fallback), $"Fallback obrigatório removido: {fallback}");
            }
        }
    }
}
