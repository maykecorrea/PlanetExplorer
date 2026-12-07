using System;

namespace PlanetDiscover.Core.Monsters
{
    /// <summary>
    /// Pés de bípede presos no chão enquanto o corpo está parado (idle, guarda, girar no lugar):
    /// cada pé fica TRAVADO onde pisou; quando o corpo gira/desloca e o pé "desejado" (pose animada) se afasta
    /// mais que o limite (distância ou torção), aquele pé dá um passo curto (arco com levantada) até o novo lugar.
    /// Um pé por vez, alternando — o outro segura o peso. Sem Unity (testável em EditMode puro).
    /// </summary>
    public sealed class BipedFootPinPlanner
    {
        /// <summary>Distância (fração da altura do quadril) que dispara o passo.</summary>
        public const float StepDistanceHipFrac = 0.11f;
        /// <summary>Torção do pé (graus) que dispara o passo.</summary>
        public const float StepTwistDeg = 26f;
        public const float StepSeconds = 0.24f;
        public const float LiftHipFrac = 0.09f;

        private readonly GaitVec[] _pin = new GaitVec[2];
        private readonly float[] _pinYaw = new float[2];
        private readonly GaitVec[] _from = new GaitVec[2];
        private readonly float[] _fromYaw = new float[2];
        private readonly bool[] _swing = new bool[2];
        private readonly float[] _t = new float[2];
        private readonly float[] _dur = { StepSeconds, StepSeconds };
        private readonly GaitVec[] _out = new GaitVec[2];
        private readonly float[] _outYaw = new float[2];
        private readonly float[] _lift = new float[2];
        private bool _active;
        private int _lastStepped = 1;

        public float HipHeight { get; set; }
        public bool Active => _active;
        public int StepsTaken { get; private set; }
        public GaitVec Foot(int i) => _out[i];
        public float FootYaw(int i) => _outYaw[i];
        public float Lift(int i) => _lift[i];
        public bool IsSwinging(int i) => _swing[i];

        public BipedFootPinPlanner(float hipHeight) { HipHeight = Math.Max(0.2f, hipHeight); }

        public void Release() { _active = false; _swing[0] = _swing[1] = false; }

        /// <param name="desired">posição do pé na pose animada (mundo)</param>
        /// <param name="desiredYaw">yaw do pé na pose animada (graus)</param>
        /// <param name="pin">true = corpo parado: prende os pés</param>
        public void Step(float dt, GaitVec[] desired, float[] desiredYaw, bool pin)
        {
            if (!pin)
            {
                _active = false;
                for (int i = 0; i < 2; i++) { _out[i] = desired[i]; _outYaw[i] = desiredYaw[i]; _lift[i] = 0f; _swing[i] = false; }
                return;
            }
            if (!_active)
            {
                _active = true;
                for (int i = 0; i < 2; i++) { _pin[i] = desired[i]; _pinYaw[i] = desiredYaw[i]; _swing[i] = false; }
            }

            float stepDist = StepDistanceHipFrac * HipHeight;
            // escolhe no máximo um pé para começar a passar (o outro segura o corpo)
            if (!_swing[0] && !_swing[1])
            {
                float best = 1f; int pick = -1;
                for (int i = 0; i < 2; i++)
                {
                    float need = Math.Max(GaitVec.FlatDistance(_pin[i], desired[i]) / stepDist,
                                          Math.Abs(DeltaAngle(_pinYaw[i], desiredYaw[i])) / StepTwistDeg);
                    // desempate: alterna os pés
                    if (need > best || (need >= 1f && Math.Abs(need - best) < 0.05f && i != _lastStepped)) { best = need; pick = i; }
                }
                if (pick >= 0)
                {
                    _swing[pick] = true; _t[pick] = 0f;
                    // giro rápido: passo mais curto no tempo (até 2,2× mais rápido) para a torção não acumular
                    _dur[pick] = StepSeconds / Math.Min(2.2f, Math.Max(1f, best));
                    _from[pick] = _pin[pick]; _fromYaw[pick] = _pinYaw[pick];
                    _lastStepped = pick; StepsTaken++;
                }
            }

            for (int i = 0; i < 2; i++)
            {
                if (_swing[i])
                {
                    _t[i] += dt / _dur[i];
                    float u = Math.Min(1f, _t[i]);
                    float s = u * u * (3f - 2f * u);
                    _out[i] = GaitVec.Lerp(_from[i], desired[i], s);
                    _outYaw[i] = _fromYaw[i] + DeltaAngle(_fromYaw[i], desiredYaw[i]) * s;
                    _lift[i] = LiftHipFrac * HipHeight * (float)Math.Sin(Math.PI * u);
                    if (u >= 1f) { _swing[i] = false; _pin[i] = desired[i]; _pinYaw[i] = desiredYaw[i]; _lift[i] = 0f; }
                }
                else
                {
                    _out[i] = _pin[i]; _outYaw[i] = _pinYaw[i]; _lift[i] = 0f;
                }
            }
        }

        public static float DeltaAngle(float a, float b)
        {
            float d = (b - a) % 360f;
            if (d > 180f) d -= 360f;
            if (d < -180f) d += 360f;
            return d;
        }
    }
}
