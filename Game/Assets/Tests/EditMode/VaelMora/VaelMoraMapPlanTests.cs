using System.Linq;
using NUnit.Framework;
using PlanetDiscover.Core.VaelMora;
using PlanetDiscover.Presentation.VaelMora;
using UnityEngine;

namespace PlanetDiscover.Tests.VaelMora
{
    /// <summary>Mapa da fase 3 com a arte do Mayke (feat/phase3-map): plano de set dressing, âncoras das arenas e portão de teste.</summary>
    public class VaelMoraMapPlanTests
    {
        [Test]
        public void Plan_IsDeterministic_AndUsesOnlyKnownPiecesAndChunks()
        {
            var a = VaelMoraMapPlan.Build(); var b = VaelMoraMapPlan.Build();
            Assert.AreEqual(a.Count, b.Count);
            Assert.Greater(a.Count, 150, "mapa ralo demais");
            for (int i = 0; i < a.Count; i++)
            {
                Assert.AreEqual(a[i].Piece, b[i].Piece); Assert.AreEqual(a[i].Pos.X, b[i].Pos.X, 1e-4f);
                Assert.IsNotNull(VaelMoraMapPlan.GetPiece(a[i].Piece), a[i].Piece);
                Assert.IsNotNull(VaelMoraMapPlan.GetChunk(a[i].Chunk), a[i].Chunk);
            }
        }

        [Test]
        public void SolidPieces_StayOnDryLand_AndOffTheGoldenPaths()
        {
            foreach (var p in VaelMoraMapPlan.Placements)
            {
                if (p.Collider != VmPieceCollider.Box && p.Collider != VmPieceCollider.Trunk) continue;
                Assert.IsFalse(VaelMoraLayout.IsAcidWater(p.Pos), $"{p.Piece} no ácido em {p.Pos}");
                Assert.IsFalse(VaelMoraLayout.ClearingChasm.Contains(p.Pos), $"{p.Piece} na ravina em {p.Pos}");
                Assert.Greater(VaelMoraMapPlan.DistanceToGoldenPaths(p.Pos), 3.5f, $"{p.Piece} bloqueia caminho principal em {p.Pos}");
            }
        }

        [Test]
        public void EveryPlacement_IsInsideItsStreamingChunk()
        {
            foreach (var p in VaelMoraMapPlan.Placements)
            {
                var c = VaelMoraMapPlan.GetChunk(p.Chunk);
                Assert.LessOrEqual(VmVec2.Distance(p.Pos, c.Center), c.Radius + 6f, $"{p.Piece} fora do chunk {p.Chunk} em {p.Pos}");
            }
            Assert.Greater(VaelMoraMapPlan.StreamOutRadius, VaelMoraMapPlan.StreamInRadius, "histerese do streaming");
        }

        [Test]
        public void MainBridges_AndRootBridge_UseMaykeArt()
        {
            foreach (var id in new[] { "ponte_norte", "ponte_sul", "ponte_leste", "ponte_oeste", "ponte_raizes_clareira" })
            {
                var r = VaelMoraLayout.GetRoute(id);
                var mid = new VmVec2((r.Shape.A.X + r.Shape.B.X) / 2f, (r.Shape.A.Z + r.Shape.B.Z) / 2f);
                Assert.IsTrue(VaelMoraMapPlan.Placements.Any(p => (p.Collider == VmPieceCollider.WalkableMesh || p.Collider == VmPieceCollider.WalkableArch) && VmVec2.Distance(p.Pos, mid) < 1f), id);
            }
        }

        [Test]
        public void Anchors_CoverEveryBossAreaEntrance()
        {
            foreach (var id in new[] { "Entrance_ClareiraArvore", "Entrance_CovilSerpente", "Entrance_AbismoGlob", "Entrance_ArenaVael", "Entrance_TemploPendulo" })
                Assert.IsTrue(VaelMoraMapPlan.Anchors.Any(a => a.Id == id), id);
            var tree = VaelMoraMapPlan.Anchors.First(a => a.Id == "Entrance_ClareiraArvore");
            Assert.Less(VmVec2.Distance(tree.Pos, VaelMoraLayout.GiantTreeArena), 35f);
            var glob = VaelMoraMapPlan.Anchors.First(a => a.Id == "Entrance_AbismoGlob");
            Assert.Less(VmVec2.Distance(glob.Pos, VaelMoraLayout.AbyssDivePoint), 1f);
        }

