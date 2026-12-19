using System;
using System.Collections.Generic;

namespace PlanetDiscover.Core.Navigation
{
    /// <summary>
    /// Corpo sólido circular no plano XZ para resolução física de conflito entre personagens
    /// (Herói, Companheiros da Party, NPCs, Inimigos, Chefes e Pets terrestres).
    /// </summary>
    public struct SolidBodyCircle
    {
        public float X;
        public float Z;
        public float Radius;
        public bool Movable;
        public float Weight;

        public SolidBodyCircle(float x, float z, float radius, bool movable = true, float weight = 1f)
        {
            X = x;
            Z = z;
            Radius = radius;
            Movable = movable;
            Weight = movable ? Math.Max(0.1f, weight) : 0f;
        }
    }

    /// <summary>
    /// Motor matemático puro (sem UnityEngine, zero-GC) de conflito físico entre corpos de personagens:
    /// impede que qualquer personagem (Herói, Valerius Korr, companheiros extras, NPCs, inimigos ou pets)
    /// atravesse ou fique parado dentro do corpo de outro.
    ///
    /// - <see cref="StepPenetratesAny"/>: bloqueia passos que entram ou afundam em outro corpo (sair/afastar é sempre livre).
    /// - <see cref="ResolveMoveWithCircularSlide"/>: desliza suavemente pela tangente do ombro do outro personagem em vez de travar seco.
    /// - <see cref="ComputeMutualSeparationPass"/>: garante separação mútua pós-movimento com resolução multi-iteração.
    /// - <see cref="TryPickClearDisplacement"/>: contorna pilares/paredes em leque angular quando o recuo reto está bloqueado.
    /// </summary>
    public static class CharacterBodyConflictRules
    {
        public const float HeroBodyRadius = 0.44f;
        public const float ArmoredCompanionBodyRadius = 0.50f;
        public const float CompanionBodyRadius = 0.44f;
        public const float NpcBodyRadius = 0.46f;
        public const float GroundPetBodyRadius = 0.34f;
        public const float DefaultEnemyBodyRadius = 0.45f;
        public const float BossBodyRadius = 2.20f;
        public const float SeparationEpsilon = 0.004f;

        private const float GoldenAngleRad = 2.39996323f;

        private static readonly float[] SidestepAnglesDeg =
        {
            0f, 35f, -35f, 70f, -70f, 105f, -105f, 135f, -135f, 180f
        };

        /// <summary>True se o passo de (fromX,fromZ) até (toX,toZ) entra ou afunda mais em um corpo sólido.</summary>
        public static bool StepPenetratesBody(
            float fromX, float fromZ,
            float toX, float toZ,
            float bodyX, float bodyZ,
            float combinedRadius)
        {
            if (combinedRadius <= 0f) return false;
            float r2 = combinedRadius * combinedRadius;
            float tx = toX - bodyX;
            float tz = toZ - bodyZ;
            float dTo2 = tx * tx + tz * tz;
            if (dTo2 >= r2) return false;

            float fx = fromX - bodyX;
            float fz = fromZ - bodyZ;
            float dFrom2 = fx * fx + fz * fz;
            // Já sobreposto: permite sair/afastar (nunca prende um personagem), bloqueia afundar mais.
            if (dFrom2 < r2)
                return dTo2 < dFrom2 - 1e-5f;
            return true;
        }

        /// <summary>True se o passo penetra qualquer corpo sólido da lista.</summary>
        public static bool StepPenetratesAny(
            float fromX, float fromZ,
            float toX, float toZ,
            float moverRadius,
            IReadOnlyList<SolidBodyCircle> bodies)
        {
            if (bodies == null || bodies.Count == 0) return false;
            for (int i = 0; i < bodies.Count; i++)
            {
                var b = bodies[i];
                if (b.Radius <= 0f) continue;
                if (StepPenetratesBody(fromX, fromZ, toX, toZ, b.X, b.Z, moverRadius + b.Radius))
                    return true;
            }
            return false;
        }

