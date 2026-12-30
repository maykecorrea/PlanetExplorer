using System;

namespace PlanetDiscover.Core.Cosmos
{
    /// <summary>
    /// Regra pura (sem Unity) da colisão sólida dos planetas/Sol no Voo Espacial.
    /// Teste CONTÍNUO do segmento percorrido pela nave no substep contra a esfera de exclusão (atmosfera), para que
    /// nem a Dobra Quântica (velocidade sem teto) atravesse o planeta entre dois substeps (tunelamento).
    /// Ao tocar: a nave volta para o ponto de entrada na borda e rebate a componente radial da velocidade relativa.
    /// </summary>
    public static class SpacePlanetKeepOutRules
    {
        public const float ShipHullRadius = 7f;
        public const float Restitution = 0.45f;
        public const float MinBounceSpeed = 6f;

        /// <summary>Raio de exclusão: limite da atmosfera + casco da nave (Sol: idem, já fora da coroa).</summary>
        public static float KeepOutRadius(float surfaceRadius, float atmosphereRadius, bool isStar)
        {
            float baseR = Math.Max(Math.Max(0f, surfaceRadius), atmosphereRadius);
            return baseR + (isStar ? ShipHullRadius * 2f : ShipHullRadius);
        }

        /// <summary>
        /// Distância orbital segura garantidamente acima do KeepOutRadius (evita que Orbit Match ou chegada
        /// de Dobra arrastem a nave contra a borda do escudo repulsor planetário e façam o escudo piscar).
        /// </summary>
        public static float SafeOrbitDistance(float surfaceRadius, float atmosphereRadius, float dockingOrbitRadius, bool isStar, float marginAboveKeepOut = 24f)
        {
            float minSafe = KeepOutRadius(surfaceRadius, atmosphereRadius, isStar) + Math.Max(8f, marginAboveKeepOut);
            return Math.Max(minSafe, dockingOrbitRadius * 0.88f);
        }

        /// <summary>
        /// Resolve a passagem prevPos -> pos contra a esfera (center, radius).
        /// Retorna true se houve contato; pos/vel saem corrigidos. impactSpeed = velocidade de aproximação (m/s).
        /// </summary>
        public static bool ResolveSegment(
            CosmicVec3 center, float radius,
            CosmicVec3 prevPos, ref CosmicVec3 pos, ref CosmicVec3 vel, CosmicVec3 bodyVel,
            out float impactSpeed)
        {
            impactSpeed = 0f;
            if (float.IsNaN(radius) || float.IsInfinity(radius) || radius <= 0f) return false;

            CosmicVec3 a = prevPos - center;
            CosmicVec3 b = pos - center;
            float distA = a.Magnitude;
            float distB = b.Magnitude;
            if (float.IsNaN(distA) || float.IsInfinity(distA) || float.IsNaN(distB) || float.IsInfinity(distB))
                return false;

            bool startInside = distA < radius;
            bool endInside = distB < radius;

            // Já estava dentro e terminou fora: está saindo da esfera, sem novo contato.
            if (startInside && !endInside) return false;

            CosmicVec3 contactNormal;
            if (!startInside)
            {
                CosmicVec3 d = b - a;
                if (!endInside)
                {
                    // Tunelamento: fora -> fora cruzando a esfera?
                    float dd = CosmicQuat.Dot(d, d);
                    if (dd < 1e-8f) return false;
                    float tClosest = -CosmicQuat.Dot(a, d) / dd;
                    if (tClosest <= 0f || tClosest >= 1f) return false;
                    CosmicVec3 closest = a + d * tClosest;
                    if (closest.SqrMagnitude >= radius * radius) return false;
                }
                // Cruzou de fora (entrada ou tunelamento): normal no ponto exato de entrada na esfera.
                contactNormal = ComputeEntryNormal(a, d, radius, distA);
            }
            else
            {
                // startInside && endInside: empurra radialmente para fora pelo ponto atual.
                contactNormal = distB > 1e-4f ? b * (1f / distB) : new CosmicVec3(0f, 1f, 0f);
            }

            pos = center + contactNormal * (radius + 0.05f);

            CosmicVec3 rel = vel - bodyVel;
            float vn = CosmicQuat.Dot(rel, contactNormal);
            if (vn < 0f)
            {
                impactSpeed = -vn;
                float outSpeed = Math.Max(-vn * Restitution, Math.Min(MinBounceSpeed, -vn));
                rel = rel - contactNormal * vn + contactNormal * outSpeed;
                vel = rel + bodyVel;
            }
            else if (endInside)
            {
                // Dentro mas sem velocidade de entrada: empurra suavemente para fora sem disparar falso choque de 6 m/s.
                vel = vel + contactNormal * MinBounceSpeed;
                impactSpeed = 0f;
            }
            return true;
        }

        private static CosmicVec3 ComputeEntryNormal(CosmicVec3 a, CosmicVec3 d, float radius, float distA)
        {
            double dx = d.X, dy = d.Y, dz = d.Z;
            double dd = dx * dx + dy * dy + dz * dz;
            if (dd >= 1e-12)
            {
                double ax = a.X, ay = a.Y, az = a.Z;
                double distAD = Math.Sqrt(ax * ax + ay * ay + az * az);
                double r = radius;
                double ad = ax * dx + ay * dy + az * dz;
                double c = Math.Max(0.0, distAD - r) * (distAD + r);
                double disc = ad * ad - dd * c;
                if (ad < 0.0 && disc >= 0.0)
                {
                    double q = -ad + Math.Sqrt(disc);
                    double tHit = q > 1e-12 ? c / q : 0.0;
                    if (tHit < 0.0) tHit = 0.0;
                    else if (tHit > 1.0) tHit = 1.0;

                    double ex = ax + dx * tHit;
                    double ey = ay + dy * tHit;
                    double ez = az + dz * tHit;
                    double eLen = Math.Sqrt(ex * ex + ey * ey + ez * ez);
                    if (eLen > 1e-4)
                        return new CosmicVec3((float)(ex / eLen), (float)(ey / eLen), (float)(ez / eLen));
                }
            }
            return distA > 1e-4f ? a * (1f / distA) : new CosmicVec3(0f, 1f, 0f);
        }
    }
}
