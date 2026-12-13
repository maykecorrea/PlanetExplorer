using System;
using System.Collections.Generic;
using NUnit.Framework;
using PlanetDiscover.Core.Characters;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Monsters;
using PlanetDiscover.Presentation;
using PlanetDiscover.Presentation.Characters;
using PlanetDiscover.Presentation.UI;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Valida ponta a ponta a integração dos 38 modelos 3D oficiais de equipamentos (42 itens do catálogo):
    /// 18 Armaduras Peitorais (+ 4 arm_t1..t4 compartilhando o mesmo 3D), 5 Botas, 5 Calças,
    /// 4 Capacetes/Coroas e todas as 6 Luvas (T1..T6).
    /// </summary>
    public sealed class Equipment38Pack3DIntegrationTests
    {
        private static readonly string[] All42BackedEquipmentItemIds =
        {
            // 18 Armaduras Peitorais (TieredGearAndJewelrySystem)
            "eq_t1_hv_bastiao", "eq_t1_md_explorador", "eq_t1_md_sentinela", "eq_t1_lt_espectro", "eq_t1_lt_arcano",
            "eq_t2_hv_colosso", "eq_t2_hv_aegis", "eq_t2_md_vanguarda", "eq_t2_md_cronos", "eq_t2_lt_plasma",
            "eq_t3_hv_basalto", "eq_t3_md_arconte", "eq_t3_md_horizonte", "eq_t3_lt_lamina_luz",
            "eq_t4_hv_tita_solar", "eq_t4_md_equilibrio", "eq_t4_lt_eclipse", "eq_t4_lt_supernova",
            // 4 Armaduras SixTier compartilhando os 3D correspondentes
            "arm_t1_traje_orbital", "arm_t2_couraca_safira", "arm_t3_exoplaca_quantica", "arm_t4_manto_solar_anu",
            // 5 Botas
            "bot_t1_grevas_campo", "bot_t2_botas_cineticas", "bot_t4_passos_estrela",
            "bot_t5_botas_taquion", "bot_t6_botas_van_helsing_anu",
            // 5 Calças
            "cal_t1_calcas_colono", "cal_t2_grevas_obsidiana", "cal_t4_grevas_guardiao",
            "cal_t5_calcas_constelacao", "cal_t6_calcas_soberano_anu",
            // 4 Capacetes / Coroas
            "elm_t2_elmo_prismático", "elm_t3_diadema_astral", "elm_t4_coroa_estelar", "elm_t5_mascara_singularidade",
            // 6 Luvas (100% T1..T6)
            "luv_t1_luvas_taticas", "luv_t2_manoplas_titanio", "luv_t3_luvas_conduite",
            "luv_t4_manoplas_ouro_solar", "luv_t5_luvas_arquiteto", "luv_t6_manoplas_chi_primordial"
        };

        [TearDown]
        public void TearDown()
        {
            Item3DModelResolver.ClearCache();
            EquipmentPbrMaterialBinder.ClearCache();
            var mgr = WorldLootDropManager.FindForScene(SceneManager.GetActiveScene());
            if (mgr != null)
            {
                mgr.ClearAllDrops();
                UnityEngine.Object.DestroyImmediate(mgr.gameObject);
            }
        }

        [Test]
        public void All42EquipmentItems_ResolveAsReal3DAssets_WithDisplayAndGenderedSkinnedFbx_And2DThumbnails()
        {
            Item3DModelResolver.ClearCache();

            foreach (string id in All42BackedEquipmentItemIds)
            {
                var def = ItemCatalog.Get(id);
                Assert.IsNotNull(def, $"Item '{id}' não registrado no ItemCatalog.");
                Assert.IsFalse(string.IsNullOrWhiteSpace(def.ResourceModelPath), $"'{id}' sem ResourceModelPath.");
                Assert.IsFalse(string.IsNullOrWhiteSpace(def.ArmorSetId), $"'{id}' sem ArmorSetId.");

                Assert.IsTrue(Item3DModelResolver.TryResolve(def, out var resolved), $"'{id}' falhou no Item3DModelResolver.");
                Assert.IsTrue(resolved.HasRealAsset, $"'{id}' caiu em mock 3D em vez do FBX real ({def.ResourceModelPath}).");
                Assert.IsFalse(resolved.IsProceduralMock, id);

                var malePrefab = Resources.Load<GameObject>(AvatarCoverageRules.ResolveGenderedModelPath(def.ResourceModelPath, AvatarGenderArchetype.Male));
                var femalePrefab = Resources.Load<GameObject>(AvatarCoverageRules.ResolveGenderedModelPath(def.ResourceModelPath, AvatarGenderArchetype.Female));
                Assert.IsNotNull(malePrefab, $"Falta variante masculina _M.fbx para '{id}' ({def.ResourceModelPath}_M).");
                Assert.IsNotNull(femalePrefab, $"Falta variante feminina _F.fbx para '{id}' ({def.ResourceModelPath}_F).");
                Assert.IsNotNull(malePrefab.GetComponentInChildren<SkinnedMeshRenderer>(true), $"'{id}_M' deve possuir SkinnedMeshRenderer.");
                Assert.IsNotNull(femalePrefab.GetComponentInChildren<SkinnedMeshRenderer>(true), $"'{id}_F' deve possuir SkinnedMeshRenderer.");

                string baseKey = EquipmentPbrMaterialBinder.ExtractBaseAssetKey(def.ResourceModelPath);
                if (!string.Equals(baseKey, "elm_t3_diadema_astral", StringComparison.OrdinalIgnoreCase))
                {
                    Assert.IsNotNull(Resources.Load<Texture2D>($"Textures/Equipment/{baseKey}_albedo"),
                        $"Falta textura PBR albedo 1K para '{baseKey}'.");
                }

                Assert.IsNotNull(Resources.Load<Texture2D>(def.ThumbnailResourcePath),
                    $"Falta miniatura 2D '{def.ThumbnailResourcePath}' para '{id}'.");
            }
        }

        [Test]
        public void Full5Piece3DEquipmentSet_MountsOnMaleAndFemaleAvatars_WithSingleAnimator_AndActivatesSetBonuses()
        {
            var malePrefab = Resources.Load<GameObject>("Models/Characters/Avatars/Avatar_M01");
            var femalePrefab = Resources.Load<GameObject>("Models/Characters/Avatars/Avatar_F01");
            Assert.IsNotNull(malePrefab);
            Assert.IsNotNull(femalePrefab);

            var unit = new CombatUnitState
            {
                UnitId = AvatarCustomizationData.AvatarLeaderUnitId,
                BodyPresetId = "M01",
                EquippedHeadpieceId = "elm_t4_coroa_estelar",
                EquippedArmorId = "eq_t4_hv_tita_solar",
                EquippedGlovesId = "luv_t4_manoplas_ouro_solar",
                EquippedLegShinKneeId = "cal_t4_grevas_guardiao",
                EquippedFeetId = "bot_t4_passos_estrela"
            };

            // Valida bônus de Set 5/5 completo
            var sets = ArmorSetEvaluator.EvaluateAllSets(unit);
            Assert.AreEqual(1, sets.Count);
            Assert.AreEqual(5, sets[0].EquippedPieces);
            Assert.IsTrue(sets[0].TwoPieceActive && sets[0].ThreePieceActive && sets[0].FivePieceActive);

            foreach (var pair in new[] { (malePrefab, AvatarGenderArchetype.Male), (femalePrefab, AvatarGenderArchetype.Female) })
            {
                var go = UnityEngine.Object.Instantiate(pair.Item1);
                try
                {
                    var assembler = go.AddComponent<ModularAvatarEquipmentAssembler>();
                    assembler.IndexSkeletonIfNeeded(force: true);
                    assembler.ApplyLoadout(unit, pair.Item2, force: true);

                    Assert.AreEqual(5, assembler.MountedSlotCount,
                        $"Todas as 5 peças 3D (Cabeça, Peitoral, Luvas, Calças, Botas) devem montar em {pair.Item2}.");
                    Assert.AreEqual(1, go.GetComponentsInChildren<Animator>(true).Length,
                        $"Trava inviolável: apenas 1 Animator mestre em {pair.Item2}.");
                    Assert.Greater(assembler.ActiveSoleThickness, 0.01f);
                    Assert.Greater(assembler.ActiveGloveOuterRadiusOffset, 0.01f);
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(go);
                }
            }
        }

        [Test]
        public void Dropped3DEquipmentInWorld_PassesInteractableVisualGuard_WithRealModels()
        {
            var mgr = WorldLootDropManager.EnsureForScene(SceneManager.GetActiveScene());
            var drops = new List<RolledDropResult>
            {
                new RolledDropResult { ItemId = "eq_t4_hv_tita_solar", Quantity = 1, RarityTier = EquipmentRarityTier.Legendary },
                new RolledDropResult { ItemId = "elm_t3_diadema_astral", Quantity = 1, RarityTier = EquipmentRarityTier.Epic },
                new RolledDropResult { ItemId = "bot_t6_botas_van_helsing_anu", Quantity = 1, RarityTier = EquipmentRarityTier.Unique },
                new RolledDropResult { ItemId = "cal_t5_calcas_constelacao", Quantity = 1, RarityTier = EquipmentRarityTier.UltraLegendary },
                new RolledDropResult { ItemId = "luv_t6_manoplas_chi_primordial", Quantity = 1, RarityTier = EquipmentRarityTier.Unique }
            };

            var spawned = mgr.SpawnMonsterLootDrops(Vector3.zero, sobAmount: 0, itemDrops: drops);
            Assert.AreEqual(5, spawned.Count);

            for (int i = 0; i < spawned.Count; i++)
            {
                var d = spawned[i];
                Assert.IsFalse(d.UsedProceduralMock, $"Drop '{d.ItemId}' deve usar o FBX real, não mock.");
                var guard = InteractableVisualGuard.CheckOwnVisual(d.gameObject, requireActive: false);
                Assert.IsTrue(guard.Ok, $"Drop '{d.ItemId}' falhou no InteractableVisualGuard: {guard.Reason}");
            }
        }
    }
}
