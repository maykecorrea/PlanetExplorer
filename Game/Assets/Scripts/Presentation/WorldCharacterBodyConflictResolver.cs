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
        private static readonly List<SolidBodyCircle> ScratchCircles = new List<SolidBodyCircle>(64);
        private static float[] ScratchDx = new float[64];
        private static float[] ScratchDz = new float[64];
        private static bool[] ScratchPinned = new bool[64];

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
            contactedBody = CharacterBodyConflictRules.ResolveMoveWithCircularSlide(
                from.x, from.z,
                desired.x, desired.z,
                moverRadius,
                bodies,
                out float rx, out float rz);
            return new Vector3(rx, desired.y, rz);
        }

        /// <summary>
        /// Executa a separação mútua pós-movimento sobre <paramref name="handles"/>.
        /// Para cada par sobreposto:
        /// - tenta mover cada ator usando <paramref name="canStep"/> com desvio angular (contorna pilares/paredes);
        /// - se um ator ficar completamente encurralado contra uma parede, transfere a separação restante para o outro ator
        ///   móvel, garantindo que os dois corpos nunca fiquem fundidos um dentro do outro.
        /// </summary>
        public static bool ResolveWorldOverlaps(
            IReadOnlyList<WorldBodyHandle> handles,
            Func<int, Vector3, Vector3, bool> canStep,
            Action<int, Vector3> applyNewPos,
            float maxPushPerFrame = 0.70f,
            int iterations = 4)
        {
            if (handles == null || handles.Count < 2 || applyNewPos == null) return false;
            int n = handles.Count;
            EnsureCapacity(n);

            ScratchCircles.Clear();
            for (int i = 0; i < n; i++)
            {
                var h = handles[i];
                if (h.Transform != null && h.Transform.gameObject.activeInHierarchy && h.Radius > 0f)
                {
                    Vector3 p = h.Transform.position;
                    ScratchCircles.Add(new SolidBodyCircle(p.x, p.z, h.Radius, h.Movable, h.Weight));
                }
                else
                {
                    ScratchCircles.Add(new SolidBodyCircle(1e6f + i * 10f, 1e6f, 0f, false, 0f));
                }
                if (i < ScratchPinned.Length) ScratchPinned[i] = false;
            }

            if (!CharacterBodyConflictRules.ComputeMutualSeparationPass(ScratchCircles, ScratchDx, ScratchDz, maxPushPerFrame, iterations))
                return false;

            bool anyApplied = false;
            bool anyPinned = false;

            for (int i = 0; i < n; i++)
            {
                var h = handles[i];
                if (!h.Movable || h.Transform == null || !h.Transform.gameObject.activeInHierarchy) continue;
                float dx = ScratchDx[i];
                float dz = ScratchDz[i];
                if (dx * dx + dz * dz < 1e-7f) continue;

                Vector3 from = h.Transform.position;
                int capturedIndex = i;
                bool ok = CharacterBodyConflictRules.TryPickClearDisplacement(
                    from.x, from.z, dx, dz,
                    (cx, cz) => canStep == null || canStep(capturedIndex, from, new Vector3(cx, from.y, cz)),
                    out float rx, out float rz);

                if (ok && (rx - from.x) * (rx - from.x) + (rz - from.z) * (rz - from.z) > 1e-7f)
                {
                    applyNewPos(i, new Vector3(rx, from.y, rz));
                    anyApplied = true;
                }
                else if (i < ScratchPinned.Length)
                {
                    ScratchPinned[i] = true;
                    anyPinned = true;
                }
            }

            // 2ª passagem de segurança: se algum ator estava prensado num pilar/parede e não pôde recuar,
            // trata-o como imóvel e transfere 100% da separação restante para o outro ator livre!
            if (anyPinned)
            {
                ScratchCircles.Clear();
                for (int i = 0; i < n; i++)
                {
                    var h = handles[i];
                    if (h.Transform != null && h.Transform.gameObject.activeInHierarchy && h.Radius > 0f)
                    {
                        Vector3 p = h.Transform.position;
                        bool movable = h.Movable && (i >= ScratchPinned.Length || !ScratchPinned[i]);
                        ScratchCircles.Add(new SolidBodyCircle(p.x, p.z, h.Radius, movable, h.Weight));
                    }
                    else
                    {
                        ScratchCircles.Add(new SolidBodyCircle(1e6f + i * 10f, 1e6f, 0f, false, 0f));
                    }
                }

                if (CharacterBodyConflictRules.ComputeMutualSeparationPass(ScratchCircles, ScratchDx, ScratchDz, maxPushPerFrame, 3))
                {
                    for (int i = 0; i < n; i++)
                    {
                        var h = handles[i];
                        bool movable = h.Movable && (i >= ScratchPinned.Length || !ScratchPinned[i]);
                        if (!movable || h.Transform == null || !h.Transform.gameObject.activeInHierarchy) continue;
                        float dx = ScratchDx[i];
                        float dz = ScratchDz[i];
                        if (dx * dx + dz * dz < 1e-7f) continue;

                        Vector3 from = h.Transform.position;
                        int capturedIndex = i;
                        bool ok = CharacterBodyConflictRules.TryPickClearDisplacement(
                            from.x, from.z, dx, dz,
                            (cx, cz) => canStep == null || canStep(capturedIndex, from, new Vector3(cx, from.y, cz)),
                            out float rx, out float rz);

                        if (ok && (rx - from.x) * (rx - from.x) + (rz - from.z) * (rz - from.z) > 1e-7f)
                        {
                            applyNewPos(i, new Vector3(rx, from.y, rz));
                            anyApplied = true;
                        }
                    }
                }
            }

            return anyApplied;
        }

        private static void EnsureCapacity(int n)
        {
            if (ScratchDx.Length < n || ScratchDz.Length < n || ScratchPinned.Length < n)
            {
                int next = Mathf.NextPowerOfTwo(Mathf.Max(64, n));
                ScratchDx = new float[next];
                ScratchDz = new float[next];
                ScratchPinned = new bool[next];
            }
        }
    }
}
