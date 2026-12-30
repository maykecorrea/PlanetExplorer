using System.Collections.Generic;
using PlanetDiscover.Core.Combat;
using UnityEngine;
using UnityEngine.Rendering;

namespace PlanetDiscover.Presentation.Vfx
{
    /// <summary>
    /// VFX assinatura (t804u) de duas skills de buff do herói, com texturas geradas exclusivas em Resources/Textures/VFX/Skills/:
    ///  • COROA (sol_manto_solar): coroa de fogo viva presa ao osso da cabeça (8 pontas de chama + anel de chamas em flipbook,
    ///    halo de calor girando, brasas subindo, anel ardente no chão e luz pontual tremulando) pelos 10 s da aura.
    ///  • SOBRECARGA (suc_focus): raio épico cai do céu no herói (clarão, luz forte, marca queimada no chão, micro-shake só com
    ///    ScreenShake ligado) e depois o corpo fica envolto em arcos elétricos estalando (arcos + crackle flipbook + faíscas + luz azul).
    /// Um efeito por (herói, skill): recast renova a duração. Pool por tipo, partículas limitadas; encerra no fim, na morte e na troca de herói.
    /// </summary>
    public static class HeroSignatureSkillVfx
    {
        public const string CrownSkillId = ClonePathCatalog.SolMantoSolar;
        public const string OverchargeSkillId = "suc_focus";
        public const float CrownDurationSeconds = 10f;
        public const float OverchargeDurationSeconds = 8f;
        public const int MaxParticlesPerSystem = 140;
        public const int MaxPooledPerKind = 6;

        public const string CrownModelResourcePath = "Models/VFX/vfx_solar_fire_crown_3d";
        public const string TexRoot = "Textures/VFX/Skills/";
        public const string TexCrown3DArt = TexRoot + "vfx_coroa_fogo_3d_art";
        public const string TexCrownAlbedo = TexRoot + "vfx_solar_fire_crown_albedo";
        public const string TexCrownEmissive = TexRoot + "vfx_solar_fire_crown_emissive";
        public const string TexCrownFire = TexRoot + "vfx_coroa_fire_crown";
        public const string TexFlameFlipbook = TexRoot + "vfx_coroa_flame_flipbook";   // 4×3
        public const string TexEmbers = TexRoot + "vfx_coroa_embers";
        public const string TexHeatRing = TexRoot + "vfx_coroa_heat_ring";
        public const string TexBolt = TexRoot + "vfx_sobrecarga_bolt";
        public const string TexArcs = TexRoot + "vfx_sobrecarga_arcs";                  // 2×2
        public const string TexCrackle = TexRoot + "vfx_sobrecarga_crackle_flipbook";   // 4×4
        public const string TexImpactFlash = TexRoot + "vfx_sobrecarga_impact_flash";
        public const string TexScorch = TexRoot + "vfx_sobrecarga_scorch";

        public static readonly string[] CrownTexturePaths = { TexCrownFire, TexFlameFlipbook, TexEmbers, TexHeatRing };
        public static readonly string[] Crown3DTexturePaths = { TexCrown3DArt, TexCrownAlbedo, TexCrownEmissive };
        public static readonly string[] OverchargeTexturePaths = { TexBolt, TexArcs, TexCrackle, TexImpactFlash, TexScorch };

        public enum Kind { Crown = 0, Overcharge = 1 }

        private static readonly List<HeroSignatureSkillVfxRunner> Active = new List<HeroSignatureSkillVfxRunner>(6);
        private static readonly List<HeroSignatureSkillVfxRunner>[] Pool = { new List<HeroSignatureSkillVfxRunner>(6), new List<HeroSignatureSkillVfxRunner>(2) };
        private static readonly Dictionary<string, Material> MatCache = new Dictionary<string, Material>();
        private static Shader _particleShader;
        private static Mesh _quad, _quadBottom;
        private static Material _crownMetalMat, _crownFlameMat;

        public static int ActiveCount { get { Prune(); return Active.Count; } }

        public static bool Handles(string skillId) => TryGetKind(skillId, out _);

        public static bool TryGetKind(string skillId, out Kind kind)
        {
            kind = Kind.Crown;
            if (string.IsNullOrEmpty(skillId)) return false;
            if (string.Equals(skillId, CrownSkillId, System.StringComparison.OrdinalIgnoreCase)) { kind = Kind.Crown; return true; }
            if (string.Equals(skillId, OverchargeSkillId, System.StringComparison.OrdinalIgnoreCase)) { kind = Kind.Overcharge; return true; }
            return false;
        }

        public static float DurationFor(string skillId)
            => TryGetKind(skillId, out var k) ? (k == Kind.Crown ? CrownDurationSeconds : OverchargeDurationSeconds) : 0f;

        /// <summary>Toca (ou renova) o VFX assinatura no herói. Retorna o root ou null se a skill não tem VFX assinatura.</summary>
        public static GameObject TryPlay(string skillId, Transform caster)
            => TryPlayInternal(skillId, caster, subtlePartyCrown: false, delaySeconds: 0f);

        /// <summary>
        /// Toca a Coroa de Fogo 3D descendo e materializando sobre o conjurador e, em seguida,
        /// aplica uma coroa de fogo 3D sutil sobre a cabeça de TODOS os personagens ativos da party!
        /// </summary>
        public static GameObject TryPlayPartySolarCrown(Transform caster, params Transform[] partyMembers)
        {
            var mainGo = TryPlayInternal(CrownSkillId, caster, subtlePartyCrown: false, delaySeconds: 0f);
            if (!Application.isPlaying || partyMembers == null) return mainGo;
            float delay = 0.10f;
            for (int i = 0; i < partyMembers.Length; i++)
            {
                var ally = partyMembers[i];
                if (ally == null || ally == caster || !ally.gameObject.activeInHierarchy) continue;
                TryPlayInternal(CrownSkillId, ally, subtlePartyCrown: true, delaySeconds: delay);
                delay += 0.08f;
            }
            return mainGo;
        }

