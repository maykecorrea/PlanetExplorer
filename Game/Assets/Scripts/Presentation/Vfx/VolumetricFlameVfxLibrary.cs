using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Combat;
using UnityEngine;
using UnityEngine.Rendering;

namespace PlanetDiscover.Presentation.Vfx
{
    /// <summary>
    /// Motor Reutilizável AAA de Chamas Volumétricas & Ondas Cortantes HDR:
    /// - Compartilha texturas procedurais URP-safe (sem partículas quadradas e sem asset externo):
    ///   1) Faixa de Onda Flamejante em Crescente (borda externa incandescente + estrias de plasma + línguas de fogo)
    ///   2) Bainha Contínua de Fogo na Lâmina/Pilar (scroll vertical sem costura)
    ///   3) Língua de Fogo Orgânica & Fagulha Incandescente para sistemas de partículas
    /// - Fornece spawners world-space reutilizáveis em 1 linha para qualquer uso futuro no game:
    ///   <see cref="SpawnFlameArcWave"/>, <see cref="SpawnFlameOrbitalRing"/>,
    ///   <see cref="SpawnFlameAuraFlare"/> e <see cref="SpawnFlameTrailWake"/>.
    /// </summary>
    public static class VolumetricFlameVfxLibrary
    {
        private static Shader _additiveFlameShader;
        private static Texture2D _sweepingFlameRibbonTex;
        private static Texture2D _bladeFireSheathTex;
        private static Texture2D _flameTongueParticleTex;
        private static Texture2D _emberSparkTex;
        private static Texture2D _tsubaFlareTex;

        public static Color ToCoreColor(VolumetricFlamePalette p, float alpha = 1f) =>
            new Color(p.CoreR, p.CoreG, p.CoreB, alpha);

        public static Color ToInnerColor(VolumetricFlamePalette p, float alpha = 1f) =>
            new Color(p.InnerR, p.InnerG, p.InnerB, alpha);

        public static Color ToOuterColor(VolumetricFlamePalette p, float alpha = 1f) =>
            new Color(p.OuterR, p.OuterG, p.OuterB, alpha);

        public static Shader ResolveAdditiveFlameShader()
        {
            if (_additiveFlameShader == null)
            {
                _additiveFlameShader = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                    ?? Shader.Find("Legacy Shaders/Particles/Additive")
                    ?? Shader.Find("Particles/Standard Unlit")
                    ?? Shader.Find("Sprites/Default")
                    ?? Shader.Find("Unlit/Transparent");
            }
            return _additiveFlameShader;
        }

        public static Material CreateAdditiveFlameMaterial(Texture2D texture, string materialName)
        {
            var shader = ResolveAdditiveFlameShader();
            var mat = shader != null ? new Material(shader) : new Material(Shader.Find("Sprites/Default"));
            mat.name = string.IsNullOrEmpty(materialName) ? "Mat_VolumetricFlameAdditive" : materialName;
            ConfigureAdditiveFlameMaterial(mat, texture);
            return mat;
        }

