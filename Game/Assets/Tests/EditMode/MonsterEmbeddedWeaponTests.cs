using System.Collections.Generic;
using NUnit.Framework;
using PlanetDiscover.Presentation;
using UnityEngine;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Arma embutida do FBX presa na mão (iron_general: martelo; rift_reaper: vara): filha do osso da mão; a pega autorada
    /// fica no punho (≤ 3 cm) em todos os quadros de Idle, Idle_Authored, Walk, Attack, Skill, Hit e Death; nenhum clipe
    /// mexe na arma (a pose local dela não muda); e ela anda junto com a mão (no Attack e no Walk ela se move no mundo).
    /// </summary>
    public class MonsterEmbeddedWeaponTests
    {
        static IEnumerable<string> Ids() { foreach (var g in MonsterEmbeddedWeaponGrips.All) yield return g.ModelId; }

        [TestCaseSource(nameof(Ids))]
        public void EmbeddedWeapon_FollowsHand_InAllClips(string id)
        {
            Assert.IsTrue(MonsterEmbeddedWeaponGrips.TryGet(id, out var g));
            var inst = Object.Instantiate(Resources.Load<GameObject>("Models/Monsters/" + id));
            try
            {
                var anim = inst.GetComponentInChildren<Animation>(true);
                var weapon = MonsterEmbeddedWeaponGrips.FindDeep(inst.transform, g.Weapon);
                var hand = MonsterEmbeddedWeaponGrips.FindDeep(inst.transform, g.HandBone);
                Assert.IsNotNull(weapon, id); Assert.IsNotNull(hand, id);
                Assert.AreEqual(hand, weapon.parent, $"{id}: '{g.Weapon}' não é filha de {g.HandBone} (está em {weapon.parent?.name})");

                // em repouso: pega (posição original + deslocamento autorado) no punho
                var root = inst.transform;
                Vector3 gripInWeapon = weapon.InverseTransformPoint(root.TransformPoint(g.PalmRoot));
                Vector3 palmInHand = hand.InverseTransformPoint(root.TransformPoint(g.PalmRoot));
                var ctrl = inst.AddComponent<MonsterAnimationController>(); ctrl.Initialize(id);
                Assert.IsTrue(ctrl.HasAuthoredIdle, id);

                // vértices da malha que seguem a mão (osso dominante = mão ou dedos): a pega tem de estar dentro do punho
                var smr = inst.GetComponentInChildren<SkinnedMeshRenderer>(true);
                var handSet = new HashSet<Transform>(hand.GetComponentsInChildren<Transform>(true));
                var bw = smr.sharedMesh.boneWeights; var handVerts = new List<int>();
                for (int k = 0; k < bw.Length; k++) if (handSet.Contains(smr.bones[bw[k].boneIndex0])) handVerts.Add(k);
                Assert.Greater(handVerts.Count, 20, $"{id}: poucos vértices na mão {g.HandBone}");
                var baked = new Mesh();

                Vector3 lp = weapon.localPosition; Quaternion lr = weapon.localRotation; Vector3 ls = weapon.localScale;
                var names = new List<string>();
                foreach (AnimationState s in anim) names.Add(s.name);
                foreach (var need in new[] { "Idle", "Walk", "Attack", "Death", MonsterAnimationController.AuthoredIdleClipName })
                    Assert.Contains(need, names, $"{id}: sem o clipe {need}");
                foreach (var name in names)
                {
                    var clip = anim[name].clip; float maxGap = 0f, travel = 0f, maxSkin = 0f; Vector3? first = null;
                    for (int i = 0; i <= 12; i++)
                    {
                        clip.SampleAnimation(anim.gameObject, clip.length * i / 12f);
                        Assert.Less((weapon.localPosition - lp).magnitude, 1e-4f, $"{id} {name}: o clipe mexe na posição local da arma");
                        Assert.Less(Quaternion.Angle(weapon.localRotation, lr), 0.01f, $"{id} {name}: o clipe gira a arma");
                        Assert.Less((weapon.localScale - ls).magnitude, 1e-4f, $"{id} {name}: o clipe escala a arma");
                        Vector3 grip = weapon.TransformPoint(gripInWeapon), palm = hand.TransformPoint(palmInHand);
                        maxGap = Mathf.Max(maxGap, (grip - palm).magnitude);
                        smr.BakeMesh(baked, true); var vs = baked.vertices; var l2w = smr.transform.localToWorldMatrix; float near = float.MaxValue;
                        foreach (int k in handVerts) near = Mathf.Min(near, (l2w.MultiplyPoint3x4(vs[k]) - grip).magnitude);
                        maxSkin = Mathf.Max(maxSkin, near);
                        if (first == null) first = grip; else travel = Mathf.Max(travel, (grip - first.Value).magnitude);
                    }
                    TestContext.WriteLine($"MWPN {id} {name} pega-punho max={maxGap * 100f:F2}cm pega-malha da mão max={maxSkin * 100f:F1}cm deslocamento da pega={travel * 100f:F1}cm");
                    Assert.Less(maxGap, 0.03f, $"{id} {name}: a pega sai do punho ({maxGap * 100f:F1} cm)");
                    Assert.Less(maxSkin, 0.08f, $"{id} {name}: a pega está fora da mão (vértice da mão mais próximo a {maxSkin * 100f:F1} cm)");
                    if (name == "Attack" || name == "Walk")
                        Assert.Greater(travel, 0.05f, $"{id} {name}: a arma não acompanha a mão ({travel * 100f:F1} cm)");
                }
            }
            finally { Object.DestroyImmediate(inst); }

        }
    }
}
