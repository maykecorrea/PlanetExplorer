using System.Linq;
using NUnit.Framework;
using PlanetDiscover.Backend;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Presentation.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Valida o sistema universal de visualização 3D de itens no hover e nos painéis do jogo:
    /// - Resolução automática de modelos 3D (existentes e futuros em Models/Items/&lt;id&gt;) com fallback 2D;
    /// - Órbita esférica livre 360°, visão por baixo (-88° / -68°), visão de topo, zoom e presets de iluminação;
    /// - Substituição automática da imagem 2D no Tooltip de Hover, mantendo a imagem 2D quando o item ainda não tem 3D.
    /// </summary>
    public class Item3DHoverInspectionTests
    {
        [TearDown]
        public void TearDown()
        {
            Item3DModelResolver.ClearCache();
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
        public void Resolver_FindsExisting3DWeapons_UsesProceduralMockForOtherCatalogItems_AndRejectsUnknownIds()
        {
            Item3DModelResolver.ClearCache();

            foreach (string id in new[] { "w2m_t1_machado_orbital", "w1m_t3_katana_prisma", "esc_t6_baluarte_eterno" })
            {
                Assert.IsTrue(Item3DModelResolver.TryResolve(id, out var resolved), $"Item 3D '{id}' deveria ser resolvido.");
                Assert.IsTrue(resolved.IsValid, id);
                Assert.IsTrue(resolved.HasRealAsset, id);
                Assert.IsFalse(resolved.IsProceduralMock, id);
                Assert.IsNotNull(resolved.Prefab, id);
                Assert.IsFalse(string.IsNullOrEmpty(resolved.AssetKey), id);
            }

            // Itens do catálogo sem arquivo FBX/GLB próprio agora usam Mock 3D procedural automaticamente!
            Assert.IsTrue(Item3DModelResolver.TryResolve("pot_heal", out var potResolved), "Todo item válido do catálogo deve resolver para 3D (real ou mock).");
            Assert.IsTrue(potResolved.IsValid);
            Assert.IsTrue(potResolved.IsProceduralMock, "Poção sem FBX próprio deve usar Mock 3D procedural.");
            Assert.AreEqual(Item3DMockShape.PotionFlask, potResolved.MockShape);
            Assert.IsFalse(Item3DModelResolver.HasReal3DAsset("pot_heal"));

            Assert.IsFalse(Item3DModelResolver.Has3DModel("item_inexistente_xyz_999"));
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
            Assert.AreEqual(Item3DInspectionStage.MinCamDistance, stage.CameraDistance, 0.01f);
            stage.AddZoomDelta(100f);
            Assert.AreEqual(Item3DInspectionStage.MaxCamDistance, stage.CameraDistance, 0.01f);

            // Presets de iluminação
            var p0 = stage.LightingPreset;
            stage.CycleLightingPreset();
            Assert.AreNotEqual(p0, stage.LightingPreset);

            // Liberação só desliga se o dono coincidir
            stage.ReleaseOwner("OutroDono");
            Assert.IsTrue(stage.IsStageVisible, "Outro dono não pode apagar o palco ativo.");
            stage.ReleaseOwner("TestOwner");
            Assert.IsFalse(stage.IsStageVisible, "Dono ativo ao liberar deve desativar o palco 3D.");
        }

        [Test]
        public void ViewportFactory_ReturnsInteractive3DElementForRealAndMockItems_AndNullForUnknown()
        {
            var opts = Item3DViewportOptions.CreateDefault("FactoryTestOwner", Color.cyan);
            opts.Interactive = false;
            opts.ShowCompactToolbar = true;

            var vp3d = Item3DViewportFactory.TryCreateInteractive3DViewport("w2m_t1_machado_orbital", opts);
            Assert.IsNotNull(vp3d, "Item com 3D deve gerar viewport 3D.");
            Assert.IsNotNull(vp3d.Q("item_3d_badge"));
            Assert.AreEqual(DisplayStyle.None, vp3d.Q("item_3d_studio_toolbar").style.display.value);
            Assert.AreEqual(DisplayStyle.Flex, vp3d.Q("item_3d_passive_hint_bar").style.display.value);

            // Simula fixar com ALT -> ativa modo interativo com barra de estúdio visível
            Item3DViewportFactory.SetViewportInteractive(vp3d, true);
            Assert.AreEqual(PickingMode.Position, vp3d.pickingMode);
            Assert.AreEqual(DisplayStyle.Flex, vp3d.Q("item_3d_studio_toolbar").style.display.value);
            Assert.AreEqual(DisplayStyle.None, vp3d.Q("item_3d_passive_hint_bar").style.display.value);

            // Item de catálogo sem FBX próprio gera viewport 3D com Mock procedural
            var vpMock = Item3DViewportFactory.TryCreateInteractive3DViewport("pot_heal", opts);
            Assert.IsNotNull(vpMock, "Poção do catálogo deve gerar viewport 3D usando Mock 3D.");
            Assert.IsTrue(Item3DInspectionStage.Instance.IsCurrentModelMock);

            var vpUnknown = Item3DViewportFactory.TryCreateInteractive3DViewport("item_inexistente_xyz_999", opts);
            Assert.IsNull(vpUnknown, "ID desconhecido fora do catálogo deve retornar null.");
        }

        [Test]
        public void HoverTooltip_Displays3DForAllItems_UsingRealModelOrProceduralMock()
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

                // 1. Item COM modelo 3D real -> viewport 3D ao vivo sem mock
                var axeDef = ItemCatalog.Get("w2m_t1_machado_orbital");
                Assert.IsNotNull(axeDef);
                modal.ShowHoverComparisonForItem(axeDef, 1, new Vector2(600f, 400f));
                var tip = modal.HoverCompareTooltipElement;
                Assert.IsTrue(modal.HoverTooltipHas3D, "Machado 3D deve ativar visualização 3D no hover.");
                Assert.IsFalse(Item3DInspectionStage.Instance.IsCurrentModelMock);
                Assert.IsNotNull(tip.Q("item_3d_viewport_root"));
                var artImg3D = tip.Q<Image>("hover_tooltip_art");
                Assert.IsNotNull(artImg3D);
                Assert.AreEqual(ScaleMode.ScaleToFit, artImg3D.scaleMode);
                Assert.AreSame(Item3DInspectionStage.Instance.StageTexture, artImg3D.image,
                    "Imagem do tooltip deve exibir a RenderTexture 3D ao vivo.");

                // 2. Item SEM arquivo FBX próprio -> também exibe viewport 3D ao vivo usando Mock 3D procedural!
                var potDef = ItemCatalog.Get("pot_heal_high");
                Assert.IsNotNull(potDef);
                modal.ShowHoverComparisonForItem(potDef, 2, new Vector2(600f, 400f));
                Assert.IsTrue(modal.HoverTooltipHas3D, "Poção sem FBX próprio deve usar Mock 3D no hover.");
                Assert.IsTrue(Item3DInspectionStage.Instance.IsCurrentModelMock);
                Assert.IsNotNull(tip.Q("item_3d_viewport_root"));
                Assert.IsTrue(Item3DInspectionStage.Instance.IsStageVisible);
                var artImgMock = tip.Q<Image>("hover_tooltip_art");
                Assert.IsNotNull(artImgMock);
                Assert.AreSame(Item3DInspectionStage.Instance.StageTexture, artImgMock.image);
            }
            finally
            {
                Object.DestroyImmediate(holder);
            }
        }
    }
}