        public static void ConfigureAdditiveFlameMaterial(Material mat, Texture2D texture)
        {
            if (mat == null) return;
            if (texture != null)
            {
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", texture);
                if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", texture);
            }
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", Color.white);
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f); // Transparent
            if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 2f);     // Additive em URP Particles/Unlit (0=Alpha,1=Premultiply,2=Additive)
            if (mat.HasProperty("_SrcBlend")) mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            if (mat.HasProperty("_DstBlend")) mat.SetInt("_DstBlend", (int)BlendMode.One);
            if (mat.HasProperty("_SrcBlendAlpha")) mat.SetInt("_SrcBlendAlpha", (int)BlendMode.One);
            if (mat.HasProperty("_DstBlendAlpha")) mat.SetInt("_DstBlendAlpha", (int)BlendMode.One);
            if (mat.HasProperty("_ZWrite")) mat.SetInt("_ZWrite", 0);
            if (mat.HasProperty("_Cull")) mat.SetInt("_Cull", (int)CullMode.Off);
            if (mat.HasProperty("_ColorMode")) mat.SetFloat("_ColorMode", 0f);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.EnableKeyword("_ALPHAPREMULTIPLY_ON");
            mat.renderQueue = 3180;
        }

        /// <summary>Faixas V sem sangramento no atlas 3-camadas (256×384) da Onda Flamejante em Crescente.</summary>
        public const float AtlasCurtainVMin = 0.010f;
        public const float AtlasCurtainVMax = 0.320f;
        public const float AtlasVeinsVMin   = 0.345f;
        public const float AtlasVeinsVMax   = 0.655f;
        public const float AtlasRazorVMin   = 0.680f;
        public const float AtlasRazorVMax   = 0.990f;

        /// <summary>
        /// Atlas 256×384 em 3 bandas HDR para 1 única draw call sem shader customizado (fiel à referência visual AAA):
        /// - Banda 0 (y=0..127,   V 0.010..0.320): Cortina volumétrica profunda de chamas com borda interna ondulante e ponta em foice;
        /// - Banda 1 (y=128..255, V 0.345..0.655): Estrias radiais/diagonais luminosas de plasma varrendo da borda externa para dentro;
        /// - Banda 2 (y=256..383, V 0.680..0.990): Fio crescente branco-incandescente finíssimo na borda externa do corte!
        /// </summary>
        public static Texture2D GetSweepingFlameRibbonTexture()
        {
            if (_sweepingFlameRibbonTex != null) return _sweepingFlameRibbonTex;

            const int w = 256;
            const int bandH = 128;
            const int totalH = bandH * 3;
            const int pad = 3;
            var tex = new Texture2D(w, totalH, TextureFormat.RGBA32, false)
            {
                name = "Tex_VolumetricSweepingFlameAtlas3Band",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };

            var pixels = new Color32[w * totalH];
            for (int y = 0; y < bandH; y++)
            {
                if (y < pad || y >= bandH - pad) continue; // guarda anti-bleed entre bandas
                float v = (y - pad) / (float)(bandH - 1 - pad * 2); // 0 = empunhadura, 1 = ponta externa da onda

                // Frente em foice curva (ponta avança primeiro em u=0.015, corpo interno acompanha em arco suave — zero corte reto!)
                float uLead = 0.015f + 0.16f * Mathf.Pow(1f - v, 1.65f);
                // Recorte orgânico de línguas de fogo ondulantes na cauda (u -> 1)
                float uTail = 0.90f
                    + 0.060f * Mathf.Sin(v * Mathf.PI * 7.0f + 0.6f)
                    + 0.035f * Mathf.Sin(v * Mathf.PI * 15.0f + 2.1f);
                uTail = Mathf.Clamp(uTail, 0.70f, 0.99f);

                float outerRazor = Mathf.Exp(-Mathf.Pow((v - 0.905f) / 0.034f, 2f));
                float outerSoft = Mathf.SmoothStep(1.00f, 0.925f, v);
                float vReach = Mathf.SmoothStep(0.16f, 0.86f, v) * outerSoft;

                int row0 = y * w;
                int row1 = (bandH + y) * w;
                int row2 = (bandH * 2 + y) * w;

                for (int x = 0; x < w; x++)
                {
                    float u = x / (float)(w - 1);

                    // Borda interna viva com línguas ondulantes de fogo (sem círculo interno chapado!)
                    float vInner = 0.06f
                        + 0.11f * (0.5f + 0.5f * Mathf.Sin(u * Mathf.PI * 7.5f + 0.4f))
                        + 0.06f * (0.5f + 0.5f * Mathf.Sin(u * Mathf.PI * 16.0f - 1.1f));
                    float innerMask = Mathf.SmoothStep(vInner, vInner + 0.24f, v);

                    float leadMask = Mathf.SmoothStep(uLead, uLead + 0.055f, u);
                    float tailMask = 1f - Mathf.SmoothStep(uTail - 0.34f, uTail, u);
                    float arcEnv = leadMask * tailMask;

                    // Banda 0: Cortina profunda saturada de fogo turbulento
                    float turb = 0.5f + 0.5f * Mathf.Sin(u * 18.0f - v * 6.5f + 1.2f * Mathf.Sin(v * 9.0f + u * 5.0f));
                    float turb2 = 0.5f + 0.5f * Mathf.Cos(u * 31.0f + v * 11.0f - 0.8f * Mathf.Sin(u * 14.0f));
                    float flameDensity = (0.62f + 0.28f * turb + 0.14f * turb2) * Mathf.Pow(Mathf.Max(0f, 1f - u * 0.72f), 0.78f);
                    float curtainA = Mathf.Clamp01(flameDensity * innerMask * outerSoft * arcEnv);
                    byte c0 = (byte)Mathf.RoundToInt(Mathf.Clamp01(0.78f + 0.22f * turb) * 255f);
                    pixels[row0 + x] = new Color32(c0, c0, c0, (byte)Mathf.RoundToInt(curtainA * 255f));

                    // Banda 1: Estrias radiais/diagonais luminosas de plasma varrendo da borda externa para dentro
                    float flowPhase = u * 5.8f - Mathf.Pow(1f - v, 0.85f) * 1.45f + 0.22f * Mathf.Sin(v * 6.5f + u * 5.5f);
                    float streak1 = Mathf.Pow(0.5f + 0.5f * Mathf.Sin(flowPhase * Mathf.PI * 2.0f), 4.2f);
                    float streak2 = Mathf.Pow(0.5f + 0.5f * Mathf.Sin(flowPhase * Mathf.PI * 3.6f + 1.7f + 0.35f * Mathf.Cos(u * 11.0f)), 5.5f);
                    float veinA = Mathf.Clamp01((streak1 * 0.78f + streak2 * 0.55f) * vReach * arcEnv * (1f - u * 0.38f));
                    byte c1 = (byte)Mathf.RoundToInt(Mathf.Clamp01(0.86f + 0.14f * streak1) * 255f);
                    pixels[row1 + x] = new Color32(c1, c1, c1, (byte)Mathf.RoundToInt(veinA * 255f));

                    // Banda 2: Fio cortante crescente branco-incandescente afinando em agulha nas pontas
                    float razorEnv = Mathf.SmoothStep(0.01f, 0.07f, u) * Mathf.Pow(Mathf.Max(0f, 1f - u * 0.96f), 0.65f);
                    float razorA = Mathf.Clamp01(outerRazor * razorEnv + veinA * veinA * 0.35f);
                    pixels[row2 + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(razorA * 255f));
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            _sweepingFlameRibbonTex = tex;
            return tex;
        }

        /// <summary>
        /// Textura 128×256 tileável em V para fogo vivo envolvendo a lâmina da espada (ou pilares/escudos/portais).
        /// u = 0..1 (largura transversal da chama em torno do aço), v = 0..1 (sobe continuamente ao longo da lâmina).
        /// </summary>
        public static Texture2D GetBladeFireSheathTexture()
        {
            if (_bladeFireSheathTex != null) return _bladeFireSheathTex;

            const int w = 128;
            const int h = 256;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                name = "Tex_VolumetricBladeFireSheath",
                wrapModeU = TextureWrapMode.Clamp,
                wrapModeV = TextureWrapMode.Repeat,
                filterMode = FilterMode.Bilinear
            };

            var pixels = new Color32[w * h];
            for (int y = 0; y < h; y++)
            {
                float v = y / (float)h; // periódico [0,1) para tile perfeito em V!
                float a1 = v * Mathf.PI * 2f;
                float a2 = v * Mathf.PI * 4f;
                float a3 = v * Mathf.PI * 6f;
                float a5 = v * Mathf.PI * 10f;

                float swayCenter = 0.50f + 0.085f * Mathf.Sin(a2 + 0.3f) + 0.045f * Mathf.Cos(a3 - 0.9f);
                float flameWidth = 0.28f + 0.11f * Mathf.Sin(a1 + 1.1f) + 0.065f * Mathf.Sin(a5 + 0.6f);

                for (int x = 0; x < w; x++)
                {
                    float u = x / (float)(w - 1);
                    float dist = Mathf.Abs(u - swayCenter);

                    // Núcleo incandescente colado no aço + línguas de fogo ondulantes nas bordas
                    float lickNoise = 0.5f + 0.5f * Mathf.Sin(a3 + u * 11.0f) * Mathf.Cos(a5 - u * 7.0f);
                    float edgeDist = flameWidth * (0.72f + 0.52f * lickNoise);

                    float core = Mathf.Exp(-Mathf.Pow(dist / 0.11f, 2f));
                    float body = 1f - Mathf.SmoothStep(edgeDist * 0.25f, edgeDist, dist);
                    // Garante alpha 0 absoluto nas bordas u=0 e u=1 (zero recorte quadrado!)
                    float sideFade = Mathf.SmoothStep(0.0f, 0.10f, u) * Mathf.SmoothStep(1.0f, 0.90f, u);

                    float alpha = Mathf.Clamp01((body * (0.62f + 0.42f * lickNoise) + core * 0.58f) * sideFade);
                    float lum = Mathf.Clamp01(0.68f + core * 0.35f + lickNoise * 0.14f);

                    byte cByte = (byte)Mathf.RoundToInt(lum * 255f);
                    byte aByte = (byte)Mathf.RoundToInt(alpha * 255f);
                    pixels[y * w + x] = new Color32(cByte, cByte, cByte, aByte);
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            _bladeFireSheathTex = tex;
            return tex;
        }

        /// <summary>Textura 128×128 de língua de fogo orgânica em gota ondulada (zero bordas quadradas em partículas).</summary>
        public static Texture2D GetFlameTongueParticleTexture()
        {
            if (_flameTongueParticleTex != null) return _flameTongueParticleTex;

            const int size = 128;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "Tex_VolumetricFlameTongueParticle",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };

            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                float ny = y / (float)(size - 1); // 0 = base gordinha, 1 = ponta fina de fogo
                float sway = 0.08f * Mathf.Sin(ny * Mathf.PI * 2.5f);
                float halfW = Mathf.Lerp(0.36f, 0.04f, Mathf.Pow(ny, 0.85f)) * Mathf.SmoothStep(0.0f, 0.16f, ny);

                for (int x = 0; x < size; x++)
                {
                    float nx = x / (float)(size - 1);
                    float dx = Mathf.Abs((nx - 0.5f) - sway);
                    float normX = halfW > 0.001f ? dx / halfW : 2f;
                    float radial = Mathf.Clamp01(1f - normX * normX);
                    float tipSoft = Mathf.SmoothStep(1.0f, 0.72f, ny);
                    float baseSoft = Mathf.SmoothStep(0.0f, 0.18f, ny);
                    float wisp = 0.82f + 0.18f * Mathf.Sin(ny * 14f + nx * 9f);

                    float alpha = Mathf.Clamp01(Mathf.Pow(radial, 1.35f) * tipSoft * baseSoft * wisp);
                    float core = Mathf.Clamp01(Mathf.Pow(radial, 2.6f) * (1f - ny * 0.45f));
                    float lum = Mathf.Clamp01(0.74f + core * 0.28f);

                    byte cByte = (byte)Mathf.RoundToInt(lum * 255f);
                    byte aByte = (byte)Mathf.RoundToInt(alpha * 255f);
                    pixels[y * size + x] = new Color32(cByte, cByte, cByte, aByte);
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            _flameTongueParticleTex = tex;
            return tex;
        }

        /// <summary>Textura 64×64 de fagulha/brasa incandescente radial (sempre circular/macia).</summary>
        public static Texture2D GetEmberSparkTexture()
        {
            if (_emberSparkTex != null) return _emberSparkTex;

            const int size = 64;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "Tex_VolumetricFlameEmberSpark",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };

            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                float dy = (y / (float)(size - 1)) * 2f - 1f;
                for (int x = 0; x < size; x++)
                {
                    float dx = (x / (float)(size - 1)) * 2f - 1f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float core = Mathf.Exp(-r * r * 14f);
                    float halo = Mathf.Pow(Mathf.Clamp01(1f - r), 2.4f) * 0.72f;
                    float alpha = Mathf.Clamp01(core + halo);
                    float lum = Mathf.Clamp01(0.75f + core * 0.25f);
                    byte cByte = (byte)Mathf.RoundToInt(lum * 255f);
                    byte aByte = (byte)Mathf.RoundToInt(alpha * 255f);
                    pixels[y * size + x] = new Color32(cByte, cByte, cByte, aByte);
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            _emberSparkTex = tex;
            return tex;
        }

        /// <summary>Textura 128×128 de flare estrelado/anel de ignição na guarda (tsuba) ou em ativações radiais.</summary>
        public static Texture2D GetIgnitionFlareTexture()
        {
            if (_tsubaFlareTex != null) return _tsubaFlareTex;

            const int size = 128;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "Tex_VolumetricFlameIgnitionFlare",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };

            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                float dy = (y / (float)(size - 1)) * 2f - 1f;
                for (int x = 0; x < size; x++)
                {
                    float dx = (x / (float)(size - 1)) * 2f - 1f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float ang = Mathf.Atan2(dy, dx);
                    float ring = Mathf.Exp(-Mathf.Pow((r - 0.54f) / 0.11f, 2f)) * (0.72f + 0.28f * Mathf.Sin(ang * 8f));
                    float star = Mathf.Exp(-Mathf.Abs(dx) * 14f) * Mathf.Clamp01(1f - r) * 0.85f
                               + Mathf.Exp(-Mathf.Abs(dy) * 14f) * Mathf.Clamp01(1f - r) * 0.85f;
                    float core = Mathf.Exp(-r * r * 12f);
                    float edgeFade = Mathf.SmoothStep(1.0f, 0.82f, r);

                    float alpha = Mathf.Clamp01((core + ring * 0.85f + star * 0.65f) * edgeFade);
                    float lum = Mathf.Clamp01(0.75f + core * 0.25f);
                    byte cByte = (byte)Mathf.RoundToInt(lum * 255f);
                    byte aByte = (byte)Mathf.RoundToInt(alpha * 255f);
                    pixels[y * size + x] = new Color32(cByte, cByte, cByte, aByte);
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            _tsubaFlareTex = tex;
            return tex;
        }

        // =================================================================================================
        // SPAWNERS WORLD-SPACE REUTILIZÁVEIS (Samurai AoE/Ultimates + chefes, dashes, escudos, portais...)
        // =================================================================================================

        /// <summary>
        /// Spawna uma onda crescente volumétrica 3D de chamas varrendo o ar (mesmo visual AAA do print).
        /// Reutilizável para cortes de Samurai, cleaves de chefes, projéteis em arco e ondas de energia.
        /// </summary>
        public static VolumetricFlameWaveRunner SpawnFlameArcWave(
            Vector3 origin,
            Vector3 forward,
            float radius,
            float arcDegrees,
            VolumetricFlamePalette palette,
            float durationSeconds = 0.46f,
            float tiltDegrees = 0f,
            float travelSpeedMetersPerSec = 0f)
        {
            var go = new GameObject($"VolumetricFlameArc_{palette.Id}");
            go.hideFlags = HideFlags.DontSave;
            go.transform.position = origin;
            Vector3 flatFwd = new Vector3(forward.x, 0f, forward.z);
            if (flatFwd.sqrMagnitude < 0.0001f) flatFwd = Vector3.forward;
            go.transform.rotation = Quaternion.LookRotation(flatFwd.normalized, Vector3.up)
                * Quaternion.Euler(0f, 0f, tiltDegrees);

            var runner = go.AddComponent<VolumetricFlameWaveRunner>();
            runner.Initialize(
                VolumetricFlameShape.CrescentSlash,
                palette,
                Mathf.Max(0.8f, radius),
                Mathf.Clamp(arcDegrees, 35f, 360f),
                Mathf.Clamp(durationSeconds, 0.16f, 2.5f),
                travelSpeedMetersPerSec);
            return runner;
        }

        /// <summary>Spawna um anel orbital 360° de chamas volumétricas em torno de um ponto (buffs, AoE, escudos, portais).</summary>
        public static VolumetricFlameWaveRunner SpawnFlameOrbitalRing(
            Vector3 center,
            float radius,
            VolumetricFlamePalette palette,
            float durationSeconds = 0.58f)
        {
            var go = new GameObject($"VolumetricFlameRing_{palette.Id}");
            go.hideFlags = HideFlags.DontSave;
            go.transform.position = center;
            go.transform.rotation = Quaternion.identity;

            var runner = go.AddComponent<VolumetricFlameWaveRunner>();
            runner.Initialize(
                VolumetricFlameShape.OrbitalRing,
                palette,
                Mathf.Max(0.8f, radius),
                360f,
                Mathf.Clamp(durationSeconds, 0.20f, 3.0f),
                0f);
            return runner;
        }

        /// <summary>Spawna uma coroa/flare radial de chamas (ativações de postura, despertos, explosões de chefe).</summary>
        public static VolumetricFlameWaveRunner SpawnFlameAuraFlare(
            Vector3 center,
            float radius,
            VolumetricFlamePalette palette,
            float durationSeconds = 0.52f)
        {
            var go = new GameObject($"VolumetricFlameFlare_{palette.Id}");
            go.hideFlags = HideFlags.DontSave;
            go.transform.position = center;
            go.transform.rotation = Quaternion.identity;

            var runner = go.AddComponent<VolumetricFlameWaveRunner>();
            runner.Initialize(
                VolumetricFlameShape.AuraFlare,
                palette,
                Mathf.Max(0.7f, radius),
                360f,
                Mathf.Clamp(durationSeconds, 0.18f, 2.5f),
                0f);
            return runner;
        }

        /// <summary>Spawna uma esteira flamejante ligando dois pontos (passos espectrais, dashes, investidas).</summary>
        public static VolumetricFlameWaveRunner SpawnFlameTrailWake(
            Vector3 start,
            Vector3 end,
            VolumetricFlamePalette palette,
            float durationSeconds = 0.48f)
        {
            Vector3 delta = end - start;
            float dist = Mathf.Max(1.0f, delta.magnitude);
            Vector3 dir = delta.sqrMagnitude > 0.0001f ? delta.normalized : Vector3.forward;

            var go = new GameObject($"VolumetricFlameWake_{palette.Id}");
            go.hideFlags = HideFlags.DontSave;
            go.transform.position = Vector3.Lerp(start, end, 0.5f);
            go.transform.rotation = Quaternion.LookRotation(dir, Vector3.up);

            var runner = go.AddComponent<VolumetricFlameWaveRunner>();
            runner.Initialize(
                VolumetricFlameShape.TrailWake,
                palette,
                dist * 0.5f,
                160f,
                Mathf.Clamp(durationSeconds, 0.18f, 2.5f),
                0f);
            return runner;
        }

        /// <summary>
        /// Dispara automaticamente a forma world-space complementar correspondente à paleta da skill
        /// (CrescentSlash, OrbitalRing, AuraFlare ou TrailWake), potencializando skills de área e ultimates.
        /// </summary>
        public static VolumetricFlameWaveRunner SpawnShapeForPalette(
            VolumetricFlamePalette palette,
            Vector3 heroPos,
            Vector3 targetPos,
            float radius = 2.6f)
        {
            Vector3 fwd = targetPos - heroPos;
            fwd.y = 0f;
            if (fwd.sqrMagnitude < 0.001f) fwd = Vector3.forward;
            Vector3 center = heroPos + Vector3.up * 1.15f;

            switch (palette.DefaultShape)
            {
                case VolumetricFlameShape.OrbitalRing:
                    return SpawnFlameOrbitalRing(heroPos + Vector3.up * 0.65f, radius, palette, 0.56f);
                case VolumetricFlameShape.AuraFlare:
                    return SpawnFlameAuraFlare(heroPos + Vector3.up * 0.85f, radius * 0.92f, palette, 0.52f);
                case VolumetricFlameShape.TrailWake:
                    return SpawnFlameTrailWake(center, targetPos + Vector3.up * 1.15f, palette, 0.48f);
                default:
                    return SpawnFlameArcWave(center, fwd, radius, 175f, palette, 0.46f, tiltDegrees: -14f, travelSpeedMetersPerSec: 2.4f);
            }
        }
    }

    /// <summary>
    /// Executor world-space leve (1 malha dinâmica em 3 camadas HDR) para ondas crescentes, anéis orbitais,
    /// coroas radiais e esteiras de chama volumétrica. Zero GC por frame e destruição automática ao concluir.
    /// </summary>
    public sealed class VolumetricFlameWaveRunner : MonoBehaviour
    {
        private VolumetricFlameShape _shape;
        private VolumetricFlamePalette _palette;
        private float _radius;
        private float _arcDegrees;
        private float _duration;
        private float _travelSpeed;
        private float _elapsed;

        private Mesh _mesh;
        private Material _material;
        private Light _flashLight;

        public bool IsFinished => _elapsed >= _duration;
        public VolumetricFlameShape Shape => _shape;
        public VolumetricFlamePalette Palette => _palette;
        public int VertexCount => _mesh != null ? _mesh.vertexCount : 0;

        public void Initialize(
            VolumetricFlameShape shape,
            VolumetricFlamePalette palette,
            float radius,
            float arcDegrees,
            float durationSeconds,
            float travelSpeedMetersPerSec)
        {
            _shape = shape;
            _palette = palette;
            _radius = Mathf.Max(0.6f, radius);
            _arcDegrees = Mathf.Clamp(arcDegrees, 35f, 360f);
            _duration = Mathf.Max(0.14f, durationSeconds);
            _travelSpeed = travelSpeedMetersPerSec;
            _elapsed = 0f;

            var mf = gameObject.AddComponent<MeshFilter>();
            var mr = gameObject.AddComponent<MeshRenderer>();
            _mesh = BuildVolumetricWaveMesh(shape, palette, _radius, _arcDegrees);
            mf.sharedMesh = _mesh;

            _material = VolumetricFlameVfxLibrary.CreateAdditiveFlameMaterial(
                VolumetricFlameVfxLibrary.GetSweepingFlameRibbonTexture(),
                $"Mat_VolumetricFlameWave_{palette.Id}");
            mr.sharedMaterial = _material;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.sortingOrder = 195;

            var lightGo = new GameObject("FlameWaveLight");
            lightGo.transform.SetParent(transform, false);
            _flashLight = lightGo.AddComponent<Light>();
            _flashLight.type = LightType.Point;
            _flashLight.shadows = LightShadows.None;
            _flashLight.color = Color.Lerp(
                VolumetricFlameVfxLibrary.ToOuterColor(palette),
                VolumetricFlameVfxLibrary.ToInnerColor(palette),
                0.35f);
            _flashLight.range = Mathf.Clamp(_radius * 2.1f, 3.2f, 9.5f);
            _flashLight.intensity = 2.6f * palette.Intensity;
        }

        public void StepSimulation(float dt)
        {
            if (dt <= 0f) return;
            _elapsed += dt;
            float t = Mathf.Clamp01(_elapsed / Mathf.Max(0.05f, _duration));

            // Expansão rápida na saída + desaceleração suave e rotação/avanço cinematográfico
            float expand = _shape == VolumetricFlameShape.TrailWake
                ? 1f
                : Mathf.Lerp(0.58f, 1.24f, 1f - Mathf.Pow(1f - t, 2.4f));
            transform.localScale = new Vector3(expand, Mathf.Lerp(0.85f, 1.15f, t), expand);

            if (_travelSpeed > 0.01f)
                transform.position += transform.forward * (_travelSpeed * (1f - t * 0.55f) * dt);

            if (_shape == VolumetricFlameShape.OrbitalRing || _shape == VolumetricFlameShape.AuraFlare)
                transform.Rotate(0f, 155f * dt, 0f, Space.Self);

            float fade = t < 0.16f
                ? (t / 0.16f)
                : Mathf.Pow(Mathf.Clamp01(1f - (t - 0.16f) / 0.84f), 1.45f);

            if (_material != null)
            {
                Color tint = new Color(1f, 1f, 1f, fade);
                if (_material.HasProperty("_BaseColor")) _material.SetColor("_BaseColor", tint);
                if (_material.HasProperty("_Color")) _material.SetColor("_Color", tint);
            }
            if (_flashLight != null)
                _flashLight.intensity = 2.6f * _palette.Intensity * fade;
        }

        private void Update()
        {
            StepSimulation(Time.deltaTime);
            if (_elapsed >= _duration)
            {
                if (Application.isPlaying) Destroy(gameObject);
                else DestroyImmediate(gameObject);
            }
        }

        private void OnDestroy()
        {
            if (_mesh != null)
            {
                if (Application.isPlaying) Destroy(_mesh);
                else DestroyImmediate(_mesh);
            }
            if (_material != null)
            {
                if (Application.isPlaying) Destroy(_material);
                else DestroyImmediate(_material);
            }
        }

        private static Mesh BuildVolumetricWaveMesh(
            VolumetricFlameShape shape,
            VolumetricFlamePalette palette,
            float radius,
            float arcDegrees)
        {
            var mesh = new Mesh { name = $"Mesh_VolumetricFlame_{shape}" };
            const int segs = 28;
            var verts = new List<Vector3>((segs + 1) * 6);
            var uvs = new List<Vector2>((segs + 1) * 6);
            var cols = new List<Color>((segs + 1) * 6);
            var tris = new List<int>(segs * 36);

            Color outerCol = VolumetricFlameVfxLibrary.ToOuterColor(palette, 0.94f);
            Color innerCol = VolumetricFlameVfxLibrary.ToInnerColor(palette, 0.96f);
            Color coreCol = VolumetricFlameVfxLibrary.ToCoreColor(palette, 1.00f);

            // 3 bandas HDR sobrepostas em 1 única draw call (cortina saturada + estrias radiais + fio branco-quente!)
            AppendWaveStrip(shape, radius, arcDegrees, segs, 0.24f, 1.04f, 0.00f, outerCol, outerCol,
                VolumetricFlameVfxLibrary.AtlasCurtainVMin, VolumetricFlameVfxLibrary.AtlasCurtainVMax, verts, uvs, cols, tris);
            AppendWaveStrip(shape, radius, arcDegrees, segs, 0.24f, 1.01f, 0.025f, innerCol, Color.Lerp(innerCol, coreCol, 0.35f),
                VolumetricFlameVfxLibrary.AtlasVeinsVMin, VolumetricFlameVfxLibrary.AtlasVeinsVMax, verts, uvs, cols, tris);
            AppendWaveStrip(shape, radius, arcDegrees, segs, 0.24f, 1.00f, 0.050f, coreCol, coreCol,
                VolumetricFlameVfxLibrary.AtlasRazorVMin, VolumetricFlameVfxLibrary.AtlasRazorVMax, verts, uvs, cols, tris);

            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetColors(cols);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        private static void AppendWaveStrip(
            VolumetricFlameShape shape,
            float radius,
            float arcDegrees,
            int segs,
            float innerFrac,
            float outerFrac,
            float heightLift,
            Color innerColor,
            Color outerColor,
            float bandVMin,
            float bandVMax,
            List<Vector3> verts,
            List<Vector2> uvs,
            List<Color> cols,
            List<int> tris)
        {
            int startVertex = verts.Count;
            float halfRad = arcDegrees * 0.5f * Mathf.Deg2Rad;

            for (int i = 0; i <= segs; i++)
            {
                float u = i / (float)segs;
                Vector3 innerPos;
                Vector3 outerPos;

                if (shape == VolumetricFlameShape.TrailWake)
                {
                    float z = Mathf.Lerp(-radius, radius, u);
                    float wIn = (0.18f + 0.25f * innerFrac) * (1f - u * 0.35f);
                    float wOut = (0.95f * outerFrac) * (1f - u * 0.20f);
                    float wave = Mathf.Sin(u * Mathf.PI * 3f) * 0.14f;
                    innerPos = new Vector3(-wIn + wave, heightLift, z);
                    outerPos = new Vector3(wOut + wave, heightLift + 0.12f * outerFrac, z);
                }
                else
                {
                    float ang = Mathf.Lerp(-halfRad, halfRad, u);
                    float sinA = Mathf.Sin(ang);
                    float cosA = Mathf.Cos(ang);
                    float taper = shape == VolumetricFlameShape.OrbitalRing
                        ? 1f
                        : Mathf.Lerp(0.76f, 1.06f, Mathf.Sin(u * Mathf.PI));
                    float rIn = radius * innerFrac * taper;
                    float rOut = radius * outerFrac * taper;
                    float coneLift = shape == VolumetricFlameShape.AuraFlare ? (outerFrac * 0.65f) : (heightLift + Mathf.Sin(u * Mathf.PI) * 0.12f);

                    innerPos = new Vector3(sinA * rIn, heightLift, cosA * rIn);
                    outerPos = new Vector3(sinA * rOut, coneLift, cosA * rOut);
                }

                verts.Add(innerPos);
                verts.Add(outerPos);
                uvs.Add(new Vector2(u, bandVMin));
                uvs.Add(new Vector2(u, bandVMax));
                cols.Add(new Color(innerColor.r, innerColor.g, innerColor.b, innerColor.a * 0.85f));
                cols.Add(outerColor);
            }

            for (int i = 0; i < segs; i++)
            {
                int v0 = startVertex + i * 2;
                int v1 = v0 + 1;
                int v2 = v0 + 2;
                int v3 = v0 + 3;

                // Dupla face
                tris.Add(v0); tris.Add(v1); tris.Add(v2);
                tris.Add(v2); tris.Add(v1); tris.Add(v3);
                tris.Add(v0); tris.Add(v2); tris.Add(v1);
                tris.Add(v2); tris.Add(v3); tris.Add(v1);
            }
        }
    }
}
