using System;
using System.Collections.Generic;
using NUnit.Framework;
using PlanetDiscover.Presentation;
using UnityEngine;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Arbustos secos do deserto (Zona A) refeitos: o .bytes do kit tem as 3 formas x 3 LODs (madeira + folhagem), geometria válida,
    /// LODs mais leves, cores/UV nos limites, material e shader de folhagem presentes, e o scatter antigo é redirecionado
    /// para o kit mantendo todas as instâncias.
    /// </summary>
    public class DesertShrubKitTests
    {
        private static List<DesertShrubKit.MeshData> Data()
        {
            var ta = Resources.Load<TextAsset>(DesertShrubKit.DataResource);
            Assert.IsNotNull(ta, "ZA_Shrubs.bytes precisa existir em Resources");
            var list = DesertShrubKit.Parse(ta.bytes);
            Assert.IsNotNull(list, "cabeçalho do kit inválido");
            return list;
        }

        [Test]
        public void Kit_HasThreeVariantsThreeLodsWoodAndLeaf()
        {
            var by = new Dictionary<string, DesertShrubKit.MeshData>();
            foreach (var m in Data()) by[m.Name] = m;
            Assert.AreEqual(DesertShrubKit.Variants * DesertShrubKit.Lods * 2, by.Count);
            for (int v = 0; v < DesertShrubKit.Variants; v++)
                for (int l = 0; l < DesertShrubKit.Lods; l++)
                {
                    Assert.IsTrue(by.ContainsKey(DesertShrubKit.MeshName(v, l, false)), $"falta madeira v{v} lod{l}");
                    Assert.IsTrue(by.ContainsKey(DesertShrubKit.MeshName(v, l, true)), $"falta folhagem v{v} lod{l}");
                }
        }

        [Test]
        public void Meshes_AreValid_NormalsUnit_UvAndColorInRange()
        {
            foreach (var m in Data())
            {
                Assert.AreEqual(m.Positions.Length, m.Normals.Length, m.Name);
                Assert.AreEqual(m.Positions.Length, m.Uvs.Length, m.Name);
                Assert.AreEqual(m.Positions.Length, m.Colors.Length, m.Name);
                for (int i = 0; i < m.Positions.Length; i += 7)
                {
                    Assert.AreEqual(1f, m.Normals[i].magnitude, 0.01f, m.Name + " normal");
                    Assert.IsFalse(float.IsNaN(m.Positions[i].x + m.Positions[i].y + m.Positions[i].z), m.Name + " NaN");
                    Assert.That(m.Positions[i].y, Is.GreaterThan(-0.2f).And.LessThan(2.6f), m.Name + " altura");
                    Assert.That(Mathf.Abs(m.Positions[i].x), Is.LessThan(2.2f), m.Name + " largura");
                    if (m.Name.EndsWith("Leaf"))
                        Assert.That(m.Uvs[i].x, Is.InRange(0f, 1f), m.Name + " uv.x");
                }
            }
        }

        [Test]
        public void Lods_GetLighter()
        {
            var by = new Dictionary<string, DesertShrubKit.MeshData>();
            foreach (var m in Data()) by[m.Name] = m;
            for (int v = 0; v < DesertShrubKit.Variants; v++)
                for (int k = 0; k < 2; k++)
                {
                    bool leaf = k == 1;
                    int t0 = by[DesertShrubKit.MeshName(v, 0, leaf)].Indices.Length;
                    int t1 = by[DesertShrubKit.MeshName(v, 1, leaf)].Indices.Length;
                    int t2 = by[DesertShrubKit.MeshName(v, 2, leaf)].Indices.Length;
                    Assert.Less(t1, t0, $"v{v} leaf={leaf} LOD1 mais leve que LOD0");
                    Assert.Less(t2, t1, $"v{v} leaf={leaf} LOD2 mais leve que LOD1");
                }
        }

        [Test]
        public void LodCrossFade_IsComplementary_NoGapNoDoubleCoverage()
        {
            const float l0 = 26f, l1 = 58f, hw = 6f;
            for (float d = 1f; d < 110f; d += 0.5f)
            {
                float v0 = DesertShrubKit.LodVisibility(0, d, l0, l1, hw);
                float v1 = DesertShrubKit.LodVisibility(1, d, l0, l1, hw);
                float v2 = DesertShrubKit.LodVisibility(2, d, l0, l1, hw);
                Assert.AreEqual(1f, v0 + v1 + v2, 1e-4f, $"d={d}: soma das visibilidades (cobertura) precisa ser 1");
            }
            Assert.AreEqual(1f, DesertShrubKit.LodVisibility(0, 5f, l0, l1, hw), 1e-4f, "perto: só LOD0");
            Assert.AreEqual(0f, DesertShrubKit.LodVisibility(1, 5f, l0, l1, hw), 1e-4f);
            Assert.AreEqual(1f, DesertShrubKit.LodVisibility(2, 100f, l0, l1, hw), 1e-4f, "longe: só LOD2");
            Assert.AreEqual(0.5f, DesertShrubKit.LodVisibility(0, l0, l0, l1, hw), 1e-4f, "meio da faixa: 50/50");
        }

        [Test]
        public void Parse_RejectsGarbage()
        {
            Assert.IsNull(DesertShrubKit.Parse(null));
            Assert.IsNull(DesertShrubKit.Parse(new byte[] { 1, 2, 3 }));
            Assert.IsNull(DesertShrubKit.Parse(new byte[64]));
        }

        [Test]
        public void VariantFor_IsDeterministic_AndUsesAllShapes()
        {
            var seen = new HashSet<int>();
            for (int i = 0; i < 400; i++)
            {
                float x = i * 3.7f - 300f, z = i * 1.3f + 11f;
                int a = DesertShrubKit.VariantFor(x, z), b = DesertShrubKit.VariantFor(x, z);
                Assert.AreEqual(a, b);
                Assert.That(a, Is.InRange(0, DesertShrubKit.Variants - 1));
                seen.Add(a);
            }
            Assert.AreEqual(DesertShrubKit.Variants, seen.Count);
        }

        [Test]
        public void Materials_UseFoliageShader_WithTexture_AndLeafCutout()
        {
            var leaf = Resources.Load<Material>(DesertShrubKit.LeafMaterialResource);
            var wood = Resources.Load<Material>(DesertShrubKit.WoodMaterialResource);
            Assert.IsNotNull(leaf); Assert.IsNotNull(wood);
            Assert.AreEqual("PlanetDiscover/KharDun/DesertFoliage", leaf.shader.name);
            Assert.AreEqual("PlanetDiscover/KharDun/DesertFoliage", wood.shader.name);
            Assert.IsNotNull(leaf.GetTexture("_MainTex"), "atlas de folhas");
            Assert.IsNotNull(wood.GetTexture("_MainTex"), "casca");
            Assert.Greater(leaf.GetFloat("_Cutoff"), 0.2f, "folha recorta pelo alpha");
            Assert.AreEqual(0f, leaf.GetFloat("_BackNormalFlip"), "folha usa normal dobrada, sem inverter");
            Assert.IsTrue(leaf.enableInstancing && wood.enableInstancing);
            Assert.IsTrue(leaf.HasProperty("_LodFade") && wood.HasProperty("_LodFade"), "shader tem cross-fade de LOD");
            Assert.LessOrEqual(leaf.GetFloat("_AOBase"), 0.35f, "AO leve na folhagem (só na base)");
        }

        [Test]
        public void Vegetation_RedirectsShrubTypesToKit_KeepingEveryInstance()
        {
            if (DesertShrubKit.Shared == null) { Assert.Ignore("kit indisponível neste ambiente (sem shader suportado)"); return; }
            var per = new List<List<KharDunZoneAVegetation.Instance>>();
            for (int t = 0; t < 2; t++)
            {
                var l = new List<KharDunZoneAVegetation.Instance>();
                for (int i = 0; i < 40; i++)
                    l.Add(new KharDunZoneAVegetation.Instance { Pos = new Vector3(i * 4f + t * 2f, 0, i * 2f), Yaw = i * 17f, Scale = 1.6f });
                per.Add(l);
            }
            var go = new GameObject("VegTest");
            try
            {
                var veg = go.AddComponent<KharDunZoneAVegetation>();
                veg.Data = new TextAsset(new ReadOnlySpan<byte>(KharDunZoneAVegetation.Encode(per)));
                var dummy = new Mesh();
                var mat = new Material(Shader.Find("Hidden/InternalErrorShader"));
                veg.Types = new[]
                {
                    new KharDunZoneAVegetation.TypeDef { Name = "Arbusto seco A", Mesh = dummy, Material = mat, DrawDistance = 120f, FullDensityDistance = 70f },
                    new KharDunZoneAVegetation.TypeDef { Name = "Arbusto seco B", Mesh = dummy, Material = mat, DrawDistance = 120f, FullDensityDistance = 70f },
                };
                Assert.AreEqual(80, veg.ShrubKitInstances, "todas as instâncias de arbusto vão para o kit novo");
                Assert.AreEqual(0, veg.TotalInstances, "nada sobra no desenho antigo (triângulos chapados)");
                UnityEngine.Object.DestroyImmediate(dummy); UnityEngine.Object.DestroyImmediate(mat);
            }
            finally { UnityEngine.Object.DestroyImmediate(go); }
        }
    }
}