        [Test]
        public void SlotArt_PointsToRegisteredSlots_AndKnownPieces()
        {
            foreach (var kv in VaelMoraMapPlan.SlotArt)
            {
                Assert.IsNotNull(VaelMoraAssetSlots.Get(kv.Key), kv.Key);
                Assert.IsNotNull(VaelMoraMapPlan.GetPiece(kv.Value), kv.Value);
            }
        }

        [Test]
        public void TempleDressing_IsVisualOnly_SoThePastPresentPuzzleKeepsItsColliders()
        {
            Assert.IsTrue(VaelMoraMapPlan.Placements.Where(p => p.Chunk == "templo").All(p => p.Collider == VmPieceCollider.None));
            Assert.IsTrue(VaelMoraMapPlan.Placements.Any(p => p.Layer == VmTimeLayerMask.Passado));
            Assert.IsTrue(VaelMoraMapPlan.Placements.Any(p => p.Layer == VmTimeLayerMask.Presente));
        }

        [Test]
        public void TestGate_StillOffInPlayerBuilds()
        {
            Assert.IsFalse(VaelMoraFeatureRules.Resolve(false, new[] { "game.exe" }, null));
            Assert.IsTrue(VaelMoraFeatureRules.Resolve(false, new[] { "-vaelmora" }, null));
        }

        [Test]
        public void ArtOverride_KeepsMaykeMaterials()
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube); go.name = "ART_teste";
            var before = go.GetComponent<Renderer>().sharedMaterial;
            var m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            VaelMoraVisuals.OverrideMaterials(go, m);
            Assert.AreSame(before, go.GetComponent<Renderer>().sharedMaterial);
            go.name = "PH_teste"; VaelMoraVisuals.OverrideMaterials(go, m);
            Assert.AreSame(m, go.GetComponent<Renderer>().sharedMaterial);
            Object.DestroyImmediate(go); Object.DestroyImmediate(m);
        }

        [Test]
        public void SerpentArena_IsCompletelyDry_AndCentralIsland_HasNo40cmTerrainBump()
        {
            var al = VaelMoraLayout.SerpentAltar;
            for (int deg = 0; deg < 360; deg += 15)
            {
                float rad = deg * Mathf.Deg2Rad;
                foreach (float r in new[] { 0f, 9f, 18f, 20f })
                {
                    var p = new VmVec2(al.X + Mathf.Cos(rad) * r, al.Z + Mathf.Sin(rad) * r);
                    Assert.IsFalse(VaelMoraLayout.IsAcidWater(p, false), $"Rio de ácido invadiu o Covil em r={r}, ang={deg}° ({p})");
                }
            }

            var center = VaelMoraLayout.Center;
            for (int deg = 0; deg < 360; deg += 30)
            {
                float rad = deg * Mathf.Deg2Rad;
                foreach (float r in new[] { 0f, 6f, 12f, 14.5f })
                {
                    float h = VaelMoraWorldBuilder.TerrainHeight(center.X + Mathf.Cos(rad) * r, center.Z + Mathf.Sin(rad) * r);
                    Assert.LessOrEqual(h, 0.25f, $"Terreno na ilha central passou acima da plataforma (+0,30 m) em r={r}, ang={deg}°: h={h}");
                }
            }

            foreach (var id in new[] { "vm_debris_09", "vm_debris_11", "vm_debris_12", "vm_debris_13", "vm_debris_14", "vm_debris_16",
                                       "vm_serpent_altar", "vm_serpent_pillar", "vm_serpent_wall_straight", "vm_serpent_wall_corner",
                                       "vm_serpent_skull", "vm_serpent_ribs", "vm_gate_lock_tree", "vm_gate_lock_serpent", "vm_gate_lock_glob" })
                Assert.IsNotNull(VaelMoraMapPlan.GetPiece(id), "Peça não registrada: " + id);
        }
    }
}
