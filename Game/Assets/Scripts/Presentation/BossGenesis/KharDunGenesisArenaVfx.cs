using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Combat;
using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// VFX de arena da Gênese (procedural, URP) — 2ª passada visual:
    /// · telegraph das Raízes Sísmicas = decal em malha colado ao relevo (área esmeralda + borda viva + rachaduras que
    ///   avançam até o instante do impacto);
    /// · erupção = raízes em spline (casca + veias esmeralda) que CRESCEM em ~0,25 s e RECUAM (shader _Grow, sem "pop"),
    ///   lascas de rocha + poeira em cada raiz, rachadura no chão ao longo da linha/leque e tremor de câmera;
    /// · gaiola em quem está Enraizado (raízes crescem/recuam), Nódulos Vitais (bulbo de cristal + pétalas de raiz +
    ///   esporos suaves + elo de cura), Poças Luminosas (decal com cáusticas) e a onda da skill Raízes da Gênese.
    /// Materiais compartilhados + MaterialPropertyBlock (GPU instancing) — nenhum material novo por raiz.
    /// </summary>
    public sealed class KharDunGenesisArenaVfx : MonoBehaviour
    {
        public Func<float, float, float> GroundY;
        public Func<string, Vector3?> UnitPosition;
        public Func<Vector3> BossCorePosition;

        /// <summary>Gancho de tremor de câmera (amplitude, duração). Padrão: CombatCameraFeel.TriggerShake.</summary>
        public static Action<float, float> CameraShake = (a, d) => CombatCameraFeel.TriggerShake(a, d);

        private const float GrowSeconds = 0.25f;
        private const float RecedeSeconds = 0.32f;

        private CrabGenesisMechanics _g;
        private Mesh[] _rootVariants;
        private Mesh _cageMesh, _budMesh, _nodeRootsMesh;
        private Material _nodeCrystalMat;
        private ParticleSystem _debris, _dust, _sparks;

        private GameObject _tele;
        private Renderer _teleR;
        private string _teleKey;

        private sealed class RootFx { public Transform T; public Renderer R; public float Age, Life, Delay; public bool Started; public int Variant; public float Dust; }
        private readonly List<RootFx> _roots = new List<RootFx>();
        private readonly List<Stack<RootFx>> _rootPool = new List<Stack<RootFx>>();

        private sealed class CrackFx { public GameObject Go; public Renderer R; public float Age, Life; }
        private readonly List<CrackFx> _cracks = new List<CrackFx>();

        private sealed class Cage { public Transform T; public Renderer R; public string UnitId; public float Remaining, Total, Grow; public Vector3 FixedPos; public bool Fixed, Breaking; }
        private readonly Dictionary<string, Cage> _cages = new Dictionary<string, Cage>();

        private sealed class NodeFx { public Transform T; public Transform Bud; public Renderer Roots; public LineRenderer Link; public ParticleSystem Spores, Sparks; public bool Alive = true; public float Hit, Grow; }
        private readonly Dictionary<int, NodeFx> _nodes = new Dictionary<int, NodeFx>();
        private sealed class PoolFx { public GameObject Go, Holder; public Renderer R; public ParticleSystem Motes; public GenesisSporePool Src; public float Fade; }
        private readonly List<PoolFx> _pools = new List<PoolFx>();
        private float _time;

        public static KharDunGenesisArenaVfx Create(CrabGenesisMechanics g, Func<float, float, float> groundY)
        {
            var go = new GameObject("GenesisArenaVfx");
            var v = go.AddComponent<KharDunGenesisArenaVfx>();
            v._g = g; v.GroundY = groundY;
            v.BuildShared();
            return v;
        }

        public void Bind(CrabGenesisMechanics g) => _g = g;

        private float Y(float x, float z) => GroundY != null ? GroundY(x, z) : 0f;

        /// <summary>Altura da SUPERFÍCIE visível (raycast no piso 3D, fallback na grade) — decals e raízes colam no relevo real
        /// em vez dos degraus da grade lógica.</summary>
        private float SurfaceY(float x, float z)
        {
            float gy = Y(x, z);
            return HeroRuntimeSpawnAndLocomotion.SampleGroundY(new Vector3(x, gy, z), gy, null, null, 1.2f);
        }
        private Func<float, float, float> _surf;
        private Func<float, float, float> Surf => _surf ?? (_surf = SurfaceY);

        private void BuildShared()
        {
            _rootVariants = new Mesh[6];
            for (int i = 0; i < _rootVariants.Length; i++) { _rootVariants[i] = GenesisVfxKit.EruptionRootMesh(i); _rootPool.Add(new Stack<RootFx>()); }
            _cageMesh = GenesisVfxKit.CageMesh();
            _budMesh = GenesisVfxKit.CrystalClusterDense(0.42f, 1.25f, 12, 77, "GenesisNodeBud");
            _nodeRootsMesh = BuildNodeRootsMesh();
            _nodeCrystalMat = GenesisVfxKit.NewCrystalMaterial();
            _nodeCrystalMat.SetVector(GenesisVfxKit.InnerCenterId, new Vector3(0f, 0.45f, 0f));
            _nodeCrystalMat.SetFloat(GenesisVfxKit.InnerRadiusId, 0.22f);
            _nodeCrystalMat.SetFloat(GenesisVfxKit.GlowId, 0.8f);
            _nodeCrystalMat.SetColor(GenesisVfxKit.InnerColorId, GenesisVfxKit.Hdr(new Color(0.5f, 1f, 0.5f), 1.2f));

            _debris = GenesisVfxKit.DebrisSystem(transform);
            _dust = GenesisVfxKit.DustSystem(transform);
            _sparks = GenesisVfxKit.Motes(transform, "GenesisSparks", GenesisVfxKit.Hdr(GenesisVfxKit.Emerald, 3f), 0f, 0.07f, 3.5f, 0.7f, 0.1f, 400);
            var sm = _sparks.main; sm.gravityModifier = 0.6f;


        }

        /// <summary>Flor do nódulo: 6 pétalas de raiz curvando para fora/cima + 5 raízes de ancoragem pelo chão.</summary>
        private static Mesh BuildNodeRootsMesh()
        {
            var mb = new GenesisVfxKit.MeshBuilder();
            for (int k = 0; k < 6; k++)
            {
                float a = k / 6f * Mathf.PI * 2f;
                var d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                var c = new List<Vector3> { d * 0.12f + Vector3.up * 0.05f, d * 0.45f + Vector3.up * 0.32f, d * 0.78f + Vector3.up * 0.85f, d * 0.7f + Vector3.up * 1.25f, d * 0.45f + Vector3.up * 1.42f };
                GenesisVfxKit.AddRoot(mb, c, 0.085f, 0.012f, k % 2 == 0 ? 0.9f : 0.1f, 1f, k * 0.37f, 7, 0.9f);
            }
            for (int k = 0; k < 5; k++)
            {
                float a = (k / 5f + 0.1f) * Mathf.PI * 2f;
                var d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                var side = new Vector3(-d.z, 0f, d.x);
                var c = new List<Vector3> { d * 0.2f + Vector3.up * 0.08f, d * 0.8f + side * 0.15f + Vector3.up * 0.06f, d * 1.5f - side * 0.1f + Vector3.up * 0.02f, d * 2.2f + side * 0.2f - Vector3.up * 0.04f };
                GenesisVfxKit.AddRoot(mb, c, 0.1f, 0.01f, k % 2 == 0 ? 0.15f : 0.85f, 1f, 3f + k, 7, 1.2f);
            }
            return mb.Build("GenesisNodeRoots");
        }

        // ===================== API de eventos =====================

        /// <summary>Erupção ao longo da forma resolvida (linha ou leque).</summary>
        public void EruptStrike(GenesisRootStrike s)
        {
            var o = new Vector3(s.OriginX, SurfaceY(s.OriginX, s.OriginZ), s.OriginZ);
            var d = new Vector3(s.DirX, 0f, s.DirZ).normalized;
            var rng = new System.Random(s.GetHashCode() ^ (int)(_time * 1000));
            if (s.Shape == GenesisRootShape.Line)
            {
                var side = Vector3.Cross(Vector3.up, d);
                for (float t = 1.2f; t <= CrabGenesisTuning.RootLineLength; t += 1.15f)
                    for (int k = 0; k < (rng.NextDouble() < 0.55 ? 2 : 1); k++)
                    {
                        float off = ((float)rng.NextDouble() * 2f - 1f) * CrabGenesisTuning.RootLineHalfWidth * 0.8f;
                        AddRoot(o + d * t + side * off, d, t / CrabGenesisTuning.RootLineLength * 0.35f, 1.3f + (float)rng.NextDouble() * 1.3f, rng);
                    }
                AddCrack(0, o, d, CrabGenesisTuning.RootLineLength, CrabGenesisTuning.RootLineHalfWidth * 1.25f, 3.2f);
            }
            else
            {
                for (float rr = 1.4f; rr <= CrabGenesisTuning.RootConeRadius; rr += 0.95f)
                {
                    int n = Mathf.Max(2, Mathf.RoundToInt(rr * 0.95f));
                    for (int k = 0; k < n; k++)
                    {
                        float a = Mathf.Lerp(-CrabGenesisTuning.RootConeHalfAngleDeg, CrabGenesisTuning.RootConeHalfAngleDeg, (k + (float)rng.NextDouble() * 0.8f) / n);
                        var dir = Quaternion.Euler(0f, a, 0f) * d;
                        AddRoot(o + dir * rr, dir, rr / CrabGenesisTuning.RootConeRadius * 0.3f, 1.15f + (float)rng.NextDouble() * 1.2f, rng);
                    }
                }
                AddCrack(1, o, d, CrabGenesisTuning.RootConeRadius, CrabGenesisTuning.RootConeHalfAngleDeg, 3.2f);
            }
            CameraShake?.Invoke(0.38f, 0.42f);
        }

        /// <summary>Onda da skill: leque de raízes saindo da espada cravada (8 m / 28°).</summary>
        public void SkillWave(Vector3 origin, Vector3 dir)
        {
            dir.y = 0f; dir.Normalize();
            var rng = new System.Random((int)(_time * 977) + 13);
            for (float rr = 0.9f; rr <= GenesisRootsSkill.RangeMeters; rr += 0.65f)
            {
                int n = Mathf.Max(2, Mathf.RoundToInt(rr * 0.85f));
                for (int k = 0; k < n; k++)
                {
                    float a = Mathf.Lerp(-GenesisRootsSkill.HalfAngleDeg, GenesisRootsSkill.HalfAngleDeg, (k + (float)rng.NextDouble() * 0.8f) / n);
                    var d = Quaternion.Euler(0f, a, 0f) * dir;
                    AddRoot(origin + d * rr, d, rr / GenesisRootsSkill.RangeMeters * GenesisRootsSkill.ImpactSeconds, 0.75f + (float)rng.NextDouble() * 0.85f, rng, 1.5f);
                }
            }
            var o = new Vector3(origin.x, SurfaceY(origin.x, origin.z), origin.z);
            AddCrack(1, o, dir, GenesisRootsSkill.RangeMeters, GenesisRootsSkill.HalfAngleDeg, 2.4f);
            SkillWorldVfx.GroundShockwave(o + Vector3.up * 0.06f, 2.2f, GenesisVfxKit.Emerald, GenesisVfxKit.Gold, 0.6f);
            SkillWorldVfx.CastFlash(origin + Vector3.up * 0.6f, GenesisVfxKit.Gold, 1.2f);
            GenesisVfxKit.EmitBurst(_dust, o, 6, new Color(0.42f, 0.36f, 0.3f, 0.55f), 0.5f, 0.2f);
            CameraShake?.Invoke(0.22f, 0.28f);
        }

        private void AddRoot(Vector3 pos, Vector3 outward, float delay, float height, System.Random rng, float life = 1.6f)
        {
            int v = rng.Next(_rootVariants.Length);
            var pool = _rootPool[v];
            RootFx r;
            if (pool.Count > 0) r = pool.Pop();
            else
            {
                var go = GenesisVfxKit.MeshObject("GenesisRoot_" + v, transform, _rootVariants[v], GenesisVfxKit.RootMaterial(), true);
                r = new RootFx { T = go.transform, R = go.GetComponent<Renderer>(), Variant = v };
            }
            r.T.gameObject.SetActive(true);
            r.T.position = new Vector3(pos.x, SurfaceY(pos.x, pos.z), pos.z);
            // arco inclina para fora da linha/leque, com variação
            float yaw = Mathf.Atan2(outward.x, outward.z) * Mathf.Rad2Deg + ((float)rng.NextDouble() - 0.5f) * 110f;
            r.T.rotation = Quaternion.Euler(((float)rng.NextDouble() - 0.5f) * 16f, yaw, ((float)rng.NextDouble() - 0.5f) * 16f);
            float w = 0.9f + 0.35f * (float)rng.NextDouble();
            r.T.localScale = new Vector3(w * height * 0.95f, height, w * height * 0.95f);
            r.Age = 0f; r.Delay = delay; r.Life = life; r.Started = false;
            GenesisVfxKit.SetRootState(r.R, 0f, 1f);
            _roots.Add(r);
        }

        private void AddCrack(int shape, Vector3 o, Vector3 d, float lenOrRadius, float halfWidthOrAngle, float life)
        {
            var go = GenesisVfxKit.GroundEffect("GenesisGroundCrack", transform, 0, shape, o, d, lenOrRadius, halfWidthOrAngle, Surf);
            var c = new CrackFx { Go = go, R = go.GetComponent<Renderer>(), Life = life };
            GenesisVfxKit.SetGroundState(c.R, 0f, 1f);
            _cracks.Add(c);
        }

        /// <summary>Gaiola de raízes numa unidade (Enraizada). fixedPos = inimigo comum preso pela skill.</summary>
        public void ShowCage(string unitId, float seconds, Vector3? fixedPos = null)
        {
            if (string.IsNullOrEmpty(unitId)) return;
            if (!_cages.TryGetValue(unitId, out var c))
            {
                var go = GenesisVfxKit.MeshObject("RootCage_" + unitId, transform, _cageMesh, GenesisVfxKit.RootMaterial(), true);
                c = new Cage { UnitId = unitId, T = go.transform, R = go.GetComponent<Renderer>() };
                _cages[unitId] = c;
            }
            bool wasActive = c.T.gameObject.activeSelf && c.Remaining > 0f;
            c.T.gameObject.SetActive(true);
            c.Remaining = c.Total = Mathf.Max(0.2f, seconds);
            c.Fixed = fixedPos.HasValue; c.FixedPos = fixedPos ?? Vector3.zero;
            c.Breaking = false;
            if (!wasActive)
            {
                c.Grow = 0f;
                Vector3 p = c.Fixed ? c.FixedPos : (UnitPosition?.Invoke(unitId) ?? c.T.position);
                p.y = SurfaceY(p.x, p.z);
                c.T.position = p;
                GenesisVfxKit.EmitBurst(_debris, p, 8, new Color(0.32f, 0.27f, 0.23f), 0.7f, 0.6f, 0.6f);
                GenesisVfxKit.EmitBurst(_dust, p, 3, new Color(0.42f, 0.36f, 0.3f, 0.5f), 0.6f, 0.1f, 0.5f);
            }
        }

        /// <summary>Raízes cortadas: a gaiola estoura em lascas e recua rápido.</summary>
        public void BreakCage(string unitId)
        {
            if (!_cages.TryGetValue(unitId, out var c) || !c.T.gameObject.activeSelf) return;
            Vector3 p = c.T.position + Vector3.up * 0.9f;
            GenesisVfxKit.EmitBurst(_debris, p, 10, new Color(0.75f, 0.62f, 0.4f), 0.5f, 0.4f, 0.8f);
            GenesisVfxKit.EmitBurst(_sparks, p, 24, GenesisVfxKit.Hdr(GenesisVfxKit.Emerald, 3f), 0.4f, 0.5f);
            SkillWorldVfx.Impact(p, c.T.position.y, GenesisVfxKit.Gold, GenesisVfxKit.Emerald, 0.7f, 1.1f, 0.7f);
            c.Remaining = 0f; c.Breaking = true;
        }

        public bool HasCage(string unitId) => _cages.TryGetValue(unitId, out var c) && c.T.gameObject.activeSelf && c.Remaining > 0f;

        public Transform EnsureNodeTransform(GenesisVitalNode n)
        {
            if (!_nodes.TryGetValue(n.Index, out var fx)) { fx = BuildNode(n); _nodes[n.Index] = fx; }
            return fx.T;
        }

        /// <summary>Rewind / Boss novo: some com nódulos, gaiolas, poças, rachaduras e telegraph.</summary>
        public void ResetState()
        {
            foreach (var n in _nodes.Values) if (n.T != null) Kill(n.T.gameObject);
            _nodes.Clear();
            foreach (var p in _pools) { GenesisVfxKit.DestroyGroundEffect(p.Go); Kill(p.Holder); }
            _pools.Clear();
            foreach (var c in _cages.Values) { c.Remaining = 0f; c.Grow = 0f; if (c.T != null) c.T.gameObject.SetActive(false); }
            foreach (var r in _roots) { r.T.gameObject.SetActive(false); _rootPool[r.Variant].Push(r); }
            _roots.Clear();
            foreach (var c in _cracks) GenesisVfxKit.DestroyGroundEffect(c.Go);
            _cracks.Clear();
            GenesisVfxKit.DestroyGroundEffect(_tele); _tele = null;
            _teleKey = null;
        }

        public void NodeHit(int index) { if (_nodes.TryGetValue(index, out var n)) n.Hit = 0.25f; }

        public Vector3? NodeWorldPos(int index) => _nodes.TryGetValue(index, out var n) && n.Alive ? n.T.position + Vector3.up * 1.2f : (Vector3?)null;

        // ===================== Tick =====================

        private void LateUpdate() => Tick(Time.deltaTime);

        // ===================== Iluminação da luta (arena do Boss) =====================
        // A Cenário C é de propósito escura (pós 0,53, ambiente ~0,36); na câmera tática (24 m) o Boss sumia.
        // Rig barato, sem sombra: luz-chave do lado da câmera (silhueta e casca), contraluz atrás do Boss (recorte da
        // silhueta), preenchimento do chão da arena e um volume local que levanta a exposição só dentro do covil.
        // As luzes seguem a câmera que está renderizando (beginCameraRendering), então valem em qualquer yaw.
        public static float KeyIntensity = 26f, RimIntensity = 22f, FillIntensity = 24f, ExposureLift = 0.45f;

        private Light _keyLight, _rimLight, _fillLight;
        private UnityEngine.Rendering.Volume _liftVolume;
        private UnityEngine.Rendering.Universal.ColorAdjustments _liftAdj;
        private KharDunZoneAtmosphere _zone;
        private bool _zoneSearched, _camHooked;

        private Light NewFightLight(string name, Color c, float range)
        {
            var l = new GameObject(name).AddComponent<Light>();
            l.transform.SetParent(transform, false);
            l.type = LightType.Point; l.shadows = LightShadows.None; l.color = c; l.range = range;
            l.renderMode = LightRenderMode.ForcePixel;
            return l;
        }

        private void TickLairLight()
        {
            bool on = BossCorePosition != null;
            if (on && _keyLight == null)
            {
                _keyLight = NewFightLight("GenesisKeyLight", new Color(0.86f, 0.95f, 0.88f), 24f);
                _rimLight = NewFightLight("GenesisRimLight", new Color(0.45f, 1f, 0.78f), 14f);
                _fillLight = NewFightLight("GenesisArenaFill", new Color(0.62f, 0.72f, 0.78f), 26f);

                var go = new GameObject("GenesisArenaExposure");
                go.transform.SetParent(transform, false);
                var box = go.AddComponent<BoxCollider>(); box.isTrigger = true; box.size = new Vector3(56f, 44f, 56f);
                _liftVolume = go.AddComponent<UnityEngine.Rendering.Volume>();
                _liftVolume.isGlobal = false; _liftVolume.priority = 20f; _liftVolume.blendDistance = 8f;
                var prof = ScriptableObject.CreateInstance<UnityEngine.Rendering.VolumeProfile>();
                prof.name = "GenesisArenaExposure";
                _liftAdj = prof.Add<UnityEngine.Rendering.Universal.ColorAdjustments>(false);
                _liftVolume.sharedProfile = prof;
            }
            if (_keyLight == null) return;
            _keyLight.enabled = _rimLight.enabled = _fillLight.enabled = on;
            _liftVolume.enabled = on;
            if (!on) return;

            Vector3 core = BossCorePosition();
            _liftVolume.transform.position = core + Vector3.up * 12f;
            if (!_zoneSearched) { _zoneSearched = true; _zone = FindFirstObjectByType<KharDunZoneAtmosphere>(); }
            float baseExp = _zone != null ? _zone.Current.PostExposure : 0.5f;
            _liftAdj.postExposure.Override(baseExp + ExposureLift);

            float breathe = 1f + 0.06f * Mathf.Sin(_time * 1.9f);
            _keyLight.intensity = KeyIntensity * breathe;
            _rimLight.intensity = RimIntensity;
            _fillLight.intensity = FillIntensity;
            var cam = Camera.main;
            if (cam != null) PlaceFightLights(cam);
            if (!_camHooked) { _camHooked = true; UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering += OnBeginCamera; }
        }

        private void OnBeginCamera(UnityEngine.Rendering.ScriptableRenderContext ctx, Camera cam)
        {
            if (this == null || _keyLight == null || cam == null || cam.cameraType == CameraType.Preview || BossCorePosition == null) return;
            PlaceFightLights(cam);
        }

        private void PlaceFightLights(Camera cam)
        {
            Vector3 core = BossCorePosition();
            Vector3 f = cam.transform.forward; f.y = 0f;
            if (f.sqrMagnitude < 1e-4f) f = Vector3.forward; f.Normalize();
            Vector3 side = Vector3.Cross(Vector3.up, f);
            _keyLight.transform.position = core - f * 4.5f + side * 2.5f + Vector3.up * 6.5f;  // do lado da câmera, alto
            _rimLight.transform.position = core + f * 3.2f - side * 1.5f + Vector3.up * 3.6f;  // atrás do Boss: recorte
            _fillLight.transform.position = core - f * 10f + Vector3.up * 8f;                  // chão entre Boss e câmera
        }

        public void Tick(float dt)
        {
            _time += dt;
            TickLairLight();
            TickRoots(dt);
            TickCracks(dt);
            if (_g == null) return;
            TickTelegraph();
            TickCages(dt);
            TickNodes(dt);
            TickPools(dt);
        }

        private void TickTelegraph()
        {
            var s = _g.RootStrike;
            if (!s.IsTelegraphing) { if (_tele != null) { GenesisVfxKit.DestroyGroundEffect(_tele); _tele = null; } _teleKey = null; return; }
            string key = $"{(int)s.Shape}:{s.OriginX:F1}:{s.OriginZ:F1}:{s.DirX:F2}:{s.DirZ:F2}";
            if (key != _teleKey)
            {
                _teleKey = key;
                var o = new Vector3(s.OriginX, SurfaceY(s.OriginX, s.OriginZ), s.OriginZ);
                var d = new Vector3(s.DirX, 0f, s.DirZ);
                GenesisVfxKit.DestroyGroundEffect(_tele);
                _tele = s.Shape == GenesisRootShape.Line
                    ? GenesisVfxKit.GroundEffect("RootTelegraph", transform, 2, 0, o, d, CrabGenesisTuning.RootLineLength, CrabGenesisTuning.RootLineHalfWidth, Surf)
                    : GenesisVfxKit.GroundEffect("RootTelegraph", transform, 2, 1, o, d, CrabGenesisTuning.RootConeRadius, CrabGenesisTuning.RootConeHalfAngleDeg, Surf);
                _teleR = _tele.GetComponent<Renderer>();
            }
            float p = s.TelegraphProgress01;
            GenesisVfxKit.SetGroundState(_teleR, Mathf.Clamp01(p * 6f), p);
        }

        private void TickRoots(float dt)
        {
            for (int i = _roots.Count - 1; i >= 0; i--)
            {
                var r = _roots[i];
                r.Age += dt;
                float t = r.Age - r.Delay;
                if (t < 0f) { GenesisVfxKit.SetRootState(r.R, 0f, 1f); continue; }
                if (!r.Started)
                {
                    r.Started = true;
                    Vector3 p = r.T.position;
                    float k = r.T.localScale.y;
                    GenesisVfxKit.EmitBurst(_debris, p, 3 + Mathf.RoundToInt(2f * k), new Color(0.3f, 0.26f, 0.22f), 0.25f, 0.9f, 0.75f + 0.2f * k);
                    GenesisVfxKit.EmitBurst(_dust, p, 1 + (k > 1.6f ? 1 : 0), new Color(0.4f, 0.34f, 0.28f, 0.5f), 0.3f, 0.15f, 0.6f);
                    GenesisVfxKit.EmitBurst(_sparks, p + Vector3.up * 0.2f, 4, GenesisVfxKit.Hdr(GenesisVfxKit.Emerald, 2.5f), 0.2f, 1f, 0.6f);
                }
                // cresce (ease-out, ~0,25 s) → segura → recua (0,32 s) — sem estalo de escala
                float grow = t < GrowSeconds ? 1f - Mathf.Pow(1f - t / GrowSeconds, 3f) : 1f;
                float rec = Mathf.Clamp01((t - r.Life) / RecedeSeconds);
                grow *= 1f - rec * rec * (3f - 2f * rec);
                float pulse = Mathf.Clamp01(1.2f - t * 2.2f) + 0.25f;
                GenesisVfxKit.SetRootState(r.R, grow, pulse);
                if (rec >= 1f)
                {
                    r.T.gameObject.SetActive(false);
                    _rootPool[r.Variant].Push(r);
                    _roots.RemoveAt(i);
                }
            }
        }

        private void TickCracks(float dt)
        {
            for (int i = _cracks.Count - 1; i >= 0; i--)
            {
                var c = _cracks[i];
                c.Age += dt;
                float fade = Mathf.Clamp01(c.Age / 0.12f) * (1f - Mathf.Clamp01((c.Age - c.Life + 1f) / 1f));
                GenesisVfxKit.SetGroundState(c.R, fade, 1f);
                if (c.Age >= c.Life) { GenesisVfxKit.DestroyGroundEffect(c.Go); _cracks.RemoveAt(i); }
            }
        }

        private void TickCages(float dt)
        {
            foreach (var c in _cages.Values)
            {
                if (!c.T.gameObject.activeSelf) continue;
                if (!c.Fixed && _g != null && !c.Breaking)
                {
                    float rem = _g.RootRemaining(c.UnitId);
                    c.Remaining = rem > 0f ? rem : Mathf.Min(c.Remaining, 0f);
                }
                else if (c.Remaining > 0f) c.Remaining -= dt;
                Vector3 p = c.Fixed ? c.FixedPos : (UnitPosition?.Invoke(c.UnitId) ?? c.T.position);
                c.T.position = new Vector3(p.x, SurfaceY(p.x, p.z), p.z);
                if (c.Remaining > 0f) c.Grow = Mathf.MoveTowards(c.Grow, 1f, dt / GrowSeconds);
                else c.Grow = Mathf.MoveTowards(c.Grow, 0f, dt / (c.Breaking ? 0.12f : RecedeSeconds));
                float ease = 1f - Mathf.Pow(1f - c.Grow, 3f);
                float pulse = c.Remaining > 0f ? 0.35f + 0.35f * Mathf.Sin(_time * 7f) * Mathf.Clamp01(1.5f - c.Remaining) : 0.2f;
                GenesisVfxKit.SetRootState(c.R, ease, Mathf.Clamp01(pulse));
                c.T.Rotate(0f, dt * 6f, 0f);
                if (c.Grow <= 0f && c.Remaining <= 0f) { c.T.gameObject.SetActive(false); c.Breaking = false; }
            }
            foreach (var sn in _g.Snares) if (!HasCage(sn.UnitId)) ShowCage(sn.UnitId, sn.Remaining);
        }

        private void TickNodes(float dt)
        {
            for (int i = 0; i < _g.Nodes.Count; i++)
            {
                var n = _g.Nodes[i];
                if (!_nodes.TryGetValue(n.Index, out var fx)) { fx = BuildNode(n); _nodes[n.Index] = fx; }
                if (fx.Alive && !n.IsAlive)
                {
                    fx.Alive = false;
                    Vector3 c = fx.T.position + Vector3.up * 1.1f;
                    GenesisVfxKit.EmitBurst(_debris, c, 14, new Color(0.35f, 0.9f, 0.55f), 0.4f, 0.5f, 0.8f);
                    GenesisVfxKit.EmitBurst(_sparks, c, 40, GenesisVfxKit.Hdr(GenesisVfxKit.Emerald, 3f), 0.5f, 0.4f, 0.9f);
                    GenesisVfxKit.EmitBurst(_dust, fx.T.position, 5, new Color(0.35f, 0.85f, 0.5f, 0.35f), 0.8f, 0.2f, 0.6f);
                    SkillWorldVfx.Impact(c, fx.T.position.y, GenesisVfxKit.Emerald, GenesisVfxKit.Gold, 1.2f, 2f, 1f);
                    fx.T.gameObject.SetActive(false);
                }
                if (!fx.Alive) continue;
                fx.Hit = Mathf.Max(0f, fx.Hit - dt);
                fx.Grow = Mathf.MoveTowards(fx.Grow, 1f, dt / 0.8f);
                float ease = 1f - Mathf.Pow(1f - fx.Grow, 3f);
                GenesisVfxKit.SetRootState(fx.Roots, ease, 0.35f + 0.3f * Mathf.Sin(_time * 3f + i) + fx.Hit * 2f);
                float bud = Mathf.Clamp01((fx.Grow - 0.35f) / 0.65f);
                float bob = 1f + 0.035f * Mathf.Sin(_time * 2.4f + i) + fx.Hit * 0.5f;
                fx.Bud.localScale = Vector3.one * Mathf.Max(0.001f, bud * bob);
                fx.Bud.Rotate(0f, dt * 12f, 0f);
                if (fx.Link != null)
                {
                    Vector3 a = fx.T.position + Vector3.up * 1.4f;
                    Vector3 b = BossCorePosition != null ? BossCorePosition() : a;
                    for (int k = 0; k < fx.Link.positionCount; k++)
                    {
                        float u = k / (float)(fx.Link.positionCount - 1);
                        Vector3 p = Vector3.Lerp(a, b, u) + Vector3.up * Mathf.Sin(u * Mathf.PI) * 2.2f
                                    + new Vector3(Mathf.Sin(_time * 4f + u * 9f), 0f, Mathf.Cos(_time * 3f + u * 7f)) * 0.15f * Mathf.Sin(u * Mathf.PI);
                        fx.Link.SetPosition(k, p);
                    }
                    float a01 = (0.16f + 0.1f * Mathf.Sin(_time * 5f + i)) * bud;
                    fx.Link.startColor = new Color(0.3f, 1f, 0.55f, a01); fx.Link.endColor = new Color(1f, 0.85f, 0.4f, a01 * 0.7f);
                }
            }
        }

        private NodeFx BuildNode(GenesisVitalNode n)
        {
            var fx = new NodeFx();
            fx.T = new GameObject("GenesisVitalNode_" + n.Index).transform;
            fx.T.SetParent(transform, false);
            fx.T.position = new Vector3(n.X, SurfaceY(n.X, n.Z), n.Z);
            fx.T.rotation = Quaternion.Euler(0f, n.Index * 47f, 0f);
            fx.Roots = GenesisVfxKit.MeshObject("NodeRootPetals", fx.T, _nodeRootsMesh, GenesisVfxKit.RootMaterial(), true).GetComponent<Renderer>();
            GenesisVfxKit.SetRootState(fx.Roots, 0f, 0.5f);
            fx.Bud = GenesisVfxKit.MeshObject("NodeCrystalBulb", fx.T, _budMesh, _nodeCrystalMat).transform;
            fx.Bud.localPosition = new Vector3(0f, 0.12f, 0f);
            fx.Bud.localScale = Vector3.one * 0.001f;
            var light = new GameObject("NodeLight").AddComponent<Light>();
            light.transform.SetParent(fx.T, false); light.transform.localPosition = Vector3.up * 1.0f;
            light.type = LightType.Point; light.color = GenesisVfxKit.Emerald; light.range = 5.5f; light.intensity = 2.2f; light.shadows = LightShadows.None;
            fx.Spores = GenesisVfxKit.SoftSpores(fx.T, "NodeSpores", new Color(0.35f, 1f, 0.55f, 0.32f), 9f, 0.75f, 3.4f, 0.9f);
            fx.Spores.transform.localPosition = Vector3.up * 1.1f;
            fx.Sparks = GenesisVfxKit.Motes(fx.T, "NodeSporeSparks", GenesisVfxKit.Hdr(GenesisVfxKit.Emerald, 2.2f), 10f, 0.06f, 0.35f, 2.6f, 0.8f, 70);
            fx.Sparks.transform.localPosition = Vector3.up * 1.2f;
            var lgo = new GameObject("NodeHealLink");
            lgo.transform.SetParent(fx.T, false);
            fx.Link = lgo.AddComponent<LineRenderer>();
            fx.Link.positionCount = 20; fx.Link.useWorldSpace = true;
            fx.Link.widthCurve = new AnimationCurve(new Keyframe(0f, 0.12f), new Keyframe(0.5f, 0.07f), new Keyframe(1f, 0.04f));
            fx.Link.sharedMaterial = GenesisVfxKit.GlowMaterial();
            fx.Link.textureMode = LineTextureMode.Stretch;
            fx.Link.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return fx;
        }

        private void TickPools(float dt)
        {
            for (int i = _pools.Count - 1; i >= 0; i--)
            {
                var p = _pools[i];
                bool alive = _g.Pools.Contains(p.Src) && p.Src.Remaining > 0f;
                float target = alive ? Mathf.Clamp01(p.Src.Remaining / 1.5f) : 0f;
                p.Fade = Mathf.MoveTowards(p.Fade, target, dt * 2.5f);
                GenesisVfxKit.SetGroundState(p.R, p.Fade, 1f);
                if (p.Motes != null) { var em = p.Motes.emission; em.rateOverTime = 14f * p.Fade; }
                if (!alive && p.Fade <= 0f) { GenesisVfxKit.DestroyGroundEffect(p.Go); Kill(p.Holder); _pools.RemoveAt(i); }
            }
            foreach (var src in _g.Pools)
            {
                bool has = false; foreach (var p in _pools) if (p.Src == src) { has = true; break; }
                if (has) continue;
                var c = new Vector3(src.X, SurfaceY(src.X, src.Z), src.Z);
                var holder = new GameObject("GenesisHealPool").transform; holder.SetParent(transform, false); holder.position = c;
                var go = GenesisVfxKit.GroundEffect("HealPoolDecal", holder, 1, 2, c, Vector3.forward, src.Radius, 0f, Surf);
                var pf = new PoolFx { Src = src, Go = go, Holder = holder.gameObject, R = go.GetComponent<Renderer>() };
                var mt = new GameObject("PoolMotes").transform; mt.SetParent(holder, false); mt.position = c + Vector3.up * 0.15f;
                pf.Motes = GenesisVfxKit.Motes(mt, "PoolMotesPs", GenesisVfxKit.Hdr(Color.Lerp(GenesisVfxKit.Gold, GenesisVfxKit.Emerald, 0.4f), 1.8f), 14f, 0.07f, 0.3f, 2.4f, 0.5f, 90);
                var sh = pf.Motes.shape; sh.shapeType = ParticleSystemShapeType.Circle; sh.radius = src.Radius * 0.8f; sh.rotation = new Vector3(-90f, 0f, 0f);
                var light = new GameObject("PoolLight").AddComponent<Light>();
                light.transform.SetParent(holder, false); light.transform.position = c + Vector3.up * 0.6f;
                light.type = LightType.Point; light.color = Color.Lerp(GenesisVfxKit.Emerald, GenesisVfxKit.Gold, 0.3f); light.range = src.Radius * 2.2f; light.intensity = 1.6f; light.shadows = LightShadows.None;
                _pools.Add(pf);
            }
        }

        private static void Kill(UnityEngine.Object o) { if (o == null) return; if (Application.isPlaying) Destroy(o); else DestroyImmediate(o); }

        private void OnDestroy()
        {
            if (_camHooked) UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering -= OnBeginCamera;
            if (_liftVolume != null) Kill(_liftVolume.sharedProfile);
            Kill(_nodeCrystalMat);
            foreach (var c in _cracks) GenesisVfxKit.DestroyGroundEffect(c.Go);
            GenesisVfxKit.DestroyGroundEffect(_tele);
        }
    }
}
