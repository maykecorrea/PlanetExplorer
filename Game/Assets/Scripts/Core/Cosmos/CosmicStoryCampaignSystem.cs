using System;
using System.Collections.Generic;
using PlanetDiscover.Core;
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
        public int ActNumber; // 1..10
        public string CodeLabel; // "ATO I" .. "ATO X"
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
        public string CompletionTitleEn;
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
    /// 6 Atos clássicos + 4 Atos estendidos (I–X) de Batalhas de Times (Time Aliança ANU [Jogador + Frota Construída no Hangar + Reforços NPC]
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
        public const string Act7Id = "cosmic_act_07_debris_rift_ambush";
        public const string Act8Id = "cosmic_act_08_eclipse_fleet_clash";
        public const string Act9Id = "cosmic_act_09_omega_storm_convoy";
        public const string Act10Id = "cosmic_act_10_anu_core_convergence";

        private static readonly List<CosmicStoryActDefinition> Acts = BuildActs();
        private static readonly List<CosmicStoryActDefinition> ExtendedActs = BuildExtendedActs();
        private static readonly Dictionary<string, CosmicStoryActDefinition> ById = BuildCombinedIndex(Acts, ExtendedActs);

        public static IReadOnlyList<CosmicStoryActDefinition> GetAllActs() => Acts;
        public static IReadOnlyList<CosmicStoryActDefinition> GetExtendedActs() => ExtendedActs;

        public static IReadOnlyList<CosmicStoryActDefinition> GetAllActsWithExtended()
        {
            var combined = new List<CosmicStoryActDefinition>(Acts.Count + ExtendedActs.Count);
            combined.AddRange(Acts);
            combined.AddRange(ExtendedActs);
            return combined;
        }

        public static CosmicStoryActDefinition GetAct(string actId)
        {
            if (string.IsNullOrWhiteSpace(actId)) return null;
            return ById.TryGetValue(actId.Trim(), out var act) ? act : null;
        }

        public static bool TryGetAct(string actId, out CosmicStoryActDefinition act)
        {
            act = GetAct(actId);
            return act != null;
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

        private static string PickLang(GameLanguage lang, string br, string pt, string en, string fr, string al, string ch, string ar)
        {
            switch (lang)
            {
                case GameLanguage.PT: return pt;
                case GameLanguage.EN: return en;
                case GameLanguage.FR: return fr;
                case GameLanguage.AL: return al;
                case GameLanguage.CH: return ch;
                case GameLanguage.AR: return ar;
                default: return br;
            }
        }

        public static string GetActTitle(CosmicStoryActDefinition act, GameLanguage lang)
        {
            if (act == null) return "";
            return LocalizationCatalog.T(act.TitlePt, act.TitleEn, lang);
        }

        public static string GetActTitle(string actId, GameLanguage lang)
        {
            return GetActTitle(GetAct(actId), lang);
        }

        public static string GetActSectorName(CosmicStoryActDefinition act, GameLanguage lang)
        {
            if (act == null) return "";
            return LocalizationCatalog.T(act.SectorNamePt, act.SectorNameEn, lang);
        }

        public static string GetActCodeLabel(CosmicStoryActDefinition act, GameLanguage lang)
        {
            if (act == null) return "";
            string roman = ToRoman(act.ActNumber);
            return PickLang(lang,
                $"ATO {roman}",
                $"ATO {roman}",
                $"ACT {roman}",
                $"ACTE {roman}",
                $"AKT {roman}",
                $"第{act.ActNumber}幕",
                $"الفصل {roman}");
        }

        public static string GetCompletionTitle(CosmicStoryActDefinition act, GameLanguage lang)
        {
            if (act == null || string.IsNullOrEmpty(act.CompletionTitlePt)) return "";
            return ResolveSupremeTitleLocalized(act.CompletionTitlePt, act.CompletionTitleEn, lang);
        }

        public static string GetEarnedSupremeTitle(CosmicStoryCampaignProgressState progress, GameLanguage lang)
        {
            if (progress == null || string.IsNullOrEmpty(progress.EarnedSupremeTitlePt)) return "";
            return ResolveSupremeTitleLocalized(progress.EarnedSupremeTitlePt, null, lang);
        }

        private static string ResolveSupremeTitleLocalized(string ptTitle, string enTitle, GameLanguage lang)
        {
            if (string.IsNullOrEmpty(ptTitle)) return "";
            if (string.Equals(ptTitle, "Guardião da Arca Planetária", StringComparison.OrdinalIgnoreCase))
            {
                return PickLang(lang,
                    "Guardião da Arca Planetária",
                    "Guardião da Arca Planetária",
                    "Guardian of the Planetary Ark",
                    "Gardien de l'Arche Planétaire",
                    "Wächter der Planetenarche",
                    "行星方舟守护者",
                    "حارس الفلك الكوكبي");
            }
            if (string.Equals(ptTitle, "Marechal Supremo do Cosmos", StringComparison.OrdinalIgnoreCase))
            {
                return PickLang(lang,
                    "Marechal Supremo do Cosmos",
                    "Marechal Supremo do Cosmos",
                    "Supreme Marshal of the Cosmos",
                    "Maréchal Suprême du Cosmos",
                    "Oberster Marschall des Kosmos",
                    "宇宙最高元帅",
                    "المارشال الأعلى للكون");
            }
            if (string.Equals(ptTitle, "Libertador da Borboleta Cósmica", StringComparison.OrdinalIgnoreCase))
            {
                return PickLang(lang,
                    "Libertador da Borboleta Cósmica",
                    "Libertador da Borboleta Cósmica",
                    "Liberator of the Cosmic Butterfly",
                    "Libérateur du Papillon Cosmique",
                    "Befreier des Kosmischen Schmetterlings",
                    "宇宙之蝶解放者",
                    "محرر الفراشة الكونية");
            }
            string fallbackEn = !string.IsNullOrEmpty(enTitle) ? enTitle : ptTitle;
            return LocalizationCatalog.T(ptTitle, fallbackEn, lang);
        }

        public static string FormatCompletionSummary(
            CosmicStoryActDefinition act,
            bool firstClear,
            int sob,
            int met,
            int min,
            int org,
            List<string> unlockedIds,
            GameLanguage lang)
        {
            if (act == null) return "";
            string code = GetActCodeLabel(act, lang);
            string title = GetActTitle(act, lang);
            string shipUnlockText = "";
            if (unlockedIds != null && unlockedIds.Count > 0)
            {
                bool isPt = LocalizationCatalog.IsPortuguese(lang);
                var names = unlockedIds.ConvertAll(id =>
                {
                    var shipDef = PlayableShipCatalog.TryGetExact(id);
                    if (shipDef == null) return id ?? "";
                    return isPt ? shipDef.NamePt : LocalizationCatalog.T(shipDef.NamePt, shipDef.NameEn, lang);
                });
                string joined = string.Join(", ", names);
                shipUnlockText = PickLang(lang,
                    $" Projetos liberados no Estaleiro: {joined}!",
                    $" Projetos libertados no Estaleiro: {joined}!",
                    $" Shipyard blueprints unlocked: {joined}!",
                    $" Plans débloqués au Chantier Spatial : {joined} !",
                    $" Werft-Baupläne freigeschaltet: {joined}!",
                    $" 船坞蓝图已解锁：{joined}！",
                    $" مخططات الترسانة المفتوحة: {joined}!");
            }

            if (firstClear)
            {
                return PickLang(lang,
                    $"✦ VITÓRIA EM {code} — {title}! +{sob} SOB · +{met} Met · +{min} Min · +{org} Org.{shipUnlockText}",
                    $"✦ VITÓRIA EM {code} — {title}! +{sob} SOB · +{met} Met · +{min} Min · +{org} Org.{shipUnlockText}",
                    $"✦ VICTORY IN {code} — {title}! +{sob} SOB · +{met} Met · +{min} Min · +{org} Org.{shipUnlockText}",
                    $"✦ VICTOIRE DANS {code} — {title} ! +{sob} SOB · +{met} Met · +{min} Min · +{org} Org.{shipUnlockText}",
                    $"✦ SIEG IN {code} — {title}! +{sob} SOB · +{met} Met · +{min} Min · +{org} Org.{shipUnlockText}",
                    $"✦ {code} 胜利 — {title}！+{sob} 币 · +{met} 金属 · +{min} 矿物 · +{org} 有机物。{shipUnlockText}",
                    $"✦ انتصار في {code} — {title}! +{sob} عملة · +{met} معادن · +{min} خامات · +{org} عضوي.{shipUnlockText}");
            }
            return PickLang(lang,
                $"✦ REPLAY CONCLUÍDO EM {code} — {title} (recompensa de 1ª vitória já resgatada).{shipUnlockText}",
                $"✦ REPETIÇÃO CONCLUÍDA EM {code} — {title} (recompensa de 1ª vitória já reclamada).{shipUnlockText}",
                $"✦ REPLAY CLEARED IN {code} — {title} (first-clear reward already claimed).{shipUnlockText}",
                $"✦ REJEU TERMINÉ DANS {code} — {title} (récompense initiale déjà récupérée).{shipUnlockText}",
                $"✦ WIEDERHOLUNG ABGESCHLOSSEN IN {code} — {title} (Erstabschluss-Belohnung bereits erhalten).{shipUnlockText}",
                $"✦ {code} 重玩完成 — {title}（首通奖励已领取）。{shipUnlockText}",
                $"✦ اكتملت الإعادة في {code} — {title} (تم استلام مكافأة الفوز الأول مسبقا).{shipUnlockText}");
        }

        private static string ToRoman(int number)
        {
            switch (number)
            {
                case 1: return "I";
                case 2: return "II";
                case 3: return "III";
                case 4: return "IV";
                case 5: return "V";
                case 6: return "VI";
                case 7: return "VII";
                case 8: return "VIII";
                case 9: return "IX";
                case 10: return "X";
                default: return number.ToString();
            }
        }

        public static CosmicStoryCompletionResult CompleteAct(
            CosmicStoryCampaignProgressState progress,
            HangarFleetManager hangar,
            ResourceMineSystem resources,
            InventorySystem inv,
            string actId,
            int enemyShipsDestroyed,
            Action<int> addCrystalDust = null,
            bool devOverride = false)
        {
            GameLanguage lang = LocalizationCatalog.ActiveLanguage;
            var act = GetAct(actId);
            if (act == null || progress == null)
                return new CosmicStoryCompletionResult
                {
                    Ok = false,
                    SummaryMessage = PickLang(lang,
                        "Ato da campanha não encontrado.",
                        "Ato da campanha não encontrado.",
                        "Campaign act not found.",
                        "Acte de campagne introuvable.",
                        "Kampagnenakt nicht gefunden.",
                        "未找到战役幕。",
                        "لم يتم العثور على فصل الحملة.")
                };

            bool alreadyCompleted = progress.IsActCompleted(act.ActId);
            if (!alreadyCompleted && !IsActUnlocked(progress, act.ActId, devOverride))
            {
                string code = GetActCodeLabel(act, lang);
                return new CosmicStoryCompletionResult
                {
                    Ok = false,
                    ActId = act.ActId,
                    SummaryMessage = PickLang(lang,
                        $"Ato {act.CodeLabel} ainda bloqueado — conclua o ato anterior primeiro.",
                        $"Ato {act.CodeLabel} ainda bloqueado — conclua o ato anterior primeiro.",
                        $"{code} is still locked — complete the previous act first.",
                        $"{code} est encore verrouillé — terminez l'acte précédent d'abord.",
                        $"{code} ist noch gesperrt — schließe zuerst den vorherigen Akt ab.",
                        $"{code} 尚未解锁 — 请先完成上一幕。",
                        $"{code} لا يزال مغلقا — أكمل الفصل السابق أولا.")
                };
            }

            bool firstClear = !alreadyCompleted;
            progress.MarkActCompleted(act.ActId);
            progress.ActiveActId = "";
            if (firstClear)
            {
                progress.TotalCosmicBattlesWon++;
                progress.TotalEnemyShipsDestroyedInStory += Math.Max(0, enemyShipsDestroyed);
            }

            float rewardScale = firstClear ? 1.0f : 0.0f;
            int sob = (int)Math.Round(act.RewardSovereigns * rewardScale);
            int met = (int)Math.Round(act.RewardMetals * rewardScale);
            int min = (int)Math.Round(act.RewardMinerals * rewardScale);
            int org = (int)Math.Round(act.RewardOrganic * rewardScale);
            int dust = (int)Math.Round(act.RewardCrystalDust * rewardScale);

            if (inv != null && sob > 0) inv.Gold += sob;
            if (resources != null && (met > 0 || min > 0 || org > 0))
            {
                if (met > 0) resources.AddResource(PlanetResourceType.Metals, met, inv);
                if (min > 0) resources.AddResource(PlanetResourceType.Minerals, min, inv);
                if (org > 0) resources.AddResource(PlanetResourceType.OrganicMatter, org, inv);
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

            string summary = FormatCompletionSummary(act, firstClear, sob, met, min, org, unlockedNow, lang);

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
                SummaryMessage = summary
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
                    OpeningRadioSpeaker = "ANGELICA SOLIS · COMANDO",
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
                    CompletionTitlePt = "Guardião da Arca Planetária",
                    CompletionTitleEn = "Guardian of the Planetary Ark"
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
                    CompletionTitlePt = "Marechal Supremo do Cosmos",
                    CompletionTitleEn = "Supreme Marshal of the Cosmos"
                }
            };
        }

        private static List<CosmicStoryActDefinition> BuildExtendedActs()
        {
            return new List<CosmicStoryActDefinition>
            {
                // ==================== ATO VII (LIBERA FENDA DOS DESTROÇOS — CAP. VII) ====================
                new CosmicStoryActDefinition
                {
                    ActId = Act7Id,
                    ActNumber = 7,
                    CodeLabel = "ATO VII",
                    TitlePt = "Emboscada na Fenda dos Destroços",
                    TitleEn = "Ambush in the Debris Rift",
                    SectorNamePt = "Fenda dos Destroços · Cemitério Dimensional de ANU",
                    SectorNameEn = "Debris Rift · Dimensional Graveyard of ANU",
                    BriefingPt = "Um Cruzador Sombrio de Malakor fechou uma bolha dimensional sobre o cemitério de cascos antigos! Rompa o bloqueio orbital para alcançar Kieran Ashvale e iniciar o Capítulo VII.",
                    BriefingEn = "Malakor's Dark Cruiser sealed a dimensional bubble around the ancient hull graveyard! Break the orbital blockade to reach Kieran Ashvale and begin Chapter VII.",
                    OpeningRadioSpeaker = "KIERAN ASHVALE · CANAL ABERTO",
                    OpeningRadioPt = "Ótima hora para aparecer! Malakor decidiu economizar meu pagamento esmagando nós dois — derrubem essa escolta!",
                    OpeningRadioEn = "Great timing! Malakor decided to save my second half by crushing us both — break that escort!",
                    VictoryRadioPt = "Bolha estabilizada! Fenda dos Destroços revelada no Atlas Estelar!",
                    VictoryRadioEn = "Bubble stabilized! Debris Rift revealed on the Star Atlas!",
                    RequiredPreviousActId = Act6Id,
                    RecommendedFleetSize = 10,
                    RecommendedFleetPower = 19500,
                    ArenaThemeHex = "#9B6BFF",
                    InitialAlliedTeam = new List<CosmicStoryShipEntry>
                    {
                        new CosmicStoryShipEntry { ShipCatalogId = "ship_anu_ziggurat_battlecruiser", Count = 2, StatScale = 1.45f },
                        new CosmicStoryShipEntry { ShipCatalogId = "ship_anu_railgun_destroyer", Count = 2, StatScale = 1.45f },
                        new CosmicStoryShipEntry { ShipCatalogId = "ship_anu_solar_interceptor", Count = 4, StatScale = 1.40f }
                    },
                    Waves = new List<CosmicStoryWaveSpec>
                    {
                        new CosmicStoryWaveSpec
                        {
                            WaveIndex = 1,
                            RadioWarningPt = "ONDA 1/2 — Caçadores de Fenda cercando o rebocador civil de Vex!",
                            RadioWarningEn = "WAVE 1/2 — Rift Hunters closing around Vex's civilian tug!",
                            HostileShips = new List<CosmicStoryShipEntry>
                            {
                                new CosmicStoryShipEntry { ShipCatalogId = "ship_archon_void_scythe", Count = 6, StatScale = 1.45f },
                                new CosmicStoryShipEntry { ShipCatalogId = "ship_archon_lightning_lance", Count = 3, StatScale = 1.50f }
                            }
                        },
                        new CosmicStoryWaveSpec
                        {
                            WaveIndex = 2,
                            RadioWarningPt = "ONDA 2/2 — Cruzador Sombrio de Malakor bloqueando a saída!",
                            RadioWarningEn = "WAVE 2/2 — Malakor's Dark Cruiser blocking the exit!",
                            HostileShips = new List<CosmicStoryShipEntry>
                            {
                                new CosmicStoryShipEntry { ShipCatalogId = "ship_archon_siege_dreadnought", Count = 2, StatScale = 1.60f, IsBoss = true, BossTitlePt = "CRUZADOR SOMBRIO · FENDA", BossTitleEn = "DARK CRUISER · RIFT" },
                                new CosmicStoryShipEntry { ShipCatalogId = "ship_archon_void_scythe", Count = 4, StatScale = 1.50f }
                            }
                        }
                    },
                    RewardSovereigns = 6500,
                    RewardMetals = 210,
                    RewardMinerals = 175,
                    RewardOrganic = 95,
                    RewardCrystalDust = 220,
                    UnlockedShipCatalogIds = new List<string>()
                },

                // ==================== ATO VIII (LIBERA SANTUÁRIO DO ECLIPSE — CAP. VIII) ====================
                new CosmicStoryActDefinition
                {
                    ActId = Act8Id,
                    ActNumber = 8,
                    CodeLabel = "ATO VIII",
                    TitlePt = "Asas do Eclipse Perpétuo",
                    TitleEn = "Wings of the Perpetual Eclipse",
                    SectorNamePt = "Órbita do Santuário do Eclipse · Faixa do Crepúsculo",
                    SectorNameEn = "Eclipse Sanctuary Orbit · Twilight Band",
                    BriefingPt = "As duas alas da elite de Malakor — Solar e Abissal — patrulham a faixa imóvel do crepúsculo! Abra caminho até Selene & Noxian Vaelor e os Fragmentos 7A & 7B.",
                    BriefingEn = "Both wings of Malakor's elite — Solar and Abyssal — patrol the locked twilight band! Break through to reach Selene & Noxian Vaelor and Fragments 7A & 7B.",
                    OpeningRadioSpeaker = "SELENE & NOXIAN VAELOR",
                    OpeningRadioPt = "A frota bicéfala bloqueou o crepúsculo. Mantenham luz e sombra em equilíbrio — a entrada está logo à frente!",
                    OpeningRadioEn = "The twin-winged fleet locked the twilight. Keep light and shadow balanced — the sanctuary awaits!",
                    VictoryRadioPt = "Cinturão limpo! Santuário do Eclipse Perpétuo liberado no Atlas Estelar!",
                    VictoryRadioEn = "Belt cleared! Perpetual Eclipse Sanctuary unlocked on the Star Atlas!",
                    RequiredPreviousActId = Act7Id,
                    RecommendedFleetSize = 12,
                    RecommendedFleetPower = 22000,
                    ArenaThemeHex = "#76F0D8",
                    InitialAlliedTeam = new List<CosmicStoryShipEntry>
                    {
                        new CosmicStoryShipEntry { ShipCatalogId = "ship_anu_ark_planetary", Count = 1, StatScale = 1.65f },
                        new CosmicStoryShipEntry { ShipCatalogId = "ship_anu_ziggurat_battlecruiser", Count = 2, StatScale = 1.50f },
                        new CosmicStoryShipEntry { ShipCatalogId = "ship_anu_missile_cruiser", Count = 2, StatScale = 1.50f }
                    },
                    Waves = new List<CosmicStoryWaveSpec>
                    {
                        new CosmicStoryWaveSpec
                        {
                            WaveIndex = 1,
                            RadioWarningPt = "ONDA 1/2 — Ala Solar & Ala Abissal atacando em pinça!",
                            RadioWarningEn = "WAVE 1/2 — Solar & Abyssal wings striking in a pincer!",
                            HostileShips = new List<CosmicStoryShipEntry>
                            {
                                new CosmicStoryShipEntry { ShipCatalogId = "ship_archon_lightning_lance", Count = 4, StatScale = 1.55f },
                                new CosmicStoryShipEntry { ShipCatalogId = "ship_archon_void_scythe", Count = 6, StatScale = 1.55f }
                            }
                        },
                        new CosmicStoryWaveSpec
                        {
                            WaveIndex = 2,
                            RadioWarningPt = "ONDA 2/2 — Leviatã do Eclipse entrou na zona de penumbra!",
                            RadioWarningEn = "WAVE 2/2 — Eclipse Leviathan entered the penumbra zone!",
                            HostileShips = new List<CosmicStoryShipEntry>
                            {
                                new CosmicStoryShipEntry { ShipCatalogId = "ship_archon_singularity_leviathan", Count = 1, StatScale = 1.90f, IsBoss = true, BossTitlePt = "LEVIATÃ DO ECLIPSE", BossTitleEn = "ECLIPSE LEVIATHAN" },
                                new CosmicStoryShipEntry { ShipCatalogId = "ship_archon_siege_dreadnought", Count = 2, StatScale = 1.65f }
                            }
                        }
                    },
                    RewardSovereigns = 8800,
                    RewardMetals = 260,
                    RewardMinerals = 220,
                    RewardOrganic = 120,
                    RewardCrystalDust = 280,
                    UnlockedShipCatalogIds = new List<string>()
                },

                // ==================== ATO IX (LIBERA MAR DE NÉVOA ÔMEGA — CAP. IX) ====================
                new CosmicStoryActDefinition
                {
                    ActId = Act9Id,
                    ActNumber = 9,
                    CodeLabel = "ATO IX",
                    TitlePt = "Tempestade no Mar de Névoa Ômega",
                    TitleEn = "Storm in the Omega Mist Sea",
                    SectorNamePt = "Mar de Névoa Ômega · Rota dos 3 Cargueiros",
                    SectorNameEn = "Omega Mist Sea · Three-Freighter Lane",
                    BriefingPt = "Um Encouraçado Imperial de Malakor cerca 3 cargueiros civis com 180 refugiados sob tempestade iônica! Junte-se à fragata Maré-Sem-Mapa de Darian Locke!",
                    BriefingEn = "An Imperial Dreadnought traps 3 civilian freighters carrying 180 refugees inside the ionic storm! Join Darian Locke's Unmapped Tide frigate!",
                    OpeningRadioSpeaker = "DARIAN LOCKE · MARÉ-SEM-MAPA",
                    OpeningRadioPt = "Ao vento que ninguém comprou, capitão! Segurem o fogo longe dos três cargueiros civis!",
                    OpeningRadioEn = "To the wind nobody bought, captain! Draw their fire away from the three civilian freighters!",
                    VictoryRadioPt = "Comboio protegido! Mar de Névoa Ômega e o Sextante Vivo liberados!",
                    VictoryRadioEn = "Convoy safe! Omega Mist Sea and the Living Sextant unlocked!",
                    RequiredPreviousActId = Act8Id,
                    RecommendedFleetSize = 12,
                    RecommendedFleetPower = 24500,
                    ArenaThemeHex = "#4CC9FF",
                    ProtectMothershipObjective = true,
                    RequiredPlayerKills = 12,
                    MothershipMaxHp = 7500f,
                    MothershipMaxShield = 3000f,
                    InitialAlliedTeam = new List<CosmicStoryShipEntry>
                    {
                        new CosmicStoryShipEntry { ShipCatalogId = "ship_anu_ark_planetary", Count = 1, StatScale = 1.75f },
                        new CosmicStoryShipEntry { ShipCatalogId = "ship_anu_railgun_destroyer", Count = 3, StatScale = 1.60f },
                        new CosmicStoryShipEntry { ShipCatalogId = "ship_anu_astrolabe_frigate", Count = 2, StatScale = 1.60f }
                    },
                    Waves = new List<CosmicStoryWaveSpec>
                    {
                        new CosmicStoryWaveSpec
                        {
                            WaveIndex = 1,
                            RadioWarningPt = "ENCOURAÇADO IMPERIAL ATACANDO OS 3 CARGUEIROS — Abata 12 naves hostis!",
                            RadioWarningEn = "IMPERIAL DREADNOUGHT ASSAULTING THE 3 FREIGHTERS — Destroy 12 hostile ships!",
                            HostileShips = new List<CosmicStoryShipEntry>
                            {
                                new CosmicStoryShipEntry { ShipCatalogId = "ship_archon_void_scythe", Count = 6, StatScale = 1.55f },
                                new CosmicStoryShipEntry { ShipCatalogId = "ship_archon_lightning_lance", Count = 4, StatScale = 1.60f },
                                new CosmicStoryShipEntry { ShipCatalogId = "ship_archon_siege_dreadnought", Count = 2, StatScale = 1.70f, IsBoss = true, BossTitlePt = "ENCOURAÇADO IMPERIAL", BossTitleEn = "IMPERIAL DREADNOUGHT" }
                            }
                        }
                    },
                    RewardSovereigns = 11200,
                    RewardMetals = 320,
                    RewardMinerals = 265,
                    RewardOrganic = 145,
                    RewardCrystalDust = 340,
                    UnlockedShipCatalogIds = new List<string>()
                },

                // ==================== ATO X (LIBERA CORAÇÃO DE ANU — CLÍMAX CAP. X) ====================
                new CosmicStoryActDefinition
                {
                    ActId = Act10Id,
                    ActNumber = 10,
                    CodeLabel = "ATO X",
                    TitlePt = "Convergência no Coração de ANU",
                    TitleEn = "Convergence at the Heart of ANU",
                    SectorNamePt = "Coração Estilhaçado de ANU · Trono da Convergência",
                    SectorNameEn = "Shattered Heart of ANU · Throne of Convergence",
                    BriefingPt = "Os 10 heróis e todas as naves da Aliança cruzam a tempestade rumo aos destroços dourados de ANU para romper a guarda final de Arquiteto Malakor!",
                    BriefingEn = "All 10 heroes and every allied ship cross the storm toward the golden shards of ANU to pierce Architect Malakor's final orbital guard!",
                    OpeningRadioSpeaker = "OS 10 HERÓIS UNIDOS",
                    OpeningRadioPt = "Pelo que perdemos. Por quem salvamos. Abram caminho até o Trono da Convergência!",
                    OpeningRadioEn = "For what we lost. For whom we saved. Clear a path to the Throne of Convergence!",
                    VictoryRadioPt = "Rota final aberta! Pousem no Coração de ANU para encerrar a Noite Eterna!",
                    VictoryRadioEn = "Final route cleared! Land at the Heart of ANU to end the Eternal Night!",
                    RequiredPreviousActId = Act9Id,
                    RecommendedFleetSize = 14,
                    RecommendedFleetPower = 28000,
                    ArenaThemeHex = "#FFD858",
                    InitialAlliedTeam = new List<CosmicStoryShipEntry>
                    {
                        new CosmicStoryShipEntry { ShipCatalogId = "ship_anu_ark_planetary", Count = 1, StatScale = 1.90f },
                        new CosmicStoryShipEntry { ShipCatalogId = "ship_anu_ziggurat_battlecruiser", Count = 2, StatScale = 1.65f },
                        new CosmicStoryShipEntry { ShipCatalogId = "ship_anu_missile_cruiser", Count = 3, StatScale = 1.60f },
                        new CosmicStoryShipEntry { ShipCatalogId = "ship_anu_solar_interceptor", Count = 4, StatScale = 1.55f }
                    },
                    Waves = new List<CosmicStoryWaveSpec>
                    {
                        new CosmicStoryWaveSpec
                        {
                            WaveIndex = 1,
                            RadioWarningPt = "ONDA 1/2 — Guarnição de Estase bloqueando o Salão Flutuante!",
                            RadioWarningEn = "WAVE 1/2 — Stasis Garrison blocking the Floating Hall!",
                            HostileShips = new List<CosmicStoryShipEntry>
                            {
                                new CosmicStoryShipEntry { ShipCatalogId = "ship_archon_void_scythe", Count = 6, StatScale = 1.60f },
                                new CosmicStoryShipEntry { ShipCatalogId = "ship_archon_lightning_lance", Count = 4, StatScale = 1.65f },
                                new CosmicStoryShipEntry { ShipCatalogId = "ship_archon_siege_dreadnought", Count = 2, StatScale = 1.70f }
                            }
                        },
                        new CosmicStoryWaveSpec
                        {
                            WaveIndex = 2,
                            RadioWarningPt = "ONDA FINAL 2/2 — ARQUITETO MALAKOR DESPERTOU A GUARDA SUPREMA!",
                            RadioWarningEn = "FINAL WAVE 2/2 — ARCHITECT MALAKOR AWAKENED THE SUPREME GUARD!",
                            HostileShips = new List<CosmicStoryShipEntry>
                            {
                                new CosmicStoryShipEntry { ShipCatalogId = "ship_archon_singularity_leviathan", Count = 2, StatScale = 1.95f },
                                new CosmicStoryShipEntry { ShipCatalogId = "ship_archon_world_eater", Count = 1, StatScale = 2.85f, IsBoss = true, BossTitlePt = "CIDADELA DE ESTASE · MALAKOR", BossTitleEn = "STASIS CITADEL · MALAKOR" }
                            }
                        }
                    },
                    RewardSovereigns = 18000,
                    RewardMetals = 500,
                    RewardMinerals = 420,
                    RewardOrganic = 260,
                    RewardCrystalDust = 620,
                    UnlockedShipCatalogIds = new List<string>(),
                    CompletionTitlePt = "Libertador da Borboleta Cósmica",
                    CompletionTitleEn = "Liberator of the Cosmic Butterfly"
                }
            };
        }

        private static Dictionary<string, CosmicStoryActDefinition> BuildCombinedIndex(
            List<CosmicStoryActDefinition> acts,
            List<CosmicStoryActDefinition> extended)
        {
            var dict = new Dictionary<string, CosmicStoryActDefinition>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < acts.Count; i++)
                dict[acts[i].ActId] = acts[i];
            for (int i = 0; i < extended.Count; i++)
                dict[extended[i].ActId] = extended[i];
            return dict;
        }
    }
}
