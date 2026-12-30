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

        [Test]
        public void RelocatedProps_Z4Z5Z6_ClearSocketsBroodAndMainCorridors()
        {
            var grid = KharDunCenarioCGridData.Build();
            var props = KharDunCenarioCEpicDressingCatalog.BuildAllProps();
            var byId = props.ToDictionary(p => p.Id, StringComparer.Ordinal);

            string[] relocatedIds =
            {
                "Z5_Tech_BrassTelescopeN",
                "Z6_Vestibule_LanternCageNE",
                "Z6_Vestibule_LanternCageSE",
                "Z6_Drive_AltarDaisVestibule",
                "Z6_Drive_AmphoraVestibule",
                "Z5_Avenue_SwordRockS",
                "Z4_Pillar_IslandSE",
                "Z5_Tech_HoloPillarChamber",
                "Z5_Drive_CrystalIrid"
            };

            foreach (string id in relocatedIds)
            {
                Assert.IsTrue(byId.TryGetValue(id, out var spec), $"Missing relocated prop '{id}'.");
                Assert.AreNotEqual(KharDunCenarioCPropRole.FloorInlay, spec.Role,
                    $"Relocated prop '{id}' must not be downgraded to FloorInlay.");

                int gx = (int)Math.Round(spec.GridX);
                int gy = (int)Math.Round(spec.GridY);
                Assert.IsTrue(grid.InBounds(gx, gy) && grid.Walkable[gx, gy],
                    $"Relocated prop '{id}' at ({spec.GridX:F2},{spec.GridY:F2}) must rest on walkable ground.");
                Assert.Greater(grid.ElevationSteps[gx, gy], 0,
                    $"Relocated prop '{id}' must rest on dry ground (elev > 0), not submerged water.");

                Assert.IsTrue(
                    KharDunCenarioCEpicDressingCatalog.ComputePropFootprint(spec, out float hx, out float hz, out _),
                    $"Measured footprint missing for '{id}'.");

                float pWx = KharDunCenarioCGridData.GridToWorldX(spec.GridX);
                float pWz = KharDunCenarioCGridData.GridToWorldZ(spec.GridY);

                for (int s = 0; s < grid.Sockets.Count; s++)
                {
                    var sock = grid.Sockets[s];
                    if (sock == null) continue;
                    float sWx = KharDunCenarioCGridData.GridToWorldX(sock.GridX);
                    float sWz = KharDunCenarioCGridData.GridToWorldZ(sock.GridY);
                    float centerDist = (float)Math.Sqrt((pWx - sWx) * (pWx - sWx) + (pWz - sWz) * (pWz - sWz));
                    float minCenter = (sock.Category == KharDunCenarioCSocketCategory.Checkpoint
                                      || sock.Category == KharDunCenarioCSocketCategory.TreasureChest
                                      || sock.Category == KharDunCenarioCSocketCategory.FinalBoss
                                      || sock.Category == KharDunCenarioCSocketCategory.DwarfMerchantNpc)
                        ? KharDunCenarioCEpicDressingCatalog.CriticalSocketClearanceMeters
                        : KharDunCenarioCEpicDressingCatalog.DefaultSocketClearanceMeters;
                    Assert.GreaterOrEqual(centerDist, minCenter,
                        $"Relocated prop '{id}' too close to socket '{sock.Name}' ({centerDist:F2}m < {minCenter:F2}m).");

                    // Also ensure OBB footprint stays clear of actor capsule radius (0.44m) around every socket.
                    float obbGapToSocket = KharDunCenarioCEpicDressingCatalog.ComputeHorizontalObbGapMeters(
                        pWx, pWz, hx, hz, spec.YawDegrees,
                        sWx, sWz, 0.44f, 0.44f, 0f);
                    Assert.Greater(obbGapToSocket, 0.25f,
                        $"Relocated prop '{id}' OBB encroaches socket '{sock.Name}' (gap={obbGapToSocket:F2}m).");
                }
            }

            // Vestibule + Telescope props stay clear of Checkpoint_BossEntry and main E-W corridor (gy 33..38).
            var cpBossEntry = grid.FindSocket("Socket_Checkpoint_BossEntry");
            Assert.IsNotNull(cpBossEntry);
            float cpBossX = KharDunCenarioCGridData.GridToWorldX(cpBossEntry.GridX);
            float cpBossZ = KharDunCenarioCGridData.GridToWorldZ(cpBossEntry.GridY);
            foreach (string vestId in new[]
            {
                "Z5_Tech_BrassTelescopeN",
                "Z6_Vestibule_LanternCageNE",
                "Z6_Vestibule_LanternCageSE",
                "Z6_Drive_AltarDaisVestibule",
                "Z6_Drive_AmphoraVestibule"
            })
            {
                var p = byId[vestId];
                float distToCp = DistanceWorld(p.GridX, p.GridY, cpBossX, cpBossZ);
                Assert.GreaterOrEqual(distToCp, 5.0f,
                    $"Prop '{vestId}' must leave generous clearance around Socket_Checkpoint_BossEntry ({distToCp:F2}m).");
                Assert.IsTrue(p.GridY < 33.0f || p.GridY > 38.0f,
                    $"Prop '{vestId}' must stay outside main E-W transit lane gy=33..38 (got gy={p.GridY:F2}).");
            }

            // Telescope and LanternCageNE preserve Print 1 pair separation.
            var tele = byId["Z5_Tech_BrassTelescopeN"];
            var cageNe = byId["Z6_Vestibule_LanternCageNE"];
            KharDunCenarioCEpicDressingCatalog.ComputePropFootprint(tele, out float thx, out float thz, out _);
            KharDunCenarioCEpicDressingCatalog.ComputePropFootprint(cageNe, out float chx, out float chz, out _);
            float teleCageGap = KharDunCenarioCEpicDressingCatalog.ComputeHorizontalObbGapMeters(
                KharDunCenarioCGridData.GridToWorldX(tele.GridX), KharDunCenarioCGridData.GridToWorldZ(tele.GridY), thx, thz, tele.YawDegrees,
                KharDunCenarioCGridData.GridToWorldX(cageNe.GridX), KharDunCenarioCGridData.GridToWorldZ(cageNe.GridY), chx, chz, cageNe.YawDegrees);
            Assert.GreaterOrEqual(teleCageGap, 1.50f);

            // Z5_Avenue_SwordRockS stays clear of Alpha Beetle center platform and all 23 brood sockets.
            var swordS = byId["Z5_Avenue_SwordRockS"];
            Assert.Greater(swordS.GridY, 44.5f,
                $"Z5_Avenue_SwordRockS must sit at south perimeter outside central arena (gy={swordS.GridY:F2}).");
            KharDunCenarioCEpicDressingCatalog.ComputePropFootprint(swordS, out float swhx, out float swhz, out _);
            float swx = KharDunCenarioCGridData.GridToWorldX(swordS.GridX);
            float swz = KharDunCenarioCGridData.GridToWorldZ(swordS.GridY);
            int broodChecked = 0;
            for (int i = 0; i < grid.Sockets.Count; i++)
            {
                var sock = grid.Sockets[i];
                if (sock == null || !PlanetDiscover.Core.Monsters.KharDunCrabRules.IsCrystalBeetleBroodSocketOrSpecies(sock.Name))
                    continue;
                broodChecked++;
                float bx = KharDunCenarioCGridData.GridToWorldX(sock.GridX);
                float bz = KharDunCenarioCGridData.GridToWorldZ(sock.GridY);
                float broodGap = KharDunCenarioCEpicDressingCatalog.ComputeHorizontalObbGapMeters(
                    swx, swz, swhx, swhz, swordS.YawDegrees,
                    bx, bz, 0.44f, 0.44f, 0f);
                Assert.GreaterOrEqual(broodGap, 1.20f,
                    $"Z5_Avenue_SwordRockS too close to '{sock.Name}' (obbGap={broodGap:F2}m).");
            }
            Assert.AreEqual(PlanetDiscover.Core.Monsters.KharDunCrabRules.CrystalBeetleBroodCount, broodChecked);

            // Z4_Pillar_IslandSE clears Checkpoint_SalaoAguas and E9 center.
            var pillarSe = byId["Z4_Pillar_IslandSE"];
            var cpSalao = grid.FindSocket("Socket_Checkpoint_SalaoAguas");
            Assert.IsNotNull(cpSalao);
            float cpSalaoDist = DistanceWorld(
                pillarSe.GridX, pillarSe.GridY,
                KharDunCenarioCGridData.GridToWorldX(cpSalao.GridX),
                KharDunCenarioCGridData.GridToWorldZ(cpSalao.GridY));
            Assert.GreaterOrEqual(cpSalaoDist, 3.50f,
                $"Z4_Pillar_IslandSE must clear Socket_Checkpoint_SalaoAguas ({cpSalaoDist:F2}m).");

            // Z5_Tech_HoloPillarChamber and Z5_Drive_CrystalIrid clear Crystal Chamber east mouth (gx 65..70, gy 33..39) and main corridor.
            var holo = byId["Z5_Tech_HoloPillarChamber"];
            var irid = byId["Z5_Drive_CrystalIrid"];
            Assert.IsTrue(holo.GridX < 64.0f && holo.GridY < 33.0f,
                $"Z5_Tech_HoloPillarChamber must clear east mouth and main lane (got {holo.GridX:F1},{holo.GridY:F1}).");
            Assert.IsTrue(irid.GridX < 64.0f && irid.GridY > 39.0f,
                $"Z5_Drive_CrystalIrid must clear east mouth and main lane (got {irid.GridX:F1},{irid.GridY:F1}).");
        }

        [Test]
        public void ElongatedTechProps_TelescopeAndHoloPillar_ProduceFittedBoxCollider_NotCapsule()
        {
            Assert.IsTrue(KharDunCenarioCEpicDressingCatalog.TryGetMeasuredModelSize(
                "Models/AureaNexo/Tech/tech_astral_brass_telescope", out float tx, out float ty, out float tz));
            Assert.IsTrue(KharDunCenarioCEpicDressingCatalog.TryGetMeasuredModelSize(
                "Models/AureaNexo/Tech/tech_prismatic_exchange_holo_pillar", out float hx, out float hy, out float hz));

            float teleScale = 2.8f / ty;
            float holoScale = 3.6f / hy;

            var telescope = GameObject.CreatePrimitive(PrimitiveType.Cube);
            telescope.name = "Z5_Tech_BrassTelescopeN";
            telescope.transform.localScale = new Vector3(tx * teleScale, ty * teleScale, tz * teleScale);

            var holoPillar = GameObject.CreatePrimitive(PrimitiveType.Cube);
            holoPillar.name = "Z5_Tech_HoloPillarChamber";
            holoPillar.transform.localScale = new Vector3(hx * holoScale, hy * holoScale, hz * holoScale);

            var lantern = GameObject.CreatePrimitive(PrimitiveType.Cube);
            lantern.name = "Z6_Vestibule_LanternCageNE";
            lantern.transform.localScale = new Vector3(1.636f, 2.401f, 1.507f);

            try
            {
                int tc = KharDunCenarioCExpansionBuilder.ApplySmartSolidPropCollider(
                    telescope, KharDunCenarioCPropRole.WallPerimeter, "Models/AureaNexo/Tech/tech_astral_brass_telescope");
                Assert.AreEqual(1, tc);
                Transform teleColHost = telescope.transform.Find("PD_SolidPropCol");
                Assert.IsNotNull(teleColHost, "Elongated telescope must create PD_SolidPropCol child.");
                var teleBox = teleColHost.GetComponent<BoxCollider>();
                Assert.IsNotNull(teleBox, "Elongated tech_astral_brass_telescope (aspect > 1.28) must use BoxCollider.");
                Assert.IsNull(teleColHost.GetComponent<CapsuleCollider>(),
                    "Elongated tech_astral_brass_telescope must NOT use an oversized circular CapsuleCollider.");
                Assert.AreEqual(0.86f, teleBox.size.x, 0.02f);
                Assert.AreEqual(0.86f, teleBox.size.z, 0.02f);

                int hc = KharDunCenarioCExpansionBuilder.ApplySmartSolidPropCollider(
                    holoPillar, KharDunCenarioCPropRole.WallPerimeter, "Models/AureaNexo/Tech/tech_prismatic_exchange_holo_pillar");
                Assert.AreEqual(1, hc);
                Transform holoColHost = holoPillar.transform.Find("PD_SolidPropCol");
                Assert.IsNotNull(holoColHost, "Elongated holo pillar must create PD_SolidPropCol child.");
                var holoBox = holoColHost.GetComponent<BoxCollider>();
                Assert.IsNotNull(holoBox, "Elongated tech_prismatic_exchange_holo_pillar (aspect > 1.28) must use BoxCollider.");
                Assert.IsNull(holoColHost.GetComponent<CapsuleCollider>(),
                    "Elongated tech_prismatic_exchange_holo_pillar must NOT use an oversized circular CapsuleCollider.");
                Assert.AreEqual(0.86f, holoBox.size.x, 0.02f);
                Assert.AreEqual(0.86f, holoBox.size.z, 0.02f);

                // Symmetric circular asset (aspect <= 1.28) continues using CapsuleCollider.
                int lc = KharDunCenarioCExpansionBuilder.ApplySmartSolidPropCollider(
                    lantern, KharDunCenarioCPropRole.WallPerimeter, "Models/AureaNexo/Props/prop_crystal_lantern_cage");
                Assert.AreEqual(1, lc);
                Assert.IsNotNull(lantern.GetComponentInChildren<CapsuleCollider>(),
                    "Symmetric prop_crystal_lantern_cage should retain CapsuleCollider.");
                Assert.IsNull(lantern.GetComponentInChildren<BoxCollider>());
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(telescope);
                UnityEngine.Object.DestroyImmediate(holoPillar);
                UnityEngine.Object.DestroyImmediate(lantern);
            }
        }

        [Test]
        public void LegacyEnvF1BraseiroCidadeDoKoor_IsRetiredCleanly_WhileInteractablesStayActive()
        {
            string builderPath = ResolveExpansionBuilderPath();
            Assert.IsTrue(System.IO.File.Exists(builderPath), $"Missing builder script: {builderPath}");
            string src = System.IO.File.ReadAllText(builderPath);

            var cleanMethodMatch = System.Text.RegularExpressions.Regex.Match(
                src,
                @"private\s+void\s+ClearLegacyWesternBoundaryAndOldBoss\s*\([^)]*\)\s*\{(?<body>[\s\S]*?)\n\s{8}\}",
                System.Text.RegularExpressions.RegexOptions.CultureInvariant);
            Assert.IsTrue(cleanMethodMatch.Success, "ClearLegacyWesternBoundaryAndOldBoss method not found.");
            string methodBody = cleanMethodMatch.Groups["body"].Value;
            StringAssert.Contains("\"EnvF1_Braseiro_CidadeDoKoor\"", methodBody,
                "ClearLegacyWesternBoundaryAndOldBoss must explicitly retire EnvF1_Braseiro_CidadeDoKoor.");
            StringAssert.Contains("SetActive(false)", methodBody);
            StringAssert.Contains("RetiredLegacyPropCount++", methodBody);

            var props = KharDunCenarioCEpicDressingCatalog.BuildAllProps();
            Assert.IsTrue(props.Any(p => string.Equals(p.Id, "Z2_Drive_CentralFirePit", StringComparison.Ordinal)),
                "Clean replacement fire pit Z2_Drive_CentralFirePit must remain in Cidade do Koor.");
            Assert.IsFalse(props.Any(p => p.Id.IndexOf("EnvF1_Braseiro", StringComparison.OrdinalIgnoreCase) >= 0),
                "Legacy EnvF1_Braseiro_CidadeDoKoor must not appear in curated catalog.");

            // Live Unity scene verification when SetActive/FindObjectsByType are active (skipped only under stubbed no-op GameObject).
            var probe = new GameObject("ActiveToggleProbe");
            probe.SetActive(false);
            bool runtimeSetActiveSupported = !probe.activeSelf;
            UnityEngine.Object.DestroyImmediate(probe);
            if (!runtimeSetActiveSupported) return;

            var grid = KharDunCenarioCGridData.Build();
            var builderGo = new GameObject("Test_KharDunCenarioCExpansionBuilder");
            var brazier = new GameObject("EnvF1_Braseiro_CidadeDoKoor");
            var npc = new GameObject("npc_koor_dwarf_merchant");
            var chest = new GameObject("treasure_chest_anu");
            var shelter = new GameObject("camp_shelter_khardun");
            var arch = new GameObject("cave_entrance_arch_khardun");
            try
            {
                var builder = builderGo.AddComponent<KharDunCenarioCExpansionBuilder>();
                var clearMethod = typeof(KharDunCenarioCExpansionBuilder).GetMethod(
                    "ClearLegacyWesternBoundaryAndOldBoss",
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                Assert.IsNotNull(clearMethod, "Reflection lookup for ClearLegacyWesternBoundaryAndOldBoss failed.");
                clearMethod.Invoke(builder, new object[] { grid });

                Assert.IsFalse(brazier.activeSelf, "EnvF1_Braseiro_CidadeDoKoor must be deactivated.");
                Assert.GreaterOrEqual(builder.RetiredLegacyPropCount, 1);
                Assert.IsTrue(npc.activeSelf, "NPC must stay active.");
                Assert.IsTrue(chest.activeSelf, "Chest must stay active.");
                Assert.IsTrue(shelter.activeSelf, "Shelter must stay active.");
                Assert.IsTrue(arch.activeSelf, "Entry arch must stay active.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(builderGo);
                UnityEngine.Object.DestroyImmediate(brazier);
                UnityEngine.Object.DestroyImmediate(npc);
                UnityEngine.Object.DestroyImmediate(chest);
                UnityEngine.Object.DestroyImmediate(shelter);
                UnityEngine.Object.DestroyImmediate(arch);
            }
        }

        private static float DistanceWorld(float gxA, float gyA, float wxB, float wzB)
        {
            float wxA = KharDunCenarioCGridData.GridToWorldX(gxA);
            float wzA = KharDunCenarioCGridData.GridToWorldZ(gyA);
            float dx = wxA - wxB;
            float dz = wzA - wzB;
            return (float)Math.Sqrt(dx * dx + dz * dz);
        }

        private static string ResolveExpansionBuilderPath()
        {
            string dir = System.IO.Directory.GetCurrentDirectory();
            for (int depth = 0; depth < 6 && !string.IsNullOrEmpty(dir); depth++)
            {
                string candidate = System.IO.Path.Combine(
                    dir, "Game", "Assets", "Scripts", "Presentation", "Environment", "KharDunCenarioCExpansionBuilder.cs");
                if (System.IO.File.Exists(candidate)) return candidate;
                string direct = System.IO.Path.Combine(
                    dir, "Assets", "Scripts", "Presentation", "Environment", "KharDunCenarioCExpansionBuilder.cs");
                if (System.IO.File.Exists(direct)) return direct;
                dir = System.IO.Path.GetDirectoryName(dir);
            }
            return System.IO.Path.Combine(
                System.IO.Directory.GetCurrentDirectory(),
                "Game", "Assets", "Scripts", "Presentation", "Environment", "KharDunCenarioCExpansionBuilder.cs");
        }
    }
}
