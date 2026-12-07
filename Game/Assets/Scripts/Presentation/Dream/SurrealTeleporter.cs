using UnityEngine;

namespace PlanetDiscover.Presentation.Dream
{
    /// <summary>
    /// Teletransporte bizarro reutilizável (dica do Mayke, t541u):
    /// - <see cref="TriggerMode.OnWalkThrough"/>: atravessar o volume (parede falsa, face de porta, portal) leva ao destino.
    ///   Com <see cref="Crossing"/> definido, só conta quem cruza o plano local Z na direção certa (porta solta com 2 faces).
    /// - <see cref="TriggerMode.OnInteractTalk"/>: [F] → 1 fala absurda por 1.5 s → flash branco/roxo → teleporta (vaso).
    /// Não depende de física: o controlador do sonho chama <see cref="EvaluateWalk"/> com a posição anterior/atual do herói.
    /// </summary>
    public sealed class SurrealTeleporter : MonoBehaviour
    {
        public enum TriggerMode { OnWalkThrough = 0, OnInteractTalk = 1 }
        public enum CrossingRule { AnyEntry = 0, FrontToBack = 1, BackToFront = 2 }

        public TriggerMode Mode = TriggerMode.OnWalkThrough;
        public CrossingRule Crossing = CrossingRule.AnyEntry;
        public Transform Destination;
        /// <summary>Meia-extensão do volume em espaço local (x largura, y altura, z espessura).</summary>
        public Vector3 HalfExtents = new Vector3(1.5f, 2f, 0.5f);
        public float InteractRadius = 2.6f;
        public string PromptPt = "Falar com o Vaso", PromptEn = "Talk to the Vase";
        public Color FlashColor = new Color(0.85f, 0.65f, 1f, 1f);
        /// <summary>Lúcido: portais "aleatórios" podem estar instáveis (andando); estabilizado = fica parado.</summary>
        public bool Enabled = true;
        public float CooldownSeconds = 1.2f;

        private float _cooldownUntil;

        public bool IsCoolingDown => Time.unscaledTime < _cooldownUntil;
        public void StartCooldown() { _cooldownUntil = Time.unscaledTime + CooldownSeconds; }

        /// <summary>Ponto em espaço local do teleporter.</summary>
        public bool ContainsLocal(Vector3 local) =>
            Mathf.Abs(local.x) <= HalfExtents.x && local.y >= -0.6f && local.y <= HalfExtents.y * 2f && Mathf.Abs(local.z) <= HalfExtents.z;

        /// <summary>Regra pura do cruzamento (testável): entrou no volume pelo lado certo entre o frame anterior e o atual.</summary>
        public static bool IsValidCrossing(CrossingRule rule, Vector3 prevLocal, Vector3 curLocal, Vector3 halfExtents)
        {
            bool inside = Mathf.Abs(curLocal.x) <= halfExtents.x && curLocal.y >= -0.6f && curLocal.y <= halfExtents.y * 2f;
            if (!inside) return false;
            switch (rule)
            {
                case CrossingRule.FrontToBack: return prevLocal.z > 0f && curLocal.z <= 0f;
                case CrossingRule.BackToFront: return prevLocal.z < 0f && curLocal.z >= 0f;
                default:
                    bool wasIn = Mathf.Abs(prevLocal.z) <= halfExtents.z && Mathf.Abs(prevLocal.x) <= halfExtents.x;
                    return !wasIn && Mathf.Abs(curLocal.z) <= halfExtents.z;
            }
        }

        /// <summary>True se o herói acabou de atravessar (modo OnWalkThrough).</summary>
        public bool EvaluateWalk(Vector3 prevWorld, Vector3 curWorld)
        {
            if (!Enabled || Mode != TriggerMode.OnWalkThrough || Destination == null || IsCoolingDown) return false;
            var p = transform.InverseTransformPoint(prevWorld);
            var c = transform.InverseTransformPoint(curWorld);
            return IsValidCrossing(Crossing, p, c, HalfExtents);
        }

        public bool InInteractRange(Vector3 heroWorld)
        {
            if (!Enabled || Mode != TriggerMode.OnInteractTalk || Destination == null) return false;
            var d = heroWorld - transform.position; d.y = 0f;
            return d.magnitude <= InteractRadius;
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.color = new Color(0.8f, 0.5f, 1f, 0.5f);
            Gizmos.DrawWireCube(new Vector3(0, HalfExtents.y, 0), HalfExtents * 2f);
        }
    }
}