        /// <summary>
        /// Projeta o destino desejado (<paramref name="desiredX"/>, <paramref name="desiredZ"/>) para fora de todos os
        /// corpos sólidos preservando a componente tangencial do movimento (deslize suave ao redor do ombro).
        /// Retorna true se houve contato/ajuste por pelo menos um corpo.
        /// </summary>
        public static bool ResolveMoveWithCircularSlide(
            float fromX, float fromZ,
            float desiredX, float desiredZ,
            float moverRadius,
            IReadOnlyList<SolidBodyCircle> bodies,
            out float resolvedX, out float resolvedZ)
        {
            resolvedX = desiredX;
            resolvedZ = desiredZ;
            if (bodies == null || bodies.Count == 0) return false;

            float stepDx = desiredX - fromX;
            float stepDz = desiredZ - fromZ;
            float stepDist = (float)Math.Sqrt(stepDx * stepDx + stepDz * stepDz);
            bool touched = false;

            for (int iter = 0; iter < 3; iter++)
            {
                bool iterMoved = false;
                for (int i = 0; i < bodies.Count; i++)
                {
                    var b = bodies[i];
                    if (b.Radius <= 0f) continue;
                    float combined = moverRadius + b.Radius;
                    float targetMin = combined + SeparationEpsilon;

                    float dx = resolvedX - b.X;
                    float dz = resolvedZ - b.Z;
                    float d2 = dx * dx + dz * dz;
                    if (d2 >= combined * combined) continue;

                    float fx = fromX - b.X;
                    float fz = fromZ - b.Z;
                    float dFrom2 = fx * fx + fz * fz;
                    // Se já começou sobreposto e está ativamente se afastando, deixa sair sem frear.
                    if (dFrom2 < combined * combined && d2 > dFrom2 + 1e-5f)
                        continue;

                    float nx, nz;
                    if (d2 > 1e-8f)
                    {
                        float d = (float)Math.Sqrt(d2);
                        nx = dx / d;
                        nz = dz / d;
                    }
                    else if (dFrom2 > 1e-8f)
                    {
                        float dFrom = (float)Math.Sqrt(dFrom2);
                        nx = fx / dFrom;
                        nz = fz / dFrom;
                    }
                    else
                    {
                        float ang = GoldenAngleRad * (i + 1);
                        nx = (float)Math.Cos(ang);
                        nz = (float)Math.Sin(ang);
                    }

                    // Empurra apenas até a borda externa (preserva o componente tangencial do passo)
                    resolvedX = b.X + nx * targetMin;
                    resolvedZ = b.Z + nz * targetMin;
                    touched = true;
                    iterMoved = true;
                }
                if (!iterMoved) break;
            }

            if (touched)
            {
                // Impede que a projeção tangencial dê um salto maior do que o passo original + folga mínima de separação
                float maxAllowed = Math.Max(stepDist + 0.08f, 0.14f);
                float rdx = resolvedX - fromX;
                float rdz = resolvedZ - fromZ;
                float rDist = (float)Math.Sqrt(rdx * rdx + rdz * rdz);
                if (rDist > maxAllowed && rDist > 1e-6f)
                {
                    float scale = maxAllowed / rDist;
                    resolvedX = fromX + rdx * scale;
                    resolvedZ = fromZ + rdz * scale;
                }
            }

            return touched;
        }

