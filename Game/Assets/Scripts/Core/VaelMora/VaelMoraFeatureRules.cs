using System;

namespace PlanetDiscover.Core.VaelMora
{
    /// <summary>
    /// Regra pura do portão de Vael-Mora (greybox: não pode aparecer na progressão normal do build).
    /// Ligado quando: roda no Editor, OU o jogo foi iniciado com <c>-vaelmora</c>, OU a variável de ambiente VAELMORA=1/true.
    /// </summary>
    public static class VaelMoraFeatureRules
    {
        public const string CommandLineFlag = "-vaelmora";
        public const string EnvVar = "VAELMORA";

        public static bool HasFlag(string[] args)
        {
            if (args == null) return false;
            foreach (var a in args)
                if (string.Equals(a, CommandLineFlag, StringComparison.OrdinalIgnoreCase) || string.Equals(a, "--vaelmora", StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        public static bool EnvEnabled(string env) =>
            !string.IsNullOrEmpty(env) && (env == "1" || string.Equals(env, "true", StringComparison.OrdinalIgnoreCase) || string.Equals(env, "on", StringComparison.OrdinalIgnoreCase));

        public static bool Resolve(bool isEditor, string[] args, string env) => isEditor || HasFlag(args) || EnvEnabled(env);

        /// <summary>
        /// Portão da história: Vael-Mora (3ª fase) abre no build de jogador depois que a fase anterior termina
        /// (Khar-Dûn concluída: Colosso vencido e embarque na Nave-Mãe → <c>Journey.Chapter01Completed</c>).
        /// A Nave-Mãe liga este portão ao mandar o grupo para Vael-Mora.
        /// </summary>
        public static bool StoryGateOpen { get; private set; }

        /// <summary>Vael-Mora aparece no mapa estelar da Nave-Mãe só com a fase anterior concluída.</summary>
        public static bool IsUnlockedByStory(bool previousPhaseCompleted) => previousPhaseCompleted;

        /// <summary>Abre o portão (só com a fase anterior concluída). Retorna se ficou aberto.</summary>
        public static bool OpenStoryGate(bool previousPhaseCompleted)
        {
            if (IsUnlockedByStory(previousPhaseCompleted)) StoryGateOpen = true;
            return StoryGateOpen;
        }

        /// <summary>Somente testes.</summary>
        public static void ResetStoryGateForTests() => StoryGateOpen = false;
    }
}