        private static GameObject TryPlayInternal(string skillId, Transform caster, bool subtlePartyCrown, float delaySeconds)
        {
            if (!Application.isPlaying || caster == null || !TryGetKind(skillId, out var kind)) return null;
            Prune();
            for (int i = 0; i < Active.Count; i++)
            {
                var a = Active[i];
                if (a.Caster == caster && a.EffectKind == kind && !a.IsFinishing)
                {
                    if (Time.unscaledTime - a.StartedAt > 0.2f) a.Refresh(DurationFor(skillId)); // mesmo frame (2 ganchos): ignora
                    return a.gameObject;
                }
            }
            HeroSignatureSkillVfxRunner r = null;
            var pool = Pool[(int)kind];
            while (pool.Count > 0 && r == null) { r = pool[pool.Count - 1]; pool.RemoveAt(pool.Count - 1); }
            if (r == null)
            {
                var go = new GameObject(kind == Kind.Crown ? "SignatureVfx_CoroaDeFogo" : "SignatureVfx_Sobrecarga");
                r = go.AddComponent<HeroSignatureSkillVfxRunner>();
                r.Build(kind);
            }
            Active.Add(r);
            r.Begin(caster, DurationFor(skillId), subtlePartyCrown, delaySeconds);
            return r.gameObject;
        }

        public static void StopOn(Transform caster)
        {
            Prune();
            for (int i = Active.Count - 1; i >= 0; i--)
                if (Active[i].Caster == caster) Active[i].Finish(false);
        }

        public static void StopAll(bool immediate = false)
        {
            Prune();
            for (int i = Active.Count - 1; i >= 0; i--) Active[i].Finish(immediate);
        }

        internal static void Release(HeroSignatureSkillVfxRunner r)
        {
            Active.Remove(r);
            if (r == null) return;
            var pool = Pool[(int)r.EffectKind];
            if (pool.Count < MaxPooledPerKind) { r.gameObject.SetActive(false); pool.Add(r); }
            else Object.Destroy(r.gameObject);
        }

        private static void Prune()
        {
            for (int i = Active.Count - 1; i >= 0; i--) if (Active[i] == null) Active.RemoveAt(i);
            for (int k = 0; k < Pool.Length; k++)
                for (int i = Pool[k].Count - 1; i >= 0; i--) if (Pool[k][i] == null) Pool[k].RemoveAt(i);
        }