        /// <summary>
        /// Calcula deslocamentos (outDx, outDz) para separar TODOS os pares sobrepostos em <paramref name="bodies"/>.
        /// Corpos com <see cref="SolidBodyCircle.Movable"/> == false (NPCs fixos, Bosses, enraizados) não se movem e
        /// transferem 100% do empurrão para o outro corpo.
        /// </summary>
        public static bool ComputeMutualSeparationPass(
            IReadOnlyList<SolidBodyCircle> bodies,
            float[] outDx,
            float[] outDz,
            float maxPushPerActor = 0.65f,
            int iterations = 4)
        {
            if (bodies == null || outDx == null || outDz == null) return false;
            int n = Math.Min(bodies.Count, Math.Min(outDx.Length, outDz.Length));
            for (int i = 0; i < n; i++)
            {
                outDx[i] = 0f;
                outDz[i] = 0f;
            }
            if (n < 2) return false;

            int passes = Math.Max(1, iterations);
            bool anyOverlap = false;

            for (int pass = 0; pass < passes; pass++)
            {
                bool passHit = false;
                for (int i = 0; i < n; i++)
                {
                    var a = bodies[i];
                    if (a.Radius <= 0f) continue;
                    float ax = a.X + outDx[i];
                    float az = a.Z + outDz[i];

                    for (int j = i + 1; j < n; j++)
                    {
                        var b = bodies[j];
                        if (b.Radius <= 0f) continue;
                        if (!a.Movable && !b.Movable) continue;

                        float bx = b.X + outDx[j];
                        float bz = b.Z + outDz[j];
                        float minDist = a.Radius + b.Radius + SeparationEpsilon;

                        float dx = ax - bx;
                        float dz = az - bz;
                        float d2 = dx * dx + dz * dz;
                        if (d2 >= minDist * minDist) continue;

                        float nx, nz, dist;
                        if (d2 > 1e-8f)
                        {
                            dist = (float)Math.Sqrt(d2);
                            nx = dx / dist;
                            nz = dz / dist;
                        }
                        else
                        {
                            dist = 0f;
                            float ang = GoldenAngleRad * ((i + 1) * 7 + (j + 1));
                            nx = (float)Math.Cos(ang);
                            nz = (float)Math.Sin(ang);
                        }

                        float pen = minDist - dist;
                        float shareA, shareB;
                        if (a.Movable && b.Movable)
                        {
                            float invA = 1f / Math.Max(0.1f, a.Weight);
                            float invB = 1f / Math.Max(0.1f, b.Weight);
                            float sum = invA + invB;
                            shareA = invA / sum;
                            shareB = invB / sum;
                        }
                        else if (a.Movable)
                        {
                            shareA = 1f;
                            shareB = 0f;
                        }
                        else
                        {
                            shareA = 0f;
                            shareB = 1f;
                        }

                        if (shareA > 0f)
                        {
                            outDx[i] += nx * (pen * shareA);
                            outDz[i] += nz * (pen * shareA);
                            ax = a.X + outDx[i];
                            az = a.Z + outDz[i];
                        }
                        if (shareB > 0f)
                        {
                            outDx[j] -= nx * (pen * shareB);
                            outDz[j] -= nz * (pen * shareB);
                        }

                        passHit = true;
                        anyOverlap = true;
                    }
                }
                if (!passHit) break;
            }

            if (anyOverlap && maxPushPerActor > 0f)
            {
                float max2 = maxPushPerActor * maxPushPerActor;
                for (int i = 0; i < n; i++)
                {
                    float d2 = outDx[i] * outDx[i] + outDz[i] * outDz[i];
                    if (d2 > max2)
                    {
                        float s = maxPushPerActor / (float)Math.Sqrt(d2);
                        outDx[i] *= s;
                        outDz[i] *= s;
                    }
                }
            }

            return anyOverlap;
        }

        /// <summary>
        /// Tenta aplicar o deslocamento (<paramref name="pushX"/>, <paramref name="pushZ"/>) validado por
        /// <paramref name="canStandAt"/>. Se o recuo reto bater em pilar/parede/degrau, testa desvios angulares
        /// (±35°..±180°) para o personagem contornar o obstáculo em vez de permanecer sobreposto a outro corpo.
        /// </summary>
        public static bool TryPickClearDisplacement(
            float fromX, float fromZ,
            float pushX, float pushZ,
            Func<float, float, bool> canStandAt,
            out float resolvedX, out float resolvedZ)
        {
            resolvedX = fromX;
            resolvedZ = fromZ;
            float mag = (float)Math.Sqrt(pushX * pushX + pushZ * pushZ);
            if (mag < 1e-5f) return false;
            if (canStandAt == null)
            {
                resolvedX = fromX + pushX;
                resolvedZ = fromZ + pushZ;
                return true;
            }

            float dirX = pushX / mag;
            float dirZ = pushZ / mag;

            for (int scaleIdx = 0; scaleIdx < 2; scaleIdx++)
            {
                float dist = scaleIdx == 0 ? mag : mag * 0.65f;
                for (int a = 0; a < SidestepAnglesDeg.Length; a++)
                {
                    float rad = SidestepAnglesDeg[a] * (float)(Math.PI / 180.0);
                    float c = (float)Math.Cos(rad);
                    float s = (float)Math.Sin(rad);
                    float rx = dirX * c - dirZ * s;
                    float rz = dirX * s + dirZ * c;
                    float candX = fromX + rx * dist;
                    float candZ = fromZ + rz * dist;
                    if (canStandAt(candX, candZ))
                    {
                        resolvedX = candX;
                        resolvedZ = candZ;
                        return true;
                    }
                }
            }

            return false;
        }
    }
}
