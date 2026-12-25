using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Base;
using PlanetDiscover.Core.Items;

namespace PlanetDiscover.Core.Cosmos
{
    public sealed class CosmicStoryShipEntry
    {
        public string ShipCatalogId;
        public int Count;
        public float StatScale = 1.0f;
        public bool IsBoss;
        public string BossTitlePt;
        public string BossTitleEn;
    }

    public sealed class CosmicStoryWaveSpec
    {
        public int WaveIndex; // 1..N
        public string RadioWarningPt;
        public string RadioWarningEn;
        public List<CosmicStoryShipEntry> HostileShips = new List<CosmicStoryShipEntry>();
        public List<CosmicStoryShipEntry> AlliedReinforcements = new List<CosmicStoryShipEntry>();
    }

    public sealed class CosmicStoryActDefinition
    {
        public string ActId;
        public int ActNumber; // 1..6
        public string CodeLabel; // "ATO I" .. "ATO VI"
        public string TitlePt;
        public string TitleEn;
        public string SectorNamePt;
        public string SectorNameEn;
        public string BriefingPt;
        public string BriefingEn;
        public string OpeningRadioSpeaker;
        public string OpeningRadioPt;
        public string OpeningRadioEn;
        public string VictoryRadioPt;
        public string VictoryRadioEn;

        public string RequiredPreviousActId;
        public int RecommendedFleetSize;
        public int RecommendedFleetPower;
        public string ArenaThemeHex;

        // Time Aliado NPC (se soma à Frota Construída pelo Jogador no Hangar!)
        public List<CosmicStoryShipEntry> InitialAlliedTeam = new List<CosmicStoryShipEntry>();
        // Ondas do Time Inimigo Arconte (com as novas naves 3D Arconte e Bosses!)
        public List<CosmicStoryWaveSpec> Waves = new List<CosmicStoryWaveSpec>();

        // Defesa da Nave-Mãe (ex.: Ato I — vida, escudo, contra-ataque e meta de abates pessoais do jogador)
        public bool ProtectMothershipObjective;
        public int RequiredPlayerKills;
        public float MothershipMaxHp;
        public float MothershipMaxShield;

        // Recompensas épicas + projetos de naves liberados no Estaleiro do Hangar
        public int RewardSovereigns;
        public int RewardMetals;
        public int RewardMinerals;
        public int RewardOrganic;
        public int RewardCrystalDust;
        public List<string> UnlockedShipCatalogIds = new List<string>();
        public string CompletionTitlePt;
    }

    [Serializable]
    public sealed class CosmicStoryCampaignProgressState
    {
        public List<string> CompletedActIds = new List<string>();
        public string ActiveActId = "";
        public int TotalCosmicBattlesWon;
        public int TotalEnemyShipsDestroyedInStory;
        public string EarnedSupremeTitlePt = "";

        public bool IsActCompleted(string actId)
        {
            if (string.IsNullOrWhiteSpace(actId) || CompletedActIds == null) return false;
            for (int i = 0; i < CompletedActIds.Count; i++)
                if (string.Equals(CompletedActIds[i], actId, StringComparison.OrdinalIgnoreCase))
                    return true;
            return false;
        }

        public void MarkActCompleted(string actId)
        {
            if (string.IsNullOrWhiteSpace(actId)) return;
            if (CompletedActIds == null) CompletedActIds = new List<string>();
            if (!IsActCompleted(actId))
                CompletedActIds.Add(actId);
        }
    }

    public struct CosmicStoryCompletionResult
    {
        public bool Ok;
        public bool FirstTimeClear;
        public string ActId;
        public int SovereignsAwarded;
        public int MetalsAwarded;
        public int MineralsAwarded;
        public int OrganicAwarded;
        public int CrystalDustAwarded;
        public List<string> NewlyUnlockedShips;
        public string SummaryMessage;
    }

    /// <summary>
    /// Catálogo e motor puro (Zero UnityEngine) do **Modo História Cósmico — A Guerra das Estrelas de ANU**:
    /// 6 Atos épicos de Batalhas de Times (Time Aliança ANU [Jogador + Frota Construída no Hangar + Reforços NPC]
    /// contra Time Armada Arconte em múltiplas ondas + Chefes Capitânias e a Fortaleza Planetária Devorador de Mundos).
    /// </summary>
    public static class CosmicStoryCampaignCatalog
    {
        public const string Act1Id = "cosmic_act_01_orion_ambush";
        public const string Act2Id = "cosmic_act_02_cathedral_blockade";
        public const string Act3Id = "cosmic_act_03_aetherion_siege";
        public const string Act4Id = "cosmic_act_04_leviathan_horizon";
        public const string Act5Id = "cosmic_act_05_planetary_ark_defense";
        public const string Act6Id = "cosmic_act_06_world_eater_twilight";

        private static readonly List<CosmicStoryActDefinition> Acts = BuildActs();
        private static readonly Dictionary<string, CosmicStoryActDefinition> ById = BuildIndex(Acts);

        public static IReadOnlyList<CosmicStoryActDefinition> GetAllActs() => Acts;

