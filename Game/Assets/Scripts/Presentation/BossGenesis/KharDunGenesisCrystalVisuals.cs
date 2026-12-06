using System.Collections.Generic;
using PlanetDiscover.Core.Combat;
using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Cristal da Gênese Viva fundido na carapaça do 1º Boss (Devorador de Crosta) — 2ª passada visual, 100% procedural:
    /// · cacho DENSO de prismas hexagonais chanfrados (shader GenesisCrystal: esmeralda translúcida, fresnel, veios internos
    ///   em camadas com parallax e luz de núcleo volumétrica) + uma 2ª camada interna mais funda (profundidade real);
    /// · ÁRVORE DOURADA legível dentro (tronco + galhos em spline, emissiva) e RAÍZES BRANCAS abraçando o núcleo incandescente;
    /// · placas de casca rachadas em volta da base com luz esmeralda vazando pelas fendas; raízes brancas/douradas
    ///   torcidas saindo das fendas e escorrendo pela couraça (veias esmeralda pulsam em todo telegraph);
    /// · Fase 2 → árvore acende; Fase 3 (Troca de Casca) → raízes endurecidas CRESCEM sobre o dorso; núcleo exposto →
    ///   as placas se ABREM (animação) e o núcleo explode em luz; Pinça Regenerativa → fios dourados crescem tecendo
    ///   uma pinça de cristal (ponto fraco pulsante); Quebra de Postura → o corpo tomba.
    /// </summary>
    public sealed class KharDunGenesisCrystalVisuals : MonoBehaviour
    {
        private CrabBossCombatBrain _brain;
        private Renderer _bossRendererProbe;
        private Transform _spine, _hips;
        private readonly Transform[] _clawBone = new Transform[2];
        private readonly Transform[] _foreArm = new Transform[2];
        private readonly Vector3[] _clawBaseScale = new Vector3[2];
        private float _bodyScale = 1f;

        private Transform _crystalRoot, _shellRoot, _outer, _inner, _coreTf;
        private Material _crystalMat, _innerMat, _treeMat, _wrapMat, _coreMat, _seamMat;
        private Renderer _crackRootsR, _hardRootsR;
        private Light _coreLight, _baseLight;
        private ParticleSystem _coreMotes;
        private readonly List<Plate> _plates = new List<Plate>();
        private readonly ClawFx[] _clawFx = new ClawFx[2];

        private float _telegraph01, _tree01, _hard01, _core01, _stagger01, _dead01, _time;

        public Vector3 CoreWorldPos => _coreTf != null ? _coreTf.position : transform.position + Vector3.up * 3f;
        public Vector3 ClawWorldPos(int i) => _clawBone[i] != null ? _clawBone[i].position : transform.position;
        public bool HasClaw(int i) => _clawBone[i] != null;
        public float BodyScale => _bodyScale;

        private sealed class Plate { public Transform T; public Vector3 BasePos; public Quaternion BaseRot; public Vector3 Out; public Vector3 Axis; public float Delay; }

        private sealed class ClawFx
        {
            public Transform Root, CrystalClaw, Stump;
            public Renderer Threads;
            public Material CrystalMat, StumpMat;
            public Light WeakLight;
            public ParticleSystem Motes;
            public float Shown01;
        }

        public static KharDunGenesisCrystalVisuals Attach(KharDunCrabBossController ctrl)
        {
            if (ctrl == null) return null;
            var v = ctrl.GetComponent<KharDunGenesisCrystalVisuals>() ?? ctrl.gameObject.AddComponent<KharDunGenesisCrystalVisuals>();
            v.Init(ctrl.Brain);
            return v;
        }

        public void Init(CrabBossCombatBrain brain)
        {
            _brain = brain;
            if (_crystalRoot != null) return;
            foreach (var r in GetComponentsInChildren<SkinnedMeshRenderer>(true)) { _bossRendererProbe = r; break; }
            if (_bossRendererProbe == null) foreach (var r in GetComponentsInChildren<Renderer>(true)) { _bossRendererProbe = r; break; }
            _spine = FindBone("Spine2") ?? FindBone("Spine1") ?? FindBone("Spine") ?? transform;
            _hips = FindBone("Hips");
            _clawBone[0] = FindBone("LeftFrontFoot"); _clawBone[1] = FindBone("RightFrontFoot");
            _foreArm[0] = FindBone("LeftForeArm"); _foreArm[1] = FindBone("RightForeArm");
            for (int i = 0; i < 2; i++) if (_clawBone[i] != null) _clawBaseScale[i] = _clawBone[i].localScale;

            var bounds = BossBounds();
            _bodyScale = Mathf.Max(0.2f, bounds.size.y / 5.8f);
            BuildCrystal(bounds);
            for (int i = 0; i < 2; i++) _clawFx[i] = BuildClawFx(i);
        }

        private Transform FindBone(string n)
        {
            foreach (var t in GetComponentsInChildren<Transform>(true)) if (t.name == n) return t;
            return null;
        }

        private Bounds BossBounds()
        {
            var b = new Bounds(transform.position, Vector3.zero);
            bool any = false;
            foreach (var r in GetComponentsInChildren<Renderer>(true))
            {
                if (r is ParticleSystemRenderer) continue;
                if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
            }
            return b;
        }

        // ===================== Domo da carapaça =====================
        // Medido na malha assada do FBX (capture hmap, altura 5,8 m): topo ≈ Spine2 + 0,21 × altura, platô ~0,9 m e
        // queda rápida; frente (pinças) ~2 m, traseira ~1 m. Perfil analítico também no player (FBX não legível em runtime).
        private const float DomeTopFraction = 0.21f;
        private const float DomePlateauMeters = 0.9f;
        private const float DomeFalloffMeters = 0.9f;
        private const float DomeDropMeters = 1.1f;
        private float _domeTop;
        private Vector3 _domeCenter;

        private float DomeHeight(Vector3 world)
        {
            Vector3 d = world - _domeCenter; d.y = 0f;
            float fwd = Vector3.Dot(d, transform.forward);
            float side = Vector3.Dot(d, transform.right);
            fwd *= fwd > 0f ? 0.6f : 1.3f;
            float dist = Mathf.Sqrt(fwd * fwd + side * side);
            float k = Mathf.Max(0f, dist - DomePlateauMeters * _bodyScale) / (DomeFalloffMeters * _bodyScale);
            return _domeTop - k * k * DomeDropMeters * _bodyScale;
        }

        private Vector3 OnDome(Transform frame, Vector3 localXZ, float lift)
        {
            Vector3 w = frame.TransformPoint(new Vector3(localXZ.x, 0f, localXZ.z));
            w.y = DomeHeight(w) + lift;
            return frame.InverseTransformPoint(w);
        }

        private Transform MetricChild(string name, Vector3 worldPos)
        {
            var t = new GameObject(name).transform;
            t.SetParent(_spine, false);
            t.position = worldPos;
            t.rotation = Quaternion.LookRotation(transform.forward, Vector3.up);
            t.localScale = Vector3.one / Mathf.Max(0.001f, _spine.lossyScale.x); // metros, não a escala do osso (~2,8×)
            return t;
        }

        // ===================== Construção =====================

        private void BuildCrystal(Bounds bounds)
        {
            float s = _bodyScale;
            Vector3 spineW = _spine.position;
            _domeTop = spineW.y + DomeTopFraction * bounds.size.y;
            _domeCenter = spineW;
            Vector3 basePos = new Vector3(spineW.x, _domeTop - 0.3f * s, spineW.z); // ~1/4 afundado: "fundido" na casca

            _crystalRoot = MetricChild("GenesisCrystal", basePos);
            _shellRoot = MetricChild("GenesisShellCracks", basePos);

            float cr = 0.85f * s, ch = 1.9f * s;
            Vector3 coreLocal = new Vector3(0f, 0.62f * s, 0f);

            _crystalMat = GenesisVfxKit.NewCrystalMaterial();
            _crystalMat.SetVector(GenesisVfxKit.InnerCenterId, coreLocal);
            _crystalMat.SetFloat(GenesisVfxKit.InnerRadiusId, 0.2f * s);
            _innerMat = GenesisVfxKit.NewCrystalMaterial();
            _innerMat.renderQueue = 3005;
            _innerMat.SetColor("_Tint", new Color(0.03f, 0.42f, 0.22f));
            _innerMat.SetFloat(GenesisVfxKit.OpacityId, 0.22f);
            _innerMat.SetFloat("_LayerDepth", 0.1f * s);
            _innerMat.SetVector(GenesisVfxKit.InnerCenterId, coreLocal);
            _innerMat.SetFloat(GenesisVfxKit.InnerRadiusId, 0.15f * s);
            _treeMat = GenesisVfxKit.NewEmissiveRootMaterial(GenesisVfxKit.Hdr(GenesisVfxKit.Gold, 1.2f), "GenesisTree_Inst");
            _wrapMat = GenesisVfxKit.NewEmissiveRootMaterial(GenesisVfxKit.Hdr(GenesisVfxKit.RootWhite, 0.35f), "GenesisWrap_Inst");
            _coreMat = GenesisVfxKit.NewEmissiveRootMaterial(GenesisVfxKit.Hdr(new Color(1f, 0.9f, 0.62f), 3f), "GenesisCore_Inst");
            _seamMat = GenesisVfxKit.NewEmissiveRootMaterial(GenesisVfxKit.Hdr(GenesisVfxKit.Emerald, 1.0f), "GenesisSeam_Inst");
            _seamMat.SetColor("_WhiteColor", new Color(0.04f, 0.16f, 0.08f)); _seamMat.SetColor("_GoldColor", new Color(0.04f, 0.16f, 0.08f));
            _seamMat.SetColor("_BarkDark", new Color(0.02f, 0.08f, 0.04f));

            // núcleo: semente incandescente + raízes brancas que a envolvem
            _coreTf = new GameObject("GenesisCore").transform;
            _coreTf.SetParent(_crystalRoot, false);
            _coreTf.localPosition = coreLocal;
            var seed = GenesisVfxKit.MeshObject("CoreSeed", _coreTf, GenesisVfxKit.RockChunkMesh(77), _coreMat);
            seed.transform.localScale = Vector3.one * 0.2f * s;
            var wrap = new GenesisVfxKit.MeshBuilder();
            var rng = new System.Random(23);
            for (int k = 0; k < 7; k++)
            {
                float ph = k / 7f * Mathf.PI * 2f + (float)rng.NextDouble() * 0.5f;
                float turns = 0.5f + 0.35f * (float)rng.NextDouble();
                var c = new List<Vector3>();
                for (int i = 0; i <= 6; i++)
                {
                    float u = i / 6f;
                    float lat = Mathf.Lerp(-1.35f, 1.15f, u), lon = ph + u * turns * Mathf.PI * 2f;
                    float rr = 0.2f * s * (1.05f + 0.05f * Mathf.Sin(u * 7f + k));
                    c.Add(new Vector3(Mathf.Cos(lat) * Mathf.Cos(lon), Mathf.Sin(lat), Mathf.Cos(lat) * Mathf.Sin(lon)) * rr);
                }
                c.Insert(0, c[0] + new Vector3(0f, -0.22f * s, 0f)); // a raiz desce para a base (prende o núcleo na casca)
                GenesisVfxKit.AddRoot(wrap, c, 0.045f * s, 0.012f * s, 0.04f, 0.6f, k * 0.29f, 6, 0.7f);
            }
            GenesisVfxKit.MeshObject("CoreWrapRoots", _coreTf, wrap.Build("GenesisWrapRoots"), _wrapMat);

            // árvore dourada (tronco + galhos em spline) — legível pela transparência do cristal
            var tree = new GenesisVfxKit.MeshBuilder();
            BuildTree(tree, new Vector3(0f, 0.04f * s, 0f), Vector3.up, 0.78f * s, 0.095f * s, 3, new System.Random(7), 0f, 0.42f, cr * 0.48f, ch * 0.86f);
            // raízes da árvore descendo até o pé do cristal
            for (int k = 0; k < 5; k++)
            {
                var d = Quaternion.Euler(0f, k * 72f + 15f, 0f) * new Vector3(0.18f * s, 0f, 0f);
                var c = new List<Vector3> { new Vector3(0f, 0.18f * s, 0f), new Vector3(d.x * 0.6f, 0.06f * s, d.z * 0.6f), new Vector3(d.x * 1.2f, -0.06f * s, d.z * 1.2f), new Vector3(d.x * 1.9f, -0.22f * s, d.z * 1.9f) };
                GenesisVfxKit.AddRoot(tree, c, 0.04f * s, 0.008f * s, 0.15f, 0.6f, 3f + k, 6, 0.5f);
            }
            GenesisVfxKit.MeshObject("InnerGoldenTree", _crystalRoot, tree.Build("GenesisTree"), _treeMat);

            // camadas de cristal: interna (funda) e externa (cacho denso)
            _inner = GenesisVfxKit.MeshObject("CrystalInnerLayer", _crystalRoot, GenesisVfxKit.CrystalClusterDense(cr * 0.62f, ch * 0.74f, 11, 9, "GenesisCrystalInner"), _innerMat).transform;
            _outer = GenesisVfxKit.MeshObject("CrystalOuterCluster", _crystalRoot, GenesisVfxKit.CrystalClusterDense(cr, ch, 28, 3, "GenesisCrystalOuter"), _crystalMat).transform;

            BuildShell(cr);

            _coreLight = new GameObject("GenesisCoreLight").AddComponent<Light>();
            _coreLight.transform.SetParent(_coreTf, false);
            _coreLight.type = LightType.Point; _coreLight.color = GenesisVfxKit.Emerald;
            _coreLight.range = 11f * s; _coreLight.intensity = 8f; _coreLight.shadows = LightShadows.None;
            _baseLight = new GameObject("GenesisCrackLight").AddComponent<Light>();
            _baseLight.transform.SetParent(_shellRoot, false);
            _baseLight.transform.localPosition = new Vector3(0f, 0.25f * s, 0f);
            _baseLight.type = LightType.Point; _baseLight.color = GenesisVfxKit.Emerald;
            _baseLight.range = 6f * s; _baseLight.intensity = 6f; _baseLight.shadows = LightShadows.None;

            _coreMotes = GenesisVfxKit.Motes(_crystalRoot, "GenesisMotes", GenesisVfxKit.Hdr(GenesisVfxKit.Gold, 2f), 7f, 0.06f * s, 0.25f * s, 2.2f, 0.55f * s, 60);
            _coreMotes.transform.localPosition = new Vector3(0f, ch * 0.55f, 0f);
        }

        /// <summary>Galhos recursivos em spline, contidos num cone dentro do cristal; along mapeia base→pontas (0..1).</summary>
        private static void BuildTree(GenesisVfxKit.MeshBuilder mb, Vector3 origin, Vector3 dir, float length, float radius, int depth, System.Random rng,
            float along0, float alongSpan, float maxR, float maxH)
        {
            var ctrl = new List<Vector3> { origin };
            Vector3 p = origin, d = dir.normalized;
            for (int i = 1; i <= 4; i++)
            {
                d = (d + GenesisRandom(rng) * 0.22f + Vector3.up * 0.08f).normalized;
                p += d * (length / 4f);
                p = ClampCone(p, maxR, maxH);
                ctrl.Add(p);
            }
            float along1 = Mathf.Min(1f, along0 + alongSpan);
            GenesisVfxKit.AddRoot(mb, ctrl, radius, radius * 0.45f, 1f, 0.35f, (float)rng.NextDouble() * 10f, depth >= 2 ? 7 : 5, 0.6f, along0, along1, 4, 0.08f);
            if (depth <= 0) return;
            int kids = 2 + (rng.NextDouble() < 0.5 ? 1 : 0);
            for (int k = 0; k < kids; k++)
            {
                int at = 2 + rng.Next(3);
                Vector3 bp = ctrl[Mathf.Min(at, ctrl.Count - 1)];
                Vector3 axis = Vector3.Cross(d, GenesisRandom(rng)).normalized;
                Vector3 kd = Quaternion.AngleAxis(28f + (float)rng.NextDouble() * 26f, axis) * d;
                float a0 = Mathf.Lerp(along0, along1, at / 4f);
                BuildTree(mb, bp, kd, length * 0.66f, radius * 0.55f, depth - 1, rng, a0, alongSpan * 0.85f, maxR, maxH);
            }
        }

        private static Vector3 GenesisRandom(System.Random rng)
        {
            var v = new Vector3((float)rng.NextDouble() * 2f - 1f, (float)rng.NextDouble() * 2f - 1f, (float)rng.NextDouble() * 2f - 1f);
            return v.sqrMagnitude < 1e-4f ? Vector3.up : v.normalized;
        }

        private static Vector3 ClampCone(Vector3 p, float r, float h)
        {
            float rr = r * Mathf.Lerp(1f, 0.35f, Mathf.Clamp01(p.y / Mathf.Max(0.01f, h)));
            var xz = new Vector2(p.x, p.z);
            if (xz.magnitude > rr) xz = xz.normalized * rr;
            return new Vector3(xz.x, Mathf.Clamp(p.y, 0.02f, h), xz.y);
        }

        /// <summary>Placas de casca rachadas em volta do pé do cristal + fendas esmeralda + raízes saindo das fendas.</summary>
        private void BuildShell(float cr)
        {
            float s = _bodyScale;
            var rng = new System.Random(41);
            var plateMat = KharDunCrabMaterials.GetOrCreateBossMaterial();
            const int plates = 11;
            var seams = new GenesisVfxKit.MeshBuilder();
            var roots = new GenesisVfxKit.MeshBuilder();
            float rIn = cr * 0.6f, rOut = cr * 1.55f;
            for (int k = 0; k < plates; k++)
            {
                float a0 = (k / (float)plates) * 360f + (float)rng.NextDouble() * 6f;
                float a1 = ((k + 1) / (float)plates) * 360f - 3.5f - (float)rng.NextDouble() * 4f;
                float am = (a0 + a1) * 0.5f;
                Vector3 outDir = Quaternion.Euler(0f, am, 0f) * Vector3.forward;
                Vector3 pivot = OnDome(_shellRoot, outDir * rIn, 0.02f * s);
                var mesh = PlateMesh(a0, a1, rIn, rOut * (0.88f + 0.22f * (float)rng.NextDouble()), 0.13f * s, rng, pivot);
                var go = GenesisVfxKit.MeshObject("ShellPlate_" + k, _shellRoot, mesh, plateMat, true);
                go.transform.localPosition = pivot;
                _plates.Add(new Plate { T = go.transform, BasePos = pivot, BaseRot = Quaternion.identity, Out = outDir, Axis = Vector3.Cross(Vector3.up, outDir), Delay = (float)rng.NextDouble() * 0.25f });

                // fenda entre placas (luz esmeralda vazando)
                float aS = a1 + 1.8f;
                var seam = new List<Vector3>();
                for (int i = 0; i <= 5; i++)
                {
                    float u = i / 5f;
                    Vector3 dd = Quaternion.Euler(0f, aS + Mathf.Sin(u * 5f + k) * 3f, 0f) * Vector3.forward;
                    seam.Add(OnDome(_shellRoot, dd * Mathf.Lerp(rIn * 0.9f, rOut * 1.02f, u), 0.035f * s));
                }
                GenesisVfxKit.AddRoot(seams, seam, 0.032f * s, 0.022f * s, 0f, 1f, k * 0.7f, 5, 0.2f);

                // raiz branca/dourada que sai da fenda e escorre pela couraça (com uma gavinha)
                var rc = new List<Vector3>();
                float len = rOut * (1.0f + 0.35f * (float)rng.NextDouble());
                for (int i = 0; i <= 6; i++)
                {
                    float u = i / 6f;
                    Vector3 dd = Quaternion.Euler(0f, aS + Mathf.Sin(u * 4f + k * 1.3f) * 7f, 0f) * Vector3.forward;
                    float lift = Mathf.Lerp(-0.04f, 0.0f, Mathf.Clamp01(u * 4f)) * s - u * u * 0.12f * s;
                    rc.Add(OnDome(_shellRoot, dd * Mathf.Lerp(rIn * 0.8f, len, u), lift));
                }
                float gold = k % 2 == 0 ? 0.92f : 0.08f;
                GenesisVfxKit.AddRoot(roots, rc, 0.15f * s, 0.03f * s, gold, 0.9f, k * 0.41f, 8, 1.6f, 0f, 1f, 5, 0.2f);
                Vector3 bp = rc[3];
                Vector3 side = Quaternion.Euler(0f, aS + 90f, 0f) * Vector3.forward * (k % 2 == 0 ? 1f : -1f);
                var tend = new List<Vector3> { bp, OnDome(_shellRoot, new Vector3(bp.x, 0f, bp.z) + side * 0.28f * s, 0.05f * s), OnDome(_shellRoot, new Vector3(bp.x, 0f, bp.z) + side * 0.55f * s + new Vector3(bp.x, 0f, bp.z).normalized * 0.2f * s, 0.03f * s) };
                GenesisVfxKit.AddRoot(roots, tend, 0.07f * s, 0.012f * s, 1f - gold, 1f, k + 0.5f, 6, 0.8f, 0.45f, 1f, 4);
            }
            // anel de fenda no pé do cristal
            var ring = new List<Vector3>();
            for (int i = 0; i <= 16; i++) { float a = i / 16f * 360f; ring.Add(OnDome(_shellRoot, Quaternion.Euler(0f, a, 0f) * Vector3.forward * rIn * 0.92f, 0.03f * s)); }
            GenesisVfxKit.AddRoot(seams, ring, 0.055f * s, 0.05f * s, 0f, 1f, 9f, 6, 0f, 0f, 1f, 3, 0.25f);
            GenesisVfxKit.MeshObject("ShellCrackGlow", _shellRoot, seams.Build("GenesisSeams"), _seamMat);
            _crackRootsR = GenesisVfxKit.MeshObject("ShellCrackRoots", _shellRoot, roots.Build("GenesisCrackRoots"), GenesisVfxKit.RootMaterial(), true).GetComponent<Renderer>();

            // Troca de Casca: raízes grossas endurecidas que crescem sobre o dorso (cresce com _hard01)
            var hard = new GenesisVfxKit.MeshBuilder();
            for (int k = 0; k < 8; k++)
            {
                float a = 110f + k * 20f + (float)rng.NextDouble() * 8f; // metade traseira/lateral
                var c = new List<Vector3>();
                for (int i = 0; i <= 6; i++)
                {
                    float u = i / 6f;
                    Vector3 dd = Quaternion.Euler(0f, a + Mathf.Sin(u * 3f + k) * 10f, 0f) * Vector3.forward;
                    c.Add(OnDome(_shellRoot, dd * Mathf.Lerp(rIn * 0.7f, rOut * 1.9f, u), 0.05f * s + Mathf.Sin(u * Mathf.PI) * 0.12f * s));
                }
                GenesisVfxKit.AddRoot(hard, c, 0.15f * s, 0.03f * s, k % 3 == 0 ? 0.85f : 0.12f, 0.8f, 20f + k, 7, 2.2f, 0f, 1f, 5, 0.18f);
            }
            _hardRootsR = GenesisVfxKit.MeshObject("MoltHardenedRoots", _shellRoot, hard.Build("GenesisHardRoots"), GenesisVfxKit.RootMaterial(), true).GetComponent<Renderer>();
            GenesisVfxKit.SetRootState(_hardRootsR, 0f, 0f);
        }

        /// <summary>Placa irregular espessa (topo + borda chanfrada) num setor anelar, em espaço de _shellRoot relativo ao pivô.</summary>
        private Mesh PlateMesh(float a0, float a1, float rIn, float rOut, float thick, System.Random rng, Vector3 pivot)
        {
            var mb = new GenesisVfxKit.MeshBuilder();
            const int nA = 4, nR = 3;
            var top = new Vector3[nA + 1, nR + 1];
            var bot = new Vector3[nA + 1, nR + 1];
            for (int i = 0; i <= nA; i++)
                for (int j = 0; j <= nR; j++)
                {
                    float a = Mathf.Lerp(a0, a1, i / (float)nA) + (j > 0 && j < nR ? ((float)rng.NextDouble() - 0.5f) * 3f : 0f);
                    float r = Mathf.Lerp(rIn, rOut, j / (float)nR) * (1f + ((float)rng.NextDouble() - 0.5f) * 0.05f);
                    Vector3 d = Quaternion.Euler(0f, a, 0f) * Vector3.forward * r;
                    Vector3 p = OnDome(_shellRoot, d, 0f);
                    float bump = (i == 0 || i == nA || j == nR) ? -0.35f : 0.35f + 0.25f * (float)rng.NextDouble();
                    top[i, j] = p + Vector3.up * thick * bump - pivot;
                    bot[i, j] = p - Vector3.up * thick * 0.9f - pivot;
                }
            Color c = Color.white;
            for (int i = 0; i < nA; i++)
                for (int j = 0; j < nR; j++)
                    mb.FlatQuad(top[i, j], top[i + 1, j], top[i + 1, j + 1], top[i, j + 1], c);
            for (int i = 0; i < nA; i++) { mb.FlatQuad(bot[i, nR], top[i, nR], top[i + 1, nR], bot[i + 1, nR], c); mb.FlatQuad(bot[i + 1, 0], top[i + 1, 0], top[i, 0], bot[i, 0], c); }
            for (int j = 0; j < nR; j++) { mb.FlatQuad(bot[0, j], top[0, j], top[0, j + 1], bot[0, j + 1], c); mb.FlatQuad(bot[nA, j + 1], top[nA, j + 1], top[nA, j], bot[nA, j], c); }
            // UV planar (textura da carapaça) a partir de XZ
            for (int i = 0; i < mb.V.Count; i++) mb.UV0[i] = new Vector2((mb.V[i].x + pivot.x) * 0.45f, (mb.V[i].z + pivot.z) * 0.45f);
            var m = mb.Build("GenesisShellPlate");
            return m;
        }

        private ClawFx BuildClawFx(int i)
        {
            if (_clawBone[i] == null || _foreArm[i] == null) return null;
            float s = _bodyScale;
            var fx = new ClawFx();
            fx.Root = new GameObject(i == 0 ? "GenesisClawFx_L" : "GenesisClawFx_R").transform;
            fx.Root.SetParent(_foreArm[i], false);
            Vector3 a = _clawBone[i].position;
            Vector3 tip = _clawBone[i].childCount > 0 ? _clawBone[i].GetChild(0).position : a + Vector3.down * 0.8f * s;
            Vector3 along = tip - a; float clawLen = Mathf.Max(0.3f * s, along.magnitude * 1.25f);
            fx.Root.position = a;
            fx.Root.rotation = Quaternion.LookRotation(along.normalized, transform.forward) * Quaternion.Euler(90f, 0f, 0f); // +Y ao longo da pinça
            fx.Root.localScale = Vector3.one / Mathf.Max(0.001f, _foreArm[i].lossyScale.x);

            fx.CrystalMat = GenesisVfxKit.NewCrystalMaterial();
            fx.CrystalMat.SetVector(GenesisVfxKit.InnerCenterId, new Vector3(0f, clawLen * 0.35f, 0f));
            fx.CrystalMat.SetFloat(GenesisVfxKit.InnerRadiusId, 0.14f * s);
            fx.StumpMat = GenesisVfxKit.NewCrystalMaterial();
            fx.StumpMat.SetVector(GenesisVfxKit.InnerCenterId, Vector3.zero);
            fx.StumpMat.SetFloat(GenesisVfxKit.InnerRadiusId, 0.12f * s);

            // pinça de cristal: dedo maior + dedo menor + lascas, chanfrados
            var mb = new GenesisVfxKit.MeshBuilder(); var rng = new System.Random(90 + i);
            GenesisVfxKit.AddBeveledPrism(mb, Vector3.zero, Quaternion.Euler(0f, 0f, 12f), 0.17f * s, clawLen, 0.38f, rng);
            GenesisVfxKit.AddBeveledPrism(mb, new Vector3(0.06f * s, 0.06f * s, 0f), Quaternion.Euler(0f, 0f, -26f), 0.12f * s, clawLen * 0.74f, 0.42f, rng);
            for (int k = 0; k < 5; k++)
                GenesisVfxKit.AddBeveledPrism(mb, new Vector3(((float)rng.NextDouble() - 0.5f) * 0.2f * s, clawLen * (0.1f + 0.15f * k), ((float)rng.NextDouble() - 0.5f) * 0.2f * s),
                    Quaternion.Euler(((float)rng.NextDouble() - 0.5f) * 90f, (float)rng.NextDouble() * 360f, ((float)rng.NextDouble() - 0.5f) * 90f), 0.05f * s, 0.22f * s, 0.35f, rng);
            fx.CrystalClaw = GenesisVfxKit.MeshObject("CrystalClaw", fx.Root, mb.Build("GenesisCrystalClaw"), fx.CrystalMat).transform;
            fx.CrystalClaw.localScale = Vector3.zero;

            // fios dourados que TECEM a pinça (crescem com a regeneração)
            var th = new GenesisVfxKit.MeshBuilder();
            for (int k = 0; k < 6; k++)
            {
                var l = new List<Vector3>(); float ph = k * 1.05f;
                for (int j = 0; j <= 6; j++)
                {
                    float u = j / 6f;
                    float rr = 0.16f * s * (1f - u * 0.55f);
                    l.Add(new Vector3(Mathf.Cos(ph + u * 6.5f) * rr, -0.08f * s + u * clawLen * 1.05f, Mathf.Sin(ph + u * 6.5f) * rr));
                }
                GenesisVfxKit.AddRoot(th, l, 0.026f * s, 0.006f * s, 1f, 0.6f, k * 0.6f, 5, 0.4f, 0f, 1f, 4, 0.05f);
            }
            fx.Threads = GenesisVfxKit.MeshObject("GoldenThreads", fx.Root, th.Build("GenesisClawThreads"), GenesisVfxKit.RootMaterial()).GetComponent<Renderer>();
            GenesisVfxKit.SetRootState(fx.Threads, 0f, 0f);

            fx.Stump = GenesisVfxKit.MeshObject("EmeraldStump", fx.Root, GenesisVfxKit.CrystalClusterDense(0.2f * s, 0.32f * s, 9, 50 + i, "GenesisClawStump"), fx.StumpMat).transform;
            fx.Stump.localScale = Vector3.zero;

            fx.WeakLight = new GameObject("WeakPointLight").AddComponent<Light>();
            fx.WeakLight.transform.SetParent(fx.Root, false);
            fx.WeakLight.transform.localPosition = new Vector3(0f, clawLen * 0.35f, 0f);
            fx.WeakLight.type = LightType.Point; fx.WeakLight.color = GenesisVfxKit.Emerald; fx.WeakLight.range = 4.5f * s;
            fx.WeakLight.intensity = 0f; fx.WeakLight.shadows = LightShadows.None;
            fx.Motes = GenesisVfxKit.Motes(fx.Root, "WeakPointMotes", GenesisVfxKit.Hdr(GenesisVfxKit.Emerald, 2.5f), 0f, 0.08f * s, 0.6f * s, 1.0f, 0.25f * s, 80);
            return fx;
        }

        // ===================== Atualização =====================

        private void LateUpdate()
        {
            Tick(Time.deltaTime);
            ApplyStaggerPose();
        }

        public void Tick(float dt)
        {
            if (_brain == null || _crystalRoot == null) return;
            _time += dt;
            var g = _brain.Genesis;
            bool dead = _brain.IsDead;
            _telegraph01 = Approach(_telegraph01, g.IsTelegraphing && !dead ? 1f : 0f, dt * 7f);
            _tree01 = Approach(_tree01, g.IsInnerTreeLit ? 1f : 0f, dt * 1.5f);
            _hard01 = Approach(_hard01, g.IsShellHardened ? 1f : 0f, dt * 0.8f);
            _core01 = Approach(_core01, g.IsCoreExposed && !dead ? 1f : 0f, dt * 1.6f); // placas abrem em ~0,6 s (animação visível)
            _stagger01 = Approach(_stagger01, g.IsStaggered && !dead ? 1f : 0f, dt * 5f);
            _dead01 = Approach(_dead01, dead ? 1f : 0f, dt * 0.7f);

            bool visible = _bossRendererProbe == null || _bossRendererProbe.enabled;
            if (_crystalRoot.gameObject.activeSelf != visible) _crystalRoot.gameObject.SetActive(visible);
            if (_shellRoot.gameObject.activeSelf != visible) _shellRoot.gameObject.SetActive(visible);

            float pulse = 0.5f + 0.5f * Mathf.Sin(_time * (6f + 6f * _telegraph01));
            float breathe = 0.78f + 0.22f * Mathf.Sin(_time * 1.9f);
            float life = 1f - _dead01;
            float tele = _telegraph01 * (0.55f + 0.45f * pulse);
            float core = Mathf.SmoothStep(0f, 1f, _core01);

            // cristal (externo + camada interna)
            _crystalMat.SetFloat(GenesisVfxKit.GlowId, (0.9f + 0.4f * _tree01 + 0.45f * core) * life);
            _crystalMat.SetFloat(GenesisVfxKit.PulseId, tele);
            _crystalMat.SetFloat(GenesisVfxKit.OpacityId, Mathf.Lerp(0.34f, 0.18f, core));
            _crystalMat.SetColor(GenesisVfxKit.InnerColorId, GenesisVfxKit.Hdr(Color.Lerp(new Color(1f, 0.82f, 0.4f), Color.white, 0.35f * core), (0.35f + 0.5f * _tree01 + 0.4f * core) * breathe * life));
            _innerMat.SetFloat(GenesisVfxKit.GlowId, (0.8f + 0.5f * _tree01 + 0.5f * core) * life);
            _innerMat.SetFloat(GenesisVfxKit.PulseId, tele);
            _innerMat.SetColor(GenesisVfxKit.InnerColorId, GenesisVfxKit.Hdr(new Color(1f, 0.85f, 0.45f), (0.2f + 0.3f * _tree01 + 0.25f * core) * breathe * life));
            _outer.localPosition = new Vector3(0f, 0.16f * _bodyScale * core, 0f);
            _outer.localScale = Vector3.one * (1f + 0.07f * core);

            // árvore dourada: âmbar na fase 1, acende na fase 2; esverdeia no telegraph
            float treeK = (1.6f + 1.8f * _tree01 + 1.2f * tele + 1.2f * core) * breathe;
            _treeMat.SetColor(GenesisVfxKit.BaseEmissionId, Color.Lerp(GenesisVfxKit.Hdr(GenesisVfxKit.Gold, treeK), GenesisVfxKit.Hdr(GenesisVfxKit.Emerald, treeK), 0.45f * tele) * life);
            _treeMat.SetFloat(GenesisVfxKit.PulseId, tele);
            _wrapMat.SetColor(GenesisVfxKit.BaseEmissionId, Color.Lerp(GenesisVfxKit.Hdr(GenesisVfxKit.RootWhite, 0.3f + 0.5f * _tree01), GenesisVfxKit.Hdr(GenesisVfxKit.Emerald, 1.6f), tele) * life);
            _wrapMat.SetFloat(GenesisVfxKit.PulseId, tele);
            _coreMat.SetColor(GenesisVfxKit.BaseEmissionId, GenesisVfxKit.Hdr(Color.Lerp(new Color(1f, 0.85f, 0.5f), Color.white, 0.5f * core), (0.9f + 0.5f * _tree01 + 0.5f * core) * breathe * life));
            _coreTf.localScale = Vector3.one * (1f + 0.35f * core);

            // fendas e raízes da casca
            _seamMat.SetColor(GenesisVfxKit.BaseEmissionId, GenesisVfxKit.Hdr(GenesisVfxKit.Emerald, (0.7f + 0.25f * Mathf.Sin(_time * 1.6f) + 1.8f * tele + 0.6f * core) * life));
            GenesisVfxKit.SetRootState(_crackRootsR, 1f, tele * life);
            GenesisVfxKit.SetRootState(_hardRootsR, Mathf.SmoothStep(0f, 1f, _hard01), tele * 0.6f * life);

            // núcleo exposto: as placas de casca se abrem (cada uma com um pequeno atraso)
            foreach (var p in _plates)
            {
                float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((_core01 - p.Delay) / Mathf.Max(0.05f, 1f - p.Delay)));
                // abre para fora: a borda externa desce e a placa recua → fenda larga incandescente no pé do cristal
                p.T.localRotation = Quaternion.AngleAxis(30f * k, p.Axis) * p.BaseRot;
                p.T.localPosition = p.BasePos + p.Out * (0.36f * _bodyScale * k) + Vector3.up * (0.06f * _bodyScale * k);
            }

            _coreLight.color = Color.Lerp(Color.Lerp(GenesisVfxKit.Emerald, GenesisVfxKit.Gold, 0.35f * _tree01), new Color(1f, 0.92f, 0.7f), core);
            // luz real do cristal na casca e no chão (sem sombra); escala p/ atenuação 1/d² do URP
            _coreLight.intensity = (8f + 3f * _tree01 + 8f * tele + 5f * core) * life;
            _baseLight.intensity = (6f + 8f * tele + 6f * core) * life;
            if (_coreMotes != null) { var em = _coreMotes.emission; em.rateOverTime = (6f + 10f * _tree01 + 12f * core) * life; }

            for (int i = 0; i < 2; i++) TickClaw(i, g.Claws[i], dt);
        }

        private void TickClaw(int i, CrabClawPart claw, float dt)
        {
            var fx = _clawFx[i];
            if (fx == null || _clawBone[i] == null) return;
            float regen = claw.State == CrabClawState.Regenerating ? claw.RegenProgress01 : 0f;
            bool severed = claw.State == CrabClawState.Severed;
            bool armored = claw.State == CrabClawState.Armored;
            float boneK = armored ? 1f : (severed ? 0.04f : Mathf.Lerp(0.04f, 0.85f, regen));
            _clawBone[i].localScale = _clawBaseScale[i] * boneK;

            fx.Shown01 = Approach(fx.Shown01, armored ? 0f : 1f, dt * 6f);
            float growth = severed ? 0.08f : Mathf.SmoothStep(0.15f, 1f, regen);
            fx.CrystalClaw.localScale = Vector3.one * growth * fx.Shown01;
            fx.Stump.localScale = Vector3.one * fx.Shown01;

            bool weak = claw.IsWeakPoint;
            float wk = weak ? (0.6f + 0.4f * Mathf.Sin(_time * 10f)) : 0f;
            // fios crescem ANTES do cristal (tecem a pinça); decepada = só o comecinho
            float threadGrow = armored ? 0f : (severed ? 0.12f : Mathf.Clamp01(0.2f + regen * 1.1f));
            GenesisVfxKit.SetRootState(fx.Threads, threadGrow * fx.Shown01, weak ? wk : 0f);
            fx.CrystalMat.SetFloat(GenesisVfxKit.GlowId, 1f + 2.2f * wk);
            fx.CrystalMat.SetFloat(GenesisVfxKit.PulseId, wk);
            fx.CrystalMat.SetColor(GenesisVfxKit.InnerColorId, GenesisVfxKit.Hdr(GenesisVfxKit.Emerald, 1.5f + 4f * wk));
            fx.StumpMat.SetFloat(GenesisVfxKit.GlowId, severed ? 1.2f : 1.6f + 2.5f * wk);
            fx.StumpMat.SetColor(GenesisVfxKit.InnerColorId, GenesisVfxKit.Hdr(GenesisVfxKit.Emerald, severed ? 1.5f : 2.5f + 4f * wk));
            fx.WeakLight.intensity = weak ? 3f + 5f * wk : (severed ? 0.8f : 0f);
            var em = fx.Motes.emission;
            em.rateOverTime = weak ? 26f : (severed ? 4f : 0f);
        }

        /// <summary>Quebra de Postura: o corpo tomba (quadril abaixa e inclina).</summary>
        private void ApplyStaggerPose()
        {
            if (_hips == null || _stagger01 <= 0.001f) return;
            float k = _stagger01;
            _hips.position += Vector3.down * 0.55f * _bodyScale * k;
            _hips.rotation = Quaternion.AngleAxis(16f * k, transform.right) * Quaternion.AngleAxis(9f * k * Mathf.Sin(_time * 1.7f), transform.forward) * _hips.rotation;
        }

        private static float Approach(float cur, float target, float step) => Mathf.MoveTowards(cur, target, Mathf.Max(0f, step));

        /// <summary>Usado pela captura: aplica estado e pose do tombo imediatamente.</summary>
        public void ForceSettle(float seconds = 2f)
        {
            for (float t = 0f; t < seconds; t += 0.05f) Tick(0.05f);
            ApplyStaggerPose();
        }

        private static void Kill(Object o) { if (o == null) return; if (Application.isPlaying) Destroy(o); else DestroyImmediate(o); }

        private void OnDestroy()
        {
            foreach (var m in new[] { _crystalMat, _innerMat, _treeMat, _wrapMat, _coreMat, _seamMat }) Kill(m);
            foreach (var fx in _clawFx) if (fx != null) { Kill(fx.CrystalMat); Kill(fx.StumpMat); }
        }
    }
}
