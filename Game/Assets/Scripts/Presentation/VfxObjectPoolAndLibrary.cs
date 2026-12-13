using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Combat;
using UnityEngine;

namespace PlanetDiscover.Presentation
{
    public enum VfxShaderKind
    {
        ErosionSlash = 0,
        EnergyFresnel = 1,
        GroundRuneDecal = 2,
        ShockwaveRing = 3,
        TacticalGroundField = 4,
        RefractionOrb = 5,
        FractalLightningArc = 6,
        StatusOverheadSigil = 7,
        RealityDistortionWave = 8
    }

    public enum VfxMeshKind
    {
        SlashArc = 0,
        SlashDoubleCross = 1,
        RibbonSpiral = 2,
        BeamTube = 3,
        VortexFunnel = 4,
        DomeHemi = 5,
        ShockwaveTorus = 6,
        ShardSpike = 7,
        ChronoRings = 8,
        GroundDisc = 9
    }

    public enum VfxTextureKind
    {
        SlashBrush = 0,
        PierceStreak = 1,
        VoronoiEnergy = 2,
        CausticsFine = 3,
        SmokeDissolve = 4,
        FluidWisps = 5,
        LightningArc = 6,
        LightningHeavy = 7,
        AnuCircle = 8,
        QuantumClock = 9,
        ImpactStar = 10,
        ShockwaveRing = 11,
        GroundCrack = 12,
        ShatterRing = 13,
        /// <summary>VFX-20: tile hexagonal do escudo (vfx_hex_shield_alpha). Importada como máscara: o importer copia o alfa
        /// para R/G/B/A (swizzle), porque o EnergyFresnel lê o padrão no canal .r e a cor vem do _Color/_RimColor da skill.</summary>
        HexShieldMask = 14
    }

    public struct ElementVfxPalette
    {
        public Color Primary;
        public Color Secondary;
        public Color HotCore;
        public VfxTextureKind NoiseTex;
        public VfxTextureKind AccentTex;
    }

    /// <summary>
    /// Biblioteca AAA + Object Pool (Zero-GC em Combates Longos &amp; Hordas Brutais 3.0x):
    /// - Cache único das 15 Texturas Flow 512x512, 10 Meshes Blender 3.3.21 e 4 Material Templates URP WebGL2-safe.
    /// - Pool de instâncias MeshFilter/MeshRenderer + MaterialPropertyBlock (0 alocações por golpe).
    /// - Paleta oficial HDR dos 8 Elementos + Cósmico + Físico.
    /// </summary>
    public static class VfxObjectPoolAndLibrary
    {
        public static readonly string[] TextureResourcePaths =
        {
            "Textures/VFX/vfx_01_slash_brush",
            "Textures/VFX/vfx_01b_pierce_streak",
            "Textures/VFX/vfx_02_voronoi_energy",
            "Textures/VFX/vfx_02b_caustics_fine",
            "Textures/VFX/vfx_03_smoke_dissolve",
            "Textures/VFX/vfx_03b_fluid_wisps",
            "Textures/VFX/vfx_04_lightning_arc",
            "Textures/VFX/vfx_04b_lightning_heavy",
            "Textures/VFX/vfx_05_anu_circle",
            "Textures/VFX/vfx_06_quantum_clock",
            "Textures/VFX/vfx_07_impact_star",
            "Textures/VFX/vfx_07b_shockwave_ring",
            "Textures/VFX/vfx_08_ground_crack",
            "Textures/VFX/vfx_08b_shatter_ring",
            "Textures/VFX/vfx_hex_shield_alpha"
        };

        public static readonly string[] MeshResourcePaths =
        {
            "Models/VFX/vfx_slash_arc",
            "Models/VFX/vfx_slash_double_cross",
            "Models/VFX/vfx_ribbon_spiral",
            "Models/VFX/vfx_beam_tube",
            "Models/VFX/vfx_vortex_funnel",
            "Models/VFX/vfx_dome_hemi",
            "Models/VFX/vfx_shockwave_torus",
            "Models/VFX/vfx_shard_spike",
            "Models/VFX/vfx_chrono_rings",
            "Models/VFX/vfx_ground_disc"
        };

