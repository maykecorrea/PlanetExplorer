using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Base;
using PlanetDiscover.Core.World;

namespace PlanetDiscover.Core.Cosmos
{
    /// <summary>
    /// Registro Canônico do Planeta Secreto ("Santuário do Éter" — recompensa dos 5 pedaços do Mapa Cósmico
    /// que desbloqueia a classe especial Arconte do Éter).
    ///
    /// REGRA OBRIGATÓRIA DE ARTE (EXTERIOR = INTERIOR):
    /// TODAS as texturas em `SharedTexturesFolder` usadas para vestir o Planeta Secreto visto de FORA (órbita)
    /// DEVEM ser exatamente as mesmas reutilizadas na construção do mapa de DENTRO (chão fraturado, falésias,
    /// fendas de plasma cósmico, fluxo de éter, auroras/chamas e anel/altar arcano), garantindo 100% de
    /// coerência visual entre o exterior orbital e a exploração interior.
    /// </summary>
    public static class SecretPlanetBiomeRegistry
    {
        public const string SecretPlanetId = "planet_secret_aether";
        public const string SecretPlanetDisplayName = "Santuário do Éter (Planeta Secreto)";
        public const string UnlocksSpecialClassId = "arconte_eter";

        public const string ModelResourcePath = "Models/Planets/planet_secret_aether";
        public const string SurfaceShaderResourcePath = "Shaders/Environment/PD_SecretPlanetAether";
        public const string RibbonShaderResourcePath = "Shaders/Environment/PD_SecretPlanetRibbon";
        public const string SharedTexturesFolder = "Textures/Planets/SecretPlanet";

        // =========================================================================
        // KIT OFICIAL COMPARTILHADO (EXTERIOR ORBITAL <-> INTERIOR EXPLORÁVEL)
        // =========================================================================
        /// <summary>Crosta de obsidiana cósmica fraturada 2K (RGB=Albedo, A=Smoothness). Exterior: placas; Interior: chão/rochas.</summary>
        public const string CrustAlbedoPath = SharedTexturesFolder + "/secret_planet_crust_albedo";

        /// <summary>Normal Map tangente 2K tileable das fraturas. Exterior: placas; Interior: piso/falésias.</summary>
        public const string CrustNormalPath = SharedTexturesFolder + "/secret_planet_crust_normal";

        /// <summary>Máscara tileable 1K (R=rachaduras, G=borda chamuscada, B=ruído mineral). Exterior e Interior.</summary>
        public const string CrustMaskPath = SharedTexturesFolder + "/secret_planet_crust_mask";

        /// <summary>Mapa de plasma cósmico dourado-magenta-violeta 1K. Exterior: núcleo/fendas; Interior: rios/abismos de éter.</summary>
        public const string PlasmaCorePath = SharedTexturesFolder + "/secret_planet_plasma_core";

        /// <summary>Fluxo de energia VFX 1K. Exterior: correntes nas fissuras; Interior: fluxos/céu de éter.</summary>
        public const string FlowEnergyPath = SharedTexturesFolder + "/secret_planet_flow_energy";

        /// <summary>Faixa de chamas de plasma RGBA32. Exterior: anéis/coroas orbitais; Interior: auroras/barreira de éter.</summary>
        public const string PlasmaRibbonPath = SharedTexturesFolder + "/secret_planet_plasma_ribbon";

        /// <summary>Anel orbital holográfico dourado-ciano RGBA32. Exterior: anel orbital; Interior: selo/altar do Arconte.</summary>
        public const string OrbitalRingPath = SharedTexturesFolder + "/secret_planet_orbital_ring";

        /// <summary>Mapa assado específico da geometria externa planet_secret_aether.fbx (R=altura radial, G=Cycles AO, B=parede).</summary>
        public const string ExteriorCavityMaskPath = SharedTexturesFolder + "/secret_planet_ao_cavity";

        /// <summary>
        /// Lista completa das 7 texturas obrigatórias compartilhadas entre o Exterior e o Interior do Planeta Secreto.
        /// </summary>
        public static readonly string[] SharedExteriorInteriorTexturePaths =
        {
            CrustAlbedoPath,
            CrustNormalPath,
            CrustMaskPath,
            PlasmaCorePath,
            FlowEnergyPath,
            PlasmaRibbonPath,
            OrbitalRingPath
        };

        /// <summary>
        /// Cria o descritor canônico do Planeta Secreto para ser inserido/desbloqueado no Mapa Estelar
        /// quando o jogador juntar os 5/5 pedaços do Mapa Cósmico.
        /// </summary>
        public static PlanetNode CreateSecretPlanetNode(int galaxySeed = 7742)
        {
            return new PlanetNode
            {
                PlanetId = SecretPlanetId,
                Name = SecretPlanetDisplayName,
                Biome = PlanetBiome.Crystalline,
                ControllingFaction = FactionId.CrystalConclave,
                SurfaceSeed = galaxySeed + 991,
                StarX = -34f,
                StarY = 12f,
                StarZ = -26f,
                DangerLevel = 4,
                RequiredMinLevel = 1,
                RequiredWarpTier = 1,
                RequiredShieldTier = 0,
                PlanetaryTimezoneOffsetHours = 0f,
                Rarity = PlanetRarity.Legendary,
                AvailableResources = new List<PlanetResourceType>
                {
                    PlanetResourceType.Minerals,
                    PlanetResourceType.Metals,
                    PlanetResourceType.OrganicMatter
                },
                DefenderMonsterCount = 5,
                IsColonized = false,
                OrbitalDefenseCleared = true,
                SurplusItemIds = new List<string> { "ore_crystal", "drop_void", "pot_supreme_anu" },
                HighDemandItemIds = new List<string> { "pot_mana_rare", "pot_phoenix_serum" }
            };
        }
    }
}
