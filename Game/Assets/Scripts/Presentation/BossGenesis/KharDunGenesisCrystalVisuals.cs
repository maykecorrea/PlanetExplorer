using System.Collections.Generic;
using PlanetDiscover.Core.Combat;
using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Visual do Cristal da Gênese Viva fundido na carapaça do 1º Boss (Devorador de Crosta), 100% procedural (URP):
    /// esmeralda translúcida facetada com uma árvore dourada por dentro e raízes brancas abraçando o núcleo; raízes
    /// brancas/douradas saem das fissuras da casca. Leitura das mecânicas da Gênese:
    /// · telegraph (Raízes Sísmicas / qualquer golpe) → raízes e cristal pulsam ESMERALDA;
    /// · Fase 2 (50%) → a árvore interna acende (dourado forte);
    /// · Fase 3 (25%, Troca de Casca) → raízes da casca engrossam/endurecem; após a investida o núcleo fica EXPOSTO
    ///   (cristal se abre, núcleo branco-dourado incandescente);
    /// · Pinça Regenerativa → pinça some (osso encolhido), cotoco esmeralda + fios de raiz dourada + pinça de cristal
    ///   crescendo (ponto fraco pulsante); · Quebra de Postura → o corpo tomba (quadril abaixado/inclinado).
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

        private Transform _crystalRoot;
        private Transform _crystalShell;
        private Transform _coreTf;
        private Material _crystalMat, _treeMat, _wrapMat, _crackGoldMat, _crackWhiteMat, _coreMat;
        private Transform _crackRoots;
        private Light _coreLight;
        private ParticleSystem _coreMotes;
        private readonly ClawFx[] _clawFx = new ClawFx[2];

        private float _telegraph01, _tree01, _hard01, _core01, _stagger01, _dead01, _time;

        public Vector3 CoreWorldPos => _coreTf != null ? _coreTf.position : transform.position + Vector3.up * 3f;
        public Vector3 ClawWorldPos(int i) => _clawBone[i] != null ? _clawBone[i].position : transform.position;
        public bool HasClaw(int i) => _clawBone[i] != null;
        public float BodyScale => _bodyScale;

        private sealed class ClawFx
        {
            public Transform Root;
            public Transform CrystalClaw;
            public Transform Threads;
            public Material CrystalMat, ThreadMat, StumpMat;
            public Transform Stump;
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

        // ===================== Construção =====================

        // Domo da carapaça medido na malha assada do FBX (capture hmap, altura 5,8 m): topo ≈ Spine2 + 0,21 × altura,
        // platô de ~0,9 m de raio e queda rápida; a frente (pinças) se estende ~2 m, a traseira ~1 m. O mesmo perfil
        // analítico vale no player (a malha do FBX não é legível em runtime) — editor e build ficam idênticos.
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
            fwd *= fwd > 0f ? 0.6f : 1.3f; // casca mais longa na frente
            float dist = Mathf.Sqrt(fwd * fwd + side * side);
            float k = Mathf.Max(0f, dist - DomePlateauMeters * _bodyScale) / (DomeFalloffMeters * _bodyScale);
            return _domeTop - k * k * DomeDropMeters * _bodyScale;
        }

        private void BuildCrystal(Bounds bounds)
        {
            float s = _bodyScale;
            Vector3 spineW = _spine.position;
            float top = spineW.y + DomeTopFraction * bounds.size.y;
            _domeTop = top; _domeCenter = spineW;

            _crystalRoot = new GameObject("GenesisCrystal").transform;
            _crystalRoot.SetParent(_spine, false);
            _crystalRoot.position = new Vector3(spineW.x, top - 0.18f * s, spineW.z); // 1/3 afundado na casca: "fundido"
            _crystalRoot.rotation = Quaternion.LookRotation(transform.forward, Vector3.up);
            _crystalRoot.localScale = Vector3.one / Mathf.Max(0.001f, _spine.lossyScale.x); // medidas em metros, não na escala do osso

            _crystalMat = GenesisVfxKit.NewCrystalMaterial();
            _treeMat = GenesisVfxKit.NewRootMaterial(true);
            _wrapMat = GenesisVfxKit.NewRootMaterial(false);
            _crackGoldMat = GenesisVfxKit.NewRootMaterial(true);
            _crackWhiteMat = GenesisVfxKit.NewRootMaterial(false);
            _coreMat = GenesisVfxKit.NewRootMaterial(true);
            GenesisVfxKit.SetTint(_coreMat, new Color(1f, 0.95f, 0.8f));

            float cr = 0.42f * s, ch = 1.55f * s;
            // núcleo (semente dourada-branca) + raízes brancas envolvendo
            _coreTf = new GameObject("GenesisCore").transform;
            _coreTf.SetParent(_crystalRoot, false);
            _coreTf.localPosition = new Vector3(0f, ch * 0.30f, 0f);
            var coreMesh = GenesisVfxKit.CrystalCluster(0.14f * s, 0.36f * s, 4, 11);
            var coreGo = GenesisVfxKit.MeshObject("CoreSeed", _coreTf, coreMesh, _coreMat);
            coreGo.transform.localPosition = new Vector3(0f, -0.16f * s, 0f);
            var wrap = GenesisVfxKit.WrapRoots(Vector3.zero, 0.2f * s, 5, 23);
            var wrapR = new List<float>(); foreach (var _ in wrap) wrapR.Add(0.022f * s);
            GenesisVfxKit.MeshObject("CoreWrapRoots", _coreTf, GenesisVfxKit.TubesMesh("GenesisWrap", wrap, wrapR, 0.35f, 5), _wrapMat);

            // árvore dourada interna: tronco sobe do núcleo e ramifica dentro do prisma
            var lines = new List<List<Vector3>>(); var radii = new List<float>();
            var rng = new System.Random(7);
            GenesisVfxKit.BranchTree(lines, radii, new Vector3(0f, ch * 0.18f, 0f), Vector3.up, ch * 0.42f, 0.045f * s, 3, rng, 34f);
            // raízes da árvore descendo pelo núcleo (brancas → ficam no material branco)
            var rootLines = new List<List<Vector3>>(); var rootR = new List<float>();
            for (int k = 0; k < 4; k++)
            {
                var d = Quaternion.Euler(0f, k * 90f + 20f, 0f) * new Vector3(0.6f, -1f, 0f);
                GenesisVfxKit.BranchTree(rootLines, rootR, new Vector3(0f, ch * 0.2f, 0f), d, ch * 0.2f, 0.022f * s, 1, rng, 40f);
            }
            ClampInside(lines, cr * 0.78f, ch * 0.82f);
            GenesisVfxKit.MeshObject("InnerGoldenTree", _crystalRoot, GenesisVfxKit.TubesMesh("GenesisTree", lines, radii, 0.25f, 5), _treeMat);
            GenesisVfxKit.MeshObject("InnerWhiteRoots", _crystalRoot, GenesisVfxKit.TubesMesh("GenesisTreeRoots", rootLines, rootR, 0.3f, 5), _wrapMat);

            // casca de cristal (transparente, por último na fila)
            _crystalShell = GenesisVfxKit.MeshObject("CrystalShell", _crystalRoot, GenesisVfxKit.CrystalCluster(cr, ch, 6, 3), _crystalMat).transform;

            // raízes das fissuras: saem da base do cristal e escorrem pela carapaça
            _crackRoots = new GameObject("ShellCrackRoots").transform;
            _crackRoots.SetParent(_spine, false);
            BuildCrackRoots(top);

            _coreLight = new GameObject("GenesisCoreLight").AddComponent<Light>();
            _coreLight.transform.SetParent(_coreTf, false);
            _coreLight.type = LightType.Point;
            _coreLight.color = GenesisVfxKit.Emerald;
            _coreLight.range = 7f * s;
            _coreLight.intensity = 2f;
            _coreLight.shadows = LightShadows.None;

            _coreMotes = GenesisVfxKit.Motes(_crystalRoot, "GenesisMotes", GenesisVfxKit.Hdr(GenesisVfxKit.Gold, 2f), 7f, 0.09f * s, 0.25f * s, 2.2f, 0.5f * s, 60);
            _coreMotes.transform.localPosition = new Vector3(0f, ch * 0.5f, 0f);
        }

        private static void ClampInside(List<List<Vector3>> lines, float r, float h)
        {
            foreach (var l in lines)
                for (int i = 0; i < l.Count; i++)
                {
                    var p = l[i];
                    // dentro de um prisma que afina para a ponta
                    float rr = r * Mathf.Lerp(1f, 0.25f, Mathf.Clamp01(p.y / Mathf.Max(0.01f, h)));
                    var xz = new Vector2(p.x, p.z);
                    if (xz.magnitude > rr) xz = xz.normalized * rr;
                    l[i] = new Vector3(xz.x, Mathf.Clamp(p.y, 0.02f, h), xz.y);
                }
        }

        private void BuildCrackRoots(float top)
        {
            float s = _bodyScale;
            var gold = new List<List<Vector3>>(); var goldR = new List<float>();
            var white = new List<List<Vector3>>(); var whiteR = new List<float>();
            var rng = new System.Random(41);
            Vector3 c = _crystalRoot.position;
            const int count = 9;
            for (int k = 0; k < count; k++)
            {
                float ang = k / (float)count * 360f + (float)rng.NextDouble() * 18f;
                Vector3 dir = Quaternion.Euler(0f, ang, 0f) * transform.forward;
                var line = new List<Vector3>();
                float len = (1.15f + (float)rng.NextDouble() * 0.7f) * s;
                const int segs = 9;
                for (int i = 0; i <= segs; i++)
                {
                    float u = i / (float)segs;
                    Vector3 side = Vector3.Cross(Vector3.up, dir) * Mathf.Sin(u * 6f + k) * 0.12f * s;
                    Vector3 p = c + dir * (0.22f * s + len * u) + side;
                    float y = DomeHeight(p);
                    line.Add(_spine.InverseTransformPoint(new Vector3(p.x, y + 0.02f * s, p.z)));
                }
                bool isGold = (k % 2) == 0;
                (isGold ? gold : white).Add(line);
                (isGold ? goldR : whiteR).Add((isGold ? 0.05f : 0.04f) / Mathf.Max(0.01f, _spine.lossyScale.x) * s);
            }
            // raízes medidas em espaço do osso: compensa a escala herdada (o FBX vem escalado ~2,8×)
            GenesisVfxKit.MeshObject("CrackRootsGold", _crackRoots, GenesisVfxKit.TubesMesh("GenesisCrackGold", gold, goldR, 0.15f, 5), _crackGoldMat);
            GenesisVfxKit.MeshObject("CrackRootsWhite", _crackRoots, GenesisVfxKit.TubesMesh("GenesisCrackWhite", white, whiteR, 0.15f, 5), _crackWhiteMat);
        }

        private ClawFx BuildClawFx(int i)
        {
            if (_clawBone[i] == null || _foreArm[i] == null) return null;
            float s = _bodyScale;
            var fx = new ClawFx();
            fx.Root = new GameObject(i == 0 ? "GenesisClawFx_L" : "GenesisClawFx_R").transform;
            fx.Root.SetParent(_foreArm[i], false);
            Vector3 a = _clawBone[i].position;                               // pulso (onde a pinça quebra)
            Vector3 tip = _clawBone[i].childCount > 0 ? _clawBone[i].GetChild(0).position : a + Vector3.down * 0.8f * s;
            Vector3 along = tip - a; float clawLen = Mathf.Max(0.3f * s, along.magnitude * 1.25f);
            fx.Root.position = a;
            fx.Root.rotation = Quaternion.LookRotation(along.normalized, transform.forward) * Quaternion.Euler(90f, 0f, 0f); // +Y ao longo da pinça
            fx.Root.localScale = Vector3.one / Mathf.Max(0.001f, _foreArm[i].lossyScale.x);

            fx.CrystalMat = GenesisVfxKit.NewCrystalMaterial();
            GenesisVfxKit.SetTint(fx.CrystalMat, new Color(0.3f, 1f, 0.62f, 0.62f));
            fx.ThreadMat = GenesisVfxKit.NewRootMaterial(true);
            fx.StumpMat = GenesisVfxKit.NewRootMaterial(false);
            GenesisVfxKit.SetTint(fx.StumpMat, new Color(0.25f, 0.9f, 0.5f));

            // pinça de cristal: dois "dedos" facetados (garra) que crescem a partir do pulso
            var v = new List<Vector3>(); var t = new List<int>(); var rng = new System.Random(90 + i);
            GenesisVfxKit.AddCrystalShard(v, t, Vector3.zero, Quaternion.Euler(0f, 0f, 14f), 0.16f * s, clawLen, 6, 0.4f, rng);
            GenesisVfxKit.AddCrystalShard(v, t, new Vector3(0.05f * s, 0.05f * s, 0f), Quaternion.Euler(0f, 0f, -24f), 0.11f * s, clawLen * 0.72f, 6, 0.45f, rng);
            var mesh = new Mesh { name = "GenesisCrystalClaw" }; mesh.SetVertices(v); mesh.SetTriangles(t, 0); mesh.RecalculateNormals(); mesh.RecalculateBounds();
            fx.CrystalClaw = GenesisVfxKit.MeshObject("CrystalClaw", fx.Root, mesh, fx.CrystalMat).transform;
            fx.CrystalClaw.localScale = Vector3.zero;

            // fios de raiz dourada que "tecem" a pinça
            var lines = new List<List<Vector3>>(); var radii = new List<float>();
            for (int k = 0; k < 5; k++)
            {
                var l = new List<Vector3>();
                float ph = k * 1.3f;
                for (int j = 0; j <= 10; j++)
                {
                    float u = j / 10f;
                    l.Add(new Vector3(Mathf.Cos(ph + u * 7f) * 0.13f * s * (1f - u * 0.6f), u * clawLen * 1.05f, Mathf.Sin(ph + u * 7f) * 0.13f * s * (1f - u * 0.6f)));
                }
                lines.Add(l); radii.Add(0.018f * s);
            }
            fx.Threads = GenesisVfxKit.MeshObject("GoldenThreads", fx.Root, GenesisVfxKit.TubesMesh("GenesisClawThreads", lines, radii, 0.3f, 4), fx.ThreadMat).transform;
            fx.Threads.localScale = Vector3.zero;

            fx.Stump = GenesisVfxKit.MeshObject("EmeraldStump", fx.Root, GenesisVfxKit.CrystalCluster(0.17f * s, 0.24f * s, 5, 50 + i), fx.StumpMat).transform;
            fx.Stump.localScale = Vector3.zero;

            fx.WeakLight = new GameObject("WeakPointLight").AddComponent<Light>();
            fx.WeakLight.transform.SetParent(fx.Root, false);
            fx.WeakLight.transform.localPosition = new Vector3(0f, clawLen * 0.35f, 0f);
            fx.WeakLight.type = LightType.Point; fx.WeakLight.color = GenesisVfxKit.Emerald; fx.WeakLight.range = 4.5f * s;
            fx.WeakLight.intensity = 0f; fx.WeakLight.shadows = LightShadows.None;

            fx.Motes = GenesisVfxKit.Motes(fx.Root, "WeakPointMotes", GenesisVfxKit.Hdr(GenesisVfxKit.Emerald, 2.5f), 0f, 0.1f * s, 0.6f * s, 1.0f, 0.25f * s, 80);
            return fx;
        }

        // ===================== Atualização =====================

        private void LateUpdate()
        {
            Tick(Time.deltaTime);
            ApplyStaggerPose(); // depois da animação legada: o corpo tomba na Quebra de Postura
        }

        /// <summary>Atualiza todos os estados visuais (chamado no LateUpdate; as capturas em batchmode chamam direto).</summary>
        public void Tick(float dt)
        {
            if (_brain == null || _crystalRoot == null) return;
            _time += dt;
            var g = _brain.Genesis;
            bool dead = _brain.IsDead;
            _telegraph01 = Approach(_telegraph01, g.IsTelegraphing && !dead ? 1f : 0f, dt * 7f);
            _tree01 = Approach(_tree01, g.IsInnerTreeLit ? 1f : 0f, dt * 1.5f);
            _hard01 = Approach(_hard01, g.IsShellHardened ? 1f : 0f, dt * 1.2f);
            _core01 = Approach(_core01, g.IsCoreExposed && !dead ? 1f : 0f, dt * 6f);
            _stagger01 = Approach(_stagger01, g.IsStaggered && !dead ? 1f : 0f, dt * 5f);
            _dead01 = Approach(_dead01, dead ? 1f : 0f, dt * 0.7f);

            bool visible = _bossRendererProbe == null || _bossRendererProbe.enabled;
            if (_crystalRoot.gameObject.activeSelf != visible) _crystalRoot.gameObject.SetActive(visible);
            if (_crackRoots.gameObject.activeSelf != visible) _crackRoots.gameObject.SetActive(visible);

            float pulse = 0.5f + 0.5f * Mathf.Sin(_time * (6f + 6f * _telegraph01));
            float life = 1f - _dead01;

            // cristal: esmeralda base; telegraph pulsa; núcleo exposto = casca mais clara e aberta
            GenesisVfxKit.SetEmission(_crystalMat, GenesisVfxKit.Hdr(GenesisVfxKit.Emerald, (0.45f + 0.35f * _tree01 + 2.4f * _telegraph01 * pulse + 1.2f * _core01) * life));
            GenesisVfxKit.SetTint(_crystalMat, new Color(0.22f, 0.95f, 0.58f, Mathf.Lerp(0.40f, 0.16f, _core01)));
            float open = _core01;
            _crystalShell.localPosition = new Vector3(0f, 0.32f * _bodyScale * open, 0f);
            _crystalShell.localScale = Vector3.one * (1f + 0.18f * open);

            // árvore interna: apagada (âmbar fraco) na fase 1; acende na fase 2
            float treeK = Mathf.Lerp(0.5f, 3.2f, _tree01) + 1.5f * _telegraph01 * pulse + 3f * _core01;
            GenesisVfxKit.SetEmission(_treeMat, Color.Lerp(GenesisVfxKit.Hdr(GenesisVfxKit.Gold, treeK), GenesisVfxKit.Hdr(GenesisVfxKit.Emerald, treeK), 0.6f * _telegraph01) * life);
            GenesisVfxKit.SetEmission(_wrapMat, Color.Lerp(GenesisVfxKit.Hdr(GenesisVfxKit.RootWhite, 0.35f + 0.6f * _tree01), GenesisVfxKit.Hdr(GenesisVfxKit.Emerald, 3.2f), _telegraph01 * pulse) * life);
            GenesisVfxKit.SetEmission(_coreMat, GenesisVfxKit.Hdr(Color.Lerp(GenesisVfxKit.Gold, Color.white, 0.4f + 0.4f * _core01), (1.2f + 1.8f * _tree01 + 7f * _core01 * (0.75f + 0.25f * pulse)) * life));
            _coreTf.localScale = Vector3.one * (1f + 0.45f * _core01);

            // raízes das fissuras: brilham esmeralda no telegraph; engrossam na Troca de Casca
            Color crackGold = Color.Lerp(GenesisVfxKit.Hdr(GenesisVfxKit.Gold, 0.7f + 0.6f * _tree01), GenesisVfxKit.Hdr(GenesisVfxKit.Emerald, 4.5f), _telegraph01 * (0.55f + 0.45f * pulse));
            Color crackWhite = Color.Lerp(GenesisVfxKit.Hdr(GenesisVfxKit.RootWhite, 0.25f + 0.5f * _hard01), GenesisVfxKit.Hdr(GenesisVfxKit.Emerald, 3.8f), _telegraph01 * (0.55f + 0.45f * pulse));
            GenesisVfxKit.SetEmission(_crackGoldMat, crackGold * life);
            GenesisVfxKit.SetEmission(_crackWhiteMat, crackWhite * life);

            _coreLight.color = Color.Lerp(Color.Lerp(GenesisVfxKit.Emerald, GenesisVfxKit.Gold, 0.35f * _tree01), new Color(1f, 0.92f, 0.7f), _core01);
            _coreLight.intensity = (1.4f + 1.2f * _tree01 + 6f * _telegraph01 * pulse + 9f * _core01) * life;
            if (_coreMotes != null)
            {
                var em = _coreMotes.emission;
                em.rateOverTime = (6f + 14f * _tree01 + 30f * _core01) * life;
            }

            for (int i = 0; i < 2; i++) TickClaw(i, g.Claws[i], dt, pulse);
        }

        private void TickClaw(int i, CrabClawPart claw, float dt, float pulse)
        {
            var fx = _clawFx[i];
            if (fx == null || _clawBone[i] == null) return;
            float regen = claw.State == CrabClawState.Regenerating ? claw.RegenProgress01 : 0f;
            bool severed = claw.State == CrabClawState.Severed;
            bool armored = claw.State == CrabClawState.Armored;
            // pinça original: some ao quebrar; volta crescendo na regeneração (com cristal por cima)
            float boneK = armored ? 1f : (severed ? 0.04f : Mathf.Lerp(0.04f, 0.85f, regen));
            _clawBone[i].localScale = _clawBaseScale[i] * boneK;

            float shown = armored ? 0f : 1f;
            fx.Shown01 = Approach(fx.Shown01, shown, dt * 6f);
            float growth = severed ? 0.08f : Mathf.SmoothStep(0.15f, 1f, regen);
            fx.CrystalClaw.localScale = Vector3.one * growth * fx.Shown01;
            fx.Threads.localScale = Vector3.one * (severed ? 0.25f : Mathf.Lerp(0.35f, 1.05f, regen)) * fx.Shown01;
            fx.Stump.localScale = Vector3.one * fx.Shown01;

            bool weak = claw.IsWeakPoint;
            float wk = weak ? (0.6f + 0.4f * Mathf.Sin(_time * 10f)) : 0f;
            GenesisVfxKit.SetEmission(fx.CrystalMat, GenesisVfxKit.Hdr(GenesisVfxKit.Emerald, 0.8f + 4.2f * wk));
            GenesisVfxKit.SetEmission(fx.ThreadMat, GenesisVfxKit.Hdr(GenesisVfxKit.Gold, weak ? 2.6f + 1.5f * wk : 0.6f));
            GenesisVfxKit.SetEmission(fx.StumpMat, GenesisVfxKit.Hdr(GenesisVfxKit.Emerald, severed ? 1.2f : 2f + 3f * wk));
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
            foreach (var m in new[] { _crystalMat, _treeMat, _wrapMat, _crackGoldMat, _crackWhiteMat, _coreMat }) Kill(m);
            foreach (var fx in _clawFx) if (fx != null) { Kill(fx.CrystalMat); Kill(fx.ThreadMat); Kill(fx.StumpMat); }
        }
    }
}