        // ---------------------------------------------------------------- recursos compartilhados
        internal static Material CrownMeshMaterial(bool isFlameMesh)
        {
            ref Material slot = ref (isFlameMesh ? ref _crownFlameMat : ref _crownMetalMat);
            if (slot != null) return slot;
            var sh = Shader.Find("Universal Render Pipeline/Unlit")
                     ?? Shader.Find("Universal Render Pipeline/Lit")
                     ?? Shader.Find("Sprites/Default");
            var m = new Material(sh) { name = isFlameMesh ? "SigVfx_CrownFlameMat" : "SigVfx_CrownMetalMat", hideFlags = HideFlags.DontSave };
            var alb = Resources.Load<Texture2D>(TexCrownAlbedo);
            var emi = Resources.Load<Texture2D>(TexCrownEmissive);
            var tex = isFlameMesh ? (emi ?? alb) : (alb ?? emi);
            if (tex != null)
            {
                if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
                m.mainTexture = tex;
            }
            if (m.HasProperty("_Surface")) m.SetFloat("_Surface", 1f);
            if (m.HasProperty("_Blend")) m.SetFloat("_Blend", isFlameMesh ? 2f : 0f); // Flame = Additive soft, Metal = Alpha Blend
            if (m.HasProperty("_SrcBlend")) m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            if (m.HasProperty("_DstBlend")) m.SetFloat("_DstBlend", (float)(isFlameMesh ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
            if (m.HasProperty("_ZWrite")) m.SetFloat("_ZWrite", isFlameMesh ? 0f : 1f);
            if (m.HasProperty("_Cull")) m.SetFloat("_Cull", 0f);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", isFlameMesh ? new Color(1f, 0.72f, 0.25f, 0.85f) : new Color(1f, 0.86f, 0.48f, 1f));
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = isFlameMesh ? 3060 : 3020;
            slot = m;
            return slot;
        }

        internal static Material AdditiveMaterial(string texPath)
        {
            if (MatCache.TryGetValue(texPath, out var cached) && cached != null) return cached;
            if (_particleShader == null)
                _particleShader = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default");
            var tex = Resources.Load<Texture2D>(texPath) ?? AetherMagicArtEffect3DController.GetSoftGlowTexture();
            var m = new Material(_particleShader) { name = "SigVfx_" + tex.name, hideFlags = HideFlags.DontSave };
            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
            m.mainTexture = tex;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", Color.white);
            if (m.HasProperty("_Surface")) m.SetFloat("_Surface", 1f);
            if (m.HasProperty("_Blend")) m.SetFloat("_Blend", 2f); // Additive
            if (m.HasProperty("_SrcBlend")) m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            if (m.HasProperty("_DstBlend")) m.SetFloat("_DstBlend", (float)BlendMode.One);
            if (m.HasProperty("_ZWrite")) m.SetFloat("_ZWrite", 0f);
            if (m.HasProperty("_Cull")) m.SetFloat("_Cull", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = 3050;
            MatCache[texPath] = m;
            return m;
        }

        private static Mesh[] _flameFrameQuads;

        internal static Mesh Quad(bool bottomPivot)
        {
            ref Mesh slot = ref (bottomPivot ? ref _quadBottom : ref _quad);
            if (slot != null) return slot;
            float y0 = bottomPivot ? 0f : -0.5f, y1 = bottomPivot ? 1f : 0.5f;
            slot = new Mesh { name = bottomPivot ? "SigVfxQuadBottom" : "SigVfxQuad", hideFlags = HideFlags.DontSave };
            slot.vertices = new[] { new Vector3(-0.5f, y0, 0f), new Vector3(0.5f, y0, 0f), new Vector3(-0.5f, y1, 0f), new Vector3(0.5f, y1, 0f) };
            slot.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(1, 1) };
            slot.triangles = new[] { 0, 2, 1, 2, 3, 1 };
            slot.RecalculateBounds();
            return slot;
        }

        /// <summary>12 quads com pivô na base e UV pré-mapeado para cada quadro do flipbook 4×3 de chamas (100% compatível com URP/SRP Batcher/D3D11).</summary>
        public static Mesh[] FlameFrameQuads4x3()
        {
            if (_flameFrameQuads != null && _flameFrameQuads.Length == 12 && _flameFrameQuads[0] != null)
                return _flameFrameQuads;
            _flameFrameQuads = new Mesh[12];
            const int cols = 4, rows = 3;
            const float du = 1f / cols, dv = 1f / rows;
            for (int f = 0; f < 12; f++)
            {
                int col = f % cols;
                int row = (rows - 1) - (f / cols); // linha superior primeiro
                float u0 = col * du, u1 = u0 + du;
                float v0 = row * dv, v1 = v0 + dv;
                var m = new Mesh { name = "SigVfxFlameFrame_" + f, hideFlags = HideFlags.DontSave };
                m.vertices = new[] { new Vector3(-0.5f, 0f, 0f), new Vector3(0.5f, 0f, 0f), new Vector3(-0.5f, 1f, 0f), new Vector3(0.5f, 1f, 0f) };
                m.uv = new[] { new Vector2(u0, v0), new Vector2(u1, v0), new Vector2(u0, v1), new Vector2(u1, v1) };
                m.triangles = new[] { 0, 2, 1, 2, 3, 1 };
                m.RecalculateBounds();
                _flameFrameQuads[f] = m;
            }
            return _flameFrameQuads;
        }
    }

    /// <summary>Instância (poolada) de um VFX assinatura: segue o herói/cabeça, fases com tempo, luz tremulando, fade de saída.</summary>
    public sealed class HeroSignatureSkillVfxRunner : MonoBehaviour
    {
        public HeroSignatureSkillVfx.Kind EffectKind { get; private set; }
        public Transform Caster { get; private set; }
        public bool IsFinishing => _finishing;
        public float StartedAt { get; private set; }

        private Transform _head;
        private float _duration, _t, _finishT, _delaySeconds;
        private bool _finishing, _isSubtlePartyCrown, _crownLanded;
        private readonly List<ParticleSystem> _loops = new List<ParticleSystem>(6);
        private readonly List<ParticleSystem> _bursts = new List<ParticleSystem>(4);
        private Light _light;
        private Transform _followRoot, _groundRoot, _worldRoot;
        private MaterialPropertyBlock _mpb;
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");

        // Coroa de Fogo estilo Hellboy (anel oco de chamas vivas flutuando acima da cabeça de toda a party)
        private const int FlameTongueCount = 12;
        private Transform _crown3DRoot, _fireCrownBillboard, _halo, _groundRing;
        private MeshRenderer _fireCrownBillboardR, _haloR, _groundRingR;
        private MeshFilter[] _flameTongueFilters;
        private MeshRenderer[] _flameTongueRenderers;
        private Transform[] _flameTongueTransforms;
        private float[] _flameTongueBaseHeight;
        private float[] _flameTongueBaseWidth;
        private float[] _flameTonguePhase;
        private ParticleSystem _ringFlamesPs, _crownEmbersPs;
        // Sobrecarga
        private Transform _bolt, _boltB, _scorch;
        private MeshRenderer _boltR, _boltBR, _scorchR;
        private float _rezapTimer, _rezapAge = 1f;
        private float _lightBase;

        private const float FadeOutSeconds = 0.85f;
        private const float CrownIgniteSeconds = 0.36f;

        // ================================================================ BUILD
        public void Build(HeroSignatureSkillVfx.Kind kind)
        {
            EffectKind = kind;
            _mpb = new MaterialPropertyBlock();
            _followRoot = new GameObject("Follow").transform; _followRoot.SetParent(transform, false);
            _groundRoot = new GameObject("Ground").transform; _groundRoot.SetParent(transform, false);
            _worldRoot = new GameObject("World").transform; _worldRoot.SetParent(transform, false);
            var lgo = new GameObject("Light"); lgo.transform.SetParent(_followRoot, false);
            _light = lgo.AddComponent<Light>();
            _light.type = LightType.Point; _light.shadows = LightShadows.None;
            if (kind == HeroSignatureSkillVfx.Kind.Crown) BuildCrown(); else BuildOvercharge();
        }

        private void BuildCrown()
        {
            // Luz quente laranja-carmesim iluminando cabeça/ombros (estilo modo demônio do Hellboy)
            _light.color = new Color(1f, 0.44f, 0.08f); _light.range = 3.6f; _lightBase = 1.65f;
            _light.transform.localPosition = Vector3.up * 0.22f;

            _crown3DRoot = new GameObject("HellboyFireCrownRoot").transform;
            _crown3DRoot.SetParent(_followRoot, false);

            // 1) Anel 3D oco com 12 línguas de fogo animadas (flipbook 4×3) — silhueta demoníaca de coroa em 360°
            var frameQuads = HeroSignatureSkillVfx.FlameFrameQuads4x3();
            var flameMat = HeroSignatureSkillVfx.AdditiveMaterial(HeroSignatureSkillVfx.TexFlameFlipbook);
            _flameTongueFilters = new MeshFilter[FlameTongueCount];
            _flameTongueRenderers = new MeshRenderer[FlameTongueCount];
            _flameTongueTransforms = new Transform[FlameTongueCount];
            _flameTongueBaseHeight = new float[FlameTongueCount];
            _flameTongueBaseWidth = new float[FlameTongueCount];
            _flameTonguePhase = new float[FlameTongueCount];

            const float ringRadius = 0.26f;
            for (int i = 0; i < FlameTongueCount; i++)
            {
                float angleDeg = i * (360f / FlameTongueCount);
                float angleRad = angleDeg * Mathf.Deg2Rad;
                // Dois "chifres" laterais/frontais mais altos + pontas alternadas como a coroa de fogo do Hellboy
                bool isHornPeak = (i == 1 || i == 11);
                bool isMajorSpike = (i % 2 == 0);
                float h = isHornPeak ? 0.56f : (isMajorSpike ? 0.44f : 0.30f);
                float w = isHornPeak ? 0.28f : (isMajorSpike ? 0.23f : 0.19f);

                var go = new GameObject("CrownFlameTongue_" + i);
                go.transform.SetParent(_crown3DRoot, false);
                go.transform.localPosition = new Vector3(Mathf.Sin(angleRad) * ringRadius, -0.02f, Mathf.Cos(angleRad) * ringRadius);
                go.transform.localRotation = Quaternion.Euler(14f, angleDeg, 0f); // levemente aberta para fora
                go.transform.localScale = new Vector3(w, h, 1f);

                var mf = go.AddComponent<MeshFilter>();
                mf.sharedMesh = frameQuads[i % frameQuads.Length];
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = flameMat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;

                _flameTongueTransforms[i] = go.transform;
                _flameTongueFilters[i] = mf;
                _flameTongueRenderers[i] = mr;
                _flameTongueBaseHeight[i] = h;
                _flameTongueBaseWidth[i] = w;
                _flameTonguePhase[i] = i * 1.13f;
            }

            // 2) Billboard circular da coroa de fogo (vfx_coroa_fire_crown.png) para leitura nítida da câmera isométrica
            _fireCrownBillboard = MakeQuad("FireCrownHaloBillboard", _crown3DRoot, HeroSignatureSkillVfx.TexCrownFire, false, out _fireCrownBillboardR);
            _fireCrownBillboard.localPosition = Vector3.up * 0.17f;
            _fireCrownBillboard.localScale = new Vector3(0.86f, 0.72f, 1f);

            // 3) Aro horizontal incandescente na base da coroa (garante o formato de anel oco visto de cima)
            _halo = MakeQuad("MoltenBaseRing", _crown3DRoot, HeroSignatureSkillVfx.TexHeatRing, false, out _haloR);
            _halo.localRotation = Quaternion.Euler(90f, 0f, 0f);
            _halo.localScale = Vector3.one * 0.64f;
            _halo.localPosition = Vector3.up * 0.01f;

            // 4) Chamas orgânicas lambendo o topo do anel (ParticleSystem flipbook 4×3 em círculo)
            _ringFlamesPs = MakePs("CrownRingFlames", _crown3DRoot, HeroSignatureSkillVfx.TexFlameFlipbook, 4, 3, 44, true);
            {
                var m = _ringFlamesPs.main;
                m.startLifetime = new ParticleSystem.MinMaxCurve(0.28f, 0.52f);
                m.startSpeed = new ParticleSystem.MinMaxCurve(0.22f, 0.50f);
                m.startSize = new ParticleSystem.MinMaxCurve(0.16f, 0.28f);
                m.simulationSpace = ParticleSystemSimulationSpace.Local;
                m.gravityModifier = -0.35f;
                var e = _ringFlamesPs.emission; e.rateOverTime = 26f;
                var s = _ringFlamesPs.shape; s.shapeType = ParticleSystemShapeType.Circle; s.radius = 0.25f; s.rotation = new Vector3(-90f, 0f, 0f);
                var sz = _ringFlamesPs.sizeOverLifetime; sz.enabled = true;
                sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.85f, 1f, 0.20f));
                FireColorOverLife(_ringFlamesPs);
            }

            // 5) Brasas subindo em espiral a partir da coroa (sem poluir o rosto)
            _crownEmbersPs = MakePs("CrownEmbers", _crown3DRoot, HeroSignatureSkillVfx.TexEmbers, 1, 1, 38, true);
            {
                var m = _crownEmbersPs.main;
                m.startLifetime = new ParticleSystem.MinMaxCurve(0.60f, 1.15f);
                m.startSpeed = new ParticleSystem.MinMaxCurve(0.20f, 0.52f);
                m.startSize = new ParticleSystem.MinMaxCurve(0.055f, 0.125f);
                m.simulationSpace = ParticleSystemSimulationSpace.World;
                m.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                m.gravityModifier = -0.22f;
                var e = _crownEmbersPs.emission; e.rateOverTime = 22f;
                var s = _crownEmbersPs.shape; s.shapeType = ParticleSystemShapeType.Circle; s.radius = 0.28f; s.rotation = new Vector3(-90f, 0f, 0f);
                var n = _crownEmbersPs.noise; n.enabled = true; n.strength = 0.28f; n.frequency = 1.15f; n.quality = ParticleSystemNoiseQuality.Low;
                var rot = _crownEmbersPs.rotationOverLifetime; rot.enabled = true; rot.z = new ParticleSystem.MinMaxCurve(-1.4f, 1.4f);
                FireColorOverLife(_crownEmbersPs);
            }

            // 6) Anel quente no chão no instante da ignição (apenas no conjurador)
            _groundRing = MakeQuad("BurningGroundRing", _groundRoot, HeroSignatureSkillVfx.TexHeatRing, false, out _groundRingR);
            _groundRing.localRotation = Quaternion.Euler(90f, 0f, 0f); _groundRing.localScale = Vector3.one * 2.5f; _groundRing.localPosition = Vector3.up * 0.04f;
        }

