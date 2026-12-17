using System;

namespace PlanetDiscover.Core.Cosmos
{
    /// <summary>
    /// Regras puras (sem Unity) da entrada em planetas a partir do Voo Espacial 3D.
    /// Terra Nova (planeta inicial básico) só libera o clique/[F] depois que TODAS as naves
    /// inimigas em sua órbita forem destruídas; ao entrar, abre o planeta real (superfície jogável),
    /// e nunca o interior mock "Em breve".
    /// </summary>
    public static class TerraNovaOrbitalEntryRules
    {
        public const string TerraNovaPlanetId = "planet_terra_verde";

        public static bool IsTerraNovaPlanetId(string planetId)
        {
            if (string.IsNullOrWhiteSpace(planetId)) return false;
            string id = planetId.Trim();
            return string.Equals(id, TerraNovaPlanetId, StringComparison.OrdinalIgnoreCase)
                || string.Equals(id, "terra_nova", StringComparison.OrdinalIgnoreCase)
                || string.Equals(id, "terra-nova", StringComparison.OrdinalIgnoreCase)
                || string.Equals(id, "terranova", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>Planetas com mapa de superfície jogável real (não abrem o interior mock).</summary>
        /// <summary>Corpo do Voo Espacial 3D que abre a cena oficial de Vael-Mora (Oceania Prime).</summary>
        public const string VaelMoraSpacePlanetId = "planet_oceania";

        /// <summary>Corpo do Voo Espacial 3D que abre a cena oficial da 3ª Fase — Ferrum-IX (Cap. III).</summary>
        public const string FerrumSpacePlanetId = "planet_ferrum";

        public static bool IsKharDunPlanetId(string planetId)
        {
            if (string.IsNullOrWhiteSpace(planetId)) return false;
            string id = planetId.Trim();
            return string.Equals(id, PlanetConquestManager.Chapter01OriginPlanetId, StringComparison.OrdinalIgnoreCase)
                || string.Equals(id, "khar-dun", StringComparison.OrdinalIgnoreCase)
                || string.Equals(id, "khardun", StringComparison.OrdinalIgnoreCase);
        }

        public static bool IsFerrumPlanetId(string planetId)
        {
            if (string.IsNullOrWhiteSpace(planetId)) return false;
            string id = planetId.Trim();
            return string.Equals(id, FerrumSpacePlanetId, StringComparison.OrdinalIgnoreCase)
                || string.Equals(id, "planet_ferrum_ix", StringComparison.OrdinalIgnoreCase)
                || string.Equals(id, "ferrum-ix", StringComparison.OrdinalIgnoreCase)
                || string.Equals(id, "ferrum_ix", StringComparison.OrdinalIgnoreCase)
                || string.Equals(id, "ferrum", StringComparison.OrdinalIgnoreCase);
        }

        public static bool IsPlayableSurfacePlanetId(string planetId)
        {
            if (string.IsNullOrWhiteSpace(planetId)) return false;
            if (IsTerraNovaPlanetId(planetId)) return true;
            if (IsFerrumPlanetId(planetId)) return true;
            string id = planetId.Trim();
            // IDs reais do Voo Espacial 3D (StarGalaxySystem): planet_khardun (Cap. I), planet_oceania (Cap. II) e planet_ferrum (Cap. III).
            return string.Equals(id, PlanetConquestManager.Chapter01OriginPlanetId, StringComparison.OrdinalIgnoreCase)
                || string.Equals(id, VaelMoraSpacePlanetId, StringComparison.OrdinalIgnoreCase)
                || string.Equals(id, "khar-dun", StringComparison.OrdinalIgnoreCase)
                || string.Equals(id, "khardun", StringComparison.OrdinalIgnoreCase)
                || string.Equals(id, "vael-mora", StringComparison.OrdinalIgnoreCase)
                || string.Equals(id, "vaelmora", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// Terra Nova exige órbita limpa (0 naves inimigas vivas ou órbita já travada como limpa).
        /// Demais planetas mantêm o fluxo anterior (sem bloqueio).
        /// </summary>
        public static bool CanClickToEnterPlanet(string planetId, int aliveOrbitalGuards, bool orbitCleared)
        {
            if (!IsTerraNovaPlanetId(planetId)) return true;
            return orbitCleared || aliveOrbitalGuards <= 0;
        }

        /// <summary>O abate da ÚLTIMA nave orbital (não-corsária) de um planeta trava a órbita como limpa.</summary>
        public static bool ShouldLatchOrbitCleared(bool isSectorRoamer, int remainingPlanetGuards)
        {
            return !isSectorRoamer && remainingPlanetGuards <= 0;
        }

        public static string FormatRadarLabel(string planetName, int aliveOrbitalGuards, bool canEnter, bool english)
        {
            string name = string.IsNullOrWhiteSpace(planetName) ? "Terra Nova" : planetName.Trim();
            if (canEnter)
                return english ? $"★ ENTER: {name}" : $"★ ENTRAR: {name}";
            int n = Math.Max(0, aliveOrbitalGuards);
            return english
                ? $"🔒 1st BASE {name} ({n} {(n == 1 ? "ship" : "ships")})"
                : $"🔒 1ª BASE {name} ({n} {(n == 1 ? "nave" : "naves")})";
        }

        public static string FormatDockButtonLabel(string planetName, int aliveOrbitalGuards, bool canEnter, bool english)
        {
            string name = (string.IsNullOrWhiteSpace(planetName) ? "Terra Nova" : planetName.Trim()).ToUpperInvariant();
            if (canEnter)
                return english ? $"[F] LAND ON {name}" : $"[F] ENTRAR EM {name}";
            int n = Math.Max(0, aliveOrbitalGuards);
            return english
                ? $"🔒 DESTROY {n} {(n == 1 ? "SHIP" : "SHIPS")} IN ORBIT"
                : $"🔒 ELIMINE {n} {(n == 1 ? "NAVE" : "NAVES")} EM ÓRBITA";
        }

        public static string FormatBlockedToast(string planetName, int aliveOrbitalGuards, bool english)
        {
            string name = string.IsNullOrWhiteSpace(planetName) ? "Terra Nova" : planetName.Trim();
            int n = Math.Max(0, aliveOrbitalGuards);
            return english
                ? $"{name} is blockaded! Destroy the {n} enemy {(n == 1 ? "ship" : "ships")} in orbit to unlock landing."
                : $"{name} está sob bloqueio! Destrua {(n == 1 ? "a nave inimiga" : $"as {n} naves inimigas")} em órbita para liberar a entrada.";
        }

        public static string FormatUnlockedToast(string planetName, bool english)
        {
            string name = string.IsNullOrWhiteSpace(planetName) ? "Terra Nova" : planetName.Trim();
            return english
                ? $"★ ORBIT OF {name.ToUpperInvariant()} CLEARED! Click {name} on the Star Radar or press [F] to land."
                : $"★ ÓRBITA DE {name.ToUpperInvariant()} LIMPA! Clique em {name} no Radar Estelar ou aperte [F] para entrar.";
        }
    }
}
