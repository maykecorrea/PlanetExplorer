using System.Collections.Generic;
using PlanetDiscover.Core.VaelMora;
using UnityEngine;

namespace PlanetDiscover.Presentation.VaelMora
{
    /// <summary>Dados de um modelo real dos Guardiões (FBX do Mayke decimado em LOD0/1/2, rig Legacy por script, clipes por skill).</summary>
    public sealed class VaelMoraBossModelSpec
    {
        public readonly string Id;
        /// <summary>Altura do FBX em repouso (m, pés em y=0, frente +Z).</summary>
        public readonly float FbxHeight;
        /// <summary>Altura de design no mundo (m).</summary>
        public readonly float DesignHeight;
        public readonly string[] Clips;
        public readonly Color Emission;
        public readonly bool BlendShapes;
        public readonly int[] TriBudget;
        public VaelMoraBossModelSpec(string id, float fbxHeight, float designHeight, Color emission, int[] triBudget, bool blendShapes, params string[] clips)
        { Id = id; FbxHeight = fbxHeight; DesignHeight = designHeight; Emission = emission; TriBudget = triBudget; BlendShapes = blendShapes; Clips = clips; }
        public string ModelPath => VaelMoraBossModels.ModelFolder + Id;
        public float Scale => DesignHeight / FbxHeight;
    }

    /// <summary>Catálogo dos modelos + mapa skill→clipe de cada Guardião (Árvore, Serpente, Glob) e dos soldados da clareira.</summary>
    public static partial class VaelMoraBossModels
    {
        public const string ModelFolder = "Models/VaelMora/Bosses/";
        public const string TextureFolder = "Textures/VaelMora/Bosses/";
        public const string Idle = "Idle", Hit = "Hit", Death = "Death", CoreOpen = "CerneAberto";
        static readonly int[] BossTris = { 60000, 24000, 8000 }, SoldierTris = { 25000, 10000, 4000 };

        /// <summary>Árvore Ancestral (monstro33d, casa com Video_Tree_Intro): 28 m, enraizada (pés/raízes fixos), cajado-coluna na mão direita.</summary>
        public static readonly VaelMoraBossModelSpec Tree = new VaelMoraBossModelSpec("boss_arvore_ancestral", 28f, 28f, new Color(0.7f, 1.9f, 1.8f), BossTris, false,
            Idle, "Intro", "Erupcao", "ChuvaFolhas", "Chamado", "MareRio", "Acoite", "AcoiteSolta", "MilInvernos", CoreOpen, Hit, Death);
        /// <summary>Soldado lanceiro da clareira (monstro43d): fera de madeira-cristal de punhos no chão, 2,6 m.</summary>
        public static readonly VaelMoraBossModelSpec Lancer = new VaelMoraBossModelSpec("soldado_lanceiro", 2.6f, 2.6f, new Color(0.35f, 0.7f, 0.9f), SoldierTris, false,
            Idle, "Walk", "Attack", Hit, Death, "Spawn");
        /// <summary>Soldado arqueiro / mago de estilhaço (monstromago): 2,8 m, cajado com orbe.</summary>
        public static readonly VaelMoraBossModelSpec Mage = new VaelMoraBossModelSpec("soldado_mago", 2.8f, 2.8f, new Color(0.5f, 1.4f, 1.5f), SoldierTris, false,
            Idle, "Walk", "Attack", Hit, Death, "Spawn");
        /// <summary>Todos os modelos (cada Guardião registra o seu no arquivo parcial dele).</summary>
        public static VaelMoraBossModelSpec[] All => _all ?? (_all = BuildAll());
        private static VaelMoraBossModelSpec[] _all;
        private static VaelMoraBossModelSpec[] BuildAll()
        {
            var l = new List<VaelMoraBossModelSpec> { Tree, Lancer, Mage };
            AddSerpent(l); AddGlob(l);
            return l.ToArray();
        }
        static partial void AddSerpent(List<VaelMoraBossModelSpec> l);
        static partial void AddGlob(List<VaelMoraBossModelSpec> l);

