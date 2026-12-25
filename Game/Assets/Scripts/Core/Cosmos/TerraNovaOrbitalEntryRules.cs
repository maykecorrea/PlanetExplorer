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

        /// <summary>Corpo do Voo Espacial 3D que abre a cena oficial da 4ª Fase — Nó-Zero (Cap. IV).</summary>
        public const string NoZeroSpacePlanetId = "planet_cristal";

        /// <summary>Corpo do Voo Espacial 3D que abre a cena oficial da 5ª Fase — Miragem de Vidro (Cap. V).</summary>
        public const string MiragemSpacePlanetId = "planet_duna";

        /// <summary>Corpo do Voo Espacial 3D que abre a cena oficial da 6ª Fase — Selva Venenosa de Vyr (Cap. VI).</summary>
        public const string SelvaVyrSpacePlanetId = "planet_vyr";

        /// <summary>Corpo do Voo Espacial 3D que abre a cena oficial da 7ª Fase — Fenda dos Destroços (Cap. VII).</summary>
        public const string FendaSpacePlanetId = "planet_fenda";

        /// <summary>Corpo do Voo Espacial 3D que abre a cena oficial da 8ª Fase — Santuário do Eclipse Perpétuo (Cap. VIII).</summary>
        public const string EclipseSpacePlanetId = "planet_eclipse";

        /// <summary>Setor orbital oficial da 9ª Fase — Mar de Névoa Ômega (Cap. IX).</summary>
        public const string MarDeNevoaSpacePlanetId = "planet_mar_nevoa";

        /// <summary>Corpo do Voo Espacial 3D que abre a cena oficial da 10ª Fase — Coração Estilhaçado de ANU (Cap. X).</summary>
        public const string CoracaoAnuSpacePlanetId = "planet_anu_core";

        /// <summary>Setor oficial do Epílogo — Porto Livre de ANU.</summary>
        public const string PortoLivreSpacePlanetId = "planet_porto_livre";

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

        public static bool IsNoZeroPlanetId(string planetId)
        {
            if (string.IsNullOrWhiteSpace(planetId)) return false;
            string id = planetId.Trim();
            return string.Equals(id, NoZeroSpacePlanetId, StringComparison.OrdinalIgnoreCase)
                || string.Equals(id, "planet_no_zero", StringComparison.OrdinalIgnoreCase)
                || string.Equals(id, "no_zero", StringComparison.OrdinalIgnoreCase)
                || string.Equals(id, "no-zero", StringComparison.OrdinalIgnoreCase)
                || string.Equals(id, "nozero", StringComparison.OrdinalIgnoreCase)
                || string.Equals(id, "aetherion", StringComparison.OrdinalIgnoreCase);
        }

        public static bool IsMiragemPlanetId(string planetId)
        {
            if (string.IsNullOrWhiteSpace(planetId)) return false;
            string id = planetId.Trim();
            return string.Equals(id, MiragemSpacePlanetId, StringComparison.OrdinalIgnoreCase)
                || string.Equals(id, "planet_miragem_vidro", StringComparison.OrdinalIgnoreCase)
                || string.Equals(id, "planet_miragem", StringComparison.OrdinalIgnoreCase)
                || string.Equals(id, "miragem_vidro", StringComparison.OrdinalIgnoreCase)
                || string.Equals(id, "miragem-vidro", StringComparison.OrdinalIgnoreCase)
                || string.Equals(id, "miragem", StringComparison.OrdinalIgnoreCase)
                || string.Equals(id, "kharak_duna", StringComparison.OrdinalIgnoreCase);
        }

        public static bool IsSelvaVyrPlanetId(string planetId)
        {
            if (string.IsNullOrWhiteSpace(planetId)) return false;
            string id = planetId.Trim();
            return string.Equals(id, SelvaVyrSpacePlanetId, StringComparison.OrdinalIgnoreCase)
                || string.Equals(id, "planet_selva_vyr", StringComparison.OrdinalIgnoreCase)
                || string.Equals(id, "selva_vyr", StringComparison.OrdinalIgnoreCase)
                || string.Equals(id, "selva-vyr", StringComparison.OrdinalIgnoreCase)
                || string.Equals(id, "vyr", StringComparison.OrdinalIgnoreCase);
        }

        public static bool IsFendaPlanetId(string planetId)
        {
            if (string.IsNullOrWhiteSpace(planetId)) return false;
            string id = planetId.Trim();
            return string.Equals(id, FendaSpacePlanetId, StringComparison.OrdinalIgnoreCase)
                || string.Equals(id, "planet_fenda_destrocos", StringComparison.OrdinalIgnoreCase)
                || string.Equals(id, "fenda_destrocos", StringComparison.OrdinalIgnoreCase)
                || string.Equals(id, "fenda-destrocos", StringComparison.OrdinalIgnoreCase)
                || string.Equals(id, "fenda", StringComparison.OrdinalIgnoreCase);
        }

        public static bool IsEclipsePlanetId(string planetId)
        {
            if (string.IsNullOrWhiteSpace(planetId)) return false;
            string id = planetId.Trim();
            return string.Equals(id, EclipseSpacePlanetId, StringComparison.OrdinalIgnoreCase)
                || string.Equals(id, "planet_eclipse_perpetuo", StringComparison.OrdinalIgnoreCase)
                || string.Equals(id, "planet_santuario_eclipse", StringComparison.OrdinalIgnoreCase)
                || string.Equals(id, "eclipse_perpetuo", StringComparison.OrdinalIgnoreCase)
                || string.Equals(id, "eclipse-perpetuo", StringComparison.OrdinalIgnoreCase)
                || string.Equals(id, "eclipse", StringComparison.OrdinalIgnoreCase);
        }

        public static bool IsMarDeNevoaPlanetId(string planetId)
        {
            if (string.IsNullOrWhiteSpace(planetId)) return false;
            string id = planetId.Trim();
            return string.Equals(id, MarDeNevoaSpacePlanetId, StringComparison.OrdinalIgnoreCase)
                || string.Equals(id, "planet_mar_de_nevoa", StringComparison.OrdinalIgnoreCase)
                || string.Equals(id, "planet_mar_nevoa_omega", StringComparison.OrdinalIgnoreCase)
                || string.Equals(id, "mar_nevoa", StringComparison.OrdinalIgnoreCase)
                || string.Equals(id, "mar_de_nevoa", StringComparison.OrdinalIgnoreCase)
                || string.Equals(id, "mar-de-nevoa", StringComparison.OrdinalIgnoreCase)
                || string.Equals(id, "mar_nevoa_omega", StringComparison.OrdinalIgnoreCase);
        }

        public static bool IsCoracaoAnuPlanetId(string planetId)
        {
            if (string.IsNullOrWhiteSpace(planetId)) return false;
            string id = planetId.Trim();
            return string.Equals(id, CoracaoAnuSpacePlanetId, StringComparison.OrdinalIgnoreCase)
                || string.Equals(id, "planet_coracao_anu", StringComparison.OrdinalIgnoreCase)
                || string.Equals(id, "coracao_anu", StringComparison.OrdinalIgnoreCase)
                || string.Equals(id, "coracao-anu", StringComparison.OrdinalIgnoreCase)
                || string.Equals(id, "anu_core", StringComparison.OrdinalIgnoreCase)
                || string.Equals(id, "anu-core", StringComparison.OrdinalIgnoreCase);
        }

        public static bool IsPortoLivrePlanetId(string planetId)
        {
            if (string.IsNullOrWhiteSpace(planetId)) return false;
            string id = planetId.Trim();
            return string.Equals(id, PortoLivreSpacePlanetId, StringComparison.OrdinalIgnoreCase)
                || string.Equals(id, "planet_porto_livre_anu", StringComparison.OrdinalIgnoreCase)
                || string.Equals(id, "porto_livre", StringComparison.OrdinalIgnoreCase)
                || string.Equals(id, "porto-livre", StringComparison.OrdinalIgnoreCase)
                || string.Equals(id, "porto_livre_anu", StringComparison.OrdinalIgnoreCase);
        }

        public static bool IsPlayableSurfacePlanetId(string planetId)
        {
            if (string.IsNullOrWhiteSpace(planetId)) return false;
            if (IsTerraNovaPlanetId(planetId)) return true;
            if (IsKharDunPlanetId(planetId)) return true;
            if (IsFerrumPlanetId(planetId)) return true;
            if (IsNoZeroPlanetId(planetId)) return true;
            if (IsMiragemPlanetId(planetId)) return true;
            if (IsSelvaVyrPlanetId(planetId)) return true;
            if (IsFendaPlanetId(planetId)) return true;
            if (IsEclipsePlanetId(planetId)) return true;
            if (IsMarDeNevoaPlanetId(planetId)) return true;
            if (IsCoracaoAnuPlanetId(planetId)) return true;
            if (IsPortoLivrePlanetId(planetId)) return true;
            string id = planetId.Trim();
            // Capítulos I–X + Epílogo: planet_khardun, planet_oceania, planet_ferrum, planet_cristal,
            // planet_duna, planet_vyr, planet_fenda, planet_eclipse, planet_mar_nevoa, planet_anu_core, planet_porto_livre.
            return string.Equals(id, VaelMoraSpacePlanetId, StringComparison.OrdinalIgnoreCase)
                || string.Equals(id, "planet_vael_mora", StringComparison.OrdinalIgnoreCase)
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
                ? $"[LOCKED] 1st BASE {name} ({n} {(n == 1 ? "ship" : "ships")})"
                : $"[BLOQ] 1ª BASE {name} ({n} {(n == 1 ? "nave" : "naves")})";
        }

        public static string FormatDockButtonLabel(string planetName, int aliveOrbitalGuards, bool canEnter, bool english)
        {
            string name = (string.IsNullOrWhiteSpace(planetName) ? "Terra Nova" : planetName.Trim()).ToUpperInvariant();
            if (canEnter)
                return english ? $"[F] LAND ON {name}" : $"[F] ENTRAR EM {name}";
            int n = Math.Max(0, aliveOrbitalGuards);
            return english
                ? $"[LOCKED] DESTROY {n} {(n == 1 ? "SHIP" : "SHIPS")} IN ORBIT"
                : $"[BLOQ] ELIMINE {n} {(n == 1 ? "NAVE" : "NAVES")} EM ÓRBITA";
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

        /// <summary>Identifica o Planeta Secreto oficial (<c>planet_secret_aether</c> — Santuário do Éter).</summary>
        public static bool IsSecretPlanetAetherId(string planetId)
        {
            if (string.IsNullOrWhiteSpace(planetId)) return false;
            string id = planetId.Trim();
            return string.Equals(id, SecretPlanetBiomeRegistry.SecretPlanetId, StringComparison.OrdinalIgnoreCase)
                || string.Equals(id, "secret_aether", StringComparison.OrdinalIgnoreCase)
                || string.Equals(id, "santuario_eter", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// Resolve o nível efetivo de um inimigo espacial a partir do planeta orbitado (ou do nível do líder para corsários),
        /// garantindo progressão suave de XP/JP/SOB/Pó via <see cref="PlanetDiscover.Core.Combat.ProgressionBalanceCurve"/>.
        /// </summary>
        public static int ResolveSpaceEnemyLevel(
            string planetId,
            StarGalaxySystem galaxy,
            int leaderLevel,
            bool isBoss,
            bool isRoamer)
        {
            int heroLv = Math.Max(1, Math.Min(105, leaderLevel));
            var node = (!string.IsNullOrWhiteSpace(planetId) && galaxy != null) ? galaxy.GetPlanet(planetId) : null;
            int baseLv;
            if (node != null && !isRoamer)
            {
                baseLv = Math.Max(1, node.RequiredMinLevel);
                if (baseLv <= 1 && node.DangerLevel > 1)
                    baseLv = node.DangerLevel * 12;
                // Para planetas iniciais (Lv.1) permite acompanhar parcialmente o herói sem inflar além da faixa do setor
                if (baseLv <= 1)
                    baseLv = Math.Min(12, Math.Max(1, heroLv));
            }
            else if (isRoamer)
            {
                baseLv = heroLv;
            }
            else
            {
                // Planetas extras cosmos_planet_12..26 escalam de acordo com o índice e nível atual do herói
                int cosmosIdx = 0;
                if (!string.IsNullOrWhiteSpace(planetId) && planetId.StartsWith("cosmos_planet_", StringComparison.OrdinalIgnoreCase))
                {
                    string tail = planetId.Substring("cosmos_planet_".Length);
                    if (int.TryParse(tail, out int parsed)) cosmosIdx = parsed;
                    else if (string.Equals(tail, "jupiter", StringComparison.OrdinalIgnoreCase)) cosmosIdx = 26;
                }
                baseLv = cosmosIdx > 0 ? Math.Max(heroLv, Math.Min(95, (cosmosIdx - 10) * 5)) : heroLv;
            }

            if (isBoss)
                baseLv += 3;

            return Math.Max(1, Math.Min(105, baseLv));
        }

        /// <summary>
        /// Calcula as recompensas espaciais escaladas (XP, JP, SOB, Pó Estelar, Tier de drop) a partir da curva
        /// canônica <see cref="PlanetDiscover.Core.Combat.ProgressionBalanceCurve.EvaluateEnemyStatsForLevel(int, PlanetDiscover.Core.Monsters.MonsterCombatRank)"/>.
        /// </summary>
        public static PlanetDiscover.Core.Combat.BalancedEnemySnapshot ComputeSpaceKillRewards(
            int enemyLevel,
            PlanetDiscover.Core.Monsters.MonsterCombatRank rank)
        {
            return PlanetDiscover.Core.Combat.ProgressionBalanceCurve.EvaluateEnemyStatsForLevel(enemyLevel, rank);
        }
    }
}
