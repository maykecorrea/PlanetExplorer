using System.Collections.Generic;
using PlanetDiscover.Core.VaelMora;
using UnityEngine;
using static PlanetDiscover.Presentation.VaelMora.VaelMoraVisuals;

namespace PlanetDiscover.Presentation.VaelMora
{
    /// <summary>
    /// Serpente de Três Cabeças, PROCEDURAL (sem modelo no repo; o corpo do modelo original tinha bugs).
    /// Corpo enrolado num pilar gigante no canto NE (estático + respiração). Todo o orçamento de animação vai nos 3 pescoços.
    /// Cabeças: 0 = Passado (dourado), 1 = Presente (verde ácido), 2 = Futuro (violeta).
    /// </summary>
    public sealed class VaelMoraSerpentRig : MonoBehaviour
    {
        public const int NeckSegments = 34;
        public const float PillarRadius = 18f;
        public const float CoilRadius = 26f;
        public const float BodyTubeRadius = 6.5f;

        public enum HeadPose { Idle, Lean, Sweep, SlamWindup, Slam, Down, Spit }

        public Transform[] Heads = new Transform[3];
        public Renderer[] HeadEyes = new Renderer[3];
        public readonly List<Transform>[] NeckBones = { new List<Transform>(), new List<Transform>(), new List<Transform>() };
        public Vector3[] NeckRoots = new Vector3[3];
        public Transform Body;
        public readonly HeadPose[] Pose = new HeadPose[3];
        public readonly Vector3[] PoseTarget = new Vector3[3];
        private readonly Vector3[] _cur = new Vector3[3];
        private readonly Vector3[] _rest = new Vector3[3];
        private float _t;

        public static readonly Color[] HeadColors = { new Color(1f, 0.8f, 0.3f), new Color(0.4f, 1f, 0.35f), new Color(0.75f, 0.4f, 1f) };