        public static CosmicStoryActDefinition GetAct(string actId)
        {
            if (!string.IsNullOrWhiteSpace(actId) && ById.TryGetValue(actId.Trim(), out var act))
                return act;
            return Acts[0];
        }

        public static bool IsActUnlocked(CosmicStoryCampaignProgressState progress, string actId, bool devOverride = false)
        {
            if (devOverride) return true;
            var act = GetAct(actId);
            if (act == null) return false;
            if (string.IsNullOrEmpty(act.RequiredPreviousActId)) return true;
            return progress != null && progress.IsActCompleted(act.RequiredPreviousActId);
        }

        public static int GetTotalHostileShipsInAct(CosmicStoryActDefinition act)
        {
            if (act?.Waves == null) return 0;
            int total = 0;
            for (int w = 0; w < act.Waves.Count; w++)
            {
                var hs = act.Waves[w].HostileShips;
                for (int i = 0; i < hs.Count; i++) total += Math.Max(0, hs[i].Count);
            }
            return total;
        }

        public static CosmicStoryCompletionResult CompleteAct(
            CosmicStoryCampaignProgressState progress,
            HangarFleetManager hangar,
            ResourceMineSystem resources,
            InventorySystem inv,
            string actId,
            int enemyShipsDestroyed,
            Action<int> addCrystalDust = null)
        {
            var act = GetAct(actId);
            if (act == null || progress == null)
                return new CosmicStoryCompletionResult { Ok = false, SummaryMessage = "Ato da campanha não encontrado." };

            bool firstClear = !progress.IsActCompleted(act.ActId);
            progress.MarkActCompleted(act.ActId);
            progress.ActiveActId = "";
            progress.TotalCosmicBattlesWon++;
            progress.TotalEnemyShipsDestroyedInStory += Math.Max(0, enemyShipsDestroyed);

            float rewardScale = firstClear ? 1.0f : 0.38f;
            int sob = (int)Math.Round(act.RewardSovereigns * rewardScale);
            int met = (int)Math.Round(act.RewardMetals * rewardScale);
            int min = (int)Math.Round(act.RewardMinerals * rewardScale);
            int org = (int)Math.Round(act.RewardOrganic * rewardScale);
            int dust = (int)Math.Round(act.RewardCrystalDust * rewardScale);

            if (inv != null) inv.Gold += sob;
            if (resources != null)
            {
                resources.AddResource(PlanetResourceType.Metals, met, inv);
                resources.AddResource(PlanetResourceType.Minerals, min, inv);
                resources.AddResource(PlanetResourceType.OrganicMatter, org, inv);
            }
            if (dust > 0) addCrystalDust?.Invoke(dust);

            var unlockedNow = new List<string>();
            if (hangar != null && act.UnlockedShipCatalogIds != null)
            {
                PlayableShipCatalog.EnsureInitialized(hangar);
                for (int i = 0; i < act.UnlockedShipCatalogIds.Count; i++)
                {
                    string sid = act.UnlockedShipCatalogIds[i];
                    if (!PlayableShipCatalog.IsUnlocked(hangar, sid))
                    {
                        hangar.UnlockedPilotShipIds.Add(sid);
                        unlockedNow.Add(sid);
                    }
                }
            }

            if (!string.IsNullOrEmpty(act.CompletionTitlePt) && firstClear)
                progress.EarnedSupremeTitlePt = act.CompletionTitlePt;

            string shipUnlockText = unlockedNow.Count > 0
                ? $" Projetos liberados no Estaleiro: {string.Join(", ", unlockedNow.ConvertAll(id => PlayableShipCatalog.Get(id).NamePt))}!"
                : "";

            return new CosmicStoryCompletionResult
            {
                Ok = true,
                FirstTimeClear = firstClear,
                ActId = act.ActId,
                SovereignsAwarded = sob,
                MetalsAwarded = met,
                MineralsAwarded = min,
                OrganicAwarded = org,
                CrystalDustAwarded = dust,
                NewlyUnlockedShips = unlockedNow,
                SummaryMessage = $"✦ VITÓRIA EM {act.CodeLabel} — {act.TitlePt}! +{sob} SOB · +{met} Met · +{min} Min · +{org} Org.{shipUnlockText}"
            };
        }

