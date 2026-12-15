using System;
using PlanetDiscover.Core.Story;
using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// FASE 1 AAA (Khar-Dûn Cenário A) — dados e contas puras do horizonte aberto em camadas e da luz/cor limpa.
    /// Testável no EditMode (sem cena). Quem aplica é o <see cref="KharDunPhase1Skyline"/>.
    /// Ideia: o paredão de cratera (10–46 m, textura repetida) vira uma borda baixa de cinza; atrás dela uma planície
    /// de cinza some na névoa e 4 camadas de silhuetas (morros, mesas, picos, cordilheira com vulcão) recuam no horizonte,
    /// cada uma mais clara/azulada (perspectiva aérea) e com parallax próprio, como nos jogos 2D de camadas.
    /// </summary>
    public static class KharDunPhase1SkylineRules
    {
        // ------------------------------------------------------------------ geometria do mapa A
        public const float MapWidth = KharDunCenarioAGridData.Width * KharDunCenarioAGridData.TileSizeMeters;   // 230,4 m
        public const float MapHeight = KharDunCenarioAGridData.Height * KharDunCenarioAGridData.TileSizeMeters; // 140,8 m
        public static readonly Vector2 MapCenter = new Vector2(MapWidth * 0.5f, MapHeight * 0.5f);
        /// <summary>A malha "ZoneA_OuterMountains" vai até 90 m fora do grid.</summary>
        public const float OuterMeshReach = 90f;
        /// <summary>Até aqui (m fora do grid) a malha original fica intacta (borda do grid/planaltos e costura do chão).</summary>
        public const float KeepOriginalBand = 1.0f;
        /// <summary>Faixa (m) em que a altura original passa para a borda baixa nova.</summary>
        public const float LoweringBlendMeters = 4.5f;
        /// <summary>Teto (m) da nova borda baixa da cratera: nunca mais um paredão.</summary>
        public const float RimMaxHeight = 7.5f;
        /// <summary>Altura da planície de cinza no fim da malha (encontra a saia distante).</summary>
        public const float PlainHeight = 0.25f;
        /// <summary>Plano de corte mínimo da câmera da Fase 1 para enxergar as camadas.</summary>
        public const float MinFarClip = 1500f;

        /// <summary>Distância (m) do ponto ao retângulo do grid (0 dentro).</summary>
        public static float OutsideDistance(float x, float z)
        {
            float dx = Mathf.Max(0f, Mathf.Max(-x, x - MapWidth));
            float dz = Mathf.Max(0f, Mathf.Max(-z, z - MapHeight));
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        /// <summary>
        /// Perfil novo de fora do grid (sem a altura original): uma leve depressão logo após a borda, uma borda de cratera baixa
        /// e irregular (com brechas) a ~12–35 m do grid e a planície de cinza até o fim da malha.
        /// </summary>
        public static float RimTarget(float x, float z)
        {
            float s = OutsideDistance(x, z);
            float n1 = Noise2(x * 0.021f + 3.7f, z * 0.021f - 8.1f);
            float n2 = Noise2(x * 0.075f - 1.3f, z * 0.075f + 5.9f);
            float gap = Smooth(0.30f, 0.55f, Noise2(x * 0.012f + 11.1f, z * 0.012f + 2.2f)); // brechas: o horizonte aparece
            float bell = Mathf.Exp(-((s - 22f) * (s - 22f)) / (2f * 10f * 10f));
            float rim = 1.1f + (2.4f + 4.0f * n1) * bell * Mathf.Lerp(0.35f, 1f, gap) + 0.7f * n2;
            rim = Mathf.Min(rim, RimMaxHeight);
            float far = Smooth(52f, OuterMeshReach - 4f, s);
            return Mathf.Lerp(rim, PlainHeight + 0.5f * n2, far);
        }

        /// <summary>Peso (0..1) do perfil novo a <paramref name="s"/> m fora do grid.</summary>
        public static float LoweringBlend(float s) =>
            s <= KeepOriginalBand ? 0f : Smooth(KeepOriginalBand, KeepOriginalBand + LoweringBlendMeters, s);

        /// <summary>
        /// Nova altura do chão de fora do grid (malha fina na margem de 8 m e malha das montanhas): o paredão de cratera
        /// (6–46 m) vira a borda baixa de <see cref="RimTarget"/>. Nunca sobe acima da original; dentro do grid não muda.
        /// </summary>
        public static float LoweredOuterHeight(float x, float z, float originalY)
        {
            float w = LoweringBlend(OutsideDistance(x, z));
            if (w <= 0f) return originalY;
            return Mathf.Lerp(originalY, Mathf.Min(originalY, RimTarget(x, z)), w);
        }

        /// <summary>Normal do perfil novo (diferença central): contínua entre pedaços de malha (sem costura de luz).</summary>
        public static Vector3 RimTargetNormal(float x, float z)
        {
            const float e = 0.5f;
            float dx = (RimTarget(x + e, z) - RimTarget(x - e, z)) / (2f * e);
            float dz = (RimTarget(x, z + e) - RimTarget(x, z - e)) / (2f * e);
            return new Vector3(-dx, 1f, -dz).normalized;
        }

        /// <summary>Altura da saia distante (planície de cinza) a <paramref name="d"/> m além da malha: desce devagar (curvatura).</summary>
        public static float SkirtHeight(float d) => PlainHeight - 0.4f - 0.000022f * d * d;

        // ------------------------------------------------------------------ camadas de profundidade
        public enum LayerStyle { Hills, Mesas, Peaks, FarRidge }

        public struct LayerSpec
        {
            public string Name;
            public LayerStyle Style;
            public float Radius;        // m a partir do centro do mapa
            public float MinHeight, MaxHeight;
            public float Lean;          // recuo do topo (m por m de altura): encosta, não parede
            public Color Albedo;        // cor da rocha antes da névoa
            public float Haze;          // 0..1 mistura com a cor do horizonte (perspectiva aérea)
            public float Parallax;      // 0 = parado no mundo, 1 = preso à câmera (infinito)
            public int Segments;
            public float Seed;
        }

        /// <summary>Do mais perto ao mais longe: cada camada é mais alta, mais clara/fria e mais "presa" à câmera.</summary>
        public static readonly LayerSpec[] Layers =
        {
            new LayerSpec { Name = "ZA_Horizonte_1_Morros", Style = LayerStyle.Hills, Radius = 300f, MinHeight = 8f, MaxHeight = 24f,
                Lean = 1.6f, Albedo = new Color(0.20f, 0.15f, 0.13f), Haze = 0.20f, Parallax = 0.12f, Segments = 360, Seed = 1.3f },
            new LayerSpec { Name = "ZA_Horizonte_2_Mesas", Style = LayerStyle.Mesas, Radius = 470f, MinHeight = 10f, MaxHeight = 62f,
                Lean = 0.55f, Albedo = new Color(0.27f, 0.18f, 0.16f), Haze = 0.40f, Parallax = 0.32f, Segments = 480, Seed = 7.9f },
            new LayerSpec { Name = "ZA_Horizonte_3_Picos", Style = LayerStyle.Peaks, Radius = 680f, MinHeight = 40f, MaxHeight = 135f,
                Lean = 0.9f, Albedo = new Color(0.26f, 0.22f, 0.26f), Haze = 0.52f, Parallax = 0.52f, Segments = 640, Seed = 3.1f },
            new LayerSpec { Name = "ZA_Horizonte_4_Cordilheira", Style = LayerStyle.FarRidge, Radius = 900f, MinHeight = 70f, MaxHeight = 190f,
                Lean = 1.1f, Albedo = new Color(0.30f, 0.32f, 0.40f), Haze = 0.68f, Parallax = 0.72f, Segments = 640, Seed = 5.5f },
        };

        /// <summary>Faixas de bruma entre as camadas (deriva lenta): raio, altura, opacidade.</summary>
        public static readonly Vector3[] MistBands =
        {
            new Vector3(390f, 30f, 0.55f),
            new Vector3(575f, 55f, 0.45f),
            new Vector3(790f, 80f, 0.40f),
        };

        /// <summary>Ângulo (rad, 0 = +X, sentido anti-horário no XZ) do vulcão distante: ao fundo da câmera padrão (nordeste).</summary>
        public const float VolcanoAngle = 0.62f;

        /// <summary>Altura (0..1 de Min..Max) da silhueta no ângulo <paramref name="a"/>; periódica em 2π. <paramref name="ember"/> = brilho de lava (vulcão).</summary>
        public static float LayerProfile01(LayerSpec spec, float a, out float ember)
        {
            ember = 0f;
            float cx = Mathf.Cos(a), cz = Mathf.Sin(a);
            float S(float freq, float off) => Noise2(cx * freq + spec.Seed * 13.1f + off, cz * freq - spec.Seed * 7.7f - off);
            float Fbm(float freq, int oct)
            {
                float v = 0f, amp = 0.5f, f = freq, norm = 0f;
                for (int i = 0; i < oct; i++) { v += amp * S(f, i * 3.17f); norm += amp; amp *= 0.5f; f *= 2.07f; }
                return v / norm;
            }
            switch (spec.Style)
            {
                case LayerStyle.Hills:
                    return Mathf.Clamp01(Smooth(0.2f, 0.85f, Fbm(2.2f, 4)));
                case LayerStyle.Mesas:
                {
                    // mesas/buttes isoladas (topo chato, laterais íngremes) com vales baixos entre elas: nunca um paredão contínuo
                    float n = Fbm(3.6f, 3);
                    float plateau = Smooth(0.56f, 0.61f, n);
                    float detail = Fbm(11f, 3);
                    float valley = Smooth(0.25f, 0.85f, Fbm(2.4f, 3));
                    return Mathf.Clamp01(0.08f + 0.22f * valley + 0.72f * plateau * (0.86f + 0.14f * detail));
                }
                case LayerStyle.Peaks:
                {
                    float v = 0f, amp = 0.55f, f = 3.2f;
                    for (int i = 0; i < 5; i++) { float r = 1f - Mathf.Abs(2f * S(f, i * 5.3f) - 1f); v += amp * r * r; amp *= 0.5f; f *= 2.1f; }
                    return Mathf.Clamp01(Smooth(0.25f, 0.95f, v));
                }
                default:
                {
                    float broad = Smooth(0.15f, 0.9f, Fbm(1.6f, 4));
                    float da = Mathf.DeltaAngle(a * Mathf.Rad2Deg, VolcanoAngle * Mathf.Rad2Deg) * Mathf.Deg2Rad;
                    float w = Mathf.Abs(da) / 0.16f;
                    float cone = Mathf.Pow(Mathf.Clamp01(1f - w), 1.25f);
                    float crater = Smooth(0.05f, 0.0f, Mathf.Abs(da) - 0.012f);
                    float h = Mathf.Max(broad * 0.62f, Mathf.Min(1f, cone * 1.08f) - crater * 0.06f);
                    ember = crater;
                    return Mathf.Clamp01(h);
                }
            }
        }

        /// <summary>Giro (rad) da normal da silhueta: facetas largas de rocha esculpida (variação de luz), não listras.</summary>
        public static float LayerFacet(LayerSpec spec, float a, float row01) =>
            (Noise2(Mathf.Cos(a) * 3.0f + spec.Seed * 3f + row01 * 0.9f, Mathf.Sin(a) * 3.0f - spec.Seed) - 0.5f) * 0.8f
            + (Noise2(Mathf.Cos(a) * 9.0f - spec.Seed, Mathf.Sin(a) * 9.0f + row01 * 1.7f) - 0.5f) * 0.45f;

        /// <summary>Variação de tom (0,88–1,12) da rocha da camada.</summary>
        public static float LayerTone(LayerSpec spec, float a, float row01) =>
            0.88f + 0.24f * Noise2(Mathf.Cos(a) * 7f + spec.Seed, Mathf.Sin(a) * 7f + row01 * 2.3f);

        // ------------------------------------------------------------------ céu e névoa (linear HDR)
        public static readonly Color SkyZenith = new Color(0.15f, 0.30f, 0.56f);
        public static readonly Color SkyHorizonCool = new Color(0.66f, 0.72f, 0.82f);
        public static readonly Color SkyHorizonWarm = new Color(1.18f, 0.90f, 0.66f);
        public static readonly Color SkyBelow = new Color(0.52f, 0.50f, 0.52f);
        public static readonly Color CloudLit = new Color(1.25f, 1.12f, 0.98f);
        public static readonly Color CloudShadow = new Color(0.50f, 0.50f, 0.62f);
        public static readonly Color MoonTint = new Color(0.86f, 0.84f, 0.96f);
        public static readonly Color EmberColor = new Color(4.0f, 1.3f, 0.35f);
        public static readonly Color SkirtAsh = new Color(0.26f, 0.21f, 0.17f); // média medida das texturas da Zona A (areia/terra/basalto) sob os tints novos
        /// <summary>Luz de preenchimento fria do céu (contraluz/rim suave), sem sombra.</summary>
        public static readonly Color SkyFillColor = new Color(0.58f, 0.70f, 1.0f);
        public const float SkyFillIntensity = 0.22f;

        // ------------------------------------------------------------------ clima AAA por zona (sol, ambiente, névoa, grading)
        private static KharDunAtmosphereKey K(string n, float axis, Color sun, float sunI, float sunPitch, Color sky, Color eq, Color gr,
            Color fog, float fogD, float exp, float sat, float con, float vig, Vector4 lift)
        {
            return new KharDunAtmosphereKey
            {
                Name = n, AxisValue = axis, SunColor = sun, SunIntensity = sunI, SunEuler = new Vector3(sunPitch, 135f, 0f),
                SunShadowStrength = 0.82f, AmbientSky = sky, AmbientEquator = eq, AmbientGround = gr, FogColor = fog, FogDensity = fogD,
                PostExposure = exp, Saturation = sat, Contrast = con, ColorFilter = Color.white, Vignette = vig,
                GradeEnabled = true,
                SplitShadows = new Color(0.47f, 0.49f, 0.55f, 1f),
                SplitHighlights = new Color(0.55f, 0.52f, 0.47f, 1f),
                SplitBalance = -15f,
                Lift = lift,
                Gamma = new Vector4(1f, 1f, 1f, 0.02f),
                Gain = new Vector4(1.02f, 1.0f, 0.975f, 0f)
            };
        }

        /// <summary>
        /// Chaves limpas da Fase 1 (mesmos eixos das chaves antigas). Contra o "sujo": névoa clara e fina (não marrom-cinza),
        /// saturação positiva, contraste moderado, sem filtro de cor, vinheta leve, sombras levantadas (lift +) em vez de
        /// esmagadas, sol dourado mais alto (sombras menos compridas e escuras) e céu frio no ambiente.
        /// </summary>
        public static KharDunAtmosphereKey[] BuildAtmosphereKeys()
        {
            var liftWarmZone = new Vector4(0.995f, 1.0f, 1.025f, 0.012f);
            var liftCaveZone = new Vector4(0.99f, 1.0f, 1.035f, 0.010f);
            return new[]
            {
                K("A1_NaveAreia", 24f, new Color(1.00f, 0.87f, 0.71f), 2.6f, 40f,
                  new Color(0.46f, 0.56f, 0.74f), new Color(0.56f, 0.50f, 0.45f), new Color(0.31f, 0.26f, 0.21f),
                  new Color(0.84f, 0.75f, 0.65f), 0.0018f, 0.12f, 12f, 10f, 0.16f, liftWarmZone),
                K("A2_AreiaPedra", 80f, new Color(1.00f, 0.86f, 0.69f), 2.6f, 40f,
                  new Color(0.46f, 0.56f, 0.74f), new Color(0.55f, 0.50f, 0.45f), new Color(0.30f, 0.25f, 0.21f),
                  new Color(0.82f, 0.74f, 0.65f), 0.0019f, 0.12f, 12f, 10f, 0.16f, liftWarmZone),
                K("A3_Rocha", 130f, new Color(1.00f, 0.84f, 0.67f), 2.5f, 39f,
                  new Color(0.45f, 0.55f, 0.74f), new Color(0.53f, 0.49f, 0.46f), new Color(0.29f, 0.25f, 0.22f),
                  new Color(0.77f, 0.72f, 0.67f), 0.0020f, 0.14f, 10f, 11f, 0.17f, liftWarmZone),
                K("A4_Char", 176f, new Color(1.00f, 0.82f, 0.68f), 2.35f, 38f,
                  new Color(0.44f, 0.54f, 0.74f), new Color(0.49f, 0.47f, 0.47f), new Color(0.27f, 0.24f, 0.23f),
                  new Color(0.69f, 0.68f, 0.69f), 0.0023f, 0.16f, 8f, 11f, 0.18f, liftCaveZone),
                K("A5_EntradaCaverna", 212f, new Color(0.97f, 0.85f, 0.80f), 2.1f, 37f,
                  new Color(0.42f, 0.52f, 0.72f), new Color(0.45f, 0.45f, 0.49f), new Color(0.25f, 0.23f, 0.24f),
                  new Color(0.61f, 0.63f, 0.69f), 0.0026f, 0.20f, 6f, 11f, 0.20f, liftCaveZone),
            };
        }

        // ------------------------------------------------------------------ ruído (determinístico, puro)
        public static float Smooth(float e0, float e1, float x)
        {
            float t = Mathf.Clamp01((x - e0) / (e1 - e0));
            return t * t * (3f - 2f * t);
        }

        private static float Hash(int x, int y)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263);
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0xFFFFFF) / 16777215f;
            }
        }

        /// <summary>Value noise 2D suave 0..1.</summary>
        public static float Noise2(float x, float y)
        {
            int ix = Mathf.FloorToInt(x), iy = Mathf.FloorToInt(y);
            float fx = x - ix, fy = y - iy;
            fx = fx * fx * (3f - 2f * fx); fy = fy * fy * (3f - 2f * fy);
            float a = Hash(ix, iy), b = Hash(ix + 1, iy), c = Hash(ix, iy + 1), d = Hash(ix + 1, iy + 1);
            return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
        }
    }
}
