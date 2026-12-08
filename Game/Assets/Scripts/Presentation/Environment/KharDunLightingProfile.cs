using System;
using System.Collections.Generic;
using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// LUZ AAA da Fase 1 (Khar-Dûn) — dados e contas puras (testáveis no EditMode, sem cena).
    /// Regra de ouro (contra a "luz poluída"): toda luz tem uma fonte visível (fogo, lanterna, cristal, lava);
    /// pouca luz forte, o resto é escuro; nada de "fill" colorido sem fonte; o brilho vem de emissão + bloom
    /// com limiar alto (só núcleo/borda passam), não de dezenas de pontuais.
    /// </summary>
    public static class KharDunLightingProfile
    {
        // ---------------------------------------------------------------------------------
        // ORÇAMENTO
        // ---------------------------------------------------------------------------------
        /// <summary>Pontuais de cenário com sombra ao mesmo tempo (PC). Sombra de pontual = 6 fatias no atlas 4096.</summary>
        public const int MaxShadowedDesktop = 1;
        /// <summary>Distância padrão (m) do herói até um fogo para ele ganhar sombra.</summary>
        public const float DefaultShadowDistance = 14f;
        /// <summary>Teto de lanternas novas por cena de caverna (o orçamento de 12 ativas continua mandando).</summary>
        public const int MaxLanternsB = 7;
        public const int MaxLanternsC = 9;
        /// <summary>Espaço mínimo (m) entre lanternas/fontes quentes: poças de luz com escuro entre elas (Diablo).</summary>
        public const float LanternSpacing = 11f;

        // ---------------------------------------------------------------------------------
        // TIPOS DE LUZ (cor em hex no PLANO_LUZ_AAA.md)
        // ---------------------------------------------------------------------------------
        public struct LightPreset
        {
            public Color Color;
            public float Intensity;
            public float Range;
            public KharDunEnvLight.Mode Mode;
            public float Priority;
            public bool AllowShadows;
            public float ShadowDistance;
        }

        // 06/12 (Mayke: "luz maior nos cristais ... ao ponto de iluminar os monstros, e nos fogos"): cristal e fogo
        // ILUMINAM a cena. Valores medidos na câmera tática (URP: irradiância = I·janela/d²) para acender monstro/herói
        // a 6–10 m da fonte sem estourar o chão perto dela. O KharDunSourceLightRig aplica estes pisos no load do mapa.

        /// <summary>Altura (m) da luz de cristal acima do chão do cristal: poça larga, sem ponto quente embaixo.</summary>
        public const float CrystalLightHeight = 3.0f;
        /// <summary>Altura (m) da luz do fogo acima da base da fogueira/braseiro.</summary>
        public const float FireLightHeight = 2.2f;

        /// <summary>Fogueira (nave/acampamento): laranja quente #FF9A4D.</summary>
        public static readonly LightPreset Campfire = new LightPreset
        {
            Color = Hex(0xFF9A4D), Intensity = 16.0f, Range = 12.0f, Mode = KharDunEnvLight.Mode.Fire,
            Priority = 2.5f, AllowShadows = true, ShadowDistance = DefaultShadowDistance
        };

        /// <summary>Lanterna de mina: ~2200K (#FF9227). Alcance 9 m (antes 5: a poça parava antes do monstro ao lado); a lâmpada fica a ~2,5 m do chão.</summary>
        public static readonly LightPreset CaveLantern = new LightPreset
        {
            Color = Hex(0xFF9227), Intensity = 16.0f, Range = 9.0f, Mode = KharDunEnvLight.Mode.Torch,
            Priority = 2.2f, AllowShadows = true, ShadowDistance = 11f
        };

        /// <summary>Cristal: luz fria #5CCBFF que acende monstro e herói em volta (antes 1,6/5,5 só "lambia" o chão).</summary>
        public static readonly LightPreset Crystal = new LightPreset
        {
            Color = Hex(0x5CCBFF), Intensity = 22.0f, Range = 12.0f, Mode = KharDunEnvLight.Mode.CrystalPulse,
            Priority = 1.6f, AllowShadows = false, ShadowDistance = 0f
        };

        /// <summary>Rebote da lava no chão (arena do boss): #FF6A2B, flicker lento.</summary>
        public static readonly LightPreset MagmaBounce = new LightPreset
        {
            Color = Hex(0xFF6A2B), Intensity = 4.2f, Range = 11f, Mode = KharDunEnvLight.Mode.Magma,
            Priority = 1.8f, AllowShadows = false, ShadowDistance = 0f
        };

        /// <summary>Quantas luzes de rebote da lava ficam (o resto sai: 8 laranjas somadas lavavam a arena).</summary>
        public const int MaxMagmaBounceLights = 4;

        // ---------------------------------------------------------------------------------
        // FLICKER / PULSO (puros)
        // ---------------------------------------------------------------------------------
        /// <summary>
        /// Um único flicker de fogo. Fogueira: curva aprovada em feat/light-sources-pass (0,85–1,15 da intensidade,
        /// duas oitavas). Tocha/lanterna: 0,90–1,06, um pouco mais rápida. <paramref name="ember"/> 0..1 = quanto
        /// a chama "baixou" (usado para puxar a cor para o vermelho).
        /// </summary>
        public static void FireFlicker(float seed, float time, bool torch, out float intensityMul, out float rangeMul, out float ember)
        {
            if (torch)
            {
                float t = time * 1.4f;
                float n1 = Mathf.PerlinNoise(seed, t * 2.1f);
                float n2 = Mathf.PerlinNoise(seed + 31.7f, t * 6.3f);
                float n3 = Mathf.PerlinNoise(seed + 57.1f, t * 13.7f);
                float f = Mathf.Clamp01(n1 * 0.50f + n2 * 0.33f + n3 * 0.17f);
                intensityMul = 0.90f + 0.16f * f;
                rangeMul = 0.98f + 0.04f * f;
                ember = 1f - f;
            }
            else
            {
                float n = Mathf.PerlinNoise(seed, time * 7.3f) * 0.62f + Mathf.PerlinNoise(seed + 31.7f, time * 17.9f) * 0.38f;
                n = Mathf.Clamp01(n);
                // flicker sutil (±15%): fogo vivo sem "pisca-pisca" de lâmpada (aprovado no passe de fontes de luz)
                intensityMul = 0.85f + 0.30f * n;
                rangeMul = 0.96f + 0.06f * n;
                ember = 1f - n;
            }
        }

        /// <summary>Pulso 0..1 do cristal. Mesma fase/velocidade do shader PD_KharDunCrystalFaceted e de <see cref="KharDunEnvLight.CrystalPulse01"/>.</summary>
        public static float CrystalPulse(float seed, float time) =>
            0.5f + 0.5f * Mathf.Sin(time * KharDunEnvLight.CrystalPulseSpeed + seed);

        /// <summary>Semente por posição — igual no C# e no shader (abs(x*12.9898 + z*78.233) mod 97).</summary>
        public static float SeedFromPosition(Vector3 p) => Mathf.Abs(p.x * 12.9898f + p.z * 78.233f) % 97f;

        /// <summary>Cor de "brasa" para onde o fogo puxa quando baixa (mesma luminância relativa, mais vermelha).</summary>
        public static Color EmberTint(Color c) => new Color(c.r, c.g * 0.78f, c.b * 0.55f, c.a);

        // ---------------------------------------------------------------------------------
        // ORÇAMENTO (puro): quem liga e quem ganha sombra
        // ---------------------------------------------------------------------------------
        public struct BudgetInput
        {
            public float Distance;
            public float Priority;
            public float CullDistance;
            public bool AllowShadows;
            public float ShadowDistance;
        }

        private static readonly List<int> OrderBuffer = new List<int>(64);
        private static readonly List<float> KeyBuffer = new List<float>(64);

        /// <summary>
        /// Liga as <paramref name="maxActive"/> luzes de menor chave (distância / prioridade) dentro do alcance de corte;
        /// entre as ligadas, as <paramref name="maxShadowed"/> primeiras com sombra permitida e perto o bastante ganham sombra.
        /// Devolve quantas ficaram ligadas.
        /// </summary>
        public static int SelectBudget(IReadOnlyList<BudgetInput> lights, int maxActive, int maxShadowed, bool[] activeOut, bool[] shadowOut)
        {
            if (lights == null) return 0;
            int n = lights.Count;
            if (activeOut == null || activeOut.Length < n) throw new ArgumentException("activeOut pequeno demais");
            if (shadowOut == null || shadowOut.Length < n) throw new ArgumentException("shadowOut pequeno demais");

            OrderBuffer.Clear();
            KeyBuffer.Clear();
            for (int i = 0; i < n; i++)
            {
                activeOut[i] = false;
                shadowOut[i] = false;
                KeyBuffer.Add(float.MaxValue);
                var l = lights[i];
                if (l.Distance > l.CullDistance) continue;
                KeyBuffer[i] = l.Distance / Mathf.Max(0.1f, l.Priority);
                OrderBuffer.Add(i);
            }
            OrderBuffer.Sort((a, b) =>
            {
                int c = KeyBuffer[a].CompareTo(KeyBuffer[b]);
                return c != 0 ? c : a.CompareTo(b); // estável: empate não troca de quadro em quadro
            });

            int active = 0, shadowed = 0;
            for (int k = 0; k < OrderBuffer.Count && active < maxActive; k++)
            {
                int i = OrderBuffer[k];
                activeOut[i] = true;
                active++;
                var l = lights[i];
                if (shadowed < maxShadowed && l.AllowShadows && l.Distance <= l.ShadowDistance)
                {
                    shadowOut[i] = true;
                    shadowed++;
                }
            }
            return active;
        }

        // ---------------------------------------------------------------------------------
        // PÓS POR ZONA (Bloom + Tonemapping). Exposição/saturação/contraste/vinheta ficam no KharDunZoneAtmosphere.
        // ---------------------------------------------------------------------------------
        [Serializable]
        public struct PostKey
        {
            public string Name;
            public float AxisValue;
            public float BloomThreshold;
            public float BloomIntensity;
            [Range(0f, 1f)] public float BloomScatter;
            public Color BloomTint;

            public static PostKey Lerp(PostKey a, PostKey b, float t)
            {
                t = Mathf.Clamp01(t);
                return new PostKey
                {
                    Name = t < 0.5f ? a.Name : b.Name,
                    AxisValue = Mathf.Lerp(a.AxisValue, b.AxisValue, t),
                    BloomThreshold = Mathf.Lerp(a.BloomThreshold, b.BloomThreshold, t),
                    BloomIntensity = Mathf.Lerp(a.BloomIntensity, b.BloomIntensity, t),
                    BloomScatter = Mathf.Lerp(a.BloomScatter, b.BloomScatter, t),
                    BloomTint = Color.Lerp(a.BloomTint, b.BloomTint, t)
                };
            }
        }

        public enum Scene { A, B, C }

        private static PostKey Key(string n, float axis, float thr, float inten, float scatter, int tintHex) => new PostKey
        {
            Name = n, AxisValue = axis, BloomThreshold = thr, BloomIntensity = inten, BloomScatter = scatter, BloomTint = Hex(tintHex)
        };

        /// <summary>
        /// Chaves de pós por cena no eixo X do mundo (mesmo eixo do KharDunZoneAtmosphere).
        /// A (entardecer, AAA Fase 1): limiar 1,48 / 0,24 / 0,44 no deserto e só abre um pouco na entrada da caverna.
        /// B/C (cavernas): limiar mais baixo (1,05–1,15) para lanterna/cristal/lava brilharem, intensidade contida.
        /// C boss: limiar 1,0, scatter maior e tint quente (calor da lava).
        /// </summary>
        public static PostKey[] PostKeysFor(Scene s)
        {
            switch (s)
            {
                case Scene.A:
                    return new[]
                    {
                        // AAA Fase 1 (08/12): limiar 1,42 -> 1,48 no deserto (sol âmbar + areia clara não "lavam" no bloom)
                        Key("A1_NaveCaida", 24f, 1.48f, 0.24f, 0.44f, 0xFFFFFF),
                        Key("A2_Trilhas", 110f, 1.48f, 0.24f, 0.44f, 0xFFFFFF),
                        Key("A4_EntradaCaverna", 208f, 1.30f, 0.28f, 0.50f, 0xEAF4FF)
                    };
                case Scene.B:
                    return new[]
                    {
                        Key("B_CavernaFunda", 20f, 1.10f, 0.34f, 0.58f, 0xE3F0FF),
                        Key("B_CavernaEntrada", 66f, 1.15f, 0.30f, 0.55f, 0xEEF4FF)
                    };
                default:
                    return new[]
                    {
                        Key("C_BossMagma", 12f, 1.00f, 0.42f, 0.62f, 0xFFE0C4),
                        Key("C_Corredor", 30f, 1.10f, 0.34f, 0.56f, 0xF2EEFF),
                        Key("C_CidadeKoor", 62f, 1.08f, 0.34f, 0.56f, 0xFFF0E0),
                        Key("C_EntradaPortal", 86f, 1.10f, 0.34f, 0.58f, 0xE6EEFF)
                    };
            }
        }

        /// <summary>Interpola as chaves (ordenadas por AxisValue) com smoothstep — sem degrau na troca de zona.</summary>
        public static PostKey EvaluatePost(PostKey[] keys, float axisValue)
        {
            if (keys == null || keys.Length == 0) return default;
            if (keys.Length == 1 || axisValue <= keys[0].AxisValue) return keys[0];
            int last = keys.Length - 1;
            if (axisValue >= keys[last].AxisValue) return keys[last];
            for (int i = 0; i < last; i++)
            {
                var k0 = keys[i];
                var k1 = keys[i + 1];
                if (axisValue < k0.AxisValue || axisValue > k1.AxisValue) continue;
                float t = (axisValue - k0.AxisValue) / Mathf.Max(0.001f, k1.AxisValue - k0.AxisValue);
                t = t * t * (3f - 2f * t);
                return PostKey.Lerp(k0, k1, t);
            }
            return keys[last];
        }

        // ---------------------------------------------------------------------------------
        // Ar de caverna B/C: permanece nos níveis aprovados de feat/light-sources-pass (a0d46f9).
        // Não escurecer ambiente/sol/exposição — isso apagava o braseiro do Koor e as poças quentes da cidade.
        // ---------------------------------------------------------------------------------
        public static KharDunAtmosphereKey LanternLitCaveKey(KharDunAtmosphereKey k) => k;

        // ---------------------------------------------------------------------------------
        public static Color Hex(int rgb)
        {
            return new Color(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f, 1f);
        }
    }
}