        public static readonly string[] MaterialTemplatePaths =
        {
            "VFX/Materials/Mat_VFX_ErosionSlash_Template",
            "VFX/Materials/Mat_VFX_EnergyFresnel_Template",
            "VFX/Materials/Mat_VFX_GroundRuneDecal_Template",
            "VFX/Materials/Mat_VFX_ShockwaveRing_Template",
            "VFX/Materials/Mat_VFX_TacticalGroundField_Template",
            "VFX/Materials/Mat_VFX_RefractionOrb_Template",
            "VFX/Materials/Mat_VFX_FractalLightningArc_Template",
            "VFX/Materials/Mat_VFX_StatusOverheadSigil_Template",
            "VFX/Materials/Mat_VFX_RealityDistortionWave_Template"
        };

        public static readonly string[] ShaderNames =
        {
            "PlanetDiscover/VFX/ErosionSlash",
            "PlanetDiscover/VFX/EnergyFresnel",
            "PlanetDiscover/VFX/GroundRuneDecal",
            "PlanetDiscover/VFX/ShockwaveRing",
            "PlanetDiscover/VFX/TacticalGroundField",
            "PlanetDiscover/VFX/RefractionOrb",
            "PlanetDiscover/VFX/FractalLightningArc",
            "PlanetDiscover/VFX/StatusOverheadSigil",
            "PlanetDiscover/VFX/RealityDistortionWave"
        };

        private static readonly Texture2D[] _textures = new Texture2D[TextureResourcePaths.Length];
        private static readonly Mesh[] _meshes = new Mesh[10];
        private static readonly Material[] _templates = new Material[9];
        private static readonly Stack<PooledVfxNode> _pool = new Stack<PooledVfxNode>(64);
        private static Transform _poolRoot;

        public sealed class PooledVfxNode
        {
            public GameObject Go;
            public Transform Tr;
            public MeshFilter Mf;
            public MeshRenderer Mr;
            public MaterialPropertyBlock Mpb;
        }

        public static int PooledIdleCount => _pool.Count;
        public static int TotalPoolAcquires { get; private set; }
        public static int TotalPoolReuses { get; private set; }

        public static Texture2D GetTexture(VfxTextureKind kind)
        {
            int idx = (int)kind;
            if (idx < 0 || idx >= _textures.Length) return null;
            if (_textures[idx] == null)
                _textures[idx] = Resources.Load<Texture2D>(TextureResourcePaths[idx]);
            return _textures[idx];
        }

        public static Mesh GetMesh(VfxMeshKind kind)
        {
            int idx = (int)kind;
            if (idx < 0 || idx >= _meshes.Length) return null;
            if (_meshes[idx] == null)
            {
                var prefab = Resources.Load<GameObject>(MeshResourcePaths[idx]);
                if (prefab != null)
                {
                    var mf = prefab.GetComponentInChildren<MeshFilter>();
                    if (mf != null) _meshes[idx] = mf.sharedMesh;
                }
                if (_meshes[idx] == null)
                    _meshes[idx] = Resources.Load<Mesh>(MeshResourcePaths[idx]);
            }
            return _meshes[idx];
        }

        public static Material GetTemplateMaterial(VfxShaderKind kind)
        {
            int idx = (int)kind;
            if (idx < 0 || idx >= _templates.Length) return null;
            if (_templates[idx] == null)
            {
                _templates[idx] = Resources.Load<Material>(MaterialTemplatePaths[idx]);
                if (_templates[idx] == null)
                {
                    Shader sh = Shader.Find(ShaderNames[idx])
                        ?? Shader.Find("Universal Render Pipeline/Particles/Unlit")
                        ?? Shader.Find("Sprites/Default");
                    if (sh != null)
                    {
                        _templates[idx] = new Material(sh);
                        _templates[idx].name = $"RuntimeFallback_{kind}";
                    }
                }
            }
            return _templates[idx];
        }

