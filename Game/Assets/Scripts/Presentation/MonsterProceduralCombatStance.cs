using System.Collections.Generic;
using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Postura de combate procedural para monstros sem rig humanoide/animador próprio (malha estática, Generic sem clips):
    /// ao entrar em combate o corpo abaixa, inclina levemente para o alvo (peso à frente), respira e balança de leve.
    /// Fora de combate volta suave à pose original. Nunca fica "parado duro" nem em T-pose por causa deste componente.
    /// Atua só nos filhos diretos do pivô (posição/rotação locais) em LateUpdate, DEPOIS de Animator/Animation, e
    /// desfaz o próprio deslocamento do quadro anterior (sem acumular) — convive com qualquer animação que reescreva a pose.
    /// </summary>
    public sealed class MonsterProceduralCombatStance : MonoBehaviour
    {
        public const float BlendRatePerSecond = 5f;
        public const float CrouchFractionOfHeight = 0.045f;
        public const float LeanDegrees = 5f;
        public const float BreathHz = 0.55f;
        public const float BreathAmplitudeFractionOfHeight = 0.008f;
        public const float SwayDegrees = 1.6f;

        /// <summary>Monstro atento/engajado (mesma condição do CombatAlert do caranguejo/lobo).</summary>
        public bool Alert { get; set; }
        /// <summary>Ativa respiração/balanço sutil quando parado fora de combate (desligado por padrão para preservar testes existentes).</summary>
        public bool AmbientIdleEnabled { get; set; } = false;
        /// <summary>0 = pose original, 1 = postura de combate plena.</summary>
        public float Weight { get; private set; }
        public float Height { get; set; } = 2f;
        /// <summary>Quando true, usa tempo nao-escalado (ex.: RTS com Time.timeScale = 0).</summary>
        public bool UseUnscaledTime;

        private sealed class Slot
        {
            public Transform T;
            public Vector3 AppliedPos; public Quaternion AppliedRot;
            public Vector3 DeltaPos; public Quaternion DeltaRot = Quaternion.identity;
            public bool HasApplied;
        }

        private readonly List<Slot> _slots = new List<Slot>();
        private float _phase;

        public static MonsterProceduralCombatStance Attach(Transform root, float height)
        {
            if (root == null) return null;
            var c = root.GetComponent<MonsterProceduralCombatStance>();
            if (c == null) c = root.gameObject.AddComponent<MonsterProceduralCombatStance>();
            c.Height = Mathf.Max(0.5f, height);
            c._phase = Mathf.Abs(root.position.x * 12.9898f + root.position.z * 78.233f) % 6.2831f;
            c.RebuildSlots();
            return c;
        }

        private void RebuildSlots()
        {
            _slots.Clear();
            for (int i = 0; i < transform.childCount; i++)
            {
                var ch = transform.GetChild(i);
                if (ch == null) continue;
                _slots.Add(new Slot { T = ch });
            }
        }

        /// <summary>Peso desejado → postura (função pura para teste): deslocamento vertical (m) e inclinação (graus) em 'weight' e tempo 't'.</summary>
        public static void Evaluate(float weight, float time, float height, out float yOffset, out float leanDeg, out float swayDeg)
        {
            float w = Mathf.Clamp01(weight);
            float breath = Mathf.Sin(time * BreathHz * 6.2831853f);
            yOffset = w * (-CrouchFractionOfHeight * height + breath * BreathAmplitudeFractionOfHeight * height);
            leanDeg = w * (LeanDegrees + breath * 0.8f);
            swayDeg = w * SwayDegrees * Mathf.Sin(time * 0.9f);
        }

        /// <summary>Respiração sutil fora de combate (sem afundar nem flutuar).</summary>
        public static void EvaluateAmbientIdle(float time, out float pitchDeg, out float swayDeg)
        {
            float breath = Mathf.Sin(time * (BreathHz * 0.85f) * 6.2831853f);
            pitchDeg = breath * 1.15f;
            swayDeg = Mathf.Sin(time * 0.72f) * 1.10f;
        }

        private void LateUpdate()
        {
            float dt = UseUnscaledTime ? Time.unscaledDeltaTime : Time.deltaTime;
            float now = UseUnscaledTime ? Time.unscaledTime : Time.time;
            float target = Alert ? 1f : 0f;
            Weight = Mathf.MoveTowards(Weight, target, BlendRatePerSecond * dt);
            for (int i = 0; i < _slots.Count; i++)
            {
                var s = _slots[i];
                if (s.T == null) continue;
                // desfaz o que aplicamos antes, se ninguém reescreveu a pose neste quadro
                if (s.HasApplied)
                {
                    if ((s.T.localPosition - s.AppliedPos).sqrMagnitude < 1e-10f) s.T.localPosition -= s.DeltaPos;
                    if (Quaternion.Angle(s.T.localRotation, s.AppliedRot) < 0.001f) s.T.localRotation = Quaternion.Inverse(s.DeltaRot) * s.T.localRotation;
                    s.HasApplied = false;
                }

                if (Weight > 0.0005f)
                {
                    Evaluate(Weight, now + _phase, Height, out float y, out float lean, out float sway);
                    s.DeltaPos = new Vector3(0f, y, 0f);
                    // inclina no eixo lateral do corpo (peso à frente) + balanço de lado a lado
                    s.DeltaRot = Quaternion.Euler(lean, 0f, sway);
                    s.T.localPosition += s.DeltaPos;
                    s.T.localRotation = s.DeltaRot * s.T.localRotation;
                    s.AppliedPos = s.T.localPosition; s.AppliedRot = s.T.localRotation;
                    s.HasApplied = true;
                }
                else if (AmbientIdleEnabled && !Alert)
                {
                    EvaluateAmbientIdle(now + _phase, out float pitch, out float sway);
                    s.DeltaPos = Vector3.zero;
                    s.DeltaRot = Quaternion.Euler(pitch, 0f, sway);
                    s.T.localRotation = s.DeltaRot * s.T.localRotation;
                    s.AppliedPos = s.T.localPosition; s.AppliedRot = s.T.localRotation;
                    s.HasApplied = true;
                }
            }
        }

        private void OnDisable()
        {
            // devolve a pose ao desativar (cadáver/pool)
            for (int i = 0; i < _slots.Count; i++)
            {
                var s = _slots[i];
                if (s.T == null || !s.HasApplied) continue;
                if ((s.T.localPosition - s.AppliedPos).sqrMagnitude < 1e-10f) s.T.localPosition -= s.DeltaPos;
                if (Quaternion.Angle(s.T.localRotation, s.AppliedRot) < 0.001f) s.T.localRotation = Quaternion.Inverse(s.DeltaRot) * s.T.localRotation;
                s.HasApplied = false;
            }
            Weight = 0f;
        }
    }
}
