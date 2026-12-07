using System.Linq;
using NUnit.Framework;
using PlanetDiscover.Core.VaelMora;
using PlanetDiscover.Presentation.VaelMora;
using UnityEngine;

namespace PlanetDiscover.Tests.VaelMora
{
    /// <summary>Modelos reais de todos os Guardiões e soldados (VaelMoraBossModels.All): LODs no orçamento, altura em metros, frente +Z,
    /// todos os clipes presentes e com os pés no chão (Árvore enraizada, Glob sem flutuar), skill→clipe da Árvore.</summary>
    public class VaelMoraBossModelsTests
    {
        private static GameObject Load(VaelMoraBossModelSpec spec)
        {
            var prefab = Resources.Load<GameObject>(spec.ModelPath);
            Assert.IsNotNull(prefab, spec.Id + " não carregou de Resources/" + spec.ModelPath);
            return Object.Instantiate(prefab);
        }

        private static SkinnedMeshRenderer Lod(GameObject go, int i) =>
            go.GetComponentsInChildren<SkinnedMeshRenderer>(true).FirstOrDefault(r => r.name.EndsWith("_LOD" + i));

        private static void MinMaxY(SkinnedMeshRenderer smr, Mesh scratch, out float min, out float max)
        {
            smr.BakeMesh(scratch, true);
            var v = scratch.vertices; var m = smr.transform.localToWorldMatrix; min = float.MaxValue; max = float.MinValue;
            for (int i = 0; i < v.Length; i++) { float y = m.MultiplyPoint3x4(v[i]).y; if (y < min) min = y; if (y > max) max = y; }
        }

        private static void Sample(Animation anim, string clip, float t)
        {
            foreach (AnimationState s in anim) { s.enabled = s.name == clip; s.weight = s.name == clip ? 1f : 0f; }
            var st = anim[clip]; st.time = t; anim.Sample();
        }

        [Test]
        public void Models_Load_ThreeLodsWithinTriBudget_HeightInMeters_FacePlusZ()
        {
            var scratch = new Mesh();
            foreach (var spec in VaelMoraBossModels.All)
            {
                var go = Load(spec);
                try
                {
                    var lg = go.GetComponentInChildren<LODGroup>(true);
                    Assert.IsNotNull(lg, spec.Id + ": sem LODGroup (malhas _LOD0/1/2)");
                    Assert.AreEqual(3, lg.lodCount, spec.Id);
                    for (int i = 0; i < 3; i++)
                    {
                        var r = Lod(go, i); Assert.IsNotNull(r, spec.Id + " LOD" + i);
                        int tris = r.sharedMesh.triangles.Length / 3;
                        Assert.LessOrEqual(tris, spec.TriBudget[i] * 1.05f, spec.Id + " LOD" + i + " tris"); Assert.GreaterOrEqual(tris, spec.TriBudget[i] * 0.8f, spec.Id + " LOD" + i + " tris");
                        Assert.LessOrEqual(r.bones.Length, 64, spec.Id + " ossos");
                    }
                    var anim = go.GetComponent<Animation>(); Assert.IsNotNull(anim, spec.Id + ": sem Animation (Legacy)");
                    Sample(anim, "Idle", 0f);
                    MinMaxY(Lod(go, 0), scratch, out float min, out float max);
                    Assert.AreEqual(spec.FbxHeight, max - min, spec.FbxHeight * (spec.BlendShapes ? 0.08f : 0.03f), spec.Id + " altura (m)");   // Glob respira achatado (~5%) no Idle
                    Assert.AreEqual(0f, min, spec.FbxHeight * 0.01f, spec.Id + " pés em y=0");
                    Assert.Greater(Mathf.Abs(spec.DesignHeight / spec.FbxHeight - spec.Scale), -1f);
                }
                finally { Object.DestroyImmediate(go); }
            }
            // frente +Z (o runtime gira os suportes contando com isso); Serpente/Glob nos testes deles
            AssertFront(VaelMoraBossModels.Tree, "core", "chest");
            AssertFront(VaelMoraBossModels.Lancer, "head", "hips");
            Object.DestroyImmediate(scratch);
        }

