using System.Collections.Generic;
using System.IO;
using System.Text;
using PlanetDiscover.Presentation;
using UnityEngine;

namespace PlanetDiscover.EditorTools
{
    /// <summary>
    /// Round 3: confere no Unity os três rigs feitos por script no Blender (Besta da Crosta, Planta Carnívora, Serpe-Cristal):
    /// hierarquia/ossos, takes Legacy, tamanho e orientação (frente = +Z, de pé = +Y), amplitude dos ossos-chave em cada clip,
    /// estabilidade da malha deformada (bounds por amostra) e a marcha procedural por cima (salto da planta, pairar da serpe).
    /// Saída: /var/tmp/locomotion_caps/rigs_check.csv + rigs_check.txt
    /// </summary>
    public static class RiggedMonsterCheck
    {
        private const string Root = "/var/tmp/locomotion_caps";

        private sealed class Spec
        {
            public string Path; public bool Flyer; public string[] KeyBones;
            public Spec(string p, bool f, params string[] k) { Path = p; Flyer = f; KeyBones = k; }
        }

        private static readonly Spec[] Specs =
        {
            new Spec("Models/KharDun/monster_besta_crosta", false, "Head", "Jaw", "Tail5", "Leg_FL_Foot", "Leg_BR_Foot"),
            new Spec("Models/Monsters/monster_carnivore_plant", false, "Bulb", "Jaw_A", "Jaw_B", "Leaf_1_2", "Vine_1_6"),
            new Spec("Models/Monsters/monster_crystal_wyvern", true, "Head", "Neck2", "Wing_L_Finger", "Wing_R_Finger", "Wing_L_Hand"),
        };

        public static void Run()
        {
            var csv = new StringBuilder("model,clip,length_s,key_bone,range_m,bounds_min_m,bounds_max_m,bounds_ratio\n");
            var txt = new StringBuilder();
            int fails = 0;
            foreach (var s in Specs)
            {
                try { fails += Check(s, csv, txt); }
                catch (System.Exception e) { fails++; txt.AppendLine($"{s.Path}: EXCEPTION {e}"); }
            }
            txt.AppendLine(fails == 0 ? "RESULTADO OK" : $"RESULTADO {fails} FALHA(S)");
            File.WriteAllText(Path.Combine(Root, "rigs_check.csv"), csv.ToString());
            File.WriteAllText(Path.Combine(Root, "rigs_check.txt"), txt.ToString());
            Debug.Log("[RiggedMonsterCheck]\n" + txt);
            if (Application.isBatchMode) UnityEditor.EditorApplication.Exit(fails == 0 ? 0 : 1);
        }

