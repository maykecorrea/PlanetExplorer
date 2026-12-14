using System.Linq;
using NUnit.Framework;
using PlanetDiscover.Backend;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Presentation.Characters;
using PlanetDiscover.Presentation.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Valida o sistema universal de visualização 3D na UI e sua política estrita:
    /// - Somente Armas, Armaduras em geral e Pets possuem vitrine 3D na UI;
    /// - Anéis, Colares, Acessórios, Poções, Comidas e itens comuns usam exclusivamente 2D na UI;
    /// - Todos os 4 Pets vinculam suas texturas oficiais (<c>Textures/Pets/*_atlas</c>) no Estágio 3D e Binder PBR;
    /// - Vitrine 3D widescreen larga e baixa (sem inflar altura no Yoga) com USS AAA <c>UI/ItemTooltip3DShowcase</c>.
    /// </summary>
    public class Item3DHoverInspectionTests
    {
        [TearDown]
        public void TearDown()
        {
            Item3DModelResolver.ClearCache();
            EquipmentPbrMaterialBinder.ClearCache();
            if (Item3DFullInspectorModal.Instance != null)
                Object.DestroyImmediate(Item3DFullInspectorModal.Instance.gameObject);
            var stageHost = GameObject.Find("Item3DInspectionStage_Host");
            if (stageHost != null)
                Object.DestroyImmediate(stageHost);
            var stageRoot = GameObject.Find("Item3DInspectionStageRoot");
            if (stageRoot != null)
                Object.DestroyImmediate(stageRoot);
        }

        [Test]
        public void Resolver_FindsExisting3DWeaponsAndPets_KeepsWorldDrops3D_AndEnforcesStrictUi3DEligibility()
        {
            Item3DModelResolver.ClearCache();

            // Armas, Armaduras e Pets -> elegíveis para vitrine 3D na UI
            foreach (string id in new[]
            {
                "w2m_t1_machado_orbital", "w1m_t3_katana_prisma", "esc_t6_baluarte_eterno",
                "arm_t1_traje_orbital", "elm_t1_visor_tatico", "luv_t1_luvas_taticas",
                "cal_t1_calcas_reforcadas", "bot_t1_botas_campo",
                "pet_partoralemao", "pet_pug", "pet_roundrover", "pet_spacesgip"
            })
            {
                Assert.IsTrue(Item3DModelResolver.IsEligibleForUi3DPreview(id), $"Item '{id}' deve ser elegível para 3D na UI.");
                Assert.IsTrue(Item3DModelResolver.HasUi3DPreview(id), $"Item '{id}' deve ter preview 3D na UI.");
            }

            foreach (string id in new[] { "w2m_t1_machado_orbital", "w1m_t3_katana_prisma", "esc_t6_baluarte_eterno", "pet_spacesgip" })
            {
                Assert.IsTrue(Item3DModelResolver.TryResolve(id, out var resolved), $"Item 3D '{id}' deveria ser resolvido.");
                Assert.IsTrue(resolved.IsValid, id);
                Assert.IsTrue(resolved.HasRealAsset, id);
                Assert.IsFalse(resolved.IsProceduralMock, id);
                Assert.IsNotNull(resolved.Prefab, id);
                Assert.IsFalse(string.IsNullOrEmpty(resolved.AssetKey), id);
            }

            // Anéis, Colares, Relíquias, Poções, Comidas e Itens Comuns -> BLOQUEADOS de 3D na UI (somente 2D!)
            foreach (string blockedId in new[]
            {
                "ane_t1_anel_estelar", "col_t1_colar_solar", "pot_heal", "pot_heal_high",
                "food_travel_ration", "res_metals", "seed_turnip", "relic_cristal_genese_viva"
            })
            {
                Assert.IsFalse(Item3DModelResolver.IsEligibleForUi3DPreview(blockedId),
                    $"Item '{blockedId}' NÃO deve exibir 3D na UI (somente armas, armaduras e pets).");
                Assert.IsFalse(Item3DModelResolver.HasUi3DPreview(blockedId), blockedId);
            }

            // Drops físicos no mundo continuam resolvendo para 3D (real ou mock) via TryResolve
            Assert.IsTrue(Item3DModelResolver.TryResolve("pot_heal", out var potResolved), "Drop no mundo de poção continua resolvendo 3D.");
            Assert.IsTrue(potResolved.IsValid);
            Assert.IsTrue(potResolved.IsProceduralMock);
            Assert.AreEqual(Item3DMockShape.PotionFlask, potResolved.MockShape);
            Assert.IsFalse(Item3DModelResolver.HasReal3DAsset("pot_heal"));

            Assert.IsFalse(Item3DModelResolver.Has3DModel("item_inexistente_xyz_999"));
        }

        [Test]
        public void AllPets_BindRealAtlasTextures_InBothMaterialBinderAndInspectionStage()
        {
            var stage = Item3DInspectionStage.Instance;
            foreach (string petId in new[] { "pet_partoralemao", "pet_pug", "pet_roundrover", "pet_spacesgip" })
            {
                var def = ItemCatalog.Get(petId);
                Assert.IsNotNull(def, petId);
                Assert.IsTrue(EquipmentPbrMaterialBinder.TryResolvePetAtlas(def.ResourceModelPath, out var atlas, out _, out _),
                    $"Atlas de textura do pet '{petId}' deve existir em Resources/Textures/Pets/.");
                Assert.IsNotNull(atlas, petId);

                var sharedMat = EquipmentPbrMaterialBinder.TryGetSharedPbrMaterial(def.ResourceModelPath);
                Assert.IsNotNull(sharedMat, $"Material PBR compartilhado do pet '{petId}' deve ser criado.");
                Texture sharedBase = sharedMat.HasProperty("_BaseMap") ? sharedMat.GetTexture("_BaseMap") : sharedMat.mainTexture;
                Assert.AreSame(atlas, sharedBase, $"Material compartilhado de '{petId}' deve usar o atlas oficial.");

                Assert.IsTrue(stage.TryShowItem(def, "PetTexTest"), $"Pet '{petId}' deve aparecer no palco 3D.");
                Assert.IsNotNull(stage.CurrentModelObject, petId);
                var renderers = stage.CurrentModelObject.GetComponentsInChildren<Renderer>(true);
                Assert.Greater(renderers.Length, 0, petId);
                foreach (var r in renderers)
                {
                    if (r is ParticleSystemRenderer || r is TrailRenderer) continue;
                    var mats = r.sharedMaterials;
                    Assert.IsNotNull(mats, petId);
                    Assert.Greater(mats.Length, 0, petId);
                    foreach (var m in mats)
                    {
                        Assert.IsNotNull(m, $"{petId}: slot de material nulo em {r.name}");
                        Texture bound = m.HasProperty("_BaseMap") ? m.GetTexture("_BaseMap") : m.mainTexture;
                        Assert.AreSame(atlas, bound, $"{petId}: renderer '{r.name}' deve exibir o atlas colorido (nunca branco sem textura).");
                    }
                }
            }
            stage.ReleaseOwner("PetTexTest");
        }

        [Test]
        public void Resolver_BuildsDropInCandidatePaths_IncludingAsciiFallbackForAccentedIds()
        {
            var accentedDef = ItemCatalog.Get("elm_t2_elmo_prismático");
            var paths = Item3DModelResolver.BuildCandidatePaths(accentedDef, "elm_t2_elmo_prismático");

            Assert.IsTrue(paths.Contains("Models/Items/elm_t2_elmo_prismático"));
            Assert.IsTrue(paths.Contains("Models/Items/elm_t2_elmo_prismatico"),
                "IDs com acento devem incluir fallback ASCII sem acento em Models/Items/.");
            Assert.IsTrue(paths.Contains("Models/Equipment/elm_t2_elmo_prismatico"));

            var potPaths = Item3DModelResolver.BuildCandidatePaths(ItemCatalog.Get("pot_heal"), "pot_heal");
            Assert.AreEqual("Models/Items/pot_heal", potPaths[0],
                "Sem ResourceModelPath, a pasta prioritária para novos modelos 3D é Models/Items/<id>.");
            Assert.IsTrue(potPaths.Contains("Models/Consumables/pot_heal"));
        }

        [Test]
        public void InspectionStage_SupportsFull360Orbit_UndersideView_TopView_Zoom_AndLightingPresets()
        {
            var stage = Item3DInspectionStage.Instance;
            Assert.IsTrue(stage.TryShowItem("w2m_t1_machado_orbital", "TestOwner"));
            Assert.IsTrue(stage.IsStageVisible);
            Assert.IsNotNull(stage.StageTexture);
            Assert.Greater(stage.StageTexture.width, stage.StageTexture.height,
                "RenderTexture do estúdio 3D deve ser widescreen para acompanhar a vitrine larga/compacta.");
            Assert.IsNotNull(stage.CurrentModelObject);

            // Girar 360° e inclinar até o limite inferior (-88°) para ver perfeitamente por baixo
            float startYaw = stage.YawDegrees;
            stage.AddOrbitDelta(720f, -500f);
            Assert.Less(stage.YawDegrees, startYaw - 300f, "Yaw deve girar livremente em 360°.");
            Assert.AreEqual(Item3DInspectionStage.MinPitchDegrees, stage.PitchDegrees, 0.01f,
                "Pitch deve alcançar -88° para inspeção total por baixo.");

            // Botão "Ver Por Baixo" alterna -68° <-> ângulo padrão
            stage.ResetOrbit(immediate: true);
            stage.ToggleUndersideView();
            Assert.AreEqual(Item3DInspectionStage.UndersidePitchDegrees, stage.PitchDegrees, 0.01f);
            stage.ToggleUndersideView();
            Assert.AreEqual(Item3DInspectionStage.DefaultPitchDegrees, stage.PitchDegrees, 0.01f);

            // Visão de topo
            stage.SnapToTopView();
            Assert.AreEqual(Item3DInspectionStage.TopViewPitchDegrees, stage.PitchDegrees, 0.01f);

            // Zoom clamp
            stage.AddZoomDelta(-100f);
            Assert.AreEqual(stage.MinCameraDistance, stage.CameraDistance, 0.01f);
            Assert.Less(stage.MinCameraDistance, stage.FitDistance);
            stage.AddZoomDelta(100f);
            Assert.AreEqual(stage.MaxCameraDistance, stage.CameraDistance, 0.01f);
            Assert.Greater(stage.MaxCameraDistance, stage.FitDistance);

            // Presets de iluminação
            var p0 = stage.LightingPreset;
            stage.CycleLightingPreset();
            Assert.AreNotEqual(p0, stage.LightingPreset);

            // Itens não-elegíveis (poção, anel, comida) não podem abrir no palco 3D da UI
            Assert.IsFalse(stage.TryShowItem("pot_heal", "TestOwner"));
            Assert.IsFalse(stage.TryShowItem("ane_t1_anel_estelar", "TestOwner"));
            Assert.IsFalse(stage.TryShowItem("food_travel_ration", "TestOwner"));

            // Liberação só desliga se o dono coincidir
            stage.ReleaseOwner("OutroDono");
            Assert.IsTrue(stage.IsStageVisible, "Outro dono não pode apagar o palco ativo.");
            stage.ReleaseOwner("TestOwner");
            Assert.IsFalse(stage.IsStageVisible, "Dono ativo ao liberar deve desativar o palco 3D.");
        }

        [Test]
        public void ViewportFactory_ReturnsInteractive3DOnlyForWeaponsArmorPets_AndNullForJewelryPotionsFoodCommon()
        {
            Assert.IsNotNull(Resources.Load<StyleSheet>("UI/ItemTooltip3DShowcase"),
                "Folha de estilo AAA UI/ItemTooltip3DShowcase.uss deve carregar via Resources.");

            var opts = Item3DViewportOptions.CreateDefault("FactoryTestOwner", Color.cyan);
            opts.Interactive = false;
            opts.ShowCompactToolbar = true;

            var vp3d = Item3DViewportFactory.TryCreateInteractive3DViewport("w2m_t1_machado_orbital", opts);
            Assert.IsNotNull(vp3d, "Arma com 3D deve gerar viewport 3D.");
            Assert.IsNotNull(vp3d.Q("item_3d_badge"));
            var fillLayer = vp3d.Q("item_3d_stage_fill");
            Assert.IsNotNull(fillLayer, "Camada absoluta de preenchimento do RenderTexture deve existir para não inflar altura no Yoga.");
            Assert.AreEqual(Position.Absolute, fillLayer.style.position.value);
            Assert.AreEqual(DisplayStyle.None, vp3d.Q("item_3d_studio_toolbar").style.display.value);
            Assert.AreEqual(DisplayStyle.Flex, vp3d.Q("item_3d_passive_hint_bar").style.display.value);

            // Simula fixar com ALT -> ativa modo interativo com barra de estúdio visível
            Item3DViewportFactory.SetViewportInteractive(vp3d, true);
            Assert.AreEqual(PickingMode.Position, vp3d.pickingMode);
            Assert.AreEqual(DisplayStyle.Flex, vp3d.Q("item_3d_studio_toolbar").style.display.value);
            Assert.AreEqual(DisplayStyle.None, vp3d.Q("item_3d_passive_hint_bar").style.display.value);

            // Pet gera viewport 3D
            var vpPet = Item3DViewportFactory.TryCreateInteractive3DViewport("pet_spacesgip", opts);
            Assert.IsNotNull(vpPet, "Pet deve gerar viewport 3D.");

            // Poções, Comidas, Anéis, Colares e Materiais retornam null (mantêm 2D na UI!)
            foreach (string id in new[] { "pot_heal", "food_travel_ration", "ane_t1_anel_estelar", "col_t1_colar_solar", "res_metals", "item_inexistente_xyz_999" })
                Assert.IsNull(Item3DViewportFactory.TryCreateInteractive3DViewport(id, opts), $"'{id}' não deve abrir viewport 3D na UI.");
        }

        [Test]
        public void HoverTooltip_DisplaysWideCompact3DForWeaponsArmorPets_AndClean2DForRingsNecklacesPotionsCommon()
        {
            var holder = new GameObject("Hover3DTooltipTestHost");
            try
            {
                var session = new GameSession(9401);
                session.ConfigureNewGameHero("Kael", false, CharacterPortraitCatalog.DefaultMalePortraitId);
                var ui = holder.AddComponent<UIThemeAndPanelManager>();
                ui.EnsureInitialized();
                var modal = holder.AddComponent<SplitCharacterModalPanel>();
                modal.Initialize(ui, starterUnit: session.PlayerSquad[0], inventory: session.Inventory, medicalBackpack: session.MedicalBackpack);
                modal.Open(CharacterModalTab.Inventory);

                // 1. Arma e Pet -> viewport 3D ao vivo, largo (>= 340px) e altura widescreen compacta (< largura!)
                foreach (string id3D in new[] { "w2m_t1_machado_orbital", "pet_spacesgip" })
                {
                    var def3D = ItemCatalog.Get(id3D);
                    Assert.IsNotNull(def3D, id3D);
                    modal.ShowHoverComparisonForItem(def3D, 1, new Vector2(600f, 400f));
                    var tip = modal.HoverCompareTooltipElement;
                    Assert.IsTrue(modal.HoverTooltipHas3D, $"{id3D} deve ativar visualização 3D no hover.");
                    Assert.IsFalse(Item3DInspectionStage.Instance.IsCurrentModelMock, id3D);
                    Assert.IsNotNull(tip.Q("item_3d_viewport_root"), id3D);

                    var artCol = tip.Q("hover_tooltip_art_col");
                    Assert.GreaterOrEqual(artCol.style.width.value.value, 340f, $"{id3D}: coluna 3D deve ser larga.");
                    Assert.Less(artCol.style.minHeight.value.value, artCol.style.width.value.value * 0.78f,
                        $"{id3D}: altura mínima da vitrine 3D deve ser mais baixa que a largura (proporção widescreen harmonizada).");

                    var artImg3D = tip.Q<Image>("hover_tooltip_art");
                    Assert.IsNotNull(artImg3D, id3D);
                    Assert.AreEqual(ScaleMode.ScaleToFit, artImg3D.scaleMode);
                    Assert.AreSame(Item3DInspectionStage.Instance.StageTexture, artImg3D.image,
                        $"{id3D}: imagem do tooltip deve exibir a RenderTexture 3D ao vivo.");
                }

                // 2. Anel, Colar, Poção e Comida -> SOMENTE arte 2D (sem 3D no hover!)
                foreach (string id2D in new[] { "ane_t1_anel_estelar", "col_t1_colar_solar", "pot_heal_high", "food_travel_ration" })
                {
                    var def2D = ItemCatalog.Get(id2D);
                    Assert.IsNotNull(def2D, id2D);
                    modal.ShowHoverComparisonForItem(def2D, 2, new Vector2(600f, 400f));
                    var tip = modal.HoverCompareTooltipElement;
                    Assert.IsFalse(modal.HoverTooltipHas3D, $"{id2D} NÃO deve abrir 3D no hover.");
                    Assert.IsNull(tip.Q("item_3d_viewport_root"), $"{id2D} não deve conter viewport 3D.");
                    Assert.IsFalse(Item3DInspectionStage.Instance.IsStageVisible, "Palco 3D deve ser desligado ao passar o mouse em item 2D.");
                    var artImg2D = tip.Q<Image>("hover_tooltip_art");
                    Assert.IsNotNull(artImg2D, id2D);
                    Assert.AreNotSame(Item3DInspectionStage.Instance.StageTexture, artImg2D.image);
                }
            }
            finally
            {
                Object.DestroyImmediate(holder);
            }
        }
    }
}
