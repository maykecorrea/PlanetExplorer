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
        public Transform[] Jaws = new Transform[3];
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
            var helixCenter = new Vector3(b.X, 0f, b.Z);
            bodyGo.AddComponent<MeshFilter>().sharedMesh = HelixTube(helixCenter, CoilRadius, 4f, 6f, h * 0.62f, BodyTubeRadius, 320, 20);
            bodyGo.AddComponent<MeshRenderer>().sharedMaterial = scale;
            bodyGo.AddComponent<MeshCollider>().sharedMesh = bodyGo.GetComponent<MeshFilter>().sharedMesh;
            rig.Body = bodyGo.transform;
            // placas ventrais (lado de dentro/baixo da espiral) + espinhos dorsais — uma malha cada (barato)
            var bellyMat = Lit("serpent_belly", new Color(0.62f, 0.55f, 0.36f), 0.45f, 0.05f);
            var spineMat = Lit("serpent_spine", new Color(0.09f, 0.11f, 0.10f), 0.6f, 0.2f);
            var belly = new GameObject("Serpent_BellyPlates_PROC"); belly.transform.SetParent(bodyGo.transform, false);
            belly.AddComponent<MeshFilter>().sharedMesh = HelixPlates(helixCenter, CoilRadius, 4f, 6f, h * 0.62f, BodyTubeRadius, 96, true);
            belly.AddComponent<MeshRenderer>().sharedMaterial = bellyMat;
            var spines = new GameObject("Serpent_DorsalSpines_PROC"); spines.transform.SetParent(bodyGo.transform, false);
            spines.AddComponent<MeshFilter>().sharedMesh = HelixPlates(helixCenter, CoilRadius, 4f, 6f, h * 0.62f, BodyTubeRadius, 120, false);
            spines.AddComponent<MeshRenderer>().sharedMaterial = spineMat;
            w.PlaceholderLog.Add("boss_serpente_tres_cabecas (corpo): procedural");
            // saída dos pescoços: topo da espiral, virado para o altar
            var toAltar = new Vector3(VaelMoraLayout.SerpentAltar.X - b.X, 0f, VaelMoraLayout.SerpentAltar.Z - b.Z).normalized;
            var side = Vector3.Cross(Vector3.up, toAltar);
            var neckBase = new Vector3(b.X, h * 0.62f, b.Z) + toAltar * CoilRadius;
            var headMats = new Material[3];
            for (int i = 0; i < 3; i++)
            {
                headMats[i] = Lit("serpent_eye_" + i, HeadColors[i] * 0.8f, 0.85f, 0f, HeadColors[i] * 1.15f);
                rig.NeckRoots[i] = neckBase + side * ((i - 1) * 9f);
                var neckParent = new GameObject("Neck_" + i).transform; neckParent.SetParent(parent, false);
                for (int s = 0; s < NeckSegments; s++)
                {
                    float k = s / (float)(NeckSegments - 1);
                    float rad = Mathf.Lerp(BodyTubeRadius * 0.85f, 2.2f, Mathf.Pow(k, 0.8f)); // afina até a nuca
                    var seg = Prim(PrimitiveType.Sphere, "NeckSeg_" + s, neckParent, rig.NeckRoots[i], new Vector3(rad * 2f, rad * 1.85f, rad * 2.3f), scale, false);
                    // placa ventral + espinho dorsal (filhos: seguem a orientação do pescoço em Apply)
                    Prim(PrimitiveType.Cube, "BellyPlate", seg.transform, new Vector3(0f, -0.40f, 0.02f), new Vector3(0.78f, 0.22f, 0.5f), bellyMat, false);
                    if (s % 2 == 0) Prim(PrimitiveType.Cube, "Spine", seg.transform, new Vector3(0f, 0.52f, -0.05f), new Vector3(0.07f, 0.34f, 0.32f), spineMat, false, Quaternion.Euler(-25f, 0f, 0f));
                    rig.NeckBones[i].Add(seg.transform);
                }
                var head = new GameObject("Head_" + (i == 0 ? "Passado" : i == 1 ? "Presente" : "Futuro")).transform;
                head.SetParent(parent, false);
                BuildHead(rig, i, head, scale, bellyMat, headMats[i]);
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

        /// <summary>Alinha os alvos de repouso do rig de gameplay exatamente às cabeças do modelo FBX em Idle (evita esmagar os 3 pescoços em repouso!).</summary>
        public void SyncRestPositionsToModel(Vector3 h0, Vector3 h1, Vector3 h2)
        {
            _rest[0] = _cur[0] = PoseTarget[0] = h0;
            _rest[1] = _cur[1] = PoseTarget[1] = h1;
            _rest[2] = _cur[2] = PoseTarget[2] = h2;
            for (int i = 0; i < 3; i++) Pose[i] = HeadPose.Idle;
            Apply();
        }

        /// <summary>Retorna suavemente todas as 3 cabeças ao repouso majestoso no trono.</summary>
        public void ResetAllToRest()
        {
            for (int i = 0; i < 3; i++)
            {
                Pose[i] = HeadPose.Idle;
                PoseTarget[i] = _rest[i];
            }
        }

        private void Update() => Step(Time.deltaTime);

        /// <summary>Avança poses/respiração (Update em jogo; chamado à mão em captura no editor).</summary>
        public void Step(float dt)
        {
            _t += dt;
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
                _cur[i] = Vector3.Lerp(_cur[i], goal, 1f - Mathf.Exp(-speed * dt));
                if (Jaws[i] != null)
                {
                    float open = Pose[i] == HeadPose.Spit || Pose[i] == HeadPose.SlamWindup ? 38f : (Pose[i] == HeadPose.Down ? 6f : 12f + Mathf.Sin(_t * 1.3f + i) * 4f);
                    var cur = Jaws[i].localEulerAngles.x; if (cur > 180f) cur -= 360f;
                    Jaws[i].localRotation = Quaternion.Euler(Mathf.Lerp(cur, open, 1f - Mathf.Exp(-6f * dt)), 0f, 0f);
                }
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
                    var tg = Bez(root, c1, c2, head, Mathf.Min(1f, t + 0.02f)) - Bez(root, c1, c2, head, Mathf.Max(0f, t - 0.02f));
                    if (tg.sqrMagnitude > 1e-6f)
                    {
                        // "baixo" do pescoço = barriga: aponta para o lado oposto ao arco (para baixo/frente)
                        var upHint = Vector3.Cross(Vector3.Cross(tg, Vector3.up), tg);
                        bones[s].rotation = Quaternion.LookRotation(tg.normalized, upHint.sqrMagnitude > 1e-6f ? -upHint.normalized : Vector3.up);
                    }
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

        /// <summary>Cabeça esculpida com esferas escaladas: crânio, focinho, sobrancelhas, mandíbula aberta articulada,
        /// presas, chifres, barbatanas laterais (membrana na cor da cabeça) e olhos em fenda emissivos com luz própria.</summary>
        private static void BuildHead(VaelMoraSerpentRig rig, int i, Transform head, Material scale, Material belly, Material glow)
        {
            var dark = Lit("serpent_mouth", new Color(0.25f, 0.05f, 0.06f), 0.4f);
            var tooth = Lit("serpent_tooth", new Color(0.92f, 0.9f, 0.82f), 0.6f);
            var membrane = Lit("serpent_fin_" + i, Color.Lerp(HeadColors[i], new Color(0.12f, 0.16f, 0.15f), 0.7f), 0.5f, 0f, HeadColors[i] * 0.2f);
            var slit = Lit("serpent_slit", new Color(0.02f, 0.02f, 0.02f), 0.9f);
            Prim(PrimitiveType.Sphere, "Cranium", head, new Vector3(0f, 0.45f, -0.6f), new Vector3(4.3f, 2.7f, 5.2f), scale, false);
            Prim(PrimitiveType.Sphere, "Snout", head, new Vector3(0f, 0.2f, 2.9f), new Vector3(3.1f, 1.8f, 4.8f), scale, false);
            Prim(PrimitiveType.Sphere, "SnoutTip", head, new Vector3(0f, 0.05f, 5.0f), new Vector3(2.2f, 1.3f, 2.2f), scale, false);
            for (int e = -1; e <= 1; e += 2)
            {
                Prim(PrimitiveType.Sphere, "Brow", head, new Vector3(e * 1.45f, 1.35f, 1.1f), new Vector3(1.5f, 0.75f, 2.6f), scale, false, Quaternion.Euler(0f, e * 12f, e * -10f));
                Prim(PrimitiveType.Sphere, "Nostril", head, new Vector3(e * 0.6f, 0.55f, 5.6f), new Vector3(0.35f, 0.2f, 0.35f), dark, false);
                // olho em fenda: globo emissivo + pupila vertical + luz
                // olho amendoado (alongado para trás, meio coberto pela sobrancelha) com pupila em fenda vertical
                var eye = Prim(PrimitiveType.Sphere, "Eye", head, new Vector3(e * 1.78f, 0.98f, 1.7f), new Vector3(0.32f, 0.46f, 1.25f), glow, false, Quaternion.Euler(-8f, e * 24f, e * -12f));
                Prim(PrimitiveType.Cube, "Pupil", eye.transform, new Vector3(e * 0.47f, 0f, 0.08f), new Vector3(0.14f, 0.9f, 0.16f), slit, false);
                Prim(PrimitiveType.Sphere, "EyeLid", head, new Vector3(e * 1.72f, 1.22f, 1.7f), new Vector3(0.5f, 0.28f, 1.45f), scale, false, Quaternion.Euler(-8f, e * 24f, e * -12f));
                if (e == 1) rig.HeadEyes[i] = eye.GetComponent<Renderer>();
                // chifres para trás
                Prim(PrimitiveType.Capsule, "Horn", head, new Vector3(e * 1.25f, 1.9f, -2.6f), new Vector3(0.55f, 2.3f, 0.55f), belly, false, Quaternion.Euler(-58f, 0f, e * -14f));
                // barbatana / babado lateral (membrana fina)
                // babado lateral: membrana estreita varrida para trás + 3 raios ósseos
                Prim(PrimitiveType.Sphere, "Fin", head, new Vector3(e * 2.3f, 0.75f, -3.2f), new Vector3(0.1f, 1.25f, 3.3f), membrane, false, Quaternion.Euler(-18f, e * 36f, e * 34f));
                for (int k = 0; k < 3; k++)
                    Prim(PrimitiveType.Capsule, "FinRay", head, new Vector3(e * (2.3f + k * 0.12f), 0.9f + k * 0.15f, -2.3f - k * 0.8f), new Vector3(0.14f, 1.1f - k * 0.18f, 0.14f), belly, false, Quaternion.Euler(-60f + k * 8f, e * 36f, e * 34f));
                // presas superiores
                Prim(PrimitiveType.Capsule, "Fang", head, new Vector3(e * 0.85f, -0.85f, 4.5f), new Vector3(0.28f, 0.75f, 0.28f), tooth, false, Quaternion.Euler(12f, 0f, 0f));
            }
            // mandíbula inferior articulada (pivô atrás do olho)
            var jaw = new GameObject("Jaw_Pivot").transform; jaw.SetParent(head, false); jaw.localPosition = new Vector3(0f, -0.55f, -1.3f);
            Prim(PrimitiveType.Sphere, "LowerJaw", jaw, new Vector3(0f, -0.35f, 3.1f), new Vector3(2.9f, 0.95f, 6.2f), scale, false);
            Prim(PrimitiveType.Sphere, "Throat", jaw, new Vector3(0f, -0.55f, 1.2f), new Vector3(2.5f, 0.8f, 3.2f), belly, false);
            Prim(PrimitiveType.Sphere, "Tongue", jaw, new Vector3(0f, 0.08f, 3.2f), new Vector3(2.2f, 0.32f, 5.0f), dark, false);
            for (int e = -1; e <= 1; e += 2) Prim(PrimitiveType.Capsule, "LowerFang", jaw, new Vector3(e * 0.7f, 0.35f, 5.2f), new Vector3(0.2f, 0.45f, 0.2f), tooth, false);
            jaw.localRotation = Quaternion.Euler(12f, 0f, 0f);
            rig.Jaws[i] = jaw;
            Prim(PrimitiveType.Sphere, "Palate", head, new Vector3(0f, -0.45f, 2.6f), new Vector3(2.5f, 0.35f, 4.6f), dark, false);
            var l = new GameObject("EyeLight").AddComponent<Light>(); l.transform.SetParent(head, false); l.transform.localPosition = new Vector3(0f, 1.2f, 3.5f);
            l.type = LightType.Point; l.range = 16f; l.intensity = 2.5f; l.color = HeadColors[i];
        }

        /// <summary>Placas ao longo da espiral: ventrais (dentro/baixo, largas e chatas) ou espinhos dorsais (fora/cima, finos e altos).</summary>
        public static Mesh HelixPlates(Vector3 center, float radius, float turns, float y0, float y1, float tubeR, int count, bool bellySide)
        {
            var verts = new List<Vector3>(); var tris = new List<int>(); var norms = new List<Vector3>();
            for (int i = 0; i < count; i++)
            {
                float t = (i + 0.5f) / count;
                float a = t * turns * Mathf.PI * 2f;
                float r = Mathf.Lerp(radius, radius * 0.92f, t);
                float tr = tubeR * TubeTaper(t);
                var p = center + new Vector3(Mathf.Cos(a) * r, Mathf.Lerp(y0, y1, t), Mathf.Sin(a) * r);
                var tangent = new Vector3(-Mathf.Sin(a) * r * turns * Mathf.PI * 2f, y1 - y0, Mathf.Cos(a) * r * turns * Mathf.PI * 2f).normalized;
                var outward = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                Vector3 n, size;
                if (bellySide) { n = (-outward * 0.55f + Vector3.down * 0.45f).normalized; size = new Vector3(tr * 1.25f, tr * 0.16f, tr * 0.72f); }
                else { n = (outward * 0.35f + Vector3.up * 0.65f).normalized; size = new Vector3(tr * 0.12f, tr * 0.55f, tr * 0.5f); }
                var rot = Quaternion.LookRotation(tangent, n);
                AddBox(verts, norms, tris, p + n * (tr * (bellySide ? 0.9f : 0.98f) + size.y * 0.35f), rot, size);
            }
            var m = new Mesh { name = bellySide ? "SerpentBellyPlates" : "SerpentDorsalSpines" };
            m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            m.SetVertices(verts); m.SetNormals(norms); m.SetTriangles(tris, 0); m.RecalculateBounds();
            return m;
        }

        internal static void AddBox(List<Vector3> v, List<Vector3> n, List<int> t, Vector3 c, Quaternion r, Vector3 size)
        {
            var h = size * 0.5f;
            Vector3[] fn = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
            foreach (var f in fn)
            {
                var u = Mathf.Abs(f.y) > 0.5f ? Vector3.forward : Vector3.up;
                var w = Vector3.Cross(f, u);
                int b0 = v.Count;
                foreach (var (su, sw) in new[] { (-1f, -1f), (1f, -1f), (1f, 1f), (-1f, 1f) })
                {
                    var local = Vector3.Scale(f + u * su + w * sw, h);
                    v.Add(c + r * local); n.Add(r * f);
                }
                t.Add(b0); t.Add(b0 + 1); t.Add(b0 + 2); t.Add(b0); t.Add(b0 + 2); t.Add(b0 + 3);
            }
        }

        /// <summary>Afinamento do corpo: cauda fina na base da espiral, engrossa até o meio e mantém (com faixas de escamas).</summary>
        public static float TubeTaper(float t) => Mathf.Lerp(0.18f, 1f, Mathf.SmoothStep(0f, 1f, Mathf.Min(1f, t / 0.45f)));

        public static Mesh HelixTube(Vector3 center, float radius, float turns, float y0, float y1, float tubeR, int steps, int sides)
        {
            var verts = new List<Vector3>(); var tris = new List<int>(); var norms = new List<Vector3>();
            for (int i = 0; i <= steps; i++)
            {
                float t = i / (float)steps;
                float a = t * turns * Mathf.PI * 2f;
                float r = Mathf.Lerp(radius, radius * 0.92f, t);
                float band = 1f + 0.05f * Mathf.Abs(Mathf.Sin(t * steps * 0.5f)); // faixas de escamas (anéis)
                float tr = tubeR * TubeTaper(t) * band; // cauda afina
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