        public static PooledVfxNode AcquireMeshNode(VfxMeshKind meshKind, VfxShaderKind shaderKind, Transform parent = null)
        {
            TotalPoolAcquires++;
            PooledVfxNode node = null;
            while (_pool.Count > 0)
            {
                var candidate = _pool.Pop();
                if (candidate != null && candidate.Go != null)
                {
                    node = candidate;
                    TotalPoolReuses++;
                    break;
                }
            }

            if (node == null)
            {
                var go = new GameObject("PooledVfxMesh");
                node = new PooledVfxNode
                {
                    Go = go,
                    Tr = go.transform,
                    Mpb = new MaterialPropertyBlock()
                };
                EnsureMeshAxis(node, meshKind);
            }
            else
            {
                EnsureMeshAxis(node, meshKind);
            }

            node.Mf.sharedMesh = GetMesh(meshKind);
            node.Mr.sharedMaterial = GetTemplateMaterial(shaderKind);
            node.Mpb.Clear();
            node.Mr.SetPropertyBlock(node.Mpb);
            node.Tr.SetParent(parent, false);
            node.Tr.localPosition = Vector3.zero;
            node.Tr.localRotation = Quaternion.identity;
            node.Tr.localScale = Vector3.one;
            node.Go.SetActive(true);
            return node;
        }


        /// <summary>
        /// A malha fica num filho MeshAxis com a correção Z-up→Y-up. O transform do nó
        /// (posição, escala, spin em Y) continua no espaço do mundo, sem tombamento.
        /// </summary>
        private static void EnsureMeshAxis(PooledVfxNode node, VfxMeshKind kind)
        {
            Transform axis = node.Tr.Find("MeshAxis");
            if (axis == null)
            {
                var axisGo = new GameObject("MeshAxis");
                axis = axisGo.transform;
                axis.SetParent(node.Tr, false);

                var existingMf = node.Go.GetComponent<MeshFilter>();
                var existingMr = node.Go.GetComponent<MeshRenderer>();
                if (existingMf != null)
                {
                    var mf = axisGo.AddComponent<MeshFilter>();
                    mf.sharedMesh = existingMf.sharedMesh;
                    UnityEngine.Object.DestroyImmediate(existingMf);
                }
                else axisGo.AddComponent<MeshFilter>();

                if (existingMr != null)
                {
                    var mr = axisGo.AddComponent<MeshRenderer>();
                    mr.sharedMaterial = existingMr.sharedMaterial;
                    mr.shadowCastingMode = existingMr.shadowCastingMode;
                    mr.receiveShadows = existingMr.receiveShadows;
                    UnityEngine.Object.DestroyImmediate(existingMr);
                }
                else
                {
                    var mr = axisGo.AddComponent<MeshRenderer>();
                    mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    mr.receiveShadows = false;
                }
            }

            axis.localPosition = Vector3.zero;
            axis.localScale = Vector3.one;
            axis.localRotation = VfxMeshBasis.CorrectionRotation(kind);
            node.Mf = axis.GetComponent<MeshFilter>();
            node.Mr = axis.GetComponent<MeshRenderer>();
            if (node.Mr != null)
            {
                node.Mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                node.Mr.receiveShadows = false;
            }
        }

        public static void ReleaseMeshNode(PooledVfxNode node)
        {
            if (node == null || node.Go == null) return;
            if (!Application.isPlaying)
            {
                UnityEngine.Object.DestroyImmediate(node.Go);
                return;
            }

            if (_poolRoot == null)
            {
                var rootGo = new GameObject("_PlanetDiscover_VfxObjectPool");
                UnityEngine.Object.DontDestroyOnLoad(rootGo);
                _poolRoot = rootGo.transform;
            }

            if (_pool.Count >= 96)
            {
                UnityEngine.Object.Destroy(node.Go);
                return;
            }

            node.Go.SetActive(false);
            node.Tr.SetParent(_poolRoot, false);
            _pool.Push(node);
        }