        public static string ClipFor(TreeSkill s)
        {
            switch (s)
            {
                case TreeSkill.ErupcaoRaizes: return "Erupcao";
                case TreeSkill.ChuvaFolhas: return "ChuvaFolhas";
                case TreeSkill.ChamadoClareira: return "Chamado";
                case TreeSkill.MareRio: return "MareRio";
                case TreeSkill.AcoiteGalhos: return "Acoite";
                case TreeSkill.MilInvernos: return "MilInvernos";
                default: return Idle;
            }
        }

        /// <summary>Quadro (30 fps) em que o golpe do clipe acerta — o clipe é acelerado/freado para cair no fim do telegraph.</summary>
        public static float ImpactSeconds(string clip)
        {
            switch (clip)
            {
                case "Erupcao": return 30f / 30f;
                case "Acoite": return 46f / 30f;
                case "MilInvernos": return 60f / 30f;
                case "Bote": return 22f / 30f;
                case "Martelo": return 30f / 30f;
                case "Arrancada": return 20f / 30f;
                case "Esmagamento": return 36f / 30f;
                case "ChuvaSucata": return 24f / 30f;
                case "Attack": return 16f / 30f;
                default: return 0f;
            }
        }
        public static float SpeedForTelegraph(string clip, float telegraphSeconds)
        {
            float impact = ImpactSeconds(clip);
            if (impact <= 0f || telegraphSeconds <= 0.05f) return 1f;
            return Mathf.Clamp(impact / telegraphSeconds, 0.6f, 1.6f);
        }

        private static readonly Dictionary<string, Material> _mats = new Dictionary<string, Material>();
        /// <summary>URP Lit do modelo: albedo, normal assado do high-poly (500k) no LOD0, metal/suavidade e emissão dos veios/cristais.</summary>
        public static Material MaterialFor(VaelMoraBossModelSpec spec)
        {
            if (_mats.TryGetValue(spec.Id, out var cached) && cached != null) return cached;
            var sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var m = new Material(sh) { name = spec.Id };
            var albedo = Resources.Load<Texture2D>(TextureFolder + spec.Id + "_albedo");
            var normal = Resources.Load<Texture2D>(TextureFolder + spec.Id + "_normal");
            var mask = Resources.Load<Texture2D>(TextureFolder + spec.Id + "_metalsmooth");
            var emis = Resources.Load<Texture2D>(TextureFolder + spec.Id + "_emission");
            bool isTree = string.Equals(spec.Id, Tree.Id, System.StringComparison.OrdinalIgnoreCase);
            if (albedo != null) { m.SetTexture("_BaseMap", albedo); m.SetTexture("_MainTex", albedo); }
            m.SetColor("_BaseColor", isTree ? new Color(1.12f, 1.12f, 1.14f, 1f) : Color.white);
            if (normal != null) { m.SetTexture("_BumpMap", normal); m.SetFloat("_BumpScale", isTree ? 0.85f : 1f); m.EnableKeyword("_NORMALMAP"); }
            if (mask != null) { m.SetTexture("_MetallicGlossMap", mask); m.SetFloat("_Smoothness", isTree ? 0.72f : 1f); m.SetFloat("_Metallic", 1f); m.EnableKeyword("_METALLICSPECGLOSSMAP"); }
            else { m.SetFloat("_Smoothness", 0.3f); m.SetFloat("_Metallic", 0f); }
            if (emis != null)
            {
                m.SetTexture("_EmissionMap", emis); m.SetColor("_EmissionColor", spec.Emission);
                m.EnableKeyword("_EMISSION"); m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            _mats[spec.Id] = m;
            return m;
        }
    }

