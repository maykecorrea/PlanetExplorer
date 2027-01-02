using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Navigation;
using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Identifica um corpo sólido 3D em cena para o resolvedor global de conflito entre personagens.
    /// </summary>
    public struct WorldBodyHandle
    {
        public Transform Transform;
        public float Radius;
        public bool Movable;
        public float Weight;

        public WorldBodyHandle(Transform transform, float radius, bool movable = true, float weight = 1f)
        {
            Transform = transform;
            Radius = radius;
            Movable = movable;
            Weight = movable ? Mathf.Max(0.1f, weight) : 0f;
        }
    }

    /// <summary>
    /// Resolvedor compartilhado (zero-GC) de conflito físico entre corpos de personagens em TODAS as cenas 3D:
    /// Herói, Companheiros (Valerius Korr, Aurelia, Dante, Rhea, Lucien, Nyra, Kael/Aelira), NPCs, Inimigos e Chefes.
    ///
    /// Combina:
    /// 1. <see cref="SlideStepAroundBodies"/> — deslize tangencial suave ao redor do ombro de outros personagens durante o passo;
    /// 2. <see cref="ResolveWorldOverlaps"/> — passe duro pós-movimento que elimina qualquer sobreposição residual,
    ///    com desvio angular em torno de pilares/paredes e transferência automática de empurrão quando um dos atores está
    ///    encurralado contra uma parede.
    /// </summary>
    public static class WorldCharacterBodyConflictResolver
    {
        private const float VerticalSeparationBandMeters = 2.2f;
        private const float DefaultMaxPushPerFrame = 0.70f;
        private const float GoldenAngleRad = 2.39996323f;
        private const float MinMoveSqrEpsilon = 1e-7f;
        private const float BudgetEpsilon = 1e-5f;
        private const float DeflectionProjectionThreshold = 0.90f;

        private static readonly List<SolidBodyCircle> ScratchCircles = new List<SolidBodyCircle>(64);
        private static float[] ScratchDx = new float[64];
        private static float[] ScratchDz = new float[64];
        private static float[] ScratchPosX = new float[64];
        private static float[] ScratchPosY = new float[64];
        private static float[] ScratchPosZ = new float[64];
        private static float[] ScratchRadius = new float[64];
        private static float[] ScratchWeight = new float[64];
        private static bool[] ScratchMovable = new bool[64];
        private static bool[] ScratchActive = new bool[64];
        private static bool[] ScratchPinned = new bool[64];
        private static float[] ScratchUsedPush = new float[64];

        /// <summary>Raio corporal recomendado para companheiros (armaduras pesadas como Valerius/Dante recebem folga extra).</summary>
        public static float ResolveCompanionRadius(Transform actor)
        {
            if (actor == null) return CharacterBodyConflictRules.CompanionBodyRadius;
            string n = actor.name ?? "";
            if (n.IndexOf("valerius", StringComparison.OrdinalIgnoreCase) >= 0
                || n.IndexOf("korr", StringComparison.OrdinalIgnoreCase) >= 0
                || n.IndexOf("dante", StringComparison.OrdinalIgnoreCase) >= 0
                || n.IndexOf("colosso", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return CharacterBodyConflictRules.ArmoredCompanionBodyRadius;
            }
            return CharacterBodyConflictRules.CompanionBodyRadius;
        }

        /// <summary>True se o passo XZ de <paramref name="from"/> para <paramref name="to"/> entra em qualquer corpo sólido.</summary>
        public static bool IsStepBlockedByBodies(Vector3 from, Vector3 to, float moverRadius, IReadOnlyList<SolidBodyCircle> bodies)
        {
            if (bodies == null || bodies.Count == 0) return false;
            if (!IsFiniteXZ(from) || !IsFiniteXZ(to) || !IsFinite(moverRadius) || moverRadius < 0f)
                return true;
            return CharacterBodyConflictRules.StepPenetratesAny(from.x, from.z, to.x, to.z, moverRadius, bodies);
        }

        /// <summary>
        /// Projeta um destino XZ desejado para fora de todos os corpos sólidos preservando o deslize tangencial.
        /// Mantém a coordenada Y de <paramref name="desired"/> intacta.
        /// </summary>
        public static Vector3 SlideStepAroundBodies(
            Vector3 from,
            Vector3 desired,
            float moverRadius,
            IReadOnlyList<SolidBodyCircle> bodies,
            out bool contactedBody)
        {
            if (!IsFiniteXYZ(desired))
            {
                contactedBody = true;
                return IsFiniteXYZ(from) ? from : Vector3.zero;
            }
            if (!IsFiniteXZ(from) || !IsFinite(moverRadius) || moverRadius < 0f)
            {
                contactedBody = true;
                return IsFiniteXYZ(from) ? from : desired;
            }

            contactedBody = CharacterBodyConflictRules.ResolveMoveWithCircularSlide(
                from.x, from.z,
                desired.x, desired.z,
                moverRadius,
                bodies,
                out float rx, out float rz);
            if (!IsFinite(rx) || !IsFinite(rz))
            {
                contactedBody = true;
                return IsFiniteXYZ(from) ? from : desired;
            }
            return new Vector3(rx, desired.y, rz);
        }

        /// <summary>
        /// Executa a separação mútua pós-movimento sobre <paramref name="handles"/>.
        /// Para cada par sobreposto:
        /// - ignora pares em andares distintos (diferença vertical &gt; 2,2 m);
        /// - tenta mover cada ator usando <paramref name="canStep"/> com desvio angular (contorna pilares/paredes);
        /// - se um ator ficar encurralado ou desviado contra uma parede, transfere a separação restante para o outro ator
        ///   móvel dentro do mesmo orçamento cumulativo <paramref name="maxPushPerFrame"/>.
        /// </summary>
        public static bool ResolveWorldOverlaps(
            IReadOnlyList<WorldBodyHandle> handles,
            Func<int, Vector3, Vector3, bool> canStep,
            Action<int, Vector3> applyNewPos,
            float maxPushPerFrame = DefaultMaxPushPerFrame,
            int iterations = 4)
        {
            if (handles == null || handles.Count < 2 || applyNewPos == null) return false;
            if (!IsFinite(maxPushPerFrame) || maxPushPerFrame <= 0f) return false;

            int n = handles.Count;
            int safeIterations = iterations < 1 ? 1 : iterations;
            EnsureCapacity(n);

            int activeCount = PopulateSnapshot(handles, n, resetState: true, maxPushPerFrame, out bool hasMultiFloor);
            if (activeCount < 2) return false;

            bool hasOverlap = hasMultiFloor
                ? ComputeSeparationWithYBand(n, maxPushPerFrame, safeIterations)
                : CharacterBodyConflictRules.ComputeMutualSeparationPass(ScratchCircles, ScratchDx, ScratchDz, maxPushPerFrame, safeIterations);
            if (!hasOverlap) return false;

            ClampDisplacementsToRemainingBudget(n, maxPushPerFrame);

            bool anyApplied = false;
            bool anyPinnedOrDeflected = false;

            ApplySeparationPass(
                handles, n, canStep, applyNewPos, maxPushPerFrame, isSecondPass: false,
                ref anyApplied, ref anyPinnedOrDeflected);

            // 2ª passagem de segurança: se algum ator ficou prensado ou foi desviado por pilar/parede,
            // trata-o como imóvel e transfere a separação restante para o outro ator livre
            // respeitando o mesmo orçamento cumulativo maxPushPerFrame.
            if (anyPinnedOrDeflected)
            {
                activeCount = PopulateSnapshot(handles, n, resetState: false, maxPushPerFrame, out hasMultiFloor);
                if (activeCount >= 2)
                {
                    bool hasRemainingOverlap = hasMultiFloor
                        ? ComputeSeparationWithYBand(n, maxPushPerFrame, 3)
                        : CharacterBodyConflictRules.ComputeMutualSeparationPass(ScratchCircles, ScratchDx, ScratchDz, maxPushPerFrame, 3);
                    if (hasRemainingOverlap)
                    {
                        ClampDisplacementsToRemainingBudget(n, maxPushPerFrame);
                        ApplySeparationPass(
                            handles, n, canStep, applyNewPos, maxPushPerFrame, isSecondPass: true,
                            ref anyApplied, ref anyPinnedOrDeflected);
                    }
                }
            }

            return anyApplied;
        }

        private static int PopulateSnapshot(
            IReadOnlyList<WorldBodyHandle> handles,
            int n,
            bool resetState,
            float maxPushPerFrame,
            out bool hasMultiFloor)
        {
            ScratchCircles.Clear();
            float minY = float.PositiveInfinity;
            float maxY = float.NegativeInfinity;
            int activeCount = 0;

            for (int i = 0; i < n; i++)
            {
                if (resetState)
                {
                    ScratchPinned[i] = false;
                    ScratchUsedPush[i] = 0f;
                }

                bool active = false;
                float px = 1e6f + i * 10f;
                float py = 0f;
                float pz = 1e6f;
                float radius = 0f;
                bool baseMovable = false;
                float weight = 0f;

                if (i < handles.Count)
                {
                    var h = handles[i];
                    if (h.Transform != null
                        && h.Transform.gameObject.activeInHierarchy
                        && IsFinite(h.Radius)
                        && h.Radius > 0f)
                    {
                        Vector3 p = h.Transform.position;
                        if (IsFiniteXYZ(p))
                        {
                            active = true;
                            px = p.x;
                            py = p.y;
                            pz = p.z;
                            radius = h.Radius;
                            baseMovable = h.Movable;
                            weight = baseMovable
                                ? (IsFinite(h.Weight) && h.Weight > 0f ? Mathf.Max(0.1f, h.Weight) : 1f)
                                : 0f;
                            if (py < minY) minY = py;
                            if (py > maxY) maxY = py;
                            activeCount++;
                        }
                    }
                }

                ScratchActive[i] = active;
                ScratchPosX[i] = px;
                ScratchPosY[i] = py;
                ScratchPosZ[i] = pz;
                ScratchRadius[i] = radius;
                ScratchMovable[i] = baseMovable;
                ScratchWeight[i] = weight;

                bool circleMovable = active && baseMovable && !ScratchPinned[i]
                    && (maxPushPerFrame - ScratchUsedPush[i] > BudgetEpsilon);
                ScratchCircles.Add(active
                    ? new SolidBodyCircle(px, pz, radius, circleMovable, weight)
                    : new SolidBodyCircle(px, pz, 0f, false, 0f));
            }

            hasMultiFloor = activeCount >= 2 && ((double)maxY - minY) > VerticalSeparationBandMeters;
            return activeCount;
        }

        private static void ApplySeparationPass(
            IReadOnlyList<WorldBodyHandle> handles,
            int n,
            Func<int, Vector3, Vector3, bool> canStep,
            Action<int, Vector3> applyNewPos,
            float maxPushPerFrame,
            bool isSecondPass,
            ref bool anyApplied,
            ref bool anyPinnedOrDeflected)
        {
            for (int i = 0; i < n; i++)
            {
                if (i >= handles.Count || !ScratchActive[i]) continue;
                bool movable = ScratchMovable[i] && !ScratchPinned[i];
                if (!movable) continue;

                float remaining = maxPushPerFrame - ScratchUsedPush[i];
                if (remaining <= BudgetEpsilon) continue;

                var h = handles[i];
                if (h.Transform == null || !h.Transform.gameObject.activeInHierarchy)
                {
                    MarkInactive(i);
                    continue;
                }

                float dx = ScratchDx[i];
                float dz = ScratchDz[i];
                if (!IsFinite(dx) || !IsFinite(dz)) continue;
                float pushD2 = dx * dx + dz * dz;
                if (!IsFinite(pushD2) || pushD2 < MinMoveSqrEpsilon) continue;

                // Em Pass 1, se o ator anterior moveu e eliminou totalmente a sobreposição deste ator,
                // evita empurrão desnecessário com base na posição antiga.
                if (!isSecondPass && !IsOverlappingAnyActiveInBand(i, n)) continue;

                Vector3 from = h.Transform.position;
                if (!IsFiniteXYZ(from))
                {
                    MarkInactive(i);
                    continue;
                }

                float rem2 = remaining * remaining;
                if (pushD2 > rem2)
                {
                    float scale = remaining / Mathf.Sqrt(pushD2);
                    dx *= scale;
                    dz *= scale;
                    pushD2 = rem2;
                }

                int capturedIndex = i;
                int preferredSide = (i & 1) == 0 ? 1 : -1;
                bool ok = CharacterBodyConflictRules.TryPickClearDisplacement(
                    from.x, from.z, dx, dz,
                    (cx, cz) => IsFinite(cx) && IsFinite(cz)
                        && (canStep == null || canStep(capturedIndex, from, new Vector3(cx, from.y, cz))),
                    out float rx, out float rz,
                    preferredSide);

                bool movedCandidate = ok && IsFinite(rx) && IsFinite(rz)
                    && (rx - from.x) * (rx - from.x) + (rz - from.z) * (rz - from.z) > MinMoveSqrEpsilon;

                if (movedCandidate)
                {
                    applyNewPos(i, new Vector3(rx, from.y, rz));

                    if (h.Transform == null || !h.Transform.gameObject.activeInHierarchy)
                    {
                        MarkInactive(i);
                        anyApplied = true;
                        continue;
                    }

                    Vector3 actual = h.Transform.position;
                    if (!IsFiniteXYZ(actual))
                    {
                        if (!isSecondPass)
                        {
                            ScratchPinned[i] = true;
                            anyPinnedOrDeflected = true;
                        }
                        continue;
                    }

                    float moveDx = actual.x - from.x;
                    float moveDz = actual.z - from.z;
                    float movedD2 = moveDx * moveDx + moveDz * moveDz;
                    if (!IsFinite(movedD2) || movedD2 <= MinMoveSqrEpsilon)
                    {
                        if (!isSecondPass)
                        {
                            ScratchPinned[i] = true;
                            anyPinnedOrDeflected = true;
                        }
                        continue;
                    }

                    float movedDist = Mathf.Sqrt(movedD2);
                    ScratchPosX[i] = actual.x;
                    ScratchPosY[i] = actual.y;
                    ScratchPosZ[i] = actual.z;
                    if (IsFinite(movedDist) && movedDist > 0f)
                        ScratchUsedPush[i] += movedDist;

                    if (!isSecondPass)
                    {
                        float pushMag = Mathf.Sqrt(pushD2);
                        float projAlongDesired = pushMag > 1e-5f ? (moveDx * dx + moveDz * dz) / pushMag : pushMag;
                        if (projAlongDesired < pushMag * DeflectionProjectionThreshold)
                        {
                            ScratchPinned[i] = true;
                            anyPinnedOrDeflected = true;
                        }
                    }

                    bool stillMovable = ScratchMovable[i] && !ScratchPinned[i]
                        && (maxPushPerFrame - ScratchUsedPush[i] > BudgetEpsilon);
                    ScratchCircles[i] = new SolidBodyCircle(actual.x, actual.z, ScratchRadius[i], stillMovable, ScratchWeight[i]);
                    anyApplied = true;
                }
                else if (!isSecondPass)
                {
                    ScratchPinned[i] = true;
                    anyPinnedOrDeflected = true;
                }
            }
        }

        private static bool ComputeSeparationWithYBand(int n, float maxPushPerFrame, int iterations)
        {
            for (int i = 0; i < n; i++)
            {
                ScratchDx[i] = 0f;
                ScratchDz[i] = 0f;
            }
            if (n < 2) return false;

            int passes = iterations < 1 ? 1 : iterations;
            bool anyOverlap = false;

            for (int pass = 0; pass < passes; pass++)
            {
                bool passHit = false;
                for (int i = 0; i < n; i++)
                {
                    if (!ScratchActive[i]) continue;
                    float rA = ScratchRadius[i];
                    if (!IsFinite(rA) || rA <= 0f) continue;

                    bool movableA = ScratchMovable[i] && !ScratchPinned[i]
                        && (maxPushPerFrame - ScratchUsedPush[i] > BudgetEpsilon);
                    float ax = ScratchPosX[i] + ScratchDx[i];
                    float ay = ScratchPosY[i];
                    float az = ScratchPosZ[i] + ScratchDz[i];
                    float wA = ScratchWeight[i];

                    for (int j = i + 1; j < n; j++)
                    {
                        if (!ScratchActive[j]) continue;
                        float rB = ScratchRadius[j];
                        if (!IsFinite(rB) || rB <= 0f) continue;

                        bool movableB = ScratchMovable[j] && !ScratchPinned[j]
                            && (maxPushPerFrame - ScratchUsedPush[j] > BudgetEpsilon);
                        if (!movableA && !movableB) continue;

                        if (Math.Abs((double)ay - ScratchPosY[j]) > VerticalSeparationBandMeters) continue;

                        float bx = ScratchPosX[j] + ScratchDx[j];
                        float bz = ScratchPosZ[j] + ScratchDz[j];
                        float minDist = rA + rB + CharacterBodyConflictRules.SeparationEpsilon;

                        float dx = ax - bx;
                        float dz = az - bz;
                        float d2 = dx * dx + dz * dz;
                        if (!IsFinite(d2) || d2 >= minDist * minDist) continue;

                        float nx, nz, dist;
                        if (d2 > 1e-8f)
                        {
                            dist = Mathf.Sqrt(d2);
                            nx = dx / dist;
                            nz = dz / dist;
                        }
                        else
                        {
                            dist = 0f;
                            float ang = GoldenAngleRad * ((i + 1) * 7 + (j + 1));
                            nx = Mathf.Cos(ang);
                            nz = Mathf.Sin(ang);
                        }

                        float pen = minDist - dist;
                        float shareA, shareB;
                        if (movableA && movableB)
                        {
                            float invA = 1f / Mathf.Max(0.1f, wA);
                            float invB = 1f / Mathf.Max(0.1f, ScratchWeight[j]);
                            float sum = invA + invB;
                            shareA = invA / sum;
                            shareB = invB / sum;
                        }
                        else if (movableA)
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
                            ScratchDx[i] += nx * (pen * shareA);
                            ScratchDz[i] += nz * (pen * shareA);
                            ax = ScratchPosX[i] + ScratchDx[i];
                            az = ScratchPosZ[i] + ScratchDz[i];
                        }
                        if (shareB > 0f)
                        {
                            ScratchDx[j] -= nx * (pen * shareB);
                            ScratchDz[j] -= nz * (pen * shareB);
                        }

                        passHit = true;
                        anyOverlap = true;
                    }
                }
                if (!passHit) break;
            }

            return anyOverlap;
        }

        private static bool IsOverlappingAnyActiveInBand(int idx, int n)
        {
            if (!ScratchActive[idx]) return false;
            float ax = ScratchPosX[idx];
            float ay = ScratchPosY[idx];
            float az = ScratchPosZ[idx];
            float rA = ScratchRadius[idx];
            if (!IsFinite(ax) || !IsFinite(ay) || !IsFinite(az) || !IsFinite(rA) || rA <= 0f)
                return false;

            for (int j = 0; j < n; j++)
            {
                if (j == idx || !ScratchActive[j]) continue;
                float rB = ScratchRadius[j];
                if (!IsFinite(rB) || rB <= 0f) continue;
                if (Math.Abs((double)ay - ScratchPosY[j]) > VerticalSeparationBandMeters) continue;

                float dx = ax - ScratchPosX[j];
                float dz = az - ScratchPosZ[j];
                float minDist = rA + rB + CharacterBodyConflictRules.SeparationEpsilon;
                float d2 = dx * dx + dz * dz;
                if (IsFinite(d2) && d2 < minDist * minDist)
                    return true;
            }

            return false;
        }

        private static void ClampDisplacementsToRemainingBudget(int n, float maxPushPerFrame)
        {
            for (int i = 0; i < n; i++)
            {
                float dx = ScratchDx[i];
                float dz = ScratchDz[i];
                if (!IsFinite(dx) || !IsFinite(dz))
                {
                    ScratchDx[i] = 0f;
                    ScratchDz[i] = 0f;
                    continue;
                }

                float remaining = maxPushPerFrame - ScratchUsedPush[i];
                if (remaining <= BudgetEpsilon)
                {
                    ScratchDx[i] = 0f;
                    ScratchDz[i] = 0f;
                    continue;
                }

                float d2 = dx * dx + dz * dz;
                if (!IsFinite(d2))
                {
                    ScratchDx[i] = 0f;
                    ScratchDz[i] = 0f;
                    continue;
                }

                float rem2 = remaining * remaining;
                if (d2 > rem2)
                {
                    float scale = remaining / Mathf.Sqrt(d2);
                    ScratchDx[i] = dx * scale;
                    ScratchDz[i] = dz * scale;
                }
            }
        }

        private static void MarkInactive(int i)
        {
            ScratchActive[i] = false;
            ScratchCircles[i] = new SolidBodyCircle(1e6f + i * 10f, 1e6f, 0f, false, 0f);
        }

        private static bool IsFinite(float v)
        {
            return !float.IsNaN(v) && !float.IsInfinity(v);
        }

        private static bool IsFiniteXZ(Vector3 v)
        {
            return IsFinite(v.x) && IsFinite(v.z);
        }

        private static bool IsFiniteXYZ(Vector3 v)
        {
            return IsFinite(v.x) && IsFinite(v.y) && IsFinite(v.z);
        }

        private static void EnsureCapacity(int n)
        {
            if (ScratchDx.Length < n
                || ScratchDz.Length < n
                || ScratchPosX.Length < n
                || ScratchPosY.Length < n
                || ScratchPosZ.Length < n
                || ScratchRadius.Length < n
                || ScratchWeight.Length < n
                || ScratchMovable.Length < n
                || ScratchActive.Length < n
                || ScratchPinned.Length < n
                || ScratchUsedPush.Length < n)
            {
                int next = Mathf.NextPowerOfTwo(Mathf.Max(64, n));
                ScratchDx = new float[next];
                ScratchDz = new float[next];
                ScratchPosX = new float[next];
                ScratchPosY = new float[next];
                ScratchPosZ = new float[next];
                ScratchRadius = new float[next];
                ScratchWeight = new float[next];
                ScratchMovable = new bool[next];
                ScratchActive = new bool[next];
                ScratchPinned = new bool[next];
                ScratchUsedPush = new float[next];
            }
        }
    }
}
