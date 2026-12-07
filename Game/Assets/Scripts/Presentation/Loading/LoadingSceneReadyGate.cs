using System.Collections.Generic;

namespace PlanetDiscover.Presentation.Loading
{
    /// <summary>
    /// Cena recém-ativada que ainda monta conteúdo em vários frames (ex.: Mundo dos Sonhos com orçamento de 4 ms/frame)
    /// segura a tela de loading aqui; a transição só faz o fade-out quando ninguém segura (ou após um teto de segurança).
    /// </summary>
    public static class LoadingSceneReadyGate
    {
        private static readonly HashSet<object> Holders = new HashSet<object>();
        public static bool IsHeld { get { Holders.RemoveWhere(h => h == null || (h is UnityEngine.Object o && o == null)); return Holders.Count > 0; } }
        public static float Progress { get; set; }
        public static string Stage { get; set; } = "";
        public static string LastReport { get; private set; } = "";
        public const float MaxHoldSeconds = 25f;

        public static void Hold(object owner) { if (owner != null) Holders.Add(owner); Progress = 0f; }
        public static void Release(object owner, string report = null)
        {
            if (owner != null) Holders.Remove(owner);
            if (!string.IsNullOrEmpty(report)) LastReport = report;
            Progress = 1f;
        }
    }
}
