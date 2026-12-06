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
    }
}
