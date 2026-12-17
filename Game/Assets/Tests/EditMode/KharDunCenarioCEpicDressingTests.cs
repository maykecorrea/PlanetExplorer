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
                "Contêiner decorativo do Cenário C deve ser ignorado pelo SolidWorldPropColliders (zero paredes invisíveis).");
            Assert.IsTrue(
                SolidWorldPropColliders.IsExcludedSubtreeName("GatePylons_CavernVisualOnly"),
                "Contêiner visual dos pilares dos portões do Boss não deve receber BoxCollider bloqueando o portão.");
        }
    }
}
