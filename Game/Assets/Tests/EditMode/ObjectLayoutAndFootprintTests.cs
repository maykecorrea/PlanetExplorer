using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Core.World;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Validações pure-Core (compatíveis com run_core_editmode.py) de layout e folga horizontal
    /// real por OBB escalada (dimensões medidas em Blender 4.0.2) em Khar-Dûn Cenário C e Áurea-Nexo.
    /// </summary>
    public sealed class ObjectLayoutAndFootprintTests
    {
        [Test]
        public void KharDunCenarioC_ValidateCatalog_PassesWithRealScaledObbClearance()
        {
            var grid = KharDunCenarioCGridData.Build();
            var issues = KharDunCenarioCEpicDressingCatalog.ValidateCatalog(grid);
            Assert.IsEmpty(issues,
                "Violações de layout/OBB no catálogo épico do Cenário C:\n" + string.Join("\n", issues));
        }

        [Test]
        public void KharDunCenarioC_AllAuditedPairs_HavePositiveObbGap_AndPrint1PairWellSeparated()
        {
            var props = KharDunCenarioCEpicDressingCatalog.BuildAllProps();
            var byId = props.ToDictionary(p => p.Id, StringComparer.Ordinal);

            void AssertPairClear(string idA, string idB, float minCenterDist, float minObbGap, float minRadialGap = float.NegativeInfinity)
            {
                Assert.IsTrue(byId.ContainsKey(idA), $"Prop ausente: {idA}");
                Assert.IsTrue(byId.ContainsKey(idB), $"Prop ausente: {idB}");
                var a = byId[idA];
                var b = byId[idB];

                float ax = KharDunCenarioCGridData.GridToWorldX(a.GridX);
                float az = KharDunCenarioCGridData.GridToWorldZ(a.GridY);
                float bx = KharDunCenarioCGridData.GridToWorldX(b.GridX);
                float bz = KharDunCenarioCGridData.GridToWorldZ(b.GridY);
                float dist = (float)Math.Sqrt((ax - bx) * (ax - bx) + (az - bz) * (az - bz));

                Assert.IsTrue(KharDunCenarioCEpicDressingCatalog.ComputePropFootprint(a, out float ahx, out float ahz, out float ar),
                    $"Dimensão medida ausente para '{idA}'.");
                Assert.IsTrue(KharDunCenarioCEpicDressingCatalog.ComputePropFootprint(b, out float bhx, out float bhz, out float br),
                    $"Dimensão medida ausente para '{idB}'.");

                float obbGap = KharDunCenarioCEpicDressingCatalog.ComputeHorizontalObbGapMeters(
                    ax, az, ahx, ahz, a.YawDegrees,
                    bx, bz, bhx, bhz, b.YawDegrees);
                float radialGap = dist - (ar + br);

                Assert.GreaterOrEqual(dist, minCenterDist,
                    $"{idA} <-> {idB}: distância centro-a-centro {dist:F2}m < {minCenterDist:F2}m.");
                Assert.GreaterOrEqual(obbGap, minObbGap,
                    $"{idA} <-> {idB}: folga OBB {obbGap:F2}m < {minObbGap:F2}m (dist={dist:F2}m).");
                if (!float.IsNegativeInfinity(minRadialGap))
                {
                    Assert.GreaterOrEqual(radialGap, minRadialGap,
                        $"{idA} <-> {idB}: folga radial {radialGap:F2}m < {minRadialGap:F2}m (dist={dist:F2}m).");
                }
            }

            // Par do print 1.png: exigência reforçada >= 4.6m centro-a-centro e >= 1.5m livre entre bboxes
            AssertPairClear("Z5_Tech_BrassTelescopeN", "Z6_Vestibule_LanternCageNE", 4.60f, 1.50f, 1.50f);

            // Demais 8 pares auditados na Onda 2
            AssertPairClear("Z4_Aqueduct_PipesSouthLake", "Z4_CrystalPillar_DeepSouth", 4.00f, 0.80f);
            AssertPairClear("Z6_Citadel_SerpentPillarWestS", "Z6_Drive_SanctuaryBraziersS", 3.50f, 0.80f);
            AssertPairClear("Z4_Tech_AstralBeaconNorth", "Z4_Drive_CrystalWallVein", 5.00f, 0.80f);
            AssertPairClear("Z4_Aqueduct_OutfallCenterSE", "Z4_GroveMush_SalaoSE_S2", 3.50f, 0.80f);
            AssertPairClear("Z6_Citadel_SerpentPillarWestN", "Z6_Drive_SanctuaryBraziersN", 3.50f, 0.80f);
            AssertPairClear("Z2_Dwarf_MerchantCounter", "Z2_Drive_CentralLantern", 3.50f, 0.80f);
            AssertPairClear("Z4_Monument_SovereignAstrolabe", "Z4_Pillar_IslandSW", 4.00f, 0.80f);
            AssertPairClear("Z1_Stalagmite_EntryS", "Z1_Lamp_TurnToKoor", 3.50f, 0.80f);
        }

        [Test]
        public void KharDunCenarioC_FootprintHelper_CoversAllPropsAndFallsBackSafely()
        {
            var props = KharDunCenarioCEpicDressingCatalog.BuildAllProps();
            foreach (var p in props)
            {
                bool measured = KharDunCenarioCEpicDressingCatalog.ComputePropFootprint(p, out float hx, out float hz, out float r);
                Assert.IsTrue(measured, $"Prop '{p.Id}' ({KharDunCenarioCEpicDressingCatalog.ResolveEffectiveResourcePath(p)}) sem footprint medido.");
                Assert.Greater(hx, 0.05f, p.Id);
                Assert.Greater(hz, 0.05f, p.Id);
                Assert.Greater(r, 0.05f, p.Id);
            }

            var unknown = new KharDunCenarioCEpicPropSpec
            {
                Id = "Unknown_Test_Prop",
                Role = KharDunCenarioCPropRole.WallPerimeter,
                ResourcePath = "Models/NonExistent/future_prop_placeholder",
                TargetHeightMeters = 2.0f
            };
            bool isMeasured = KharDunCenarioCEpicDressingCatalog.ComputePropFootprint(unknown, out float uhx, out float uhz, out float ur);
            Assert.IsFalse(isMeasured);
            Assert.AreEqual(KharDunCenarioCEpicDressingCatalog.DefaultFallbackHalfExtentMeters, uhx, 0.001f);
            Assert.AreEqual(KharDunCenarioCEpicDressingCatalog.DefaultFallbackHalfExtentMeters, uhz, 0.001f);
            Assert.AreEqual(KharDunCenarioCEpicDressingCatalog.DefaultFallbackHalfExtentMeters, ur, 0.001f);

            // Checa rotação Y-up: retângulo 4x1 em yaw=0 vs yaw=90
            float gapOverlap = KharDunCenarioCEpicDressingCatalog.ComputeHorizontalObbGapMeters(
                0f, 0f, 2f, 0.5f, 0f,
                1.5f, 0f, 2f, 0.5f, 0f);
            Assert.Less(gapOverlap, 0f);

            float gapRotatedClear = KharDunCenarioCEpicDressingCatalog.ComputeHorizontalObbGapMeters(
                0f, 0f, 2f, 0.5f, 90f,
                1.5f, 0f, 2f, 0.5f, 90f);
            Assert.AreEqual(0.5f, gapRotatedClear, 0.001f);
        }

        [Test]
        public void AureaNexo_NorthBastionWalls_ClearQuarterBuildingsAndStayInsideTerrace()
        {
            var slots = AureaNexoWorldData.GetCityAssetSlots();
            var byId = slots.ToDictionary(s => s.SlotId, StringComparer.Ordinal);

            // Dimensões brutas medidas em Blender 4.0.2 (X, Z)
            (float sx, float sz) SizeXZ(string assetFile)
            {
                switch (assetFile)
                {
                    case "arch_wall_straight": return (11.997f, 2.342f);
                    case "building_cosmic_apothecary_house1": return (11.935f, 13.697f);
                    case "building_noble_spire_house2": return (14.654f, 14.870f);
                    case "building_conclave_citadel_north": return (31.000f, 33.574f);
                    case "arch_flying_buttress": return (5.513f, 10.896f);
                    default: throw new ArgumentException($"Dimensão não cadastrada para {assetFile}");
                }
            }

            float SlotObbGap(string idA, string idB)
            {
                var a = byId[idA];
                var b = byId[idB];
                var sa = SizeXZ(a.AssetFileName);
                var sb = SizeXZ(b.AssetFileName);
                return KharDunCenarioCEpicDressingCatalog.ComputeHorizontalObbGapMeters(
                    a.PosX, a.PosZ, sa.sx * a.Scale * 0.5f, sa.sz * a.Scale * 0.5f, a.YawDegrees,
                    b.PosX, b.PosZ, sb.sx * b.Scale * 0.5f, sb.sz * b.Scale * 0.5f, b.YawDegrees);
            }

            float DistXZ(string idA, string idB)
            {
                var a = byId[idA];
                var b = byId[idB];
                return (float)Math.Sqrt((a.PosX - b.PosX) * (a.PosX - b.PosX) + (a.PosZ - b.PosZ) * (a.PosZ - b.PosZ));
            }

            Assert.GreaterOrEqual(DistXZ("Arch_Wall_Bastion_N1", "Bld_Quarter_02_SubL"), 10.0f);
            Assert.GreaterOrEqual(DistXZ("Arch_Wall_Bastion_N2", "Bld_Quarter_01_SubR"), 10.0f);
            Assert.GreaterOrEqual(SlotObbGap("Arch_Wall_Bastion_N1", "Bld_Quarter_02_SubL"), 1.50f);
            Assert.GreaterOrEqual(SlotObbGap("Arch_Wall_Bastion_N2", "Bld_Quarter_01_SubR"), 1.50f);

            // Também não podem colidir com Cidadela, Arcobotantes ou Chancelaria
            Assert.GreaterOrEqual(SlotObbGap("Arch_Wall_Bastion_N1", "Bld_Conclave_Citadel"), 2.00f);
            Assert.GreaterOrEqual(SlotObbGap("Arch_Wall_Bastion_N2", "Bld_Conclave_Citadel"), 2.00f);
            Assert.GreaterOrEqual(SlotObbGap("Arch_Wall_Bastion_N1", "Arch_Buttress_Citadel_W"), 2.00f);
            Assert.GreaterOrEqual(SlotObbGap("Arch_Wall_Bastion_N2", "Arch_Buttress_Citadel_E"), 2.00f);
            Assert.GreaterOrEqual(SlotObbGap("Arch_Wall_Bastion_N1", "Bld_Clan_Chancellery_NorthW"), 2.00f);

            // Centro e ambas as pontas da muralha permanecem dentro do terraço Norte (R <= 38.5m, Y = 4.5m)
            const double Deg2Rad = Math.PI / 180.0;
            foreach (string wallId in new[] { "Arch_Wall_Bastion_N1", "Arch_Wall_Bastion_N2" })
            {
                var w = byId[wallId];
                float floorY = AureaNexoWorldData.SampleWalkableFloorY(w.PosX, w.PosZ, out bool walkable);
                Assert.IsTrue(walkable, $"{wallId} fora de piso caminhável.");
                Assert.AreEqual(AureaNexoWorldData.NorthDistrictFloorY, floorY, 0.05f, $"{wallId} deve repousar no terraço Norte.");

                float halfLen = 11.997f * w.Scale * 0.5f;
                float ux = (float)Math.Cos(w.YawDegrees * Deg2Rad);
                float uz = -(float)Math.Sin(w.YawDegrees * Deg2Rad);
                foreach (float sign in new[] { -1f, 0f, 1f })
                {
                    float ex = w.PosX + sign * halfLen * ux;
                    float ez = w.PosZ + sign * halfLen * uz;
                    float dn = (float)Math.Sqrt(ex * ex + (ez - AureaNexoWorldData.NorthDistrictCenterZ) * (ez - AureaNexoWorldData.NorthDistrictCenterZ));
                    Assert.LessOrEqual(dn, AureaNexoWorldData.NorthDistrictRadius,
                        $"{wallId} (extremidade {sign}) ultrapassa o raio do terraço Norte ({dn:F2}m > {AureaNexoWorldData.NorthDistrictRadius:F2}m).");
                }
            }
        }

        [Test]
        public void AureaNexo_DiagonalStarGatesAndBridges_AreIntentionalNonSolidAbutments()
        {
            var byId = AureaNexoWorldData.GetCityAssetSlots().ToDictionary(s => s.SlotId, StringComparer.Ordinal);
            for (int i = 0; i < 4; i++)
            {
                int gateIdx = 1 + i * 2;
                var gate = byId[$"Arch_StarGate_{gateIdx:00}"];
                var bridge = byId[$"Arch_DiagBridge_{i:00}"];

                Assert.IsFalse(gate.SolidCollider, $"{gate.SlotId} deve manter vão livre caminhável.");
                Assert.IsFalse(bridge.SolidCollider, $"{bridge.SlotId} deve manter pista livre caminhável.");

                float obbGap = KharDunCenarioCEpicDressingCatalog.ComputeHorizontalObbGapMeters(
                    gate.PosX, gate.PosZ, 9.968f * gate.Scale * 0.5f, 3.972f * gate.Scale * 0.5f, gate.YawDegrees,
                    bridge.PosX, bridge.PosZ, 15.997f * bridge.Scale * 0.5f, 8.222f * bridge.Scale * 0.5f, bridge.YawDegrees);

                // Encaixe arquitetônico intencional (~1.48m) soldando a soleira do portal à ponte sobre o canal (R=38..55m)
                Assert.GreaterOrEqual(obbGap, -2.00f, $"{gate.SlotId} <-> {bridge.SlotId} encaixe profundo demais ({obbGap:F2}m).");
                Assert.LessOrEqual(obbGap, -1.00f, $"{gate.SlotId} <-> {bridge.SlotId} perdeu o encaixe arquitetônico esperado ({obbGap:F2}m).");
            }
        }

        [Test]
        public void KharDunCenarioC_AllProps_ClearProceduralBossGatePylons()
        {
            var props = KharDunCenarioCEpicDressingCatalog.BuildAllProps();
            var pylons = new List<(string Name, float Wx, float Wz, float HalfX, float HalfZ, float YawDeg)>();

            for (int g = 0; g < KharDunCenarioCGridData.BossArenaGateCount; g++)
            {
                KharDunCenarioCGridData.GetBossArenaGate(g, out int gx0, out int gy0, out _, out int gy1);
                KharDunCenarioCEpicDressingCatalog.GetBossGatePylonSpec(
                    g, out string resPath, out _, out float targetH, out float extraZ);

                var pylonSpec = new KharDunCenarioCEpicPropSpec
                {
                    Id = $"BossGate{g}_Pylon",
                    Role = KharDunCenarioCPropRole.CitadelSentinel,
                    ResourcePath = resPath,
                    TargetHeightMeters = targetH
                };
                Assert.IsTrue(
                    KharDunCenarioCEpicDressingCatalog.ComputePropFootprint(pylonSpec, out float phx, out float phz, out _),
                    $"Dimensão medida ausente para o pilar procedural '{resPath}' (portão {g}).");

                // Espelha exatamente o posicionamento em KharDunCenarioCExpansionBuilder (linhas 878-884)
                float gxW = KharDunCenarioCGridData.GridToWorldX(gx0) + 0.35f;
                float zNorth = KharDunCenarioCGridData.GridToWorldZ(gy0) + extraZ;
                float zSouth = KharDunCenarioCGridData.GridToWorldZ(gy1) - extraZ;

                pylons.Add(($"BossGate{g}_Pylon_North", gxW, zNorth, phx, phz, 180f));
                pylons.Add(($"BossGate{g}_Pylon_South", gxW, zSouth, phx, phz, 0f));
            }

            Assert.AreEqual(4, pylons.Count);

            var issues = new List<string>();
            float minGapSeen = float.PositiveInfinity;
            string minGapPair = string.Empty;

            foreach (var p in props)
            {
                if (p.Role == KharDunCenarioCPropRole.FloorInlay) continue;

                float pWx = KharDunCenarioCGridData.GridToWorldX(p.GridX);
                float pWz = KharDunCenarioCGridData.GridToWorldZ(p.GridY);
                Assert.IsTrue(
                    KharDunCenarioCEpicDressingCatalog.ComputePropFootprint(p, out float hx, out float hz, out _),
                    $"Dimensão medida ausente para '{p.Id}'.");

                foreach (var pylon in pylons)
                {
                    float obbGap = KharDunCenarioCEpicDressingCatalog.ComputeHorizontalObbGapMeters(
                        pWx, pWz, hx, hz, p.YawDegrees,
                        pylon.Wx, pylon.Wz, pylon.HalfX, pylon.HalfZ, pylon.YawDeg);
                    if (obbGap < minGapSeen)
                    {
                        minGapSeen = obbGap;
                        minGapPair = $"{p.Id} <-> {pylon.Name}";
                    }
                    if (obbGap < KharDunCenarioCEpicDressingCatalog.MinSolidObbGapMeters)
                    {
                        issues.Add($"{p.Id} <-> {pylon.Name}: folga OBB {obbGap:F3}m < {KharDunCenarioCEpicDressingCatalog.MinSolidObbGapMeters:F2}m.");
                    }
                }
            }

            Assert.IsEmpty(issues,
                $"Colisão/folga OBB insuficiente contra pilares procedurais dos portões do Boss (menor folga: {minGapPair} = {minGapSeen:F3}m):\n"
                + string.Join("\n", issues));
        }
    }
}
