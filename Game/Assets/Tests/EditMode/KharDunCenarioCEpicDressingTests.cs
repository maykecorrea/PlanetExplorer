using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Presentation;
using UnityEngine;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Valida o catálogo épico AAA de Khar-Dûn Cenário C:
    /// 1) Diversidade real multi-biblioteca (>= 40 modelos únicos de Áurea-Nexo, Vael-Mora, Khar-Dûn, Ship/Hangar e Stage01Props);
    /// 2) Zero arquivos faltando em Resources;
    /// 3) Zero sobreposição com sockets críticos (Checkpoints, Mercador, Baús, Boss) e centro livre na Cidadela do Boss;
    /// 4) Revisão/limpeza de pedestais legados amontoados em Checkpoints e substituição dos pilares brancos dos portões do Boss;
    /// 5) Proteção contra paredes invisíveis via SolidWorldPropColliders (`CavernVisualOnly`).
    /// </summary>
    public class KharDunCenarioCEpicDressingTests
    {
        [Test]
        public void Catalog_PassesAllSpatialClearance_AntiRepetition_AndDiversityRules()
        {
            var grid = KharDunCenarioCGridData.Build();
            var issues = KharDunCenarioCEpicDressingCatalog.ValidateCatalog(grid);
            Assert.IsEmpty(issues, "Violações de layout no catálogo épico do Cenário C:\n" + string.Join("\n", issues));

            var props = KharDunCenarioCEpicDressingCatalog.BuildAllProps();
            Assert.GreaterOrEqual(props.Count, 100, "Cenário C 5× deve ter cobertura rica nas 6 zonas.");

            var distinctAssets = new HashSet<string>(props.Select(p => p.ResourcePath), StringComparer.OrdinalIgnoreCase);
            Assert.GreaterOrEqual(distinctAssets.Count, 40, $"Esperado >= 40 modelos 3D únicos, obtido {distinctAssets.Count}.");

            // Deve cobrir TODAS as 6 zonas e TODAS as 6 bibliotecas de assets (Cidade, Ruínas, Forja/Hangar, Caverna, Flora)
            foreach (KharDunCenarioCEpicZone zone in Enum.GetValues(typeof(KharDunCenarioCEpicZone)))
                Assert.IsTrue(props.Any(p => p.Zone == zone), $"Zona '{zone}' sem props no catálogo.");

            foreach (KharDunCenarioCAssetLibrary lib in Enum.GetValues(typeof(KharDunCenarioCAssetLibrary)))
                Assert.IsTrue(props.Any(p => p.Library == lib), $"Biblioteca '{lib}' não aproveitada no catálogo.");
        }

        [Test]
        public void Catalog_EveryReferenced3DModel_AndBossGatePylon_LoadsFromResources()
        {
            var props = KharDunCenarioCEpicDressingCatalog.BuildAllProps();
            var checkedPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var p in props)
            {
                if (!checkedPaths.Add(p.ResourcePath)) continue;
                var loaded = Resources.Load<GameObject>(p.ResourcePath);
                Assert.NotNull(loaded, $"Modelo 3D ausente em Resources: '{p.ResourcePath}' (prop '{p.Id}')");
            }

            for (int g = 0; g < KharDunCenarioCGridData.BossArenaGateCount; g++)
            {
                KharDunCenarioCEpicDressingCatalog.GetBossGatePylonSpec(g, out string path, out _, out float h, out _);
                Assert.IsFalse(path.IndexOf("prop_crystal_pedestal", StringComparison.OrdinalIgnoreCase) >= 0,
                    $"Portão {g} não pode mais usar o antigo prop_crystal_pedestal branco sem textura.");
                Assert.Greater(h, 3.0f);
                Assert.NotNull(Resources.Load<GameObject>(path), $"Modelo de pilar do portão {g} ausente: '{path}'");
            }
        }

        [Test]
        public void LegacyBakedCleanup_RetiresDuplicatePedestalsNearCheckpoints_AndKeepsInteractablesSafe()
        {
            var grid = KharDunCenarioCGridData.Build();
            var cpKoor = grid.FindSocket("Socket_Checkpoint_CidadeKoor");
            Assert.NotNull(cpKoor);
            float cx = KharDunCenarioCGridData.GridToWorldX(cpKoor.GridX);
            float cz = KharDunCenarioCGridData.GridToWorldZ(cpKoor.GridY);

            Assert.IsTrue(KharDunCenarioCEpicDressingCatalog.ShouldRetireLegacyBakedProp("prop_crystal_pedestal", cx, cz, grid),
                "Pedestal assado colado no Checkpoint da Cidade do Koor deve ser aposentado.");
            Assert.IsTrue(KharDunCenarioCEpicDressingCatalog.ShouldRetireLegacyBakedProp("prop_crystal_cluster", cx + 1.2f, cz + 2.5f, grid),
                "Cluster legado colado no Checkpoint deve ser aposentado.");

            // Interagíveis e marcos legítimos NUNCA podem ser aposentados (trava InteractableVisualGuard!)
            Assert.IsFalse(KharDunCenarioCEpicDressingCatalog.ShouldRetireLegacyBakedProp("npc_koor_dwarf_merchant", cx, cz, grid));
            Assert.IsFalse(KharDunCenarioCEpicDressingCatalog.ShouldRetireLegacyBakedProp("treasure_chest_anu", cx, cz, grid));
            Assert.IsFalse(KharDunCenarioCEpicDressingCatalog.ShouldRetireLegacyBakedProp("camp_shelter_khardun", cx, cz, grid));
            Assert.IsFalse(KharDunCenarioCEpicDressingCatalog.ShouldRetireLegacyBakedProp("cave_entrance_arch_khardun", cx, cz, grid));
            Assert.IsFalse(KharDunCenarioCEpicDressingCatalog.ShouldRetireLegacyBakedProp("PD_CheckpointMonolith", cx, cz, grid));
        }

        [Test]
        public void VisualOnlyDressingContainer_IsExcludedFromSolidWorldPropColliders()
        {
            Assert.IsTrue(
                SolidWorldPropColliders.IsExcludedSubtreeName(KharDunCenarioCExpansionBuilder.VisualOnlyDressingRootName),
                "Contêiner decorativo do Cenário C deve ser ignorado pelo SolidWorldPropColliders (colisão sob medida é aplicada pelo builder).");
            Assert.IsTrue(
                SolidWorldPropColliders.IsExcludedSubtreeName("GatePylons_CavernVisualOnly"),
                "Contêiner visual dos pilares dos portões do Boss não deve receber BoxCollider cego bloqueando o portão.");
        }

        [Test]
        public void LakesideMushroomPlantation_CoversMultipleLagoons_AndSmartSolidCollidersBlockPropsWithoutBlockingArchesOrFlora()
        {
            var props = KharDunCenarioCEpicDressingCatalog.BuildAllProps();
            int mushroomCount = props.Count(p =>
                p.ResourcePath.IndexOf("mushroom", StringComparison.OrdinalIgnoreCase) >= 0);
            Assert.GreaterOrEqual(mushroomCount, 28,
                $"Esperado plantaçãozinha rica de cogumelos ao redor das lagoas (>= 28), encontrado {mushroomCount}.");

            // 1) Item sólido (ex.: Fonte Cristalina da Cidade do Koor) recebe CapsuleCollider sólido
            var fountain = GameObject.CreatePrimitive(PrimitiveType.Cube);
            fountain.transform.localScale = new Vector3(2.4f, 2.8f, 2.4f);
            // 2) Edifício/balcão sólido recebe BoxCollider orientado
            var stall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            stall.transform.localScale = new Vector3(3.0f, 3.2f, 2.2f);
            // 3) Arco de passagem (OverheadArch) recebe EXATAMENTE 2 BoxColliders laterais (vão central livre!)
            var arch = GameObject.CreatePrimitive(PrimitiveType.Cube);
            arch.transform.localScale = new Vector3(6.4f, 7.6f, 1.4f);
            // 4) Cogumelo/flor de margem e FloorInlay permanecem 100% andáveis (0 colliders)
            var mushroom = GameObject.CreatePrimitive(PrimitiveType.Cube);
            mushroom.transform.localScale = new Vector3(0.9f, 1.0f, 0.9f);
            var inlay = GameObject.CreatePrimitive(PrimitiveType.Cube);
            inlay.transform.localScale = new Vector3(3.2f, 0.14f, 3.2f);

            try
            {
                int fc = KharDunCenarioCExpansionBuilder.ApplySmartSolidPropCollider(
                    fountain, KharDunCenarioCPropRole.CityLandmark, "Models/AureaNexo/Props/prop_district_crystal_fountain");
                Assert.AreEqual(1, fc);
                Assert.IsNotNull(fountain.GetComponentInChildren<CapsuleCollider>(), "Fonte deve usar CapsuleCollider suave!");

                int sc = KharDunCenarioCExpansionBuilder.ApplySmartSolidPropCollider(
                    stall, KharDunCenarioCPropRole.CityLandmark, "Models/AureaNexo/Buildings/building_imperial_market_stall");
                Assert.AreEqual(1, sc);
                Assert.IsNotNull(stall.GetComponentInChildren<BoxCollider>(), "Banca/prédio deve usar BoxCollider sólido!");

                int ac = KharDunCenarioCExpansionBuilder.ApplySmartSolidPropCollider(
                    arch, KharDunCenarioCPropRole.OverheadArch, "Models/AureaNexo/Architecture/door_cosmic_portal_arch");
                Assert.AreEqual(2, ac, "Arco de passagem deve ter 2 colisores nas colunas laterais deixando o vão central livre!");

                int mc = KharDunCenarioCExpansionBuilder.ApplySmartSolidPropCollider(
                    mushroom, KharDunCenarioCPropRole.WaterMargin, "Models/Stage01Props/prop_mushroom_bio_01");
                Assert.AreEqual(0, mc, "Cogumelos de lagoa devem ser andáveis!");

                int ic = KharDunCenarioCExpansionBuilder.ApplySmartSolidPropCollider(
                    inlay, KharDunCenarioCPropRole.FloorInlay, "Models/AureaNexo/Architecture/arch_floor_star_inlay");
                Assert.AreEqual(0, ic, "Mosaico de piso deve ser andável!");

                var vfx = PlanetDiscover.Presentation.Vfx.CosmicPortalArchVfx.AttachIfNeeded(arch);
                Assert.IsNotNull(vfx);
                Assert.IsTrue(vfx.IsInitialized, "Portal cósmico deve inicializar vórtice animado!");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(fountain);
                UnityEngine.Object.DestroyImmediate(stall);
                UnityEngine.Object.DestroyImmediate(arch);
                UnityEngine.Object.DestroyImmediate(mushroom);
                UnityEngine.Object.DestroyImmediate(inlay);
            }
        }

        [Test]
        public void BridgesAndStairs_NeverHollowOverheadArch_AndSampleGroundYClimbsMultiStepStairs()
        {
            Assert.IsTrue(KharDunCenarioCEpicDressingCatalog.IsBridgeOrStairAssetPath("Models/VaelMora/Map/vm_marble_bridge"));
            Assert.IsTrue(KharDunCenarioCEpicDressingCatalog.IsBridgeOrStairAssetPath("Models/AureaNexo/Architecture/arch_bridge_ornate"));
            Assert.IsTrue(KharDunCenarioCEpicDressingCatalog.IsBridgeOrStairAssetPath("Models/KharDun/prop_stone_stairs"));
            Assert.IsTrue(KharDunCenarioCEpicDressingCatalog.IsBridgeOrStairAssetPath("Models/AureaNexo/Architecture/arch_stairs_grand"));
            Assert.IsTrue(KharDunCenarioCEpicDressingCatalog.IsBridgeOrStairAssetPath("Models/AureaNexo/Architecture/arch_ramp_gold_rail"));
            Assert.IsFalse(KharDunCenarioCEpicDressingCatalog.IsBridgeOrStairAssetPath("Models/AureaNexo/Architecture/arch_floor_bridge_grate"));
            Assert.IsFalse(KharDunCenarioCEpicDressingCatalog.IsBridgeOrStairAssetPath("Models/AureaNexo/Architecture/door_cosmic_portal_arch"));

            var props = KharDunCenarioCEpicDressingCatalog.BuildAllProps();
            Assert.IsFalse(props.Any(p => KharDunCenarioCEpicDressingCatalog.IsBridgeOrStairAssetPath(p.ResourcePath) && p.Role != KharDunCenarioCPropRole.FloorInlay),
                "Cenário C não pode posicionar pontes/escadas/rampas sobre pisos planos sem rampa/elevação.");

            var bridge = GameObject.CreatePrimitive(PrimitiveType.Cube);
            bridge.transform.localScale = new Vector3(10f, 3.0f, 20f);
            var step1 = GameObject.CreatePrimitive(PrimitiveType.Cube);
            var step2 = GameObject.CreatePrimitive(PrimitiveType.Cube);
            try
            {
                int added = KharDunCenarioCExpansionBuilder.ApplySmartSolidPropCollider(
                    bridge, KharDunCenarioCPropRole.OverheadArch, "Models/VaelMora/Map/vm_marble_bridge");
                Assert.AreEqual(1, added, "Ponte/escada não pode virar batentes ocos (PD_ArchSideJambs) — precisa de MeshCollider caminhável.");
                Assert.IsNull(bridge.transform.Find("PD_ArchSideJambs"));
                var deckMc = bridge.GetComponentInChildren<MeshCollider>();
                Assert.IsNotNull(deckMc);
                Assert.AreEqual(0, deckMc.gameObject.layer, "Deck caminhável deve ficar na layer 0 (Default), não WorldObstacle.");

                // Testa escada de 2 degraus reais acima do gridY=0 (0.50m e 1.00m) usando maxStepUp=0.60m
                step1.transform.position = new Vector3(500f, 0.25f, 500f);
                step1.transform.localScale = new Vector3(3f, 0.50f, 3f); // topo = 0.50m
                step2.transform.position = new Vector3(500f, 0.50f, 504f);
                step2.transform.localScale = new Vector3(3f, 1.00f, 3f); // topo = 1.00m
                Physics.SyncTransforms();

                float yStep1 = HeroRuntimeSpawnAndLocomotion.SampleGroundY(new Vector3(500f, 0f, 500f), 0f, null, null, 0.6f, 0f);
                Assert.AreEqual(0.50f, yStep1, 0.02f);

                // Sem currentY, o 2º degrau (1.00m > gridY + 0.60m) era rejeitado e afundava para 0!
                float yStep2WithAnchor = HeroRuntimeSpawnAndLocomotion.SampleGroundY(new Vector3(500f, 0.50f, 504f), 0f, null, null, 0.6f, yStep1);
                Assert.AreEqual(1.00f, yStep2WithAnchor, 0.02f, "Com currentY ancorado no 1º degrau, o ator deve subir suavemente ao 2º degrau.");

                // Ao sair da escada para o vazio, deve retornar ao fallbackY (0f) e nunca flutuar.
                float yOffStairs = HeroRuntimeSpawnAndLocomotion.SampleGroundY(new Vector3(520f, 1.00f, 520f), 0f, null, null, 0.6f, yStep2WithAnchor);
                Assert.AreEqual(0f, yOffStairs, 0.02f);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(bridge);
                UnityEngine.Object.DestroyImmediate(step1);
                UnityEngine.Object.DestroyImmediate(step2);
            }
        }

        [Test]
        public void CidadeKoor_EchoCenterArrowPillars_AreRemoved_WhilePreservingCatalogInvariants()
        {
            var props = KharDunCenarioCEpicDressingCatalog.BuildAllProps();
            Assert.IsFalse(props.Any(p => string.Equals(p.Id, "Z3_LightPillar_EchoCenterN", StringComparison.OrdinalIgnoreCase)),
                "Pilar com seta Z3_LightPillar_EchoCenterN foi removido a pedido do usuario.");
            Assert.IsFalse(props.Any(p => string.Equals(p.Id, "Z3_LightPillar_EchoCenterS", StringComparison.OrdinalIgnoreCase)),
                "Pilar com seta Z3_LightPillar_EchoCenterS foi removido a pedido do usuario.");

            Assert.GreaterOrEqual(props.Count, 100);
            var distinctAssets = new HashSet<string>(props.Select(p => p.ResourcePath), StringComparer.OrdinalIgnoreCase);
            Assert.GreaterOrEqual(distinctAssets.Count, 40);
            Assert.IsTrue(props.Any(p => p.Zone == KharDunCenarioCEpicZone.LoopsAndEchoHall));
            Assert.IsTrue(distinctAssets.Contains("Models/KharDun/cavern_light_pillar_4sides"));
        }
    }
}
