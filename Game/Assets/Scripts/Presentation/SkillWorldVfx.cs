using System;
using System.Collections.Generic;
using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Flipbook data-driven: cada efeito tem a sua grade (colunas × linhas), número de quadros e FPS próprios.
    /// As imagens (Google Flow, só .jpg) estão em Resources/Textures/VFX/Flipbooks/ com o nome da chave.
    /// São energia branca/cinza em fundo PRETO puro, sem alfa: o material é aditivo (luminância some o preto; a cor vem do spec).
    /// Se um arquivo faltar, a camada cai nas texturas que já existem no projeto + partículas procedurais.
    /// </summary>
    public sealed class SkillFlipbookDef
    {
        public string Key;
        public int Columns;
        public int Rows;
        public int Frames;
        public float Fps;
        public bool Loop;
        public int CellWidth;
        public int CellHeight;
        public string Use;
        public string Look;

        public string ResourcePath => SkillVfxFlipbooks.Folder + Key;
        public float DurationSeconds => Frames / Mathf.Max(1f, Fps);
        public int SheetWidth => Columns * CellWidth;
        public int SheetHeight => Rows * CellHeight;
    }

    public static class SkillVfxFlipbooks
    {
        public const string Folder = "Textures/VFX/Flipbooks/";

        /// <summary>Tabela dos efeitos (mude quadros/FPS aqui; nada no código depende de um número fixo de quadros).</summary>
        public static readonly SkillFlipbookDef[] All =
        {
            new SkillFlipbookDef { Key = "skill_projectile_core", Columns = 4, Rows = 4, Frames = 16, Fps = 24f, Loop = true, CellWidth = 256, CellHeight = 256,
                Use = "núcleo do projétil (loop enquanto voa)",
                Look = "esfera de energia pulsante vista de frente: centro branco puro, halo cinza claro que respira e solta filetes; quadros em loop sem salto" },
            new SkillFlipbookDef { Key = "skill_projectile_trail", Columns = 1, Rows = 1, Frames = 1, Fps = 1f, Loop = true, CellWidth = 1376, CellHeight = 768,
                Use = "textura do rastro (TrailRenderer, esticada no comprimento)",
                Look = "faixa horizontal de energia 16:9: forte e branca na esquerda, afinando e se desfazendo em fiapos à direita; bordas suaves em cima e embaixo" },
            new SkillFlipbookDef { Key = "skill_cast_flash", Columns = 4, Rows = 2, Frames = 8, Fps = 30f, Loop = false, CellWidth = 344, CellHeight = 384,
                Use = "clarão na mão/arma no início do gesto e na saída do projétil",
                Look = "estouro radial curto em folha 16:9 (4×2): abre de um ponto em estrela de 6-8 raios finos e some em 8 quadros" },
            new SkillFlipbookDef { Key = "skill_impact_burst", Columns = 5, Rows = 5, Frames = 25, Fps = 30f, Loop = false, CellWidth = 204, CellHeight = 204,
                Use = "explosão de impacto (alvo único, projétil, cada golpe de combo)",
                Look = "explosão de energia vista de frente: flash branco, nuvem que se expande com faíscas e fumaça fina que dissolve até sumir (linha 5 = fumaça, últimos quadros quase pretos)" },
            new SkillFlipbookDef { Key = "skill_impact_shockwave", Columns = 4, Rows = 4, Frames = 16, Fps = 30f, Loop = false, CellWidth = 256, CellHeight = 256,
                Use = "anel de choque no chão (impactos de área, cometas)",
                Look = "anel visto de cima que cresce do centro até a borda, fino e brilhante, com poeira se abrindo e sumindo; centro transparente" },
            new SkillFlipbookDef { Key = "skill_ground_rune_loop", Columns = 4, Rows = 4, Frames = 16, Fps = 12f, Loop = true, CellWidth = 256, CellHeight = 256,
                Use = "telegraph de área no chão (loop durante o preparo)",
                Look = "círculo rúnico visto de cima: anel duplo com glifos girando devagar e pulso de luz da borda para dentro; loop sem salto" },
            new SkillFlipbookDef { Key = "skill_chain_lightning", Columns = 1, Rows = 8, Frames = 8, Fps = 30f, Loop = true, CellWidth = 1024, CellHeight = 128,
                Use = "raio do ricochete entre alvos (LineRenderer, um quadro por linha)",
                Look = "raio horizontal ponta a ponta, zigue-zague diferente em cada quadro, núcleo branco e ramificações finas" },
            new SkillFlipbookDef { Key = "skill_channel_beam", Columns = 1, Rows = 8, Frames = 8, Fps = 24f, Loop = true, CellWidth = 1024, CellHeight = 128,
                Use = "feixe contínuo canalizado (LineRenderer, loop)",
                Look = "feixe horizontal reto e denso com ondas de energia correndo da esquerda para a direita; emenda perfeita nas pontas" },
            new SkillFlipbookDef { Key = "skill_hit_sparks", Columns = 4, Rows = 4, Frames = 16, Fps = 30f, Loop = false, CellWidth = 256, CellHeight = 256,
                Use = "faíscas soltas (cada partícula sorteia um quadro)",
                Look = "16 faíscas/estilhaços de luz diferentes, cada um centralizado no seu quadro" },
        };

        private static readonly Dictionary<string, Texture2D> _loaded = new Dictionary<string, Texture2D>();
        private static readonly HashSet<string> _missing = new HashSet<string>();

        public static SkillFlipbookDef Get(string key)
        {
            for (int i = 0; i < All.Length; i++)
                if (All[i].Key == key) return All[i];
            return null;
        }

        public static bool IsValid(SkillFlipbookDef d)
            => d != null && d.Columns > 0 && d.Rows > 0 && d.Frames > 0 && d.Frames <= d.Columns * d.Rows && d.Fps > 0f;

        /// <summary>Carrega a imagem do efeito; null se ainda não existe (cada camada tem fallback).</summary>
        public static Texture2D TryLoad(string key, out SkillFlipbookDef def)
        {
            def = Get(key);
            if (!IsValid(def) || _missing.Contains(key)) return null;
            if (_loaded.TryGetValue(key, out var t) && t != null) return t;
            t = Resources.Load<Texture2D>(def.ResourcePath);
            if (t == null) { _missing.Add(key); return null; }
            _loaded[key] = t;
            return t;
        }

        /// <summary>Fração da folha usada pelos quadros (o resto da grade pode ficar vazio).</summary>
        public static float UsedSheetFraction(SkillFlipbookDef d)
            => IsValid(d) ? (d.Frames - 0.001f) / (d.Columns * d.Rows) : 1f;

        /// <summary>Quadro a mostrar após t segundos (loop ou trava no último).</summary>
        public static int FrameAt(SkillFlipbookDef d, float t)
        {
            if (!IsValid(d)) return 0;
            int f = Mathf.FloorToInt(Mathf.Max(0f, t) * d.Fps);
            return d.Loop ? f % d.Frames : Mathf.Min(d.Frames - 1, f);
        }
    }

    /// <summary>
    /// Efeitos em camadas das skills no mapa (projétil, impacto, telegraph, ricochete, canalização).
    /// Camadas: flipbook (se existir) → textura existente do projeto → partículas procedurais nas cores do spec.
    /// </summary>
    public static class SkillWorldVfx
    {
        private static readonly Dictionary<int, Material> _matByTex = new Dictionary<int, Material>();
        private static readonly Dictionary<int, Material> _addMatByTex = new Dictionary<int, Material>();
        private static Material _plainMat;
        private static Shader _shader;
        private static Shader _additiveShader;
        private static Texture2D _fieldRing;
        private static bool _fieldRingTried;

        public static Color Hdr(Color c, float k) => new Color(c.r * k, c.g * k, c.b * k, c.a);

        /// <summary>Os testes EditMode ligam isto para exercitar pool/ganchos sem Play Mode.</summary>
        public static bool AllowEditModeForTests;
        public static bool CanSpawn => Application.isPlaying || AllowEditModeForTests;

        private static Shader ParticleShader()
        {
            if (_shader == null)
                _shader = Shader.Find("Sprites/Default")
                    ?? Shader.Find("Universal Render Pipeline/Particles/Unlit")
                    ?? Shader.Find("Universal Render Pipeline/Unlit");
            return _shader;
        }

        /// <summary>Material em Resources que leva o URP Particles/Unlit (variante transparente) para dentro do build.</summary>
        public const string AdditiveTemplateResource = "VFX/SkillVfxAdditive";

        /// <summary>
        /// URP Particles/Unlit primeiro: o Sprites/Default tem o blend fixo em alfa e não some o fundo preto dos JPG.
        /// No player só existe shader referenciado por algum asset: sem o material-modelo em Resources o Shader.Find
        /// voltava null, caía no Sprites/Default e cada flipbook do Flow virava um quadrado preto no build.
        /// </summary>
        public static Shader AdditiveParticleShader()
        {
            if (_additiveShader == null)
            {
                var template = Resources.Load<Material>(AdditiveTemplateResource);
                if (template != null && template.shader != null && template.shader.isSupported) _additiveShader = template.shader;
            }
            if (_additiveShader == null)
                _additiveShader = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                    ?? Shader.Find("Particles/Standard Unlit")
                    ?? ParticleShader();
            return _additiveShader;
        }

        /// <summary>
        /// Flipbooks do Flow: Blend One One, para a luminância da arte somar (preto some) e a cor do spec tingir.
        /// Texturas com alfa do projeto (fallback) continuam no blend padrão.
        /// </summary>
        private static void ConfigureAdditive(Material m, Texture tex)
        {
            if (tex != null)
            {
                m.mainTexture = tex;
                if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
                if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", tex);
            }
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", Color.white);
            if (m.HasProperty("_Color")) m.SetColor("_Color", Color.white);
            if (m.HasProperty("_Surface")) m.SetFloat("_Surface", 1f);
            if (m.HasProperty("_Blend")) m.SetFloat("_Blend", 2f); // Additive no URP Particles/Unlit
            if (m.HasProperty("_SrcBlend")) m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.One);
            if (m.HasProperty("_DstBlend")) m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.One);
            if (m.HasProperty("_ZWrite")) m.SetInt("_ZWrite", 0);
            m.SetOverrideTag("RenderType", "Transparent");
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.EnableKeyword("_BLENDMODE_ADD");
            m.EnableKeyword("_BLENDMODE_ADDITIVE");
            m.DisableKeyword("_ALPHATEST_ON");
            m.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            m.renderQueue = 3000;
        }

        public static Material MaterialFor(Texture tex, bool additive = false)
        {
            if (additive)
            {
                var sh = AdditiveParticleShader();
                if (sh == null) return null;
                if (tex == null) tex = AetherMagicArtEffect3DController.GetSoftGlowTexture();
                int id = tex.GetInstanceID();
                if (_addMatByTex.TryGetValue(id, out var am) && am != null) return am;
                am = new Material(sh) { name = "SkillVfxAdd_" + tex.name };
                ConfigureAdditive(am, tex);
                _addMatByTex[id] = am;
                return am;
            }
            var shDef = ParticleShader();
            if (shDef == null) return null;
            if (tex == null)
            {
                if (_plainMat == null)
                {
                    var softTex = AetherMagicArtEffect3DController.GetSoftGlowTexture();
                    _plainMat = new Material(shDef) { name = "SkillVfx_SoftFallback", mainTexture = softTex };
                    ConfigureAlphaBlended(_plainMat, softTex);
                }
                return _plainMat;
            }
            int tid = tex.GetInstanceID();
            if (_matByTex.TryGetValue(tid, out var m) && m != null) return m;
            m = new Material(shDef) { name = "SkillVfx_" + tex.name, mainTexture = tex };
            ConfigureAlphaBlended(m, tex);
            _matByTex[tid] = m;
            return m;
        }

        private static void ConfigureAlphaBlended(Material m, Texture tex)
        {
            if (m == null) return;
            if (tex != null)
            {
                m.mainTexture = tex;
                if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
                if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", tex);
            }
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", Color.white);
            if (m.HasProperty("_Color")) m.SetColor("_Color", Color.white);
            if (m.HasProperty("_Surface")) m.SetFloat("_Surface", 1f);
            if (m.HasProperty("_Blend")) m.SetFloat("_Blend", 0f); // Alpha no URP Particles/Unlit
            if (m.HasProperty("_SrcBlend")) m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            if (m.HasProperty("_DstBlend")) m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            if (m.HasProperty("_ZWrite")) m.SetInt("_ZWrite", 0);
            m.SetOverrideTag("RenderType", "Transparent");
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.DisableKeyword("_BLENDMODE_ADD");
            m.DisableKeyword("_BLENDMODE_ADDITIVE");
            m.renderQueue = 3000;
        }

        private static Texture2D FieldRingTexture()
        {
            if (!_fieldRingTried) { _fieldRingTried = true; _fieldRing = Resources.Load<Texture2D>("Textures/VFX/vfx_tactical_field_ring"); }
            return _fieldRing != null ? _fieldRing : VfxObjectPoolAndLibrary.GetTexture(VfxTextureKind.AnuCircle);
        }

        private static Gradient _fadeGradient;
        /// <summary>Gradiente de fade compartilhado (é igual para todos os sistemas; não aloca um por efeito).</summary>
        private static Gradient FadeGradient()
        {
            if (_fadeGradient != null) return _fadeGradient;
            _fadeGradient = new Gradient();
            _fadeGradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.85f, 0.5f), new GradientAlphaKey(0f, 1f) });
            return _fadeGradient;
        }

        /// <summary>Teto de luzes pontuais de projétil vivas ao mesmo tempo (rajada de 4 + ricochete não viram 8+ luzes
        /// por pixel no URP). Acima disso o projétil vai sem luz — o núcleo HDR e o rastro já brilham no bloom.</summary>
        public const int MaxProjectileLights = 3;
        public static int ActiveProjectileLights => SkillVfxLightBudget.Active;

        private static readonly Dictionary<int, AnimationCurve> _growCurves = new Dictionary<int, AnimationCurve>();
        private static AnimationCurve GrowCurve(float growTo)
        {
            int k = Mathf.RoundToInt(growTo * 100f);
            if (!_growCurves.TryGetValue(k, out var c)) { c = AnimationCurve.EaseInOut(0f, 1f, 1f, growTo); _growCurves[k] = c; }
            return c;
        }
        private static readonly Dictionary<int, AnimationCurve> _sheetCurves = new Dictionary<int, AnimationCurve>();
        private static AnimationCurve SheetCurve(float used)
        {
            int k = Mathf.RoundToInt(used * 10000f);
            if (!_sheetCurves.TryGetValue(k, out var c)) { c = AnimationCurve.Linear(0f, 0f, 1f, used); _sheetCurves[k] = c; }
            return c;
        }

        /// <summary>
        /// Pré-aquece os pools do combate (chamado no Bind da cena), para o primeiro golpe/skill não criar objetos.
        /// Modo leve: metade.
        /// </summary>
        public static void PrewarmCombatPools()
        {
            if (!CanSpawn) return;
            int k = VfxQuality.LowSpec ? 1 : 2;
            System.Func<string, System.Func<GameObject>> ps = n => () => new GameObject(n, typeof(ParticleSystem));
            VfxPool.Prewarm(PoolKeyFor("SkillCastFlash"), 2 * k, ps("SkillCastFlash"));
            VfxPool.Prewarm(PoolKeyFor("SkillImpactBurst"), 3 * k, ps("SkillImpactBurst"));
            VfxPool.Prewarm(PoolKeyFor("SkillShockwaveFlip"), 2 * k, ps("SkillShockwaveFlip"));
            VfxPool.Prewarm(PoolKeyFor("SkillResidueEmbers"), 2 * k, ps("SkillResidueEmbers"));
            VfxPool.Prewarm(PoolKeyFor("SkillResidueMark"), 1 * k, ps("SkillResidueMark"));
            VfxPool.Prewarm("hdr_sparks", 3 * k, ps("AAA_HdrSparks"));
            VfxPool.Prewarm("visceral_sparks", 3 * k, ps("VisceralHitSparks"));
            VfxPool.Prewarm("visceral_blood", 2 * k, ps("VisceralBloodBurst"));
            VfxPool.Prewarm(ProjectilePoolKey, 2 * k, BuildProjectileShell);
            VfxPool.Prewarm(GroundDecalPoolKey, 2 * k, () => new GameObject("SkillGroundDecal", typeof(SkillVfxGroundDecal)));
            VfxPool.Prewarm(ChainArcPoolKey, 1 * k, () => new GameObject("SkillChainArc", typeof(SkillVfxBeam)));
            VfxPool.Prewarm(ChannelBeamPoolKey, 1, BuildChannelBeamShell);
            SkillVfxResidueSmoke.Prewarm();
        }

        /// <summary>Chave do pool para one-shots soltos no mundo (o nome identifica a camada).</summary>
        public static string PoolKeyFor(string name) => "ps:" + name;

        /// <summary>
        /// Sistema de partículas genérico; com flipbook válido toca os quadros no FPS da tabela.
        /// One-shot solto no mundo (sem pai, sem loop) vem do <see cref="VfxPool"/> e volta sozinho quando acaba;
        /// os filhos de um objeto (ex.: projétil) são do dono, que também é do pool.
        /// A contagem (rate/burst) passa pelo <see cref="VfxQuality"/> (modo leve reduz).
        /// </summary>
        public static ParticleSystem MakeParticles(Transform parent, string name, Texture tex, SkillFlipbookDef fb, Color color,
            float size, float lifeMin, float lifeMax, float speed, bool loop, float rate, int burst, bool worldSpace,
            float gravity = 0f, ParticleSystemRenderMode mode = ParticleSystemRenderMode.Billboard, bool randomFrame = false, float growTo = 1f)
        {
            bool usePool = !loop && parent == null;
            PooledVfx pooled = null;
            GameObject go;
            if (usePool)
            {
                pooled = VfxPool.Acquire(PoolKeyFor(name), () => { var g = new GameObject(name); g.AddComponent<ParticleSystem>(); return g; });
                go = pooled.gameObject;
            }
            else
            {
                go = new GameObject(name);
                if (parent != null) go.transform.SetParent(parent, false);
                go.AddComponent<ParticleSystem>();
            }
            var ps = go.GetComponent<ParticleSystem>();
            ConfigureParticles(ps, tex, fb, color, size, lifeMin, lifeMax, speed, loop, rate, burst, worldSpace, gravity, mode, randomFrame, growTo, usePool);
            if (usePool) pooled.SetSafetyLifetime(Mathf.Max(lifeMax, 0.1f) + 1.5f);
            ps.Play();
            if (!usePool && !loop && Application.isPlaying) UnityEngine.Object.Destroy(go, lifeMax + 1.5f);
            return ps;
        }

        /// <summary>(Re)configura todos os módulos usados (o objeto do pool chega com o estado do uso anterior).</summary>
        public static void ConfigureParticles(ParticleSystem ps, Texture tex, SkillFlipbookDef fb, Color color,
            float size, float lifeMin, float lifeMax, float speed, bool loop, float rate, int burst, bool worldSpace,
            float gravity, ParticleSystemRenderMode mode, bool randomFrame, float growTo, bool pooled)
        {
            var main = ps.main;
            main.stopAction = ParticleSystemStopAction.None; // não dispara a devolução ao pool no Stop abaixo
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            bool flip = tex != null && SkillVfxFlipbooks.IsValid(fb) && fb.Frames > 1;
            if (flip && !randomFrame) { lifeMin = lifeMax = Mathf.Max(lifeMax, fb.DurationSeconds); }
            // Flipbook em loop: uma partícula por ciclo (a animação inteira), sem empilhar cópias no mesmo ponto
            bool loopSheet = flip && loop && !randomFrame;
            if (loopSheet) { rate = 0f; burst = 1; lifeMin = lifeMax = fb.DurationSeconds; }
            else { rate = VfxQuality.Rate(rate); burst = VfxQuality.Count(burst); }

            main.loop = loop;
            main.duration = loopSheet ? fb.DurationSeconds : (loop ? 1f : 0.05f);
            main.startLifetime = new ParticleSystem.MinMaxCurve(lifeMin, lifeMax);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.5f, speed);
            main.startSize = new ParticleSystem.MinMaxCurve(size * 0.8f, size * 1.2f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = color;
            main.gravityModifier = gravity;
            main.simulationSpace = worldSpace ? ParticleSystemSimulationSpace.World : ParticleSystemSimulationSpace.Local;
            main.maxParticles = Mathf.Max(16, burst + Mathf.CeilToInt(rate * lifeMax) + 4);
            main.playOnAwake = false;

            var em = ps.emission;
            em.enabled = true;
            em.rateOverTime = rate;
            if (burst > 0) { em.burstCount = 1; em.SetBurst(0, new ParticleSystem.Burst(0f, (short)Mathf.Min(burst, short.MaxValue))); }
            else em.burstCount = 0;

            var shape = ps.shape;
            shape.enabled = speed > 0.01f;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.06f;

            var col = ps.colorOverLifetime;
            col.enabled = true;
            col.color = new ParticleSystem.MinMaxGradient(FadeGradient());

            var sol = ps.sizeOverLifetime;
            sol.enabled = Mathf.Abs(growTo - 1f) > 0.01f;
            if (sol.enabled) sol.size = new ParticleSystem.MinMaxCurve(1f, GrowCurve(growTo));

            var vel = ps.velocityOverLifetime;
            vel.enabled = false;

            var tsa = ps.textureSheetAnimation;
            tsa.enabled = flip;
            if (flip)
            {
                tsa.mode = ParticleSystemAnimationMode.Grid;
                tsa.numTilesX = fb.Columns;
                tsa.numTilesY = fb.Rows;
                tsa.animation = ParticleSystemAnimationType.WholeSheet;
                float used = SkillVfxFlipbooks.UsedSheetFraction(fb);
                if (randomFrame)
                {
                    tsa.frameOverTime = new ParticleSystem.MinMaxCurve(0f, used); // um quadro sorteado por partícula, fixo na vida dela
                }
                else
                {
                    tsa.frameOverTime = new ParticleSystem.MinMaxCurve(1f, SheetCurve(used));
                    tsa.cycleCount = 1;
                }
            }

            var r = ps.GetComponent<ParticleSystemRenderer>();
            r.renderMode = mode;
            r.alignment = ParticleSystemRenderSpace.View; // pool: um uso de chão (Local, VfxGroundAlign) não vaza para o próximo
            if (pooled && r.renderMode == ParticleSystemRenderMode.HorizontalBillboard) ps.transform.rotation = Quaternion.identity;
            if (mode == ParticleSystemRenderMode.Stretch) { r.velocityScale = 0.055f; r.lengthScale = 1.75f; }
            if (tex == null)
            {
                r.sharedMaterial = VfxObjectPoolAndLibrary.GetMicroParticleMaterial(mode == ParticleSystemRenderMode.Stretch ? 1 : 0)
                    ?? MaterialFor(AetherMagicArtEffect3DController.GetSoftGlowTexture(), additive: true);
            }
            else
            {
                r.sharedMaterial = MaterialFor(tex, SkillVfxFlipbooks.IsValid(fb));
            }
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            if (!loop) main.stopAction = pooled ? ParticleSystemStopAction.Callback : ParticleSystemStopAction.Destroy;
        }

        // ===================== Projétil =====================
        public const string ProjectilePoolKey = "skill_projectile";
        private static AnimationCurve _trailWidth;
        private static Gradient _trailGradient;

        /// <summary>Monta a casca do projétil uma vez (o pool reaproveita; cor/tamanho entram no SpawnProjectile).</summary>
        private static GameObject BuildProjectileShell()
        {
            var root = new GameObject("SkillProjectileVfx");
            foreach (var n in new[] { "Core", "Glow", "Embers" })
            {
                var c = new GameObject(n);
                c.transform.SetParent(root.transform, false);
                c.AddComponent<ParticleSystem>();
            }
            var trailGo = new GameObject("Trail");
            trailGo.transform.SetParent(root.transform, false);
            var tr = trailGo.AddComponent<TrailRenderer>();
            tr.textureMode = LineTextureMode.Stretch;
            tr.minVertexDistance = 0.08f;
            tr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            tr.receiveShadows = false;
            tr.emitting = false;
            var lightGo = new GameObject("Light");
            lightGo.transform.SetParent(root.transform, false);
            var l = lightGo.AddComponent<Light>();
            l.type = LightType.Point;
            l.shadows = LightShadows.None;
            lightGo.AddComponent<SkillVfxLightBudget>();
            lightGo.SetActive(false); // só ocupa vaga do teto quando ligada
            return root;
        }

        /// <summary>Visual do projétil (do pool): núcleo (flipbook ou estrela) + halo + rastro texturizado + brasas + luz. Retorna a raiz.</summary>
        public static GameObject SpawnProjectile(Vector3 pos, Vector3 dir, Color primary, Color secondary, float scale)
        {
            if (!CanSpawn) return null;
            scale = Mathf.Clamp(scale, 0.6f, 1.8f);
            var pooled = VfxPool.Acquire(ProjectilePoolKey, BuildProjectileShell);
            pooled.SetSafetyLifetime(30f); // rede de segurança; o EndProjectile devolve
            var root = pooled.gameObject;
            var t = root.transform;
            t.position = pos;
            t.rotation = dir.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(dir.normalized, Vector3.up) : Quaternion.identity;

            // 1) Núcleo
            var coreTex = SkillVfxFlipbooks.TryLoad("skill_projectile_core", out var coreFb);
            var core = t.Find("Core").GetComponent<ParticleSystem>();
            ConfigureParticles(core, coreTex != null ? coreTex : VfxObjectPoolAndLibrary.GetTexture(VfxTextureKind.ImpactStar),
                coreTex != null ? coreFb : null, Hdr(Color.Lerp(primary, Color.white, 0.35f), 2.4f), 0.55f * scale, 0.10f, 0.14f, 0f, true, 40f, 0, false,
                0f, ParticleSystemRenderMode.Billboard, false, 1f, false);
            // 2) Halo largo e suave na cor secundária (shader procedural Mode 0 = orbe luminoso suave, ZERO quadrado!)
            var glow = t.Find("Glow").GetComponent<ParticleSystem>();
            ConfigureParticles(glow, null, null, new Color(secondary.r, secondary.g, secondary.b, 0.42f), 1.15f * scale, 0.12f, 0.16f, 0f, true, 18f, 0, false,
                0f, ParticleSystemRenderMode.Billboard, false, 1f, false);
            // 3) Rastro texturizado (o pool chega com o rastro limpo)
            var tr = t.Find("Trail").GetComponent<TrailRenderer>();
            var trailTex = SkillVfxFlipbooks.TryLoad("skill_projectile_trail", out _);
            tr.sharedMaterial = MaterialFor(trailTex != null ? trailTex : VfxObjectPoolAndLibrary.GetTexture(VfxTextureKind.PierceStreak), trailTex != null);
            tr.time = 0.22f * scale;
            if (_trailWidth == null) _trailWidth = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0f));
            tr.widthCurve = _trailWidth;
            tr.widthMultiplier = 0.42f * scale;
            if (_trailGradient == null) _trailGradient = new Gradient();
            _trailGradient.SetKeys(new[] { new GradientColorKey(Hdr(Color.Lerp(primary, Color.white, 0.4f), 2f), 0f), new GradientColorKey(Hdr(primary, 1.6f), 0.35f), new GradientColorKey(secondary, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.7f, 0.4f), new GradientAlphaKey(0f, 1f) });
            tr.colorGradient = _trailGradient; // o TrailRenderer copia o gradiente
            tr.Clear();
            tr.emitting = true;
            // 4) Brasas soltas no caminho (espaço do mundo, ficam para trás — shader agulha caso flipbook ausente)
            var sparkTex = SkillVfxFlipbooks.TryLoad("skill_hit_sparks", out var sparkFb);
            var embers = t.Find("Embers").GetComponent<ParticleSystem>();
            ConfigureParticles(embers, sparkTex, sparkTex != null ? sparkFb : null, Hdr(primary, 1.6f), 0.09f * scale, 0.25f, 0.45f, 0.8f, true, 55f, 0, true, 0.35f,
                sparkTex != null ? ParticleSystemRenderMode.Billboard : ParticleSystemRenderMode.Stretch, true, 1f, false);
            core.Play(); glow.Play(); embers.Play();
            // 5) Luz pequena colorindo o chão (com teto global de luzes vivas; modo leve = 1)
            var lightGo = t.Find("Light").gameObject;
            lightGo.SetActive(false);
            if (SkillVfxLightBudget.Active < Mathf.Min(MaxProjectileLights, VfxQuality.MaxTransientLights))
            {
                var l = lightGo.GetComponent<Light>();
                l.color = primary;
                l.range = 3.2f * scale;
                l.intensity = 1.6f;
                lightGo.SetActive(true);
            }
            pooled.OnReleased = () =>
            {
                if (lightGo != null) lightGo.SetActive(false);
                if (tr != null) { tr.emitting = false; tr.Clear(); }
            };

            CastFlash(pos, primary, scale * 0.8f);
            return root;
        }

        public static void MoveProjectile(GameObject root, Vector3 pos, Vector3 dir)
        {
            if (root == null || !root.activeSelf) return;
            root.transform.position = pos;
            if (dir.sqrMagnitude > 0.0001f) root.transform.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
        }

        /// <summary>Encerra o projétil: para de emitir, apaga a luz na hora e devolve ao pool quando o rastro some.</summary>
        public static void EndProjectile(GameObject root)
        {
            if (root == null) return;
            foreach (var ps in root.GetComponentsInChildren<ParticleSystem>()) ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            var l = root.GetComponentInChildren<Light>();
            if (l != null) l.gameObject.SetActive(false); // devolve a vaga do teto de luzes na hora
            var tr = root.GetComponentInChildren<TrailRenderer>();
            if (tr != null) tr.emitting = false;
            var pooled = root.GetComponent<PooledVfx>();
            if (pooled != null) { if (!pooled.InPool) pooled.ReleaseAfter(0.6f); }
            else if (Application.isPlaying) UnityEngine.Object.Destroy(root, 0.6f);
        }

        // ===================== Clarão / impacto =====================
        public static void CastFlash(Vector3 pos, Color primary, float scale)
        {
            if (!CanSpawn) return;
            var tex = SkillVfxFlipbooks.TryLoad("skill_cast_flash", out var fb);
            var ps = MakeParticles(null, "SkillCastFlash", tex != null ? tex : VfxObjectPoolAndLibrary.GetTexture(VfxTextureKind.ImpactStar), tex != null ? fb : null,
                Hdr(Color.Lerp(primary, Color.white, 0.5f), 2.2f), 0.9f * scale, 0.14f, 0.18f, 0f, false, 0f, 1, true, 0f, ParticleSystemRenderMode.Billboard, false, tex != null ? 1f : 1.8f);
            ps.transform.position = pos;
        }

        /// <summary>
        /// Impacto em camadas: explosão (flipbook ou estrela) + anel de choque no chão + faíscas HDR + distorção (só nos grandes).
        /// radius = 0 → impacto de alvo único.
        /// </summary>
        public static void Impact(Vector3 pos, float groundY, Color primary, Color secondary, float scale, float radius, float intensity = 1f)
        {
            if (!CanSpawn) return;
            scale = Mathf.Clamp(scale, 0.6f, 2f);
            float k = Mathf.Clamp(intensity, 0.3f, 1.6f);
            var burstTex = SkillVfxFlipbooks.TryLoad("skill_impact_burst", out var burstFb);
            var b = MakeParticles(null, "SkillImpactBurst", burstTex != null ? burstTex : VfxObjectPoolAndLibrary.GetTexture(VfxTextureKind.ImpactStar), burstTex != null ? burstFb : null,
                Hdr(Color.Lerp(primary, Color.white, 0.25f), 2.4f * k), 1.5f * scale * k, 0.22f, 0.3f, 0f, false, 0f, burstTex != null ? 1 : 2, true, 0f,
                ParticleSystemRenderMode.Billboard, false, burstTex != null ? 1f : 2.2f);
            b.transform.position = pos;

            float ringR = radius > 0f ? radius : 0.9f * scale;
            GroundShockwave(new Vector3(pos.x, groundY + 0.06f, pos.z), ringR, primary, secondary, 0.38f);

            var sparks = VfxObjectPoolAndLibrary.SpawnHdrSparkBurst(null, pos, Hdr(primary, 1.6f), Mathf.RoundToInt(14 * k * scale), 5.5f * scale, 0.18f);
            if (sparks != null) sparks.transform.position = pos;

            if (radius >= 2.5f || scale >= 1.4f)
                VisceralCombatImpactController.SpawnRealityDistortionCastStart(pos, secondary, Mathf.Max(2.2f, ringR * 1.1f), 0.38f, 0.06f);
        }

        /// <summary>Anel de choque no chão: flipbook (se houver) ou disco com o shader ShockwaveRing e a textura vfx_07b.</summary>
        public static void GroundShockwave(Vector3 pos, float radius, Color primary, Color secondary, float seconds)
        {
            if (!CanSpawn) return;
            var tex = SkillVfxFlipbooks.TryLoad("skill_impact_shockwave", out var fb);
            if (tex != null)
            {
                var ps = MakeParticles(null, "SkillShockwaveFlip", tex, fb, Hdr(primary, 1.8f), radius * 2f, fb.DurationSeconds, fb.DurationSeconds, 0f, false, 0f, 1, true,
                    0f, ParticleSystemRenderMode.HorizontalBillboard);
                PlaceGroundParticles(ps, pos, radius);
                return;
            }
            var drv = AcquireGroundDecal(pos, radius);
            drv.Begin(VfxShaderKind.ShockwaveRing, VfxObjectPoolAndLibrary.GetTexture(VfxTextureKind.ShockwaveRing), primary, secondary, radius, seconds, true);
        }

        public const string GroundDecalPoolKey = "skill_ground_decal";
        public const string ChainArcPoolKey = "skill_chain_arc";

        /// <summary>Disco no chão do pool (onda de choque / telegraph / marca residual).</summary>
        public static SkillVfxGroundDecal AcquireGroundDecal(Vector3 pos, float radius = 0f)
        {
            var pooled = VfxPool.Acquire(GroundDecalPoolKey, () => new GameObject("SkillGroundDecal", typeof(SkillVfxGroundDecal)));
            // plano na normal do terreno sob o ponto (rampa), mesma folga acima do chão que o chamador pediu
            Vector3 n = Vector3.up;
            Vector3 p = pos;
            if (VfxGroundAlign.TrySampleGround(pos, out var g, out var gn, null, null, 0.5f, 1.2f))
            {
                n = radius > 0.5f ? VfxGroundAlign.SampleAreaNormal(pos, radius) : gn;
                p = g + n * Mathf.Max(0.02f, pos.y - g.y);
            }
            pooled.transform.position = p;
            pooled.transform.rotation = VfxGroundAlign.GroundRotation(n);
            pooled.SetSafetyLifetime(30f);
            return pooled.GetComponent<SkillVfxGroundDecal>();
        }

        // ===================== Telegraph =====================
        /// <summary>Decal de área no chão (TacticalGroundField + vfx_tactical_field_ring) que se completa até o impacto; + runa em flipbook se existir.</summary>
        public static void GroundTelegraph(Vector3 center, float radius, Color primary, Color secondary, float seconds)
        {
            if (!CanSpawn || radius <= 0.05f) return;
            seconds = Mathf.Max(0.15f, seconds);
            AcquireGroundDecal(center + Vector3.up * 0.05f, radius).Begin(VfxShaderKind.TacticalGroundField, FieldRingTexture(), primary, secondary, radius, seconds, false);
            var tex = SkillVfxFlipbooks.TryLoad("skill_ground_rune_loop", out var fb);
            if (tex != null)
            {
                var ps = MakeParticles(null, "SkillTelegraphRune", tex, fb, new Color(primary.r, primary.g, primary.b, 0.8f), radius * 2f, seconds, seconds, 0f, false, 0f, 1, true,
                    0f, ParticleSystemRenderMode.HorizontalBillboard);
                PlaceGroundParticles(ps, center + Vector3.up * 0.07f, radius);
            }
        }

        /// <summary>Flipbook de chão (onda, runa, marca): pousa no terreno e deita o quad na normal (VfxGroundAlign).</summary>
        public static void PlaceGroundParticles(ParticleSystem ps, Vector3 pos, float radius)
        {
            if (ps == null) return;
            Vector3 n = Vector3.up;
            Vector3 p = pos;
            if (VfxGroundAlign.TrySampleGround(pos, out var g, out var gn, null, null, 0.5f, 1.2f))
            {
                n = radius > 0.5f ? VfxGroundAlign.SampleAreaNormal(pos, radius) : gn;
                p = g + n * Mathf.Max(0.02f, pos.y - g.y);
            }
            ps.transform.position = p;
            VfxGroundAlign.AlignGroundParticles(ps, n, Vector3.forward);
        }

        // ===================== Ricochete / canalização =====================
        /// <summary>Raio entre dois alvos (flipbook de raio ou vfx_04_lightning_arc com zigue-zague procedural).</summary>
        public static void ChainArc(Vector3 a, Vector3 b, Color primary, float seconds = 0.22f)
        {
            if (!CanSpawn) return;
            // Ricochete é "dispara e esquece" (ninguém guarda a referência): vem do pool.
            var pooled = VfxPool.Acquire(ChainArcPoolKey, () => new GameObject("SkillChainArc", typeof(SkillVfxBeam)));
            var beam = pooled.GetComponent<SkillVfxBeam>();
            beam.Begin("skill_chain_lightning", VfxObjectPoolAndLibrary.GetTexture(VfxTextureKind.LightningArc), primary, 0.32f, true);
            beam.SetEnds(a, b);
            beam.Lifetime = seconds;
            Impact(b, b.y - 1.1f, primary, primary, 0.7f, 0f, 0.6f);
        }

        public const string ChannelBeamPoolKey = "skill_channel_beam";

        /// <summary>Monta a casca do feixe canalizado uma vez: LineRenderer + faíscas na ponta + brilho na origem + luz na ponta
        /// (a luz nasce desligada e só acende com vaga no teto de luzes). O pool reaproveita; cor/largura entram no Begin.</summary>
        internal static GameObject BuildChannelBeamShell()
        {
            var root = new GameObject("SkillChannelBeam");
            var lr = root.AddComponent<LineRenderer>();
            lr.enabled = false;
            lr.positionCount = 0;
            root.AddComponent<SkillVfxBeam>();
            foreach (var n in new[] { SkillVfxBeam.EndSparksName, SkillVfxBeam.SourceGlowName })
            {
                var c = new GameObject(n);
                c.transform.SetParent(root.transform, false);
                var ps = c.AddComponent<ParticleSystem>();
                var main = ps.main;
                main.playOnAwake = false;
                ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            }
            var lightGo = new GameObject(SkillVfxBeam.EndLightName);
            lightGo.transform.SetParent(root.transform, false);
            lightGo.SetActive(false); // inativa antes do orçamento: não ocupa vaga até o feixe pedir
            var l = lightGo.AddComponent<Light>();
            l.type = LightType.Point;
            l.shadows = LightShadows.None;
            l.intensity = 0f;
            l.enabled = false;
            lightGo.AddComponent<SkillVfxLightBudget>();
            return root;
        }

        /// <summary>
        /// Feixe canalizado (Skill 2) do <see cref="VfxPool"/>: o controlador move as pontas e encerra pelo
        /// <see cref="SkillVfxBeamRef"/>. A referência carrega o id do uso: um tick atrasado de uma canalização antiga
        /// não mexe no feixe que o pool já entregou para outra.
        /// </summary>
        public static SkillVfxBeamRef ChannelBeam(Vector3 a, Vector3 b, Color primary, float width)
        {
            if (!CanSpawn) return default;
            var pooled = VfxPool.Acquire(ChannelBeamPoolKey, BuildChannelBeamShell);
            pooled.SetSafetyLifetime(30f); // quem encerra é o Lifetime do feixe; isto é só a rede de segurança
            pooled.transform.SetPositionAndRotation(a, Quaternion.identity);
            var beam = pooled.GetComponent<SkillVfxBeam>();
            beam.Begin("skill_channel_beam", VfxObjectPoolAndLibrary.GetTexture(VfxTextureKind.LightningHeavy), primary, width, false);
            beam.BeginChannelLayers(primary, width);
            beam.SetEnds(a, b);
            return new SkillVfxBeamRef(beam);
        }
    }

    /// <summary>Disco no chão animado (expansão/dissolve) com nó do pool de VFX; devolve o nó ao terminar.</summary>
    public sealed class SkillVfxGroundDecal : MonoBehaviour
    {
        private VfxObjectPoolAndLibrary.PooledVfxNode _node;
        private float _t, _dur, _radius;
        private bool _shock, _residue;
        private Color _primary, _secondary;
        public bool IsRunning => _node != null;

        public void Begin(VfxShaderKind shader, Texture tex, Color primary, Color secondary, float radius, float seconds, bool shockwave)
        {
            _t = 0f; _residue = false;
            _dur = Mathf.Max(0.05f, seconds); _radius = radius; _shock = shockwave;
            _primary = primary; _secondary = secondary;
            _node = VfxObjectPoolAndLibrary.AcquireMeshNode(VfxMeshKind.GroundDisc, shader, transform);
            if (_node == null || _node.Mf.sharedMesh == null || _node.Mr.sharedMaterial == null) { Finish(); return; }
            var mpb = _node.Mpb;
            if (tex != null) mpb.SetTexture("_MainTex", tex);
            var noise = VfxObjectPoolAndLibrary.GetTexture(VfxTextureKind.VoronoiEnergy);
            if (noise != null) mpb.SetTexture("_NoiseTex", noise);
            mpb.SetColor("_Color", new Color(primary.r, primary.g, primary.b, 0.55f));
            mpb.SetColor("_BorderColor", SkillWorldVfx.Hdr(secondary, 2.2f));
            mpb.SetColor("_AccentColor", SkillWorldVfx.Hdr(Color.Lerp(primary, Color.white, 0.4f), 2f));
            mpb.SetColor("_CoreColor", SkillWorldVfx.Hdr(Color.Lerp(primary, Color.white, 0.5f), 2.2f));
            mpb.SetFloat("_EmissionPower", shockwave ? 3f : 2.2f);
            mpb.SetFloat("_BorderWidth", 0.06f);
            mpb.SetFloat("_SpinSpeed", 0.6f);
            mpb.SetFloat("_DistortStrength", 0.04f);
            Apply(0f);
        }

        private void Apply(float k)
        {
            if (_node == null || _node.Mf.sharedMesh == null) return;
            var b = _node.Mf.sharedMesh.bounds.size;
            float meshDiam = Mathf.Max(0.01f, Mathf.Max(b.x, b.z));
            float r = _shock ? Mathf.Lerp(0.15f, 1f, 1f - (1f - k) * (1f - k)) * _radius : _radius;
            float s = (2f * r) / meshDiam;
            _node.Tr.localScale = new Vector3(s, 1f, s);
            var mpb = _node.Mpb;
            if (_shock)
            {
                mpb.SetFloat("_Dissolve", k);
                mpb.SetFloat("_Alpha", 1f - k);
            }
            else
            {
                mpb.SetFloat("_ExpandProgress", k);
                mpb.SetFloat("_PulseWave", k > 0.85f ? (k - 0.85f) / 0.15f : 0f);
                mpb.SetFloat("_Alpha", Mathf.Lerp(0.55f, 0.95f, k));
            }
            _node.Mr.SetPropertyBlock(mpb);
        }

        public void Tick(float dt)
        {
            if (_node == null) return;
            _t += dt;
            Apply(Mathf.Clamp01(_t / _dur));
            if (_t >= _dur) Finish();
        }

        private void Update() => Tick(Time.deltaTime);

        private void Finish()
        {
            if (_node != null) { VfxObjectPoolAndLibrary.ReleaseMeshNode(_node); _node = null; }
            var pooled = GetComponent<PooledVfx>();
            if (pooled != null) VfxPool.Release(pooled);
            else if (Application.isPlaying) Destroy(gameObject); else DestroyImmediate(gameObject);
        }
    }

    /// <summary>
    /// Feixe/raio com LineRenderer: flipbook vertical (um quadro por linha) ou textura existente + zigue-zague procedural.
    /// Ricochete e feixe canalizado vêm do <see cref="VfxPool"/>. No canalizado, <see cref="BeginChannelLayers"/> liga as
    /// camadas extras da casca (faíscas na ponta, brilho na origem, luz na ponta) e um envelope de largura/luz (entra em
    /// 0,08 s, sai nos últimos 0,12 s) para o feixe não estalar. Ao voltar ao pool, <see cref="ResetForPool"/> zera tudo.
    /// </summary>
    public sealed class SkillVfxBeam : MonoBehaviour
    {
        public const string EndSparksName = "EndSparks";
        public const string SourceGlowName = "SourceGlow";
        public const string EndLightName = "EndLight";
        /// <summary>Faíscas por segundo na ponta do feixe (antes do <see cref="VfxQuality.Rate"/>).</summary>
        public const float ChannelSparkRate = 38f;
        public const float ChannelGlowRate = 22f;
        public const float ChannelLightPeak = 2.4f;
        private const float FadeInSeconds = 0.08f;
        private const float FadeOutSeconds = 0.12f;

        private static int _nextUseId;

        public float Lifetime = -1f;
        public float Age => _t;
        /// <summary>Muda a cada Begin: a <see cref="SkillVfxBeamRef"/> de um uso antigo vira inerte.</summary>
        public int UseId { get; private set; }
        public bool IsRunning => _running && (_pooled == null || !_pooled.InPool);
        public bool HasLight => _hasLight;
        public LineRenderer Line => _lr;
        public ParticleSystem EndSparks { get { FindChannelParts(); return _endSparks; } }
        public ParticleSystem SourceGlow { get { FindChannelParts(); return _sourceGlow; } }
        public Light EndLight { get { FindChannelParts(); return _light; } }

        private LineRenderer _lr;
        private SkillFlipbookDef _fb;
        private bool _flip, _jagged, _running, _channel, _hasLight, _partsFound;
        private Vector3 _a, _b;
        private float _t, _width, _lightPeak;
        private Material _ownMat;
        private PooledVfx _pooled;
        private ParticleSystem _endSparks, _sourceGlow;
        private Light _light;
        private const int Points = 12;

        public void Begin(string flipKey, Texture fallback, Color primary, float width, bool jagged)
        {
            var tex = SkillVfxFlipbooks.TryLoad(flipKey, out _fb);
            _flip = tex != null;
            _jagged = jagged && !_flip;
            _width = width;
            _t = 0f; Lifetime = -1f;
            _channel = false;
            _running = true;
            UseId = ++_nextUseId;
            _pooled = GetComponent<PooledVfx>();
            if (_pooled != null) _pooled.OnReleased = ResetForPool; // o pool limpa o OnReleased a cada devolução
            _lr = GetComponent<LineRenderer>();
            if (_lr == null) _lr = gameObject.AddComponent<LineRenderer>();
            _lr.enabled = true;
            _lr.useWorldSpace = true;
            _lr.positionCount = Points;
            _lr.textureMode = LineTextureMode.Stretch;
            // material próprio: o offset/escala da textura anima o flipbook
            var baseMat = SkillWorldVfx.MaterialFor(_flip ? tex : fallback, _flip);
            // material próprio do objeto (criado 1 vez; no reuso do pool só copia as propriedades da base)
            if (baseMat == null) _lr.sharedMaterial = null;
            else if (_ownMat == null) { _ownMat = new Material(baseMat); _lr.sharedMaterial = _ownMat; }
            else { _ownMat.shader = baseMat.shader; _ownMat.CopyPropertiesFromMaterial(baseMat); _ownMat.renderQueue = baseMat.renderQueue; _ownMat.mainTextureOffset = Vector2.zero; _ownMat.mainTextureScale = Vector2.one; _lr.sharedMaterial = _ownMat; }
            _lr.widthMultiplier = width;
            _lr.startColor = SkillWorldVfx.Hdr(Color.Lerp(primary, Color.white, 0.35f), 2.4f);
            _lr.endColor = SkillWorldVfx.Hdr(primary, 1.8f);
            _lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _lr.receiveShadows = false;
            if (_flip && _ownMat != null) _ownMat.mainTextureScale = new Vector2(1f / _fb.Columns, 1f / _fb.Rows);
        }

        /// <summary>Camadas do feixe canalizado (só na casca do <see cref="SkillWorldVfx.BuildChannelBeamShell"/>).
        /// Contagem pelo <see cref="VfxQuality"/>; luz só fora do modo leve e com vaga no teto de luzes.</summary>
        public void BeginChannelLayers(Color primary, float width)
        {
            _channel = true;
            if (_lr != null) _lr.widthMultiplier = 0f; // nasce fino e abre no envelope (sem estalo no 1º quadro)
            FindChannelParts();
            if (_endSparks != null)
            {
                var sparkTex = SkillVfxFlipbooks.TryLoad("skill_hit_sparks", out var sparkFb);
                SkillWorldVfx.ConfigureParticles(_endSparks, sparkTex != null ? sparkTex : VfxObjectPoolAndLibrary.GetTexture(VfxTextureKind.ImpactStar),
                    sparkTex != null ? sparkFb : null, SkillWorldVfx.Hdr(Color.Lerp(primary, Color.white, 0.3f), 2.2f), 0.07f, 0.18f, 0.35f, 2.6f,
                    true, ChannelSparkRate, 0, true, 0.6f, ParticleSystemRenderMode.Stretch, true, 0.4f, false);
                var shape = _endSparks.shape;
                shape.radius = Mathf.Clamp(width * 0.35f, 0.06f, 0.4f);
                _endSparks.Play();
            }
            if (_sourceGlow != null)
            {
                SkillWorldVfx.ConfigureParticles(_sourceGlow, VfxObjectPoolAndLibrary.GetTexture(VfxTextureKind.ImpactStar), null,
                    SkillWorldVfx.Hdr(Color.Lerp(primary, Color.white, 0.5f), 1.6f), Mathf.Clamp(width * 2.2f, 0.45f, 1.4f), 0.16f, 0.24f, 0f,
                    true, ChannelGlowRate, 0, false, 0f, ParticleSystemRenderMode.Billboard, false, 1.35f, false);
                _sourceGlow.Play();
            }
            _hasLight = false;
            if (_light != null)
            {
                int cap = Mathf.Min(SkillWorldVfx.MaxProjectileLights, VfxQuality.MaxTransientLights);
                if (VfxQuality.ChannelBeamLight && SkillVfxLightBudget.Active < cap)
                {
                    _light.gameObject.SetActive(true);
                    _light.enabled = true;
                    _light.color = primary;
                    _light.range = Mathf.Clamp(3f + width * 2f, 3f, 6f);
                    _light.intensity = 0f; // sobe no envelope
                    _lightPeak = ChannelLightPeak;
                    _hasLight = true;
                }
                else TurnLightOff();
            }
        }

        public void SetEnds(Vector3 a, Vector3 b) { _a = a; _b = b; Layout(); PlaceChannelParts(); }

        public void Stop()
        {
            var pooled = _pooled != null ? _pooled : GetComponent<PooledVfx>();
            if (pooled != null) { VfxPool.Release(pooled); return; } // Release ignora quem já está no pool; o OnReleased zera
            ResetForPool();
            if (Application.isPlaying) Destroy(gameObject);
        }

        /// <summary>Estado de "guardado": LineRenderer sem pontos, largura 0 e desligado; partículas paradas e limpas;
        /// luz em 0, desligada e fora do orçamento.</summary>
        public void ResetForPool()
        {
            _running = false;
            _channel = false;
            _hasLight = false;
            Lifetime = -1f;
            _t = 0f;
            if (_lr != null)
            {
                _lr.positionCount = 0;
                _lr.widthMultiplier = 0f;
                _lr.enabled = false;
            }
            if (_ownMat != null) _ownMat.mainTextureOffset = Vector2.zero;
            FindChannelParts();
            StopAndClear(_endSparks);
            StopAndClear(_sourceGlow);
            TurnLightOff();
        }

        private static void StopAndClear(ParticleSystem ps)
        {
            if (ps == null) return;
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ps.Clear(true);
        }

        private void TurnLightOff()
        {
            if (_light == null) return;
            _light.intensity = 0f;
            _light.enabled = false;
            if (_light.gameObject.activeSelf) _light.gameObject.SetActive(false);
        }

        private void FindChannelParts()
        {
            if (_partsFound) return;
            _partsFound = true;
            var t = transform.Find(EndSparksName);
            if (t != null) _endSparks = t.GetComponent<ParticleSystem>();
            t = transform.Find(SourceGlowName);
            if (t != null) _sourceGlow = t.GetComponent<ParticleSystem>();
            t = transform.Find(EndLightName);
            if (t != null) _light = t.GetComponent<Light>();
        }

        private void PlaceChannelParts()
        {
            if (!_channel) return;
            if (_endSparks != null) _endSparks.transform.position = _b;
            if (_sourceGlow != null) _sourceGlow.transform.position = _a;
            if (_light != null)
            {
                Vector3 back = _a - _b;
                _light.transform.position = _b + (back.sqrMagnitude > 0.0001f ? back.normalized * 0.35f : Vector3.zero);
            }
        }

        private void Layout()
        {
            if (_lr == null) return;
            if (_lr.positionCount != Points) _lr.positionCount = Points;
            Vector3 d = _b - _a;
            Vector3 side = Vector3.Cross(d.normalized, Vector3.up);
            if (side.sqrMagnitude < 0.001f) side = Vector3.right;
            for (int i = 0; i < Points; i++)
            {
                float u = i / (float)(Points - 1);
                Vector3 p = _a + d * u;
                if (_jagged && i > 0 && i < Points - 1)
                    p += side * UnityEngine.Random.Range(-0.28f, 0.28f) + Vector3.up * UnityEngine.Random.Range(-0.18f, 0.18f);
                _lr.SetPosition(i, p);
            }
        }

        /// <summary>Entrada/saída suave do canalizado (1 no ricochete, que mantém o comportamento antigo).</summary>
        public float Envelope()
        {
            if (!_channel) return 1f;
            float i = Mathf.Clamp01(_t / FadeInSeconds);
            float fadeIn = 1f - (1f - i) * (1f - i);
            float fadeOut = Lifetime > 0f ? Mathf.Clamp01((Lifetime - _t) / FadeOutSeconds) : 1f;
            return Mathf.Min(fadeIn, fadeOut * fadeOut * (3f - 2f * fadeOut));
        }

        /// <summary>Avança o feixe (Update; os testes chamam direto).</summary>
        public void Tick(float dt)
        {
            if (!IsRunning) return;
            _t += dt;
            if (_flip && _ownMat != null)
            {
                int f = SkillVfxFlipbooks.FrameAt(_fb, _t);
                int col = f % _fb.Columns, row = f / _fb.Columns;
                _ownMat.mainTextureOffset = new Vector2(col / (float)_fb.Columns, 1f - (row + 1f) / _fb.Rows);
            }
            else if (_ownMat != null)
                _ownMat.mainTextureOffset = new Vector2(-_t * 3f, 0f);
            if (_jagged && Time.frameCount % 2 == 0) Layout();
            float env = Envelope();
            if (_lr != null) _lr.widthMultiplier = _width * (0.85f + 0.15f * Mathf.Sin(_t * 40f)) * env;
            if (_hasLight && _light != null) _light.intensity = _lightPeak * env * (0.82f + 0.18f * Mathf.PerlinNoise(_t * 9f, 0.37f));
            if (_channel && Lifetime > 0f && Lifetime - _t <= FadeOutSeconds && _endSparks != null && _endSparks.isEmitting)
                _endSparks.Stop(true, ParticleSystemStopBehavior.StopEmitting); // as últimas faíscas terminam a vida enquanto o feixe some
            if (Lifetime > 0f && _t >= Lifetime) Stop();
        }

        private void Update() => Tick(Time.deltaTime);

        private void OnDestroy()
        {
            if (_ownMat != null) Destroy(_ownMat);
        }
    }

    /// <summary>
    /// Referência a UM uso do feixe canalizado. O pool reaproveita o objeto; se ele já voltou (ou foi entregue a outra
    /// canalização), a referência fica inerte: Stop/SetLifetime não fazem nada e Age = 0.
    /// </summary>
    public readonly struct SkillVfxBeamRef
    {
        private readonly SkillVfxBeam _beam;
        private readonly int _useId;

        public SkillVfxBeamRef(SkillVfxBeam beam)
        {
            _beam = beam;
            _useId = beam != null ? beam.UseId : 0;
        }

        public bool IsValid => _beam != null && _useId != 0 && _beam.UseId == _useId && _beam.IsRunning;
        public SkillVfxBeam Beam => IsValid ? _beam : null;
        public float Age => IsValid ? _beam.Age : 0f;

        public void SetLifetime(float seconds) { if (IsValid) _beam.Lifetime = seconds; }
        public void SetEnds(Vector3 a, Vector3 b) { if (IsValid) _beam.SetEnds(a, b); }
        public void Stop() { if (IsValid) _beam.Stop(); }
    }

    /// <summary>Conta as luzes de projétil vivas (ativa = ocupa vaga; desativada/destruída = libera).</summary>
    public sealed class SkillVfxLightBudget : MonoBehaviour
    {
        public static int Active { get; private set; }
        private void OnEnable() { Active++; }
        private void OnDisable() { Active = Mathf.Max(0, Active - 1); }
    }
}