    /// <summary>
    /// Modelo real de um Guardião/soldado em cena: Animation Legacy (clipes por skill, volta ao Idle depois dos golpes),
    /// tinta de revanche / titã 12x por MaterialPropertyBlock (mesmos clipes, escala e cor diferentes) e, no Glob, corpo mole
    /// por blend shapes (mola amortecida: Squash/Stretch/Inflate).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class VaelMoraBossModel : MonoBehaviour
    {
        public VaelMoraBossModelSpec Spec { get; private set; }
        public Animation Anim { get; private set; }
        public string Current { get; private set; }
        public bool IsDead { get; private set; }
        /// <summary>Clipe para onde os golpes voltam (Idle; o Glob nadando volta ao Swim).</summary>
        public string Rest = VaelMoraBossModels.Idle;

        /// <summary>Instancia o FBX (frente +Z, pés em y=0) na altura pedida (padrão: altura de design) e toca o Idle.</summary>
        public static VaelMoraBossModel Spawn(VaelMoraBossModelSpec spec, Transform parent, Vector3 localPosition, Quaternion localRotation, float heightMeters = -1f)
        {
            var prefab = Resources.Load<GameObject>(spec.ModelPath);
            if (prefab == null) return null;
            var go = Instantiate(prefab, parent, false);
            go.name = "MODEL_" + spec.Id;
            go.transform.localPosition = localPosition;
            go.transform.localRotation = localRotation;
            float h = heightMeters > 0f ? heightMeters : spec.DesignHeight;
            float parentScale = parent != null ? Mathf.Max(1e-4f, parent.lossyScale.y) : 1f;
            go.transform.localScale = Vector3.one * (h / spec.FbxHeight / parentScale);
            var m = VaelMoraBossModels.MaterialFor(spec);
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials; for (int i = 0; i < mats.Length; i++) mats[i] = m; r.sharedMaterials = mats;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            }
            var bm = go.AddComponent<VaelMoraBossModel>();
            bm.Spec = spec;
            bm.Init();
            return bm;
        }

        public void Init()
        {
            if (Anim != null) return;
            Anim = GetComponent<Animation>(); if (Anim == null) Anim = GetComponentInChildren<Animation>(true);
            foreach (var smr in GetComponentsInChildren<SkinnedMeshRenderer>(true)) { smr.updateWhenOffscreen = true; if (!Application.isPlaying) smr.forceMatrixRecalculationPerRender = true; /* captura no editor: vários Render() no mesmo quadro */ if (smr.sharedMesh != null && smr.sharedMesh.blendShapeCount > 0) _soft.Add(smr); }
            if (Anim == null) return;
            Anim.playAutomatically = false;
            Anim.cullingType = AnimationCullingType.AlwaysAnimate;
            foreach (AnimationState s in Anim) s.wrapMode = WrapFor(s.name);
            Play(VaelMoraBossModels.Idle, 0f);
        }

        public static WrapMode WrapFor(string clip)
        {
            switch (clip)
            {
                case "Idle": case "Walk": case "Swim": case "CerneAberto": case "MarteloDown": return WrapMode.Loop;
                case "Death": case "Acoite": return WrapMode.ClampForever;
                default: return WrapMode.Once;
            }
        }

        public bool HasClip(string clip) => Anim != null && !string.IsNullOrEmpty(clip) && Anim[clip] != null;
        public float ClipLength(string clip) => HasClip(clip) ? Anim[clip].length : 0f;

        public void Play(string clip, float fade = 0.2f, float speed = 1f)
        {
            if (Anim == null || IsDead || !HasClip(clip)) return;
            var s = Anim[clip];
            s.speed = speed;
            if (fade <= 0f || s.weight <= 0.02f) s.time = 0f;
            s.enabled = true;
            if (fade <= 0f) { s.weight = 1f; Anim.Play(clip); }
            else Anim.CrossFade(clip, fade);
            Current = clip;
        }

