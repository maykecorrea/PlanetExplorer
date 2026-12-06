using System;

namespace PlanetDiscover.Core.Monsters
{
    /// <summary>
    /// Locomoção procedural para monstros SEM rig que andam no chão (Planta Carnívora, colossos estáticos):
    /// o corpo visual fica PLANTADO no chão (âncora) e só se desloca em saltos curtos (arco + achatamento na
    /// aterrissagem) que alcançam a posição lógica — entre saltos não há translação, logo não há deslize.
    /// Sem Unity (testável).
    /// </summary>
    public sealed class HopGaitPlanner
    {
        public float Height { get; set; }
        /// <summary>Distância lógica→âncora que dispara o salto (fração da altura).</summary>
        public const float TriggerHeightFrac = 0.10f;
        /// <summary>Atraso máximo tolerado antes de forçar (fração da altura); acima disso = teleporte.</summary>
        public const float SnapHeightFrac = 2.5f;
        public const float HopSeconds = 0.26f;
        public const float ArcHeightFrac = 0.10f;

        private GaitVec _anchor, _from, _to;
        private bool _init, _hopping;
        private float _t;
        public int Hops { get; private set; }
        public bool IsHopping => _hopping;
        /// <summary>0..1 do salto em curso.</summary>
        public float Progress => _hopping ? Math.Min(1f, _t) : 0f;
        public GaitVec Visual { get; private set; }
        public float Lift { get; private set; }
        /// <summary>1 = normal; &lt;1 achatado na aterrissagem; &gt;1 esticado no ar.</summary>
        public float Squash { get; private set; } = 1f;

        public HopGaitPlanner(float height) { Height = Math.Max(0.1f, height); }

        private bool _request;
        /// <summary>Pede um salto no próximo Step mesmo sem atraso de posição (ex.: virar no lugar com as patas plantadas).</summary>
        public void RequestHop() { _request = true; }

        public void Reset(GaitVec logical) { _anchor = logical; _init = true; _hopping = false; Visual = logical; Lift = 0f; Squash = 1f; }

        public void Step(float dt, GaitVec logical, GaitVec velocity)
        {
            if (!_init) Reset(logical);
            float lag = GaitVec.FlatDistance(logical, _anchor);
            if (lag > SnapHeightFrac * Height * 2f) { Reset(logical); return; }
            if (!_hopping && (lag > TriggerHeightFrac * Height || _request))
            {
                _request = false;
                _hopping = true; _t = 0f; _from = _anchor;
                Hops++;
            }
            if (_hopping)
            {
                // mira onde o corpo lógico vai estar no fim do salto (com a velocidade atual), limitado ao atraso máximo
                float rem = (1f - _t) * HopSeconds;
                _to = logical + new GaitVec(velocity.X, 0f, velocity.Z) * rem;
                _t += dt / HopSeconds;
                float u = Math.Min(1f, _t);
                float s = u * u * (3f - 2f * u);
                Visual = GaitVec.Lerp(_from, _to, s);
                Lift = ArcHeightFrac * Height * (float)Math.Sin(Math.PI * u);
                Squash = 1f + 0.10f * (float)Math.Sin(Math.PI * u) - (u > 0.85f ? 0.18f * (u - 0.85f) / 0.15f : 0f);
                if (u >= 1f) { _hopping = false; _anchor = _to; Visual = _anchor; Lift = 0f; Squash = 0.82f; }
            }
            else
            {
                Visual = _anchor; Lift = 0f;
                Squash += (1f - Squash) * Math.Min(1f, dt * 10f); // volta do achatado
            }
        }
    }
}
