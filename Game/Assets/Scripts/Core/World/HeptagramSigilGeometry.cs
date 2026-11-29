using System;

namespace PlanetDiscover.Core.World
{
    /// <summary>
    /// Geometria procedural do sigilo de nascimento das trevas: estrela de 7 pontas {7/3} INVERTIDA
    /// (uma ponta aponta para "baixo" = -Z local, na direção da câmera/aproximação do jogador),
    /// dentro de um círculo duplo com pequenos riscos de runa. Plano XZ, raio 1 (escala no mundo).
    /// Puro (sem UnityEngine): os pontos vão para LineRenderers/mesh no Presentation e para os testes.
    /// </summary>
    public static class HeptagramSigilGeometry
    {
        public const int Points = 7;
        /// <summary>Passo da estrela {7/3}: liga cada ponta à 3ª seguinte (traço contínuo, 7 segmentos).</summary>
        public const int Step = 3;
        public const float InnerCircleRadius = 0.86f;
        public const float OuterCircleRadius = 1.0f;
        public const float StarRadius = 0.84f;
        public const int RuneTicks = 21;              // 3 por ponta, entre os dois círculos
        public const float RuneTickInner = 0.88f;
        public const float RuneTickOuter = 0.97f;

        /// <summary>Ângulo (rad, a partir de +X, anti-horário visto de cima) da ponta k. k=0 aponta para -Z (invertida).</summary>
        public static double VertexAngle(int k) => -Math.PI / 2.0 + k * (2.0 * Math.PI / Points);

        public static void Vertex(int k, out float x, out float z)
        {
            double a = VertexAngle(((k % Points) + Points) % Points);
            x = (float)(Math.Cos(a) * StarRadius);
            z = (float)(Math.Sin(a) * StarRadius);
        }

        /// <summary>Polilinha fechada da estrela {7/3}: 8 pontos (o último repete o primeiro). xs/zs com tamanho ≥ 8.</summary>
        public static int FillStarPolyline(float[] xs, float[] zs)
        {
            if (xs == null || zs == null || xs.Length < Points + 1 || zs.Length < Points + 1)
                throw new ArgumentException("buffers ≥ 8");
            int idx = 0;
            for (int i = 0; i <= Points; i++)
            {
                Vertex(idx, out xs[i], out zs[i]);
                idx = (idx + Step) % Points;
            }
            return Points + 1;
        }

        /// <summary>Círculo com n segmentos (n+1 pontos, fechado).</summary>
        public static int FillCircle(float[] xs, float[] zs, float radius, int segments)
        {
            for (int i = 0; i <= segments; i++)
            {
                double a = -Math.PI / 2.0 + i * (2.0 * Math.PI / segments);
                xs[i] = (float)(Math.Cos(a) * radius);
                zs[i] = (float)(Math.Sin(a) * radius);
            }
            return segments + 1;
        }

        /// <summary>Risco de runa t (0..RuneTicks-1): segmento radial entre os círculos.</summary>
        public static void RuneTick(int t, out float x0, out float z0, out float x1, out float z1)
        {
            double a = -Math.PI / 2.0 + (t + 0.5) * (2.0 * Math.PI / RuneTicks);
            float c = (float)Math.Cos(a), s = (float)Math.Sin(a);
            float rIn = (t % 3 == 1) ? RuneTickInner - 0.02f : RuneTickInner + 0.02f; // risco central de cada trio mais longo
            x0 = c * rIn; z0 = s * rIn;
            x1 = c * RuneTickOuter; z1 = s * RuneTickOuter;
        }

        /// <summary>Verdadeiro se existe uma ponta exatamente em -Z (estrela invertida para o jogador).</summary>
        public static bool IsInverted()
        {
            Vertex(0, out float x, out float z);
            return Math.Abs(x) < 1e-4f && z < 0f;
        }

        /// <summary>Gera um texto de máscara (alpha 0..1) do sigilo em w×h para o brilho de chão (sem arte de IA).</summary>
        public static float[] RasterizeGlowMask(int size, float lineWidth01 = 0.018f, float glow01 = 0.05f)
        {
            var mask = new float[size * size];
            var xs = new float[Points + 1];
            var zs = new float[Points + 1];
            FillStarPolyline(xs, zs);
            for (int py = 0; py < size; py++)
            {
                float v = (py + 0.5f) / size * 2f - 1f;
                for (int px = 0; px < size; px++)
                {
                    float u = (px + 0.5f) / size * 2f - 1f;
                    float d = float.MaxValue;
                    for (int i = 0; i < Points; i++)
                        d = Math.Min(d, SegDist(u, v, xs[i], zs[i], xs[i + 1], zs[i + 1]));
                    float r = (float)Math.Sqrt(u * u + v * v);
                    d = Math.Min(d, Math.Abs(r - OuterCircleRadius * 0.96f));
                    d = Math.Min(d, Math.Abs(r - InnerCircleRadius * 0.96f));
                    float core = d < lineWidth01 ? 1f : 0f;
                    float halo = (float)Math.Exp(-(d * d) / (2f * glow01 * glow01)) * 0.55f;
                    float a = Math.Max(core, halo);
                    if (r > 1.0f) a *= Math.Max(0f, 1f - (r - 1f) * 12f);
                    mask[py * size + px] = a;
                }
            }
            return mask;
        }

        private static float SegDist(float px, float pz, float ax, float az, float bx, float bz)
        {
            float vx = bx - ax, vz = bz - az;
            float wx = px - ax, wz = pz - az;
            float l2 = vx * vx + vz * vz;
            float t = l2 > 1e-8f ? (wx * vx + wz * vz) / l2 : 0f;
            t = t < 0f ? 0f : (t > 1f ? 1f : t);
            float dx = px - (ax + vx * t), dz = pz - (az + vz * t);
            return (float)Math.Sqrt(dx * dx + dz * dz);
        }
    }
}