        /// <summary>Golpe com o quadro de impacto alinhado ao fim do telegraph (velocidade limitada a 0,6–1,6×).</summary>
        public void PlaySkill(string clip, float telegraphSeconds = 0f) => Play(clip, 0.15f, VaelMoraBossModels.SpeedForTelegraph(clip, telegraphSeconds));
        /// <summary>Reação leve: só interrompe Idle/Walk/Swim (golpes do chefe têm super-armor).</summary>
        public void PlayHit()
        {
            if (Current == null || Current == VaelMoraBossModels.Idle || Current == "Walk" || Current == "Swim") Play(VaelMoraBossModels.Hit, 0.06f);
            Kick(0.35f);
        }
        public void PlayDeath() { if (IsDead) return; Play(VaelMoraBossModels.Death, 0.15f); IsDead = true; }
        /// <summary>Volta à vida (forma 2 do Glob / revanche) e toca o Idle.</summary>
        public void Revive()
        {
            IsDead = false;
            _sq = 0f;
            _sqV = 0f;
            _infl = 0f;
            _inflGoal = 0f;
            ApplySoftBodyWeights();
            Play(VaelMoraBossModels.Idle, 0.2f);
        }

        /// <summary>Revanche / titã: mesmos clipes, cor-base e emissão multiplicadas por MaterialPropertyBlock (null = original).</summary>
        public void SetTint(Color? baseMul, float emissionMul = 1f)
        {
            _tinted = baseMul.HasValue; _tint = baseMul; _emisMul = emissionMul; ApplyBlock();
        }
        public bool Tinted => _tinted;
        /// <summary>Mostra/esconde todos os LODs (titã 12x do Glob fica fora do quadro; só os avisos aparecem).</summary>
        public void SetVisible(bool on) { foreach (var r in GetComponentsInChildren<Renderer>(true)) r.enabled = on; Visible = on; }
        public bool Visible { get; private set; } = true;
        private bool _tinted; private Color? _tint; private float _emisMul = 1f;

        // ---------------------------------------------------------- contorno (leitura através de vórtices/ondas)
        public const string RimShader = "Shaders/VFX/BossRim";
        private Color _rimColor; private float _rim, _rimBase, _rimGoal; private bool _hasRim;
        public bool HasRim => _hasRim;
        public float Rim => _rim;
        /// <summary>Acrescenta o passe de contorno (2º material, desenhado após os transparentes) em todos os LODs.</summary>
        public void EnableRim(Color color, float baseStrength)
        {
            var sh = Resources.Load<Shader>(RimShader); if (sh == null || _hasRim) return;
            var mat = new Material(sh) { name = Spec.Id + "_rim" };
            foreach (var r in GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var mats = new List<Material>(r.sharedMaterials) { mat }; r.sharedMaterials = mats.ToArray();
            }
            _hasRim = true; _rimColor = color; _rim = _rimGoal = _rimBase = baseStrength; ApplyBlock();
        }
        public void SetRimColor(Color c) { _rimColor = c; if (_hasRim) ApplyBlock(); }
        /// <summary>Reforço temporário do contorno (0 = só a base); sobe rápido, desce devagar.</summary>
        public void SetRimBoost(float boost) { _rimGoal = _rimOn ? _rimBase + Mathf.Max(0f, boost) : 0f; }
        /// <summary>Liga/desliga o contorno (titã 12x fica atrás da arte do fundo: contorno lá vazaria por cima de tudo).</summary>
        public void SetRimEnabled(bool on) { _rimOn = on; _rimGoal = on ? _rimBase : 0f; if (!on) { _rim = 0f; ApplyBlock(); } }
        private bool _rimOn = true;
        private void StepRim(float dt)
        {
            if (!_hasRim || Mathf.Approximately(_rim, _rimGoal)) return;
            _rim = Mathf.MoveTowards(_rim, _rimGoal, dt * (_rimGoal > _rim ? 6f : 1.5f)); ApplyBlock();
        }
        private void ApplyBlock()
        {
            foreach (var r in GetComponentsInChildren<Renderer>(true))
            {
                if (!_tint.HasValue && !_hasRim) { r.SetPropertyBlock(null); continue; }
                if (_mpb == null) _mpb = new MaterialPropertyBlock();
                _mpb.Clear();
                if (_tint.HasValue) { _mpb.SetColor("_BaseColor", _tint.Value); _mpb.SetColor("_EmissionColor", Spec.Emission * _emisMul); }
                if (_hasRim) { _mpb.SetColor("_RimColor", _rimColor); _mpb.SetFloat("_RimStrength", _rim); }
                r.SetPropertyBlock(_mpb);
            }
        }
        private MaterialPropertyBlock _mpb; // criado sob demanda (MPB não pode nascer no inicializador de MonoBehaviour)

