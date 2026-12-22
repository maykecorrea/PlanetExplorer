using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Combat;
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
    /// Shaders URP VFX customizados já existentes em <c>Resources/Shaders/</c>, cacheados localmente em
    /// <see cref="SkillWorldVfx"/> sem alterar os arrays congelados de <see cref="VfxObjectPoolAndLibrary"/>.
    /// </summary>
    public enum SkillVfxCustomShaderKind
    {
        None = 0,
        TemporalGravityDistortion = 1,
        BlackHoleEventHorizon = 2,
        BlackHoleAccretionDisk = 3,
        WormholeSpacetime = 4,
        WormholePortalLens = 5,
        MagneticSpacetimeDistortion = 6,
        SacredGeometryField = 7,
        SpaceHexShield = 8,
        SkillEnergyRibbon = 9,
        SkillGroundDynamicLayer = 10,
        CosmicMagnetosphere = 11,
        CosmicMineExplosion = 12,
        GenesisCrystal = 13,
        LavaWolfFireball = 14,
        CosmicLaserBeamHDR = 15,
        HangarForgeHoloRing = 16,
        SobCoinRadiantAura = 17,
        ToxicGroundMist = 18
    }

    /// <summary>
    /// Efeitos em camadas das skills no mapa (projétil, impacto, telegraph, ricochete, canalização).
    /// Camadas: malhas 3D esculpidas do pool + shaders URP dedicados → flipbook → textura existente → partículas procedurais.
    /// </summary>
    public static class SkillWorldVfx
    {
        private static readonly Dictionary<int, Material> _matByTex = new Dictionary<int, Material>();
        private static readonly Dictionary<int, Material> _addMatByTex = new Dictionary<int, Material>();
        private static Material _plainMat;
        private static Material _energyRibbonMat;
        private static Shader _shader;
        private static Shader _additiveShader;
        private static Shader _energyRibbonShader;
        private static Texture2D _fieldRing;
        private static bool _fieldRingTried;

        private const int CustomShaderSlotCount = 19;
        private static readonly string[] CustomShaderNames =
        {
            "",
            "PlanetDiscover/VFX/TemporalGravityDistortion",
            "PlanetDiscover/VFX/BlackHoleEventHorizon",
            "PlanetDiscover/VFX/BlackHoleAccretionDisk",
            "PlanetDiscover/VFX/WormholeSpacetime",
            "PlanetDiscover/VFX/WormholePortalLens",
            "PlanetDiscover/VFX/MagneticSpacetimeDistortion",
            "PlanetDiscover/VFX/SacredGeometryField",
            "PlanetDiscover/VFX/SpaceHexShield",
            "PlanetDiscover/VFX/SkillEnergyRibbon",
            "PlanetDiscover/VFX/SkillGroundDynamicLayer",
            "PlanetDiscover/VFX/CosmicMagnetosphere",
            "PlanetDiscover/VFX/CosmicMineExplosion",
            "PlanetDiscover/VFX/GenesisCrystal",
            "PlanetDiscover/VFX/LavaWolfFireball",
            "PlanetDiscover/VFX/CosmicLaserBeamHDR",
            "PlanetDiscover/VFX/HangarForgeHoloRing",
            "PlanetDiscover/VFX/SobCoinRadiantAura",
            "PlanetDiscover/Environment/ToxicGroundMist"
        };

        private static readonly string[] CustomShaderResourcePaths =
        {
            "",
            "Shaders/VFX/VFX_TemporalGravityDistortion",
            "Shaders/VFX/VFX_BlackHoleEventHorizon",
            "Shaders/VFX/VFX_BlackHoleAccretionDisk",
            "Shaders/VFX/VFX_WormholeSpacetime",
            "Shaders/VFX/VFX_WormholePortalLens",
            "Shaders/VFX/VFX_MagneticSpacetimeDistortion",
            "Shaders/VFX/VFX_SacredGeometryField",
            "Shaders/VFX/VFX_SpaceHexShield",
            "Shaders/VFX/VFX_SkillEnergyRibbon",
            "Shaders/VFX/VFX_SkillGroundDynamicLayer",
            "Shaders/VFX/VFX_CosmicMagnetosphere",
            "Shaders/VFX/VFX_CosmicMineExplosion",
            "Shaders/VFX/PD_GenesisCrystal",
            "Shaders/VFX/VFX_LavaWolfFireball",
            "Shaders/PD_CosmicLaserBeamHDR",
            "Textures/Hangar/Vfx/VFX_HangarForgeHoloRing",
            "Shaders/VFX/VFX_SobCoinRadiantAura",
            "Shaders/Environment/PD_ToxicGroundMist"
        };

        private static readonly Shader[] _customShaders = new Shader[CustomShaderSlotCount];
        private static readonly bool[] _customShaderTried = new bool[CustomShaderSlotCount];
        private static readonly Material[] _customMaterials = new Material[CustomShaderSlotCount];
        private static readonly Dictionary<string, Texture2D> _extraTextures = new Dictionary<string, Texture2D>(StringComparer.Ordinal);
        private static readonly HashSet<string> _extraTexturesMissing = new HashSet<string>(StringComparer.Ordinal);

        public const string EnergyRibbonShaderName = "PlanetDiscover/VFX/SkillEnergyRibbon";
        public const string EnergyRibbonShaderResource = "Shaders/VFX/VFX_SkillEnergyRibbon";
        public const string ArchetypeMeshPoolKey = "skill_archetype_mesh";

        public static string GetCustomShaderName(SkillVfxCustomShaderKind kind)
        {
            int idx = (int)kind;
            return (idx > 0 && idx < CustomShaderNames.Length) ? CustomShaderNames[idx] : string.Empty;
        }

        public static string GetCustomShaderResourcePath(SkillVfxCustomShaderKind kind)
        {
            int idx = (int)kind;
            return (idx > 0 && idx < CustomShaderResourcePaths.Length) ? CustomShaderResourcePaths[idx] : string.Empty;
        }

        /// <summary>
        /// Resolve shader URP customizado priorizando <c>Resources.Load&lt;Shader&gt;</c> (seguro em builds standalone
        /// onde <c>GraphicsSettings.m_AlwaysIncludedShaders</c> não lista shaders do projeto) com fallback para <c>Shader.Find</c>.
        /// </summary>
        public static Shader ResolveCustomShader(SkillVfxCustomShaderKind kind)
        {
            if (kind == SkillVfxCustomShaderKind.None) return null;
            if (kind == SkillVfxCustomShaderKind.SkillEnergyRibbon) return EnergyRibbonShader();

            int idx = (int)kind;
            if (idx <= 0 || idx >= CustomShaderSlotCount) return null;
            if (_customShaders[idx] != null) return _customShaders[idx];
            if (_customShaderTried[idx]) return null;
            _customShaderTried[idx] = true;

            string resPath = CustomShaderResourcePaths[idx];
            string shName = CustomShaderNames[idx];
            Shader sh = !string.IsNullOrEmpty(resPath) ? Resources.Load<Shader>(resPath) : null;
            if (sh == null || !sh.isSupported)
            {
                Shader found = !string.IsNullOrEmpty(shName) ? Shader.Find(shName) : null;
                if (found != null && found.isSupported) sh = found;
                else if (sh == null) sh = found;
            }
            if (sh != null && !sh.isSupported) sh = null;
            _customShaders[idx] = sh;
            return sh;
        }

        internal static Texture2D LoadExtraTexture(string resourcePath, VfxTextureKind fallbackKind)
        {
            if (!string.IsNullOrEmpty(resourcePath) && !_extraTexturesMissing.Contains(resourcePath))
            {
                if (_extraTextures.TryGetValue(resourcePath, out var cached) && cached != null)
                    return cached;
                var loaded = Resources.Load<Texture2D>(resourcePath);
                if (loaded != null)
                {
                    _extraTextures[resourcePath] = loaded;
                    return loaded;
                }
                _extraTexturesMissing.Add(resourcePath);
            }
            return VfxObjectPoolAndLibrary.GetTexture(fallbackKind);
        }

        private static void TryBindTexture(Material mat, string prop, Texture2D tex)
        {
            if (mat != null && tex != null && mat.HasProperty(prop))
                mat.SetTexture(prop, tex);
        }

        private static void TrySetFloat(Material mat, string prop, float val)
        {
            if (mat != null && mat.HasProperty(prop))
                mat.SetFloat(prop, val);
        }

        /// <summary>
        /// Retorna material template único cacheado para o shader URP solicitado (zero alocação por impacto),
        /// já com texturas obrigatórias e defaults visíveis configurados, caindo para o template padrão se indisponível.
        /// </summary>
        public static Material GetCachedCustomMaterial(
            SkillVfxCustomShaderKind kind,
            VfxShaderKind fallbackKind = VfxShaderKind.EnergyFresnel)
        {
            if (kind == SkillVfxCustomShaderKind.None)
                return VfxObjectPoolAndLibrary.GetTemplateMaterial(fallbackKind) ?? MaterialFor(null, additive: true);
            if (kind == SkillVfxCustomShaderKind.SkillEnergyRibbon)
                return EnergyRibbonMaterial();

            int idx = (int)kind;
            if (idx <= 0 || idx >= CustomShaderSlotCount)
                return VfxObjectPoolAndLibrary.GetTemplateMaterial(fallbackKind) ?? MaterialFor(null, additive: true);
            if (_customMaterials[idx] != null) return _customMaterials[idx];

            var sh = ResolveCustomShader(kind);
            if (sh == null || !sh.isSupported)
                return VfxObjectPoolAndLibrary.GetTemplateMaterial(fallbackKind) ?? MaterialFor(null, additive: true);

            var mat = new Material(sh) { name = "SkillVfxCustom_" + kind };
            switch (kind)
            {
                case SkillVfxCustomShaderKind.TemporalGravityDistortion:
                    TryBindTexture(mat, "_ClockTex", VfxObjectPoolAndLibrary.GetTexture(VfxTextureKind.QuantumClock) ?? VfxObjectPoolAndLibrary.GetTexture(VfxTextureKind.AnuCircle));
                    TrySetFloat(mat, "_Alpha", 0.56f);
                    TrySetFloat(mat, "_ClockOverlayAlpha", 0.72f);
                    TrySetFloat(mat, "_GravitySign", -1.0f);
                    TrySetFloat(mat, "_TimeDirection", 0.0f);
                    break;
                case SkillVfxCustomShaderKind.BlackHoleEventHorizon:
                    TrySetFloat(mat, "_CoreShadowPower", 3.8f);
                    TrySetFloat(mat, "_PhotonRingPower", 9.5f);
                    TrySetFloat(mat, "_ShimmerSpeed", 3.0f);
                    TrySetFloat(mat, "_Intensity", 1.55f);
                    break;
                case SkillVfxCustomShaderKind.BlackHoleAccretionDisk:
                    TryBindTexture(mat, "_DiskTex", LoadExtraTexture("Textures/VFX/vfx_blackhole_accretion_spiral", VfxTextureKind.FluidWisps));
                    TrySetFloat(mat, "_InnerRadius", 0.22f);
                    TrySetFloat(mat, "_OuterFade", 0.96f);
                    TrySetFloat(mat, "_Intensity", 1.55f);
                    break;
                case SkillVfxCustomShaderKind.WormholeSpacetime:
                    TryBindTexture(mat, "_MainTex", LoadExtraTexture("Textures/VFX/vfx_wormhole_spacetime_nebula", VfxTextureKind.VoronoiEnergy));
                    TryBindTexture(mat, "_NoiseTex", VfxObjectPoolAndLibrary.GetTexture(VfxTextureKind.FluidWisps));
                    TrySetFloat(mat, "_WarpIntensity", 0.85f);
                    TrySetFloat(mat, "_Alpha", 0.62f);
                    break;
                case SkillVfxCustomShaderKind.WormholePortalLens:
                    TryBindTexture(mat, "_PortalTex", LoadExtraTexture("Textures/VFX/vfx_wormhole_event_horizon", VfxTextureKind.AnuCircle));
                    TryBindTexture(mat, "_NoiseTex", VfxObjectPoolAndLibrary.GetTexture(VfxTextureKind.FluidWisps));
                    TrySetFloat(mat, "_OpenProgress", 0.90f);
                    TrySetFloat(mat, "_Alpha", 0.66f);
                    break;
                case SkillVfxCustomShaderKind.MagneticSpacetimeDistortion:
                    TrySetFloat(mat, "_GlobalWeight", 0.85f);
                    TrySetFloat(mat, "_ShimmerAlpha", 0.40f);
                    TrySetFloat(mat, "_DistortionStrength", 0.045f);
                    TrySetFloat(mat, "_ChromaticSplit", 0.24f);
                    break;
                case SkillVfxCustomShaderKind.SacredGeometryField:
                    TryBindTexture(mat, "_SacredTex", LoadExtraTexture("Textures/VFX/vfx_sacred_healing_mandala", VfxTextureKind.AnuCircle));
                    TrySetFloat(mat, "_FieldMode", 1.0f);
                    TrySetFloat(mat, "_FlatMandalaMode", 0.0f);
                    TrySetFloat(mat, "_Alpha", 0.52f);
                    break;
                case SkillVfxCustomShaderKind.SpaceHexShield:
                    TryBindTexture(mat, "_HexTex", VfxObjectPoolAndLibrary.GetTexture(VfxTextureKind.HexShieldMask) ?? VfxObjectPoolAndLibrary.GetTexture(VfxTextureKind.AnuCircle));
                    TrySetFloat(mat, "_HexTiling", 4.5f);
                    TrySetFloat(mat, "_Alpha", 0.52f);
                    break;
                case SkillVfxCustomShaderKind.SkillGroundDynamicLayer:
                    TryBindTexture(mat, "_MainTex", VfxObjectPoolAndLibrary.GetTexture(VfxTextureKind.AnuCircle));
                    TrySetFloat(mat, "_StageProgress", 0.50f);
                    TrySetFloat(mat, "_RevealRadius", 0.95f);
                    TrySetFloat(mat, "_Alpha", 0.60f);
                    break;
                case SkillVfxCustomShaderKind.CosmicMagnetosphere:
                    TryBindTexture(mat, "_FluxTex", LoadExtraTexture("Textures/VFX/vfx_magnetic_field_flux", VfxTextureKind.FluidWisps));
                    TrySetFloat(mat, "_AuroraStrength", 1.35f);
                    TrySetFloat(mat, "_Alpha", 0.55f);
                    break;
                case SkillVfxCustomShaderKind.CosmicMineExplosion:
                    TryBindTexture(mat, "_NoiseTex", VfxObjectPoolAndLibrary.GetTexture(VfxTextureKind.VoronoiEnergy) ?? VfxObjectPoolAndLibrary.GetTexture(VfxTextureKind.SmokeDissolve));
                    TrySetFloat(mat, "_Progress", 0.25f);
                    TrySetFloat(mat, "_Intensity", 2.10f);
                    TrySetFloat(mat, "_Alpha", 0.68f);
                    break;
                case SkillVfxCustomShaderKind.GenesisCrystal:
                    TrySetFloat(mat, "_Opacity", 0.42f);
                    TrySetFloat(mat, "_Glow", 1.80f);
                    TrySetFloat(mat, "_Facet", 0.90f);
                    break;
                case SkillVfxCustomShaderKind.LavaWolfFireball:
                    TrySetFloat(mat, "_TailStretch", 0.0f);
                    TrySetFloat(mat, "_DisplaceAmp", 0.05f);
                    TrySetFloat(mat, "_Intensity", 2.00f);
                    TrySetFloat(mat, "_Alpha", 0.66f);
                    break;
                case SkillVfxCustomShaderKind.CosmicLaserBeamHDR:
                    TryBindTexture(mat, "_MainTex", VfxObjectPoolAndLibrary.GetTexture(VfxTextureKind.PierceStreak));
                    TryBindTexture(mat, "_NoiseTex", VfxObjectPoolAndLibrary.GetTexture(VfxTextureKind.LightningArc));
                    TrySetFloat(mat, "_BeamMode", 0.0f);
                    TrySetFloat(mat, "_UseMainTex", 0.68f);
                    break;
                case SkillVfxCustomShaderKind.HangarForgeHoloRing:
                    TryBindTexture(mat, "_BaseMap", LoadExtraTexture("Textures/VFX/SkillStages/stage_orbital_reticle_hud", VfxTextureKind.AnuCircle) ?? FieldRingTexture());
                    TrySetFloat(mat, "_Intensity", 1.60f);
                    TrySetFloat(mat, "_Alpha", 0.60f);
                    break;
                case SkillVfxCustomShaderKind.SobCoinRadiantAura:
                    TrySetFloat(mat, "_LayerKind", 0.0f);
                    TrySetFloat(mat, "_Intensity", 1.60f);
                    TrySetFloat(mat, "_Fade", 1.0f);
                    break;
                case SkillVfxCustomShaderKind.ToxicGroundMist:
                    TrySetFloat(mat, "_NoiseScale", 0.52f);
                    TrySetFloat(mat, "_Density", 0.72f);
                    TrySetFloat(mat, "_GlobalFade", 1.0f);
                    break;
            }
            _customMaterials[idx] = mat;
            return mat;
        }

        /// <summary>Shader dedicado de fitas energéticas AAA com feather vertical e teto de opacidade.</summary>
        public static Shader EnergyRibbonShader()
        {
            if (_energyRibbonShader == null)
            {
                Shader sh = Resources.Load<Shader>(EnergyRibbonShaderResource);
                if (sh == null || !sh.isSupported)
                {
                    Shader found = Shader.Find(EnergyRibbonShaderName);
                    if (found != null && found.isSupported) sh = found;
                    else if (sh == null) sh = found;
                }
                if (sh != null && !sh.isSupported) sh = null;
                _energyRibbonShader = sh ?? AdditiveParticleShader();
            }
            return _energyRibbonShader;
        }

        public static Material EnergyRibbonMaterial()
        {
            if (_energyRibbonMat != null) return _energyRibbonMat;
            var sh = EnergyRibbonShader();
            if (sh == null) return MaterialFor(null, additive: true);
            _energyRibbonMat = new Material(sh) { name = "SkillVfx_EnergyRibbonMat" };
            var slash = VfxObjectPoolAndLibrary.GetTexture(VfxTextureKind.SlashBrush);
            var noise = VfxObjectPoolAndLibrary.GetTexture(VfxTextureKind.FluidWisps);
            if (slash != null && _energyRibbonMat.HasProperty("_MainTex")) _energyRibbonMat.SetTexture("_MainTex", slash);
            if (noise != null && _energyRibbonMat.HasProperty("_NoiseTex")) _energyRibbonMat.SetTexture("_NoiseTex", noise);
            return _energyRibbonMat;
        }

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
                int id = Unity67IdCompat.LegacyInstanceId(tex);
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
            int tid = Unity67IdCompat.LegacyInstanceId(tex);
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
            VfxPool.Prewarm(PoolKeyFor("SkillArchetypeSporeCloud"), 2 * k, ps("SkillArchetypeSporeCloud"));
            VfxPool.Prewarm(PoolKeyFor("SkillArchetypeDroplets"), 2 * k, ps("SkillArchetypeDroplets"));
            VfxPool.Prewarm(PoolKeyFor("SkillArchetypePetals"), 2 * k, ps("SkillArchetypePetals"));
            VfxPool.Prewarm(PoolKeyFor("SkillArchetypeDebris"), 2 * k, ps("SkillArchetypeDebris"));
            VfxPool.Prewarm("hdr_sparks", 3 * k, ps("AAA_HdrSparks"));
            VfxPool.Prewarm("visceral_sparks", 3 * k, ps("VisceralHitSparks"));
            VfxPool.Prewarm("visceral_blood", 2 * k, ps("VisceralBloodBurst"));
            VfxPool.Prewarm(ProjectilePoolKey, 2 * k, BuildProjectileShell);
            VfxPool.Prewarm(GroundDecalPoolKey, 2 * k, () => new GameObject("SkillGroundDecal", typeof(SkillVfxGroundDecal)));
            VfxPool.Prewarm(ArchetypeMeshPoolKey, 3 * k, () => new GameObject("SkillArchetypeMesh", typeof(SkillVfxArchetypeMesh)));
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

        private static Vector3 SanitizeVec3(Vector3 v)
        {
            return new Vector3(
                (float.IsNaN(v.x) || float.IsInfinity(v.x)) ? 0f : v.x,
                (float.IsNaN(v.y) || float.IsInfinity(v.y)) ? 0f : v.y,
                (float.IsNaN(v.z) || float.IsInfinity(v.z)) ? 0f : v.z);
        }

        private static Color ResolveArchetypeAccent(SkillVfxArchetypeSpec spec, Color primary, Color secondary)
        {
            if (spec != null && SkillVfxArchetypeCatalog.TryParseHexRgb(spec.AccentHex, out float r, out float g, out float b))
                return new Color(r, g, b, 1f);
            return Color.Lerp(primary, secondary, 0.5f);
        }

        private static SkillVfxArchetypeMesh SpawnArchetypeMesh(in ArchetypeMeshConfig cfg)
        {
            if (!CanSpawn) return null;
            var pooled = VfxPool.Acquire(ArchetypeMeshPoolKey, () => new GameObject("SkillArchetypeMesh", typeof(SkillVfxArchetypeMesh)));
            var drv = pooled.GetComponent<SkillVfxArchetypeMesh>();
            if (drv == null) drv = pooled.gameObject.AddComponent<SkillVfxArchetypeMesh>();
            drv.Begin(in cfg);
            return drv;
        }

        /// <summary>
        /// Impacto AAA diferenciado por arquétipo (<see cref="SkillVfxArchetypeCatalog"/> — 24 silhuetas 3D distintas
        /// com malhas esculpidas do pool + shaders URP dedicados, zero cone invertido, altura controlada <= 3.6 m e
        /// transparência legível em combate).
        /// </summary>
        public static SkillVfxArchetype SpawnArchetypeImpact(
            string skillId,
            Vector3 casterPos,
            Vector3 targetPos,
            float groundY,
            Color primary,
            Color secondary,
            float scale,
            float radius,
            float intensity = 1f,
            ElementType element = ElementType.Physical)
        {
            var archetype = SkillVfxArchetypeCatalog.ResolveForSkill(skillId, element);
            if (!CanSpawn) return archetype;

            var spec = SkillVfxArchetypeCatalog.GetSpec(archetype);
            casterPos = SanitizeVec3(casterPos);
            targetPos = SanitizeVec3(targetPos);
            if (float.IsNaN(groundY) || float.IsInfinity(groundY)) groundY = 0f;
            if (float.IsNaN(scale) || float.IsInfinity(scale)) scale = 1.0f;
            if (float.IsNaN(radius) || float.IsInfinity(radius) || radius < 0f) radius = 0f;
            if (float.IsNaN(intensity) || float.IsInfinity(intensity)) intensity = 1.0f;

            float safeScale = Mathf.Clamp(scale, 0.65f, 1.55f);
            float k = Mathf.Clamp(intensity, 0.35f, 1.35f);
            float clampedRadius = SkillVfxArchetypeCatalog.ClampEffectRadiusMeters(
                archetype,
                radius > 0.05f ? radius : Mathf.Min(1.35f * safeScale, spec.MaxHorizontalRadiusMeters));
            float peakAlpha = SkillVfxArchetypeCatalog.ClampEffectAlpha(archetype, spec.MaxPeakAlpha);
            float peakEmission = SkillVfxArchetypeCatalog.ClampEmissionPower(archetype, spec.MaxEmissionPower * Mathf.Lerp(0.85f, 1.0f, (k - 0.35f)));
            Color accent = ResolveArchetypeAccent(spec, primary, secondary);
            bool allowSecondary = !VfxQuality.LowSpec;

            Vector3 groundPt = new Vector3(targetPos.x, groundY + 0.06f, targetPos.z);
            Vector3 flatDelta = new Vector3(targetPos.x - casterPos.x, 0f, targetPos.z - casterPos.z);
            Vector3 flatDir = flatDelta.sqrMagnitude > 0.0001f ? flatDelta.normalized : Vector3.forward;
            Quaternion flatRot = Quaternion.LookRotation(flatDir, Vector3.up);
            float rScale = Mathf.Clamp(clampedRadius / 1.20f, 0.55f, 2.45f);

            switch (archetype)
            {
                case SkillVfxArchetype.CrescentSlashArc:
                {
                    // 0. Arco cortante esculpido 3D (CrescentWave3D + SkillEnergyRibbon) + SlashArc interno + faíscas metálicas
                    SpawnArchetypeMesh(new ArchetypeMeshConfig
                    {
                        Archetype = archetype,
                        MeshKind = VfxMeshKind.CrescentWave3D,
                        CustomShader = SkillVfxCustomShaderKind.SkillEnergyRibbon,
                        FallbackShader = VfxShaderKind.ErosionSlash,
                        StartPos = targetPos + Vector3.up * 0.12f,
                        EndPos = targetPos + flatDir * (0.45f * safeScale) + Vector3.up * 0.12f,
                        BaseRotation = flatRot * Quaternion.Euler(0f, -24f, 12f),
                        SpinDegPerSec = new Vector3(0f, 195f, 0f),
                        StartScale = new Vector3(0.65f * safeScale, 0.80f * safeScale, 0.65f * safeScale),
                        MidScale = new Vector3(1.05f * safeScale, 1.00f * safeScale, 1.05f * safeScale),
                        EndScale = new Vector3(1.22f * safeScale, 0.60f * safeScale, 1.18f * safeScale),
                        Primary = primary, Secondary = secondary, Accent = accent,
                        Duration = 0.34f, PeakAlpha = peakAlpha, EmissionPower = peakEmission
                    });
                    if (allowSecondary)
                    {
                        SpawnArchetypeMesh(new ArchetypeMeshConfig
                        {
                            Archetype = archetype,
                            MeshKind = VfxMeshKind.SlashArc,
                            CustomShader = SkillVfxCustomShaderKind.None,
                            FallbackShader = VfxShaderKind.ErosionSlash,
                            StartPos = targetPos + Vector3.up * 0.14f,
                            EndPos = targetPos + flatDir * 0.25f + Vector3.up * 0.14f,
                            BaseRotation = flatRot * Quaternion.Euler(0f, 18f, -14f),
                            SpinDegPerSec = new Vector3(0f, -140f, 0f),
                            StartScale = Vector3.one * (0.72f * safeScale),
                            MidScale = Vector3.one * (1.08f * safeScale),
                            EndScale = Vector3.one * (1.20f * safeScale),
                            Primary = accent, Secondary = primary, Accent = secondary,
                            Duration = 0.28f, PeakAlpha = peakAlpha * 0.85f, EmissionPower = peakEmission
                        });
                    }
                    CastFlash(targetPos, primary, safeScale * 0.65f * k);
                    GroundShockwave(groundPt, Mathf.Min(clampedRadius, 1.25f * safeScale), primary, secondary, 0.28f);
                    var sparks = VfxObjectPoolAndLibrary.SpawnHdrSparkBurst(null, targetPos, Hdr(secondary, 1.55f), Mathf.RoundToInt(spec.BurstParticleCount * k), 5.6f * safeScale, 0.14f);
                    if (sparks != null) sparks.transform.position = targetPos;
                    break;
                }

                case SkillVfxArchetype.ToxicSporeCloud:
                {
                    // 1. Nuvem baixa orgânica rente ao chão (<= 1.6 m, alpha <= 0.44) — RuneCastCircle3D + ToxicGroundMist (ZERO funil!)
                    SpawnArchetypeMesh(new ArchetypeMeshConfig
                    {
                        Archetype = archetype,
                        MeshKind = VfxMeshKind.RuneCastCircle3D,
                        CustomShader = SkillVfxCustomShaderKind.ToxicGroundMist,
                        FallbackShader = VfxShaderKind.GroundRuneDecal,
                        StartPos = groundPt + Vector3.up * 0.10f,
                        EndPos = groundPt + Vector3.up * 0.24f,
                        BaseRotation = Quaternion.identity,
                        SpinDegPerSec = new Vector3(0f, 22f, 0f),
                        StartScale = new Vector3(0.45f * rScale, 0.65f, 0.45f * rScale),
                        MidScale = new Vector3(0.96f * rScale, 0.90f, 0.96f * rScale),
                        EndScale = new Vector3(1.10f * rScale, 0.55f, 1.10f * rScale),
                        Primary = primary, Secondary = secondary, Accent = accent,
                        Duration = 0.95f, PeakAlpha = Mathf.Min(0.44f, peakAlpha), EmissionPower = peakEmission
                    });
                    if (allowSecondary)
                    {
                        SpawnArchetypeMesh(new ArchetypeMeshConfig
                        {
                            Archetype = archetype,
                            MeshKind = VfxMeshKind.GroundDisc,
                            CustomShader = SkillVfxCustomShaderKind.SkillGroundDynamicLayer,
                            FallbackShader = VfxShaderKind.GroundRuneDecal,
                            StartPos = groundPt + Vector3.up * 0.34f,
                            EndPos = groundPt + Vector3.up * 0.48f,
                            BaseRotation = Quaternion.identity,
                            SpinDegPerSec = new Vector3(0f, -18f, 0f),
                            StartScale = new Vector3(0.55f * rScale, 0.20f, 0.55f * rScale),
                            MidScale = new Vector3(0.88f * rScale, 0.22f, 0.88f * rScale),
                            EndScale = new Vector3(1.02f * rScale, 0.16f, 1.02f * rScale),
                            Primary = secondary, Secondary = primary, Accent = accent,
                            Duration = 0.82f, PeakAlpha = Mathf.Min(0.40f, peakAlpha), EmissionPower = peakEmission * 0.85f,
                            OverrideMainTex = LoadExtraTexture("Textures/VFX/SkillStages/stage_ground_bio_spore_pool", VfxTextureKind.SmokeDissolve)
                        });
                    }
                    var decal = AcquireGroundDecal(groundPt, clampedRadius);
                    decal.Begin(VfxShaderKind.GroundRuneDecal, VfxObjectPoolAndLibrary.GetTexture(VfxTextureKind.SmokeDissolve),
                        new Color(primary.r, primary.g, primary.b, 0.44f), secondary, clampedRadius, 0.85f, false);
                    SpawnArchetypeMicroBurst("SkillArchetypeSporeCloud", groundPt + Vector3.up * 0.25f,
                        new Color(primary.r, primary.g, primary.b, 0.44f), 4, 0.42f * safeScale, 0.70f, 1.25f,
                        0.95f, Mathf.RoundToInt(spec.BurstParticleCount * k), -0.16f, clampedRadius * 0.62f, ParticleSystemRenderMode.Billboard);
                    SpawnArchetypeMicroBurst("SkillArchetypeDroplets", groundPt + Vector3.up * 0.18f,
                        new Color(secondary.r, secondary.g, secondary.b, 0.44f), 0, 0.14f * safeScale, 0.45f, 0.85f,
                        1.20f, Mathf.RoundToInt(10 * k), -0.22f, clampedRadius * 0.48f, ParticleSystemRenderMode.Billboard);
                    break;
                }

                case SkillVfxArchetype.EntropyRiftPulse:
                {
                    // 2. Núcleo de fenda entrópica implosionando (VoidSingularityOrb + MagneticSpacetimeDistortion) + ShardSpike
                    SpawnArchetypeMesh(new ArchetypeMeshConfig
                    {
                        Archetype = archetype,
                        MeshKind = VfxMeshKind.VoidSingularityOrb,
                        CustomShader = SkillVfxCustomShaderKind.MagneticSpacetimeDistortion,
                        FallbackShader = VfxShaderKind.RealityDistortionWave,
                        StartPos = targetPos,
                        EndPos = targetPos,
                        BaseRotation = Quaternion.Euler(14f, 0f, -10f),
                        SpinDegPerSec = new Vector3(0f, 150f, 35f),
                        StartScale = Vector3.one * (1.05f * safeScale),
                        MidScale = Vector3.one * (0.72f * safeScale),
                        EndScale = Vector3.one * (0.18f * safeScale),
                        Primary = primary, Secondary = secondary, Accent = accent,
                        Duration = 0.56f, PeakAlpha = peakAlpha, EmissionPower = peakEmission
                    });
                    if (allowSecondary)
                    {
                        for (int sIdx = 0; sIdx < 2; sIdx++)
                        {
                            float ang = sIdx * 180f + 35f;
                            Vector3 off = Quaternion.Euler(0f, ang, 0f) * Vector3.forward * (clampedRadius * 0.65f);
                            SpawnArchetypeMesh(new ArchetypeMeshConfig
                            {
                                Archetype = archetype,
                                MeshKind = VfxMeshKind.ShardSpike,
                                CustomShader = SkillVfxCustomShaderKind.None,
                                FallbackShader = VfxShaderKind.ErosionSlash,
                                StartPos = targetPos + off,
                                EndPos = targetPos,
                                BaseRotation = Quaternion.LookRotation(-off.normalized, Vector3.up),
                                SpinDegPerSec = new Vector3(0f, 0f, 220f),
                                StartScale = new Vector3(0.32f * safeScale, 0.65f * safeScale, 0.32f * safeScale),
                                MidScale = new Vector3(0.28f * safeScale, 0.55f * safeScale, 0.28f * safeScale),
                                EndScale = Vector3.one * 0.08f,
                                Primary = secondary, Secondary = accent, Accent = primary,
                                Duration = 0.44f, PeakAlpha = peakAlpha * 0.90f, EmissionPower = peakEmission,
                                OverrideMainTex = VfxObjectPoolAndLibrary.GetTexture(VfxTextureKind.PierceStreak)
                            });
                        }
                    }
                    var decal = AcquireGroundDecal(groundPt, clampedRadius);
                    decal.Begin(VfxShaderKind.GroundRuneDecal, VfxObjectPoolAndLibrary.GetTexture(VfxTextureKind.ShatterRing),
                        new Color(primary.r, primary.g, primary.b, 0.56f), secondary, clampedRadius, 0.55f, false);
                    GroundShockwave(groundPt + Vector3.up * 0.08f, clampedRadius * 0.85f, secondary, primary, 0.36f);
                    SpawnArchetypeMicroBurst("SkillArchetypeDebris", targetPos, Hdr(primary, 1.45f), 2, 0.18f * safeScale, 0.30f, 0.58f,
                        2.8f * safeScale, Mathf.RoundToInt(spec.BurstParticleCount * k), -0.05f, 0.45f, ParticleSystemRenderMode.Billboard);
                    break;
                }

                case SkillVfxArchetype.SpectralBladeFlurry:
                {
                    // 3. Rajada de lâminas espectrais cruzadas (CrescentWave3D + SlashDoubleCross + SkillEnergyRibbon)
                    SpawnArchetypeMesh(new ArchetypeMeshConfig
                    {
                        Archetype = archetype,
                        MeshKind = VfxMeshKind.CrescentWave3D,
                        CustomShader = SkillVfxCustomShaderKind.SkillEnergyRibbon,
                        FallbackShader = VfxShaderKind.ErosionSlash,
                        StartPos = targetPos + Vector3.up * 0.15f,
                        EndPos = targetPos + flatDir * (0.40f * safeScale) + Vector3.up * 0.15f,
                        BaseRotation = flatRot * Quaternion.Euler(28f, -18f, 38f),
                        SpinDegPerSec = new Vector3(0f, 260f, 0f),
                        StartScale = new Vector3(0.68f * safeScale, 0.85f * safeScale, 0.68f * safeScale),
                        MidScale = new Vector3(0.98f * safeScale, 1.00f * safeScale, 0.98f * safeScale),
                        EndScale = new Vector3(1.12f * safeScale, 0.55f * safeScale, 1.10f * safeScale),
                        Primary = primary, Secondary = secondary, Accent = accent,
                        Duration = 0.36f, PeakAlpha = peakAlpha, EmissionPower = peakEmission
                    });
                    if (allowSecondary)
                    {
                        SpawnArchetypeMesh(new ArchetypeMeshConfig
                        {
                            Archetype = archetype,
                            MeshKind = VfxMeshKind.SlashDoubleCross,
                            CustomShader = SkillVfxCustomShaderKind.None,
                            FallbackShader = VfxShaderKind.ErosionSlash,
                            StartPos = targetPos + Vector3.up * 0.12f,
                            EndPos = targetPos + Vector3.up * 0.18f,
                            BaseRotation = flatRot * Quaternion.Euler(-22f, 25f, -32f),
                            SpinDegPerSec = new Vector3(0f, -210f, 0f),
                            StartScale = Vector3.one * (0.72f * safeScale),
                            MidScale = Vector3.one * (1.12f * safeScale),
                            EndScale = Vector3.one * (1.25f * safeScale),
                            Primary = secondary, Secondary = accent, Accent = primary,
                            Duration = 0.32f, PeakAlpha = peakAlpha * 0.92f, EmissionPower = peakEmission
                        });
                    }
                    CastFlash(targetPos + Vector3.up * 0.15f, primary, safeScale * 0.72f * k);
                    CastFlash(targetPos - Vector3.up * 0.12f, secondary, safeScale * 0.56f * k);
                    SpawnArchetypeMicroBurst("SkillArchetypeDebris", targetPos, Hdr(secondary, 1.55f), 1, 0.15f * safeScale, 0.22f, 0.42f,
                        4.8f * safeScale, Mathf.RoundToInt(spec.BurstParticleCount * k), 0.12f, 0.35f, ParticleSystemRenderMode.Stretch);
                    break;
                }

                case SkillVfxArchetype.AlchemicalCapsuleBurst:
                {
                    // 4. Frasco alquímico 3D esculpido (AlchemicalVial + RefractionOrb) + runa no solo + respingos líquidos
                    SpawnArchetypeMesh(new ArchetypeMeshConfig
                    {
                        Archetype = archetype,
                        MeshKind = VfxMeshKind.AlchemicalVial,
                        CustomShader = SkillVfxCustomShaderKind.None,
                        FallbackShader = VfxShaderKind.RefractionOrb,
                        StartPos = targetPos + Vector3.up * 0.45f,
                        EndPos = groundPt + Vector3.up * 0.32f,
                        BaseRotation = Quaternion.Euler(18f, 0f, -24f),
                        SpinDegPerSec = new Vector3(140f, 240f, 95f),
                        StartScale = Vector3.one * (0.90f * safeScale),
                        MidScale = Vector3.one * (1.18f * safeScale),
                        EndScale = Vector3.one * (0.15f * safeScale),
                        Primary = primary, Secondary = secondary, Accent = accent,
                        Duration = 0.46f, PeakAlpha = peakAlpha, EmissionPower = peakEmission
                    });
                    if (allowSecondary)
                    {
                        SpawnArchetypeMesh(new ArchetypeMeshConfig
                        {
                            Archetype = archetype,
                            MeshKind = VfxMeshKind.RuneCastCircle3D,
                            CustomShader = SkillVfxCustomShaderKind.SkillGroundDynamicLayer,
                            FallbackShader = VfxShaderKind.GroundRuneDecal,
                            StartPos = groundPt + Vector3.up * 0.04f,
                            EndPos = groundPt + Vector3.up * 0.05f,
                            BaseRotation = Quaternion.identity,
                            SpinDegPerSec = new Vector3(0f, 52f, 0f),
                            StartScale = new Vector3(0.45f * rScale, 0.8f, 0.45f * rScale),
                            MidScale = new Vector3(0.85f * rScale, 1.0f, 0.85f * rScale),
                            EndScale = new Vector3(0.95f * rScale, 0.6f, 0.95f * rScale),
                            Primary = primary, Secondary = secondary, Accent = accent,
                            Duration = 0.70f, PeakAlpha = peakAlpha * 0.88f, EmissionPower = peakEmission,
                            OverrideMainTex = VfxObjectPoolAndLibrary.GetTexture(VfxTextureKind.CausticsFine)
                        });
                    }
                    var decal = AcquireGroundDecal(groundPt, clampedRadius * 0.90f);
                    decal.Begin(VfxShaderKind.GroundRuneDecal, VfxObjectPoolAndLibrary.GetTexture(VfxTextureKind.CausticsFine),
                        new Color(primary.r, primary.g, primary.b, 0.52f), secondary, clampedRadius * 0.90f, 0.72f, false);
                    SpawnArchetypeMicroBurst("SkillArchetypeDroplets", targetPos, Hdr(primary, 1.35f), 0, 0.16f * safeScale, 0.35f, 0.68f,
                        3.4f * safeScale, Mathf.RoundToInt(spec.BurstParticleCount * k), 1.15f, 0.25f, ParticleSystemRenderMode.Billboard);
                    SpawnArchetypeMicroBurst("SkillArchetypeSporeCloud", groundPt + Vector3.up * 0.20f,
                        new Color(secondary.r, secondary.g, secondary.b, 0.42f), 4, 0.32f * safeScale, 0.45f, 0.78f,
                        1.4f, Mathf.RoundToInt(10 * k), -0.10f, clampedRadius * 0.45f, ParticleSystemRenderMode.Billboard);
                    break;
                }

                case SkillVfxArchetype.SolarLanceBeam:
                {
                    // 5. Lança solar focalizada (<= 3.50 m): RuneCastCircle3D + SobCoinRadiantAura + BeamTube vertical (CosmicLaserBeamHDR)
                    float lanceH = Mathf.Min(3.45f, spec.MaxHeightMeters);
                    SpawnArchetypeMesh(new ArchetypeMeshConfig
                    {
                        Archetype = archetype,
                        MeshKind = VfxMeshKind.RuneCastCircle3D,
                        CustomShader = SkillVfxCustomShaderKind.SobCoinRadiantAura,
                        FallbackShader = VfxShaderKind.GroundRuneDecal,
                        StartPos = groundPt + Vector3.up * 0.05f,
                        EndPos = groundPt + Vector3.up * 0.08f,
                        BaseRotation = Quaternion.identity,
                        SpinDegPerSec = new Vector3(0f, 85f, 0f),
                        StartScale = new Vector3(0.45f * rScale, 0.9f, 0.45f * rScale),
                        MidScale = new Vector3(0.95f * rScale, 1.0f, 0.95f * rScale),
                        EndScale = new Vector3(1.08f * rScale, 0.6f, 1.08f * rScale),
                        Primary = primary, Secondary = secondary, Accent = accent,
                        Duration = 0.56f, PeakAlpha = peakAlpha, EmissionPower = peakEmission,
                        ParamA = 0.0f
                    });
                    if (allowSecondary)
                    {
                        SpawnArchetypeMesh(new ArchetypeMeshConfig
                        {
                            Archetype = archetype,
                            MeshKind = VfxMeshKind.BeamTube,
                            CustomShader = SkillVfxCustomShaderKind.CosmicLaserBeamHDR,
                            FallbackShader = VfxShaderKind.ErosionSlash,
                            StartPos = new Vector3(targetPos.x, groundY + lanceH, targetPos.z),
                            EndPos = new Vector3(targetPos.x, groundY + lanceH, targetPos.z),
                            BaseRotation = Quaternion.LookRotation(Vector3.down, Vector3.forward),
                            SpinDegPerSec = new Vector3(0f, 0f, 180f),
                            StartScale = new Vector3(0.32f * safeScale, 0.32f * safeScale, lanceH),
                            MidScale = new Vector3(0.48f * safeScale, 0.48f * safeScale, lanceH),
                            EndScale = new Vector3(0.05f, 0.05f, lanceH),
                            Primary = primary, Secondary = secondary, Accent = accent,
                            Duration = 0.42f, PeakAlpha = peakAlpha, EmissionPower = peakEmission,
                            ParamA = 0.0f
                        });
                    }
                    Vector3 skyTop = new Vector3(targetPos.x, groundY + lanceH, targetPos.z);
                    ChainArc(skyTop, groundPt + Vector3.up * 0.15f, primary, 0.24f);
                    GroundShockwave(groundPt, clampedRadius, primary, secondary, 0.36f);
                    SpawnArchetypeMicroBurst("SkillArchetypePetals", targetPos, Hdr(secondary, 1.50f), 2, 0.16f * safeScale, 0.35f, 0.65f,
                        2.6f * safeScale, Mathf.RoundToInt(spec.BurstParticleCount * k), -0.25f, 0.35f, ParticleSystemRenderMode.Billboard);
                    break;
                }

                case SkillVfxArchetype.SeismicGroundFissure:
                {
                    // 6. Fissura sísmica + rochas facetadas 3D (MeteorRockFaceted) + rachadura dinâmica no solo
                    SpawnArchetypeMesh(new ArchetypeMeshConfig
                    {
                        Archetype = archetype,
                        MeshKind = VfxMeshKind.MeteorRockFaceted,
                        CustomShader = SkillVfxCustomShaderKind.None,
                        FallbackShader = VfxShaderKind.EnergyFresnel,
                        StartPos = groundPt + Vector3.up * 0.12f,
                        EndPos = groundPt + Vector3.up * (1.25f * safeScale),
                        BaseRotation = Quaternion.Euler(15f, 35f, -12f),
                        SpinDegPerSec = new Vector3(110f, 165f, -80f),
                        StartScale = Vector3.one * (0.45f * safeScale),
                        MidScale = Vector3.one * (0.78f * safeScale),
                        EndScale = Vector3.one * (0.28f * safeScale),
                        Primary = primary, Secondary = secondary, Accent = accent,
                        Duration = 0.62f, PeakAlpha = peakAlpha, EmissionPower = peakEmission
                    });
                    if (allowSecondary)
                    {
                        SpawnArchetypeMesh(new ArchetypeMeshConfig
                        {
                            Archetype = archetype,
                            MeshKind = VfxMeshKind.GroundDisc,
                            CustomShader = SkillVfxCustomShaderKind.SkillGroundDynamicLayer,
                            FallbackShader = VfxShaderKind.GroundRuneDecal,
                            StartPos = groundPt + Vector3.up * 0.04f,
                            EndPos = groundPt + Vector3.up * 0.04f,
                            BaseRotation = Quaternion.identity,
                            SpinDegPerSec = Vector3.zero,
                            StartScale = new Vector3(0.55f * rScale, 0.5f, 0.55f * rScale),
                            MidScale = new Vector3(1.05f * rScale, 0.5f, 1.05f * rScale),
                            EndScale = new Vector3(1.12f * rScale, 0.5f, 1.12f * rScale),
                            Primary = primary, Secondary = secondary, Accent = accent,
                            Duration = 0.84f, PeakAlpha = peakAlpha, EmissionPower = peakEmission,
                            OverrideMainTex = LoadExtraTexture("Textures/VFX/SkillStages/stage_ground_magma_fissure", VfxTextureKind.GroundCrack)
                        });
                    }
                    var decal = AcquireGroundDecal(groundPt, clampedRadius);
                    decal.Begin(VfxShaderKind.GroundRuneDecal, VfxObjectPoolAndLibrary.GetTexture(VfxTextureKind.GroundCrack),
                        new Color(primary.r, primary.g, primary.b, 0.66f), secondary, clampedRadius, 0.85f, false);
                    GroundShockwave(groundPt + Vector3.up * 0.04f, clampedRadius, primary, secondary, 0.38f);
                    SpawnArchetypeMicroBurst("SkillArchetypeDebris", groundPt + Vector3.up * 0.18f, Hdr(secondary, 1.35f), 1, 0.18f * safeScale, 0.40f, 0.75f,
                        4.2f * safeScale, Mathf.RoundToInt(spec.BurstParticleCount * k), 1.55f, clampedRadius * 0.45f, ParticleSystemRenderMode.Stretch);
                    break;
                }

                case SkillVfxArchetype.PlasmaArcLightning:
                {
                    // 7. Raio 3D ramificado (ChainLightningRibbon Z∈[0,1] + FractalLightningArc) + ShockwaveTorus
                    Vector3 from = casterPos + Vector3.up * 1.05f;
                    Vector3 boltVec = targetPos - from;
                    float fullDist = boltVec.magnitude;
                    Vector3 boltDir = fullDist > 0.05f ? (boltVec / fullDist) : flatDir;
                    float segLen = Mathf.Clamp(fullDist > 0.05f ? fullDist : 2.1f * safeScale, 0.65f, Mathf.Min(3.2f, clampedRadius * 1.75f));
                    Vector3 segStart = targetPos - boltDir * segLen;
                    SpawnArchetypeMesh(new ArchetypeMeshConfig
                    {
                        Archetype = archetype,
                        MeshKind = VfxMeshKind.ChainLightningRibbon,
                        CustomShader = SkillVfxCustomShaderKind.None,
                        FallbackShader = VfxShaderKind.FractalLightningArc,
                        StartPos = segStart,
                        EndPos = segStart,
                        BaseRotation = Quaternion.LookRotation(boltDir, Vector3.up),
                        SpinDegPerSec = new Vector3(0f, 0f, 360f),
                        StartScale = new Vector3(0.85f * safeScale, 0.85f * safeScale, segLen),
                        MidScale = new Vector3(1.15f * safeScale, 1.15f * safeScale, segLen),
                        EndScale = new Vector3(0.30f * safeScale, 0.30f * safeScale, segLen),
                        Primary = primary, Secondary = secondary, Accent = accent,
                        Duration = 0.32f, PeakAlpha = peakAlpha, EmissionPower = peakEmission
                    });
                    if (allowSecondary)
                    {
                        SpawnArchetypeMesh(new ArchetypeMeshConfig
                        {
                            Archetype = archetype,
                            MeshKind = VfxMeshKind.ShockwaveTorus,
                            CustomShader = SkillVfxCustomShaderKind.None,
                            FallbackShader = VfxShaderKind.ShockwaveRing,
                            StartPos = groundPt + Vector3.up * 0.16f,
                            EndPos = groundPt + Vector3.up * 0.22f,
                            BaseRotation = Quaternion.identity,
                            SpinDegPerSec = new Vector3(0f, 180f, 0f),
                            StartScale = new Vector3(0.35f * rScale, 0.45f, 0.35f * rScale),
                            MidScale = new Vector3(0.95f * rScale, 0.45f, 0.95f * rScale),
                            EndScale = new Vector3(1.22f * rScale, 0.25f, 1.22f * rScale),
                            Primary = secondary, Secondary = primary, Accent = accent,
                            Duration = 0.34f, PeakAlpha = peakAlpha * 0.85f, EmissionPower = peakEmission
                        });
                    }
                    if (fullDist > 0.5f)
                        ChainArc(from, targetPos, primary, 0.22f);
                    GroundShockwave(groundPt, Mathf.Min(clampedRadius, 1.4f * safeScale), primary, secondary, 0.30f);
                    var sparks = VfxObjectPoolAndLibrary.SpawnHdrSparkBurst(null, targetPos, Hdr(primary, 1.65f), Mathf.RoundToInt(spec.BurstParticleCount * k), 6.2f * safeScale, 0.15f);
                    if (sparks != null) sparks.transform.position = targetPos;
                    break;
                }

                case SkillVfxArchetype.ChronoAstrolabeRing:
                {
                    // 8. Astrolábio temporal (RuneCastCircle3D + TemporalGravityDistortion + ChronoRings)
                    SpawnArchetypeMesh(new ArchetypeMeshConfig
                    {
                        Archetype = archetype,
                        MeshKind = VfxMeshKind.RuneCastCircle3D,
                        CustomShader = SkillVfxCustomShaderKind.TemporalGravityDistortion,
                        FallbackShader = VfxShaderKind.RealityDistortionWave,
                        StartPos = groundPt + Vector3.up * 0.10f,
                        EndPos = groundPt + Vector3.up * 0.16f,
                        BaseRotation = Quaternion.identity,
                        SpinDegPerSec = new Vector3(0f, -68f, 0f),
                        StartScale = new Vector3(0.55f * rScale, 0.90f, 0.55f * rScale),
                        MidScale = new Vector3(0.98f * rScale, 1.00f, 0.98f * rScale),
                        EndScale = new Vector3(1.06f * rScale, 0.70f, 1.06f * rScale),
                        Primary = primary, Secondary = secondary, Accent = accent,
                        Duration = 0.78f, PeakAlpha = peakAlpha, EmissionPower = peakEmission,
                        ParamA = 0.0f, ParamB = -1.0f
                    });
                    if (allowSecondary)
                    {
                        SpawnArchetypeMesh(new ArchetypeMeshConfig
                        {
                            Archetype = archetype,
                            MeshKind = VfxMeshKind.ChronoRings,
                            CustomShader = SkillVfxCustomShaderKind.None,
                            FallbackShader = VfxShaderKind.EnergyFresnel,
                            StartPos = groundPt + Vector3.up * 0.55f,
                            EndPos = groundPt + Vector3.up * 0.65f,
                            BaseRotation = Quaternion.Euler(8f, 0f, 0f),
                            SpinDegPerSec = new Vector3(0f, 145f, 0f),
                            StartScale = Vector3.one * (0.62f * safeScale),
                            MidScale = Vector3.one * (1.02f * safeScale),
                            EndScale = Vector3.one * (1.12f * safeScale),
                            Primary = secondary, Secondary = primary, Accent = accent,
                            Duration = 0.72f, PeakAlpha = peakAlpha, EmissionPower = peakEmission
                        });
                    }
                    var decal = AcquireGroundDecal(groundPt, clampedRadius);
                    decal.Begin(VfxShaderKind.GroundRuneDecal, VfxObjectPoolAndLibrary.GetTexture(VfxTextureKind.QuantumClock),
                        new Color(primary.r, primary.g, primary.b, 0.52f), secondary, clampedRadius, 0.78f, false);
                    SpawnArchetypeMicroBurst("SkillArchetypePetals", targetPos, Hdr(secondary, 1.35f), 2, 0.15f * safeScale, 0.45f, 0.85f,
                        1.5f * safeScale, Mathf.RoundToInt(spec.BurstParticleCount * k), -0.08f, clampedRadius * 0.45f, ParticleSystemRenderMode.Billboard);
                    break;
                }

                case SkillVfxArchetype.PsionicMindWave:
                {
                    // 9. Onda psíquica concêntrica (RefractivePrismMonolith + RefractionOrb + ShockwaveTorus + RealityDistortionWave)
                    SpawnArchetypeMesh(new ArchetypeMeshConfig
                    {
                        Archetype = archetype,
                        MeshKind = VfxMeshKind.RefractivePrismMonolith,
                        CustomShader = SkillVfxCustomShaderKind.None,
                        FallbackShader = VfxShaderKind.RefractionOrb,
                        StartPos = targetPos + Vector3.up * 0.25f,
                        EndPos = targetPos + Vector3.up * 0.48f,
                        BaseRotation = Quaternion.Euler(0f, 20f, 8f),
                        SpinDegPerSec = new Vector3(0f, 165f, 0f),
                        StartScale = Vector3.one * (0.48f * safeScale),
                        MidScale = Vector3.one * (0.78f * safeScale),
                        EndScale = Vector3.one * (0.20f * safeScale),
                        Primary = primary, Secondary = secondary, Accent = accent,
                        Duration = 0.54f, PeakAlpha = peakAlpha, EmissionPower = peakEmission
                    });
                    if (allowSecondary)
                    {
                        SpawnArchetypeMesh(new ArchetypeMeshConfig
                        {
                            Archetype = archetype,
                            MeshKind = VfxMeshKind.ShockwaveTorus,
                            CustomShader = SkillVfxCustomShaderKind.None,
                            FallbackShader = VfxShaderKind.ShockwaveRing,
                            StartPos = groundPt + Vector3.up * 0.55f,
                            EndPos = groundPt + Vector3.up * 0.82f,
                            BaseRotation = Quaternion.identity,
                            SpinDegPerSec = new Vector3(0f, -120f, 0f),
                            StartScale = new Vector3(0.32f * rScale, 0.40f, 0.32f * rScale),
                            MidScale = new Vector3(0.95f * rScale, 0.40f, 0.95f * rScale),
                            EndScale = new Vector3(1.20f * rScale, 0.25f, 1.20f * rScale),
                            Primary = secondary, Secondary = primary, Accent = accent,
                            Duration = 0.46f, PeakAlpha = peakAlpha, EmissionPower = peakEmission
                        });
                        SpawnArchetypeMesh(new ArchetypeMeshConfig
                        {
                            Archetype = archetype,
                            MeshKind = VfxMeshKind.RuneCastCircle3D,
                            CustomShader = SkillVfxCustomShaderKind.None,
                            FallbackShader = VfxShaderKind.RealityDistortionWave,
                            StartPos = groundPt + Vector3.up * 0.08f,
                            EndPos = groundPt + Vector3.up * 0.12f,
                            BaseRotation = Quaternion.identity,
                            SpinDegPerSec = new Vector3(0f, 45f, 0f),
                            StartScale = new Vector3(0.40f * rScale, 0.80f, 0.40f * rScale),
                            MidScale = new Vector3(0.95f * rScale, 0.90f, 0.95f * rScale),
                            EndScale = new Vector3(1.12f * rScale, 0.60f, 1.12f * rScale),
                            Primary = primary, Secondary = secondary, Accent = accent,
                            Duration = 0.50f, PeakAlpha = peakAlpha, EmissionPower = peakEmission
                        });
                    }
                    GroundShockwave(groundPt + Vector3.up * 0.35f, clampedRadius * 0.90f, primary, secondary, 0.38f);
                    GroundShockwave(groundPt + Vector3.up * 0.80f, clampedRadius * 0.65f, secondary, primary, 0.44f);
                    SpawnArchetypeMicroBurst("SkillArchetypePetals", targetPos, Hdr(primary, 1.35f), 0, 0.15f * safeScale, 0.35f, 0.65f,
                        2.4f * safeScale, Mathf.RoundToInt(spec.BurstParticleCount * k), -0.04f, 0.40f, ParticleSystemRenderMode.Billboard);
                    break;
                }

                case SkillVfxArchetype.OrbitalStrikeReticle:
                {
                    // 10. Retículo orbital (RuneCastCircle3D + HangarForgeHoloRing) + feixe vertical + ChainLightningRibbon
                    float beamH = Mathf.Min(3.50f, spec.MaxHeightMeters);
                    SpawnArchetypeMesh(new ArchetypeMeshConfig
                    {
                        Archetype = archetype,
                        MeshKind = VfxMeshKind.RuneCastCircle3D,
                        CustomShader = SkillVfxCustomShaderKind.HangarForgeHoloRing,
                        FallbackShader = VfxShaderKind.TacticalGroundField,
                        StartPos = groundPt + Vector3.up * 0.06f,
                        EndPos = groundPt + Vector3.up * 0.08f,
                        BaseRotation = Quaternion.identity,
                        SpinDegPerSec = new Vector3(0f, 110f, 0f),
                        StartScale = new Vector3(0.60f * rScale, 1.0f, 0.60f * rScale),
                        MidScale = new Vector3(1.06f * rScale, 1.0f, 1.06f * rScale),
                        EndScale = new Vector3(1.12f * rScale, 0.6f, 1.12f * rScale),
                        Primary = primary, Secondary = secondary, Accent = accent,
                        Duration = 0.60f, PeakAlpha = peakAlpha, EmissionPower = peakEmission,
                        OverrideMainTex = LoadExtraTexture("Textures/VFX/SkillStages/stage_orbital_reticle_hud", VfxTextureKind.AnuCircle)
                    });
                    if (allowSecondary)
                    {
                        SpawnArchetypeMesh(new ArchetypeMeshConfig
                        {
                            Archetype = archetype,
                            MeshKind = VfxMeshKind.BeamTube,
                            CustomShader = SkillVfxCustomShaderKind.CosmicLaserBeamHDR,
                            FallbackShader = VfxShaderKind.ErosionSlash,
                            StartPos = new Vector3(targetPos.x, groundY + beamH, targetPos.z),
                            EndPos = new Vector3(targetPos.x, groundY + beamH, targetPos.z),
                            BaseRotation = Quaternion.LookRotation(Vector3.down, Vector3.forward),
                            SpinDegPerSec = new Vector3(0f, 0f, 240f),
                            StartScale = new Vector3(0.38f * safeScale, 0.38f * safeScale, beamH),
                            MidScale = new Vector3(0.54f * safeScale, 0.54f * safeScale, beamH),
                            EndScale = new Vector3(0.05f, 0.05f, beamH),
                            Primary = secondary, Secondary = primary, Accent = accent,
                            Duration = 0.42f, PeakAlpha = peakAlpha, EmissionPower = peakEmission,
                            ParamA = 0.0f
                        });
                        SpawnArchetypeMesh(new ArchetypeMeshConfig
                        {
                            Archetype = archetype,
                            MeshKind = VfxMeshKind.ChainLightningRibbon,
                            CustomShader = SkillVfxCustomShaderKind.None,
                            FallbackShader = VfxShaderKind.FractalLightningArc,
                            StartPos = new Vector3(targetPos.x, groundY + Mathf.Min(3.2f, beamH), targetPos.z),
                            EndPos = new Vector3(targetPos.x, groundY + Mathf.Min(3.2f, beamH), targetPos.z),
                            BaseRotation = Quaternion.LookRotation(Vector3.down, Vector3.forward),
                            SpinDegPerSec = new Vector3(0f, 0f, -300f),
                            StartScale = new Vector3(0.75f * safeScale, 0.75f * safeScale, Mathf.Min(3.1f, beamH)),
                            MidScale = new Vector3(0.95f * safeScale, 0.95f * safeScale, Mathf.Min(3.1f, beamH)),
                            EndScale = new Vector3(0.20f, 0.20f, Mathf.Min(3.1f, beamH)),
                            Primary = primary, Secondary = accent, Accent = secondary,
                            Duration = 0.34f, PeakAlpha = peakAlpha, EmissionPower = peakEmission
                        });
                    }
                    var decal = AcquireGroundDecal(groundPt, clampedRadius);
                    decal.Begin(VfxShaderKind.TacticalGroundField, FieldRingTexture(),
                        new Color(primary.r, primary.g, primary.b, 0.62f), secondary, clampedRadius, 0.52f, false);
                    Vector3 skyTop = new Vector3(targetPos.x, groundY + beamH, targetPos.z);
                    ChainArc(skyTop, groundPt + Vector3.up * 0.12f, secondary, 0.22f);
                    GroundShockwave(groundPt + Vector3.up * 0.05f, clampedRadius, secondary, primary, 0.38f);
                    var sparks = VfxObjectPoolAndLibrary.SpawnHdrSparkBurst(null, groundPt + Vector3.up * 0.25f, Hdr(secondary, 1.55f), Mathf.RoundToInt(spec.BurstParticleCount * k), 5.2f * safeScale, 0.16f);
                    if (sparks != null) sparks.transform.position = groundPt + Vector3.up * 0.25f;
                    break;
                }

                case SkillVfxArchetype.AetherSanctuaryBloom:
                {
                    // 11. Santuário de éter (PetalLotusBloom + SacredGeometryField cura + RuneCastCircle3D mandala plana)
                    SpawnArchetypeMesh(new ArchetypeMeshConfig
                    {
                        Archetype = archetype,
                        MeshKind = VfxMeshKind.PetalLotusBloom,
                        CustomShader = SkillVfxCustomShaderKind.SacredGeometryField,
                        FallbackShader = VfxShaderKind.EnergyFresnel,
                        StartPos = groundPt,
                        EndPos = groundPt + Vector3.up * 0.14f,
                        BaseRotation = Quaternion.identity,
                        SpinDegPerSec = new Vector3(0f, 42f, 0f),
                        StartScale = Vector3.one * (0.55f * safeScale),
                        MidScale = Vector3.one * (0.98f * safeScale),
                        EndScale = Vector3.one * (1.06f * safeScale),
                        Primary = primary, Secondary = secondary, Accent = accent,
                        Duration = 0.85f, PeakAlpha = peakAlpha, EmissionPower = peakEmission,
                        ParamA = 1.0f, ParamB = 0.0f
                    });
                    if (allowSecondary)
                    {
                        SpawnArchetypeMesh(new ArchetypeMeshConfig
                        {
                            Archetype = archetype,
                            MeshKind = VfxMeshKind.RuneCastCircle3D,
                            CustomShader = SkillVfxCustomShaderKind.SacredGeometryField,
                            FallbackShader = VfxShaderKind.GroundRuneDecal,
                            StartPos = groundPt + Vector3.up * 0.04f,
                            EndPos = groundPt + Vector3.up * 0.06f,
                            BaseRotation = Quaternion.identity,
                            SpinDegPerSec = new Vector3(0f, -32f, 0f),
                            StartScale = new Vector3(0.55f * rScale, 0.8f, 0.55f * rScale),
                            MidScale = new Vector3(0.95f * rScale, 0.9f, 0.95f * rScale),
                            EndScale = new Vector3(1.04f * rScale, 0.6f, 1.04f * rScale),
                            Primary = primary, Secondary = secondary, Accent = accent,
                            Duration = 0.82f, PeakAlpha = peakAlpha, EmissionPower = peakEmission,
                            ParamA = 1.0f, ParamB = 1.0f,
                            OverrideMainTex = LoadExtraTexture("Textures/VFX/vfx_sacred_healing_mandala", VfxTextureKind.AnuCircle)
                        });
                    }
                    var decal = AcquireGroundDecal(groundPt, clampedRadius);
                    decal.Begin(VfxShaderKind.GroundRuneDecal, VfxObjectPoolAndLibrary.GetTexture(VfxTextureKind.AnuCircle),
                        new Color(primary.r, primary.g, primary.b, 0.42f), secondary, clampedRadius, 0.85f, false);
                    SpawnArchetypeMicroBurst("SkillArchetypePetals", groundPt + Vector3.up * 0.20f,
                        new Color(primary.r, primary.g, primary.b, 0.72f), 2, 0.18f * safeScale, 0.65f, 1.15f,
                        1.35f, Mathf.RoundToInt(spec.BurstParticleCount * k), -0.35f, clampedRadius * 0.55f, ParticleSystemRenderMode.Billboard);
                    break;
                }

                case SkillVfxArchetype.GravityInversionDome:
                {
                    // 12. Canonical #1 cro_gravity_inversion: RuneCastCircle3D + TemporalGravityDistortion (_GravitySign=-1) + DomeHemi (CosmicMagnetosphere) + RibbonSpiral
                    SpawnArchetypeMesh(new ArchetypeMeshConfig
                    {
                        Archetype = archetype,
                        MeshKind = VfxMeshKind.RuneCastCircle3D,
                        CustomShader = SkillVfxCustomShaderKind.TemporalGravityDistortion,
                        FallbackShader = VfxShaderKind.RealityDistortionWave,
                        StartPos = groundPt + Vector3.up * 0.08f,
                        EndPos = groundPt + Vector3.up * 0.22f,
                        BaseRotation = Quaternion.identity,
                        SpinDegPerSec = new Vector3(0f, 54f, 0f),
                        StartScale = new Vector3(0.50f * rScale, 0.9f, 0.50f * rScale),
                        MidScale = new Vector3(1.12f * rScale, 1.0f, 1.12f * rScale),
                        EndScale = new Vector3(1.18f * rScale, 0.7f, 1.18f * rScale),
                        Primary = primary, Secondary = secondary, Accent = accent,
                        Duration = 0.86f, PeakAlpha = peakAlpha, EmissionPower = peakEmission,
                        ParamA = -1.0f, ParamB = 0.5f
                    });
                    if (allowSecondary)
                    {
                        SpawnArchetypeMesh(new ArchetypeMeshConfig
                        {
                            Archetype = archetype,
                            MeshKind = VfxMeshKind.DomeHemi,
                            CustomShader = SkillVfxCustomShaderKind.CosmicMagnetosphere,
                            FallbackShader = VfxShaderKind.EnergyFresnel,
                            StartPos = groundPt,
                            EndPos = groundPt + Vector3.up * 0.12f,
                            BaseRotation = Quaternion.identity,
                            SpinDegPerSec = new Vector3(0f, -45f, 0f),
                            StartScale = new Vector3(0.45f * rScale, 0.45f * rScale, 0.45f * rScale),
                            MidScale = new Vector3(1.10f * rScale, 1.05f * safeScale, 1.10f * rScale),
                            EndScale = new Vector3(1.18f * rScale, 0.42f * safeScale, 1.18f * rScale),
                            Primary = primary, Secondary = secondary, Accent = accent,
                            Duration = 0.82f, PeakAlpha = peakAlpha * 0.92f, EmissionPower = peakEmission
                        });
                        SpawnArchetypeMesh(new ArchetypeMeshConfig
                        {
                            Archetype = archetype,
                            MeshKind = VfxMeshKind.RibbonSpiral,
                            CustomShader = SkillVfxCustomShaderKind.SkillEnergyRibbon,
                            FallbackShader = VfxShaderKind.ErosionSlash,
                            StartPos = groundPt + Vector3.up * 0.10f,
                            EndPos = groundPt + Vector3.up * 0.72f,
                            BaseRotation = Quaternion.identity,
                            SpinDegPerSec = new Vector3(0f, 190f, 0f),
                            StartScale = new Vector3(0.75f * rScale, 0.65f * safeScale, 0.75f * rScale),
                            MidScale = new Vector3(0.95f * rScale, 0.95f * safeScale, 0.95f * rScale),
                            EndScale = new Vector3(0.65f * rScale, 0.80f * safeScale, 0.65f * rScale),
                            Primary = secondary, Secondary = accent, Accent = primary,
                            Duration = 0.75f, PeakAlpha = peakAlpha * 0.85f, EmissionPower = peakEmission
                        });
                    }
                    GroundShockwave(groundPt + Vector3.up * 0.06f, clampedRadius, primary, secondary, 0.42f);
                    SpawnArchetypeMicroBurst("SkillArchetypeDebris", groundPt + Vector3.up * 0.25f, Hdr(secondary, 1.55f), 3, 0.16f * safeScale, 0.55f, 0.95f,
                        2.6f * safeScale, Mathf.RoundToInt(spec.BurstParticleCount * k), -0.85f, clampedRadius * 0.65f, ParticleSystemRenderMode.Stretch);
                    break;
                }

                case SkillVfxArchetype.EventHorizonVortex:
                {
                    // 13. Canonical #2 cav_singularity_fold: VoidSingularityOrb (BlackHoleEventHorizon, colapso -> 0) + RuneCastCircle3D (BlackHoleAccretionDisk) + ChronoRings
                    Vector3 holeCenter = groundPt + Vector3.up * 1.15f;
                    SpawnArchetypeMesh(new ArchetypeMeshConfig
                    {
                        Archetype = archetype,
                        MeshKind = VfxMeshKind.VoidSingularityOrb,
                        CustomShader = SkillVfxCustomShaderKind.BlackHoleEventHorizon,
                        FallbackShader = VfxShaderKind.RefractionOrb,
                        StartPos = holeCenter,
                        EndPos = holeCenter,
                        BaseRotation = Quaternion.Euler(14f, 0f, -10f),
                        SpinDegPerSec = new Vector3(0f, 125f, 0f),
                        StartScale = Vector3.one * (0.45f * safeScale),
                        MidScale = Vector3.one * (1.10f * safeScale),
                        EndScale = Vector3.one * (0.04f * safeScale),
                        Primary = primary, Secondary = secondary, Accent = accent,
                        Duration = 0.82f, PeakAlpha = peakAlpha, EmissionPower = peakEmission,
                        UseScaleCollapseFade = true
                    });
                    if (allowSecondary)
                    {
                        SpawnArchetypeMesh(new ArchetypeMeshConfig
                        {
                            Archetype = archetype,
                            MeshKind = VfxMeshKind.RuneCastCircle3D,
                            CustomShader = SkillVfxCustomShaderKind.BlackHoleAccretionDisk,
                            FallbackShader = VfxShaderKind.ShockwaveRing,
                            StartPos = holeCenter,
                            EndPos = holeCenter,
                            BaseRotation = Quaternion.Euler(14f, 0f, -10f),
                            SpinDegPerSec = new Vector3(0f, 210f, 0f),
                            StartScale = new Vector3(0.55f * rScale, 0.80f, 0.55f * rScale),
                            MidScale = new Vector3(1.15f * rScale, 0.80f, 1.15f * rScale),
                            EndScale = new Vector3(0.25f * rScale, 0.40f, 0.25f * rScale),
                            Primary = primary, Secondary = secondary, Accent = accent,
                            Duration = 0.80f, PeakAlpha = peakAlpha, EmissionPower = peakEmission
                        });
                        SpawnArchetypeMesh(new ArchetypeMeshConfig
                        {
                            Archetype = archetype,
                            MeshKind = VfxMeshKind.ChronoRings,
                            CustomShader = SkillVfxCustomShaderKind.None,
                            FallbackShader = VfxShaderKind.EnergyFresnel,
                            StartPos = holeCenter,
                            EndPos = holeCenter,
                            BaseRotation = Quaternion.Euler(-22f, 30f, 18f),
                            SpinDegPerSec = new Vector3(0f, -175f, 0f),
                            StartScale = Vector3.one * (0.90f * safeScale),
                            MidScale = Vector3.one * (0.65f * safeScale),
                            EndScale = Vector3.one * (0.15f * safeScale),
                            Primary = secondary, Secondary = accent, Accent = primary,
                            Duration = 0.72f, PeakAlpha = peakAlpha * 0.85f, EmissionPower = peakEmission
                        });
                    }
                    GroundShockwave(groundPt + Vector3.up * 0.08f, clampedRadius, secondary, accent, 0.46f);
                    var sparks = VfxObjectPoolAndLibrary.SpawnHdrSparkBurst(null, holeCenter, Hdr(accent, 1.60f), Mathf.RoundToInt(spec.BurstParticleCount * k), 3.6f * safeScale, 0.15f);
                    if (sparks != null) sparks.transform.position = holeCenter;
                    break;
                }

                case SkillVfxArchetype.WormholePortalSlash:
                {
                    // 14. Canonical #5 esp_wormhole_ambush: WormholePortalRing (upright XY + WormholePortalLens) + CrescentWave3D + BeamTube (WormholeSpacetime)
                    Vector3 portalPos = targetPos - flatDir * (0.55f * safeScale) + Vector3.up * 0.25f;
                    SpawnArchetypeMesh(new ArchetypeMeshConfig
                    {
                        Archetype = archetype,
                        MeshKind = VfxMeshKind.WormholePortalRing,
                        CustomShader = SkillVfxCustomShaderKind.WormholePortalLens,
                        FallbackShader = VfxShaderKind.RealityDistortionWave,
                        StartPos = portalPos,
                        EndPos = portalPos,
                        BaseRotation = flatRot,
                        SpinDegPerSec = new Vector3(0f, 0f, 95f),
                        StartScale = Vector3.one * (0.45f * safeScale),
                        MidScale = Vector3.one * (0.98f * safeScale),
                        EndScale = Vector3.one * (0.25f * safeScale),
                        Primary = primary, Secondary = secondary, Accent = accent,
                        Duration = 0.68f, PeakAlpha = peakAlpha, EmissionPower = peakEmission
                    });
                    if (allowSecondary)
                    {
                        SpawnArchetypeMesh(new ArchetypeMeshConfig
                        {
                            Archetype = archetype,
                            MeshKind = VfxMeshKind.CrescentWave3D,
                            CustomShader = SkillVfxCustomShaderKind.SkillEnergyRibbon,
                            FallbackShader = VfxShaderKind.ErosionSlash,
                            StartPos = portalPos + flatDir * 0.15f,
                            EndPos = targetPos + flatDir * (0.65f * safeScale) + Vector3.up * 0.20f,
                            BaseRotation = flatRot * Quaternion.Euler(0f, 0f, 16f),
                            SpinDegPerSec = new Vector3(0f, 145f, 0f),
                            StartScale = new Vector3(0.65f * safeScale, 0.85f * safeScale, 0.65f * safeScale),
                            MidScale = new Vector3(1.12f * safeScale, 1.00f * safeScale, 1.12f * safeScale),
                            EndScale = new Vector3(1.24f * safeScale, 0.55f * safeScale, 1.18f * safeScale),
                            Primary = secondary, Secondary = accent, Accent = primary,
                            Duration = 0.42f, PeakAlpha = peakAlpha, EmissionPower = peakEmission
                        });
                        SpawnArchetypeMesh(new ArchetypeMeshConfig
                        {
                            Archetype = archetype,
                            MeshKind = VfxMeshKind.BeamTube,
                            CustomShader = SkillVfxCustomShaderKind.WormholeSpacetime,
                            FallbackShader = VfxShaderKind.ErosionSlash,
                            StartPos = portalPos,
                            EndPos = portalPos,
                            BaseRotation = flatRot,
                            SpinDegPerSec = new Vector3(0f, 0f, 180f),
                            StartScale = new Vector3(0.62f * safeScale, 0.62f * safeScale, 1.15f * safeScale),
                            MidScale = new Vector3(0.82f * safeScale, 0.82f * safeScale, 1.55f * safeScale),
                            EndScale = new Vector3(0.25f * safeScale, 0.25f * safeScale, 1.25f * safeScale),
                            Primary = primary, Secondary = secondary, Accent = accent,
                            Duration = 0.52f, PeakAlpha = peakAlpha * 0.88f, EmissionPower = peakEmission
                        });
                    }
                    GroundShockwave(groundPt + Vector3.up * 0.06f, clampedRadius * 0.80f, primary, secondary, 0.34f);
                    SpawnArchetypeMicroBurst("SkillArchetypeDebris", targetPos, Hdr(secondary, 1.65f), 1, 0.16f * safeScale, 0.25f, 0.48f,
                        5.2f * safeScale, Mathf.RoundToInt(spec.BurstParticleCount * k), 0.05f, 0.42f, ParticleSystemRenderMode.Stretch);
                    break;
                }

                case SkillVfxArchetype.RefractivePrismBeams:
                {
                    // 15. Canonical #3 hol_prism_refraction: tríade RefractivePrismMonolith (RefractionOrb) + ChainLightningRibbon cromáticos + RuneCastCircle3D
                    Vector3 prismCenter = groundPt + Vector3.up * 1.15f;
                    float triadR = Mathf.Clamp(clampedRadius * 0.52f, 0.65f, 1.45f);
                    Vector3 v0 = prismCenter + Quaternion.Euler(0f, 0f, 0f) * Vector3.forward * triadR;
                    SpawnArchetypeMesh(new ArchetypeMeshConfig
                    {
                        Archetype = archetype,
                        MeshKind = VfxMeshKind.RefractivePrismMonolith,
                        CustomShader = SkillVfxCustomShaderKind.None,
                        FallbackShader = VfxShaderKind.RefractionOrb,
                        StartPos = v0,
                        EndPos = v0 + Vector3.up * 0.22f,
                        BaseRotation = Quaternion.Euler(0f, 0f, 6f),
                        SpinDegPerSec = new Vector3(0f, 130f, 0f),
                        StartScale = Vector3.one * (0.55f * safeScale),
                        MidScale = Vector3.one * (0.86f * safeScale),
                        EndScale = Vector3.one * (0.28f * safeScale),
                        Primary = primary, Secondary = secondary, Accent = accent,
                        Duration = 0.64f, PeakAlpha = peakAlpha, EmissionPower = peakEmission
                    });
                    if (allowSecondary)
                    {
                        Vector3 v1 = prismCenter + Quaternion.Euler(0f, 120f, 0f) * Vector3.forward * triadR;
                        Vector3 v2 = prismCenter + Quaternion.Euler(0f, 240f, 0f) * Vector3.forward * triadR;
                        Vector3[] verts = { v1, v2 };
                        Color[] beamColors = { secondary, accent };
                        for (int pIdx = 0; pIdx < 2; pIdx++)
                        {
                            SpawnArchetypeMesh(new ArchetypeMeshConfig
                            {
                                Archetype = archetype,
                                MeshKind = VfxMeshKind.RefractivePrismMonolith,
                                CustomShader = SkillVfxCustomShaderKind.None,
                                FallbackShader = VfxShaderKind.RefractionOrb,
                                StartPos = verts[pIdx],
                                EndPos = verts[pIdx] + Vector3.up * 0.18f,
                                BaseRotation = Quaternion.Euler(0f, 120f * (pIdx + 1), -6f),
                                SpinDegPerSec = new Vector3(0f, -130f, 0f),
                                StartScale = Vector3.one * (0.48f * safeScale),
                                MidScale = Vector3.one * (0.76f * safeScale),
                                EndScale = Vector3.one * (0.22f * safeScale),
                                Primary = beamColors[pIdx], Secondary = primary, Accent = accent,
                                Duration = 0.60f, PeakAlpha = peakAlpha * 0.90f, EmissionPower = peakEmission
                            });
                            Vector3 fromV = pIdx == 0 ? v0 : v1;
                            Vector3 toV = pIdx == 0 ? v1 : v2;
                            Vector3 seg = toV - fromV;
                            float segD = Mathf.Max(0.35f, seg.magnitude);
                            SpawnArchetypeMesh(new ArchetypeMeshConfig
                            {
                                Archetype = archetype,
                                MeshKind = VfxMeshKind.ChainLightningRibbon,
                                CustomShader = SkillVfxCustomShaderKind.None,
                                FallbackShader = VfxShaderKind.FractalLightningArc,
                                StartPos = fromV,
                                EndPos = fromV,
                                BaseRotation = Quaternion.LookRotation(seg.normalized, Vector3.up),
                                SpinDegPerSec = new Vector3(0f, 0f, 240f),
                                StartScale = new Vector3(0.55f * safeScale, 0.55f * safeScale, segD),
                                MidScale = new Vector3(0.80f * safeScale, 0.80f * safeScale, segD),
                                EndScale = new Vector3(0.18f * safeScale, 0.18f * safeScale, segD),
                                Primary = beamColors[pIdx], Secondary = primary, Accent = accent,
                                Duration = 0.48f, PeakAlpha = peakAlpha, EmissionPower = peakEmission
                            });
                        }
                        SpawnArchetypeMesh(new ArchetypeMeshConfig
                        {
                            Archetype = archetype,
                            MeshKind = VfxMeshKind.RuneCastCircle3D,
                            CustomShader = SkillVfxCustomShaderKind.HangarForgeHoloRing,
                            FallbackShader = VfxShaderKind.TacticalGroundField,
                            StartPos = groundPt + Vector3.up * 0.05f,
                            EndPos = groundPt + Vector3.up * 0.06f,
                            BaseRotation = Quaternion.identity,
                            SpinDegPerSec = new Vector3(0f, 75f, 0f),
                            StartScale = new Vector3(0.55f * rScale, 0.9f, 0.55f * rScale),
                            MidScale = new Vector3(1.00f * rScale, 1.0f, 1.00f * rScale),
                            EndScale = new Vector3(1.08f * rScale, 0.6f, 1.08f * rScale),
                            Primary = primary, Secondary = secondary, Accent = accent,
                            Duration = 0.62f, PeakAlpha = peakAlpha * 0.85f, EmissionPower = peakEmission
                        });
                    }
                    SpawnArchetypeMicroBurst("SkillArchetypePetals", prismCenter, Hdr(accent, 1.55f), 2, 0.16f * safeScale, 0.35f, 0.68f,
                        4.2f * safeScale, Mathf.RoundToInt(spec.BurstParticleCount * k), -0.05f, triadR, ParticleSystemRenderMode.Billboard);
                    break;
                }

                case SkillVfxArchetype.AntimatterMicroStar:
                {
                    // 16. Canonical #7 arc_antimatter_collapse: VoidSingularityOrb (CosmicMineExplosion) + corona (LavaWolfFireball _TailStretch=0) + RuneCastCircle3D (RealityDistortionWave)
                    Vector3 starPos = groundPt + Vector3.up * 1.45f;
                    SpawnArchetypeMesh(new ArchetypeMeshConfig
                    {
                        Archetype = archetype,
                        MeshKind = VfxMeshKind.VoidSingularityOrb,
                        CustomShader = SkillVfxCustomShaderKind.CosmicMineExplosion,
                        FallbackShader = VfxShaderKind.ShockwaveRing,
                        StartPos = starPos,
                        EndPos = starPos,
                        BaseRotation = Quaternion.Euler(10f, 0f, 12f),
                        SpinDegPerSec = new Vector3(0f, 195f, 45f),
                        StartScale = Vector3.one * (1.05f * safeScale),
                        MidScale = Vector3.one * (0.48f * safeScale),
                        EndScale = Vector3.one * (1.35f * safeScale),
                        Primary = primary, Secondary = secondary, Accent = accent,
                        Duration = 0.72f, PeakAlpha = peakAlpha, EmissionPower = peakEmission
                    });
                    if (allowSecondary)
                    {
                        SpawnArchetypeMesh(new ArchetypeMeshConfig
                        {
                            Archetype = archetype,
                            MeshKind = VfxMeshKind.VoidSingularityOrb,
                            CustomShader = SkillVfxCustomShaderKind.LavaWolfFireball,
                            FallbackShader = VfxShaderKind.EnergyFresnel,
                            StartPos = starPos,
                            EndPos = starPos,
                            BaseRotation = Quaternion.Euler(-12f, 45f, 0f),
                            SpinDegPerSec = new Vector3(0f, -155f, 0f),
                            StartScale = Vector3.one * (0.72f * safeScale),
                            MidScale = Vector3.one * (1.18f * safeScale),
                            EndScale = Vector3.one * (0.35f * safeScale),
                            Primary = secondary, Secondary = accent, Accent = primary,
                            Duration = 0.64f, PeakAlpha = peakAlpha * 0.82f, EmissionPower = peakEmission,
                            ParamB = 1.0f
                        });
                        SpawnArchetypeMesh(new ArchetypeMeshConfig
                        {
                            Archetype = archetype,
                            MeshKind = VfxMeshKind.RuneCastCircle3D,
                            CustomShader = SkillVfxCustomShaderKind.None,
                            FallbackShader = VfxShaderKind.RealityDistortionWave,
                            StartPos = groundPt + Vector3.up * 0.08f,
                            EndPos = groundPt + Vector3.up * 0.12f,
                            BaseRotation = Quaternion.identity,
                            SpinDegPerSec = new Vector3(0f, 65f, 0f),
                            StartScale = new Vector3(0.45f * rScale, 0.8f, 0.45f * rScale),
                            MidScale = new Vector3(1.12f * rScale, 0.9f, 1.12f * rScale),
                            EndScale = new Vector3(1.22f * rScale, 0.5f, 1.22f * rScale),
                            Primary = primary, Secondary = secondary, Accent = accent,
                            Duration = 0.68f, PeakAlpha = peakAlpha * 0.88f, EmissionPower = peakEmission
                        });
                    }
                    GroundShockwave(groundPt + Vector3.up * 0.06f, clampedRadius, primary, secondary, 0.44f);
                    var sparks = VfxObjectPoolAndLibrary.SpawnHdrSparkBurst(null, starPos, Hdr(primary, 1.75f), Mathf.RoundToInt(spec.BurstParticleCount * k), 5.4f * safeScale, 0.17f);
                    if (sparks != null) sparks.transform.position = starPos;
                    break;
                }

                case SkillVfxArchetype.CryoCrystalShatter:
                {
                    // 17. Canonical #8 ter_zero_g_crystal_bloom: CrystalPillarCluster (GenesisCrystal) + PetalLotusBloom + GroundDisc (stage_ground_cryo_bloom)
                    SpawnArchetypeMesh(new ArchetypeMeshConfig
                    {
                        Archetype = archetype,
                        MeshKind = VfxMeshKind.CrystalPillarCluster,
                        CustomShader = SkillVfxCustomShaderKind.GenesisCrystal,
                        FallbackShader = VfxShaderKind.RefractionOrb,
                        StartPos = groundPt,
                        EndPos = groundPt + Vector3.up * 0.10f,
                        BaseRotation = Quaternion.Euler(0f, 22f, 0f),
                        SpinDegPerSec = new Vector3(0f, 24f, 0f),
                        StartScale = new Vector3(0.75f * safeScale, 0.18f * safeScale, 0.75f * safeScale),
                        MidScale = new Vector3(1.06f * safeScale, 1.12f * safeScale, 1.06f * safeScale),
                        EndScale = new Vector3(0.95f * safeScale, 0.65f * safeScale, 0.95f * safeScale),
                        Primary = primary, Secondary = secondary, Accent = accent,
                        Duration = 0.78f, PeakAlpha = peakAlpha, EmissionPower = peakEmission
                    });
                    if (allowSecondary)
                    {
                        SpawnArchetypeMesh(new ArchetypeMeshConfig
                        {
                            Archetype = archetype,
                            MeshKind = VfxMeshKind.PetalLotusBloom,
                            CustomShader = SkillVfxCustomShaderKind.None,
                            FallbackShader = VfxShaderKind.EnergyFresnel,
                            StartPos = groundPt + Vector3.up * 0.06f,
                            EndPos = groundPt + Vector3.up * 0.45f,
                            BaseRotation = Quaternion.identity,
                            SpinDegPerSec = new Vector3(0f, -58f, 0f),
                            StartScale = Vector3.one * (0.42f * safeScale),
                            MidScale = Vector3.one * (0.86f * safeScale),
                            EndScale = Vector3.one * (0.98f * safeScale),
                            Primary = secondary, Secondary = accent, Accent = primary,
                            Duration = 0.72f, PeakAlpha = peakAlpha * 0.82f, EmissionPower = peakEmission
                        });
                        SpawnArchetypeMesh(new ArchetypeMeshConfig
                        {
                            Archetype = archetype,
                            MeshKind = VfxMeshKind.GroundDisc,
                            CustomShader = SkillVfxCustomShaderKind.SkillGroundDynamicLayer,
                            FallbackShader = VfxShaderKind.GroundRuneDecal,
                            StartPos = groundPt + Vector3.up * 0.04f,
                            EndPos = groundPt + Vector3.up * 0.04f,
                            BaseRotation = Quaternion.identity,
                            SpinDegPerSec = new Vector3(0f, 18f, 0f),
                            StartScale = new Vector3(0.45f * rScale, 0.5f, 0.45f * rScale),
                            MidScale = new Vector3(1.02f * rScale, 0.5f, 1.02f * rScale),
                            EndScale = new Vector3(1.10f * rScale, 0.5f, 1.10f * rScale),
                            Primary = primary, Secondary = secondary, Accent = accent,
                            Duration = 0.76f, PeakAlpha = peakAlpha * 0.85f, EmissionPower = peakEmission,
                            OverrideMainTex = LoadExtraTexture("Textures/VFX/SkillStages/stage_ground_cryo_bloom", VfxTextureKind.ShatterRing)
                        });
                    }
                    SpawnArchetypeMicroBurst("SkillArchetypePetals", targetPos, Hdr(secondary, 1.45f), 2, 0.16f * safeScale, 0.42f, 0.78f,
                        3.4f * safeScale, Mathf.RoundToInt(spec.BurstParticleCount * k), 0.75f, clampedRadius * 0.45f, ParticleSystemRenderMode.Billboard);
                    break;
                }

                case SkillVfxArchetype.MagmaEruptionGeyser:
                {
                    // 18. Gêiser vulcânico: MeteorRockFaceted (LavaWolfFireball _TailStretch=0) + BeamTube gêiser + GroundDisc fissura magma
                    SpawnArchetypeMesh(new ArchetypeMeshConfig
                    {
                        Archetype = archetype,
                        MeshKind = VfxMeshKind.MeteorRockFaceted,
                        CustomShader = SkillVfxCustomShaderKind.LavaWolfFireball,
                        FallbackShader = VfxShaderKind.EnergyFresnel,
                        StartPos = groundPt + Vector3.up * 0.14f,
                        EndPos = groundPt + Vector3.up * (1.75f * safeScale),
                        BaseRotation = Quaternion.Euler(22f, 15f, -18f),
                        SpinDegPerSec = new Vector3(140f, 185f, -95f),
                        StartScale = Vector3.one * (0.55f * safeScale),
                        MidScale = Vector3.one * (0.96f * safeScale),
                        EndScale = Vector3.one * (0.42f * safeScale),
                        Primary = primary, Secondary = secondary, Accent = accent,
                        Duration = 0.68f, PeakAlpha = peakAlpha, EmissionPower = peakEmission,
                        ParamB = 0.0f
                    });
                    if (allowSecondary)
                    {
                        float jetH = Mathf.Min(2.95f, spec.MaxHeightMeters);
                        SpawnArchetypeMesh(new ArchetypeMeshConfig
                        {
                            Archetype = archetype,
                            MeshKind = VfxMeshKind.BeamTube,
                            CustomShader = SkillVfxCustomShaderKind.None,
                            FallbackShader = VfxShaderKind.ErosionSlash,
                            StartPos = groundPt,
                            EndPos = groundPt,
                            BaseRotation = Quaternion.LookRotation(Vector3.up, Vector3.forward),
                            SpinDegPerSec = new Vector3(0f, 0f, 160f),
                            StartScale = new Vector3(0.45f * safeScale, 0.45f * safeScale, 0.45f * jetH),
                            MidScale = new Vector3(0.70f * safeScale, 0.70f * safeScale, jetH),
                            EndScale = new Vector3(0.22f * safeScale, 0.22f * safeScale, 0.85f * jetH),
                            Primary = primary, Secondary = secondary, Accent = accent,
                            Duration = 0.56f, PeakAlpha = peakAlpha * 0.90f, EmissionPower = peakEmission,
                            OverrideMainTex = VfxObjectPoolAndLibrary.GetTexture(VfxTextureKind.SmokeDissolve)
                        });
                        SpawnArchetypeMesh(new ArchetypeMeshConfig
                        {
                            Archetype = archetype,
                            MeshKind = VfxMeshKind.GroundDisc,
                            CustomShader = SkillVfxCustomShaderKind.SkillGroundDynamicLayer,
                            FallbackShader = VfxShaderKind.GroundRuneDecal,
                            StartPos = groundPt + Vector3.up * 0.04f,
                            EndPos = groundPt + Vector3.up * 0.04f,
                            BaseRotation = Quaternion.identity,
                            SpinDegPerSec = Vector3.zero,
                            StartScale = new Vector3(0.50f * rScale, 0.5f, 0.50f * rScale),
                            MidScale = new Vector3(1.06f * rScale, 0.5f, 1.06f * rScale),
                            EndScale = new Vector3(1.14f * rScale, 0.5f, 1.14f * rScale),
                            Primary = primary, Secondary = secondary, Accent = accent,
                            Duration = 0.82f, PeakAlpha = peakAlpha, EmissionPower = peakEmission,
                            OverrideMainTex = LoadExtraTexture("Textures/VFX/SkillStages/stage_ground_magma_fissure", VfxTextureKind.GroundCrack)
                        });
                    }
                    GroundShockwave(groundPt + Vector3.up * 0.05f, clampedRadius, primary, secondary, 0.40f);
                    SpawnArchetypeMicroBurst("SkillArchetypeDebris", groundPt + Vector3.up * 0.22f, Hdr(secondary, 1.55f), 1, 0.20f * safeScale, 0.42f, 0.78f,
                        4.6f * safeScale, Mathf.RoundToInt(spec.BurstParticleCount * k), 1.45f, clampedRadius * 0.48f, ParticleSystemRenderMode.Stretch);
                    break;
                }

                case SkillVfxArchetype.TidalWaveCrest:
                {
                    // 19. Crista de maré hidrodinâmica: CrescentWave3D (SkillEnergyRibbon + CausticsFine) + RibbonSpiral + GroundDisc
                    SpawnArchetypeMesh(new ArchetypeMeshConfig
                    {
                        Archetype = archetype,
                        MeshKind = VfxMeshKind.CrescentWave3D,
                        CustomShader = SkillVfxCustomShaderKind.SkillEnergyRibbon,
                        FallbackShader = VfxShaderKind.EnergyFresnel,
                        StartPos = groundPt - flatDir * (0.45f * safeScale) + Vector3.up * 0.42f,
                        EndPos = groundPt + flatDir * (0.95f * safeScale) + Vector3.up * 0.48f,
                        BaseRotation = flatRot * Quaternion.Euler(-16f, 0f, 0f),
                        SpinDegPerSec = Vector3.zero,
                        StartScale = new Vector3(0.75f * rScale, 0.90f * safeScale, 0.75f * rScale),
                        MidScale = new Vector3(1.18f * rScale, 1.25f * safeScale, 1.12f * rScale),
                        EndScale = new Vector3(1.30f * rScale, 0.55f * safeScale, 1.18f * rScale),
                        Primary = primary, Secondary = secondary, Accent = accent,
                        Duration = 0.62f, PeakAlpha = peakAlpha, EmissionPower = peakEmission,
                        ParamA = 0.045f, ParamB = 4.5f,
                        OverrideMainTex = VfxObjectPoolAndLibrary.GetTexture(VfxTextureKind.CausticsFine),
                        OverrideNoiseTex = VfxObjectPoolAndLibrary.GetTexture(VfxTextureKind.FluidWisps)
                    });
                    if (allowSecondary)
                    {
                        SpawnArchetypeMesh(new ArchetypeMeshConfig
                        {
                            Archetype = archetype,
                            MeshKind = VfxMeshKind.RibbonSpiral,
                            CustomShader = SkillVfxCustomShaderKind.None,
                            FallbackShader = VfxShaderKind.EnergyFresnel,
                            StartPos = groundPt + Vector3.up * 0.14f,
                            EndPos = groundPt + flatDir * (0.45f * safeScale) + Vector3.up * 0.28f,
                            BaseRotation = flatRot,
                            SpinDegPerSec = new Vector3(0f, 140f, 0f),
                            StartScale = new Vector3(0.70f * rScale, 0.55f * safeScale, 0.70f * rScale),
                            MidScale = new Vector3(1.05f * rScale, 0.75f * safeScale, 1.05f * rScale),
                            EndScale = new Vector3(1.18f * rScale, 0.40f * safeScale, 1.18f * rScale),
                            Primary = secondary, Secondary = accent, Accent = primary,
                            Duration = 0.58f, PeakAlpha = peakAlpha * 0.85f, EmissionPower = peakEmission,
                            OverrideMainTex = VfxObjectPoolAndLibrary.GetTexture(VfxTextureKind.CausticsFine)
                        });
                        SpawnArchetypeMesh(new ArchetypeMeshConfig
                        {
                            Archetype = archetype,
                            MeshKind = VfxMeshKind.GroundDisc,
                            CustomShader = SkillVfxCustomShaderKind.SkillGroundDynamicLayer,
                            FallbackShader = VfxShaderKind.GroundRuneDecal,
                            StartPos = groundPt + Vector3.up * 0.04f,
                            EndPos = groundPt + Vector3.up * 0.05f,
                            BaseRotation = Quaternion.identity,
                            SpinDegPerSec = new Vector3(0f, 38f, 0f),
                            StartScale = new Vector3(0.45f * rScale, 0.5f, 0.45f * rScale),
                            MidScale = new Vector3(1.05f * rScale, 0.5f, 1.05f * rScale),
                            EndScale = new Vector3(1.16f * rScale, 0.5f, 1.16f * rScale),
                            Primary = primary, Secondary = secondary, Accent = accent,
                            Duration = 0.68f, PeakAlpha = peakAlpha * 0.82f, EmissionPower = peakEmission,
                            OverrideMainTex = VfxObjectPoolAndLibrary.GetTexture(VfxTextureKind.CausticsFine)
                        });
                    }
                    GroundShockwave(groundPt + Vector3.up * 0.06f, clampedRadius, primary, secondary, 0.40f);
                    SpawnArchetypeMicroBurst("SkillArchetypeDroplets", groundPt + Vector3.up * 0.35f, Hdr(secondary, 1.35f), 0, 0.16f * safeScale, 0.38f, 0.72f,
                        3.8f * safeScale, Mathf.RoundToInt(spec.BurstParticleCount * k), 0.75f, clampedRadius * 0.50f, ParticleSystemRenderMode.Billboard);
                    break;
                }

                case SkillVfxArchetype.SonicResonanceRings:
                {
                    // 20. Anéis acústicos de alta frequência: RuneCastCircle3D (RealityDistortionWave) + 2× ShockwaveTorus + ChronoRings
                    SpawnArchetypeMesh(new ArchetypeMeshConfig
                    {
                        Archetype = archetype,
                        MeshKind = VfxMeshKind.RuneCastCircle3D,
                        CustomShader = SkillVfxCustomShaderKind.None,
                        FallbackShader = VfxShaderKind.RealityDistortionWave,
                        StartPos = groundPt + Vector3.up * 0.12f,
                        EndPos = groundPt + Vector3.up * 0.18f,
                        BaseRotation = Quaternion.identity,
                        SpinDegPerSec = new Vector3(0f, 95f, 0f),
                        StartScale = new Vector3(0.35f * rScale, 0.8f, 0.35f * rScale),
                        MidScale = new Vector3(1.06f * rScale, 0.9f, 1.06f * rScale),
                        EndScale = new Vector3(1.22f * rScale, 0.6f, 1.22f * rScale),
                        Primary = primary, Secondary = secondary, Accent = accent,
                        Duration = 0.52f, PeakAlpha = peakAlpha, EmissionPower = peakEmission
                    });
                    if (allowSecondary)
                    {
                        float[] heights = { 0.38f, 0.92f };
                        for (int rIdx = 0; rIdx < 2; rIdx++)
                        {
                            SpawnArchetypeMesh(new ArchetypeMeshConfig
                            {
                                Archetype = archetype,
                                MeshKind = VfxMeshKind.ShockwaveTorus,
                                CustomShader = SkillVfxCustomShaderKind.None,
                                FallbackShader = VfxShaderKind.ShockwaveRing,
                                StartPos = groundPt + Vector3.up * heights[rIdx],
                                EndPos = groundPt + Vector3.up * (heights[rIdx] + 0.22f),
                                BaseRotation = Quaternion.identity,
                                SpinDegPerSec = new Vector3(0f, rIdx == 0 ? 150f : -150f, 0f),
                                StartScale = new Vector3(0.30f * rScale, 0.36f, 0.30f * rScale),
                                MidScale = new Vector3(1.02f * rScale, 0.36f, 1.02f * rScale),
                                EndScale = new Vector3(1.25f * rScale, 0.20f, 1.25f * rScale),
                                Primary = rIdx == 0 ? primary : secondary, Secondary = accent, Accent = primary,
                                Duration = 0.44f + rIdx * 0.08f, PeakAlpha = peakAlpha, EmissionPower = peakEmission
                            });
                        }
                        SpawnArchetypeMesh(new ArchetypeMeshConfig
                        {
                            Archetype = archetype,
                            MeshKind = VfxMeshKind.ChronoRings,
                            CustomShader = SkillVfxCustomShaderKind.None,
                            FallbackShader = VfxShaderKind.EnergyFresnel,
                            StartPos = groundPt + Vector3.up * 0.65f,
                            EndPos = groundPt + Vector3.up * 0.72f,
                            BaseRotation = Quaternion.identity,
                            SpinDegPerSec = new Vector3(0f, 220f, 0f),
                            StartScale = Vector3.one * (0.48f * safeScale),
                            MidScale = Vector3.one * (0.98f * safeScale),
                            EndScale = Vector3.one * (1.16f * safeScale),
                            Primary = secondary, Secondary = accent, Accent = primary,
                            Duration = 0.48f, PeakAlpha = peakAlpha * 0.85f, EmissionPower = peakEmission
                        });
                    }
                    GroundShockwave(groundPt + Vector3.up * 0.25f, clampedRadius, primary, secondary, 0.36f);
                    SpawnArchetypeMicroBurst("SkillArchetypePetals", targetPos, Hdr(accent, 1.45f), 0, 0.14f * safeScale, 0.30f, 0.56f,
                        4.5f * safeScale, Mathf.RoundToInt(spec.BurstParticleCount * k), 0.0f, 0.42f, ParticleSystemRenderMode.Billboard);
                    break;
                }

                case SkillVfxArchetype.HexAegisBarrierWall:
                {
                    // 21. Muralha égide hexagonal: HexBarrierPanel (upright +Z + SpaceHexShield) + flancos ±36° + DomeHemi (SacredGeometryField escudo)
                    Vector3 shieldCenter = groundPt + Vector3.up * 1.05f;
                    SpawnArchetypeMesh(new ArchetypeMeshConfig
                    {
                        Archetype = archetype,
                        MeshKind = VfxMeshKind.HexBarrierPanel,
                        CustomShader = SkillVfxCustomShaderKind.SpaceHexShield,
                        FallbackShader = VfxShaderKind.EnergyFresnel,
                        StartPos = shieldCenter + flatDir * (0.65f * safeScale),
                        EndPos = shieldCenter + flatDir * (0.78f * safeScale),
                        BaseRotation = flatRot,
                        SpinDegPerSec = Vector3.zero,
                        StartScale = new Vector3(0.60f * safeScale, 0.60f * safeScale, 0.80f * safeScale),
                        MidScale = new Vector3(1.15f * safeScale, 1.15f * safeScale, 1.00f * safeScale),
                        EndScale = new Vector3(1.22f * safeScale, 1.05f * safeScale, 0.90f * safeScale),
                        Primary = primary, Secondary = secondary, Accent = accent,
                        Duration = 0.78f, PeakAlpha = peakAlpha, EmissionPower = peakEmission
                    });
                    if (allowSecondary)
                    {
                        float[] yawOffsets = { -38f, 38f };
                        for (int hIdx = 0; hIdx < 2; hIdx++)
                        {
                            Quaternion wingRot = flatRot * Quaternion.Euler(0f, yawOffsets[hIdx], 0f);
                            Vector3 wingDir = wingRot * Vector3.forward;
                            SpawnArchetypeMesh(new ArchetypeMeshConfig
                            {
                                Archetype = archetype,
                                MeshKind = VfxMeshKind.HexBarrierPanel,
                                CustomShader = SkillVfxCustomShaderKind.SpaceHexShield,
                                FallbackShader = VfxShaderKind.EnergyFresnel,
                                StartPos = shieldCenter + wingDir * (0.65f * safeScale),
                                EndPos = shieldCenter + wingDir * (0.76f * safeScale),
                                BaseRotation = wingRot,
                                SpinDegPerSec = Vector3.zero,
                                StartScale = new Vector3(0.55f * safeScale, 0.55f * safeScale, 0.75f * safeScale),
                                MidScale = new Vector3(0.98f * safeScale, 1.02f * safeScale, 0.92f * safeScale),
                                EndScale = new Vector3(1.04f * safeScale, 0.92f * safeScale, 0.85f * safeScale),
                                Primary = primary, Secondary = secondary, Accent = accent,
                                Duration = 0.74f, PeakAlpha = peakAlpha * 0.90f, EmissionPower = peakEmission
                            });
                        }
                        SpawnArchetypeMesh(new ArchetypeMeshConfig
                        {
                            Archetype = archetype,
                            MeshKind = VfxMeshKind.DomeHemi,
                            CustomShader = SkillVfxCustomShaderKind.SacredGeometryField,
                            FallbackShader = VfxShaderKind.EnergyFresnel,
                            StartPos = groundPt,
                            EndPos = groundPt + Vector3.up * 0.05f,
                            BaseRotation = Quaternion.identity,
                            SpinDegPerSec = new Vector3(0f, 35f, 0f),
                            StartScale = Vector3.one * (0.55f * safeScale),
                            MidScale = Vector3.one * (0.95f * safeScale),
                            EndScale = Vector3.one * (1.02f * safeScale),
                            Primary = primary, Secondary = secondary, Accent = accent,
                            Duration = 0.72f, PeakAlpha = Mathf.Min(0.36f, peakAlpha), EmissionPower = peakEmission,
                            ParamA = 0.0f, ParamB = 0.0f,
                            OverrideMainTex = LoadExtraTexture("Textures/VFX/vfx_sacred_shield_mandala", VfxTextureKind.AnuCircle)
                        });
                    }
                    var decal = AcquireGroundDecal(groundPt, clampedRadius * 0.90f);
                    decal.Begin(VfxShaderKind.TacticalGroundField, FieldRingTexture(),
                        new Color(primary.r, primary.g, primary.b, 0.50f), secondary, clampedRadius * 0.90f, 0.72f, false);
                    SpawnArchetypeMicroBurst("SkillArchetypePetals", shieldCenter, Hdr(secondary, 1.35f), 2, 0.14f * safeScale, 0.45f, 0.80f,
                        1.6f * safeScale, Mathf.RoundToInt(spec.BurstParticleCount * k), -0.10f, clampedRadius * 0.45f, ParticleSystemRenderMode.Billboard);
                    break;
                }

                case SkillVfxArchetype.PhantomAfterimageDash:
                {
                    // 22. Canonical #4 ora_chrono_rewind_strike: SpectralWingPair (SkillEnergyRibbon) + WormholePortalRing (TemporalGravityDistortion _TimeDirection=-1) + SlashDoubleCross
                    Vector3 dashStart = targetPos - flatDir * (0.75f * safeScale) + Vector3.up * 0.25f;
                    SpawnArchetypeMesh(new ArchetypeMeshConfig
                    {
                        Archetype = archetype,
                        MeshKind = VfxMeshKind.SpectralWingPair,
                        CustomShader = SkillVfxCustomShaderKind.SkillEnergyRibbon,
                        FallbackShader = VfxShaderKind.ErosionSlash,
                        StartPos = dashStart,
                        EndPos = targetPos + Vector3.up * 0.25f,
                        BaseRotation = flatRot,
                        SpinDegPerSec = Vector3.zero,
                        StartScale = Vector3.one * (0.52f * safeScale),
                        MidScale = Vector3.one * (0.85f * safeScale),
                        EndScale = Vector3.one * (0.68f * safeScale),
                        Primary = primary, Secondary = secondary, Accent = accent,
                        Duration = 0.48f, PeakAlpha = peakAlpha, EmissionPower = peakEmission
                    });
                    if (allowSecondary)
                    {
                        SpawnArchetypeMesh(new ArchetypeMeshConfig
                        {
                            Archetype = archetype,
                            MeshKind = VfxMeshKind.WormholePortalRing,
                            CustomShader = SkillVfxCustomShaderKind.TemporalGravityDistortion,
                            FallbackShader = VfxShaderKind.RealityDistortionWave,
                            StartPos = dashStart,
                            EndPos = dashStart,
                            BaseRotation = flatRot,
                            SpinDegPerSec = new Vector3(0f, 0f, -140f),
                            StartScale = Vector3.one * (0.45f * safeScale),
                            MidScale = Vector3.one * (0.82f * safeScale),
                            EndScale = Vector3.one * (0.28f * safeScale),
                            Primary = secondary, Secondary = accent, Accent = primary,
                            Duration = 0.52f, PeakAlpha = peakAlpha * 0.90f, EmissionPower = peakEmission,
                            ParamA = 0.0f, ParamB = -1.0f
                        });
                        SpawnArchetypeMesh(new ArchetypeMeshConfig
                        {
                            Archetype = archetype,
                            MeshKind = VfxMeshKind.SlashDoubleCross,
                            CustomShader = SkillVfxCustomShaderKind.None,
                            FallbackShader = VfxShaderKind.ErosionSlash,
                            StartPos = targetPos + Vector3.up * 0.15f,
                            EndPos = targetPos + flatDir * 0.25f + Vector3.up * 0.15f,
                            BaseRotation = flatRot * Quaternion.Euler(14f, 0f, -24f),
                            SpinDegPerSec = new Vector3(0f, 220f, 0f),
                            StartScale = Vector3.one * (0.65f * safeScale),
                            MidScale = Vector3.one * (1.02f * safeScale),
                            EndScale = Vector3.one * (1.12f * safeScale),
                            Primary = accent, Secondary = primary, Accent = secondary,
                            Duration = 0.34f, PeakAlpha = peakAlpha, EmissionPower = peakEmission
                        });
                    }
                    var decal = AcquireGroundDecal(groundPt, clampedRadius * 0.85f);
                    decal.Begin(VfxShaderKind.GroundRuneDecal, VfxObjectPoolAndLibrary.GetTexture(VfxTextureKind.QuantumClock),
                        new Color(primary.r, primary.g, primary.b, 0.50f), secondary, clampedRadius * 0.85f, 0.55f, false);
                    SpawnArchetypeMicroBurst("SkillArchetypeDebris", targetPos, Hdr(secondary, 1.55f), 1, 0.16f * safeScale, 0.22f, 0.45f,
                        5.2f * safeScale, Mathf.RoundToInt(spec.BurstParticleCount * k), 0.05f, 0.40f, ParticleSystemRenderMode.Stretch);
                    break;
                }

                case SkillVfxArchetype.CelestialWingAscension:
                default:
                {
                    // 23. Ascensão seráfica: SpectralWingPair (CosmicMagnetosphere) + RibbonSpiral (SkillEnergyRibbon) + RuneCastCircle3D (SobCoinRadiantAura)
                    Vector3 wingRoot = groundPt + Vector3.up * 1.25f;
                    SpawnArchetypeMesh(new ArchetypeMeshConfig
                    {
                        Archetype = archetype,
                        MeshKind = VfxMeshKind.SpectralWingPair,
                        CustomShader = SkillVfxCustomShaderKind.CosmicMagnetosphere,
                        FallbackShader = VfxShaderKind.EnergyFresnel,
                        StartPos = wingRoot - Vector3.up * 0.18f,
                        EndPos = wingRoot + Vector3.up * 0.32f,
                        BaseRotation = flatRot,
                        SpinDegPerSec = new Vector3(0f, 28f, 0f),
                        StartScale = Vector3.one * (0.48f * safeScale),
                        MidScale = Vector3.one * (0.98f * safeScale),
                        EndScale = Vector3.one * (1.08f * safeScale),
                        Primary = primary, Secondary = secondary, Accent = accent,
                        Duration = 0.86f, PeakAlpha = peakAlpha, EmissionPower = peakEmission
                    });
                    if (allowSecondary)
                    {
                        SpawnArchetypeMesh(new ArchetypeMeshConfig
                        {
                            Archetype = archetype,
                            MeshKind = VfxMeshKind.RibbonSpiral,
                            CustomShader = SkillVfxCustomShaderKind.SkillEnergyRibbon,
                            FallbackShader = VfxShaderKind.ErosionSlash,
                            StartPos = groundPt + Vector3.up * 0.12f,
                            EndPos = groundPt + Vector3.up * 0.65f,
                            BaseRotation = Quaternion.identity,
                            SpinDegPerSec = new Vector3(0f, 165f, 0f),
                            StartScale = new Vector3(0.70f * rScale, 0.72f * safeScale, 0.70f * rScale),
                            MidScale = new Vector3(0.95f * rScale, 1.00f * safeScale, 0.95f * rScale),
                            EndScale = new Vector3(0.75f * rScale, 0.85f * safeScale, 0.75f * rScale),
                            Primary = secondary, Secondary = accent, Accent = primary,
                            Duration = 0.78f, PeakAlpha = peakAlpha * 0.88f, EmissionPower = peakEmission
                        });
                        SpawnArchetypeMesh(new ArchetypeMeshConfig
                        {
                            Archetype = archetype,
                            MeshKind = VfxMeshKind.RuneCastCircle3D,
                            CustomShader = SkillVfxCustomShaderKind.SobCoinRadiantAura,
                            FallbackShader = VfxShaderKind.GroundRuneDecal,
                            StartPos = groundPt + Vector3.up * 0.05f,
                            EndPos = groundPt + Vector3.up * 0.08f,
                            BaseRotation = Quaternion.identity,
                            SpinDegPerSec = new Vector3(0f, -45f, 0f),
                            StartScale = new Vector3(0.55f * rScale, 0.9f, 0.55f * rScale),
                            MidScale = new Vector3(1.02f * rScale, 1.0f, 1.02f * rScale),
                            EndScale = new Vector3(1.10f * rScale, 0.6f, 1.10f * rScale),
                            Primary = primary, Secondary = secondary, Accent = accent,
                            Duration = 0.84f, PeakAlpha = peakAlpha * 0.92f, EmissionPower = peakEmission,
                            ParamA = 0.0f
                        });
                    }
                    SpawnArchetypeMicroBurst("SkillArchetypePetals", groundPt + Vector3.up * 0.30f, Hdr(accent, 1.45f), 2, 0.18f * safeScale, 0.65f, 1.15f,
                        2.1f * safeScale, Mathf.RoundToInt(spec.BurstParticleCount * k), -0.42f, clampedRadius * 0.55f, ParticleSystemRenderMode.Billboard);
                    break;
                }
            }

            if (radius >= 2.6f || scale >= 1.45f)
                VisceralCombatImpactController.SpawnRealityDistortionCastStart(targetPos, secondary, Mathf.Min(3.2f, Mathf.Max(1.9f, clampedRadius)), 0.34f, 0.048f);

            return archetype;
        }

        private static void SpawnArchetypeMicroBurst(
            string poolName,
            Vector3 pos,
            Color color,
            int microShapeMode,
            float size,
            float lifeMin,
            float lifeMax,
            float speed,
            int burst,
            float gravity,
            float shapeRadius,
            ParticleSystemRenderMode mode)
        {
            var ps = MakeParticles(null, poolName, null, null, color, size, lifeMin, lifeMax, speed,
                false, 0f, Mathf.Max(1, burst), true, gravity, mode, false, microShapeMode == 4 ? 1.55f : 0.75f);
            if (ps == null) return;
            ps.transform.position = pos;
            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = microShapeMode == 4 ? ParticleSystemShapeType.Circle : ParticleSystemShapeType.Hemisphere;
            shape.radius = Mathf.Clamp(shapeRadius, 0.12f, 2.2f);
            if (microShapeMode == 4) shape.rotation = new Vector3(-90f, 0f, 0f);
            var r = ps.GetComponent<ParticleSystemRenderer>();
            if (r != null)
            {
                r.sharedMaterial = VfxObjectPoolAndLibrary.GetMicroParticleMaterial(microShapeMode)
                    ?? MaterialFor(AetherMagicArtEffect3DController.GetSoftGlowTexture(), additive: true);
            }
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

        private void ReleaseNodeOnly()
        {
            var n = _node;
            _node = null;
            if (n != null)
                VfxObjectPoolAndLibrary.ReleaseMeshNode(n);
        }

        public void Begin(VfxShaderKind shader, Texture tex, Color primary, Color secondary, float radius, float seconds, bool shockwave)
        {
            ReleaseNodeOnly();
            _t = 0f; _residue = false;
            _dur = Mathf.Max(0.05f, seconds); _radius = radius; _shock = shockwave;
            _primary = primary; _secondary = secondary;
            _node = VfxObjectPoolAndLibrary.AcquireMeshNode(VfxMeshKind.GroundDisc, shader, transform);
            var pooled = GetComponent<PooledVfx>();
            if (pooled != null) pooled.OnReleased = ReleaseNodeOnly;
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
            ReleaseNodeOnly();
            var pooled = GetComponent<PooledVfx>();
            if (pooled != null)
            {
                if (!pooled.InPool) VfxPool.Release(pooled);
            }
            else if (Application.isPlaying) Destroy(gameObject);
            else DestroyImmediate(gameObject);
        }

        private void OnDestroy()
        {
            if (_node == null) return;
            if (!Application.isPlaying || _node.Tr == null || _node.Tr.parent != transform)
                ReleaseNodeOnly();
            else
                _node = null;
        }
    }

    internal struct ArchetypeMeshConfig
    {
        public SkillVfxArchetype Archetype;
        public VfxMeshKind MeshKind;
        public SkillVfxCustomShaderKind CustomShader;
        public VfxShaderKind FallbackShader;
        public Vector3 StartPos;
        public Vector3 EndPos;
        public Quaternion BaseRotation;
        public Vector3 SpinDegPerSec;
        public Vector3 StartScale;
        public Vector3 MidScale;
        public Vector3 EndScale;
        public Color Primary;
        public Color Secondary;
        public Color Accent;
        public float Duration;
        public float PeakAlpha;
        public float EmissionPower;
        public float ParamA;
        public float ParamB;
        public bool UseScaleCollapseFade;
        public Texture2D OverrideMainTex;
        public Texture2D OverrideNoiseTex;
    }

    /// <summary>
    /// Driver 3D do pool para malhas esculpidas de impacto por arquétipo (<see cref="SkillVfxArchetype"/>).
    /// Mantém o nó <see cref="VfxObjectPoolAndLibrary.PooledVfxNode"/> desparentado (<c>parent: null</c>) para
    /// devolução segura ao pool sem vazamento, sem double-release e sem erros de <c>SetParent</c> em <c>OnDisable</c>.
    /// </summary>
    public sealed class SkillVfxArchetypeMesh : MonoBehaviour
    {
        private VfxObjectPoolAndLibrary.PooledVfxNode _node;
        private PooledVfx _pooled;
        private SkillVfxArchetype _archetype;
        private VfxMeshKind _meshKind;
        private SkillVfxCustomShaderKind _customShader;
        private VfxShaderKind _fallbackShader;
        private Vector3 _startPos, _endPos;
        private Quaternion _baseRot;
        private Vector3 _spinDegPerSec;
        private Vector3 _startScale, _midScale, _endScale;
        private Vector3 _axisBoundsSize;
        private Color _primary, _secondary, _accent;
        private float _t, _dur, _peakAlpha, _emission;
        private float _paramA, _paramB;
        private bool _useScaleCollapseFade;
        private Texture2D _overrideMainTex, _overrideNoiseTex;

        public bool IsRunning => _node != null;
        public SkillVfxArchetype ActiveArchetype => _archetype;
        public VfxMeshKind ActiveMeshKind => _meshKind;
        public SkillVfxCustomShaderKind ActiveCustomShader => _customShader;
        public Material ActiveMaterial => _node != null && _node.Mr != null ? _node.Mr.sharedMaterial : null;
        public Mesh ActiveMesh => _node != null && _node.Mf != null ? _node.Mf.sharedMesh : null;
        public float AppliedPeakHeightMeters { get; private set; }
        public float AppliedPeakAlpha { get; private set; }
        public float AppliedEmissionPower { get; private set; }

        private void ReleaseNodeOnly()
        {
            var n = _node;
            _node = null;
            if (n != null)
                VfxObjectPoolAndLibrary.ReleaseMeshNode(n);
        }

        internal void Begin(in ArchetypeMeshConfig cfg)
        {
            ReleaseNodeOnly();

            var meshKind = cfg.MeshKind;
            if (VfxObjectPoolAndLibrary.IsBannedMeshKind(meshKind))
                meshKind = VfxMeshKind.RibbonSpiral;

            _archetype = cfg.Archetype;
            _meshKind = meshKind;
            _customShader = cfg.CustomShader;
            _fallbackShader = cfg.FallbackShader;
            _startPos = cfg.StartPos;
            _endPos = cfg.EndPos;
            _baseRot = cfg.BaseRotation;
            _spinDegPerSec = cfg.SpinDegPerSec;
            _primary = cfg.Primary;
            _secondary = cfg.Secondary;
            _accent = cfg.Accent;
            _t = 0f;
            _dur = Mathf.Max(0.08f, float.IsNaN(cfg.Duration) || float.IsInfinity(cfg.Duration) ? 0.45f : cfg.Duration);
            _peakAlpha = SkillVfxArchetypeCatalog.ClampEffectAlpha(_archetype, cfg.PeakAlpha);
            _emission = SkillVfxArchetypeCatalog.ClampEmissionPower(_archetype, cfg.EmissionPower);
            _paramA = cfg.ParamA;
            _paramB = cfg.ParamB;
            _useScaleCollapseFade = cfg.UseScaleCollapseFade;
            _overrideMainTex = cfg.OverrideMainTex;
            _overrideNoiseTex = cfg.OverrideNoiseTex;
            AppliedPeakAlpha = _peakAlpha;
            AppliedEmissionPower = _emission;
            AppliedPeakHeightMeters = 0f;

            _node = VfxObjectPoolAndLibrary.AcquireMeshNode(meshKind, cfg.FallbackShader, parent: null);
            _pooled = GetComponent<PooledVfx>();
            if (_pooled != null)
            {
                _pooled.OnReleased = ReleaseNodeOnly;
                _pooled.SetSafetyLifetime(_dur + 1.5f);
            }

            if (_node == null || _node.Mf == null || _node.Mr == null)
            {
                Finish();
                return;
            }

            Material mat = _customShader != SkillVfxCustomShaderKind.None
                ? SkillWorldVfx.GetCachedCustomMaterial(_customShader, _fallbackShader)
                : VfxObjectPoolAndLibrary.GetTemplateMaterial(_fallbackShader);
            if (mat == null) mat = SkillWorldVfx.MaterialFor(null, additive: true);
            _node.Mr.sharedMaterial = mat;

            if (_node.Mf.sharedMesh == null || _node.Mr.sharedMaterial == null)
            {
                Finish();
                return;
            }

            var basis = VfxMeshBasis.GetBasis(meshKind);
            Vector3 rawSize = _node.Mf.sharedMesh.bounds.size;
            rawSize = new Vector3(
                Mathf.Max(0.01f, Mathf.Abs(rawSize.x)),
                Mathf.Max(0.01f, Mathf.Abs(rawSize.y)),
                Mathf.Max(0.01f, Mathf.Abs(rawSize.z)));
            _axisBoundsSize = basis.IsNativeUnityYUp
                ? rawSize
                : new Vector3(rawSize.x, rawSize.z, rawSize.y);

            var spec = SkillVfxArchetypeCatalog.GetSpec(_archetype);
            float maxH = SkillVfxArchetypeCatalog.ClampEffectHeightMeters(_archetype, spec.MaxHeightMeters);
            float maxR = SkillVfxArchetypeCatalog.ClampEffectRadiusMeters(_archetype, spec.MaxHorizontalRadiusMeters);
            bool tumblesXZ = Mathf.Abs(_spinDegPerSec.x) > 0.01f || Mathf.Abs(_spinDegPerSec.z) > 0.01f;

            _startScale = ClampScaleToBounds(Vector3.Scale(SanitizeScale(cfg.StartScale), basis.NominalScale), _baseRot, maxH, maxR, tumblesXZ, out float h0);
            _midScale = ClampScaleToBounds(Vector3.Scale(SanitizeScale(cfg.MidScale), basis.NominalScale), _baseRot, maxH, maxR, tumblesXZ, out float h1);
            _endScale = ClampScaleToBounds(Vector3.Scale(SanitizeScale(cfg.EndScale), basis.NominalScale), _baseRot, maxH, maxR, tumblesXZ, out float h2);
            AppliedPeakHeightMeters = Mathf.Max(h0, Mathf.Max(h1, h2));

            transform.position = _startPos;
            Apply(0f);
        }

        private static Vector3 SanitizeScale(Vector3 s)
        {
            return new Vector3(
                (float.IsNaN(s.x) || float.IsInfinity(s.x)) ? 1f : Mathf.Max(0.001f, Mathf.Abs(s.x)),
                (float.IsNaN(s.y) || float.IsInfinity(s.y)) ? 1f : Mathf.Max(0.001f, Mathf.Abs(s.y)),
                (float.IsNaN(s.z) || float.IsInfinity(s.z)) ? 1f : Mathf.Max(0.001f, Mathf.Abs(s.z)));
        }

        private Vector3 ClampScaleToBounds(Vector3 sc, Quaternion rot, float maxH, float maxR, bool tumblesXZ, out float finalWorldH)
        {
            float ex = _axisBoundsSize.x * Mathf.Abs(sc.x);
            float ey = _axisBoundsSize.y * Mathf.Abs(sc.y);
            float ez = _axisBoundsSize.z * Mathf.Abs(sc.z);

            float worldH;
            float worldR;
            if (tumblesXZ)
            {
                float diag = Mathf.Sqrt(ex * ex + ey * ey + ez * ez);
                worldH = diag;
                worldR = 0.5f * diag;
            }
            else
            {
                Vector3 rx = rot * new Vector3(ex, 0f, 0f);
                Vector3 ry = rot * new Vector3(0f, ey, 0f);
                Vector3 rz = rot * new Vector3(0f, 0f, ez);
                worldH = Mathf.Abs(rx.y) + Mathf.Abs(ry.y) + Mathf.Abs(rz.y);
                float worldX = Mathf.Abs(rx.x) + Mathf.Abs(ry.x) + Mathf.Abs(rz.x);
                float worldZ = Mathf.Abs(rx.z) + Mathf.Abs(ry.z) + Mathf.Abs(rz.z);
                worldR = 0.5f * Mathf.Max(worldX, worldZ);
            }

            if (worldH > maxH && worldH > 0.0001f)
            {
                float factor = maxH / worldH;
                sc *= factor;
                worldH *= factor;
                worldR *= factor;
            }
            if (worldR > maxR && worldR > 0.0001f)
            {
                float factor = maxR / worldR;
                sc *= factor;
                worldH *= factor;
            }

            finalWorldH = worldH;
            return sc;
        }

        private void Apply(float k)
        {
            if (_node == null || _node.Tr == null || _node.Mr == null) return;

            float envIn = Mathf.Lerp(0.45f, 1.0f, Mathf.Clamp01(k / 0.10f));
            float envOut = Mathf.Clamp01((1f - k) / 0.35f);
            float env = Mathf.Min(envIn, envOut * envOut * (3f - 2f * envOut));
            float alphaNow = SkillVfxArchetypeCatalog.ClampEffectAlpha(_archetype, _peakAlpha * env);
            float dissolveNow = Mathf.Clamp01((k - 0.52f) / 0.48f);

            Vector3 pos = Vector3.Lerp(_startPos, _endPos, k);
            Quaternion rot = _baseRot * Quaternion.Euler(_spinDegPerSec * _t);
            Vector3 sc = k < 0.45f
                ? Vector3.Lerp(_startScale, _midScale, k / 0.45f)
                : Vector3.Lerp(_midScale, _endScale, (k - 0.45f) / 0.55f);

            if (_useScaleCollapseFade && k > 0.78f)
            {
                float c = Mathf.Clamp01((1f - k) / 0.22f);
                sc *= c;
            }
            else if (_customShader == SkillVfxCustomShaderKind.CosmicLaserBeamHDR)
            {
                float radial = Mathf.Max(0.05f, env);
                sc = new Vector3(sc.x * radial, sc.y * radial, sc.z);
            }

            transform.position = pos;
            _node.Tr.position = pos;
            _node.Tr.rotation = rot;
            _node.Tr.localScale = sc;

            var mpb = _node.Mpb;
            mpb.Clear();

            // Propriedades padrão de fallback compatíveis com todos os templates e inspeção de testes
            mpb.SetColor("_Color", new Color(_primary.r, _primary.g, _primary.b, alphaNow));
            mpb.SetColor("_CoreColor", SkillWorldVfx.Hdr(Color.Lerp(_primary, Color.white, 0.42f), _emission * 0.75f * env));
            mpb.SetColor("_RimColor", SkillWorldVfx.Hdr(_secondary, _emission * 0.85f * env));
            mpb.SetFloat("_Alpha", alphaNow);
            mpb.SetFloat("_EmissionPower", _emission * env);
            mpb.SetFloat("_Dissolve", dissolveNow);

            switch (_customShader)
            {
                case SkillVfxCustomShaderKind.TemporalGravityDistortion:
                    mpb.SetColor("_RimColor", SkillWorldVfx.Hdr(_primary, _emission * 0.85f));
                    mpb.SetColor("_SecondaryColor", SkillWorldVfx.Hdr(_secondary, _emission * 0.80f));
                    mpb.SetFloat("_DistortionStrength", 0.055f * env);
                    mpb.SetFloat("_ChromaticSplit", 0.015f * env);
                    mpb.SetFloat("_GravitySign", _paramA);
                    mpb.SetFloat("_TimeDirection", _paramB);
                    mpb.SetFloat("_StageProgress", k);
                    mpb.SetFloat("_ClockOverlayAlpha", 0.72f * env);
                    mpb.SetFloat("_DesaturateInside", 0.28f * env);
                    if (_overrideMainTex != null) mpb.SetTexture("_ClockTex", _overrideMainTex);
                    break;

                case SkillVfxCustomShaderKind.BlackHoleEventHorizon:
                    mpb.SetColor("_PhotonRingColor", SkillWorldVfx.Hdr(_secondary, _emission * 0.90f));
                    mpb.SetColor("_RimAccentColor", SkillWorldVfx.Hdr(_accent, _emission * 0.85f));
                    mpb.SetFloat("_CoreShadowPower", 3.8f);
                    mpb.SetFloat("_PhotonRingPower", 9.5f);
                    mpb.SetFloat("_ShimmerSpeed", 3.0f);
                    mpb.SetFloat("_Intensity", Mathf.Min(2.4f, _emission) * env);
                    break;

                case SkillVfxCustomShaderKind.BlackHoleAccretionDisk:
                    mpb.SetColor("_InnerHotColor", SkillWorldVfx.Hdr(_accent, _emission * 0.90f));
                    mpb.SetColor("_MidPlasmaColor", SkillWorldVfx.Hdr(_secondary, _emission * 0.80f));
                    mpb.SetColor("_OuterHaloColor", SkillWorldVfx.Hdr(_primary, _emission * 0.70f));
                    mpb.SetFloat("_SpinSpeed", 1.45f);
                    mpb.SetFloat("_InnerRadius", 0.22f);
                    mpb.SetFloat("_OuterFade", 0.96f);
                    mpb.SetFloat("_DopplerStrength", 0.45f);
                    mpb.SetFloat("_Intensity", Mathf.Min(2.4f, _emission) * env);
                    if (_overrideMainTex != null) mpb.SetTexture("_DiskTex", _overrideMainTex);
                    break;

                case SkillVfxCustomShaderKind.WormholeSpacetime:
                    mpb.SetColor("_CoreColor", SkillWorldVfx.Hdr(_accent, _emission * 0.85f));
                    mpb.SetColor("_MidColor", SkillWorldVfx.Hdr(_primary, _emission * 0.80f));
                    mpb.SetColor("_EdgeColor", SkillWorldVfx.Hdr(_secondary, _emission * 0.75f));
                    mpb.SetColor("_GoldColor", SkillWorldVfx.Hdr(_accent, _emission * 0.70f));
                    mpb.SetFloat("_WarpIntensity", Mathf.Lerp(0.92f, 0.15f, k) * env);
                    mpb.SetFloat("_WarpSpeed", 3.4f);
                    mpb.SetFloat("_TwistAmount", 2.4f);
                    mpb.SetFloat("_FlashBloom", Mathf.Max(0f, 1f - k * 3.5f) * 0.65f);
                    break;

                case SkillVfxCustomShaderKind.WormholePortalLens:
                {
                    float openProg = k < 0.20f
                        ? Mathf.Lerp(0.35f, 1.0f, k / 0.20f)
                        : (k < 0.72f ? 1.0f : Mathf.Lerp(1.0f, 0.0f, (k - 0.72f) / 0.28f));
                    mpb.SetColor("_RimColor", SkillWorldVfx.Hdr(_primary, _emission * 0.85f));
                    mpb.SetColor("_CoreColor", SkillWorldVfx.Hdr(_secondary, _emission * 0.80f));
                    mpb.SetFloat("_DistortionStrength", 0.11f * env);
                    mpb.SetFloat("_ChromaticSplit", 0.016f * env);
                    mpb.SetFloat("_SpinSpeed", 3.0f);
                    mpb.SetFloat("_OpenProgress", Mathf.Clamp01(openProg));
                    mpb.SetFloat("_FlashBloom", Mathf.Max(0f, 1f - k * 3.0f) * 0.85f);
                    break;
                }

                case SkillVfxCustomShaderKind.MagneticSpacetimeDistortion:
                    mpb.SetColor("_MetricTint", SkillWorldVfx.Hdr(_primary, _emission * 0.80f));
                    mpb.SetFloat("_DistortionStrength", 0.045f * env);
                    mpb.SetFloat("_ChromaticSplit", 0.26f * env);
                    mpb.SetFloat("_WaveFreq", 7.5f);
                    mpb.SetFloat("_WaveSpeed", 1.5f);
                    mpb.SetFloat("_RimPower", 2.35f);
                    mpb.SetFloat("_ShimmerAlpha", alphaNow);
                    mpb.SetFloat("_GlobalWeight", env);
                    break;

                case SkillVfxCustomShaderKind.SacredGeometryField:
                    mpb.SetColor("_PrimaryColor", SkillWorldVfx.Hdr(_primary, _emission * 0.80f));
                    mpb.SetColor("_AccentGoldColor", SkillWorldVfx.Hdr(_secondary, _emission * 0.75f));
                    mpb.SetColor("_ImpactColor", SkillWorldVfx.Hdr(_accent, _emission * 0.85f));
                    mpb.SetFloat("_FieldMode", _paramA);
                    mpb.SetFloat("_FlatMandalaMode", _paramB);
                    mpb.SetFloat("_FresnelPower", 2.8f);
                    mpb.SetFloat("_PatternScale", 5.2f);
                    mpb.SetFloat("_FlowSpeed", 0.65f);
                    mpb.SetFloat("_ImpactFlash", Mathf.Max(0f, 1f - k * 2.8f) * 0.75f);
                    if (_overrideMainTex != null) mpb.SetTexture("_SacredTex", _overrideMainTex);
                    break;

                case SkillVfxCustomShaderKind.SpaceHexShield:
                    mpb.SetColor("_Color", SkillWorldVfx.Hdr(_primary, _emission * 0.80f));
                    mpb.SetColor("_ImpactColor", SkillWorldVfx.Hdr(_secondary, _emission * 0.85f));
                    mpb.SetFloat("_FresnelPower", 2.2f);
                    mpb.SetFloat("_HexTiling", 4.5f);
                    mpb.SetFloat("_ImpactFlash", Mathf.Lerp(0.85f, 0.08f, k));
                    break;

                case SkillVfxCustomShaderKind.SkillEnergyRibbon:
                    mpb.SetFloat("_MaxOpacity", _peakAlpha);
                    mpb.SetFloat("_FresnelPower", 2.6f);
                    mpb.SetVector("_VerticalFade", new Vector4(0.15f, 0.20f, 0.12f, 1f));
                    mpb.SetFloat("_WaveAmp", _paramA > 0f ? _paramA : 0.020f);
                    mpb.SetFloat("_WaveFreq", _paramB > 0f ? _paramB : 3.8f);
                    if (_overrideMainTex != null) mpb.SetTexture("_MainTex", _overrideMainTex);
                    if (_overrideNoiseTex != null) mpb.SetTexture("_NoiseTex", _overrideNoiseTex);
                    break;

                case SkillVfxCustomShaderKind.SkillGroundDynamicLayer:
                    mpb.SetColor("_PrimaryColor", SkillWorldVfx.Hdr(_primary, _emission * 0.75f));
                    mpb.SetColor("_SecondaryColor", SkillWorldVfx.Hdr(_secondary, _emission * 0.75f));
                    mpb.SetFloat("_StageProgress", k);
                    mpb.SetFloat("_RevealRadius", Mathf.Lerp(0.15f, 1.15f, Mathf.Clamp01(k * 2.2f)));
                    mpb.SetFloat("_DissolveAmount", Mathf.Clamp01((k - 0.55f) / 0.45f));
                    mpb.SetFloat("_SpinSpeed", 0.45f);
                    mpb.SetFloat("_PulseIntensity", Mathf.Min(1.85f, _emission * 0.65f));
                    if (_overrideMainTex != null) mpb.SetTexture("_MainTex", _overrideMainTex);
                    break;

                case SkillVfxCustomShaderKind.CosmicMagnetosphere:
                    mpb.SetColor("_PrimaryColor", SkillWorldVfx.Hdr(_primary, _emission * 0.80f));
                    mpb.SetColor("_AuroraColor", SkillWorldVfx.Hdr(_secondary, _emission * 0.80f));
                    mpb.SetFloat("_FlowSpeed", 0.78f);
                    mpb.SetFloat("_TilingU", 3.0f);
                    mpb.SetFloat("_TilingV", 2.0f);
                    mpb.SetFloat("_FresnelPower", 2.4f);
                    mpb.SetFloat("_AuroraStrength", 1.40f * env);
                    break;

                case SkillVfxCustomShaderKind.CosmicMineExplosion:
                    mpb.SetFloat("_Progress", Mathf.Lerp(0.02f, 0.96f, k));
                    mpb.SetFloat("_Displacement", 0.18f);
                    mpb.SetFloat("_SwirlSpeed", 3.2f);
                    mpb.SetFloat("_Intensity", _emission * env);
                    break;

                case SkillVfxCustomShaderKind.GenesisCrystal:
                    mpb.SetColor("_Tint", new Color(_primary.r, _primary.g, _primary.b, 1f));
                    mpb.SetColor("_DeepTint", new Color(_primary.r * 0.25f, _primary.g * 0.35f, _primary.b * 0.65f, 1f));
                    mpb.SetColor("_RimColor", SkillWorldVfx.Hdr(_secondary, _emission * 0.85f * env));
                    mpb.SetColor("_CloudColor", _accent);
                    mpb.SetColor("_InnerColor", SkillWorldVfx.Hdr(_accent, _emission * 0.85f * env));
                    mpb.SetFloat("_RimPower", 2.6f);
                    mpb.SetFloat("_Opacity", Mathf.Clamp(alphaNow * 0.85f, 0f, 0.55f));
                    mpb.SetFloat("_Glow", _emission * env);
                    mpb.SetFloat("_Pulse", Mathf.Max(0f, 1f - k * 2.0f));
                    mpb.SetFloat("_Facet", 0.90f);
                    break;

                case SkillVfxCustomShaderKind.LavaWolfFireball:
                    mpb.SetColor("_CoreColor", SkillWorldVfx.Hdr(_accent, _emission * 0.85f * env));
                    mpb.SetColor("_MidColor", SkillWorldVfx.Hdr(_primary, _emission * 0.80f * env));
                    mpb.SetColor("_EdgeColor", SkillWorldVfx.Hdr(_secondary, _emission * 0.75f * env));
                    mpb.SetColor("_CrustColor", new Color(0.14f, 0.05f, 0.03f, 1f));
                    mpb.SetFloat("_Intensity", _emission * 0.85f * env);
                    mpb.SetFloat("_NoiseScale", 3.2f);
                    mpb.SetFloat("_FlowSpeed", 6.0f);
                    mpb.SetFloat("_DisplaceAmp", 0.05f);
                    mpb.SetFloat("_TailStretch", 0.0f);
                    mpb.SetFloat("_LayerMode", _paramB);
                    mpb.SetFloat("_Additive", 0.22f);
                    break;

                case SkillVfxCustomShaderKind.CosmicLaserBeamHDR:
                    mpb.SetColor("_CoreColor", SkillWorldVfx.Hdr(Color.Lerp(_primary, Color.white, 0.5f), _emission * env));
                    mpb.SetColor("_GlowColor", SkillWorldVfx.Hdr(_secondary, _emission * 0.85f * env));
                    mpb.SetFloat("_BeamMode", _paramA);
                    mpb.SetFloat("_UseMainTex", 0.68f);
                    mpb.SetFloat("_CoreSharpness", 9.0f);
                    mpb.SetFloat("_AuraFalloff", 2.0f);
                    mpb.SetFloat("_ScrollSpeed", 14.0f);
                    mpb.SetFloat("_ChargePulse", Mathf.Max(0f, 1f - k * 1.8f));
                    break;

                case SkillVfxCustomShaderKind.HangarForgeHoloRing:
                    mpb.SetColor("_TintColor", SkillWorldVfx.Hdr(_primary, _emission * 0.70f));
                    mpb.SetFloat("_Intensity", Mathf.Min(2.4f, _emission) * env);
                    mpb.SetFloat("_RotateSpeed", 1.0f);
                    mpb.SetFloat("_PulseSpeed", 2.6f);
                    mpb.SetFloat("_PulseAmp", 0.20f);
                    mpb.SetFloat("_ScanStrength", 0.50f);
                    mpb.SetFloat("_ScanSpeed", 1.4f);
                    if (_overrideMainTex != null) mpb.SetTexture("_BaseMap", _overrideMainTex);
                    break;

                case SkillVfxCustomShaderKind.SobCoinRadiantAura:
                    mpb.SetColor("_CoreColor", SkillWorldVfx.Hdr(Color.white, _emission * 0.75f));
                    mpb.SetColor("_GoldColor", SkillWorldVfx.Hdr(_primary, _emission * 0.85f));
                    mpb.SetColor("_RimColor", SkillWorldVfx.Hdr(_secondary, _emission * 0.70f));
                    mpb.SetFloat("_LayerKind", _paramA);
                    mpb.SetFloat("_Intensity", Mathf.Min(2.4f, _emission));
                    mpb.SetFloat("_Fade", env);
                    mpb.SetFloat("_WhiteBias", 0.55f);
                    mpb.SetFloat("_FlowSpeed", 1.15f);
                    mpb.SetFloat("_Twist", 1.5f);
                    break;

                case SkillVfxCustomShaderKind.ToxicGroundMist:
                    mpb.SetColor("_CoreColor", new Color(_primary.r, _primary.g, _primary.b, alphaNow));
                    mpb.SetColor("_EdgeColor", new Color(_secondary.r, _secondary.g, _secondary.b, alphaNow * 0.65f));
                    mpb.SetFloat("_NoiseScale", 0.52f);
                    mpb.SetFloat("_Density", 0.72f);
                    mpb.SetFloat("_GlobalFade", env);
                    break;

                case SkillVfxCustomShaderKind.None:
                default:
                    if (_overrideMainTex != null) mpb.SetTexture("_MainTex", _overrideMainTex);
                    if (_overrideNoiseTex != null) mpb.SetTexture("_NoiseTex", _overrideNoiseTex);
                    switch (_fallbackShader)
                    {
                        case VfxShaderKind.RealityDistortionWave:
                            mpb.SetColor("_InnerTint", new Color(_secondary.r, _secondary.g, _secondary.b, alphaNow * 0.5f));
                            mpb.SetFloat("_DistortionStrength", 0.055f * env);
                            mpb.SetFloat("_ChromaticSplit", 0.012f * env);
                            mpb.SetFloat("_RingRadius", Mathf.Lerp(0.10f, 0.96f, k));
                            mpb.SetFloat("_RingThickness", 0.18f);
                            mpb.SetFloat("_RimEmission", _emission * env);
                            break;
                        case VfxShaderKind.FractalLightningArc:
                            mpb.SetFloat("_CoreWidth", 0.24f);
                            mpb.SetFloat("_FlickerHz", 26f);
                            mpb.SetFloat("_UseFlipbook", 0f);
                            mpb.SetFloat("_TravelStart", 0f);
                            mpb.SetFloat("_TravelEnd", 1f);
                            break;
                        case VfxShaderKind.RefractionOrb:
                            mpb.SetFloat("_FresnelPower", 2.4f);
                            mpb.SetFloat("_RefractionStrength", 0.036f * env);
                            mpb.SetFloat("_OverloadPulse", Mathf.Clamp01(1f - k * 1.6f));
                            break;
                        case VfxShaderKind.ShockwaveRing:
                            mpb.SetFloat("_DistortStrength", 0.05f * env);
                            break;
                        case VfxShaderKind.EnergyFresnel:
                            mpb.SetFloat("_FresnelPower", 2.5f);
                            break;
                        case VfxShaderKind.TacticalGroundField:
                            mpb.SetColor("_BorderColor", SkillWorldVfx.Hdr(_secondary, _emission * 0.80f));
                            mpb.SetColor("_AccentColor", SkillWorldVfx.Hdr(_accent, _emission * 0.75f));
                            mpb.SetFloat("_ExpandProgress", k);
                            mpb.SetFloat("_BorderWidth", 0.07f);
                            mpb.SetFloat("_SpinSpeed", 0.65f);
                            break;
                    }
                    break;
            }

            _node.Mr.SetPropertyBlock(mpb);
        }

        public void Tick(float dt)
        {
            if (_node == null) return;
            if (float.IsNaN(dt) || float.IsInfinity(dt) || dt < 0f) dt = 0f;
            _t += dt;
            Apply(Mathf.Clamp01(_t / _dur));
            if (_t >= _dur) Finish();
        }

        public void Stop()
        {
            Finish();
        }

        private void Update() => Tick(Time.deltaTime);

        private void Finish()
        {
            ReleaseNodeOnly();
            var pooled = _pooled != null ? _pooled : GetComponent<PooledVfx>();
            if (pooled != null)
            {
                if (!pooled.InPool) VfxPool.Release(pooled);
            }
            else if (Application.isPlaying) Destroy(gameObject);
            else DestroyImmediate(gameObject);
        }

        private void OnDisable()
        {
            ReleaseNodeOnly();
        }

        private void OnDestroy()
        {
            ReleaseNodeOnly();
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
