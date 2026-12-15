using System.Linq;
using NUnit.Framework;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Presentation;
using UnityEngine;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>Khar-Dûn: anel de bordas antigo (blocos esticados) dentro das galerias 5× e baú comum sem textura.</summary>
    public class CaveArtFixTests
    {
        [TestCase("Edge_prop_fissured_cliff_block", true)]
        [TestCase("Edge_prop_cliff_ledge_block", true)]
        [TestCase("Edge_cave_wall_straight_01", true)]
        [TestCase("prop_fissured_cliff_block", false)]
        [TestCase("Cavern5x_StoneFloorChunks", false)]
        [TestCase("", false)]
        public void LegacyBakedEdgeRing_NameRule(string name, bool expected)
        {
            Assert.AreEqual(expected, KharDunCenarioCExpansionBuilder.IsLegacyBakedEdgeRing(name));
        }

        [Test]
        public void BoundsTouchWalkable_TrueOnWalkableCell_FalseFarOutside()
        {
            var grid = KharDunCenarioCGridData.Build();
            var spawn = grid.Sockets.First(s => s.Name == "Socket_PlayerSpawn_CenarioC");
            var center = new Vector3(KharDunCenarioCGridData.GridToWorldX(spawn.GridX), 0f, KharDunCenarioCGridData.GridToWorldZ(spawn.GridY));
            Assert.IsTrue(KharDunCenarioCExpansionBuilder.BoundsTouchWalkable(new Bounds(center, new Vector3(1f, 5f, 1f)), grid, 0.1f));
            Assert.IsFalse(KharDunCenarioCExpansionBuilder.BoundsTouchWalkable(new Bounds(new Vector3(900f, 0f, 900f), new Vector3(12f, 12f, 12f)), grid, 0.8f));
        }

        [Test]
        public void ChestWithoutBaseTexture_NeedsTexturedMaterials_AndTexturedOneDoesNot()
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Assume.That(shader, Is.Not.Null);
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            try
            {
                go.GetComponent<MeshRenderer>().sharedMaterial = new Material(shader); // branco liso
                Assert.IsTrue(TreasureChestModelFit.NeedsTexturedMaterials(go));

                var tex = new Texture2D(2, 2);
                var mat = new Material(shader);
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
                mat.mainTexture = tex;
                go.GetComponent<MeshRenderer>().sharedMaterial = mat;
                Assert.IsFalse(TreasureChestModelFit.NeedsTexturedMaterials(go));
            }
            finally { Object.DestroyImmediate(go); }
        }
    }
}
