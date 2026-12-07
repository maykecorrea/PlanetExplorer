using System.Collections.Generic;
using NUnit.Framework;
using PlanetDiscover.Presentation;
using UnityEngine;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Idles Legacy autorados no Blender para os monstros (Resources/Animations/Monsters/Idle_Authored_&lt;modelo&gt;):
    /// clip presente, Legacy e em loop; o controlador toca ele como "Idle"; parte da pose do Idle original; ao longo do ciclo a malha
    /// não afunda nem flutua (pé no chão), mantém a escala do modelo, fecha o loop e respira (amplitude visível, sem explodir).
    /// Limites em fração da altura da malha (os modelos têm escalas de importação diferentes; o jogo escala na cena).
    /// </summary>
    public class MonsterAuthoredIdleTests
    {
        static readonly string[] Ids =
        {
            "monster_abyssal_eye", "monster_abyssal_paladin", "monster_anu_titan", "monster_eclipse_hollow_knight", "monster_iron_general",
            "monster_mecha_bee", "monster_mecha_flamingo", "monster_mecha_frog", "monster_mecha_raccoon", "monster_mechanical_dragon",
            "monster_obsidian_hound", "monster_photon_scorpion", "monster_rift_reaper", "monster_shadow_inquisitor", "monster_shroom_warden",
            "monster_slag_hound", "monster_venom_stalker", "monster_void_beetle", "monster_carnivore_plant", "monster_crystal_wyvern",
        };
        static readonly HashSet<string> Hover = new HashSet<string> { "monster_abyssal_eye" };

        static IEnumerable<string> AuthoredIds() => Ids;

        static void MeshStats(GameObject go, out float minY, out float height, out List<Vector3> verts)
        {
            minY = float.PositiveInfinity; float maxY = float.NegativeInfinity; verts = new List<Vector3>();
            foreach (var smr in go.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                // BakeMesh(m, true) devolve os vértices no espaço local do SMR com a escala dele (Unity 6000.3): o mundo é localToWorld.
                // Com TRS(pos, rot, 1) a malha dos rigs "Esqueleto" (SMR com escala 36..67) saía 1/60 do tamanho e o teste media só as peças
                // MeshFilter (martelo, vara, dentes): era isso o "idle parado" do iron_general/rift_reaper e o "pé fora do chão" do slag_hound.
                var m = new Mesh(); smr.BakeMesh(m, true);
                var mx = smr.transform.localToWorldMatrix;
                foreach (var v in m.vertices)
                {
                    var w = mx.MultiplyPoint3x4(v); verts.Add(w);
                    if (w.y < minY) minY = w.y; if (w.y > maxY) maxY = w.y;
                }
                Object.DestroyImmediate(m);
            }
            foreach (var mf in go.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null) continue;
                foreach (var v in mf.sharedMesh.vertices)
                {
                    var w = mf.transform.TransformPoint(v); verts.Add(w);
                    if (w.y < minY) minY = w.y; if (w.y > maxY) maxY = w.y;
                }
            }
            height = maxY - minY;
        }

        [TestCaseSource(nameof(AuthoredIds))]
        public void AuthoredIdle_ClipLegacyLoop_FeetOnGround_Breathes(string id)
        {
            var clip = Resources.Load<AnimationClip>(MonsterAnimationController.AuthoredIdleResourceFolder + "Idle_Authored_" + id);
            Assert.IsNotNull(clip, $"{id}: sem Idle_Authored em Resources/Animations/Monsters");
            Assert.IsTrue(clip.legacy, $"{id}: o idle autorado tem de ser Legacy");
            Assert.Greater(clip.length, 0.5f, $"{id}: clip curto demais");

            var prefab = Resources.Load<GameObject>("Models/Monsters/" + id);
            Assert.IsNotNull(prefab, id);
            var inst = Object.Instantiate(prefab);
            try
            {
                var anim = inst.GetComponent<Animation>() ?? inst.GetComponentInChildren<Animation>(true);
                Assert.IsNotNull(anim, $"{id}: sem Animation Legacy");
                Assert.IsNotNull(anim["Idle"], $"{id}: sem o Idle original (base da pose)");
                var baseClip = anim["Idle"].clip;
                var ctrl = inst.AddComponent<MonsterAnimationController>();
                ctrl.Initialize(id);
                Assert.IsTrue(ctrl.HasAuthoredIdle, $"{id}: controlador não registrou o idle autorado");
                Assert.AreEqual(WrapMode.Loop, anim[MonsterAnimationController.AuthoredIdleClipName].wrapMode, $"{id}: idle autorado não está em loop");
                Assert.IsTrue(anim.IsPlaying(MonsterAnimationController.AuthoredIdleClipName), $"{id}: \"Idle\" não toca o idle autorado");

                var animGo = anim.gameObject;
                baseClip.SampleAnimation(animGo, 0f);
                MeshStats(inst, out float baseMin, out float baseH, out var vb);

                clip.SampleAnimation(animGo, 0f); MeshStats(inst, out _, out _, out var v0);
                // a pose de base é a do Idle original (1º quadro): o idle autorado não pode desmontar a silhueta (perna longe do pé etc.)
                float dev = 0f; int nd = 0; for (int k = 0; k < vb.Count; k += 7) { dev += (v0[k] - vb[k]).magnitude; nd++; }
                dev /= Mathf.Max(1, nd);
                float lo = float.PositiveInfinity, hi = float.NegativeInfinity, hmin = float.PositiveInfinity, hmax = 0f, amp = 0f;
                const int S = 24;
                for (int i = 0; i <= S; i++)
                {
                    clip.SampleAnimation(animGo, clip.length * i / S);
                    MeshStats(inst, out float mn, out float h, out var vi);
                    lo = Mathf.Min(lo, mn - baseMin); hi = Mathf.Max(hi, mn - baseMin);
                    hmin = Mathf.Min(hmin, h); hmax = Mathf.Max(hmax, h);
                    for (int k = 0; k < vi.Count; k += 7) amp = Mathf.Max(amp, (vi[k] - v0[k]).magnitude);
                    if (i == S)
                    {
                        float loop = 0f; for (int k = 0; k < vi.Count; k += 7) loop = Mathf.Max(loop, (vi[k] - v0[k]).magnitude);
                        Assert.Less(loop, 0.002f * baseH, $"{id}: o loop não fecha ({loop / baseH * 100f:F2}% da altura entre o 1º e o último quadro)");
                    }
                }
                TestContext.WriteLine($"MIDLE {id} smr={inst.GetComponentsInChildren<SkinnedMeshRenderer>(true).Length} mf={inst.GetComponentsInChildren<MeshFilter>(true).Length} n={vb.Count} baseH={baseH:F3} h=[{hmin:F3},{hmax:F3}] chao=[{lo / baseH * 100f:F2},{hi / baseH * 100f:F2}]%H amp={amp / baseH * 100f:F2}%H desvioBase={dev / baseH * 100f:F2}%H len={clip.length:F2}s");
                Assert.Less(dev, 0.03f * baseH, $"{id}: idle autorado longe da pose do Idle original (média {dev / baseH * 100f:F2}% da altura)");
                Assert.Less(Mathf.Abs(hmax / baseH - 1f), 0.05f, $"{id}: altura da malha muda com o idle ({baseH:F3} -> {hmax:F3} m): escala/eixos do clip");
                if (!Hover.Contains(id))
                {
                    Assert.Less(Mathf.Max(Mathf.Abs(lo), Mathf.Abs(hi)), 0.01f * baseH, $"{id}: pé fora do chão no idle ({lo / baseH * 100f:F2}..{hi / baseH * 100f:F2}% da altura, em relação ao Idle original)");
                }
                Assert.Greater(amp, 0.002f * baseH, $"{id}: idle parado demais (amplitude {amp / baseH * 100f:F2}% da altura)");
                Assert.Less(amp, 0.10f * baseH, $"{id}: idle exagerado (amplitude {amp / baseH * 100f:F2}% da altura)");
            }
            finally { Object.DestroyImmediate(inst); }
        }
    }
}
