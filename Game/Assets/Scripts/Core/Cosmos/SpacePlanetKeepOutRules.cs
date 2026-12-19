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
            if (radius <= 0f) return false;

            CosmicVec3 a = prevPos - center;
            CosmicVec3 b = pos - center;
            float distB = b.Magnitude;
            float distA = a.Magnitude;

            bool endInside = distB < radius;
            bool startInside = distA < radius;

            CosmicVec3 contactNormal;
            if (!endInside)
            {
                if (startInside) return false; // já estava saindo/fora no início e terminou fora: sem novo contato
                // Tunelamento: fora -> fora cruzando a esfera?
                CosmicVec3 d = b - a;
                float dd = CosmicQuat.Dot(d, d);
                if (dd < 1e-8f) return false;
                float t = -CosmicQuat.Dot(a, d) / dd;
                if (t < 0f || t > 1f) return false;
                CosmicVec3 closest = a + d * t;
                if (closest.Magnitude >= radius) return false;
                contactNormal = distA > 1e-4f ? a * (1f / distA) : new CosmicVec3(0f, 1f, 0f);
            }
            else
            {
                if (startInside && !endInside) return false;
                // Terminou dentro: normal pelo ponto inicial se ele estava fora (direção de entrada), senão radial atual.
                if (!startInside && distA > 1e-4f) contactNormal = a * (1f / distA);
                else if (distB > 1e-4f) contactNormal = b * (1f / distB);
                else contactNormal = new CosmicVec3(0f, 1f, 0f);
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
    }
}