        /// <summary>
        /// Paleta oficial HDR dos 8 Elementos + Cósmico + Físico de Planet Discover (calibrada para ACES + Bloom!).
        /// </summary>
        public static ElementVfxPalette GetElementVfxPalette(ElementType element)
        {
            switch (element)
            {
                case ElementType.Fire:
                    return new ElementVfxPalette
                    {
                        Primary = new Color(1.00f, 0.36f, 0.08f, 1f),
                        Secondary = new Color(1.00f, 0.78f, 0.18f, 1f),
                        HotCore = new Color(3.4f, 2.5f, 1.4f, 1f),
                        NoiseTex = VfxTextureKind.SmokeDissolve,
                        AccentTex = VfxTextureKind.ImpactStar
                    };
                case ElementType.Ice:
                    return new ElementVfxPalette
                    {
                        Primary = new Color(0.42f, 0.88f, 1.00f, 1f),
                        Secondary = new Color(0.78f, 0.96f, 1.00f, 1f),
                        HotCore = new Color(2.4f, 3.0f, 3.4f, 1f),
                        NoiseTex = VfxTextureKind.VoronoiEnergy,
                        AccentTex = VfxTextureKind.ShatterRing
                    };
                case ElementType.Lightning:
                    return new ElementVfxPalette
                    {
                        Primary = new Color(0.56f, 0.78f, 1.00f, 1f),
                        Secondary = new Color(1.00f, 0.94f, 0.42f, 1f),
                        HotCore = new Color(3.2f, 3.3f, 3.8f, 1f),
                        NoiseTex = VfxTextureKind.LightningArc,
                        AccentTex = VfxTextureKind.LightningHeavy
                    };
                case ElementType.Water:
                    return new ElementVfxPalette
                    {
                        Primary = new Color(0.10f, 0.68f, 1.00f, 1f),
                        Secondary = new Color(0.36f, 0.96f, 0.94f, 1f),
                        HotCore = new Color(1.8f, 2.9f, 3.2f, 1f),
                        NoiseTex = VfxTextureKind.CausticsFine,
                        AccentTex = VfxTextureKind.FluidWisps
                    };
                case ElementType.Wind:
                    return new ElementVfxPalette
                    {
                        Primary = new Color(0.24f, 0.96f, 0.66f, 1f),
                        Secondary = new Color(0.72f, 1.00f, 0.88f, 1f),
                        HotCore = new Color(2.0f, 3.2f, 2.6f, 1f),
                        NoiseTex = VfxTextureKind.FluidWisps,
                        AccentTex = VfxTextureKind.ShockwaveRing
                    };
                case ElementType.Earth:
                    return new ElementVfxPalette
                    {
                        Primary = new Color(0.92f, 0.62f, 0.22f, 1f),
                        Secondary = new Color(0.68f, 0.46f, 0.18f, 1f),
                        HotCore = new Color(3.0f, 2.2f, 1.1f, 1f),
                        NoiseTex = VfxTextureKind.GroundCrack,
                        AccentTex = VfxTextureKind.ShatterRing
                    };
                case ElementType.Light:
                    return new ElementVfxPalette
                    {
                        Primary = new Color(1.00f, 0.88f, 0.40f, 1f),
                        Secondary = new Color(1.00f, 0.98f, 0.82f, 1f),
                        HotCore = new Color(3.6f, 3.4f, 2.6f, 1f),
                        NoiseTex = VfxTextureKind.AnuCircle,
                        AccentTex = VfxTextureKind.ImpactStar
                    };
                case ElementType.Dark:
                    return new ElementVfxPalette
                    {
                        Primary = new Color(0.68f, 0.20f, 0.98f, 1f),
                        Secondary = new Color(0.96f, 0.18f, 0.48f, 1f),
                        HotCore = new Color(2.8f, 1.4f, 3.2f, 1f),
                        NoiseTex = VfxTextureKind.SmokeDissolve,
                        AccentTex = VfxTextureKind.VoronoiEnergy
                    };
                case ElementType.Cosmic:
                    return new ElementVfxPalette
                    {
                        Primary = new Color(0.22f, 0.92f, 1.00f, 1f),
                        Secondary = new Color(0.98f, 0.78f, 0.28f, 1f),
                        HotCore = new Color(3.0f, 3.2f, 3.6f, 1f),
                        NoiseTex = VfxTextureKind.QuantumClock,
                        AccentTex = VfxTextureKind.AnuCircle
                    };
                default:
                    return new ElementVfxPalette
                    {
                        Primary = new Color(0.86f, 0.94f, 1.00f, 1f),
                        Secondary = new Color(1.00f, 0.84f, 0.42f, 1f),
                        HotCore = new Color(3.2f, 3.2f, 3.2f, 1f),
                        NoiseTex = VfxTextureKind.SlashBrush,
                        AccentTex = VfxTextureKind.ImpactStar
                    };
            }
        }