        private static int Check(Spec s, StringBuilder csv, StringBuilder txt)
        {
            int fails = 0;
            var prefab = Resources.Load<GameObject>(s.Path);
            if (prefab == null) { txt.AppendLine($"{s.Path}: NÃO CARREGOU"); return 1; }
            var go = Object.Instantiate(prefab);
            try
            {
                string name = System.IO.Path.GetFileName(s.Path);
                var smrs = go.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                var anim = go.GetComponentInChildren<Animation>(true);
                var bones = new HashSet<Transform>(); foreach (var r in smrs) foreach (var b in r.bones) if (b != null) bones.Add(b);
                Bounds b0 = WorldMeshBounds(go);
                txt.AppendLine($"== {name}: SMR={smrs.Length} ossos={bones.Count} Animation={(anim != null ? anim.GetClipCount() : -1)} " +
                               $"bounds={b0.size.x:F2}x{b0.size.y:F2}x{b0.size.z:F2} centro={b0.center} wantsGait={ProceduralRiglessGait.WantsGait(go, s.Flyer)}");
                var old = Resources.Load<GameObject>("RigRef/" + name + "_old");
                if (old != null)
                {
                    var og = Object.Instantiate(old);
                    Bounds ob = WorldMeshBounds(og);
                    Object.DestroyImmediate(og);
                    Vector3 ra = new Vector3(b0.size.x / Mathf.Max(1e-5f, ob.size.x), b0.size.y / Mathf.Max(1e-5f, ob.size.y), b0.size.z / Mathf.Max(1e-5f, ob.size.z));
                    txt.AppendLine($"  modelo antigo bounds={ob.size.x:F2}x{ob.size.y:F2}x{ob.size.z:F2} centro={ob.center} razão novo/antigo={ra.x:F3},{ra.y:F3},{ra.z:F3}");
                    if (Mathf.Abs(ra.x - 1f) > 0.08f || Mathf.Abs(ra.y - 1f) > 0.08f || Mathf.Abs(ra.z - 1f) > 0.08f) { txt.AppendLine("   FALHA: tamanho/orientação diferente do modelo antigo"); fails++; }
                }
                else txt.AppendLine("  (sem RigRef do modelo antigo)");
                if (smrs.Length == 0 || anim == null || anim.GetClipCount() == 0) { txt.AppendLine("  FALHA: sem SkinnedMeshRenderer/Animation"); fails++; }
                // orientação: cabeça (ou bulbo) à frente (+Z) e acima do chão
                var head = Find(go.transform, s.KeyBones[0]);
                if (head != null)
                {
                    Vector3 lp = go.transform.InverseTransformPoint(head.position);
                    txt.AppendLine($"  {s.KeyBones[0]} local={lp}");
                }
                var keys = new List<Transform>(); foreach (var k in s.KeyBones) { var t = Find(go.transform, k); if (t != null) keys.Add(t); else { txt.AppendLine($"  FALHA: osso {k} não existe"); fails++; } }
                var baked = new Mesh();
                foreach (AnimationState st in anim)
                {
                    var clip = st.clip; int N = 24;
                    var mins = new Vector3[keys.Count]; var maxs = new Vector3[keys.Count];
                    for (int k = 0; k < keys.Count; k++) { mins[k] = Vector3.one * 1e9f; maxs[k] = -Vector3.one * 1e9f; }
                    float bmin = 1e9f, bmax = 0f;
                    for (int i = 0; i <= N; i++)
                    {
                        clip.SampleAnimation(go, clip.length * i / N);
                        for (int k = 0; k < keys.Count; k++) { Vector3 p = go.transform.InverseTransformPoint(keys[k].position); mins[k] = Vector3.Min(mins[k], p); maxs[k] = Vector3.Max(maxs[k], p); }
                        foreach (var r in smrs)
                        {
                            r.BakeMesh(baked, true); var bb = baked.bounds; float sz = bb.size.magnitude;
                            if (r == Main(smrs)) { bmin = Mathf.Min(bmin, sz); bmax = Mathf.Max(bmax, sz); }
                        }
                    }
                    float ratio = bmax / Mathf.Max(1e-5f, bmin);
                    for (int k = 0; k < keys.Count; k++)
                        csv.AppendLine($"{name},{st.name},{clip.length:F3},{keys[k].name},{(maxs[k] - mins[k]).magnitude:F3},{bmin:F3},{bmax:F3},{ratio:F3}");
                    txt.AppendLine($"  clip {st.name} {clip.length:F2}s loop={clip.isLooping} malha {bmin:F2}..{bmax:F2} (x{ratio:F2})");
                    if (ratio > 1.6f) { txt.AppendLine("   FALHA: malha deforma demais (explosão?)"); fails++; }
                }
                Object.DestroyImmediate(baked);
                // marcha procedural por cima (como o PlanetSurfaceRenderer liga)
                if (System.IO.Path.GetFileName(s.Path) != "monster_besta_crosta")
                {
                    var gait = ProceduralRiglessGait.Attach(go, s.Flyer ? ProceduralRiglessGait.Mode.Hover : ProceduralRiglessGait.Mode.Hop);
                    float dt = 1f / 60f; float minY = 1e9f, maxY = -1e9f; Vector3 v0 = gait.Visual.position;
                    for (int f = 0; f < 180; f++)
                    {
                        go.transform.position += go.transform.forward * 1.2f * dt;
                        gait.Tick(dt);
                        float y = gait.Visual.position.y; minY = Mathf.Min(minY, y); maxY = Mathf.Max(maxY, y);
                    }
                    Vector3 lag = go.transform.position - gait.Visual.position; lag.y = 0f;
                    txt.AppendLine($"  gait {gait.GaitMode} rigged={gait.IsRigged} visualY {minY:F2}..{maxY:F2} atraso_horizontal={lag.magnitude:F2}m");
                    if (!gait.IsRigged) { txt.AppendLine("   FALHA: marcha não pegou o nó do esqueleto"); fails++; }
                }
            }
            finally { Object.DestroyImmediate(go); }
            return fails;
        }

        /// <summary>Bounds de mundo dos vértices na pose de bind (sem confiar no localBounds do SMR).</summary>
        private static Bounds WorldMeshBounds(GameObject go)
        {
            bool has = false; var b = new Bounds();
            var tmp = new Mesh();
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                Vector3[] vs; Matrix4x4 m;
                if (r is SkinnedMeshRenderer sk) { if (sk.sharedMesh == null) continue; vs = sk.sharedMesh.vertices; m = sk.transform.localToWorldMatrix; } // pose de bind (o nó padrão do FBX vem no 1º quadro de um take)
                else { var mf = r.GetComponent<MeshFilter>(); if (mf == null || mf.sharedMesh == null) continue; vs = mf.sharedMesh.vertices; m = r.transform.localToWorldMatrix; }
                foreach (var v in vs) { var w = m.MultiplyPoint3x4(v); if (!has) { b = new Bounds(w, Vector3.zero); has = true; } else b.Encapsulate(w); }
            }
            Object.DestroyImmediate(tmp);
            return b;
        }

        private static SkinnedMeshRenderer Main(SkinnedMeshRenderer[] smrs)
        {
            foreach (var r in smrs) if (r.name.StartsWith("Sphere")) return r; // planta: bulbo
            return smrs[0];
        }

        private static Transform Find(Transform r, string n)
        {
            foreach (var t in r.GetComponentsInChildren<Transform>(true)) if (t.name == n) return t;
            return null;
        }
    }
}