        private static List<CosmicStoryActDefinition> BuildActs()
        {
            return new List<CosmicStoryActDefinition>
            {
                // ==================== ATO I ====================
                new CosmicStoryActDefinition
                {
                    ActId = Act1Id,
                    ActNumber = 1,
                    CodeLabel = "ATO I",
                    TitlePt = "Proteger a Nave-Mãe",
                    TitleEn = "Protect the MotherShip",
                    SectorNamePt = "Órbita de Khar-Dûn · Perímetro da Nave-Mãe Planetária",
                    SectorNameEn = "Khar-Dûn Orbit · Planetary MotherShip Perimeter",
                    BriefingPt = "A Nave-Mãe Planetária está sob ataque de uma frota mista Arconte (Caças Foice do Vazio, Lanças-Relâmpago, Couraçados de Cerco e um Leviatã Batedor)! Proteja os escudos e o casco da Nave-Mãe enquanto ela contra-ataca — abata pessoalmente 10 naves inimigas para vencer e atracar na Nave-Mãe!",
                    BriefingEn = "The Planetary MotherShip is under assault by a mixed Archon raiding fleet (Void Scythes, Lightning Lances, Siege Dreadnoughts and a Scout Leviathan)! Protect the MotherShip's shields and hull as it returns fire — personally destroy 10 hostile ships to win and dock at the MotherShip!",
                    OpeningRadioSpeaker = "PONTE DA NAVE-MÃE ANU",
                    OpeningRadioPt = "Alerta geral! Caças, Lanças-Relâmpago, Dreadnoughts e um Leviatã Arconte atacando nosso casco! Proteja os escudos — abata 10 naves hostis!",
                    OpeningRadioEn = "Red alert! Fighters, Lightning Lances, Dreadnoughts and an Archon Leviathan striking our hull! Hold the shields — destroy 10 hostile ships!",
                    VictoryRadioPt = "Batalha vencida! Perímetro seguro — iniciando aproximação e atracagem na Nave-Mãe Planetária!",
                    VictoryRadioEn = "Battle won! Perimeter clear — initiating final approach and docking with the Planetary MotherShip!",
                    RequiredPreviousActId = "",
                    RecommendedFleetSize = 2,
                    RecommendedFleetPower = 1000,
                    ArenaThemeHex = "#38E0FF",
                    ProtectMothershipObjective = true,
                    RequiredPlayerKills = 10,
                    MothershipMaxHp = 5000f,
                    MothershipMaxShield = 2000f,
                    InitialAlliedTeam = new List<CosmicStoryShipEntry>
                    {
                        new CosmicStoryShipEntry { ShipCatalogId = "ship_anu_solar_interceptor", Count = 1, StatScale = 0.72f },
                        new CosmicStoryShipEntry { ShipCatalogId = "ship_anu_astrolabe_frigate", Count = 1, StatScale = 0.65f }
                    },
                    Waves = new List<CosmicStoryWaveSpec>
                    {
                        new CosmicStoryWaveSpec
                        {
                            WaveIndex = 1,
                            RadioWarningPt = "FROTA MISTA ARCONTE ATACANDO A NAVE-MÃE — Abata 10 naves inimigas!",
                            RadioWarningEn = "MIXED ARCHON FLEET ATTACKING MOTHERSHIP — Destroy 10 hostile ships!",
                            HostileShips = new List<CosmicStoryShipEntry>
                            {
                                new CosmicStoryShipEntry { ShipCatalogId = "ship_archon_void_scythe", Count = 4, StatScale = 0.85f },
                                new CosmicStoryShipEntry { ShipCatalogId = "ship_archon_lightning_lance", Count = 3, StatScale = 0.45f },
                                new CosmicStoryShipEntry { ShipCatalogId = "ship_archon_siege_dreadnought", Count = 2, StatScale = 0.28f },
                                new CosmicStoryShipEntry { ShipCatalogId = "ship_archon_singularity_leviathan", Count = 1, StatScale = 0.30f }
                            }
                        }
                    },
                    RewardSovereigns = 1400,
                    RewardMetals = 48,
                    RewardMinerals = 34,
                    RewardOrganic = 18,
                    RewardCrystalDust = 45,
                    UnlockedShipCatalogIds = new List<string> { "ship_anu_astrolabe_frigate", "ship_archon_void_scythe" }
                },

                // ==================== ATO II ====================
                new CosmicStoryActDefinition
                {
                    ActId = Act2Id,
                    ActNumber = 2,
                    CodeLabel = "ATO II",
                    TitlePt = "O Bloqueio da Catedral Relâmpago",
                    TitleEn = "Blockade of the Lightning Cathedral",
                    SectorNamePt = "Corredor de Vael-Mora · Órbita Exterior",
                    SectorNameEn = "Vael-Mora Corridor · Outer Orbit",
                    BriefingPt = "A Divisão Tesla Arconte selou a rota comercial com destróieres Lança-Relâmpago escoltados por um Dreadnought de Cerco. Traga naves de Artilharia e Suporte!",
                    BriefingEn = "The Archon Tesla Division sealed the trade route with Lightning Lances escorted by a Siege Dreadnought. Bring Artillery and Support ships!",
                    OpeningRadioSpeaker = "AURELIA SOLIS · COMANDO",
                    OpeningRadioPt = "A Divisão Tesla ergueu um bloqueio total. Concentrem fogo com [F1] na Capitânia Catedral assim que os escudos caírem!",
                    OpeningRadioEn = "The Tesla Division raised a total blockade. Focus fire [F1] on the Cathedral Flagship once its shields drop!",
                    VictoryRadioPt = "Bloqueio pulverizado! Liberamos os projetos do Destróier Lança-Trilho Hélios e da Lança-Relâmpago Catedral!",
                    VictoryRadioEn = "Blockade shattered! Helios Railgun Destroyer and Cathedral Lightning Lance schematics unlocked!",
                    RequiredPreviousActId = Act1Id,
                    RecommendedFleetSize = 4,
                    RecommendedFleetPower = 2600,
                    ArenaThemeHex = "#68C4FF",
                    InitialAlliedTeam = new List<CosmicStoryShipEntry>
                    {
                        new CosmicStoryShipEntry { ShipCatalogId = "ship_anu_solar_interceptor", Count = 2, StatScale = 1.05f },
                        new CosmicStoryShipEntry { ShipCatalogId = "ship_anu_astrolabe_frigate", Count = 1, StatScale = 1.10f },
                        new CosmicStoryShipEntry { ShipCatalogId = "ship_anu_railgun_destroyer", Count = 1, StatScale = 1.05f }
                    },
                    Waves = new List<CosmicStoryWaveSpec>
                    {
                        new CosmicStoryWaveSpec
                        {
                            WaveIndex = 1,
                            RadioWarningPt = "ONDA 1/2 — Divisão de Caças & Lanças-Relâmpago avançando!",
                            RadioWarningEn = "WAVE 1/2 — Fighter & Lightning Lance Division advancing!",
                            HostileShips = new List<CosmicStoryShipEntry>
                            {
                                new CosmicStoryShipEntry { ShipCatalogId = "ship_archon_void_scythe", Count = 4, StatScale = 1.05f },
                                new CosmicStoryShipEntry { ShipCatalogId = "ship_archon_lightning_lance", Count = 2, StatScale = 1.10f }
                            }
                        },
                        new CosmicStoryWaveSpec
                        {
                            WaveIndex = 2,
                            RadioWarningPt = "ONDA 2/2 — ALERTA DE CAPITÂNIA: Dreadnought de Cerco Catedral emergiu da dobra!",
                            RadioWarningEn = "WAVE 2/2 — FLAGSHIP ALERT: Cathedral Siege Dreadnought emerged from warp!",
                            HostileShips = new List<CosmicStoryShipEntry>
                            {
                                new CosmicStoryShipEntry { ShipCatalogId = "ship_archon_void_scythe", Count = 3, StatScale = 1.10f },
                                new CosmicStoryShipEntry { ShipCatalogId = "ship_archon_lightning_lance", Count = 2, StatScale = 1.15f },
                                new CosmicStoryShipEntry { ShipCatalogId = "ship_archon_siege_dreadnought", Count = 1, StatScale = 1.35f, IsBoss = true, BossTitlePt = "DREADNOUGHT INQUISIDOR · MALAKOR", BossTitleEn = "INQUISITOR DREADNOUGHT · MALAKOR" }
                            }
                        }
                    },
                    RewardSovereigns = 2200,
                    RewardMetals = 74,
                    RewardMinerals = 56,
                    RewardOrganic = 28,
                    RewardCrystalDust = 70,
                    UnlockedShipCatalogIds = new List<string> { "ship_anu_railgun_destroyer", "ship_archon_lightning_lance" }
                },

                // ==================== ATO III ====================
                new CosmicStoryActDefinition
                {
                    ActId = Act3Id,
                    ActNumber = 3,
                    CodeLabel = "ATO III",
                    TitlePt = "Assalto a Aetherion",
                    TitleEn = "Assault on Aetherion",
                    SectorNamePt = "Nebulosa de Aetherion · Fronteira Cristalina",
                    SectorNameEn = "Aetherion Nebula · Crystalline Frontier",
                    BriefingPt = "Dois Dreadnoughts de Cerco Catedral bombardeiam as docas cristalinas de Aetherion! Lidere uma força-tarefa combinada de Cruzadores de Mísseis e Railguns em batalha de times!",
                    BriefingEn = "Two Cathedral Siege Dreadnoughts are bombarding Aetherion's crystal docks! Lead a combined task force of Missile Cruisers and Railguns in team battle!",
                    OpeningRadioSpeaker = "ALMIRANTE KAEL · FROTA ANU",
                    OpeningRadioPt = "Os canhões duplos Arconte estão demolindo Aetherion! Todos os esquadrões: abram fogo livre [F3] e derrubem os dois Dreadnoughts!",
                    OpeningRadioEn = "Archon twin cannons are tearing Aetherion apart! All squadrons: free fire [F3] and bring down both Dreadnoughts!",
                    VictoryRadioPt = "Aetherion salva! Os estaleiros liberaram o Cruzador Tempestade de Órion e o Dreadnought de Cerco Catedral!",
                    VictoryRadioEn = "Aetherion saved! Shipyards unlocked the Orion Storm Missile Cruiser and Cathedral Siege Dreadnought!",
                    RequiredPreviousActId = Act2Id,
                    RecommendedFleetSize = 6,
                    RecommendedFleetPower = 4400,
                    ArenaThemeHex = "#FFB642",
                    InitialAlliedTeam = new List<CosmicStoryShipEntry>
                    {
                        new CosmicStoryShipEntry { ShipCatalogId = "ship_anu_solar_interceptor", Count = 2, StatScale = 1.15f },
                        new CosmicStoryShipEntry { ShipCatalogId = "ship_anu_astrolabe_frigate", Count = 1, StatScale = 1.15f },
                        new CosmicStoryShipEntry { ShipCatalogId = "ship_anu_missile_cruiser", Count = 2, StatScale = 1.15f }
                    },
                    Waves = new List<CosmicStoryWaveSpec>
                    {
                        new CosmicStoryWaveSpec
                        {
                            WaveIndex = 1,
                            RadioWarningPt = "ONDA 1/2 — Armada de Vanguarda Arconte bloqueando a aproximação!",
                            RadioWarningEn = "WAVE 1/2 — Archon Vanguard Armada blocking the approach!",
                            HostileShips = new List<CosmicStoryShipEntry>
                            {
                                new CosmicStoryShipEntry { ShipCatalogId = "ship_archon_void_scythe", Count = 5, StatScale = 1.15f },
                                new CosmicStoryShipEntry { ShipCatalogId = "ship_archon_lightning_lance", Count = 3, StatScale = 1.20f }
                            }
                        },
                        new CosmicStoryWaveSpec
                        {
                            WaveIndex = 2,
                            RadioWarningPt = "ONDA 2/2 — DUPLO DREADNOUGHT DE CERCO EM FORMAÇÃO CATEDRAL!",
                            RadioWarningEn = "WAVE 2/2 — TWIN SIEGE DREADNOUGHTS IN CATHEDRAL FORMATION!",
                            AlliedReinforcements = new List<CosmicStoryShipEntry>
                            {
                                new CosmicStoryShipEntry { ShipCatalogId = "ship_anu_railgun_destroyer", Count = 2, StatScale = 1.15f }
                            },
                            HostileShips = new List<CosmicStoryShipEntry>
                            {
                                new CosmicStoryShipEntry { ShipCatalogId = "ship_archon_void_scythe", Count = 4, StatScale = 1.20f },
                                new CosmicStoryShipEntry { ShipCatalogId = "ship_archon_siege_dreadnought", Count = 2, StatScale = 1.45f, IsBoss = true, BossTitlePt = "GÊMEOS DE CERCO · VEX & KHORN", BossTitleEn = "SIEGE TWINS · VEX & KHORN" }
                            }
                        }
                    },
                    RewardSovereigns = 3400,
                    RewardMetals = 110,
                    RewardMinerals = 88,
                    RewardOrganic = 46,
                    RewardCrystalDust = 110,
                    UnlockedShipCatalogIds = new List<string> { "ship_anu_missile_cruiser", "ship_archon_siege_dreadnought" }
                },

                // ==================== ATO IV ====================
                new CosmicStoryActDefinition
                {
                    ActId = Act4Id,
                    ActNumber = 4,
                    CodeLabel = "ATO IV",
                    TitlePt = "O Horizonte do Leviatã",
                    TitleEn = "Horizon of the Leviathan",
                    SectorNamePt = "Fenda de Gargantua-ANU · Espaço Profundo",
                    SectorNameEn = "Gargantua-ANU Rift · Deep Space",
                    BriefingPt = "O temido Leviatã da Singularidade abriu um buraco negro artificial devorando comboios estelares. Um Cruzador de Batalha Ziggurat lutará ao lado da sua frota neste duelo de titãs!",
                    BriefingEn = "The dreaded Singularity Leviathan opened an artificial black hole devouring star convoys. A Ziggurat Battlecruiser joins your fleet for this clash of titans!",
                    OpeningRadioSpeaker = "COMANDANTE AELIRA · ZIGGURAT",
                    OpeningRadioPt = "A leitura gravitacional saiu da escala! Mantenham a Cúpula de Escolta [F2] quando o vórtice abrir e contra-ataquem com tudo!",
                    OpeningRadioEn = "Gravity readings off the charts! Hold Escort Dome [F2] when the vortex opens and counter-attack with everything!",
                    VictoryRadioPt = "O Leviatã colapsou! Projetos do Cruzador de Batalha Ziggurat e do Leviatã da Singularidade decodificados!",
                    VictoryRadioEn = "The Leviathan collapsed! Ziggurat Battlecruiser and Singularity Leviathan schematics decoded!",
                    RequiredPreviousActId = Act3Id,
                    RecommendedFleetSize = 8,
                    RecommendedFleetPower = 7200,
                    ArenaThemeHex = "#D84CFF",
                    InitialAlliedTeam = new List<CosmicStoryShipEntry>
                    {
                        new CosmicStoryShipEntry { ShipCatalogId = "ship_anu_solar_interceptor", Count = 3, StatScale = 1.25f },
                        new CosmicStoryShipEntry { ShipCatalogId = "ship_anu_astrolabe_frigate", Count = 2, StatScale = 1.25f },
                        new CosmicStoryShipEntry { ShipCatalogId = "ship_anu_ziggurat_battlecruiser", Count = 1, StatScale = 1.35f }
                    },
                    Waves = new List<CosmicStoryWaveSpec>
                    {
                        new CosmicStoryWaveSpec
                        {
                            WaveIndex = 1,
                            RadioWarningPt = "ONDA 1/2 — Guarda Abissal protegendo o Horizonte de Eventos!",
                            RadioWarningEn = "WAVE 1/2 — Abyssal Guard protecting the Event Horizon!",
                            HostileShips = new List<CosmicStoryShipEntry>
                            {
                                new CosmicStoryShipEntry { ShipCatalogId = "ship_archon_void_scythe", Count = 5, StatScale = 1.25f },
                                new CosmicStoryShipEntry { ShipCatalogId = "ship_archon_lightning_lance", Count = 3, StatScale = 1.25f },
                                new CosmicStoryShipEntry { ShipCatalogId = "ship_archon_siege_dreadnought", Count = 1, StatScale = 1.35f }
                            }
                        },
                        new CosmicStoryWaveSpec
                        {
                            WaveIndex = 2,
                            RadioWarningPt = "ONDA 2/2 — BOSS CÓSMICO: LEVIATÃ DA SINGULARIDADE ROMPEU O ESPAÇO-TEMPO!",
                            RadioWarningEn = "WAVE 2/2 — COSMIC BOSS: SINGULARITY LEVIATHAN TORE SPACETIME!",
                            AlliedReinforcements = new List<CosmicStoryShipEntry>
                            {
                                new CosmicStoryShipEntry { ShipCatalogId = "ship_anu_missile_cruiser", Count = 2, StatScale = 1.25f }
                            },
                            HostileShips = new List<CosmicStoryShipEntry>
                            {
                                new CosmicStoryShipEntry { ShipCatalogId = "ship_archon_void_scythe", Count = 4, StatScale = 1.25f },
                                new CosmicStoryShipEntry { ShipCatalogId = "ship_archon_singularity_leviathan", Count = 1, StatScale = 1.75f, IsBoss = true, BossTitlePt = "LEVIATÃ DA SINGULARIDADE · VORAX", BossTitleEn = "SINGULARITY LEVIATHAN · VORAX" }
                            }
                        }
                    },
                    RewardSovereigns = 5200,
                    RewardMetals = 165,
                    RewardMinerals = 135,
                    RewardOrganic = 72,
                    RewardCrystalDust = 165,
                    UnlockedShipCatalogIds = new List<string> { "ship_anu_ziggurat_battlecruiser", "ship_archon_singularity_leviathan" }
                },

                // ==================== ATO V ====================
                new CosmicStoryActDefinition
                {
                    ActId = Act5Id,
                    ActNumber = 5,
                    CodeLabel = "ATO V",
                    TitlePt = "Defesa da Arca Planetária",
                    TitleEn = "Defense of the Planetary Ark",
                    SectorNamePt = "Órbita de Áurea-Nexo · Santuário ANU",
                    SectorNameEn = "Aurea-Nexo Orbit · ANU Sanctuary",
                    BriefingPt = "Três ondas maciças da Armada Arconte convergem sobre a Arca Planetária ANU! Batalha de Times em escala colossal: coordene sua frota do Hangar com a Arca para resistir ao cerco total!",
                    BriefingEn = "Three massive Archon Armada waves converge on the ANU Planetary Ark! Colossal team battle: coordinate your Hangar fleet with the Ark to withstand total siege!",
                    OpeningRadioSpeaker = "CONCLAVE DE ÁUREA-NEXO",
                    OpeningRadioPt = "A Arca Planetária está sob cerco de 3 frotas Arconte! Todas as naves do seu Hangar receberam autorização de decolagem imediata!",
                    OpeningRadioEn = "The Planetary Ark is besieged by 3 Archon fleets! All ships in your Hangar are cleared for immediate scramble!",
                    VictoryRadioPt = "A Arca sobreviveu intacta! O Conclave concede a você os planos supremos da ARCA PLANETÁRIA ANU!",
                    VictoryRadioEn = "The Ark stands unbroken! The Conclave grants you supreme blueprints for the ANU PLANETARY ARK!",
                    RequiredPreviousActId = Act4Id,
                    RecommendedFleetSize = 10,
                    RecommendedFleetPower = 11000,
                    ArenaThemeHex = "#FFD858",
                    InitialAlliedTeam = new List<CosmicStoryShipEntry>
                    {
                        new CosmicStoryShipEntry { ShipCatalogId = "ship_anu_ark_planetary", Count = 1, StatScale = 1.60f },
                        new CosmicStoryShipEntry { ShipCatalogId = "ship_anu_ziggurat_battlecruiser", Count = 1, StatScale = 1.35f },
                        new CosmicStoryShipEntry { ShipCatalogId = "ship_anu_astrolabe_frigate", Count = 2, StatScale = 1.30f },
                        new CosmicStoryShipEntry { ShipCatalogId = "ship_anu_solar_interceptor", Count = 4, StatScale = 1.25f }
                    },
                    Waves = new List<CosmicStoryWaveSpec>
                    {
                        new CosmicStoryWaveSpec
                        {
                            WaveIndex = 1,
                            RadioWarningPt = "ONDA 1/3 — Enxame de Foices & Lanças-Relâmpago atacando os hangares!",
                            RadioWarningEn = "WAVE 1/3 — Scythe & Lightning Lance swarm striking the hangars!",
                            HostileShips = new List<CosmicStoryShipEntry>
                            {
                                new CosmicStoryShipEntry { ShipCatalogId = "ship_archon_void_scythe", Count = 6, StatScale = 1.30f },
                                new CosmicStoryShipEntry { ShipCatalogId = "ship_archon_lightning_lance", Count = 3, StatScale = 1.35f }
                            }
                        },
                        new CosmicStoryWaveSpec
                        {
                            WaveIndex = 2,
                            RadioWarningPt = "ONDA 2/3 — Baterias de Cerco Catedral avançando pelo eixo central!",
                            RadioWarningEn = "WAVE 2/3 — Cathedral Siege Batteries advancing down the center!",
                            AlliedReinforcements = new List<CosmicStoryShipEntry>
                            {
                                new CosmicStoryShipEntry { ShipCatalogId = "ship_anu_railgun_destroyer", Count = 2, StatScale = 1.35f },
                                new CosmicStoryShipEntry { ShipCatalogId = "ship_anu_missile_cruiser", Count = 2, StatScale = 1.35f }
                            },
                            HostileShips = new List<CosmicStoryShipEntry>
                            {
                                new CosmicStoryShipEntry { ShipCatalogId = "ship_archon_siege_dreadnought", Count = 2, StatScale = 1.50f },
                                new CosmicStoryShipEntry { ShipCatalogId = "ship_archon_lightning_lance", Count = 3, StatScale = 1.35f }
                            }
                        },
                        new CosmicStoryWaveSpec
                        {
                            WaveIndex = 3,
                            RadioWarningPt = "ONDA 3/3 — DUPLO LEVIATÃ DA SINGULARIDADE EM ASSALTO FINAL!",
                            RadioWarningEn = "WAVE 3/3 — TWIN SINGULARITY LEVIATHANS IN FINAL ASSAULT!",
                            HostileShips = new List<CosmicStoryShipEntry>
                            {
                                new CosmicStoryShipEntry { ShipCatalogId = "ship_archon_void_scythe", Count = 4, StatScale = 1.35f },
                                new CosmicStoryShipEntry { ShipCatalogId = "ship_archon_singularity_leviathan", Count = 2, StatScale = 1.70f, IsBoss = true, BossTitlePt = "ARCO-LEVIATÃS · ALFA & ÔMEGA", BossTitleEn = "ARCH-LEVIATHANS · ALPHA & OMEGA" }
                            }
                        }
                    },
                    RewardSovereigns = 8200,
                    RewardMetals = 240,
                    RewardMinerals = 195,
                    RewardOrganic = 110,
                    RewardCrystalDust = 260,
                    UnlockedShipCatalogIds = new List<string> { "ship_anu_ark_planetary" },
                    CompletionTitlePt = "Guardião da Arca Planetária"
                },

                // ==================== ATO VI (FINAL ÉPICO!) ====================
                new CosmicStoryActDefinition
                {
                    ActId = Act6Id,
                    ActNumber = 6,
                    CodeLabel = "ATO VI",
                    TitlePt = "Crepúsculo do Devorador de Mundos",
                    TitleEn = "Twilight of the World-Eater",
                    SectorNamePt = "Trono do Abismo · Sistema Hélios-Ômega",
                    SectorNameEn = "Abyssal Throne · Helios-Omega System",
                    BriefingPt = "A batalha final pelo destino da galáxia! Toda a sua Frota de Batalha do Hangar + a Grande Armada Unificada ANU enfrentam o colossal DEVORADOR DE MUNDOS ARCONTE e sua guarda imperial em 3 ondas épicas!",
                    BriefingEn = "The final battle for the fate of the galaxy! Your entire Hangar Battle Fleet + the Unified ANU Grand Armada face the colossal ARCHON WORLD-EATER and its imperial guard across 3 epic waves!",
                    OpeningRadioSpeaker = "ARCA PLANETÁRIA · ALIANÇA UNIFICADA",
                    OpeningRadioPt = "Todas as frotas da galáxia responderam ao seu chamado, Comandante! O Devorador de Mundos desperta — avancem como uma única tempestade dourada!",
                    OpeningRadioEn = "Every fleet in the galaxy answered your call, Commander! The World-Eater awakens — charge as one golden storm!",
                    VictoryRadioPt = "O DEVORADOR DE MUNDOS FOI DESTRUÍDO! A galáxia celebra seu nome — e os segredos da Fortaleza Planetária agora pertencem ao seu Hangar!",
                    VictoryRadioEn = "THE WORLD-EATER IS DESTROYED! The galaxy hails your name — and the Planetary Fortress blueprints now belong to your Hangar!",
                    RequiredPreviousActId = Act5Id,
                    RecommendedFleetSize = 14,
                    RecommendedFleetPower = 18000,
                    ArenaThemeHex = "#FF3068",
                    InitialAlliedTeam = new List<CosmicStoryShipEntry>
                    {
                        new CosmicStoryShipEntry { ShipCatalogId = "ship_anu_ark_planetary", Count = 1, StatScale = 1.80f },
                        new CosmicStoryShipEntry { ShipCatalogId = "ship_anu_ziggurat_battlecruiser", Count = 2, StatScale = 1.45f },
                        new CosmicStoryShipEntry { ShipCatalogId = "ship_anu_missile_cruiser", Count = 2, StatScale = 1.40f },
                        new CosmicStoryShipEntry { ShipCatalogId = "ship_anu_railgun_destroyer", Count = 2, StatScale = 1.40f },
                        new CosmicStoryShipEntry { ShipCatalogId = "ship_anu_astrolabe_frigate", Count = 2, StatScale = 1.40f },
                        new CosmicStoryShipEntry { ShipCatalogId = "ship_anu_solar_interceptor", Count = 4, StatScale = 1.35f }
                    },
                    Waves = new List<CosmicStoryWaveSpec>
                    {
                        new CosmicStoryWaveSpec
                        {
                            WaveIndex = 1,
                            RadioWarningPt = "ONDA 1/3 — A Cortina de Ferro Arconte tenta impedir a aproximação!",
                            RadioWarningEn = "WAVE 1/3 — The Archon Iron Curtain attempts to halt our advance!",
                            HostileShips = new List<CosmicStoryShipEntry>
                            {
                                new CosmicStoryShipEntry { ShipCatalogId = "ship_archon_void_scythe", Count = 6, StatScale = 1.40f },
                                new CosmicStoryShipEntry { ShipCatalogId = "ship_archon_lightning_lance", Count = 4, StatScale = 1.45f },
                                new CosmicStoryShipEntry { ShipCatalogId = "ship_archon_siege_dreadnought", Count = 2, StatScale = 1.55f }
                            }
                        },
                        new CosmicStoryWaveSpec
                        {
                            WaveIndex = 2,
                            RadioWarningPt = "ONDA 2/3 — Guarda Imperial do Abismo: Leviatãs e Dreadnoughts em ataque total!",
                            RadioWarningEn = "WAVE 2/3 — Abyssal Imperial Guard: Leviathans & Dreadnoughts in full assault!",
                            AlliedReinforcements = new List<CosmicStoryShipEntry>
                            {
                                new CosmicStoryShipEntry { ShipCatalogId = "ship_anu_solar_interceptor", Count = 4, StatScale = 1.40f },
                                new CosmicStoryShipEntry { ShipCatalogId = "ship_anu_ziggurat_battlecruiser", Count = 1, StatScale = 1.50f }
                            },
                            HostileShips = new List<CosmicStoryShipEntry>
                            {
                                new CosmicStoryShipEntry { ShipCatalogId = "ship_archon_void_scythe", Count = 5, StatScale = 1.45f },
                                new CosmicStoryShipEntry { ShipCatalogId = "ship_archon_singularity_leviathan", Count = 2, StatScale = 1.75f },
                                new CosmicStoryShipEntry { ShipCatalogId = "ship_archon_siege_dreadnought", Count = 2, StatScale = 1.60f }
                            }
                        },
                        new CosmicStoryWaveSpec
                        {
                            WaveIndex = 3,
                            RadioWarningPt = "ONDA FINAL 3/3 — ALERTA ÔMEGA: O DEVORADOR DE MUNDOS ARCONTE ENTROU EM COMBATE!",
                            RadioWarningEn = "FINAL WAVE 3/3 — OMEGA ALERT: THE ARCHON WORLD-EATER HAS ENTERED BATTLE!",
                            HostileShips = new List<CosmicStoryShipEntry>
                            {
                                new CosmicStoryShipEntry { ShipCatalogId = "ship_archon_void_scythe", Count = 6, StatScale = 1.45f },
                                new CosmicStoryShipEntry { ShipCatalogId = "ship_archon_lightning_lance", Count = 2, StatScale = 1.50f },
                                new CosmicStoryShipEntry { ShipCatalogId = "ship_archon_world_eater", Count = 1, StatScale = 2.60f, IsBoss = true, BossTitlePt = "FORTALEZA PLANETÁRIA · DEVORADOR DE MUNDOS", BossTitleEn = "PLANETARY FORTRESS · WORLD-EATER" }
                            }
                        }
                    },
                    RewardSovereigns = 15000,
                    RewardMetals = 420,
                    RewardMinerals = 340,
                    RewardOrganic = 200,
                    RewardCrystalDust = 500,
                    UnlockedShipCatalogIds = new List<string> { "ship_archon_world_eater" },
                    CompletionTitlePt = "Marechal Supremo do Cosmos"
                }
            };
        }

        private static Dictionary<string, CosmicStoryActDefinition> BuildIndex(List<CosmicStoryActDefinition> acts)
        {
            var dict = new Dictionary<string, CosmicStoryActDefinition>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < acts.Count; i++)
                dict[acts[i].ActId] = acts[i];
            return dict;
        }
    }
}
