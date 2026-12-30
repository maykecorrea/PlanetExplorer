using System;
using System.Collections.Generic;

namespace PlanetDiscover.Core.Cosmos
{
    /// <summary>
    /// Vetor 3D puro do domínio Core (sem dependência de UnityEngine para respeitar PlanetDiscover.Core.asmdef).
    /// </summary>
    [Serializable]
    public struct CosmicVec3
    {
        public float X;
        public float Y;
        public float Z;

        public CosmicVec3(float x, float y, float z)
        {
            X = x;
            Y = y;
            Z = z;
        }

        public static CosmicVec3 Zero => new CosmicVec3(0f, 0f, 0f);
        public static CosmicVec3 Forward => new CosmicVec3(0f, 0f, 1f);
        public static CosmicVec3 Up => new CosmicVec3(0f, 1f, 0f);

        public float SqrMagnitude => X * X + Y * Y + Z * Z;
        public float Magnitude => (float)Math.Sqrt(SqrMagnitude);

        public CosmicVec3 Normalized
        {
            get
            {
                float m = Magnitude;
                return m > 0.00001f ? new CosmicVec3(X / m, Y / m, Z / m) : Zero;
            }
        }

        public static CosmicVec3 operator +(CosmicVec3 a, CosmicVec3 b) => new CosmicVec3(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
        public static CosmicVec3 operator -(CosmicVec3 a, CosmicVec3 b) => new CosmicVec3(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
        public static CosmicVec3 operator *(CosmicVec3 a, float d) => new CosmicVec3(a.X * d, a.Y * d, a.Z * d);
        public static CosmicVec3 operator /(CosmicVec3 a, float d) => new CosmicVec3(a.X / d, a.Y / d, a.Z / d);

        public static float Distance(CosmicVec3 a, CosmicVec3 b) => (a - b).Magnitude;

        public static CosmicVec3 Lerp(CosmicVec3 a, CosmicVec3 b, float t)
        {
            if (t < 0f) t = 0f;
            if (t > 1f) t = 1f;
            return new CosmicVec3(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t, a.Z + (b.Z - a.Z) * t);
        }
    }

    /// <summary>
    /// As 4 Camadas Oficiais do Mapa Cósmico 3D:
    /// 1º Sistema Solar
    /// 2º Sistema de Galáxias
    /// 3º Sistema de Nebulosas
    /// 4º Universo Inteiro
    /// </summary>
    public enum CosmicMapLayer
    {
        Layer1_SolarSystem = 1,
        Layer2_GalacticSystem = 2,
        Layer3_NebulaSystem = 3,
        Layer4_EntireUniverse = 4
    }

    public enum EnemyShipClass
    {
        VoidScytheInterceptor = 0,
        ArchonCathedralCruiser = 1,
        AbyssalLeviathanDreadnought = 2
    }

    [Serializable]
    public sealed class CosmicPlanetWorld
    {
        public string PlanetId;
        public string PlanetName;
        public string ResourceModelPath; // "Models/Planets/planet_1" .. "planet_11"
        public string ParentGalaxyId;
        public string ParentNebulaId;
        public CosmicVec3 OrbitalPosition3D;
        public float DockingRadius = 3.5f;

        // Quest Secundária & Missão Escondida
        public string SecondaryQuestId;
        public string SecondaryQuestTitle;
        public bool IsSecondaryQuestCompleted;

        public string HiddenMissionId;
        public string HiddenMissionTitle;
        public bool IsHiddenMissionDiscovered;
        public bool IsHiddenMissionCompleted;

        // Desbloqueio de Herói Lendário após visitar o planeta e cumprir sua missão
        public string UnlockableLegendaryHeroId;
        public string UnlockableLegendaryHeroName;
        public string UnlockableLegendaryFbxPath;
        public bool IsPlanetVisited;
        public bool IsLegendaryHeroUnlocked;
    }

    [Serializable]
    public sealed class CosmicEnemyShipState
    {
        public string ShipId;
        public string FleetName;
        public EnemyShipClass ShipClass;
        public string ResourceModelPath;
        public CosmicMapLayer Layer;
        public CosmicVec3 Position3D;
        public CosmicVec3 PatrolCenter3D;
        public float PatrolRadius = 8f;
        public float PatrolAngleRad;
        public float PatrolAngularSpeed = 0.45f;
        public float EngagementRadius = 4.5f;
        public int ThreatLevel = 1;
        public bool IsDefeated;
    }

    [Serializable]
    public sealed class CosmicGalaxyNode3D
    {
        public string GalaxyId;
        public string GalaxyName;
        public string ParentNebulaId;
        public string ResourceModelPath = "Models/Cosmic/cosmic_galaxy_3d";
        public CosmicVec3 Position3D;
        public float ThemeR = 0.15f;
        public float ThemeG = 0.85f;
        public float ThemeB = 1.0f;
    }

    [Serializable]
    public sealed class CosmicNebulaNode3D
    {
        public string NebulaId;
        public string NebulaName;
        public string ResourceModelPath = "Models/Cosmic/cosmic_nebula_3d";
        public CosmicVec3 Position3D;
        public bool ContainsHiddenWorld;
    }

    [Serializable]
    public sealed class CosmicPlayerShipFlightState
    {
        public string ShipModelPath = "Models/Buildings/mothership_droplet_flight";
        public CosmicVec3 Position3D = CosmicVec3.Zero;
        public CosmicVec3 Velocity3D = CosmicVec3.Zero;
        public CosmicVec3 ForwardHeading = CosmicVec3.Forward;
        public float MaxSpeed = 24f;
        public float Acceleration = 38f;
        public float Drag = 4.5f;
        public float BoostMultiplier = 2.2f;
        public float TotalDistanceFlown;
    }

    /// <summary>
    /// Plataforma Backend do Mapa Cósmico 3D em 4 Camadas (Sistema Solar, Galáxias, Nebulosas e Universo Inteiro),
    /// com voo livre 3D da nossa nave, gatilho automático de combate ao se aproximar de naves inimigas,
    /// e 11 planetas 3D com Quests Secundárias, Missões Escondidas e Desbloqueio dos 10 Heróis Lendários (incluindo Rhea Voss).
    /// </summary>
    public sealed class CosmicWorldFourLayerBackend
    {
        /// <summary>
        /// Ordem canônica dos 10 Heróis Lendários conforme MainStoryChroniclesCatalog (Cap. I..IX).
        /// Mantém os IDs <c>leg_01..leg_09</c> compatíveis com <c>CharacterPortraitCatalog</c> e <c>Server/story_codex.mjs</c>.
        /// </summary>
        public static readonly string[] CanonicalChronicleHeroOrder =
        {
            "leg_02_valerius_korr",
            "leg_01_angelica_solis",
            "leg_03_dante_ferros",
            "leg_06_rhea_voss",
            "leg_04_lucien_vey",
            "leg_05_nyra_astria",
            "leg_07_kieran_ashvale",
            "leg_08a_selene_vaelor",
            "leg_08b_noxian_vaelor",
            "leg_09_darian_locke"
        };

        public CosmicMapLayer ActiveLayer { get; private set; } = CosmicMapLayer.Layer1_SolarSystem;
        public CosmicPlayerShipFlightState PlayerShip { get; } = new CosmicPlayerShipFlightState();

        public List<CosmicPlanetWorld> Planets { get; } = new List<CosmicPlanetWorld>();
        public List<CosmicGalaxyNode3D> Galaxies { get; } = new List<CosmicGalaxyNode3D>();
        public List<CosmicNebulaNode3D> Nebulae { get; } = new List<CosmicNebulaNode3D>();
        public List<CosmicEnemyShipState> EnemyShips { get; } = new List<CosmicEnemyShipState>();
        public HashSet<string> UnlockedLegendaryHeroIds { get; } = new HashSet<string>();

        public string UniverseWebModelPath { get; } = "Models/Cosmic/cosmic_universe_web_3d";
        public bool IsInCombatEncounter { get; private set; }
        public CosmicEnemyShipState ActiveCombatEnemyShip { get; private set; }

        public event Action<CosmicMapLayer> OnCosmicLayerChanged;
        public event Action<CosmicEnemyShipState> OnEnemyShipCombatTriggered;
        public event Action<CosmicPlanetWorld> OnPlanetVisited;
        public event Action<CosmicPlanetWorld, string> OnLegendaryHeroUnlocked;

        public CosmicWorldFourLayerBackend()
        {
            BuildDefaultFourLayerCosmos();
        }

        public static string GetLayerDisplayName(CosmicMapLayer layer)
        {
            switch (layer)
            {
                case CosmicMapLayer.Layer1_SolarSystem: return "1ª Camada: Sistema Solar (11 Mundos & Órbitas)";
                case CosmicMapLayer.Layer2_GalacticSystem: return "2ª Camada: Sistema de Galáxias (Espirais & Anéis 3D)";
                case CosmicMapLayer.Layer3_NebulaSystem: return "3ª Camada: Sistema de Nebulosas (Berçários Prismáticos 3D)";
                case CosmicMapLayer.Layer4_EntireUniverse: return "4ª Camada: Universo Inteiro (Teia Cósmica & Trono de Anu)";
                default: return layer.ToString();
            }
        }

        public void SetCosmicLayer(CosmicMapLayer targetLayer)
        {
            if (ActiveLayer == targetLayer) return;
            ActiveLayer = targetLayer;
            OnCosmicLayerChanged?.Invoke(ActiveLayer);
        }

        private void BuildDefaultFourLayerCosmos()
        {
            Nebulae.Clear();
            Galaxies.Clear();
            Planets.Clear();
            EnemyShips.Clear();

            // 3ª CAMADA: SISTEMA DE NEBULOSAS (4 Grandes Nebulosas 3D)
            Nebulae.Add(new CosmicNebulaNode3D { NebulaId = "neb_prisma_anu", NebulaName = "Nebulosa do Véu de Anu", Position3D = new CosmicVec3(0f, 0f, 0f), ContainsHiddenWorld = true });
            Nebulae.Add(new CosmicNebulaNode3D { NebulaId = "neb_forja_rubra", NebulaName = "Nebulosa da Forja Sangrenta", Position3D = new CosmicVec3(140f, 22f, 85f), ContainsHiddenWorld = true });
            Nebulae.Add(new CosmicNebulaNode3D { NebulaId = "neb_catedral_gelo", NebulaName = "Nebulosa dos Espelhos Criogênicos", Position3D = new CosmicVec3(-155f, -18f, 110f), ContainsHiddenWorld = false });
            Nebulae.Add(new CosmicNebulaNode3D { NebulaId = "neb_abismo_entropia", NebulaName = "Nebulosa da Ruptura Ômega", Position3D = new CosmicVec3(45f, 35f, -175f), ContainsHiddenWorld = true });

            // 2ª CAMADA: SISTEMA DE GALÁXIAS (6 Galáxias 3D conectadas às Nebulosas)
            Galaxies.Add(new CosmicGalaxyNode3D { GalaxyId = "gal_helios_prime", GalaxyName = "Galáxia Espiral Hélios-Anu", ParentNebulaId = "neb_prisma_anu", Position3D = new CosmicVec3(0f, 0f, 0f), ThemeR = 0.1f, ThemeG = 0.85f, ThemeB = 1.0f });
            Galaxies.Add(new CosmicGalaxyNode3D { GalaxyId = "gal_valkyria_gold", GalaxyName = "Galáxia do Astrolábio Solar", ParentNebulaId = "neb_prisma_anu", Position3D = new CosmicVec3(68f, 12f, 45f), ThemeR = 1.0f, ThemeG = 0.82f, ThemeB = 0.35f });
            Galaxies.Add(new CosmicGalaxyNode3D { GalaxyId = "gal_ferros_anvil", GalaxyName = "Galáxia da Bigorna Estelar", ParentNebulaId = "neb_forja_rubra", Position3D = new CosmicVec3(-72f, -10f, 52f), ThemeR = 1.0f, ThemeG = 0.42f, ThemeB = 0.25f });
            Galaxies.Add(new CosmicGalaxyNode3D { GalaxyId = "gal_nyra_veil", GalaxyName = "Galáxia das Plumas Quânticas", ParentNebulaId = "neb_catedral_gelo", Position3D = new CosmicVec3(84f, -15f, -64f), ThemeR = 0.75f, ThemeG = 0.45f, ThemeB = 1.0f });
            Galaxies.Add(new CosmicGalaxyNode3D { GalaxyId = "gal_vaelor_eclipse", GalaxyName = "Galáxia Gêmea do Eclipse", ParentNebulaId = "neb_abismo_entropia", Position3D = new CosmicVec3(-88f, 18f, -70f), ThemeR = 0.25f, ThemeG = 0.95f, ThemeB = 0.78f });
            Galaxies.Add(new CosmicGalaxyNode3D { GalaxyId = "gal_locke_horizon", GalaxyName = "Galáxia da Fronteira Relativística", ParentNebulaId = "neb_abismo_entropia", Position3D = new CosmicVec3(12f, 28f, 105f), ThemeR = 0.95f, ThemeG = 0.35f, ThemeB = 0.55f });

            // 1ª CAMADA: SISTEMA SOLAR & 11 MUNDOS 3D (planet_1 .. planet_11)
            var planetSpecs = new[]
            {
                ("planet_01_terra_nova", "Terra Nova (Base Principal)", 1, "gal_helios_prime", "neb_prisma_anu", new CosmicVec3(14f, 0f, 0f),
                    "sq_01_defesa_colonia", "Reativar os Coletores Gravitacionais da Base",
                    "hm_01_santuario_solis", "Câmara Subterrânea da Luz Solar",
                    "leg_01_angelica_solis", "Angelica Solis", "Models/Characters/Legendaries/Legendary_01_AngelicaSolis"),

                ("planet_02_aetherion", "Aetherion Cristalina", 2, "gal_helios_prime", "neb_prisma_anu", new CosmicVec3(24f, 2f, 16f),
                    "sq_02_minas_prisma", "Purificar os Veios de Cristal Ressonante",
                    "hm_02_trono_korr", "Bastião Perdido do Imperador Korr",
                    "leg_02_valerius_korr", "Valerius Korr", "Models/Characters/Legendaries/Legendary_02_ValeriusKorr"),

                ("planet_03_pyros_iv", "Pyros IV (Forja Vulcânica)", 3, "gal_ferros_anvil", "neb_forja_rubra", new CosmicVec3(-28f, -3f, 22f),
                    "sq_03_reator_magma", "Estabilizar as Caldeiras Tectônicas",
                    "hm_03_bigorna_dante", "A Forja Imortal do Titã de Ferro",
                    "leg_03_dante_ferros", "Dante Ferros", "Models/Characters/Legendaries/Legendary_03_DanteFerros"),

                ("planet_04_oceania", "Oceania Abissal", 4, "gal_valkyria_gold", "neb_prisma_anu", new CosmicVec3(34f, 1f, -26f),
                    "sq_04_correntes_mares", "Resgatar a Caravana Submersa",
                    "hm_04_arquivo_lucien", "Observatório Subaquático das Marés do Tempo",
                    "leg_04_lucien_vey", "Lucien Vey", "Models/Characters/Legendaries/Legendary_04_LucienVey"),

                ("planet_05_kharak_duna", "Kharak Duna", 5, "gal_nyra_veil", "neb_catedral_gelo", new CosmicVec3(-38f, 4f, -28f),
                    "sq_05_tempestade_silicio", "Atravessar o Deserto de Vidro Cantante",
                    "hm_05_oasis_nyra", "Santuário Astral das Borboletas de Quartzo",
                    "leg_05_nyra_astria", "Nyra Astria", "Models/Characters/Legendaries/Legendary_05_NyraAstria"),

                ("planet_06_veridia_flora", "Veridia Bioluminescente", 6, "gal_nyra_veil", "neb_catedral_gelo", new CosmicVec3(46f, -2f, 32f),
                    "sq_06_raizes_eter", "Curar a Árvore-Mãe Cibernética",
                    "hm_06_cinzas_kieran", "Cripta das Cinzas Estelares",
                    "leg_07_kieran_ashvale", "Kieran Ashvale", "Models/Characters/Legendaries/Legendary_07_KieranAshvale"),

                ("planet_07_glacius_selene", "Glacius Lunar", 7, "gal_vaelor_eclipse", "neb_abismo_entropia", new CosmicVec3(-52f, 5f, 38f),
                    "sq_07_espelho_polar", "Alinhar os Espelhos Orbitais de Gelo",
                    "hm_07_altar_selene", "Catedral da Lua Prateada",
                    "leg_08a_selene_vaelor", "Selene Vaelor", "Models/Characters/Legendaries/Legendary_08A_SeleneVaelor"),

                ("planet_08_nyx_noxian", "Nyx Umbral", 8, "gal_vaelor_eclipse", "neb_abismo_entropia", new CosmicVec3(58f, -5f, -42f),
                    "sq_08_fenda_sombra", "Selar os Portais de Matéria Escura",
                    "hm_08_trono_noxian", "Monólito do Eclipse Eterno",
                    "leg_08b_noxian_vaelor", "Noxian Vaelor", "Models/Characters/Legendaries/Legendary_08B_NoxianVaelor"),

                ("planet_09_krypton_locke", "Krypton-B Relativístico", 9, "gal_locke_horizon", "neb_abismo_entropia", new CosmicVec3(-64f, 3f, -48f),
                    "sq_09_comboio_orbital", "Libertar a Estação de Dobra",
                    "hm_09_cofre_darian", "O Cofre Fantasma do Corsário Dimensional",
                    "leg_09_darian_locke", "Darian Locke", "Models/Characters/Legendaries/Legendary_09_DarianLocke"),

                ("planet_10_aurelia_relic", "Aurélia Dourada (Mundo Secreto I)", 10, "gal_valkyria_gold", "neb_prisma_anu", new CosmicVec3(72f, 8f, 12f),
                    "sq_10_mina_po_cristal", "Extrair Pó de Estrela Ancestral (+2.500 Pó de Estrela)",
                    "hm_10_memoria_anu", "Legado da Primeira Borboleta Cósmica",
                    "leg_06_rhea_voss", "Rhea Voss", "Models/Characters/Legendaries/Legendary_06_RheaVoss"),

                ("planet_11_omega_singularity", "Ômega-IX (Mundo Secreto II)", 11, "gal_locke_horizon", "neb_abismo_entropia", new CosmicVec3(0f, 12f, -78f),
                    "sq_11_bastiao_arquitetos", "Destruir a Fortaleza-Mãe dos Arquitetos",
                    "hm_11_forja_divindade", "Provação Final das Supremas Divindades",
                    null, null, null)
            };

            foreach (var spec in planetSpecs)
            {
                Planets.Add(new CosmicPlanetWorld
                {
                    PlanetId = spec.Item1,
                    PlanetName = spec.Item2,
                    ResourceModelPath = $"Models/Planets/planet_{spec.Item3}",
                    ParentGalaxyId = spec.Item4,
                    ParentNebulaId = spec.Item5,
                    OrbitalPosition3D = spec.Item6,
                    SecondaryQuestId = spec.Item7,
                    SecondaryQuestTitle = spec.Item8,
                    HiddenMissionId = spec.Item9,
                    HiddenMissionTitle = spec.Item10,
                    UnlockableLegendaryHeroId = spec.Item11,
                    UnlockableLegendaryHeroName = spec.Item12,
                    UnlockableLegendaryFbxPath = spec.Item13
                });
            }

            // FROTA DE NAVES INIMIGAS 3D PATRULHANDO AS CAMADAS
            EnemyShips.Add(new CosmicEnemyShipState
            {
                ShipId = "enemy_ship_01",
                FleetName = "Esquadrão Caça-Foice da Entropia",
                ShipClass = EnemyShipClass.VoidScytheInterceptor,
                ResourceModelPath = "Models/Ships/Enemies/enemy_void_interceptor",
                Layer = CosmicMapLayer.Layer1_SolarSystem,
                Position3D = new CosmicVec3(20f, 0f, 10f),
                PatrolCenter3D = new CosmicVec3(20f, 0f, 10f),
                PatrolRadius = 6f,
                EngagementRadius = 4.5f,
                ThreatLevel = 2
            });

            EnemyShips.Add(new CosmicEnemyShipState
            {
                ShipId = "enemy_ship_02",
                FleetName = "Cruzador-Catedral dos Arquitetos",
                ShipClass = EnemyShipClass.ArchonCathedralCruiser,
                ResourceModelPath = "Models/Ships/Enemies/enemy_archon_cruiser",
                Layer = CosmicMapLayer.Layer1_SolarSystem,
                Position3D = new CosmicVec3(-30f, 0f, 18f),
                PatrolCenter3D = new CosmicVec3(-28f, -3f, 22f),
                PatrolRadius = 8f,
                EngagementRadius = 5.5f,
                ThreatLevel = 4
            });

            EnemyShips.Add(new CosmicEnemyShipState
            {
                ShipId = "enemy_ship_03",
                FleetName = "Encouraçado Devorador de Órbitas (Leviatã)",
                ShipClass = EnemyShipClass.AbyssalLeviathanDreadnought,
                ResourceModelPath = "Models/Ships/Enemies/enemy_leviathan_dreadnought",
                Layer = CosmicMapLayer.Layer2_GalacticSystem,
                Position3D = new CosmicVec3(55f, 8f, 38f),
                PatrolCenter3D = new CosmicVec3(68f, 12f, 45f),
                PatrolRadius = 12f,
                EngagementRadius = 7.0f,
                ThreatLevel = 5
            });
        }

        public void StepCosmicFlightAndProximity(CosmicVec3 inputDirection, bool boost, float deltaTime)
        {
            if (deltaTime <= 0f) return;

            float speedCap = PlayerShip.MaxSpeed * (boost ? PlayerShip.BoostMultiplier : 1.0f);
            if (inputDirection.SqrMagnitude > 0.001f)
            {
                CosmicVec3 dir = inputDirection.Normalized;
                PlayerShip.ForwardHeading = CosmicVec3.Lerp(PlayerShip.ForwardHeading, dir, Math.Min(1f, deltaTime * 10f)).Normalized;
                PlayerShip.Velocity3D = PlayerShip.Velocity3D + (dir * (PlayerShip.Acceleration * (boost ? 1.65f : 1.0f) * deltaTime));
                if (PlayerShip.Velocity3D.Magnitude > speedCap)
                    PlayerShip.Velocity3D = PlayerShip.Velocity3D.Normalized * speedCap;
            }
            else
            {
                PlayerShip.Velocity3D = CosmicVec3.Lerp(PlayerShip.Velocity3D, CosmicVec3.Zero, Math.Min(1f, PlayerShip.Drag * deltaTime));
            }

            CosmicVec3 step = PlayerShip.Velocity3D * deltaTime;
            PlayerShip.Position3D = PlayerShip.Position3D + step;
            PlayerShip.TotalDistanceFlown += step.Magnitude;

            for (int i = 0; i < EnemyShips.Count; i++)
            {
                var enemy = EnemyShips[i];
                if (enemy.IsDefeated) continue;
                enemy.PatrolAngleRad += enemy.PatrolAngularSpeed * deltaTime;
                enemy.Position3D = enemy.PatrolCenter3D + new CosmicVec3(
                    (float)Math.Cos(enemy.PatrolAngleRad) * enemy.PatrolRadius,
                    0f,
                    (float)Math.Sin(enemy.PatrolAngleRad) * enemy.PatrolRadius);
            }

            CheckEnemyProximityAndTriggerCombat();
            CheckPlanetaryProximityAndVisit();
        }

        public void FlyShipDirectlyTo(CosmicVec3 targetPosition3D)
        {
            CosmicVec3 delta = targetPosition3D - PlayerShip.Position3D;
            if (delta.SqrMagnitude > 0.001f)
                PlayerShip.ForwardHeading = delta.Normalized;

            PlayerShip.TotalDistanceFlown += delta.Magnitude;
            PlayerShip.Position3D = targetPosition3D;

            CheckEnemyProximityAndTriggerCombat();
            CheckPlanetaryProximityAndVisit();
        }

        public bool CheckEnemyProximityAndTriggerCombat()
        {
            if (IsInCombatEncounter) return true;

            for (int i = 0; i < EnemyShips.Count; i++)
            {
                var enemy = EnemyShips[i];
                if (enemy.IsDefeated || enemy.Layer != ActiveLayer) continue;

                float dist = CosmicVec3.Distance(PlayerShip.Position3D, enemy.Position3D);
                if (dist <= enemy.EngagementRadius)
                {
                    IsInCombatEncounter = true;
                    ActiveCombatEnemyShip = enemy;
                    PlayerShip.Velocity3D = CosmicVec3.Zero;
                    OnEnemyShipCombatTriggered?.Invoke(enemy);
                    return true;
                }
            }
            return false;
        }

        public void ResolveActiveEnemyShipCombat(bool playerVictory)
        {
            if (!IsInCombatEncounter || ActiveCombatEnemyShip == null) return;
            if (playerVictory)
            {
                ActiveCombatEnemyShip.IsDefeated = true;
            }
            IsInCombatEncounter = false;
            ActiveCombatEnemyShip = null;
        }

        public CosmicPlanetWorld CheckPlanetaryProximityAndVisit()
        {
            if (ActiveLayer != CosmicMapLayer.Layer1_SolarSystem) return null;

            for (int i = 0; i < Planets.Count; i++)
            {
                var planet = Planets[i];
                float dist = CosmicVec3.Distance(PlayerShip.Position3D, planet.OrbitalPosition3D);
                if (dist <= planet.DockingRadius)
                {
                    if (!planet.IsPlanetVisited)
                    {
                        planet.IsPlanetVisited = true;
                        planet.IsHiddenMissionDiscovered = true;
                        OnPlanetVisited?.Invoke(planet);
                    }
                    return planet;
                }
            }
            return null;
        }

        public bool TryCompletePlanetaryMissionAndUnlockLegendary(string planetId, out string unlockedLegendaryHeroId, out string message)
        {
            unlockedLegendaryHeroId = null;
            var planet = Planets.Find(p => p.PlanetId == planetId);
            if (planet == null)
            {
                message = "Planeta não encontrado.";
                return false;
            }

            if (!planet.IsPlanetVisited)
            {
                message = $"Você precisa voar até {planet.PlanetName} e visitar o planeta antes de cumprir sua missão.";
                return false;
            }

            planet.IsSecondaryQuestCompleted = true;
            planet.IsHiddenMissionDiscovered = true;
            planet.IsHiddenMissionCompleted = true;

            if (!string.IsNullOrEmpty(planet.UnlockableLegendaryHeroId) && !planet.IsLegendaryHeroUnlocked)
            {
                planet.IsLegendaryHeroUnlocked = true;
                UnlockedLegendaryHeroIds.Add(planet.UnlockableLegendaryHeroId);
                unlockedLegendaryHeroId = planet.UnlockableLegendaryHeroId;
                OnLegendaryHeroUnlocked?.Invoke(planet, unlockedLegendaryHeroId);
                message = $"Missão '{planet.HiddenMissionTitle}' concluída em {planet.PlanetName}! Herói Lendário '{planet.UnlockableLegendaryHeroName}' DESBLOQUEADO!";
                return true;
            }

            message = $"Missão secreta '{planet.HiddenMissionTitle}' concluída com sucesso em {planet.PlanetName}!";
            return true;
        }

        public bool TryCompleteSecondaryQuest(string planetId, out string questId, out string message)
        {
            questId = null;
            var planet = Planets.Find(p => string.Equals(p.PlanetId, planetId, StringComparison.OrdinalIgnoreCase)
                || string.Equals(p.SecondaryQuestId, planetId, StringComparison.OrdinalIgnoreCase));
            if (planet == null)
            {
                message = "Planeta/quest secundária não encontrado.";
                return false;
            }
            planet.IsPlanetVisited = true;
            planet.IsHiddenMissionDiscovered = true;
            questId = planet.SecondaryQuestId;
            if (planet.IsSecondaryQuestCompleted)
            {
                message = $"Quest planetária '{planet.SecondaryQuestTitle}' já foi concluída.";
                return false;
            }
            planet.IsSecondaryQuestCompleted = true;
            message = $"Quest planetária '{planet.SecondaryQuestTitle}' concluída em {planet.PlanetName}!";
            return true;
        }

        public bool TryCompleteHiddenMission(string planetId, out string missionId, out string unlockedLegendaryHeroId, out string message)
        {
            missionId = null;
            unlockedLegendaryHeroId = null;
            var planet = Planets.Find(p => string.Equals(p.PlanetId, planetId, StringComparison.OrdinalIgnoreCase)
                || string.Equals(p.HiddenMissionId, planetId, StringComparison.OrdinalIgnoreCase));
            if (planet == null)
            {
                message = "Missão escondida não encontrada.";
                return false;
            }
            planet.IsPlanetVisited = true;
            planet.IsHiddenMissionDiscovered = true;
            missionId = planet.HiddenMissionId;
            if (planet.IsHiddenMissionCompleted)
            {
                message = $"Missão escondida '{planet.HiddenMissionTitle}' já foi concluída.";
                return false;
            }
            planet.IsHiddenMissionCompleted = true;
            if (!string.IsNullOrEmpty(planet.UnlockableLegendaryHeroId) && !planet.IsLegendaryHeroUnlocked)
            {
                planet.IsLegendaryHeroUnlocked = true;
                UnlockedLegendaryHeroIds.Add(planet.UnlockableLegendaryHeroId);
                unlockedLegendaryHeroId = planet.UnlockableLegendaryHeroId;
                OnLegendaryHeroUnlocked?.Invoke(planet, unlockedLegendaryHeroId);
            }
            message = $"Missão escondida '{planet.HiddenMissionTitle}' concluída em {planet.PlanetName}!";
            return true;
        }

        public (int secondaryDone, int hiddenDone, int totalPlanets) GetProgressCounts()
        {
            int sq = 0, hm = 0;
            for (int i = 0; i < Planets.Count; i++)
            {
                if (Planets[i].IsSecondaryQuestCompleted) sq++;
                if (Planets[i].IsHiddenMissionCompleted) hm++;
            }
            return (sq, hm, Planets.Count);
        }

        public string ToSaveString()
        {
            var sb = new System.Text.StringBuilder(320);
            sb.Append("v1|layer=").Append((int)ActiveLayer);
            var visited = new List<string>();
            var sqDone = new List<string>();
            var hmDisc = new List<string>();
            var hmDone = new List<string>();
            var legs = new List<string>(UnlockedLegendaryHeroIds);
            var defeated = new List<string>();

            for (int i = 0; i < Planets.Count; i++)
            {
                var p = Planets[i];
                if (p.IsPlanetVisited) visited.Add(p.PlanetId);
                if (p.IsSecondaryQuestCompleted) sqDone.Add(p.SecondaryQuestId);
                if (p.IsHiddenMissionDiscovered) hmDisc.Add(p.HiddenMissionId);
                if (p.IsHiddenMissionCompleted) hmDone.Add(p.HiddenMissionId);
            }
            for (int i = 0; i < EnemyShips.Count; i++)
                if (EnemyShips[i].IsDefeated) defeated.Add(EnemyShips[i].ShipId);

            sb.Append("|vis=").Append(string.Join(",", visited));
            sb.Append("|sq=").Append(string.Join(",", sqDone));
            sb.Append("|hmd=").Append(string.Join(",", hmDisc));
            sb.Append("|hm=").Append(string.Join(",", hmDone));
            sb.Append("|leg=").Append(string.Join(",", legs));
            sb.Append("|def=").Append(string.Join(",", defeated));
            return sb.ToString();
        }

        public void LoadFromSaveString(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return;
            var parts = raw.Split('|');
            var visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var sqDone = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var hmDisc = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var hmDone = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var defeated = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            for (int i = 0; i < parts.Length; i++)
            {
                int eq = parts[i].IndexOf('=');
                if (eq <= 0) continue;
                string k = parts[i].Substring(0, eq).Trim();
                string v = parts[i].Substring(eq + 1).Trim();
                if (string.IsNullOrEmpty(v)) continue;
                switch (k)
                {
                    case "layer":
                        if (int.TryParse(v, out int l) && l >= 1 && l <= 4) ActiveLayer = (CosmicMapLayer)l;
                        break;
                    case "vis":
                        foreach (var id in v.Split(',')) if (!string.IsNullOrWhiteSpace(id)) visited.Add(id.Trim());
                        break;
                    case "sq":
                        foreach (var id in v.Split(',')) if (!string.IsNullOrWhiteSpace(id)) sqDone.Add(id.Trim());
                        break;
                    case "hmd":
                        foreach (var id in v.Split(',')) if (!string.IsNullOrWhiteSpace(id)) hmDisc.Add(id.Trim());
                        break;
                    case "hm":
                        foreach (var id in v.Split(',')) if (!string.IsNullOrWhiteSpace(id)) hmDone.Add(id.Trim());
                        break;
                    case "leg":
                        foreach (var id in v.Split(',')) if (!string.IsNullOrWhiteSpace(id)) UnlockedLegendaryHeroIds.Add(id.Trim());
                        break;
                    case "def":
                        foreach (var id in v.Split(',')) if (!string.IsNullOrWhiteSpace(id)) defeated.Add(id.Trim());
                        break;
                }
            }

            for (int i = 0; i < Planets.Count; i++)
            {
                var p = Planets[i];
                if (visited.Contains(p.PlanetId)) p.IsPlanetVisited = true;
                if (sqDone.Contains(p.SecondaryQuestId)) p.IsSecondaryQuestCompleted = true;
                if (hmDisc.Contains(p.HiddenMissionId)) p.IsHiddenMissionDiscovered = true;
                if (hmDone.Contains(p.HiddenMissionId)) p.IsHiddenMissionCompleted = true;
                if (!string.IsNullOrEmpty(p.UnlockableLegendaryHeroId) && UnlockedLegendaryHeroIds.Contains(p.UnlockableLegendaryHeroId))
                    p.IsLegendaryHeroUnlocked = true;
            }
            for (int i = 0; i < EnemyShips.Count; i++)
                if (defeated.Contains(EnemyShips[i].ShipId)) EnemyShips[i].IsDefeated = true;
        }
    }
}