        private static readonly Material[] _microParticleMats = new Material[5];
        private static AnimationCurve _sparkSizeCurve;

        /// <summary>
        /// Retorna material procedural URP (PlanetDiscover/VFX/SkillMicroParticle) em cache para partículas AAA sem bordas quadradas:
        /// 0 = Orb/Ember suave, 1 = Razor Spark/Agulha de Faísca (Stretch), 2 = Estrela/Cristal 4 pontas,
        /// 3 = Filete Aerodinâmico (Chuva/Vento/Gravidade), 4 = Névoa/Esporo Orgânico Volumétrico.
        /// </summary>
        public static Material GetMicroParticleMaterial(int shapeMode)
        {
            int idx = Mathf.Clamp(shapeMode, 0, _microParticleMats.Length - 1);
            if (_microParticleMats[idx] != null) return _microParticleMats[idx];

            Shader sh = Shader.Find("PlanetDiscover/VFX/SkillMicroParticle")
                ?? Resources.Load<Shader>("Shaders/VFX/VFX_SkillMicroParticle");
            if (sh != null && sh.isSupported)
            {
                var mat = new Material(sh) { name = $"MAT_SkillMicroParticle_Mode{idx}" };
                mat.SetFloat("_ShapeMode", idx);
                mat.SetColor("_Color", Color.white);
                switch (idx)
                {
                    case 1: // Razor Spark / Comet Needle
                        mat.SetFloat("_EmissionPower", 1.48f);
                        mat.SetFloat("_CoreBoost", 1.35f);
                        mat.SetFloat("_Softness", 2.0f);
                        mat.SetFloat("_TwinkleSpeed", 0.0f);
                        break;
                    case 2: // Diamond Starlight / Frost Crystal
                        mat.SetFloat("_EmissionPower", 1.40f);
                        mat.SetFloat("_CoreBoost", 1.15f);
                        mat.SetFloat("_Softness", 2.2f);
                        mat.SetFloat("_TwinkleSpeed", 5.2f);
                        break;
                    case 3: // Aerodynamic Wind / Rain / Gravity Streak
                        mat.SetFloat("_EmissionPower", 1.32f);
                        mat.SetFloat("_CoreBoost", 0.95f);
                        mat.SetFloat("_Softness", 2.0f);
                        mat.SetFloat("_TwinkleSpeed", 0.0f);
                        break;
                    case 4: // Soft Volumetric Dust / Spore Wisp
                        mat.SetFloat("_EmissionPower", 0.92f);
                        mat.SetFloat("_CoreBoost", 0.35f);
                        mat.SetFloat("_Softness", 1.8f);
                        mat.SetFloat("_TwinkleSpeed", 1.6f);
                        break;
                    default: // Mode 0: Soft Luminous Ember / Stardust Orb
                        mat.SetFloat("_EmissionPower", 1.28f);
                        mat.SetFloat("_CoreBoost", 0.95f);
                        mat.SetFloat("_Softness", 2.2f);
                        mat.SetFloat("_TwinkleSpeed", 3.4f);
                        break;
                }
                _microParticleMats[idx] = mat;
                return mat;
            }

            // Fallback seguro caso o shader procedural não esteja compilado no ambiente: textura radial pré-multiplicada (nunca quadrado!)
            var fallback = SkillWorldVfx.MaterialFor(AetherMagicArtEffect3DController.GetSoftGlowTexture(), additive: true);
            if (fallback != null) _microParticleMats[idx] = fallback;
            return fallback;
        }