        public static VaelMoraSerpentRig Build(Transform parent, VaelMoraWorld w)
        {
            var rig = parent.gameObject.AddComponent<VaelMoraSerpentRig>();
            var b = VaelMoraLayout.SerpentBodyBase;
            float h = VaelMoraLayout.SerpentBodyHeight;
            var pillarMat = Basalt;
            Prim(PrimitiveType.Cylinder, "Giant_Pillar_Corner", parent, new Vector3(b.X, h * 0.5f, b.Z), new Vector3(PillarRadius * 2f, h * 0.5f, PillarRadius * 2f), pillarMat, true);
            w.PlaceholderLog.Add("covil_pilar_gigante: procedural");
            // corpo: tubo helicoidal em volta do pilar (4 voltas), malha procedural
            var scale = Lit("serpent_scale", new Color(0.18f, 0.24f, 0.2f), 0.55f, 0.1f);
            var bodyGo = new GameObject("Serpent_Body_Coiled_PROC");
            bodyGo.transform.SetParent(parent, false);
            bodyGo.AddComponent<MeshFilter>().sharedMesh = HelixTube(new Vector3(b.X, 0f, b.Z), CoilRadius, 4f, 6f, h * 0.62f, BodyTubeRadius, 240, 16);
            bodyGo.AddComponent<MeshRenderer>().sharedMaterial = scale;
            bodyGo.AddComponent<MeshCollider>().sharedMesh = bodyGo.GetComponent<MeshFilter>().sharedMesh;
            rig.Body = bodyGo.transform;
            w.PlaceholderLog.Add("boss_serpente_tres_cabecas (corpo): procedural");
            // saída dos pescoços: topo da espiral, virado para o altar
            var toAltar = new Vector3(VaelMoraLayout.SerpentAltar.X - b.X, 0f, VaelMoraLayout.SerpentAltar.Z - b.Z).normalized;
            var side = Vector3.Cross(Vector3.up, toAltar);
            var neckBase = new Vector3(b.X, h * 0.62f, b.Z) + toAltar * CoilRadius;
            var headMats = new Material[3];
            for (int i = 0; i < 3; i++)
            {
                headMats[i] = Lit("serpent_eye_" + i, HeadColors[i], 0.8f, 0f, HeadColors[i] * 3f);
                rig.NeckRoots[i] = neckBase + side * ((i - 1) * 9f);
                var neckParent = new GameObject("Neck_" + i).transform; neckParent.SetParent(parent, false);
                for (int s = 0; s < NeckSegments; s++)
                {
                    float rad = Mathf.Lerp(BodyTubeRadius * 0.85f, 2.4f, s / (float)(NeckSegments - 1));
                    var seg = Prim(PrimitiveType.Sphere, "NeckSeg_" + s, neckParent, rig.NeckRoots[i], Vector3.one * rad * 2f, scale, false);
                    rig.NeckBones[i].Add(seg.transform);
                }
                var head = new GameObject("Head_" + (i == 0 ? "Passado" : i == 1 ? "Presente" : "Futuro")).transform;
                head.SetParent(parent, false);
                Prim(PrimitiveType.Capsule, "Skull", head, Vector3.zero, new Vector3(4.2f, 3.2f, 7.5f), scale, false, Quaternion.Euler(90f, 0f, 0f));
                Prim(PrimitiveType.Cube, "Jaw", head, new Vector3(0f, -1.6f, 1.8f), new Vector3(3.4f, 0.8f, 5.4f), scale, false);
                for (int e = -1; e <= 1; e += 2)
                {
                    var eye = Prim(PrimitiveType.Sphere, "Eye", head, new Vector3(e * 1.7f, 0.9f, 2.4f), Vector3.one * 0.8f, headMats[i], false);
                    if (e == 1) rig.HeadEyes[i] = eye.GetComponent<Renderer>();
                }
                for (int k = 0; k < 3; k++) // crista
                    Prim(PrimitiveType.Cube, "Crest_" + k, head, new Vector3(0f, 1.8f, -1.5f - k * 1.6f), new Vector3(0.3f, 1.6f - k * 0.4f, 1.2f), headMats[i], false, Quaternion.Euler(-20f, 0f, 0f));
                head.localScale = Vector3.one * 2.2f; // escala colosso: cabeça ~16 m
                rig.Heads[i] = head;
                rig._rest[i] = new Vector3(VaelMoraLayout.SerpentAltar.X, 0f, VaelMoraLayout.SerpentAltar.Z) + toAltar * -14f + side * ((i - 1) * 16f) + Vector3.up * (50f + (i == 1 ? 7f : 0f));
                rig._cur[i] = rig._rest[i];
                rig.PoseTarget[i] = rig._rest[i];
            }
            w.PlaceholderLog.Add("boss_serpente_tres_cabecas (pescoços+cabeças): procedural");
            rig.Apply();
            return rig;
        }

        public Vector3 RestPosition(int i) => _rest[i];

        public void SetPose(int i, HeadPose p, Vector3 target) { Pose[i] = p; PoseTarget[i] = target; }

        private void Update()
        {
            _t += Time.deltaTime;
            if (Body != null) // respiração: corpo estático, só "incha" levemente
            {
                float br = 1f + Mathf.Sin(_t * 0.7f) * 0.012f;
                Body.localScale = new Vector3(br, 1f, br);
                Body.localPosition = new Vector3((1f - br) * VaelMoraLayout.SerpentBodyBase.X, 0f, (1f - br) * VaelMoraLayout.SerpentBodyBase.Z);
            }
            for (int i = 0; i < 3; i++)
            {
                Vector3 goal;
                float speed;
                switch (Pose[i])
                {
                    case HeadPose.Lean: goal = PoseTarget[i]; speed = 1.6f; break;
                    case HeadPose.Sweep: goal = PoseTarget[i]; speed = 2.4f; break;
                    case HeadPose.SlamWindup: goal = PoseTarget[i] + Vector3.up * 26f; speed = 2.2f; break;
                    case HeadPose.Slam: goal = PoseTarget[i]; speed = 14f; break;
                    case HeadPose.Down: goal = PoseTarget[i]; speed = 3f; break;
                    case HeadPose.Spit: goal = PoseTarget[i]; speed = 3f; break;
                    default:
                        goal = _rest[i] + new Vector3(Mathf.Sin(_t * 0.6f + i * 2.1f) * 3f, Mathf.Sin(_t * 0.9f + i) * 2.2f, Mathf.Cos(_t * 0.5f + i) * 2f);
                        speed = 1.2f; break;
                }
                _cur[i] = Vector3.Lerp(_cur[i], goal, 1f - Mathf.Exp(-speed * Time.deltaTime));
            }
            Apply();
        }