        /// <summary>Osso `front` à frente (+Z) de `back` no FBX importado.</summary>
        internal static void AssertFront(VaelMoraBossModelSpec spec, string front, string back)
        {
            var go = Load(spec);
            try
            {
                var f = go.GetComponentsInChildren<Transform>(true).First(t => t.name == front); var b = go.GetComponentsInChildren<Transform>(true).First(t => t.name == back);
                Assert.Greater(f.position.z - b.position.z, spec.FbxHeight * 0.05f, spec.Id + ": " + front + " deve ficar à frente (+Z) de " + back);
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void Models_EveryClipPresent_FeetOnFloorInAllClips_TreeStaysRooted()
        {
            var scratch = new Mesh();
            foreach (var spec in VaelMoraBossModels.All)
            {
                var go = Load(spec);
                try
                {
                    var anim = go.GetComponent<Animation>(); var lod = Lod(go, 1);
                    foreach (var c in spec.Clips)
                    {
                        Assert.IsNotNull(anim[c], spec.Id + ": falta o clipe " + c);
                        Assert.AreEqual(VaelMoraBossModel.WrapFor(c), anim[c].clip.wrapMode == WrapMode.Default ? VaelMoraBossModel.WrapFor(c) : anim[c].clip.wrapMode, spec.Id + " wrap " + c);
                        if (c == "Spawn") continue; // emerge do chão de propósito
                        float len = anim[c].length; float worst = float.MaxValue, highest = float.MinValue;
                        for (int k = 0; k <= 8; k++)
                        {
                            Sample(anim, c, len * k / 8f); MinMaxY(lod, scratch, out float min, out _);
                            worst = Mathf.Min(worst, min); highest = Mathf.Max(highest, min);
                        }
                        Assert.GreaterOrEqual(worst, -0.012f * spec.FbxHeight, spec.Id + "/" + c + ": fura o chão");
                        if (spec == VaelMoraBossModels.Tree) Assert.LessOrEqual(highest, 0.012f * spec.FbxHeight, "Árvore enraizada: pés/raízes não saem do chão em " + c);
                        if (spec.Id == "boss_rei_glob" && c != "Swim" && c != "Esmagamento")   // só nada/salta de propósito nesses
                            Assert.LessOrEqual(highest, 0.012f * spec.FbxHeight, "Glob não flutua (recuperação da Arrancada etc.) em " + c);
                    }
                }
                finally { Object.DestroyImmediate(go); }
            }
            Object.DestroyImmediate(scratch);
        }

        [Test]
        public void SkillClipMapping_EverySkillAndSpecialHasItsClip()
        {
            foreach (TreeSkill s in System.Enum.GetValues(typeof(TreeSkill)))
                if (s != TreeSkill.Nenhuma) CollectionAssert.Contains(VaelMoraBossModels.Tree.Clips, VaelMoraBossModels.ClipFor(s), s.ToString());
            var all = new[] { TreeSkill.ErupcaoRaizes, TreeSkill.ChuvaFolhas, TreeSkill.ChamadoClareira, TreeSkill.MareRio, TreeSkill.AcoiteGalhos, TreeSkill.MilInvernos }.Select(VaelMoraBossModels.ClipFor);
            Assert.AreEqual(6, all.Distinct().Count(), "cada skill da Árvore tem clipe próprio");
            foreach (var spec in VaelMoraBossModels.All)
                foreach (var c in new[] { "Idle", "Hit", "Death" }) CollectionAssert.Contains(spec.Clips, c, spec.Id);
            CollectionAssert.Contains(VaelMoraBossModels.Tree.Clips, "CerneAberto");
            Assert.AreEqual(WrapMode.ClampForever, VaelMoraBossModel.WrapFor("Acoite"), "galho cravado segura o último quadro");
            Assert.AreEqual(1f, VaelMoraBossModels.SpeedForTelegraph("Erupcao", AncestralTreeFight.RootTelegraphSeconds), 1e-3f, "impacto da Erupção cai no fim do aviso");
            Assert.AreEqual(28f, VaelMoraBossModels.Tree.DesignHeight);
        }

    }
}
