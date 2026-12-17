using UnityEngine;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Snapshot legado de fluidez de combate mantido apenas para compatibilidade binária/compilação.
    /// Os widgets de HUD de Estágio da Skill e Combo/Esquiva-Cancel foram removidos definitivamente.
    /// </summary>
    public struct CombatFlowHudSnapshot
    {
        public bool Visible;
        public float Flow01;
        public string RankLabel;
        public int ComboChain;
        public bool PerfectDodgeCounterActive;
        public float DodgeCooldownRemaining;
        public float DodgeCooldownTotal;
        public bool DodgeInvulnerable;
        public string BufferedActionLabel;
    }

    /// <summary>
    /// Stub desativado de compatibilidade: os dois widgets de HUD
    /// ("LÂMINA DO DESTINO · ESTÁGIO X/5 · CLIMA/SOLO/AMBIENTE" e "×N COMBO ANU · [SHIFT] ESQUIVA-CANCEL")
    /// foram removidos permanentemente da tela em todas as cenas (combate e exploração).
    /// Qualquer chamada residual externa é ignorada de forma segura (no-op).
    /// </summary>
    public sealed class SkillStageAndCombatFlowHud : MonoBehaviour
    {
        /// <summary>Indica que ambos os widgets legados de estágio e combo foram removidos do HUD.</summary>
        public const bool WidgetsRemoved = true;

        public static bool IsActive => false;
        internal VisualElement RootVisualElementForTests => null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
        }

        public static SkillStageAndCombatFlowHud EnsureActive() => null;

        public static void PublishCombatFlow(CombatFlowHudSnapshot snapshot, bool english = false)
        {
        }

        public static void NotifyPerfectDodgeFlash()
        {
        }

        private void Awake()
        {
            DisableRemovedHud();
        }

        private void OnEnable()
        {
            DisableRemovedHud();
        }

        internal void BuildUi()
        {
            DisableRemovedHud();
        }

        private void DisableRemovedHud()
        {
            var doc = GetComponent<UIDocument>();
            if (doc != null)
            {
                if (doc.rootVisualElement != null)
                {
                    doc.rootVisualElement.Clear();
                    doc.rootVisualElement.style.display = DisplayStyle.None;
                }
                doc.enabled = false;
            }
            enabled = false;
        }
    }
}
