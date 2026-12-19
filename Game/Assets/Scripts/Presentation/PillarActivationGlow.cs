using System.Collections.Generic;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Presentation.Audio;
using UnityEngine;
using UnityEngine.Rendering;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Brilho de um Pilar do Enigma (Cenário B). Estados: apagado → ATIVADO (ciano-branco) → ERRADO (vermelho) /
    /// CERTO (verde) → RESOLVIDO (roxo + azul). Ao mudar: emissão do cristal/emblema sobe, as arestas/runas acendem
    /// de baixo para cima (varredura), pulso suave, feixe de luz curto para cima + partículas e som.
    /// Reaproveita a luz que o dresser já pôs no pilar (Light_Socket_PuzzlePillar_XX) — não soma luz no orçamento da cena.
    /// Tudo aditivo com o shader do material-modelo SkillVfxAdditive (vai no build).
    /// </summary>
    public sealed class PillarActivationGlow : MonoBehaviour
    {
        public static readonly Color CyanWhite = new Color(0.62f, 0.96f, 1.0f);
        public static readonly Color Red = new Color(1.0f, 0.10f, 0.07f);
        public static readonly Color Green = new Color(0.22f, 1.0f, 0.38f);
        public static readonly Color Purple = new Color(0.66f, 0.22f, 1.0f);
        public static readonly Color Blue = new Color(0.20f, 0.55f, 1.0f);

        public PillarGlowState State { get; private set; } = PillarGlowState.Dormant;
        public int SymbolIndex { get; private set; } = -1;
        public float Height => _height;
        public Vector3 TopWorld => transform.position + Vector3.up * _height;

        private readonly List<Renderer> _pillarRenderers = new List<Renderer>();
        // Emissão da PEDRA: cada slot de material do FBX (turquoise = cristal, gilt/electrum/collars = arestas/frisos,
        // graphite = nicho do emblema, stone/basalt = corpo) recebe a cor do estado por MaterialPropertyBlock por slot.
        public enum StoneEmissionPart { Body = 0, Trim = 1, Recess = 2, Crystal = 3 }
        private struct EmissiveSlot { public Renderer R; public int Slot; public StoneEmissionPart Part; public Color Orig; }
        private readonly List<EmissiveSlot> _slots = new List<EmissiveSlot>();
        private readonly List<Material> _instancedMats = new List<Material>();
        private MaterialPropertyBlock _stoneMpb;
        public int EmissiveSlotCount => _slots.Count;

        // Subida do brilho: overlay aditivo (shader VFX_PillarClimbGlow) sobre a malha LOD0 do pilar.
        public const string ClimbShaderResourcePath = "Shaders/VFX/VFX_PillarClimbGlow";
        public const float SweepSeconds = 1.3f;
        private struct ClimbSlot { public Renderer R; public int Slot; public StoneEmissionPart Part; }
        private readonly List<ClimbSlot> _climb = new List<ClimbSlot>();
        private readonly List<Renderer> _climbRenderers = new List<Renderer>();
        private static Material _climbMat;
        private static bool _climbTried;
        private static readonly int GlowColorId = Shader.PropertyToID("_GlowColor");
        private static readonly int GlowHeightId = Shader.PropertyToID("_GlowHeight");
        private static readonly int IntensityId = Shader.PropertyToID("_Intensity");
        public int ClimbSlotCount => _climb.Count;
        public float GlowFrontY { get; private set; }

        /// <summary>Material da subida (Resources → vai no build). null se o shader faltar: cai na emissão do Lit inteira.</summary>
        public static Material ClimbMaterial
        {
            get
            {
                if (_climbTried) return _climbMat;
                _climbTried = true;
                var sh = Resources.Load<Shader>(ClimbShaderResourcePath);
                if (sh != null && sh.isSupported) _climbMat = new Material(sh) { name = "pd_pillar_climb_glow" };
                return _climbMat;
            }
        }

        /// <summary>Altura (Y do mundo) da frente da subida: começa abaixo da base e termina acima do topo.</summary>
        public static float ClimbFrontY(float baseY, float height, float sweep01) =>
            Mathf.Lerp(baseY - 0.35f, baseY + height + 0.45f, Mathf.Clamp01(sweep01));

        /// <summary>Espelho em CPU do shader (testes): brilho num ponto de altura y.</summary>
        public static float ClimbGlowAt(float y, float frontY, float softness = 0.18f, float ringWidth = 0.32f, float ringBoost = 2.2f)
        {
            float lit = Mathf.Clamp01((frontY - y) / Mathf.Max(softness, 1e-3f) + 0.5f);
            float d = (y - frontY) / Mathf.Max(ringWidth, 1e-3f);
            return lit * 0.7f + Mathf.Exp(-d * d * 2f) * ringBoost;
        }
        private Light _light;
        private Color _lightOrigColor;
        private float _lightOrigIntensity;
        private float _height = 4.6f;
        private float _halfW = 0.6f;

        private MeshRenderer _emblem, _crystalGlow, _shaftA, _shaftB, _baseGlow;
        private ParticleSystem _motes;
        private MaterialPropertyBlock _mpb;
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

        private float _sweep = 1f;      // 0..1 varredura base→topo
        private float _shaft;           // 1 → 0 feixe
        private float _time;
        private Transform _cam;
        private Vector3 _faceDir = Vector3.back;

        /// <summary>Liga ao pilar da cena. <paramref name="pillarRoot"/> = o FBX cavern_light_pillar_4sides (pode ser null: usa o socket).</summary>
        public void Bind(Transform pillarRoot, Light existingLight, Vector3 faceTowards)
        {
            _mpb = new MaterialPropertyBlock();
            if (pillarRoot != null)
            {
                pillarRoot.GetComponentsInChildren(true, _pillarRenderers);
                var b = new Bounds(pillarRoot.position, Vector3.zero);
                bool any = false;
                for (int i = 0; i < _pillarRenderers.Count; i++)
                {
                    var r = _pillarRenderers[i];
                    if (r == null || r is ParticleSystemRenderer) continue;
                    if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
                    // _EMISSION é keyword (não vai por MPB): liga uma vez por instância no Bind; a COR vai por MPB a cada frame.
                    var shared = r.sharedMaterials;
                    bool needs = false;
                    for (int j = 0; j < shared.Length; j++) if (shared[j] != null && shared[j].HasProperty(EmissionId)) needs = true;
                    if (!needs) continue;
                    var mats = r.materials; // uma alocação no Bind (instâncias só deste pilar)
                    for (int j = 0; j < mats.Length; j++)
                    {
                        var m = mats[j];
                        if (m == null || !m.HasProperty(EmissionId)) continue;
                        bool wasOn = m.IsKeywordEnabled("_EMISSION");
                        Color orig = wasOn ? m.GetColor(EmissionId) : Color.black;
                        m.EnableKeyword("_EMISSION");
                        m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                        m.SetColor(EmissionId, orig);
                        _instancedMats.Add(m);
                        _slots.Add(new EmissiveSlot { R = r, Slot = j, Part = ClassifyPart(shared[j] != null ? shared[j].name : m.name), Orig = orig });
                    }
                }
                BuildClimbOverlays(pillarRoot);
                if (any)
                {
                    transform.position = new Vector3(b.center.x, b.min.y, b.center.z);
                    _height = Mathf.Max(1.5f, b.size.y);
                    // bounds incluem pedestal/base: o fuste tem ~1/3 da largura (medido nas capturas)
                    _halfW = Mathf.Clamp(Mathf.Min(b.extents.x, b.extents.z) * 0.36f, 0.18f, 1.0f);
                }
            }
            _light = existingLight;
            if (_light != null) { _lightOrigColor = _light.color; _lightOrigIntensity = _light.intensity; }
            Vector3 f = faceTowards - transform.position; f.y = 0f;
            _faceDir = f.sqrMagnitude > 0.01f ? f.normalized : Vector3.back;
            // usa os eixos do próprio modelo (as runas colam nas quinas reais) e a face que olha para a praça
            if (pillarRoot != null)
            {
                Vector3 best = _faceDir; float bd = -2f;
                Vector3 fw = pillarRoot.forward; fw.y = 0f; Vector3 rt = pillarRoot.right; rt.y = 0f;
                if (fw.sqrMagnitude > 1e-4f && rt.sqrMagnitude > 1e-4f)
                {
                    foreach (var cand in new[] { fw.normalized, -fw.normalized, rt.normalized, -rt.normalized })
                    {
                        float d = Vector3.Dot(cand, _faceDir);
                        if (d > bd) { bd = d; best = cand; }
                    }
                    _faceDir = best;
                }
            }
            BuildOverlays();
            Apply(0f);
        }

        private void BuildClimbOverlays(Transform pillarRoot)
        {
            var mat = ClimbMaterial;
            if (mat == null) return;
            // só LOD0 (overlay fora do LODGroup: se duplicasse todos os LODs, somaria brilho)
            var src = new List<Renderer>();
            var lod = pillarRoot.GetComponentInChildren<LODGroup>(true);
            if (lod != null)
            {
                var lods = lod.GetLODs();
                if (lods.Length > 0) foreach (var r in lods[0].renderers) if (r != null) src.Add(r);
            }
            if (src.Count == 0) foreach (var r in _pillarRenderers) if (r is MeshRenderer) src.Add(r);
            foreach (var r in src)
            {
                var mf = r.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null) continue;
                var shared = r.sharedMaterials;
                bool any = false;
                for (int j = 0; j < shared.Length; j++)
                {
                    var part = ClassifyPart(shared[j] != null ? shared[j].name : "");
                    if (part == StoneEmissionPart.Trim || part == StoneEmissionPart.Recess) any = true;
                }
                if (!any) continue;
                var go = new GameObject("ClimbGlowOverlay");
                go.transform.SetParent(r.transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = mf.sharedMesh;
                var mr = go.AddComponent<MeshRenderer>();
                var arr = new Material[shared.Length];
                for (int j = 0; j < arr.Length; j++) arr[j] = mat;
                mr.sharedMaterials = arr;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
                mr.lightProbeUsage = LightProbeUsage.Off;
                mr.reflectionProbeUsage = ReflectionProbeUsage.Off;
                mr.enabled = false;
                _climbRenderers.Add(mr);
                for (int j = 0; j < shared.Length; j++)
                    _climb.Add(new ClimbSlot { R = mr, Slot = j, Part = ClassifyPart(shared[j] != null ? shared[j].name : "") });
            }
        }

        /// <summary>Qual parte do pilar é este material (nomes do FBX cavern_light_pillar_4sides).</summary>
        public static StoneEmissionPart ClassifyPart(string materialName)
        {
            string n = (materialName ?? "").ToLowerInvariant();
            if (n.Contains("turquoise") || n.Contains("crystal") || n.Contains("cristal") || n.Contains("glow")) return StoneEmissionPart.Crystal;
            if (n.Contains("gilt") || n.Contains("electrum") || n.Contains("collar") || n.Contains("gold")) return StoneEmissionPart.Trim;
            if (n.Contains("graphite") || n.Contains("emblem") || n.Contains("recess")) return StoneEmissionPart.Recess;
            return StoneEmissionPart.Body;
        }

        private static Color Saturated(Color c)
        {
            float mx = Mathf.Max(c.r, Mathf.Max(c.g, c.b)), mn = Mathf.Min(c.r, Mathf.Min(c.g, c.b));
            if (mx <= 1e-4f) return c;
            float k = 0.55f; // puxa o mínimo para baixo: (0.62,0.96,1) → ciano mais puro
            return new Color((c.r - mn * k) / mx, (c.g - mn * k) / mx, (c.b - mn * k) / mx, 1f);
        }

        private void BuildOverlays()
        {
            _emblem = MakeQuad("Emblem", PillarGlowAssets.GlyphMat(0), _faceDir * (_halfW * 1.10f) + Vector3.up * (_height * EmblemHeight), _halfW * 1.55f);
            _crystalGlow = MakeQuad("CrystalGlow", PillarGlowAssets.SoftMat, Vector3.up * (_height * 0.97f), 2.2f);
            _baseGlow = MakeQuad("BaseGlow", PillarGlowAssets.SoftMat, Vector3.up * 0.06f, 3.6f);
            _baseGlow.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            _shaftA = MakeQuad("LightShaftA", PillarGlowAssets.ShaftMat, Vector3.up * (_height + 3.5f), 1f);
            _shaftB = MakeQuad("LightShaftB", PillarGlowAssets.ShaftMat, Vector3.up * (_height + 3.5f), 1f);
            _shaftA.transform.localScale = new Vector3(0.9f, 8f, 1f);
            _shaftB.transform.localScale = new Vector3(0.9f, 8f, 1f);
            _shaftB.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);

            var pgo = new GameObject("PillarMotes");
            pgo.transform.SetParent(transform, false);
            pgo.transform.localPosition = Vector3.up * 0.2f;
            _motes = pgo.AddComponent<ParticleSystem>();
            _motes.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = _motes.main;
            main.playOnAwake = false; main.loop = true; main.duration = 2f; main.maxParticles = 48;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.6f, 2.8f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.6f, 1.6f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.14f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var sh = _motes.shape; sh.enabled = true; sh.shapeType = ParticleSystemShapeType.Circle; sh.radius = _halfW * 1.6f; sh.rotation = new Vector3(-90f, 0f, 0f);
            var noise = _motes.noise; noise.enabled = true; noise.strength = 0.35f; noise.frequency = 0.6f;
            var col = _motes.colorOverLifetime; col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var em = _motes.emission; em.rateOverTime = 0f;
            var pr = pgo.GetComponent<ParticleSystemRenderer>();
            pr.sharedMaterial = PillarGlowAssets.SoftMat;
            pr.shadowCastingMode = ShadowCastingMode.Off;
            pr.receiveShadows = false;

            // Névoa etérea leve envolvendo a pedra do pilar (reage suavemente ao estado rúnico!)
            _etherealMist = PlanetDiscover.Presentation.Vfx.EtherealAssetMistAuraController.Attach(
                gameObject,
                PlanetDiscover.Core.World.EtherealMistTheme.AncientPillar,
                scaleMultiplier: 0.92f,
                initialIntensity01: 0.35f);
        }

        private PlanetDiscover.Presentation.Vfx.EtherealAssetMistAuraController _etherealMist;

        private MeshRenderer MakeQuad(string n, Material m, Vector3 localPos, float size)
        {
            var go = new GameObject(n);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = Vector3.one * size;
            go.AddComponent<MeshFilter>().sharedMesh = PillarGlowAssets.UprightQuad;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            return r;
        }

        /// <summary>Muda o estado. <paramref name="animate"/>: varredura base→topo + feixe + som; senão aparece pronto (load do save).</summary>
        public void SetState(PillarGlowState state, int symbolIndex, bool animate)
        {
            bool changed = state != State || symbolIndex != SymbolIndex;
            State = state;
            SymbolIndex = symbolIndex;
            if (_emblem != null)
                _emblem.sharedMaterial = PillarGlowAssets.GlyphMat(symbolIndex >= 0 ? symbolIndex : 0);
            var em = _motes.emission;
            em.rateOverTime = state == PillarGlowState.Dormant ? 0f : (state == PillarGlowState.Solved ? 14f : 8f);
            if (state != PillarGlowState.Dormant && !_motes.isPlaying) _motes.Play(true);
            if (state == PillarGlowState.Dormant) _motes.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            if (_etherealMist != null)
            {
                switch (state)
                {
                    case PillarGlowState.Dormant:
                        _etherealMist.SetIntensity(0.32f);
                        break;
                    case PillarGlowState.Activated:
                        _etherealMist.SetDynamicTint(CyanWhite, Blue);
                        _etherealMist.SetIntensity(0.78f);
                        break;
                    case PillarGlowState.Wrong:
                        _etherealMist.SetDynamicTint(Red, new Color(0.75f, 0.52f, 0.85f));
                        _etherealMist.SetIntensity(0.85f);
                        break;
                    case PillarGlowState.Correct:
                        _etherealMist.SetDynamicTint(Green, CyanWhite);
                        _etherealMist.SetIntensity(0.88f);
                        break;
                    case PillarGlowState.Solved:
                        _etherealMist.SetDynamicTint(Purple, Blue);
                        _etherealMist.SetIntensity(1.00f);
                        break;
                }
            }
            if (animate && changed && state != PillarGlowState.Dormant)
            {
                _sweep = 0f;
                _shaft = 1f;
                _motes.Emit(state == PillarGlowState.Solved ? 30 : 18);
                Vector3 p = transform.position + Vector3.up * (_height * 0.6f);
                switch (state)
                {
                    case PillarGlowState.Activated: SfxLibrary.PlayAt("skills", "cast_light", p, 0.75f); break;
                    case PillarGlowState.Wrong: SfxLibrary.PlayAt("status", "doom_apply", p, 0.8f); break;
                    case PillarGlowState.Correct: SfxLibrary.PlayAt("ui", "quest_complete", p, 0.8f, 0f, 0.6f); break;
                    case PillarGlowState.Solved: SfxLibrary.PlayAt("skills", "area_cosmic", p, 0.8f); break;
                }
            }
            else if (!animate) { _sweep = 1f; _shaft = 0f; }
            Apply(0f);
        }

        private void Update() => Apply(Time.deltaTime);

        /// <summary>Capturas em batchmode (sem Update): avança o tempo manualmente.</summary>
        public void StepForCapture(float dt)
        {
            Apply(dt);
            if (_motes != null) _motes.Simulate(dt, true, false, false);
        }

        private Color StateColor(float t)
        {
            switch (State)
            {
                case PillarGlowState.Activated: return CyanWhite;
                case PillarGlowState.Wrong: return Red;
                case PillarGlowState.Correct: return Green;
                case PillarGlowState.Solved: return Color.Lerp(Purple, Blue, 0.5f + 0.5f * Mathf.Sin(t * 1.7f));
                default: return CyanWhite;
            }
        }

        private const float EmblemHeight = 0.46f;

        private void Apply(float dt)
        {
            if (_mpb == null) return;
            _time += dt;
            _sweep = Mathf.MoveTowards(_sweep, 1f, dt / SweepSeconds);
            _shaft = Mathf.MoveTowards(_shaft, 0f, dt / 1.1f);
            bool on = State != PillarGlowState.Dormant;
            float pulse = 0.85f + 0.15f * Mathf.Sin(_time * (State == PillarGlowState.Wrong ? 7f : 2.4f));
            float sweepEase = 1f - (1f - _sweep) * (1f - _sweep);
            Color c = StateColor(_time);
            Color alt = State == PillarGlowState.Solved ? Color.Lerp(Blue, Purple, 0.5f + 0.5f * Mathf.Sin(_time * 1.7f)) : c;
            float k = on ? 1f : 0f;

            // Emissão da própria pedra, em ordem base→topo: frisos/arestas → nicho do emblema → cristal
            if (_stoneMpb == null) _stoneMpb = new MaterialPropertyBlock();
            // emissão sobre material claro estoura para branco: usa o matiz saturado (o "branco" fica para o bloom do cristal)
            Color cs = Saturated(c), alts = Saturated(alt);
            float trimLit = Mathf.Clamp01(sweepEase / 0.45f);
            float recessLit = Mathf.Clamp01((sweepEase - 0.30f) / 0.35f);
            float climb01 = Mathf.SmoothStep(0f, 1f, _sweep); // frente sobe em ritmo constante (o cristal acende quando ela chega)
            float crystalLit = Mathf.Clamp01((climb01 - 0.75f) / 0.25f);
            for (int i = 0; i < _slots.Count; i++)
            {
                var sl = _slots[i];
                if (sl.R == null) continue;
                Color e;
                if (!on) e = sl.Orig;
                else switch (sl.Part)
                {
                    case StoneEmissionPart.Crystal: e = cs * ((0.9f + 2.6f * crystalLit) * pulse); break;
                    // com a subida (overlay) ligada, frisos/nicho no Lit ficam só num fundo baixo; quem acende é a frente que sobe
                    case StoneEmissionPart.Trim: e = ((i & 1) == 0 ? cs : alts) * ((_climb.Count > 0 ? 0.08f : 0.12f + 0.85f * trimLit) * pulse); break;
                    case StoneEmissionPart.Recess: e = cs * ((_climb.Count > 0 ? 0.06f : 0.10f + 0.9f * recessLit) * pulse); break;
                    default: e = c * (0.06f * trimLit); break; // corpo: só um véu da cor
                }
                sl.R.GetPropertyBlock(_stoneMpb, sl.Slot);
                _stoneMpb.SetColor(EmissionId, e);
                sl.R.SetPropertyBlock(_stoneMpb, sl.Slot);
            }
            // Subida: frisos (forte) e nicho (médio) acendem de baixo para cima com o anel de luz na frente
            GlowFrontY = ClimbFrontY(transform.position.y, _height, climb01);
            for (int i = 0; i < _climbRenderers.Count; i++) _climbRenderers[i].enabled = on;
            if (on)
            {
                for (int i = 0; i < _climb.Count; i++)
                {
                    var cl = _climb[i];
                    float inten;
                    Color col;
                    switch (cl.Part)
                    {
                        case StoneEmissionPart.Trim: inten = 1.05f * pulse; col = (cl.Slot & 1) == 0 ? cs : alts; break;
                        case StoneEmissionPart.Recess: inten = 0.75f * pulse; col = cs; break;
                        default: inten = 0f; col = Color.black; break;
                    }
                    cl.R.GetPropertyBlock(_stoneMpb, cl.Slot);
                    _stoneMpb.SetColor(GlowColorId, col);
                    _stoneMpb.SetFloat(GlowHeightId, GlowFrontY);
                    _stoneMpb.SetFloat(IntensityId, inten);
                    cl.R.SetPropertyBlock(_stoneMpb, cl.Slot);
                }
            }
            float emb = on ? Mathf.Clamp01((climb01 - 0.45f) / 0.15f) : 0.18f;
            SetColor(_emblem, (on ? c : CyanWhite * 0.25f) * (on ? 2.4f * pulse * emb + 0.1f : 1f));
            SetColor(_crystalGlow, c * (on ? (0.35f + 0.75f * crystalLit) * pulse : 0f)); // halo discreto: quem brilha é o cristal
            SetColor(_baseGlow, c * (on ? 0.55f * pulse * sweepEase : 0f));
            float sh = on ? _shaft * _shaft : 0f;
            _shaftA.enabled = _shaftB.enabled = sh > 0.01f;
            if (sh > 0.01f)
            {
                SetColor(_shaftA, c * (1.6f * sh));
                SetColor(_shaftB, alt * (1.6f * sh));
                float grow = Mathf.Lerp(3f, 8f, 1f - _shaft);
                _shaftA.transform.localScale = new Vector3(0.9f, grow, 1f);
                _shaftB.transform.localScale = new Vector3(0.9f, grow, 1f);
                _shaftA.transform.localPosition = _shaftB.transform.localPosition = Vector3.up * (_height + grow * 0.5f - 0.5f);
            }
            var mm = _motes.main;
            mm.startColor = new ParticleSystem.MinMaxGradient(c * 1.6f, alt * 1.6f);

            if (_light != null)
            {
                if (on)
                {
                    _light.color = Color.Lerp(_light.color, c, Mathf.Clamp01(dt * 6f + (dt == 0f ? 1f : 0f)));
                    _light.intensity = Mathf.Max(_lightOrigIntensity, 1.2f) * (1.25f + 0.25f * pulse) * (0.6f + 0.4f * sweepEase) + sh * 2f;
                }
                else { _light.color = _lightOrigColor; _light.intensity = _lightOrigIntensity; }
            }
            BillboardQuads();
        }

        private void BillboardQuads()
        {
            if (_cam == null) { var cm = Camera.main; if (cm != null) _cam = cm.transform; }
            if (_cam == null) return;
            Vector3 toCam = _cam.position - _crystalGlow.transform.position;
            if (toCam.sqrMagnitude > 1e-4f) _crystalGlow.transform.rotation = Quaternion.LookRotation(-toCam.normalized, Vector3.up);
            // emblema: fica colado na face, só gira em Y para a face escolhida
            _emblem.transform.rotation = Quaternion.LookRotation(-_faceDir, Vector3.up);
            Vector3 f = _cam.forward; f.y = 0f;
            if (f.sqrMagnitude > 1e-4f) _shaftA.transform.rotation = Quaternion.LookRotation(f.normalized, Vector3.up);
        }

        /// <summary>Capturas: usa esta câmera para o billboard.</summary>
        public void SetCameraForCapture(Camera cam) { _cam = cam != null ? cam.transform : null; }

        private void SetColor(Renderer r, Color c)
        {
            if (r == null) return;
            _mpb.Clear();
            var col = new Color(c.r, c.g, c.b, 1f);
            _mpb.SetColor(BaseColorId, col);
            r.SetPropertyBlock(_mpb);
        }

        private void OnDestroy()
        {
            for (int i = 0; i < _instancedMats.Count; i++) if (_instancedMats[i] != null) Destroy(_instancedMats[i]);
        }
    }

    /// <summary>Materiais/meshes do brilho dos pilares (procedurais, aditivos, shader do material-modelo).</summary>
    public static class PillarGlowAssets
    {
        private static Material _line, _soft, _shaft;
        private static readonly Material[] _glyph = new Material[4];
        private static Mesh _quad;
        private static Texture2D _shaftTex, _softTex, _lineTex;

        private static Material Add(Texture t)
        {
            var m = SkillWorldVfx.MaterialFor(t, additive: true);
            if (m != null && m.HasProperty("_Cull")) m.SetFloat("_Cull", 0f);
            return m;
        }

        public static Material LineMat => _line != null ? _line : (_line = Add(LineTex));
        public static Material SoftMat => _soft != null ? _soft : (_soft = Add(SoftTex));
        public static Material ShaftMat => _shaft != null ? _shaft : (_shaft = Add(ShaftTex));
        public static Material GlyphMat(int symbol)
        {
            symbol = Mathf.Clamp(symbol, 0, 3);
            if (_glyph[symbol] == null)
            {
                // Arte do Ajudante3 (*_glyph.png) é branca com o desenho só no alfa: aditivo "SrcAlpha, One"
                // (mesmo shader/variante; só muda o blend) para não virar um quadrado branco.
                var m = Add(PillarSymbolArt.Glyph((CavernPillarSymbol)symbol));
                if (m != null && m.HasProperty("_SrcBlend")) m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                _glyph[symbol] = m;
            }
            return _glyph[symbol];
        }

        private static Texture2D LineTex
        {
            get
            {
                if (_lineTex != null) return _lineTex;
                const int w = 8, h = 32;
                var px = new Color32[w * h];
                for (int y = 0; y < h; y++)
                {
                    float v = (y + 0.5f) / h * 2f - 1f;
                    float a = Mathf.Abs(v) < 0.25f ? 1f : Mathf.Exp(-v * v * 7f);
                    byte b = (byte)(a * 255f);
                    for (int x = 0; x < w; x++) px[y * w + x] = new Color32(b, b, b, b);
                }
                _lineTex = Tex("pd_pillar_line", w, h, px);
                return _lineTex;
            }
        }

        private static Texture2D SoftTex
        {
            get
            {
                if (_softTex != null) return _softTex;
                const int n = 64;
                var px = new Color32[n * n];
                for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float u = (x + 0.5f) / n * 2f - 1f, v = (y + 0.5f) / n * 2f - 1f;
                    float a = Mathf.Clamp01(1f - Mathf.Sqrt(u * u + v * v));
                    a = a * a * (0.6f + 0.4f * a);
                    byte b = (byte)(a * 255f);
                    px[y * n + x] = new Color32(b, b, b, b);
                }
                _softTex = Tex("pd_pillar_soft", n, n, px);
                return _softTex;
            }
        }

        private static Texture2D ShaftTex
        {
            get
            {
                if (_shaftTex != null) return _shaftTex;
                const int w = 32, h = 64;
                var px = new Color32[w * h];
                for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float u = (x + 0.5f) / w * 2f - 1f, v = (y + 0.5f) / h;
                    float a = Mathf.Exp(-u * u * 6f) * Mathf.Pow(1f - v, 1.4f) * Mathf.Clamp01(v * 8f);
                    byte b = (byte)(Mathf.Clamp01(a) * 255f);
                    px[y * w + x] = new Color32(b, b, b, b);
                }
                _shaftTex = Tex("pd_pillar_shaft", w, h, px);
                return _shaftTex;
            }
        }

        private static Texture2D Tex(string n, int w, int h, Color32[] px)
        {
            var t = new Texture2D(w, h, TextureFormat.RGBA32, true, false) { name = n, wrapMode = TextureWrapMode.Clamp };
            t.SetPixels32(px);
            t.Apply(true, true);
            return t;
        }

        /// <summary>Quad em pé (plano XY, centro na origem, lado 1).</summary>
        public static Mesh UprightQuad
        {
            get
            {
                if (_quad != null) return _quad;
                _quad = new Mesh { name = "pd_upright_quad" };
                _quad.vertices = new[] { new Vector3(-0.5f, -0.5f, 0), new Vector3(0.5f, -0.5f, 0), new Vector3(0.5f, 0.5f, 0), new Vector3(-0.5f, 0.5f, 0) };
                _quad.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };
                _quad.colors32 = new[] { new Color32(255, 255, 255, 255), new Color32(255, 255, 255, 255), new Color32(255, 255, 255, 255), new Color32(255, 255, 255, 255) };
                _quad.triangles = new[] { 0, 2, 1, 0, 3, 2 };
                _quad.RecalculateNormals();
                _quad.RecalculateBounds();
                return _quad;
            }
        }
    }
}