        /// <summary>
        /// Spawna um burst curto de faíscas HDR Shuriken AAA (100% compatível com WebGL2) com agulhas luminosas nítidas,
        /// gravidade, arrasto e afilamento progressivo — ZERO quadrados ou barras esticadas de ShockwaveRing!
        /// </summary>
        public static ParticleSystem SpawnHdrSparkBurst(Transform parent, Vector3 localPos, Color hdrColor, int count = 18, float speed = 5.5f, float size = 0.22f)
        {
            // Sem pai (impactos no mundo): vem do VfxPool e volta sozinho ao terminar (sem Instantiate/Destroy no combate).
            bool pooledSpawn = parent == null;
            GameObject go;
            ParticleSystem ps;
            if (pooledSpawn)
            {
                var pooled = VfxPool.Acquire("hdr_sparks", () => new GameObject("AAA_HdrSparks", typeof(ParticleSystem)));
                pooled.SetSafetyLifetime(0.75f + 0.62f + 0.6f);
                go = pooled.gameObject;
                go.transform.position = localPos;
                ps = go.GetComponent<ParticleSystem>();
                ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                count = VfxQuality.Count(count);
            }
            else
            {
                go = new GameObject("AAA_HdrSparks");
                go.transform.SetParent(parent, false);
                go.transform.localPosition = localPos;
                ps = go.AddComponent<ParticleSystem>();
            }
            var main = ps.main;
            main.loop = false;
            main.duration = 0.75f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.24f, 0.56f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.45f, speed);
            float clampedSize = Mathf.Clamp(size, 0.06f, 0.28f);
            main.startSize = new ParticleSystem.MinMaxCurve(clampedSize * 0.45f, clampedSize * 0.92f);
            Color baseSpark = new Color(Mathf.Clamp(hdrColor.r, 0f, 1.35f), Mathf.Clamp(hdrColor.g, 0f, 1.35f), Mathf.Clamp(hdrColor.b, 0f, 1.35f), 1f);
            Color hotTip = Color.Lerp(baseSpark, Color.white, 0.35f);
            main.startColor = new ParticleSystem.MinMaxGradient(hotTip, baseSpark);
            main.gravityModifier = 0.72f;
            main.maxParticles = Math.Max(24, count);
            main.playOnAwake = true;
            // Corrige vazamento: o burst não-loop agora se destrói sozinho ao terminar (antes ficava na cena para sempre).
            main.stopAction = pooledSpawn ? ParticleSystemStopAction.Callback : ParticleSystemStopAction.Destroy;

            var emission = ps.emission;
            emission.enabled = true;
            emission.rateOverTime = 0f;
            emission.burstCount = 1;
            emission.SetBurst(0, new ParticleSystem.Burst(0f, (short)count));

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.22f;

            var colLife = ps.colorOverLifetime;
            colLife.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(baseSpark, 0.35f), new GradientColorKey(baseSpark * 0.45f, 1f) },
                new[] { new GradientAlphaKey(0.95f, 0f), new GradientAlphaKey(0.88f, 0.40f), new GradientAlphaKey(0f, 1f) });
            colLife.color = new ParticleSystem.MinMaxGradient(grad);

            if (_sparkSizeCurve == null)
                _sparkSizeCurve = new AnimationCurve(new Keyframe(0f, 0.85f), new Keyframe(0.18f, 1.0f), new Keyframe(1f, 0.12f));
            var sizeLife = ps.sizeOverLifetime;
            sizeLife.enabled = true;
            sizeLife.size = new ParticleSystem.MinMaxCurve(1f, _sparkSizeCurve);

            var rend = go.GetComponent<ParticleSystemRenderer>();
            rend.renderMode = ParticleSystemRenderMode.Stretch;
            rend.velocityScale = 0.052f;
            rend.lengthScale = 1.65f;
            var mat = GetMicroParticleMaterial(1);
            if (mat != null) rend.sharedMaterial = mat;
            rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            rend.receiveShadows = false;

            ps.Play();
            // Rede de segurança (ex.: sistema pausado por hit-stop/timeScale): destrói após duração + vida máx.
            if (!pooledSpawn && Application.isPlaying) UnityEngine.Object.Destroy(go, 0.75f + 0.62f + 0.6f);
            return ps;
        }
    }
}
