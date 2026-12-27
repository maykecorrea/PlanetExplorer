using System.Collections.Generic;
using NUnit.Framework;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Presentation;
using PlanetDiscover.Presentation.Environment;
using UnityEngine;

namespace PlanetDiscover.Tests
{
    /// <summary>
    /// Trava permanente (EditMode): garante integridade geométrica e visual do Cenário B de Khar-Dûn
    /// (props fora de paredes/abismo/ponte, linha de visão da Praça da Placa limpa, braseiros em piso andável
    /// e paredões de obsidiana sem invadir tiles caminháveis).
    /// </summary>
    public sealed class CenarioBAndRigScaleGuardTests
    {
        [Test]
        public void CenarioB_PlannedDriveProps_NeverSitOnWallOrAbyssOrBridge()
        {
            var grid = KharDunCenarioBGridData.Build();
            var placements = KharDunCenarioBRealisticDresser.GetPlannedPlacementsForAudit();
            Assert.IsNotEmpty(placements);

            var errors = new List<string>();
            foreach (var p in placements)
            {
                int gx = Mathf.Clamp(Mathf.RoundToInt(p.GridX), 0, KharDunCenarioBGridData.Width - 1);
                int gy = Mathf.Clamp(Mathf.RoundToInt(p.GridY), 0, KharDunCenarioBGridData.Height - 1);
                var kind = grid.Kinds[gx, gy];
                if (kind == KharDunCenarioBTileKind.CavernWall
                    || kind == KharDunCenarioBTileKind.AbyssPrecipice
                    || kind == KharDunCenarioBTileKind.CrystalBridge)
                {
                    errors.Add($"{p.InstanceId} ({p.AssetId}) em ({p.GridX:F1},{p.GridY:F1}) -> tile inválido {kind}");
                }
            }

            Assert.IsEmpty(errors,
                "Props planejados do Cenário B fora de piso andável:\n" + string.Join("\n", errors));
        }

        [Test]
        public void CenarioB_TabletPlaza_HasNoTallStalactiteBlockingSightline()
        {
            var grid = KharDunCenarioBGridData.Build();
            var tablet = grid.Sockets.Find(s => s.Name == "Socket_FloorInscription_Tablet");
            Assert.IsNotNull(tablet, "Socket_FloorInscription_Tablet ausente.");

            float tx = KharDunCenarioBGridData.GridToWorldX(tablet.GridX);
            float tz = KharDunCenarioBGridData.GridToWorldZ(tablet.GridY);

            var placements = KharDunCenarioBRealisticDresser.GetPlannedPlacementsForAudit();
            var blockers = new List<string>();
            foreach (var p in placements)
            {
                if (p.AssetId != "cav_pillar_stalactite_col") continue;
                int gx = Mathf.Clamp(Mathf.RoundToInt(p.GridX), 0, KharDunCenarioBGridData.Width - 1);
                int gy = Mathf.Clamp(Mathf.RoundToInt(p.GridY), 0, KharDunCenarioBGridData.Height - 1);
                float px = KharDunCenarioBGridData.GridToWorldX(p.GridX);
                float pz = KharDunCenarioBGridData.GridToWorldZ(p.GridY);
                float dist = Vector2.Distance(new Vector2(px, pz), new Vector2(tx, tz));
                if (grid.Kinds[gx, gy] == KharDunCenarioBTileKind.TabletPlaza || dist < 6.0f)
                    blockers.Add($"{p.InstanceId} ({p.GridX:F1},{p.GridY:F1}) kind={grid.Kinds[gx, gy]} dist={dist:F2}m");
            }

            Assert.IsEmpty(blockers,
                "Estalactites bloqueando a linha de visão da Praça da Placa no Cenário B:\n" + string.Join("\n", blockers));
        }

        [Test]
        public void CavernSconceSnap_AlwaysLandsOnWalkableTile_ForAllCenarioBPools()
        {
            var grid = KharDunCenarioBGridData.Build();
            bool IsWalkable(Vector3 pos)
            {
                int gx = Mathf.RoundToInt(pos.x / KharDunCenarioBGridData.TileSizeMeters - 0.5f);
                int gy = (KharDunCenarioBGridData.Height - 1) - Mathf.RoundToInt(pos.z / KharDunCenarioBGridData.TileSizeMeters - 0.5f);
                return gx >= 0 && gx < KharDunCenarioBGridData.Width
                       && gy >= 0 && gy < KharDunCenarioBGridData.Height
                       && grid.WalkableBase[gx, gy];
            }

            var pools = new (float gx, float gy)[]
            {
                (20.5f,  4.5f),
                (20.5f, 26.5f),
                (33.5f, 10.5f),
                (33.5f, 21.0f),
                (24.0f, 15.5f),
                (11.5f, 10.5f),
            };

            for (int i = 0; i < pools.Length; i++)
            {
                var poolCenter = new Vector3(
                    KharDunCenarioBGridData.GridToWorldX(pools[i].gx),
                    0.45f,
                    KharDunCenarioBGridData.GridToWorldZ(pools[i].gy));
                float sideX = (i % 2 == 0) ? -4.8f : 4.8f;
                float sideZ = (i % 3 == 0) ? 4.2f : -4.0f;

                bool ok = CavernAtmosphereVfxController.TrySnapSconceToWalkableTile(
                    poolCenter,
                    new Vector3(sideX, -0.02f, sideZ),
                    KharDunCenarioBGridData.TileSizeMeters,
                    IsWalkable,
                    out Vector3 snapped);

                Assert.IsTrue(ok, $"Braseiro da poça {i} não encontrou tile andável.");
                Assert.IsTrue(IsWalkable(snapped), $"Braseiro da poça {i} caiu fora do piso andável em {snapped}.");
                float poolDist = Vector2.Distance(
                    new Vector2(snapped.x, snapped.z),
                    new Vector2(poolCenter.x, poolCenter.z));
                Assert.GreaterOrEqual(poolDist, 2.6f, $"Braseiro da poça {i} ficou dentro do centro da poça ({poolDist:F2}m).");
            }
        }

        [Test]
        public void ObsidianCliffSafeScale_NeverIntrudesIntoWalkableTiles()
        {
            Assert.AreEqual(0f, KharDunCavernEnclosureController.ComputeSafeObsidianCliffScale(3.2f, 1.0f));
            Assert.AreEqual(0f, KharDunCavernEnclosureController.ComputeSafeObsidianCliffScale(3.2f, 1.50f));

            float[] testDistances = { 2.0f, 2.4f, 3.0f, 3.39f, 4.5f };
            foreach (float minWalkDist in testDistances)
            {
                float safe = KharDunCavernEnclosureController.ComputeSafeObsidianCliffScale(4.0f, minWalkDist);
                if (safe > 0f)
                {
                    float maxHorizontalFootprint = safe * KharDunCavernEnclosureController.ObsidianCliffLocalMaxRadiusMeters;
                    Assert.Less(maxHorizontalFootprint, minWalkDist,
                        $"ObsidianCliff com escala {safe:F3} invade tile andável (raio={maxHorizontalFootprint:F3}m >= {minWalkDist:F3}m).");
                }
            }
        }
    }
}