        private void BuildOvercharge()
        {
            _light.color = new Color(0.55f, 0.78f, 1f); _light.range = 3.8f; _lightBase = 2.0f;
            _light.transform.localPosition = Vector3.up * 1.05f;

            // Raio do céu (2 quads com pivô na base, giram para a câmera em Y)
            _bolt = MakeQuad("SkyBolt", _worldRoot, HeroSignatureSkillVfx.TexBolt, true, out _boltR);
            _bolt.localScale = new Vector3(2.6f, 16f, 1f);
            _boltB = MakeQuad("SkyBoltFork", _worldRoot, HeroSignatureSkillVfx.TexBolt, true, out _boltBR);
            _boltB.localScale = new Vector3(-1.7f, 14f, 1f);
            // Marca queimada no chão (fica no lugar do impacto)
            _scorch = MakeQuad("Scorch", _worldRoot, HeroSignatureSkillVfx.TexScorch, false, out _scorchR);
            _scorch.localRotation = Quaternion.Euler(90f, 0f, 0f); _scorch.localScale = Vector3.one * 3.4f;

            var flash = MakePs("ImpactFlash", _worldRoot, HeroSignatureSkillVfx.TexImpactFlash, 1, 1, 3, false);
            {
                var m = flash.main; m.startLifetime = 0.32f; m.startSpeed = 0f; m.startSize = new ParticleSystem.MinMaxCurve(4.2f, 5.0f); m.loop = false;
                m.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                var e = flash.emission; e.rateOverTime = 0f; e.SetBursts(new[] { new ParticleSystem.Burst(0f, 1), new ParticleSystem.Burst(0.09f, 1) });
                var sz = flash.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0, 0.5f, 1, 1.2f));
                var col = flash.colorOverLifetime; col.enabled = true; col.color = Fade(Color.white, 0.02f, 0.2f);
                _bursts.Add(flash); _loops.Remove(flash);
            }
            var shards = MakePs("ImpactCrackle", _worldRoot, HeroSignatureSkillVfx.TexCrackle, 4, 4, 16, false);
            {
                var m = shards.main; m.startLifetime = new ParticleSystem.MinMaxCurve(0.25f, 0.45f); m.startSpeed = new ParticleSystem.MinMaxCurve(1.5f, 4.5f);
                m.startSize = new ParticleSystem.MinMaxCurve(0.6f, 1.2f); m.loop = false; m.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                var e = shards.emission; e.rateOverTime = 0f; e.SetBursts(new[] { new ParticleSystem.Burst(0.02f, 12) });
                var s = shards.shape; s.shapeType = ParticleSystemShapeType.Hemisphere; s.radius = 0.4f; s.rotation = new Vector3(-90f, 0f, 0f);
                ElectricColorOverLife(shards);
                _bursts.Add(shards); _loops.Remove(shards);
            }
            // Arcos elétricos envolvendo o corpo (loop pela duração do buff)
            var arcs = MakePs("BodyArcs", _followRoot, HeroSignatureSkillVfx.TexArcs, 2, 2, 28, true);
            {
                var m = arcs.main; m.startLifetime = new ParticleSystem.MinMaxCurve(0.07f, 0.16f); m.startSpeed = 0f;
                m.startSize = new ParticleSystem.MinMaxCurve(0.55f, 1.05f); m.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                m.simulationSpace = ParticleSystemSimulationSpace.Local;
                var e = arcs.emission; e.rateOverTime = 62f;
                var s = arcs.shape; s.shapeType = ParticleSystemShapeType.Sphere; s.radius = 0.5f; s.radiusThickness = 0.35f; s.scale = new Vector3(0.75f, 1.9f, 0.75f);
                s.position = Vector3.up * 1.0f;
                var tsa = arcs.textureSheetAnimation; tsa.frameOverTime = new ParticleSystem.MinMaxCurve(0f); tsa.startFrame = new ParticleSystem.MinMaxCurve(0f, 3.99f);
                ElectricColorOverLife(arcs);
            }
            var crackle = MakePs("BodyCrackle", _followRoot, HeroSignatureSkillVfx.TexCrackle, 4, 4, 20, true);
            {
                var m = crackle.main; m.startLifetime = new ParticleSystem.MinMaxCurve(0.18f, 0.3f); m.startSpeed = 0f;
                m.startSize = new ParticleSystem.MinMaxCurve(0.35f, 0.62f); m.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                m.simulationSpace = ParticleSystemSimulationSpace.Local;
                var e = crackle.emission; e.rateOverTime = 26f;
                var s = crackle.shape; s.shapeType = ParticleSystemShapeType.Sphere; s.radius = 0.55f; s.scale = new Vector3(0.8f, 1.9f, 0.8f); s.position = Vector3.up * 1.0f;
                ElectricColorOverLife(crackle);
            }
            var sparks = MakePs("BodySparks", _followRoot, null, 1, 1, 40, true);
            {
                var m = sparks.main; m.startLifetime = new ParticleSystem.MinMaxCurve(0.25f, 0.55f); m.startSpeed = new ParticleSystem.MinMaxCurve(0.8f, 2.4f);
                m.startSize = new ParticleSystem.MinMaxCurve(0.04f, 0.09f); m.gravityModifier = 0.9f; m.simulationSpace = ParticleSystemSimulationSpace.World;
                m.startColor = new ParticleSystem.MinMaxGradient(new Color(0.85f, 0.95f, 1f), new Color(0.45f, 0.75f, 1f));
                var e = sparks.emission; e.rateOverTime = 24f;
                var s = sparks.shape; s.shapeType = ParticleSystemShapeType.Sphere; s.radius = 0.45f; s.scale = new Vector3(0.8f, 1.8f, 0.8f); s.position = Vector3.up * 1.0f;
                var r = sparks.GetComponent<ParticleSystemRenderer>(); r.renderMode = ParticleSystemRenderMode.Stretch; r.velocityScale = 0.06f; r.lengthScale = 1.2f;
            }
        }

        // ================================================================ LIFECYCLE
        public void Begin(Transform caster, float duration, bool subtlePartyCrown = false, float delaySeconds = 0f)
        {
            Caster = caster;
            _head = ResolveHead(caster);
            _duration = Mathf.Max(0.5f, duration);
            _t = 0f; _finishT = 0f; _finishing = false; _rezapTimer = 2.1f; _rezapAge = 1f;
            _isSubtlePartyCrown = subtlePartyCrown;
            _delaySeconds = Mathf.Max(0f, delaySeconds);
            _crownLanded = false;
            StartedAt = Time.unscaledTime;
            gameObject.SetActive(true);
            transform.position = Vector3.zero; transform.rotation = Quaternion.identity;
            SnapToCaster(true);
            _worldRoot.position = caster.position; _worldRoot.rotation = Quaternion.identity;

            if (EffectKind == HeroSignatureSkillVfx.Kind.Crown)
            {
                if (_crownEmbersPs != null)
                {
                    var em = _crownEmbersPs.emission;
                    em.rateOverTime = _isSubtlePartyCrown ? 18f : 22f;
                    var main = _crownEmbersPs.main;
                    main.startSize = _isSubtlePartyCrown
                        ? new ParticleSystem.MinMaxCurve(0.05f, 0.11f)
                        : new ParticleSystem.MinMaxCurve(0.055f, 0.125f);
                }
                if (_ringFlamesPs != null)
                {
                    var em = _ringFlamesPs.emission;
                    em.rateOverTime = _isSubtlePartyCrown ? 22f : 26f;
                }
                if (_groundRing != null)
                    _groundRing.gameObject.SetActive(!_isSubtlePartyCrown);
                if (_crown3DRoot != null)
                    _crown3DRoot.gameObject.SetActive(_delaySeconds <= 0.001f);
            }

            bool startParticlesNow = _delaySeconds <= 0.001f || EffectKind != HeroSignatureSkillVfx.Kind.Crown;
            for (int i = 0; i < _loops.Count; i++)
            {
                _loops[i].Clear(true);
                if (startParticlesNow) _loops[i].Play(true);
            }
            for (int i = 0; i < _bursts.Count; i++)
            {
                _bursts[i].Clear(true);
                if (startParticlesNow) _bursts[i].Play(true);
            }
            if (EffectKind == HeroSignatureSkillVfx.Kind.Overcharge)
            {
                if (VfxGroundAlign.TrySampleGround(caster.position + Vector3.up * 0.5f, out Vector3 groundPt, out Vector3 groundNormal, caster))
                {
                    _scorch.position = groundPt + groundNormal * 0.03f;
                    _scorch.rotation = Quaternion.FromToRotation(Vector3.up, groundNormal) * Quaternion.Euler(90f, Random.Range(0f, 360f), 0f);
                }
                else
                {
                    _scorch.position = caster.position + Vector3.up * 0.03f;
                    _scorch.rotation = Quaternion.Euler(90f, Random.Range(0f, 360f), 0f);
                }
                if (GameSettingsManager.ScreenShakeEnabled)
                {
                    HD2DCameraRig.TriggerGlobalMicroShake(0.34f, 0.24f);
                    CombatCameraFeel.TriggerFovPunch(-1.6f, 0.22f);
                }
            }
            Tick(0f);
        }

        public void Refresh(float duration)
        {
            _duration = Mathf.Max(_t + 0.5f, _t + duration);
            if (EffectKind == HeroSignatureSkillVfx.Kind.Crown)
            {
                for (int i = 0; i < _bursts.Count; i++) { _bursts[i].Clear(true); _bursts[i].Play(true); }
            }
        }

        public void Finish(bool immediate)
        {
            if (immediate) { HeroSignatureSkillVfx.Release(this); return; }
            if (_finishing) return;
            _finishing = true; _finishT = 0f;
            for (int i = 0; i < _loops.Count; i++) _loops[i].Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }

        private void LateUpdate() => Tick(Time.deltaTime);

        private void Tick(float dt)
        {
            if (Caster == null || !Caster.gameObject.activeInHierarchy) { if (!_finishing) Finish(false); }
            SnapToCaster(false);

            if (!_finishing && _delaySeconds > 0f && EffectKind == HeroSignatureSkillVfx.Kind.Crown)
            {
                _delaySeconds -= dt;
                if (_light != null) _light.intensity = 0f;
                if (_crown3DRoot != null && _crown3DRoot.gameObject.activeSelf)
                    _crown3DRoot.gameObject.SetActive(false);
                if (_delaySeconds > 0f) return;

                if (_crown3DRoot != null) _crown3DRoot.gameObject.SetActive(true);
                for (int i = 0; i < _loops.Count; i++) { _loops[i].Clear(true); _loops[i].Play(true); }
                for (int i = 0; i < _bursts.Count; i++) { _bursts[i].Clear(true); _bursts[i].Play(true); }
            }

            _t += dt;
            if (!_finishing && _t >= _duration) Finish(false);
            if (_finishing)
            {
                _finishT += dt;
                if (_finishT >= FadeOutSeconds) { HeroSignatureSkillVfx.Release(this); return; }
            }
            float fade = _finishing ? 1f - Mathf.Clamp01(_finishT / FadeOutSeconds) : 1f;
            if (EffectKind == HeroSignatureSkillVfx.Kind.Crown) TickCrown(fade); else TickOvercharge(dt, fade);
        }

        private void SnapToCaster(bool hard)
        {
            if (Caster == null) return;
            // Flutua claramente acima do topo da cabeça/cabelo (estilo coroa de fogo do Hellboy)
            Vector3 headPos = _head != null ? _head.position + Vector3.up * 0.28f : Caster.position + Vector3.up * 2.04f;
            if (EffectKind == HeroSignatureSkillVfx.Kind.Crown)
            {
                _followRoot.position = headPos;
                _followRoot.rotation = Quaternion.Euler(0f, Caster.eulerAngles.y, 0f);
            }
            else
            {
                _followRoot.position = Caster.position;
                _followRoot.rotation = Quaternion.Euler(0f, Caster.eulerAngles.y, 0f);
            }
            _groundRoot.position = Caster.position;
        }

        private void TickCrown(float fade)
        {
            float flick = Mathf.PerlinNoise(_t * 10.5f, 0.37f);
            float igniteU = Mathf.Clamp01(_t / CrownIgniteSeconds);
            float igniteEase = 1f - (1f - igniteU) * (1f - igniteU) * (1f - igniteU);
            if (igniteU >= 0.999f && !_crownLanded)
                _crownLanded = true;

            float memberScale = _isSubtlePartyCrown ? 0.94f : 1.00f;
            float hoverBob = Mathf.Sin(_t * 3.1f + (_isSubtlePartyCrown ? 1.2f : 0f)) * 0.022f;
            float popScale = memberScale * Mathf.Lerp(0.42f, 1.0f, igniteEase) * (1f + Mathf.Sin(_t * 6.0f) * 0.025f);
            float matAlpha = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(igniteU / 0.65f)) * fade;

            if (_crown3DRoot != null)
            {
                _crown3DRoot.localPosition = Vector3.up * (Mathf.Lerp(-0.08f, 0.03f, igniteEase) + hoverBob);
                _crown3DRoot.localRotation = Quaternion.Euler(0f, _t * 34f, 0f);
                _crown3DRoot.localScale = Vector3.one * popScale;
            }

            // 1) Atualiza os 12 quadros flipbook 4×3 e a respiração das chamas demoníacas ao redor do anel
            if (_flameTongueFilters != null && _flameTongueRenderers != null && _flameTongueTransforms != null)
            {
                var frameQuads = HeroSignatureSkillVfx.FlameFrameQuads4x3();
                for (int i = 0; i < _flameTongueFilters.Length; i++)
                {
                    var mf = _flameTongueFilters[i];
                    var mr = _flameTongueRenderers[i];
                    var tr = _flameTongueTransforms[i];
                    if (mf == null || mr == null || tr == null) continue;

                    float phase = _flameTonguePhase[i];
                    int frame = ((int)(_t * 16f + phase * 3.2f)) % 12;
                    if (frame < 0) frame += 12;
                    if (mf.sharedMesh != frameQuads[frame]) mf.sharedMesh = frameQuads[frame];

                    float tongueFlick = 0.86f + 0.28f * Mathf.Sin(_t * 13.5f + phase) + 0.14f * (flick - 0.5f);
                    tr.localScale = new Vector3(_flameTongueBaseWidth[i] * (0.94f + flick * 0.10f), _flameTongueBaseHeight[i] * tongueFlick, 1f);

                    bool isHorn = (i == 1 || i == 11);
                    Color fireCol = isHorn
                        ? new Color(1.00f, 0.42f + flick * 0.14f, 0.06f, (0.92f + flick * 0.08f) * matAlpha)
                        : new Color(1.00f, 0.56f + flick * 0.16f, 0.12f, (0.80f + flick * 0.15f) * matAlpha);
                    SetTint(mr, fireCol);
                }
            }

            // 2) Billboard da coroa de fogo jagged (sempre visível na perspectiva isométrica / 3ª pessoa)
            if (_fireCrownBillboard != null)
            {
                var cam = Camera.main;
                if (cam != null)
                {
                    Vector3 toCam = cam.transform.position - _fireCrownBillboard.position;
                    Vector3 flat = new Vector3(toCam.x, 0f, toCam.z);
                    if (flat.sqrMagnitude > 0.001f)
                    {
                        float yaw = Mathf.Atan2(-flat.x, -flat.z) * Mathf.Rad2Deg;
                        float pitch = Mathf.Atan2(toCam.y, flat.magnitude) * Mathf.Rad2Deg;
                        _fireCrownBillboard.rotation = Quaternion.Euler(Mathf.Clamp(pitch * 0.28f, -18f, 22f), yaw, Mathf.Sin(_t * 4.5f) * 2.5f);
                    }
                }
                float bScale = 1f + Mathf.Sin(_t * 7.2f) * 0.045f + (flick - 0.5f) * 0.05f;
                _fireCrownBillboard.localScale = new Vector3(0.88f * bScale, 0.76f * bScale, 1f);
                SetTint(_fireCrownBillboardR, new Color(1.00f, 0.54f + flick * 0.14f, 0.10f, (0.76f + flick * 0.16f) * matAlpha));
            }

            // 3) Aro horizontal incandescente na base da coroa
            if (_halo != null)
            {
                _halo.localRotation = Quaternion.Euler(90f, _t * 95f, 0f);
                _halo.localScale = Vector3.one * (0.64f * (1f + Mathf.Sin(_t * 5.8f) * 0.05f));
                SetTint(_haloR, new Color(1.00f, 0.44f + flick * 0.14f, 0.08f, (0.76f + flick * 0.16f) * matAlpha));
            }

            // 4) Anel quente no chão no instante da ignição (apenas no conjurador)
            if (_groundRing != null && !_isSubtlePartyCrown)
            {
                float ringU = Mathf.Clamp01(_t / 0.55f);
                float ringEase = 1f - (1f - ringU) * (1f - ringU);
                _groundRing.localRotation = Quaternion.Euler(90f, -_t * 28f, 0f);
                _groundRing.localScale = Vector3.one * Mathf.Lerp(0.75f, 2.50f, ringEase);
                float ringFadeAfter = 1f - Mathf.Clamp01((_t - 1.4f) / 2.2f);
                float ringA = (0.34f + Mathf.Sin(_t * 3.8f) * 0.05f) * ringEase * Mathf.Max(0.24f, ringFadeAfter) * fade;
                SetTint(_groundRingR, new Color(1.00f, 0.42f, 0.10f, ringA));
            }
            else if (_groundRing != null && _groundRing.gameObject.activeSelf)
            {
                _groundRing.gameObject.SetActive(false);
            }

            // 5) Luz pontual laranja-fogo sobre cada membro do grupo
            if (_light != null)
            {
                _light.range = _isSubtlePartyCrown ? 3.0f : 3.6f;
                _light.transform.localPosition = Vector3.up * 0.22f;
                float igniteBoost = Mathf.Lerp(1.35f, 1.0f, igniteEase);
                float baseI = _isSubtlePartyCrown ? 1.25f : 1.65f;
                _light.intensity = (baseI + flick * 0.42f) * igniteBoost * matAlpha;
            }
        }

        private void TickOvercharge(float dt, float fade)
        {
            // Raio principal: telegrafa fino, explode em 0,06 s, pisca 3× e some aos 0,5 s
            float boltA = 0f;
            if (_t < 0.06f) boltA = _t / 0.06f * 0.35f;
            else if (_t < 0.5f) boltA = (0.55f + 0.45f * Mathf.Abs(Mathf.Sin(_t * 47f))) * (1f - Mathf.Clamp01((_t - 0.3f) / 0.2f));
            // Re-zap: mini raio do céu a cada ~2 s enquanto o buff dura (0,14 s de vida)
            float rz = 0f;
            if (!_finishing && _t > 0.6f)
            {
                _rezapTimer -= dt;
                _rezapAge += dt;
                if (_rezapTimer <= 0f) { _rezapTimer = Random.Range(1.7f, 2.6f); _rezapAge = 0f; }
                if (_rezapAge < 0.14f && _t > 2.0f) rz = 0.55f * (1f - _rezapAge / 0.14f);
            }
            float a = Mathf.Max(boltA, rz);
            bool on = a > 0.01f;
            _bolt.gameObject.SetActive(on); _boltB.gameObject.SetActive(on && _t < 0.5f);
            if (on)
            {
                var cam = Camera.main;
                Vector3 basePos = _t < 0.5f ? _worldRoot.position : _followRoot.position;
                _bolt.position = basePos; _boltB.position = basePos + Vector3.right * 0.25f;
                if (cam != null)
                {
                    Vector3 d = cam.transform.position - basePos; d.y = 0f;
                    if (d.sqrMagnitude > 0.001f) { var q = Quaternion.LookRotation(-d.normalized, Vector3.up); _bolt.rotation = q; _boltB.rotation = q * Quaternion.Euler(0f, 18f, 0f); }
                }
                float w = _t < 0.5f ? 1f : 0.55f;
                _bolt.localScale = new Vector3((Mathf.Sin(_t * 31f) > 0f ? 2.6f : -2.6f) * w, 16f, 1f);
                SetTint(_boltR, new Color(0.85f, 0.92f, 1f, a));
                SetTint(_boltBR, new Color(0.7f, 0.8f, 1f, a * 0.65f));
            }
            // Scorch: aparece no impacto e some em ~4 s
            float sc = _t < 0.08f ? 0f : Mathf.Clamp01(1f - (_t - 0.6f) / 3.6f);
            SetTint(_scorchR, new Color(1f, 0.85f, 0.8f, sc * 0.9f));
            _scorch.gameObject.SetActive(sc > 0.01f);
            // Luz: clarão forte no impacto, depois tremulação azul do buff
            float strike = _t < 0.5f ? Mathf.Clamp01(1f - _t / 0.5f) : 0f;
            float crackle = _lightBase * (0.55f + Random.value * 0.9f);
            _light.range = Mathf.Lerp(3.8f, 10f, strike);
            _light.intensity = (Mathf.Max(strike * 9f, crackle) + rz * 6f) * fade;
        }

        // ================================================================ HELPERS
        private static Transform ResolveHead(Transform caster)
        {
            if (caster == null) return null;
            var anim = caster.GetComponentInChildren<Animator>();
            if (anim != null && anim.isHuman)
            {
                var h = anim.GetBoneTransform(HumanBodyBones.Head);
                if (h != null) return h;
            }
            return null;
        }

        private ParticleSystem MakePs(string name, Transform parent, string tex, int tilesX, int tilesY, int maxParticles, bool loop)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var m = ps.main;
            m.playOnAwake = false; m.loop = loop; m.duration = 1f;
            m.maxParticles = Mathf.Min(maxParticles, HeroSignatureSkillVfx.MaxParticlesPerSystem);
            m.scalingMode = ParticleSystemScalingMode.Hierarchy;
            if (tilesX * tilesY > 1)
            {
                var tsa = ps.textureSheetAnimation; tsa.enabled = true;
                tsa.mode = ParticleSystemAnimationMode.Grid; tsa.numTilesX = tilesX; tsa.numTilesY = tilesY;
                tsa.animation = ParticleSystemAnimationType.WholeSheet;
                tsa.frameOverTime = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, 0, 1, 1));
                tsa.startFrame = new ParticleSystem.MinMaxCurve(0f, tilesX * tilesY - 1f);
                tsa.cycleCount = 1;
            }
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = tex != null ? HeroSignatureSkillVfx.AdditiveMaterial(tex) : HeroSignatureSkillVfx.AdditiveMaterial("__softglow__");
            r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
            r.sortingFudge = -2f;
            _loops.Add(ps);
            return ps;
        }

        private Transform MakeQuad(string name, Transform parent, string tex, bool bottomPivot, out MeshRenderer mr)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = HeroSignatureSkillVfx.Quad(bottomPivot);
            mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = HeroSignatureSkillVfx.AdditiveMaterial(tex);
            mr.shadowCastingMode = ShadowCastingMode.Off; mr.receiveShadows = false;
            return go.transform;
        }

        private void SetTint(Renderer r, Color c)
        {
            if (r == null) return;
            r.GetPropertyBlock(_mpb);
            _mpb.SetColor(BaseColorId, c); _mpb.SetColor(ColorId, c);
            r.SetPropertyBlock(_mpb);
        }

        private static ParticleSystem.MinMaxGradient Fade(Color c, float inT, float holdT)
        {
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(c, 0f), new GradientColorKey(c, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, inT), new GradientAlphaKey(1f, holdT), new GradientAlphaKey(0f, 1f) });
            return new ParticleSystem.MinMaxGradient(g);
        }

        private static void FireColorOverLife(ParticleSystem ps)
        {
            var col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(new Color(1f, 0.96f, 0.82f), 0f), new GradientColorKey(new Color(1f, 0.62f, 0.18f), 0.45f), new GradientColorKey(new Color(0.85f, 0.18f, 0.05f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.12f), new GradientAlphaKey(0.85f, 0.6f), new GradientAlphaKey(0f, 1f) });
            col.color = new ParticleSystem.MinMaxGradient(g);
        }

        private static void ElectricColorOverLife(ParticleSystem ps)
        {
            var col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.55f, 0.8f, 1f), 0.5f), new GradientColorKey(new Color(0.55f, 0.4f, 1f), 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.9f, 0.5f), new GradientAlphaKey(0f, 1f) });
            col.color = new ParticleSystem.MinMaxGradient(g);
        }
    }
}
