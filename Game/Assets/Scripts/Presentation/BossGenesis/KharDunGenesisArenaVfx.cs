using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Combat;
using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// VFX de arena da Gênese (procedural, URP): telegraph de linha/leque das Raízes Sísmicas no chão, erupção de raízes
    /// brancas/douradas, gaiola de raízes em quem está Enraizado, Nódulos Vitais (flor de cristal + elo de cura com o
    /// Boss), Poças Luminosas e a onda da skill Raízes da Gênese. Lê o estado do <see cref="CrabGenesisMechanics"/>.
    /// </summary>
    public sealed class KharDunGenesisArenaVfx : MonoBehaviour
    {
        public Func<float, float, float> GroundY;
        public Func<string, Vector3?> UnitPosition;
        public Func<Vector3> BossCorePosition;

        private CrabGenesisMechanics _g;
        private Mesh _spikeMesh, _cageMesh, _stripMesh, _fanMesh, _discMesh, _budMesh, _stalkMesh, _petalRootMesh;
        private Material _gold, _white, _teleFill, _teleEdge, _poolMat, _budMat, _nodeRootMat;
        private GameObject _tele, _teleProgress;
        private MeshFilter _teleMf, _teleProgMf;
        private GenesisRootShape _teleShape = (GenesisRootShape)(-1);

        private sealed class Spike { public Transform T; public float Age, Life, Delay, Height; public bool White; }
        private readonly List<Spike> _spikes = new List<Spike>();
        private readonly Stack<Transform> _spikePoolGold = new Stack<Transform>();
        private readonly Stack<Transform> _spikePoolWhite = new Stack<Transform>();

        private sealed class Cage { public Transform T; public string UnitId; public float Remaining, Total; public float Fade; public Vector3 FixedPos; public bool Fixed; }
        private readonly Dictionary<string, Cage> _cages = new Dictionary<string, Cage>();

        private sealed class NodeFx { public Transform T; public Transform Bud; public LineRenderer Link; public ParticleSystem Spores; public bool Alive = true; public float Hit; }
        private readonly Dictionary<int, NodeFx> _nodes = new Dictionary<int, NodeFx>();
        private sealed class PoolFx { public Transform T; public Material Mat; public ParticleSystem Motes; public GenesisSporePool Src; }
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

        private void BuildShared()
        {
            _gold = GenesisVfxKit.NewRootMaterial(true);
            _white = GenesisVfxKit.NewRootMaterial(false);
            // Ouro saturado (sem estourar para branco no ACES/Bloom) e raiz branca com brilho esmeralda.
            GenesisVfxKit.SetEmission(_gold, GenesisVfxKit.Hdr(GenesisVfxKit.Gold, 0.85f));
            GenesisVfxKit.SetEmission(_white, GenesisVfxKit.Hdr(GenesisVfxKit.Emerald, 0.55f));
            _teleFill = GenesisVfxKit.NewAdditiveTint(new Color(0.1f, 0.9f, 0.45f, 0.35f));
            _teleEdge = GenesisVfxKit.NewAdditiveTint(new Color(0.3f, 1f, 0.6f, 0.8f));
            _poolMat = GenesisVfxKit.NewAdditiveTint(new Color(0.35f, 1f, 0.55f, 0.6f));
            _budMat = GenesisVfxKit.NewCrystalMaterial();
            GenesisVfxKit.SetTint(_budMat, new Color(0.28f, 1f, 0.6f, 0.7f));
            _nodeRootMat = GenesisVfxKit.NewRootMaterial(true);

            // espinho de raiz: tubo curvo afinando (≈1 m), escalado por instância
            var l = new List<List<Vector3>>(); var r = new List<float>();
            var line = new List<Vector3>();
            for (int i = 0; i <= 8; i++) { float u = i / 8f; line.Add(new Vector3(Mathf.Sin(u * 2.2f) * 0.18f, u, Mathf.Sin(u * 3.1f) * 0.06f)); }
            l.Add(line); r.Add(0.09f);
            var side = new List<Vector3>();
            for (int i = 0; i <= 6; i++) { float u = i / 6f; side.Add(new Vector3(0.05f + u * 0.25f, 0.35f + u * 0.4f, -u * 0.08f)); }
            l.Add(side); r.Add(0.035f);
            _spikeMesh = GenesisVfxKit.TubesMesh("GenesisRootSpike", l, r, 0.08f, 6);

            // gaiola: 6 raízes espiralando um cilindro (r 0,55 m, h 1,7 m)
            var cl = new List<List<Vector3>>(); var cr = new List<float>();
            for (int k = 0; k < 6; k++)
            {
                var c = new List<Vector3>();
                float ph = k / 6f * Mathf.PI * 2f;
                for (int i = 0; i <= 12; i++)
                {
                    float u = i / 12f; float a = ph + u * 2.4f; float rad = Mathf.Lerp(0.62f, 0.32f, u);
                    c.Add(new Vector3(Mathf.Cos(a) * rad, u * 1.7f, Mathf.Sin(a) * rad));
                }
                cl.Add(c); cr.Add(0.06f);
            }
            _cageMesh = GenesisVfxKit.TubesMesh("GenesisRootCage", cl, cr, 0.2f, 5);

            _discMesh = GenesisVfxKit.GroundDisc(1f);
            _budMesh = GenesisVfxKit.CrystalCluster(0.32f, 1.25f, 5, 77);
            var sl = new List<List<Vector3>>(); var sr = new List<float>();
            var stalk = new List<Vector3>(); for (int i = 0; i <= 6; i++) { float u = i / 6f; stalk.Add(new Vector3(Mathf.Sin(u * 3f) * 0.1f, u * 0.9f, 0f)); }
            sl.Add(stalk); sr.Add(0.12f);
            _stalkMesh = GenesisVfxKit.TubesMesh("GenesisNodeStalk", sl, sr, 0.5f, 6);
            var pl = new List<List<Vector3>>(); var pr = new List<float>();
            for (int k = 0; k < 7; k++)
            {
                var p = new List<Vector3>(); float a = k / 7f * Mathf.PI * 2f;
                for (int i = 0; i <= 6; i++) { float u = i / 6f; p.Add(new Vector3(Mathf.Cos(a) * u * 1.6f, 0.08f + Mathf.Sin(u * Mathf.PI) * 0.18f, Mathf.Sin(a) * u * 1.6f)); }
                pl.Add(p); pr.Add(0.07f);
            }
            _petalRootMesh = GenesisVfxKit.TubesMesh("GenesisNodeRoots", pl, pr, 0.15f, 5);

            _tele = GenesisVfxKit.MeshObject("RootTelegraph", transform, null, _teleFill);
            _teleMf = _tele.GetComponent<MeshFilter>();
            _teleProgress = GenesisVfxKit.MeshObject("RootTelegraphProgress", _tele.transform, null, _teleEdge);
            _teleProgMf = _teleProgress.GetComponent<MeshFilter>();
            _tele.SetActive(false);
        }

        // ===================== API de eventos =====================

        /// <summary>Erupção ao longo da forma resolvida (linha ou leque) — raízes brancas e douradas.</summary>
        public void EruptStrike(GenesisRootStrike s)
        {
            var o = new Vector3(s.OriginX, 0f, s.OriginZ);
            var d = new Vector3(s.DirX, 0f, s.DirZ).normalized;
            var rng = new System.Random(s.GetHashCode() ^ (int)(Time.time * 1000));
            if (s.Shape == GenesisRootShape.Line)
            {
                var side = Vector3.Cross(Vector3.up, d);
                for (float t = 1.2f; t <= CrabGenesisTuning.RootLineLength; t += 0.9f)
                    for (int k = 0; k < 2; k++)
                    {
                        float off = ((float)rng.NextDouble() * 2f - 1f) * CrabGenesisTuning.RootLineHalfWidth * 0.85f;
                        AddSpike(o + d * t + side * off, t / CrabGenesisTuning.RootLineLength * 0.35f, 1.4f + (float)rng.NextDouble() * 1.2f, rng.NextDouble() < 0.4, rng);
                    }
            }
            else
            {
                for (float rr = 1.4f; rr <= CrabGenesisTuning.RootConeRadius; rr += 1.0f)
                {
                    int n = Mathf.Max(2, Mathf.RoundToInt(rr * 0.9f));
                    for (int k = 0; k < n; k++)
                    {
                        float a = Mathf.Lerp(-CrabGenesisTuning.RootConeHalfAngleDeg, CrabGenesisTuning.RootConeHalfAngleDeg, (k + (float)rng.NextDouble() * 0.8f) / n);
                        var p = o + Quaternion.Euler(0f, a, 0f) * d * rr;
                        AddSpike(p, rr / CrabGenesisTuning.RootConeRadius * 0.3f, 1.2f + (float)rng.NextDouble() * 1.1f, rng.NextDouble() < 0.4, rng);
                    }
                }
            }
        }

        /// <summary>Onda da skill: leque de raízes saindo da espada cravada (8 m / 28°).</summary>
        public void SkillWave(Vector3 origin, Vector3 dir)
        {
            dir.y = 0f; dir.Normalize();
            var rng = new System.Random((int)(Time.time * 977));
            for (float rr = 0.9f; rr <= GenesisRootsSkill.RangeMeters; rr += 0.7f)
            {
                int n = Mathf.Max(2, Mathf.RoundToInt(rr * 0.8f));
                for (int k = 0; k < n; k++)
                {
                    float a = Mathf.Lerp(-GenesisRootsSkill.HalfAngleDeg, GenesisRootsSkill.HalfAngleDeg, (k + (float)rng.NextDouble() * 0.8f) / n);
                    var p = origin + Quaternion.Euler(0f, a, 0f) * dir * rr;
                    AddSpike(p, rr / GenesisRootsSkill.RangeMeters * GenesisRootsSkill.ImpactSeconds, 0.8f + (float)rng.NextDouble() * 0.9f, rng.NextDouble() < 0.45, rng, 1.6f);
                }
            }
            SkillWorldVfx.GroundShockwave(new Vector3(origin.x, Y(origin.x, origin.z) + 0.06f, origin.z), 2.2f, GenesisVfxKit.Emerald, GenesisVfxKit.Gold, 0.6f);
            SkillWorldVfx.CastFlash(origin + Vector3.up * 0.6f, GenesisVfxKit.Gold, 1.2f);
        }

        private void AddSpike(Vector3 pos, float delay, float height, bool white, System.Random rng, float life = 1.5f)
        {
            var pool = white ? _spikePoolWhite : _spikePoolGold;
            Transform t = pool.Count > 0 ? pool.Pop() : GenesisVfxKit.MeshObject(white ? "RootSpikeW" : "RootSpikeG", transform, _spikeMesh, white ? _white : _gold).transform;
            t.gameObject.SetActive(true);
            t.position = new Vector3(pos.x, Y(pos.x, pos.z) - 0.1f, pos.z);
            t.rotation = Quaternion.Euler(((float)rng.NextDouble() - 0.5f) * 30f, (float)rng.NextDouble() * 360f, ((float)rng.NextDouble() - 0.5f) * 30f);
            t.localScale = Vector3.zero;
            _spikes.Add(new Spike { T = t, Delay = delay, Life = life, Height = height, White = white });
        }

        /// <summary>Gaiola de raízes numa unidade (Enraizada). fixedPos = inimigo comum preso pela skill.</summary>
        public void ShowCage(string unitId, float seconds, Vector3? fixedPos = null)
        {
            if (string.IsNullOrEmpty(unitId)) return;
            if (!_cages.TryGetValue(unitId, out var c))
            {
                c = new Cage { UnitId = unitId, T = GenesisVfxKit.MeshObject("RootCage_" + unitId, transform, _cageMesh, _white).transform };
                var gold = GenesisVfxKit.MeshObject("RootCageGold", c.T, _cageMesh, _gold).transform;
                gold.localRotation = Quaternion.Euler(0f, 30f, 0f); gold.localScale = new Vector3(0.82f, 0.9f, 0.82f);
                _cages[unitId] = c;
            }
            c.T.gameObject.SetActive(true);
            c.Remaining = c.Total = Mathf.Max(0.2f, seconds);
            c.Fixed = fixedPos.HasValue; c.FixedPos = fixedPos ?? Vector3.zero;
            c.Fade = 0f;
        }

        /// <summary>Raízes cortadas: a gaiola estoura em lascas.</summary>
        public void BreakCage(string unitId)
        {
            if (!_cages.TryGetValue(unitId, out var c) || !c.T.gameObject.activeSelf) return;
            SkillWorldVfx.Impact(c.T.position + Vector3.up * 0.8f, c.T.position.y, GenesisVfxKit.Gold, GenesisVfxKit.Emerald, 0.8f, 1.2f, 0.8f);
            c.Remaining = 0f;
        }

        public bool HasCage(string unitId) => _cages.TryGetValue(unitId, out var c) && c.T.gameObject.activeSelf && c.Remaining > 0f;

        /// <summary>Transform do nódulo (cria a flor de cristal na hora) — vira o T do inimigo clicável.</summary>
        public Transform EnsureNodeTransform(GenesisVitalNode n)
        {
            if (!_nodes.TryGetValue(n.Index, out var fx)) { fx = BuildNode(n); _nodes[n.Index] = fx; }
            return fx.T;
        }

        /// <summary>Rewind / Boss novo: some com nódulos, gaiolas, poças e telegraph.</summary>
        public void ResetState()
        {
            foreach (var n in _nodes.Values) if (n.T != null) Kill(n.T.gameObject);
            _nodes.Clear();
            foreach (var p in _pools) { if (p.T != null) Kill(p.T.gameObject); Kill(p.Mat); }
            _pools.Clear();
            foreach (var c in _cages.Values) { c.Remaining = 0f; c.Fade = 0f; if (c.T != null) c.T.gameObject.SetActive(false); }
            foreach (var sp in _spikes) { sp.T.gameObject.SetActive(false); (sp.White ? _spikePoolWhite : _spikePoolGold).Push(sp.T); }
            _spikes.Clear();
            if (_tele != null) _tele.SetActive(false);
        }

        public void NodeHit(int index) { if (_nodes.TryGetValue(index, out var n)) n.Hit = 0.25f; }

        public Vector3? NodeWorldPos(int index) => _nodes.TryGetValue(index, out var n) && n.Alive ? n.T.position + Vector3.up * 1.2f : (Vector3?)null;

        // ===================== Tick =====================

        private void LateUpdate() => Tick(Time.deltaTime);

        public void Tick(float dt)
        {
            _time += dt;
            if (_g == null) return;
            TickTelegraph();
            TickSpikes(dt);
            TickCages(dt);
            TickNodes(dt);
            TickPools();
        }

        private void TickTelegraph()
        {
            var s = _g.RootStrike;
            if (!s.IsTelegraphing) { if (_tele.activeSelf) _tele.SetActive(false); return; }
            if (_teleShape != s.Shape)
            {
                _teleShape = s.Shape;
                _teleMf.sharedMesh = s.Shape == GenesisRootShape.Line
                    ? GenesisVfxKit.GroundStrip(CrabGenesisTuning.RootLineLength, CrabGenesisTuning.RootLineHalfWidth)
                    : GenesisVfxKit.GroundFan(CrabGenesisTuning.RootConeRadius, CrabGenesisTuning.RootConeHalfAngleDeg);
                _teleProgMf.sharedMesh = _teleMf.sharedMesh;
            }
            if (!_tele.activeSelf) _tele.SetActive(true);
            float y = Y(s.OriginX, s.OriginZ) + 0.08f;
            _tele.transform.position = new Vector3(s.OriginX, y, s.OriginZ);
            _tele.transform.rotation = Quaternion.LookRotation(new Vector3(s.DirX, 0f, s.DirZ), Vector3.up);
            float p = s.TelegraphProgress01;
            float flick = 0.75f + 0.25f * Mathf.Sin(_time * 22f);
            GenesisVfxKit.SetTint(_teleFill, new Color(0.08f, 0.85f, 0.42f, (0.22f + 0.25f * p) * flick));
            // frente de progresso: o preenchimento cresce da origem até a ponta = momento do impacto
            _teleProgress.transform.localPosition = new Vector3(0f, 0.01f, 0f);
            _teleProgress.transform.localScale = new Vector3(s.Shape == GenesisRootShape.Line ? 1f : p, 1f, p);
            GenesisVfxKit.SetTint(_teleEdge, new Color(0.35f, 1f, 0.55f, 0.45f + 0.45f * p));
        }

        private void TickSpikes(float dt)
        {
            for (int i = _spikes.Count - 1; i >= 0; i--)
            {
                var s = _spikes[i];
                s.Age += dt;
                float t = s.Age - s.Delay;
                if (t < 0f) { s.T.localScale = Vector3.zero; continue; }
                float rise = Mathf.Clamp01(t / 0.16f);
                float sink = Mathf.Clamp01((t - s.Life) / 0.45f);
                float k = Mathf.SmoothStep(0f, 1f, rise) * (1f - sink);
                s.T.localScale = new Vector3(1f, s.Height, 1f) * Mathf.Max(0.0001f, k) * (0.85f + 0.15f * Mathf.Sin(t * 30f) * (1f - rise));
                if (sink >= 1f)
                {
                    s.T.gameObject.SetActive(false);
                    (s.White ? _spikePoolWhite : _spikePoolGold).Push(s.T);
                    _spikes.RemoveAt(i);
                }
            }
        }

        private void TickCages(float dt)
        {
            foreach (var c in _cages.Values)
            {
                if (!c.T.gameObject.activeSelf) continue;
                // gaiola da Gênese acompanha o estado real (corte/expiração)
                if (!c.Fixed && _g != null)
                {
                    float rem = _g.RootRemaining(c.UnitId);
                    if (rem <= 0f) c.Remaining = Mathf.Min(c.Remaining, 0f); else c.Remaining = rem;
                }
                else c.Remaining -= dt;
                Vector3 p = c.Fixed ? c.FixedPos : (UnitPosition?.Invoke(c.UnitId) ?? c.T.position);
                c.T.position = new Vector3(p.x, Y(p.x, p.z), p.z);
                c.Fade = c.Remaining > 0f ? Mathf.MoveTowards(c.Fade, 1f, dt * 8f) : Mathf.MoveTowards(c.Fade, 0f, dt * 4f);
                float shrink = c.Remaining > 0f ? Mathf.Lerp(0.82f, 1f, Mathf.Clamp01(c.Remaining / Mathf.Max(0.01f, c.Total))) : 1f;
                c.T.localScale = new Vector3(shrink, c.Fade, shrink);
                c.T.Rotate(0f, dt * 12f, 0f);
                if (c.Fade <= 0f && c.Remaining <= 0f) c.T.gameObject.SetActive(false);
            }
            // gaiolas novas (eventos já drenados pelo combate chamam ShowCage; aqui só garante o estado da Genesis)
            foreach (var sn in _g.Snares) if (!HasCage(sn.UnitId)) ShowCage(sn.UnitId, sn.Remaining);
        }

        private void TickNodes(float dt)
        {
            for (int i = 0; i < _g.Nodes.Count; i++)
            {
                var n = _g.Nodes[i];
                if (!_nodes.TryGetValue(n.Index, out var fx))
                {
                    fx = BuildNode(n);
                    _nodes[n.Index] = fx;
                }
                if (fx.Alive && !n.IsAlive)
                {
                    fx.Alive = false;
                    SkillWorldVfx.Impact(fx.T.position + Vector3.up * 1.1f, fx.T.position.y, GenesisVfxKit.Emerald, GenesisVfxKit.Gold, 1.2f, 2f, 1f);
                    fx.T.gameObject.SetActive(false);
                }
                if (!fx.Alive) continue;
                fx.Hit = Mathf.Max(0f, fx.Hit - dt);
                float grow = Mathf.Clamp01(fx.Bud.localScale.y + dt * 1.2f);
                float bob = 1f + 0.04f * Mathf.Sin(_time * 3f + i) + fx.Hit * 0.6f;
                fx.Bud.localScale = new Vector3(grow, grow, grow) * bob;
                fx.Bud.Rotate(0f, dt * 20f, 0f);
                if (fx.Link != null)
                {
                    Vector3 a = fx.T.position + Vector3.up * 1.4f;
                    Vector3 b = BossCorePosition != null ? BossCorePosition() : a;
                    for (int k = 0; k < fx.Link.positionCount; k++)
                    {
                        float u = k / (float)(fx.Link.positionCount - 1);
                        Vector3 p = Vector3.Lerp(a, b, u) + Vector3.up * Mathf.Sin(u * Mathf.PI) * 2.2f
                                    + new Vector3(Mathf.Sin(_time * 4f + u * 9f), 0f, Mathf.Cos(_time * 3f + u * 7f)) * 0.18f * Mathf.Sin(u * Mathf.PI);
                        fx.Link.SetPosition(k, p);
                    }
                    float a01 = 0.35f + 0.25f * Mathf.Sin(_time * 5f + i);
                    fx.Link.startColor = new Color(0.3f, 1f, 0.55f, a01); fx.Link.endColor = new Color(1f, 0.85f, 0.4f, a01 * 0.7f);
                }
            }
        }

        private NodeFx BuildNode(GenesisVitalNode n)
        {
            var fx = new NodeFx();
            fx.T = new GameObject("GenesisVitalNode_" + n.Index).transform;
            fx.T.SetParent(transform, false);
            fx.T.position = new Vector3(n.X, Y(n.X, n.Z), n.Z);
            GenesisVfxKit.MeshObject("NodeRoots", fx.T, _petalRootMesh, _white);
            GenesisVfxKit.MeshObject("NodeStalk", fx.T, _stalkMesh, _nodeRootMat);
            fx.Bud = GenesisVfxKit.MeshObject("NodeBud", fx.T, _budMesh, _budMat, true).transform;
            fx.Bud.localPosition = new Vector3(0f, 0.8f, 0f);
            fx.Bud.localScale = new Vector3(0.05f, 0.05f, 0.05f);
            var light = new GameObject("NodeLight").AddComponent<Light>();
            light.transform.SetParent(fx.Bud, false); light.transform.localPosition = Vector3.up * 0.6f;
            light.type = LightType.Point; light.color = GenesisVfxKit.Emerald; light.range = 5f; light.intensity = 3f; light.shadows = LightShadows.None;
            fx.Spores = GenesisVfxKit.Motes(fx.T, "NodeSpores", GenesisVfxKit.Hdr(GenesisVfxKit.Emerald, 2.2f), 14f, 0.12f, 0.5f, 2.4f, 0.9f, 90);
            fx.Spores.transform.localPosition = Vector3.up * 1.2f;
            var lgo = new GameObject("NodeHealLink");
            lgo.transform.SetParent(fx.T, false);
            fx.Link = lgo.AddComponent<LineRenderer>();
            fx.Link.positionCount = 16; fx.Link.useWorldSpace = true;
            fx.Link.widthCurve = new AnimationCurve(new Keyframe(0f, 0.16f), new Keyframe(0.5f, 0.1f), new Keyframe(1f, 0.05f));
            fx.Link.sharedMaterial = GenesisVfxKit.GlowMaterial();
            fx.Link.textureMode = LineTextureMode.Stretch;
            fx.Link.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return fx;
        }

        private void TickPools()
        {
            for (int i = _pools.Count - 1; i >= 0; i--)
            {
                var p = _pools[i];
                if (!_g.Pools.Contains(p.Src) || p.Src.Remaining <= 0f)
                {
                    Kill(p.T.gameObject); Kill(p.Mat); _pools.RemoveAt(i); continue;
                }
                float life = Mathf.Clamp01(p.Src.Remaining / 1.5f);
                GenesisVfxKit.SetTint(p.Mat, new Color(0.3f, 1f, 0.55f, (0.42f + 0.12f * Mathf.Sin(_time * 4f)) * life));
            }
            foreach (var src in _g.Pools)
            {
                bool has = false; foreach (var p in _pools) if (p.Src == src) { has = true; break; }
                if (has) continue;
                var pf = new PoolFx { Src = src, Mat = new Material(_poolMat) };
                pf.T = GenesisVfxKit.MeshObject("GenesisHealPool", transform, _discMesh, pf.Mat).transform;
                pf.T.position = new Vector3(src.X, Y(src.X, src.Z) + 0.07f, src.Z);
                pf.T.localScale = new Vector3(src.Radius, 1f, src.Radius);
                var ring = GenesisVfxKit.MeshObject("PoolCore", pf.T, _discMesh, _poolMat).transform;
                ring.localScale = new Vector3(0.45f, 1f, 0.45f); ring.localPosition = Vector3.up * 0.01f;
                pf.Motes = GenesisVfxKit.Motes(pf.T, "PoolMotes", GenesisVfxKit.Hdr(GenesisVfxKit.Gold, 2f), 18f, 0.1f, 0.7f, 1.8f, 0.7f, 100);
                var sh = pf.Motes.shape; sh.shapeType = ParticleSystemShapeType.Circle; sh.radius = 0.9f; sh.rotation = new Vector3(-90f, 0f, 0f);
                _pools.Add(pf);
            }
        }

        private static void Kill(UnityEngine.Object o) { if (o == null) return; if (Application.isPlaying) Destroy(o); else DestroyImmediate(o); }

        private void OnDestroy()
        {
            foreach (var m in new[] { _gold, _white, _teleFill, _teleEdge, _poolMat, _budMat, _nodeRootMat }) Kill(m);
            foreach (var p in _pools) Kill(p.Mat);
        }
    }
}