        public void Apply()
        {
            for (int i = 0; i < 3; i++)
            {
                var root = NeckRoots[i];
                var head = _cur[i];
                // Bezier: sobe da espiral e cai na direção da cabeça (arco majestoso)
                // cobra: sobe da espiral, arqueia e chega à cabeça quase na horizontal (cabeça erguida, olhando à frente)
                var fwdH = new Vector3(head.x - root.x, 0f, head.z - root.z);
                fwdH = fwdH.sqrMagnitude > 1e-3f ? fwdH.normalized : Vector3.forward;
                var c1 = root + Vector3.up * 28f + fwdH * 4f;
                var c2 = head - fwdH * 16f + Vector3.up * 7f;
                var bones = NeckBones[i];
                for (int s = 0; s < bones.Count; s++)
                {
                    float t = s / (float)(bones.Count);
                    bones[s].position = Bez(root, c1, c2, head, t);
                }
                Heads[i].position = head;
                var tan = head - Bez(root, c1, c2, head, 0.94f);
                if (tan.sqrMagnitude > 1e-4f) Heads[i].rotation = Quaternion.LookRotation(tan.normalized, Vector3.up);
            }
        }

        private static Vector3 Bez(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float t)
        {
            float u = 1f - t;
            return u * u * u * a + 3f * u * u * t * b + 3f * u * t * t * c + t * t * t * d;
        }

        public static Mesh HelixTube(Vector3 center, float radius, float turns, float y0, float y1, float tubeR, int steps, int sides)
        {
            var verts = new List<Vector3>(); var tris = new List<int>(); var norms = new List<Vector3>();
            for (int i = 0; i <= steps; i++)
            {
                float t = i / (float)steps;
                float a = t * turns * Mathf.PI * 2f;
                float r = Mathf.Lerp(radius, radius * 0.92f, t);
                float tr = tubeR * Mathf.Lerp(0.7f, 1f, Mathf.Min(1f, t * 6f)); // cauda afina
                var p = center + new Vector3(Mathf.Cos(a) * r, Mathf.Lerp(y0, y1, t), Mathf.Sin(a) * r);
                var tangent = new Vector3(-Mathf.Sin(a) * r * turns * Mathf.PI * 2f, y1 - y0, Mathf.Cos(a) * r * turns * Mathf.PI * 2f).normalized;
                var nrm = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                var bin = Vector3.Cross(tangent, nrm).normalized;
                nrm = Vector3.Cross(bin, tangent).normalized;
                for (int s = 0; s < sides; s++)
                {
                    float b = s / (float)sides * Mathf.PI * 2f;
                    var n = nrm * Mathf.Cos(b) + bin * Mathf.Sin(b);
                    verts.Add(p + n * tr); norms.Add(n);
                }
            }
            for (int i = 0; i < steps; i++)
                for (int s = 0; s < sides; s++)
                {
                    int a0 = i * sides + s, a1 = i * sides + (s + 1) % sides, b0 = a0 + sides, b1 = a1 + sides;
                    tris.Add(a0); tris.Add(a1); tris.Add(b0); tris.Add(a1); tris.Add(b1); tris.Add(b0);
                }
            var m = new Mesh { name = "SerpentHelixBody" };
            m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            m.SetVertices(verts); m.SetNormals(norms); m.SetTriangles(tris, 0); m.RecalculateBounds();
            return m;
        }
    }
}
