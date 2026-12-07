using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace PlanetDiscover.Tests.EditMode
{
    // Diagnóstico temporário (só na bancada): caminhos das curvas, ossos do SMR e onde a malha se move/afunda.
    public class MonsterIdleDiag
    {
        static readonly string[] Ids = { "monster_iron_general", "monster_rift_reaper", "monster_slag_hound", "monster_obsidian_hound", "monster_anu_titan", "monster_mecha_frog" };
        static IEnumerable<string> I() => Ids;
        static string Path(Transform t, Transform root) { var s = t.name; while (t.parent != null && t.parent != root) { t = t.parent; s = t.name + "/" + s; } return s; }

        [TestCaseSource(nameof(I))]
        public void Dump(string id)
        {
            var clip = Resources.Load<AnimationClip>("Animations/Monsters/Idle_Authored_" + id);
            var inst = Object.Instantiate(Resources.Load<GameObject>("Models/Monsters/" + id));
            var sb = new System.Text.StringBuilder();
            try
            {
                var anim = inst.GetComponentInChildren<Animation>(true); var go = anim.gameObject; var root = go.transform;
                sb.AppendLine($"DIAG {id} animGo={go.name} root={inst.name} children=[{string.Join(",", root.Cast<Transform>().Select(c => c.name + "@s" + c.localScale.x.ToString("F4") + "r" + c.localRotation.eulerAngles.ToString("F1")))}]");
                var binds = AnimationUtility.GetCurveBindings(clip);
                var paths = binds.Select(b => b.path).Distinct().ToList();
                int miss = paths.Count(p => root.Find(p) == null);
                sb.AppendLine($"DIAG {id} paths={paths.Count} missing={miss} ex=[{string.Join(" | ", paths.Where(p => root.Find(p) == null).Take(4))}] props=[{string.Join(",", binds.Select(b => b.propertyName).Distinct())}]");
                var animated = new HashSet<Transform>(paths.Select(p => root.Find(p)).Where(t => t != null));
                foreach (var smr in inst.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    var bw = smr.sharedMesh.boneWeights; var dom = new Dictionary<int, int>();
                    foreach (var w in bw) { dom.TryGetValue(w.boneIndex0, out int c); dom[w.boneIndex0] = c + 1; }
                    var top = dom.OrderByDescending(kv => kv.Value).Take(6).Select(kv => { var b = kv.Key < smr.bones.Length ? smr.bones[kv.Key] : null; return $"{(b ? Path(b, root) : "null")}:{kv.Value}:{(b && animated.Contains(b) ? "A" : "-")}"; });
                    sb.AppendLine($"DIAG {id} SMR {Path(smr.transform, root)} bones={smr.bones.Length} nullBones={smr.bones.Count(b => b == null)} notAnimated={smr.bones.Count(b => b && !animated.Contains(b))} root={(smr.rootBone ? smr.rootBone.name : "-")} bw={bw.Length} verts={smr.sharedMesh.vertexCount} dom=[{string.Join(" ", top)}] lossy={smr.transform.lossyScale.x:F4}");
                }
                foreach (var smr in inst.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    var bt = smr.bones.Where(b => b).Select(b => b.position).ToList();
                    var bmin = bt.Aggregate(Vector3.positiveInfinity, Vector3.Min); var bmax = bt.Aggregate(Vector3.negativeInfinity, Vector3.Max);
                    var m1 = new Mesh(); smr.BakeMesh(m1, true); var m2 = new Mesh(); smr.BakeMesh(m2, false);
                    var trs = Matrix4x4.TRS(smr.transform.position, smr.transform.rotation, Vector3.one);
                    System.Func<IEnumerable<Vector3>, string> bb = vs => { var l = vs.ToList(); return $"[{l.Aggregate(Vector3.positiveInfinity, Vector3.Min).ToString("F3")}..{l.Aggregate(Vector3.negativeInfinity, Vector3.Max).ToString("F3")}]"; };
                    var bp = smr.sharedMesh.bindposes; float bpErr = 0f;
                    for (int i = 0; i < Mathf.Min(bp.Length, smr.bones.Length); i++) { if (!smr.bones[i]) continue; var M = smr.transform.worldToLocalMatrix * smr.bones[i].localToWorldMatrix * bp[i]; bpErr = Mathf.Max(bpErr, (M.GetColumn(3) - new Vector4(0, 0, 0, 1)).magnitude, (M.GetColumn(0) - new Vector4(1, 0, 0, 0)).magnitude); }
                    sb.AppendLine($"DIAGS {id} {smr.name} enabled={smr.enabled} active={smr.gameObject.activeInHierarchy} bindposes={bp.Length} bpErrRest={bpErr:F4} bonesAABB={bmin.ToString("F3")}..{bmax.ToString("F3")} rendBounds={smr.bounds.min.ToString("F3")}..{smr.bounds.max.ToString("F3")} bakeTrue_TRS1={bb(m1.vertices.Select(v => trs.MultiplyPoint3x4(v)))} bakeTrue_L2W={bb(m1.vertices.Select(v => smr.transform.localToWorldMatrix.MultiplyPoint3x4(v)))} bakeFalse_L2W={bb(m2.vertices.Select(v => smr.transform.localToWorldMatrix.MultiplyPoint3x4(v)))} bakeFalse_TRS1={bb(m2.vertices.Select(v => trs.MultiplyPoint3x4(v)))} shared_L2W={bb(smr.sharedMesh.vertices.Select(v => smr.transform.localToWorldMatrix.MultiplyPoint3x4(v)))}");
                    Object.DestroyImmediate(m1); Object.DestroyImmediate(m2);
                }
                foreach (var mf in inst.GetComponentsInChildren<MeshFilter>(true)) sb.AppendLine($"DIAG {id} MF {Path(mf.transform, root)} lossy={mf.transform.lossyScale.ToString("F4")}");
                // poses: ossos (pos relativa à raiz) em rest, Idle original t0 e autorado t0/t25%
                var bones = go.GetComponentsInChildren<Transform>(true).Where(t => t.name.StartsWith("Bone")).ToList();
                var rest = bones.ToDictionary(b => b, b => root.InverseTransformPoint(b.position));
                anim["Idle"].clip.SampleAnimation(go, 0f); var p0 = bones.ToDictionary(b => b, b => root.InverseTransformPoint(b.position));
                clip.SampleAnimation(go, 0f); var a0 = bones.ToDictionary(b => b, b => root.InverseTransformPoint(b.position));
                clip.SampleAnimation(go, clip.length * 0.25f); var a1 = bones.ToDictionary(b => b, b => root.InverseTransformPoint(b.position));
                foreach (var b in bones.Take(80))
                    sb.AppendLine($"DIAGB {id} {b.name} par={b.parent.name} rest={rest[b].ToString("F3")} idle0={p0[b].ToString("F3")} auth0={a0[b].ToString("F3")} auth25={a1[b].ToString("F3")} ls={b.localScale.x:F3}");
                // onde está o ponto mais baixo e o maior deslocamento, por renderer
                anim["Idle"].clip.SampleAnimation(go, 0f);
                var baseV = Bake(inst);
                for (int i = 0; i <= 8; i++)
                {
                    clip.SampleAnimation(go, clip.length * i / 8);
                    var v = Bake(inst);
                    var line = string.Join(" ", v.Keys.Select(k => { var bb = baseV[k]; var vv = v[k]; float mn = vv.Min(x => x.y), bmn = bb.Min(x => x.y); float mx = 0; for (int j = 0; j < vv.Count; j += 5) mx = Mathf.Max(mx, (vv[j] - bb[j]).magnitude); return $"{k}:minY={mn:F3}(base {bmn:F3}) maxD={mx:F3}"; }));
                    sb.AppendLine($"DIAGF {id} t={i}/8 {line}");
                }
            }
            finally { Object.DestroyImmediate(inst); }
            Debug.Log(sb.ToString()); TestContext.WriteLine(sb.ToString());
        }

        static Dictionary<string, List<Vector3>> Bake(GameObject go)
        {
            var d = new Dictionary<string, List<Vector3>>();
            foreach (var smr in go.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            { var m = new Mesh(); smr.BakeMesh(m, true); var mx = Matrix4x4.TRS(smr.transform.position, smr.transform.rotation, Vector3.one); d[smr.name] = m.vertices.Select(v => mx.MultiplyPoint3x4(v)).ToList(); Object.DestroyImmediate(m); }
            foreach (var mf in go.GetComponentsInChildren<MeshFilter>(true)) if (mf.sharedMesh) d["mf_" + mf.name] = mf.sharedMesh.vertices.Select(v => mf.transform.TransformPoint(v)).ToList();
            return d;
        }
    }
}
