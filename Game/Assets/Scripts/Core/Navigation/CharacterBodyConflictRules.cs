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
            bool finiteWeight = !float.IsNaN(weight) && !float.IsInfinity(weight);
            Weight = movable ? (finiteWeight ? Math.Max(0.1f, weight) : 1f) : 0f;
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
        private const float HeadOnShoulderBias = 0.15f;
        private const int SlideProjectionIterations = 4;

        private static readonly float[] SidestepAnglesDeg =
        {
            0f, 35f, -35f, 70f, -70f, 105f, -105f, 135f, -135f, 180f
        };

        private static bool IsFinite(float v) => !float.IsNaN(v) && !float.IsInfinity(v);

        private static float DeterministicHeadOnSide(float stepDirX, float stepDirZ, float bodyX, float bodyZ, int bodyIndex)
        {
            long qx = (long)Math.Floor(Math.Max(-1e6, Math.Min(1e6, (double)bodyX)) * 0.5);
            long qz = (long)Math.Floor(Math.Max(-1e6, Math.Min(1e6, (double)bodyZ)) * 0.5);
            long qd = (stepDirX >= 0f ? 0L : 1L) + (stepDirZ >= 0f ? 0L : 2L);
            long hash = qx ^ (qz * 3L) ^ qd ^ ((long)bodyIndex * 7L);
            return (hash & 1L) == 0L ? 1f : -1f;
        }

        /// <summary>True se o passo de (fromX,fromZ) até (toX,toZ) entra ou afunda mais em um corpo sólido.</summary>
        public static bool StepPenetratesBody(
            float fromX, float fromZ,
            float toX, float toZ,
            float bodyX, float bodyZ,
            float combinedRadius)
        {
            if (!IsFinite(fromX) || !IsFinite(fromZ) || !IsFinite(toX) || !IsFinite(toZ)
                || !IsFinite(bodyX) || !IsFinite(bodyZ) || !IsFinite(combinedRadius))
            {
                return true;
            }
            if (combinedRadius <= 0f) return false;

            double r = combinedRadius;
            double r2 = r * r;
            double tx = (double)toX - bodyX;
            double tz = (double)toZ - bodyZ;
            double dTo2 = tx * tx + tz * tz;
            if (dTo2 >= r2) return false;

            double fx = (double)fromX - bodyX;
            double fz = (double)fromZ - bodyZ;
            double dFrom2 = fx * fx + fz * fz;
            // Já sobreposto: permite sair/afastar (nunca prende um personagem), bloqueia afundar mais.
            if (dFrom2 < r2)
                return dTo2 < dFrom2 - 1e-5;
            return true;
        }

        /// <summary>
        /// Teste varrido (segmento [from, to] vs círculo): detecta tunelamento em passos rápidos ou dashes.
        /// Se o personagem já começou dentro do corpo, permite sair/afastar e bloqueia apenas afundar mais.
        /// </summary>
        public static bool SegmentPenetratesBody(
            float fromX, float fromZ,
            float toX, float toZ,
            SolidBodyCircle body,
            float moverRadius,
            float margin = SeparationEpsilon)
        {
            if (!IsFinite(fromX) || !IsFinite(fromZ) || !IsFinite(toX) || !IsFinite(toZ)
                || !IsFinite(body.X) || !IsFinite(body.Z) || !IsFinite(body.Radius)
                || !IsFinite(moverRadius) || !IsFinite(margin))
            {
                return true;
            }
            if (body.Radius <= 0f) return false;

            double combined = (double)moverRadius + body.Radius + margin;
            if (combined <= 0.0) return false;
            double r2 = combined * combined;

            double fx = (double)fromX - body.X;
            double fz = (double)fromZ - body.Z;
            double dFrom2 = fx * fx + fz * fz;

            double tx = (double)toX - body.X;
            double tz = (double)toZ - body.Z;
            double dTo2 = tx * tx + tz * tz;

            double sx = (double)toX - fromX;
            double sz = (double)toZ - fromZ;
            double segLen2 = sx * sx + sz * sz;

            double closestX, closestZ;
            if (segLen2 <= 1e-12)
            {
                closestX = fx;
                closestZ = fz;
            }
            else
            {
                double t = -(fx * sx + fz * sz) / segLen2;
                if (t < 0.0) t = 0.0;
                else if (t > 1.0) t = 1.0;
                closestX = fx + sx * t;
                closestZ = fz + sz * t;
            }

            double dClosest2 = closestX * closestX + closestZ * closestZ;
            if (dClosest2 >= r2) return false;

            // Já sobreposto: permite sair/afastar (nunca prende), mas bloqueia afundar ou atravessar o centro.
            if (dFrom2 < r2)
                return dTo2 < dFrom2 - 1e-5 || dClosest2 < dFrom2 - 1e-5;
            return true;
        }

        /// <summary>True se o passo penetra qualquer corpo sólido da lista.</summary>
        public static bool StepPenetratesAny(
            float fromX, float fromZ,
            float toX, float toZ,
            float moverRadius,
            IReadOnlyList<SolidBodyCircle> bodies)
        {
            if (!IsFinite(fromX) || !IsFinite(fromZ) || !IsFinite(toX) || !IsFinite(toZ) || !IsFinite(moverRadius))
                return true;
            if (bodies == null || bodies.Count == 0) return false;

            for (int i = 0; i < bodies.Count; i++)
            {
                var b = bodies[i];
                if (!IsFinite(b.X) || !IsFinite(b.Z) || !IsFinite(b.Radius) || b.Radius <= 0f) continue;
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
            if (!IsFinite(fromX) || !IsFinite(fromZ))
            {
                resolvedX = 0f;
                resolvedZ = 0f;
                return false;
            }
            if (!IsFinite(desiredX) || !IsFinite(desiredZ) || !IsFinite(moverRadius))
            {
                resolvedX = fromX;
                resolvedZ = fromZ;
                return true;
            }

            resolvedX = desiredX;
            resolvedZ = desiredZ;
            if (bodies == null || bodies.Count == 0) return false;

            double stepDx = (double)desiredX - fromX;
            double stepDz = (double)desiredZ - fromZ;
            double stepDistD = Math.Sqrt(stepDx * stepDx + stepDz * stepDz);
            if (double.IsNaN(stepDistD) || double.IsInfinity(stepDistD))
            {
                resolvedX = fromX;
                resolvedZ = fromZ;
                return true;
            }

            float stepDist = (float)stepDistD;
            float stepDirX = stepDistD > 1e-5 ? (float)(stepDx / stepDistD) : 0f;
            float stepDirZ = stepDistD > 1e-5 ? (float)(stepDz / stepDistD) : 0f;
            bool touched = false;

            for (int iter = 0; iter < SlideProjectionIterations; iter++)
            {
                bool iterMoved = false;
                for (int i = 0; i < bodies.Count; i++)
                {
                    var b = bodies[i];
                    if (!IsFinite(b.X) || !IsFinite(b.Z) || !IsFinite(b.Radius) || b.Radius <= 0f) continue;

                    float combined = moverRadius + b.Radius;
                    if (!IsFinite(combined) || combined <= 0f) continue;
                    float targetMin = combined + SeparationEpsilon;
                    if (!IsFinite(targetMin)) continue;

                    double combinedD = combined;
                    double combined2 = combinedD * combinedD;

                    double dx = (double)resolvedX - b.X;
                    double dz = (double)resolvedZ - b.Z;
                    double d2 = dx * dx + dz * dz;
                    if (d2 >= combined2) continue;

                    double fx = (double)fromX - b.X;
                    double fz = (double)fromZ - b.Z;
                    double dFrom2 = fx * fx + fz * fz;
                    // Se já começou sobreposto e está ativamente se afastando, deixa sair sem frear.
                    if (dFrom2 < combined2 && d2 > dFrom2 + 1e-5)
                        continue;

                    float nx, nz;
                    if (d2 > 1e-8)
                    {
                        double d = Math.Sqrt(d2);
                        nx = (float)(dx / d);
                        nz = (float)(dz / d);
                    }
                    else if (dFrom2 > 1e-8)
                    {
                        double dFrom = Math.Sqrt(dFrom2);
                        nx = (float)(fx / dFrom);
                        nz = (float)(fz / dFrom);
                    }
                    else
                    {
                        float ang = GoldenAngleRad * (i + 1);
                        nx = (float)Math.Cos(ang);
                        nz = (float)Math.Sin(ang);
                    }

                    // Pequeno viés determinístico de ombro para abordagens frontais deslizarem em vez de travar.
                    if (iter == 0 && stepDist > 0.05f && d2 > 1e-8)
                    {
                        float dot = stepDirX * nx + stepDirZ * nz;
                        if (dot < -0.98f)
                        {
                            float tx = -nz;
                            float tz = nx;
                            float tangential = stepDirX * tx + stepDirZ * tz;
                            float side = Math.Abs(tangential) >= 1e-4f
                                ? (tangential > 0f ? 1f : -1f)
                                : DeterministicHeadOnSide(stepDirX, stepDirZ, b.X, b.Z, i);
                            nx += tx * (side * HeadOnShoulderBias);
                            nz += tz * (side * HeadOnShoulderBias);
                            float nLen = (float)Math.Sqrt(nx * nx + nz * nz);
                            if (IsFinite(nLen) && nLen > 1e-6f)
                            {
                                nx /= nLen;
                                nz /= nLen;
                            }
                        }
                    }

                    float candX = b.X + nx * targetMin;
                    float candZ = b.Z + nz * targetMin;
                    if (!IsFinite(candX) || !IsFinite(candZ)) continue;

                    // Empurra apenas até a borda externa (preserva o componente tangencial do passo)
                    resolvedX = candX;
                    resolvedZ = candZ;
                    touched = true;
                    iterMoved = true;
                }
                if (!iterMoved) break;
            }

            if (touched)
            {
                // Impede que a projeção tangencial dê um salto maior do que o passo original + folga mínima de separação
                float maxAllowed = Math.Max(stepDist + 0.08f, 0.14f);
                double rdx = (double)resolvedX - fromX;
                double rdz = (double)resolvedZ - fromZ;
                double rDistD = Math.Sqrt(rdx * rdx + rdz * rdz);
                if (rDistD > maxAllowed && rDistD > 1e-6)
                {
                    double scale = maxAllowed / rDistD;
                    float clampedX = (float)(fromX + rdx * scale);
                    float clampedZ = (float)(fromZ + rdz * scale);
                    if (IsFinite(clampedX) && IsFinite(clampedZ))
                    {
                        resolvedX = clampedX;
                        resolvedZ = clampedZ;

                        // Re-projeta uma vez após o clamp para não recolocar o ator dentro de outro corpo.
                        float reProjX = clampedX;
                        float reProjZ = clampedZ;
                        if (ProjectOutOnce(fromX, fromZ, moverRadius, bodies, ref reProjX, ref reProjZ))
                        {
                            double pdx = (double)reProjX - fromX;
                            double pdz = (double)reProjZ - fromZ;
                            double pDistD = Math.Sqrt(pdx * pdx + pdz * pdz);
                            if (IsFinite(reProjX) && IsFinite(reProjZ) && pDistD <= maxAllowed * 1.15)
                            {
                                resolvedX = reProjX;
                                resolvedZ = reProjZ;
                            }
                        }
                    }
                    else
                    {
                        resolvedX = fromX;
                        resolvedZ = fromZ;
                    }
                }
            }

            return touched;
        }

        private static bool ProjectOutOnce(
            float fromX, float fromZ,
            float moverRadius,
            IReadOnlyList<SolidBodyCircle> bodies,
            ref float posX, ref float posZ)
        {
            bool moved = false;
            for (int i = 0; i < bodies.Count; i++)
            {
                var b = bodies[i];
                if (!IsFinite(b.X) || !IsFinite(b.Z) || !IsFinite(b.Radius) || b.Radius <= 0f) continue;

                float combined = moverRadius + b.Radius;
                if (!IsFinite(combined) || combined <= 0f) continue;
                float targetMin = combined + SeparationEpsilon;
                if (!IsFinite(targetMin)) continue;

                double combinedD = combined;
                double combined2 = combinedD * combinedD;

                double dx = (double)posX - b.X;
                double dz = (double)posZ - b.Z;
                double d2 = dx * dx + dz * dz;
                if (d2 >= combined2) continue;

                double fx = (double)fromX - b.X;
                double fz = (double)fromZ - b.Z;
                double dFrom2 = fx * fx + fz * fz;
                if (dFrom2 < combined2 && d2 > dFrom2 + 1e-5)
                    continue;

                float nx, nz;
                if (d2 > 1e-8)
                {
                    double d = Math.Sqrt(d2);
                    nx = (float)(dx / d);
                    nz = (float)(dz / d);
                }
                else if (dFrom2 > 1e-8)
                {
                    double dFrom = Math.Sqrt(dFrom2);
                    nx = (float)(fx / dFrom);
                    nz = (float)(fz / dFrom);
                }
                else
                {
                    float ang = GoldenAngleRad * (i + 1);
                    nx = (float)Math.Cos(ang);
                    nz = (float)Math.Sin(ang);
                }

                float candX = b.X + nx * targetMin;
                float candZ = b.Z + nz * targetMin;
                if (!IsFinite(candX) || !IsFinite(candZ)) continue;

                posX = candX;
                posZ = candZ;
                moved = true;
            }
            return moved;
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

            if (!IsFinite(maxPushPerActor))
                maxPushPerActor = 0.65f;

            int passes = Math.Max(1, iterations);
            bool anyOverlap = false;

            for (int pass = 0; pass < passes; pass++)
            {
                bool passHit = false;
                for (int i = 0; i < n; i++)
                {
                    var a = bodies[i];
                    if (!IsFinite(a.X) || !IsFinite(a.Z) || !IsFinite(a.Radius) || a.Radius <= 0f) continue;
                    float ax = a.X + outDx[i];
                    float az = a.Z + outDz[i];
                    if (!IsFinite(ax) || !IsFinite(az)) continue;

                    for (int j = i + 1; j < n; j++)
                    {
                        var b = bodies[j];
                        if (!IsFinite(b.X) || !IsFinite(b.Z) || !IsFinite(b.Radius) || b.Radius <= 0f) continue;
                        if (!a.Movable && !b.Movable) continue;

                        float bx = b.X + outDx[j];
                        float bz = b.Z + outDz[j];
                        if (!IsFinite(bx) || !IsFinite(bz)) continue;

                        float minDist = a.Radius + b.Radius + SeparationEpsilon;
                        if (!IsFinite(minDist) || minDist <= 0f) continue;

                        double dx = (double)ax - bx;
                        double dz = (double)az - bz;
                        double d2 = dx * dx + dz * dz;
                        double minDistD = minDist;
                        if (d2 >= minDistD * minDistD) continue;

                        float nx, nz, dist;
                        if (d2 > 1e-8)
                        {
                            double distD = Math.Sqrt(d2);
                            dist = (float)distD;
                            nx = (float)(dx / distD);
                            nz = (float)(dz / distD);
                        }
                        else
                        {
                            dist = 0f;
                            float ang = GoldenAngleRad * ((i + 1) * 7 + (j + 1));
                            nx = (float)Math.Cos(ang);
                            nz = (float)Math.Sin(ang);
                        }

                        float pen = minDist - dist;
                        if (!IsFinite(pen) || pen <= 0f) continue;

                        float shareA, shareB;
                        if (a.Movable && b.Movable)
                        {
                            float wA = IsFinite(a.Weight) ? Math.Max(0.1f, a.Weight) : 1f;
                            float wB = IsFinite(b.Weight) ? Math.Max(0.1f, b.Weight) : 1f;
                            float invA = 1f / wA;
                            float invB = 1f / wB;
                            float sum = invA + invB;
                            if (!IsFinite(sum) || sum <= 1e-12f)
                            {
                                shareA = 0.5f;
                                shareB = 0.5f;
                            }
                            else
                            {
                                shareA = invA / sum;
                                shareB = invB / sum;
                            }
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
                            float nextDxi = outDx[i] + nx * (pen * shareA);
                            float nextDzi = outDz[i] + nz * (pen * shareA);
                            if (IsFinite(nextDxi) && IsFinite(nextDzi))
                            {
                                outDx[i] = nextDxi;
                                outDz[i] = nextDzi;
                                ax = a.X + outDx[i];
                                az = a.Z + outDz[i];
                            }
                        }
                        if (shareB > 0f)
                        {
                            float nextDxj = outDx[j] - nx * (pen * shareB);
                            float nextDzj = outDz[j] - nz * (pen * shareB);
                            if (IsFinite(nextDxj) && IsFinite(nextDzj))
                            {
                                outDx[j] = nextDxj;
                                outDz[j] = nextDzj;
                            }
                        }

                        passHit = true;
                        anyOverlap = true;
                    }
                }
                if (!passHit) break;
            }

            if (anyOverlap && maxPushPerActor > 0f)
            {
                double max2 = (double)maxPushPerActor * maxPushPerActor;
                for (int i = 0; i < n; i++)
                {
                    if (!IsFinite(outDx[i]) || !IsFinite(outDz[i]))
                    {
                        outDx[i] = 0f;
                        outDz[i] = 0f;
                        continue;
                    }
                    double d2 = (double)outDx[i] * outDx[i] + (double)outDz[i] * outDz[i];
                    if (d2 > max2)
                    {
                        double s = maxPushPerActor / Math.Sqrt(d2);
                        outDx[i] = (float)(outDx[i] * s);
                        outDz[i] = (float)(outDz[i] * s);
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
            return TryPickClearDisplacement(fromX, fromZ, pushX, pushZ, canStandAt, out resolvedX, out resolvedZ, preferredSide: 1);
        }

        /// <summary>
        /// Tenta aplicar o deslocamento (<paramref name="pushX"/>, <paramref name="pushZ"/>) validado por
        /// <paramref name="canStandAt"/>, testando primeiro os desvios do lado indicado por <paramref name="preferredSide"/>
        /// (&gt;= 0 testa ângulos positivos antes dos negativos; &lt; 0 testa negativos antes) para reduzir oscilação.
        /// </summary>
        public static bool TryPickClearDisplacement(
            float fromX, float fromZ,
            float pushX, float pushZ,
            Func<float, float, bool> canStandAt,
            out float outX, out float outZ,
            int preferredSide)
        {
            if (!IsFinite(fromX) || !IsFinite(fromZ))
            {
                outX = 0f;
                outZ = 0f;
                return false;
            }

            outX = fromX;
            outZ = fromZ;
            if (!IsFinite(pushX) || !IsFinite(pushZ)) return false;

            double magD = Math.Sqrt((double)pushX * pushX + (double)pushZ * pushZ);
            if (double.IsNaN(magD) || double.IsInfinity(magD) || magD < 1e-5) return false;

            if (canStandAt == null)
            {
                float directX = fromX + pushX;
                float directZ = fromZ + pushZ;
                if (!IsFinite(directX) || !IsFinite(directZ)) return false;
                outX = directX;
                outZ = directZ;
                return true;
            }

            double dirX = pushX / magD;
            double dirZ = pushZ / magD;
            double sideSign = preferredSide >= 0 ? 1.0 : -1.0;

            for (int scaleIdx = 0; scaleIdx < 2; scaleIdx++)
            {
                double dist = scaleIdx == 0 ? magD : magD * 0.65;
                for (int a = 0; a < SidestepAnglesDeg.Length; a++)
                {
                    double rad = (SidestepAnglesDeg[a] * sideSign) * (Math.PI / 180.0);
                    double c = Math.Cos(rad);
                    double s = Math.Sin(rad);
                    double rx = dirX * c - dirZ * s;
                    double rz = dirX * s + dirZ * c;
                    float candX = (float)(fromX + rx * dist);
                    float candZ = (float)(fromZ + rz * dist);
                    if (!IsFinite(candX) || !IsFinite(candZ)) continue;
                    if (canStandAt(candX, candZ))
                    {
                        outX = candX;
                        outZ = candZ;
                        return true;
                    }
                }
            }

            return false;
        }
    }
}