        // ---------------------------------------------------------- corpo mole (Glob)
        private readonly List<SkinnedMeshRenderer> _soft = new List<SkinnedMeshRenderer>();
        private float _sq, _sqV, _infl, _inflGoal;
        public bool HasSoftBody => _soft.Count > 0;
        /// <summary>Impulso na mola do corpo (+ achata, − estica).</summary>
        public void Kick(float amount) { _sqV += amount * 9f; }
        /// <summary>Inchaço alvo 0..1 (Jato de Bolhas / Tudo que Afunda).</summary>
        public void SetInflate(float goal) { _inflGoal = Mathf.Clamp01(goal); }
        public float Squash => _sq;

        public void StepSoftBody(float dt)
        {
            if (_soft.Count == 0 || dt <= 0f) return;
            _sqV += (-_sq * 60f - _sqV * 7f) * dt; _sq += _sqV * dt; _sq = Mathf.Clamp(_sq, -1f, 1f);
            _infl = Mathf.MoveTowards(_infl, _inflGoal, dt * 1.5f);
            ApplySoftBodyWeights();
        }

        private void ApplySoftBodyWeights()
        {
            if (_soft.Count == 0) return;
            foreach (var smr in _soft)
            {
                if (smr == null) continue;
                var mesh = smr.sharedMesh; if (mesh == null) continue;
                int iS = mesh.GetBlendShapeIndex("Squash"), iT = mesh.GetBlendShapeIndex("Stretch"), iI = mesh.GetBlendShapeIndex("Inflate");
                if (iS >= 0) smr.SetBlendShapeWeight(iS, Mathf.Max(0f, _sq) * 100f);
                if (iT >= 0) smr.SetBlendShapeWeight(iT, Mathf.Max(0f, -_sq) * 100f);
                if (iI >= 0) smr.SetBlendShapeWeight(iI, _infl * 100f);
            }
        }

        private void Update()
        {
            StepSoftBody(Time.deltaTime); StepRim(Time.deltaTime);
            if (Anim == null || IsDead || Current == null) return;
            var s = Anim[Current];
            if (s != null && s.wrapMode == WrapMode.Once && (!Anim.IsPlaying(Current) || s.normalizedTime >= 0.98f))
            {
                Play(Rest, 0.3f);
                return;
            }
            if (!Anim.isPlaying && HasClip(Rest) && (s == null || s.wrapMode != WrapMode.ClampForever))
                Play(Rest, 0.2f);
        }

        /// <summary>Avança animação e corpo mole à mão (captura/testes no editor, sem Update).</summary>
        public void DebugStep(float dt)
        {
            StepSoftBody(dt); StepRim(dt);
            if (Anim == null || Current == null) return;
            var s = Anim[Current];
            foreach (AnimationState o in Anim) if (o != s) { o.enabled = false; o.weight = 0f; }
            if (s != null) { s.enabled = true; s.weight = 1f; s.time += dt * s.speed; Anim.Sample(); }
            if (!IsDead && s != null && s.wrapMode == WrapMode.Once && s.time >= s.length * 0.98f) Play(Rest, 0f);
        }
    }
}
