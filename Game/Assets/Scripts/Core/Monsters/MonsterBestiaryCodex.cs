using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Combat.FFXI;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.World;

namespace PlanetDiscover.Core.Monsters
{
    public enum MonsterTier
    {
        Tier1_Normal = 1,
        Tier2_Rare = 2,
        Tier3_Epic = 3,
        Tier4_Legendary = 4,
        Tier5_UltraLegendary = 5,
        Tier6_UniqueCosmic = 6
    }

    /// <summary>
    /// Patentes oficiais de combate dos monstros em Planet Discover (Regra do Diretor):
    /// - Soldado (Soldier): monstro comum padrão.
    /// - General (General): luta bem mais difícil (2.15× HP, 1.40× ATK, 1.30× DEF) e drops bem melhores (+85% chance + rolagem bônus!).
    /// - Único (UniqueBoss): BOSS monumental (3.80× HP, 1.75× ATK, 1.55× DEF) com drops superiores/únicos.
    /// </summary>
    public enum MonsterCombatRank
    {
        Soldier = 0,     // Soldado = monstro comum
        General = 1,     // General = luta bem mais hard + drops melhores
        UniqueBoss = 2   // Único = BOSS
    }

    [Serializable]
    public sealed class MonsterDropEntry
    {
        public string ItemId;
        public float DropChance; // 0.01 .. 1.00
        public int MinQty = 1;
        public int MaxQty = 1;
        public EquipmentRarityTier DisplayTier = EquipmentRarityTier.Normal;
    }

    [Serializable]
    public sealed class RolledDropResult
    {
        public string ItemId;
        public int Quantity;
        public EquipmentRarityTier RarityTier;
    }

    [Serializable]
    public sealed class BestiarySkillEntry
    {
        public string SkillId;
        public string Name;
        public float CooldownSec;
        public float CastTimeSec;
        public string CounterplayHint;
        public string IconResourcePath;
        public bool IsUltimate;
        public string PrimaryHex;
    }

    [Serializable]
    public sealed class BestiaryMonsterEntry
    {
        public string SpeciesId;
        public string Name;
        public string PlanetId;
        public string PlanetDisplayName;
        public PlanetBiome Biome;
        public int MinLevel;
        public int MaxLevel;
        public MonsterTier Tier;
        public MonsterCombatRank Rank = MonsterCombatRank.Soldier;
        public bool IsBoss;
        public string ModelAssetId;
        public MonsterBehaviorType Behavior;
        public ElementType StrongElement;
        public ElementType WeakElement;
        public string HabitatNote;
        public string PortraitResourcePath; // "Textures/UI/Bestiary/<SpeciesId>"
        public string Concept3DResourcePath; // "Textures/UI/Bestiary/Concepts/<SpeciesId>_3d_ref"
        public List<MonsterDropEntry> Drops = new List<MonsterDropEntry>();
        public List<BestiarySkillEntry> Skills = new List<BestiarySkillEntry>();

        public string LevelRangeLabel => $"Nv. {MinLevel}–{MaxLevel}";
        public EquipmentRarityTier AsEquipmentTier => (EquipmentRarityTier)Math.Max(1, Math.Min(6, (int)Tier));
    }

    [Serializable]
    public sealed class PlanetBestiarySummary
    {
        public string PlanetId;
        public string PlanetName;
        public PlanetBiome Biome;
        public int MinLevel;
        public int MaxLevel;
        public List<MonsterTier> PresentMonsterTiers = new List<MonsterTier>();
        public List<BestiaryMonsterEntry> Monsters = new List<BestiaryMonsterEntry>();
        public Dictionary<EquipmentRarityTier, List<string>> GeneralDropsByTier = new Dictionary<EquipmentRarityTier, List<string>>();
    }

    [Serializable]
    public sealed class MonsterKillRecord
    {
        public string SpeciesId;
        public int KillCount;
        public string FirstDiscoveredUtc;
    }

    /// <summary>
    /// Estado persistido de descoberta do Bestiário (Fog-of-War):
    /// - Monstro com KillCount == 0 fica oculto (Silhueta Escura + "?" e "???")
    /// - Monstro só é revelado após matar pelo menos 1x (KillCount >= 1).
    /// </summary>
    [Serializable]
    public sealed class BestiaryDiscoveryState
    {
        public List<MonsterKillRecord> Records = new List<MonsterKillRecord>();

        public bool IsDiscovered(string speciesId)
        {
            return GetKillCount(speciesId) >= 1;
        }

        public int GetKillCount(string speciesId)
        {
            if (string.IsNullOrWhiteSpace(speciesId) || Records == null) return 0;
            for (int i = 0; i < Records.Count; i++)
            {
                if (string.Equals(Records[i].SpeciesId, speciesId, StringComparison.OrdinalIgnoreCase))
                    return Records[i].KillCount;
            }
            return 0;
        }

        public int DiscoveredCount
        {
            get
            {
                if (Records == null) return 0;
                int c = 0;
                for (int i = 0; i < Records.Count; i++)
                    if (Records[i] != null && Records[i].KillCount >= 1) c++;
                return c;
            }
        }

        /// <summary>Retorna DiscoveredCount limitado a [0, maxTotal].</summary>
        public int GetClampedDiscoveredCount(int maxTotal)
        {
            int cap = Math.Max(0, maxTotal);
            int raw = DiscoveredCount;
            if (raw <= 0) return 0;
            return raw > cap ? cap : raw;
        }

        /// <summary>Percentual inteiro de descoberta limitado a [0, 100].</summary>
        public int GetDiscoveryPercentage(int total)
        {
            return MonsterBestiaryCodex.ComputeDiscoveryPercent(GetClampedDiscoveredCount(total), total);
        }

        /// <summary>Registra 1 abate; retorna true somente quando é a PRIMEIRA descoberta do monstro!</summary>
        public bool RecordKill(string speciesId, int count = 1)
        {
            if (string.IsNullOrWhiteSpace(speciesId) || count <= 0) return false;
            if (Records == null) Records = new List<MonsterKillRecord>();

            for (int i = 0; i < Records.Count; i++)
            {
                if (string.Equals(Records[i].SpeciesId, speciesId, StringComparison.OrdinalIgnoreCase))
                {
                    bool first = Records[i].KillCount == 0;
                    Records[i].KillCount += count;
                    if (first && string.IsNullOrEmpty(Records[i].FirstDiscoveredUtc))
                        Records[i].FirstDiscoveredUtc = DateTime.UtcNow.ToString("O");
                    return first;
                }
            }

            Records.Add(new MonsterKillRecord
            {
                SpeciesId = speciesId,
                KillCount = count,
                FirstDiscoveredUtc = DateTime.UtcNow.ToString("O")
            });
            return true;
        }
    }

    /// <summary>
    /// Códice Oficial de Monstros, Planetas e Motor de Drop Chance do Planet Discover:
    /// - 44 Monstros Únicos distribuídos nos 11 Planetas oficiais (Lv. 1 -> Lv. 105, Tiers T1..T6)
    /// - Tabelas individuais de Drop Chance (%) por monstro + Drops Gerais por Planeta separados por Tier
    /// - Motor determinístico/ponderado RollMonsterDrops com suporte a bônus de sorte (pot_crystal_luck).
    /// </summary>
    public static class MonsterBestiaryCodex
    {
        // Fallback para ícone real importado enquanto silhueta genérica dedicada não existir no projeto.
        public const string UnknownSilhouettePath = "Textures/UI/Bestiary/icon_bestiary_book";
        public const string BestiaryBookIconPath = "Textures/UI/Bestiary/icon_bestiary_book";

        private static readonly List<BestiaryMonsterEntry> _entries = new List<BestiaryMonsterEntry>();
        private static readonly Dictionary<string, BestiaryMonsterEntry> _byId =
            new Dictionary<string, BestiaryMonsterEntry>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, string> _speciesAliases =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private static bool _initialized;

        private static List<BestiaryMonsterEntry> _spaceEntries;

        public static IReadOnlyList<BestiaryMonsterEntry> AllMonsters
        {
            get
            {
                EnsureInitialized();
                return _entries;
            }
        }

        /// <summary>
        /// Entradas dedicadas dos 11 Monstros Espaciais Cosmicos para exibicao no Bestiario e UI
        /// sem alterar <see cref="AllMonsters"/> nem invariantes dos 11 planetas.
        /// </summary>
        public static IReadOnlyList<BestiaryMonsterEntry> SpaceMonsterCodexEntries
        {
            get
            {
                if (_spaceEntries == null)
                    _spaceEntries = BuildSpaceMonsterCodexEntries();
                return _spaceEntries;
            }
        }

        public static BestiaryMonsterEntry GetSpaceMonster(string speciesId)
        {
            if (string.IsNullOrWhiteSpace(speciesId)) return null;
            var list = SpaceMonsterCodexEntries;
            string clean = speciesId.Trim();
            for (int i = 0; i < list.Count; i++)
            {
                if (string.Equals(list[i].SpeciesId, clean, StringComparison.OrdinalIgnoreCase))
                    return list[i];
            }
            return null;
        }

        private static List<BestiaryMonsterEntry> BuildSpaceMonsterCodexEntries()
        {
            var species = PlanetDiscover.Core.Cosmos.SpaceMonsterCatalog.AllSpecies;
            var result = new List<BestiaryMonsterEntry>(species.Count);
            for (int i = 0; i < species.Count; i++)
            {
                var def = species[i];
                if (def == null) continue;
                MonsterTier mTier = def.ThreatTier == PlanetDiscover.Core.Cosmos.SpaceMonsterThreatTier.ApexBoss
                    ? MonsterTier.Tier6_UniqueCosmic
                    : (def.ThreatTier == PlanetDiscover.Core.Cosmos.SpaceMonsterThreatTier.Elite
                        ? MonsterTier.Tier4_Legendary
                        : MonsterTier.Tier2_Rare);
                MonsterCombatRank rank = def.ThreatTier == PlanetDiscover.Core.Cosmos.SpaceMonsterThreatTier.ApexBoss
                    ? MonsterCombatRank.UniqueBoss
                    : (def.ThreatTier == PlanetDiscover.Core.Cosmos.SpaceMonsterThreatTier.Elite
                        ? MonsterCombatRank.General
                        : MonsterCombatRank.Soldier);

                var spaceSkills = new List<BestiarySkillEntry>();
                if (def.Skills != null)
                {
                    for (int s = 0; s < def.Skills.Count; s++)
                    {
                        var sk = def.Skills[s];
                        if (sk == null) continue;
                        spaceSkills.Add(new BestiarySkillEntry
                        {
                            SkillId = sk.SkillId,
                            Name = sk.NamePt,
                            CooldownSec = sk.CooldownSec,
                            CastTimeSec = sk.CastTimeSec,
                            CounterplayHint = sk.CounterplayHintPt,
                            IconResourcePath = sk.IconResourcePath,
                            IsUltimate = sk.IsUltimate,
                            PrimaryHex = sk.PrimaryHex
                        });
                    }
                }

                result.Add(new BestiaryMonsterEntry
                {
                    SpeciesId = def.SpeciesId,
                    Name = def.NamePt,
                    PlanetId = "cosmos_deep_space",
                    PlanetDisplayName = "Espaco Profundo",
                    Biome = PlanetBiome.Crystalline,
                    MinLevel = def.MinLevel,
                    MaxLevel = def.MaxLevel,
                    Tier = mTier,
                    Rank = rank,
                    IsBoss = def.ThreatTier == PlanetDiscover.Core.Cosmos.SpaceMonsterThreatTier.ApexBoss,
                    ModelAssetId = def.SpeciesId,
                    Behavior = MonsterBehaviorType.Aggressive,
                    StrongElement = ElementType.Cosmic,
                    WeakElement = ElementType.Lightning,
                    HabitatNote = def.HabitatNotePt,
                    PortraitResourcePath = def.PortraitResourcePath,
                    Concept3DResourcePath = def.PortraitResourcePath,
                    Drops = new List<MonsterDropEntry>(),
                    Skills = spaceSkills
                });
            }
            return result;
        }

        private static List<BestiaryMonsterEntry> _strategicMiniBossEntries;

        /// <summary>
        /// Entradas dedicadas dos 5 Mini-Bosses Estratégicos AAA de Khar-Dûn Cenário A (4 do Drive + General Hidra da Pedreira),
        /// sem alterar <see cref="AllMonsters"/> nem invariantes dos 11 planetas.
        /// </summary>
        public static IReadOnlyList<BestiaryMonsterEntry> StrategicMiniBossCodexEntries
        {
            get
            {
                if (_strategicMiniBossEntries == null)
                    _strategicMiniBossEntries = BuildStrategicMiniBossCodexEntries();
                return _strategicMiniBossEntries;
            }
        }

        public static BestiaryMonsterEntry GetStrategicMiniBossMonster(string speciesId)
        {
            if (string.IsNullOrWhiteSpace(speciesId)) return null;
            var list = StrategicMiniBossCodexEntries;
            string clean = speciesId.Trim();
            for (int i = 0; i < list.Count; i++)
            {
                if (string.Equals(list[i].SpeciesId, clean, StringComparison.OrdinalIgnoreCase))
                    return list[i];
            }
            return null;
        }

        private static List<BestiaryMonsterEntry> BuildStrategicMiniBossCodexEntries()
        {
            var placements = StrategicMiniBossCatalog.AllCenarioAMiniBosses;
            var result = new List<BestiaryMonsterEntry>(placements.Count);
            for (int i = 0; i < placements.Count; i++)
            {
                var p = placements[i];
                var sp = p?.Species;
                if (p == null || sp == null) continue;

                bool isFire = string.Equals(p.SpeciesId, StrategicMiniBossCatalog.IdCaoBasaltoMagma, StringComparison.OrdinalIgnoreCase)
                              || string.Equals(p.SpeciesId, StrategicMiniBossCatalog.IdHydraGeneral, StringComparison.OrdinalIgnoreCase);
                bool isAbyss = string.Equals(p.SpeciesId, StrategicMiniBossCatalog.IdDevoradorFauces, StringComparison.OrdinalIgnoreCase);

                var drops = new List<MonsterDropEntry>
                {
                    D("ore_crystal", 0.95f, 2, 4, 2),
                    D("pot_heal_high", 0.70f, 1, 2, 2),
                    D("eq_t2_hv_colosso", 0.30f, 1, 1, 2),
                    D("ring_str_t2", 0.25f, 1, 1, 2)
                };
                if (p.Level >= 7)
                    drops.Add(D("eq_t3_hv_basalto", 0.22f, 1, 1, 3));

                result.Add(new BestiaryMonsterEntry
                {
                    SpeciesId = p.SpeciesId,
                    Name = sp.NamePt,
                    PlanetId = sp.PlanetId,
                    PlanetDisplayName = "Khar-Dûn",
                    Biome = PlanetBiome.Arid,
                    MinLevel = p.Level,
                    MaxLevel = p.Level,
                    Tier = p.Level >= 7 ? MonsterTier.Tier3_Epic : MonsterTier.Tier2_Rare,
                    Rank = MonsterCombatRank.General,
                    IsBoss = false,
                    ModelAssetId = p.SpeciesId,
                    Behavior = MonsterBehaviorType.Aggressive,
                    StrongElement = isFire ? ElementType.Fire : (isAbyss ? ElementType.Cosmic : ElementType.Earth),
                    WeakElement = isFire ? ElementType.Water : (isAbyss ? ElementType.Light : ElementType.Ice),
                    HabitatNote = $"{p.ArenaNamePt} · {sp.HabitatNotePt}",
                    PortraitResourcePath = sp.PortraitResourcePath,
                    Concept3DResourcePath = sp.PortraitResourcePath,
                    Drops = drops,
                    Skills = ConvertPlanetarySkills(sp.Skills)
                });
            }
            return result;
        }

        private static List<BestiarySkillEntry> ConvertPlanetarySkills(List<PlanetaryMonsterSkillDef> skills)
        {
            var list = new List<BestiarySkillEntry>();
            if (skills == null) return list;
            for (int i = 0; i < skills.Count; i++)
            {
                var sk = skills[i];
                if (sk == null) continue;
                list.Add(new BestiarySkillEntry
                {
                    SkillId = sk.SkillId,
                    Name = sk.NamePt,
                    CooldownSec = sk.CooldownSec,
                    CastTimeSec = sk.CastTimeSec,
                    CounterplayHint = sk.CounterplayHintPt,
                    IconResourcePath = sk.IconResourcePath,
                    IsUltimate = sk.IsUltimate,
                    PrimaryHex = sk.PrimaryHex
                });
            }
            return list;
        }

        private static List<BestiaryMonsterEntry> _driveBossEntries;

        /// <summary>
        /// Entradas dedicadas dos 19 Drive Bosses (zips 110–128) construídas a partir de <see cref="DriveBossPackCatalog.AllBosses"/>,
        /// sem alterar <see cref="AllMonsters"/>, <see cref="PlanetaryMonsterCodexEntries"/> nem <see cref="SpaceMonsterCodexEntries"/>.
        /// </summary>
        public static IReadOnlyList<BestiaryMonsterEntry> DriveBossCodexEntries
        {
            get
            {
                if (_driveBossEntries == null)
                    _driveBossEntries = BuildDriveBossCodexEntries();
                return _driveBossEntries;
            }
        }

        public static BestiaryMonsterEntry GetDriveBossMonster(string speciesId)
        {
            if (string.IsNullOrWhiteSpace(speciesId)) return null;
            var list = DriveBossCodexEntries;
            string clean = speciesId.Trim();
            for (int i = 0; i < list.Count; i++)
            {
                if (string.Equals(list[i].SpeciesId, clean, StringComparison.OrdinalIgnoreCase))
                    return list[i];
            }
            return null;
        }

        private static List<BestiaryMonsterEntry> BuildDriveBossCodexEntries()
        {
            var bosses = DriveBossPackCatalog.AllBosses;
            var result = new List<BestiaryMonsterEntry>(bosses.Count);
            for (int i = 0; i < bosses.Count; i++)
            {
                var def = bosses[i];
                if (def == null) continue;

                PlanetBiome biome;
                ElementType strongEl;
                ElementType weakEl;
                MonsterTier mTier;
                var drops = new List<MonsterDropEntry>();

                switch (def.PhaseId)
                {
                    case DriveBossPhaseId.FerrumIX:
                        biome = PlanetBiome.Volcanic;
                        strongEl = ElementType.Fire;
                        weakEl = ElementType.Water;
                        mTier = MonsterTier.Tier4_Legendary;
                        drops.Add(D("drop_magma", 0.95f, 1, 3, 2));
                        drops.Add(D("ore_meteor", 0.85f, 1, 2, 3));
                        drops.Add(D("pot_fury_t2", 0.55f, 1, 1, 3));
                        drops.Add(D("eq_t3_hv_fortaleza", 0.28f, 1, 1, 3));
                        drops.Add(D("ring_str_t3", 0.26f, 1, 1, 3));
                        break;

                    case DriveBossPhaseId.NoZero:
                        biome = PlanetBiome.Crystalline;
                        strongEl = ElementType.Cosmic;
                        weakEl = ElementType.Lightning;
                        mTier = MonsterTier.Tier4_Legendary;
                        drops.Add(D("ore_crystal", 0.95f, 1, 3, 2));
                        drops.Add(D("drop_void", 0.85f, 1, 2, 3));
                        drops.Add(D("pot_arcane_t2", 0.55f, 1, 1, 3));
                        drops.Add(D("eq_t3_lt_nebulosa", 0.28f, 1, 1, 3));
                        drops.Add(D("ring_prot_t3", 0.26f, 1, 1, 3));
                        break;

                    case DriveBossPhaseId.MiragemDeVidro:
                        biome = PlanetBiome.Arid;
                        strongEl = ElementType.Light;
                        weakEl = ElementType.Dark;
                        mTier = MonsterTier.Tier5_UltraLegendary;
                        drops.Add(D("drop_void", 0.95f, 1, 3, 3));
                        drops.Add(D("ore_meteor", 0.85f, 1, 2, 3));
                        drops.Add(D("pot_crit_t1", 0.58f, 1, 1, 3));
                        drops.Add(D("eq_t4_md_equilibrio", 0.28f, 1, 1, 4));
                        drops.Add(D("ring_int_t4", 0.26f, 1, 1, 4));
                        break;

                    case DriveBossPhaseId.SelvaVyr:
                        biome = PlanetBiome.Temperate;
                        strongEl = ElementType.Earth;
                        weakEl = ElementType.Fire;
                        mTier = MonsterTier.Tier5_UltraLegendary;
                        drops.Add(D("drop_slime", 0.95f, 1, 3, 2));
                        drops.Add(D("ore_crystal", 0.88f, 1, 2, 3));
                        drops.Add(D("pot_panacea", 0.58f, 1, 2, 3));
                        drops.Add(D("eq_t4_hv_santuario", 0.28f, 1, 1, 4));
                        drops.Add(D("ring_dex_t4", 0.26f, 1, 1, 4));
                        break;

                    case DriveBossPhaseId.FendaDestrocos:
                        biome = PlanetBiome.Crystalline;
                        strongEl = ElementType.Cosmic;
                        weakEl = ElementType.Lightning;
                        mTier = MonsterTier.Tier6_UniqueCosmic;
                        drops.Add(D("item_warp_fuel", 0.95f, 1, 3, 3));
                        drops.Add(D("drop_void", 0.90f, 2, 3, 4));
                        drops.Add(D("ore_meteor", 0.88f, 1, 2, 4));
                        drops.Add(D("eq_t5_hv_monolito", 0.26f, 1, 1, 5));
                        drops.Add(D("ring_str_t5", 0.24f, 1, 1, 5));
                        break;

                    case DriveBossPhaseId.EclipsePerpetuo:
                        biome = PlanetBiome.Arid;
                        strongEl = ElementType.Dark;
                        weakEl = ElementType.Light;
                        mTier = MonsterTier.Tier6_UniqueCosmic;
                        drops.Add(D("drop_void", 0.95f, 2, 3, 4));
                        drops.Add(D("pot_reflect_veil", 0.62f, 1, 2, 5));
                        drops.Add(D("eq_t5_md_infinito", 0.26f, 1, 1, 5));
                        drops.Add(D("ring_int_t5", 0.24f, 1, 1, 5));
                        drops.Add(D("eq_t6_lt_luz_zero", 0.18f, 1, 1, 6));
                        break;

                    case DriveBossPhaseId.MarDeNevoa:
                        biome = PlanetBiome.Oceanic;
                        strongEl = ElementType.Lightning;
                        weakEl = ElementType.Earth;
                        mTier = MonsterTier.Tier6_UniqueCosmic;
                        drops.Add(D("ore_crystal", 0.98f, 2, 4, 4));
                        drops.Add(D("drop_void", 0.94f, 2, 3, 4));
                        drops.Add(D("pot_mana_rare", 0.62f, 1, 2, 5));
                        drops.Add(D("eq_t5_md_infinito", 0.26f, 1, 1, 5));
                        drops.Add(D("ring_prot_t6", 0.20f, 1, 1, 6));
                        break;

                    case DriveBossPhaseId.CoracaoAnu:
                    default:
                        biome = PlanetBiome.Crystalline;
                        strongEl = ElementType.Cosmic;
                        weakEl = ElementType.Light;
                        mTier = MonsterTier.Tier6_UniqueCosmic;
                        drops.Add(D("ore_crystal", 1.00f, 2, 4, 4));
                        drops.Add(D("drop_void", 0.95f, 2, 4, 4));
                        drops.Add(D("pot_supreme_anu", def.IsPhaseFinalBoss ? 0.85f : 0.45f, 1, def.IsPhaseFinalBoss ? 2 : 1, 5));
                        drops.Add(D("eq_t6_md_borboleta", def.IsPhaseFinalBoss ? 0.25f : 0.14f, 1, 1, 6));
                        drops.Add(D("ring_prot_t6", def.IsPhaseFinalBoss ? 0.22f : 0.14f, 1, 1, 6));
                        break;
                }

                bool isCaster = string.Equals(def.BossId, DriveBossPackCatalog.IdArautoRunico, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(def.BossId, DriveBossPackCatalog.IdOraculoOpala, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(def.BossId, DriveBossPackCatalog.IdArquitetoSoberano, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(def.BossId, DriveBossPackCatalog.IdSacerdoteAbissal, StringComparison.OrdinalIgnoreCase);

                result.Add(new BestiaryMonsterEntry
                {
                    SpeciesId = def.BossId,
                    Name = def.NameBr,
                    PlanetId = def.PhasePlanetId,
                    PlanetDisplayName = def.PhaseLabel,
                    Biome = biome,
                    MinLevel = def.Level,
                    MaxLevel = def.Level,
                    Tier = mTier,
                    Rank = MonsterCombatRank.UniqueBoss,
                    IsBoss = true,
                    ModelAssetId = def.BossId,
                    Behavior = isCaster ? MonsterBehaviorType.Artillery : MonsterBehaviorType.Aggressive,
                    StrongElement = strongEl,
                    WeakElement = weakEl,
                    HabitatNote = $"{def.PhaseLabel} · {def.TitleBr}",
                    PortraitResourcePath = def.PortraitResourcePath,
                    Concept3DResourcePath = def.PortraitResourcePath,
                    Drops = drops,
                    Skills = ConvertDriveBossSkills(def.Skills)
                });
            }
            return result;
        }

        private static List<BestiarySkillEntry> ConvertDriveBossSkills(IReadOnlyList<DriveBossSkillDef> skills)
        {
            var list = new List<BestiarySkillEntry>();
            if (skills == null) return list;
            for (int i = 0; i < skills.Count; i++)
            {
                var sk = skills[i];
                if (sk == null) continue;
                list.Add(new BestiarySkillEntry
                {
                    SkillId = sk.SkillId,
                    Name = sk.NameBr,
                    CooldownSec = sk.CooldownSec,
                    CastTimeSec = sk.CastTimeSec,
                    CounterplayHint = sk.CounterplayHintBr,
                    IconResourcePath = sk.IconResourcePath,
                    IsUltimate = sk.IsUltimate,
                    PrimaryHex = sk.PrimaryHex
                });
            }
            return list;
        }

        private static List<BestiaryMonsterEntry> _driveBossFaltandoEntries;

        /// <summary>
        /// Entradas dedicadas dos 36 chefes e mini-chefes faltantes do pacote Google Drive
        /// (20 Bosses x 6 skills + 16 Mini-Bosses x 3 skills) construídas a partir de
        /// <see cref="DriveBossFaltandoCatalog.All"/>, sem alterar <see cref="AllMonsters"/> nem
        /// <see cref="DriveBossCodexEntries"/>.
        /// </summary>
        public static IReadOnlyList<BestiaryMonsterEntry> DriveBossFaltandoCodexEntries
        {
            get
            {
                if (_driveBossFaltandoEntries == null)
                    _driveBossFaltandoEntries = BuildDriveBossFaltandoCodexEntries();
                return _driveBossFaltandoEntries;
            }
        }

        public static BestiaryMonsterEntry GetDriveBossFaltandoMonster(string speciesId)
        {
            if (string.IsNullOrWhiteSpace(speciesId)) return null;
            var list = DriveBossFaltandoCodexEntries;
            string clean = speciesId.Trim();
            for (int i = 0; i < list.Count; i++)
            {
                if (string.Equals(list[i].SpeciesId, clean, StringComparison.OrdinalIgnoreCase))
                    return list[i];
            }
            return null;
        }

        private static List<BestiaryMonsterEntry> BuildDriveBossFaltandoCodexEntries()
        {
            var entries = DriveBossFaltandoCatalog.All;
            var result = new List<BestiaryMonsterEntry>(entries != null ? entries.Count : 0);
            if (entries == null) return result;

            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < entries.Count; i++)
            {
                var def = entries[i];
                if (def == null || string.IsNullOrWhiteSpace(def.Id)) continue;
                string id = def.Id.Trim();
                if (!seen.Add(id)) continue;

                bool isBoss = def.Rank == DriveBossFaltandoRank.Boss;
                string phasePlanetId = DriveBossPackCatalog.GetPhasePlanetIdString(def.Phase);
                string phaseLabel = DriveBossPackCatalog.GetPhaseLabel(def.Phase);

                PlanetBiome biome;
                ElementType strongEl;
                ElementType weakEl;
                MonsterTier mTier;
                var drops = new List<MonsterDropEntry>();

                switch (def.Phase)
                {
                    case DriveBossPhaseId.FerrumIX:
                        biome = PlanetBiome.Volcanic;
                        strongEl = ElementType.Fire;
                        weakEl = ElementType.Water;
                        mTier = isBoss ? MonsterTier.Tier4_Legendary : MonsterTier.Tier3_Epic;
                        drops.Add(D("drop_magma", isBoss ? 0.95f : 0.78f, 1, isBoss ? 3 : 2, 2));
                        drops.Add(D("ore_meteor", isBoss ? 0.85f : 0.62f, 1, isBoss ? 2 : 1, 3));
                        drops.Add(D("pot_fury_t2", isBoss ? 0.55f : 0.38f, 1, 1, 3));
                        drops.Add(D("eq_t3_hv_fortaleza", isBoss ? 0.28f : 0.16f, 1, 1, 3));
                        drops.Add(D("ring_str_t3", isBoss ? 0.26f : 0.14f, 1, 1, 3));
                        break;

                    case DriveBossPhaseId.NoZero:
                        biome = PlanetBiome.Crystalline;
                        strongEl = ElementType.Cosmic;
                        weakEl = ElementType.Lightning;
                        mTier = isBoss ? MonsterTier.Tier4_Legendary : MonsterTier.Tier3_Epic;
                        drops.Add(D("ore_crystal", isBoss ? 0.95f : 0.78f, 1, isBoss ? 3 : 2, 2));
                        drops.Add(D("drop_void", isBoss ? 0.85f : 0.62f, 1, isBoss ? 2 : 1, 3));
                        drops.Add(D("pot_arcane_t2", isBoss ? 0.55f : 0.38f, 1, 1, 3));
                        drops.Add(D("eq_t3_lt_nebulosa", isBoss ? 0.28f : 0.16f, 1, 1, 3));
                        drops.Add(D("ring_prot_t3", isBoss ? 0.26f : 0.14f, 1, 1, 3));
                        break;

                    case DriveBossPhaseId.MiragemDeVidro:
                        biome = PlanetBiome.Arid;
                        strongEl = ElementType.Light;
                        weakEl = ElementType.Dark;
                        mTier = isBoss ? MonsterTier.Tier5_UltraLegendary : MonsterTier.Tier4_Legendary;
                        drops.Add(D("drop_void", isBoss ? 0.95f : 0.78f, 1, isBoss ? 3 : 2, 3));
                        drops.Add(D("ore_meteor", isBoss ? 0.85f : 0.62f, 1, isBoss ? 2 : 1, 3));
                        drops.Add(D("pot_crit_t1", isBoss ? 0.58f : 0.40f, 1, 1, 3));
                        drops.Add(D("eq_t4_md_equilibrio", isBoss ? 0.28f : 0.16f, 1, 1, 4));
                        drops.Add(D("ring_int_t4", isBoss ? 0.26f : 0.14f, 1, 1, 4));
                        break;

                    case DriveBossPhaseId.SelvaVyr:
                        biome = PlanetBiome.Temperate;
                        strongEl = ElementType.Earth;
                        weakEl = ElementType.Fire;
                        mTier = isBoss ? MonsterTier.Tier5_UltraLegendary : MonsterTier.Tier4_Legendary;
                        drops.Add(D("drop_slime", isBoss ? 0.95f : 0.78f, 1, isBoss ? 3 : 2, 2));
                        drops.Add(D("ore_crystal", isBoss ? 0.88f : 0.65f, 1, isBoss ? 2 : 1, 3));
                        drops.Add(D("pot_panacea", isBoss ? 0.58f : 0.40f, 1, isBoss ? 2 : 1, 3));
                        drops.Add(D("eq_t4_hv_santuario", isBoss ? 0.28f : 0.16f, 1, 1, 4));
                        drops.Add(D("ring_dex_t4", isBoss ? 0.26f : 0.14f, 1, 1, 4));
                        break;

                    case DriveBossPhaseId.FendaDestrocos:
                        biome = PlanetBiome.Crystalline;
                        strongEl = ElementType.Cosmic;
                        weakEl = ElementType.Lightning;
                        mTier = isBoss ? MonsterTier.Tier6_UniqueCosmic : MonsterTier.Tier5_UltraLegendary;
                        drops.Add(D("item_warp_fuel", isBoss ? 0.95f : 0.78f, 1, isBoss ? 3 : 2, 3));
                        drops.Add(D("drop_void", isBoss ? 0.90f : 0.72f, isBoss ? 2 : 1, isBoss ? 3 : 2, 4));
                        drops.Add(D("ore_meteor", isBoss ? 0.88f : 0.68f, 1, isBoss ? 2 : 1, 4));
                        drops.Add(D("eq_t5_hv_monolito", isBoss ? 0.26f : 0.15f, 1, 1, 5));
                        drops.Add(D("ring_str_t5", isBoss ? 0.24f : 0.14f, 1, 1, 5));
                        break;

                    case DriveBossPhaseId.EclipsePerpetuo:
                        biome = PlanetBiome.Arid;
                        strongEl = ElementType.Dark;
                        weakEl = ElementType.Light;
                        mTier = isBoss ? MonsterTier.Tier6_UniqueCosmic : MonsterTier.Tier5_UltraLegendary;
                        drops.Add(D("drop_void", isBoss ? 0.95f : 0.78f, isBoss ? 2 : 1, isBoss ? 3 : 2, 4));
                        drops.Add(D("pot_reflect_veil", isBoss ? 0.62f : 0.42f, 1, isBoss ? 2 : 1, 5));
                        drops.Add(D("eq_t5_md_infinito", isBoss ? 0.26f : 0.15f, 1, 1, 5));
                        drops.Add(D("ring_int_t5", isBoss ? 0.24f : 0.14f, 1, 1, 5));
                        if (isBoss)
                            drops.Add(D("eq_t6_lt_luz_zero", 0.18f, 1, 1, 6));
                        break;

                    case DriveBossPhaseId.MarDeNevoa:
                        biome = PlanetBiome.Oceanic;
                        strongEl = ElementType.Lightning;
                        weakEl = ElementType.Earth;
                        mTier = isBoss ? MonsterTier.Tier6_UniqueCosmic : MonsterTier.Tier5_UltraLegendary;
                        drops.Add(D("ore_crystal", isBoss ? 0.98f : 0.82f, isBoss ? 2 : 1, isBoss ? 4 : 2, 4));
                        drops.Add(D("drop_void", isBoss ? 0.94f : 0.75f, isBoss ? 2 : 1, isBoss ? 3 : 2, 4));
                        drops.Add(D("pot_mana_rare", isBoss ? 0.62f : 0.42f, 1, isBoss ? 2 : 1, 5));
                        drops.Add(D("eq_t5_md_infinito", isBoss ? 0.26f : 0.15f, 1, 1, 5));
                        if (isBoss)
                            drops.Add(D("ring_prot_t6", 0.20f, 1, 1, 6));
                        break;

                    case DriveBossPhaseId.CoracaoAnu:
                    default:
                        biome = PlanetBiome.Crystalline;
                        strongEl = ElementType.Cosmic;
                        weakEl = ElementType.Light;
                        mTier = isBoss ? MonsterTier.Tier6_UniqueCosmic : MonsterTier.Tier5_UltraLegendary;
                        drops.Add(D("ore_crystal", isBoss ? 1.00f : 0.85f, isBoss ? 2 : 1, isBoss ? 4 : 2, 4));
                        drops.Add(D("drop_void", isBoss ? 0.95f : 0.78f, isBoss ? 2 : 1, isBoss ? 4 : 2, 4));
                        drops.Add(D("pot_supreme_anu", def.IsPhaseFinalBoss ? 0.85f : (isBoss ? 0.45f : 0.28f), 1, def.IsPhaseFinalBoss ? 2 : 1, 5));
                        if (isBoss)
                        {
                            drops.Add(D("eq_t6_md_borboleta", def.IsPhaseFinalBoss ? 0.25f : 0.14f, 1, 1, 6));
                            drops.Add(D("ring_prot_t6", def.IsPhaseFinalBoss ? 0.22f : 0.14f, 1, 1, 6));
                        }
                        break;
                }

                MonsterBehaviorType behavior;
                switch (def.RigArchetype)
                {
                    case DriveBossFaltandoRigArchetype.TentacleBrain:
                    case DriveBossFaltandoRigArchetype.MultiHeaded:
                        behavior = MonsterBehaviorType.Artillery;
                        break;
                    case DriveBossFaltandoRigArchetype.AvianWinged:
                    case DriveBossFaltandoRigArchetype.InsectoidWingedQueen:
                    case DriveBossFaltandoRigArchetype.Serpentine:
                    case DriveBossFaltandoRigArchetype.Crustacean:
                        behavior = MonsterBehaviorType.Flanker;
                        break;
                    default:
                        behavior = MonsterBehaviorType.Aggressive;
                        break;
                }

                string roleLabel = isBoss ? (def.IsPhaseFinalBoss ? "Chefe Final de Fase" : "Chefe") : "Mini-Chefe";
                result.Add(new BestiaryMonsterEntry
                {
                    SpeciesId = id,
                    Name = def.NamePt,
                    PlanetId = phasePlanetId,
                    PlanetDisplayName = phaseLabel,
                    Biome = biome,
                    MinLevel = def.Level,
                    MaxLevel = def.Level,
                    Tier = mTier,
                    Rank = isBoss ? MonsterCombatRank.UniqueBoss : MonsterCombatRank.General,
                    IsBoss = isBoss,
                    ModelAssetId = id,
                    Behavior = behavior,
                    StrongElement = strongEl,
                    WeakElement = weakEl,
                    HabitatNote = $"{phaseLabel} · {roleLabel}",
                    PortraitResourcePath = string.Empty,
                    Concept3DResourcePath = string.Empty,
                    Drops = drops,
                    Skills = ConvertDriveBossFaltandoSkills(def.Skills, def.PalettePrimaryHex, def.PaletteAccentHex)
                });
            }
            return result;
        }

        private static List<BestiarySkillEntry> ConvertDriveBossFaltandoSkills(
            IReadOnlyList<DriveBossFaltandoSkillDef> skills,
            string primaryHex,
            string accentHex)
        {
            var list = new List<BestiarySkillEntry>();
            if (skills == null) return list;
            for (int i = 0; i < skills.Count; i++)
            {
                var sk = skills[i];
                if (sk == null) continue;
                string colorHex = sk.IsUltimate && !string.IsNullOrWhiteSpace(accentHex)
                    ? accentHex
                    : primaryHex;
                list.Add(new BestiarySkillEntry
                {
                    SkillId = sk.SkillId,
                    Name = sk.NamePt,
                    CooldownSec = sk.CooldownSec,
                    CastTimeSec = sk.CastSec,
                    CounterplayHint = sk.CuePt,
                    IconResourcePath = string.Empty,
                    IsUltimate = sk.IsUltimate,
                    PrimaryHex = colorHex
                });
            }
            return list;
        }

        private static List<BestiaryMonsterEntry> _allCodexEntries;

        /// <summary>
        /// União deduplicada de todo o Códice exibível na UI (AllMonsters + Strategic Mini-Bosses + Planetários AAA + Espaciais AAA + Drive Bosses + Drive Bosses/Mini-Bosses Faltantes).
        /// Mantém <see cref="AllMonsters"/> inalterado para compatibilidade com testes e regras de planetas.
        /// </summary>
        public static IReadOnlyList<BestiaryMonsterEntry> AllCodexEntries
        {
            get
            {
                EnsureInitialized();
                if (_allCodexEntries == null)
                {
                    var list = new List<BestiaryMonsterEntry>(_entries.Count + 143);
                    var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

                    void AppendUnique(IReadOnlyList<BestiaryMonsterEntry> source)
                    {
                        if (source == null) return;
                        for (int i = 0; i < source.Count; i++)
                        {
                            var e = source[i];
                            if (e == null || string.IsNullOrWhiteSpace(e.SpeciesId)) continue;
                            if (seen.Add(e.SpeciesId.Trim()))
                                list.Add(e);
                        }
                    }

                    AppendUnique(_entries);
                    AppendUnique(StrategicMiniBossCodexEntries);
                    AppendUnique(PlanetaryMonsterCodexEntries);
                    AppendUnique(SpaceMonsterCodexEntries);
                    AppendUnique(DriveBossCodexEntries);
                    AppendUnique(DriveBossFaltandoCodexEntries);
                    _allCodexEntries = list;
                }
                return _allCodexEntries;
            }
        }

        /// <summary>Busca uma criatura em todo o códice (clássicos, aliases, mini-bosses estratégicos, planetários, espaciais, drive bosses e drive bosses/mini-bosses faltantes).</summary>
        public static BestiaryMonsterEntry GetCodexEntry(string speciesId)
        {
            if (string.IsNullOrWhiteSpace(speciesId)) return null;
            return GetMonster(speciesId)
                ?? GetStrategicMiniBossMonster(speciesId)
                ?? GetPlanetaryMonster(speciesId)
                ?? GetSpaceMonster(speciesId)
                ?? GetDriveBossMonster(speciesId)
                ?? GetDriveBossFaltandoMonster(speciesId);
        }

        public static IReadOnlyList<BestiarySkillEntry> GetSkillsForSpecies(string speciesId)
        {
            if (string.IsNullOrWhiteSpace(speciesId)) return Array.Empty<BestiarySkillEntry>();
            var entry = GetCodexEntry(speciesId);
            if (entry?.Skills != null && entry.Skills.Count > 0)
                return entry.Skills;
            var mb = StrategicMiniBossCatalog.GetBySpeciesId(speciesId);
            if (mb?.Species?.Skills != null && mb.Species.Skills.Count > 0)
                return ConvertPlanetarySkills(mb.Species.Skills);
            var bf = DriveBossFaltandoCatalog.FindById(speciesId);
            if (bf?.Skills != null && bf.Skills.Count > 0)
                return ConvertDriveBossFaltandoSkills(bf.Skills, bf.PalettePrimaryHex, bf.PaletteAccentHex);
            return Array.Empty<BestiarySkillEntry>();
        }

        /// <summary>
        /// Caminho de arte real de fallback para espécies cujo retrato dedicado ainda não existe em Textures/UI/Bestiary/.
        /// Retorna apenas artes existentes correspondentes à criatura (nunca ícone genérico de livro).
        /// </summary>
        public static string ResolvePortraitFallbackPath(string speciesId)
        {
            if (string.IsNullOrWhiteSpace(speciesId)) return null;
            string clean = speciesId.Trim();
            if (string.Equals(clean, "monster_besouro_cristal_filhote", StringComparison.OrdinalIgnoreCase)
                || string.Equals(clean, "monster_besouro_cristal_alfa", StringComparison.OrdinalIgnoreCase))
                return "Textures/UI/Bestiary/monster_besouro_cristal";
            if (string.Equals(clean, "khardun_crystal_scorpion", StringComparison.OrdinalIgnoreCase))
                return "Textures/UI/Skills/Monsters/icon_ms_escorpiao_cauda_prisma";
            if (string.Equals(clean, "khardun_garca_mecanica", StringComparison.OrdinalIgnoreCase))
                return "Textures/UI/Skills/Monsters/icon_ms_garca_rasante_relojoeiro";
            if (string.Equals(clean, "khardun_cavaleiro_espectral", StringComparison.OrdinalIgnoreCase))
                return "Textures/UI/PlanetaryConquest/Units/creep_khardun_cavaleiro";

            var mb = StrategicMiniBossCatalog.GetBySpeciesId(clean);
            if (mb?.Species != null && !string.IsNullOrWhiteSpace(mb.Species.PortraitResourcePath))
                return mb.Species.PortraitResourcePath;

            var db = DriveBossPackCatalog.FindById(clean);
            if (db != null && !string.IsNullOrWhiteSpace(db.PortraitResourcePath))
                return db.PortraitResourcePath;

            return null;
        }

        /// <summary>Conta somente entradas descobertas que pertencem à coleção informada, sempre em [0, entries.Count].</summary>
        public static int CountDiscoveredIn(BestiaryDiscoveryState state, IReadOnlyList<BestiaryMonsterEntry> entries)
        {
            if (state == null || entries == null || entries.Count == 0) return 0;
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            int found = 0;
            for (int i = 0; i < entries.Count; i++)
            {
                var e = entries[i];
                if (e == null || string.IsNullOrWhiteSpace(e.SpeciesId)) continue;
                if (!seen.Add(e.SpeciesId.Trim())) continue;
                if (state.IsDiscovered(e.SpeciesId))
                    found++;
            }
            return found > entries.Count ? entries.Count : found;
        }

        /// <summary>Calcula o percentual inteiro de descoberta garantindo intervalo fechado [0, 100].</summary>
        public static int ComputeDiscoveryPercent(int discovered, int total)
        {
            if (total <= 0 || discovered <= 0) return 0;
            int clamped = discovered > total ? total : discovered;
            int pct = (int)Math.Round((clamped * 100.0) / total);
            if (pct < 0) return 0;
            return pct > 100 ? 100 : pct;
        }

        private static List<BestiaryMonsterEntry> _planetaryEntries;

        /// <summary>
        /// Entradas dedicadas dos 60 Monstros Planetários AAA (Mapas 3–9: Ferrum-IX, Nó-Zero, Miragem de Vidro,
        /// Selva de Vyr, Fenda dos Destroços, Eclipse Perpétuo e Mar de Névoa)
        /// sem alterar <see cref="AllMonsters"/> nem <see cref="SpaceMonsterCodexEntries"/>.
        /// </summary>
        public static IReadOnlyList<BestiaryMonsterEntry> PlanetaryMonsterCodexEntries
        {
            get
            {
                if (_planetaryEntries == null)
                    _planetaryEntries = BuildPlanetaryMonsterCodexEntries();
                return _planetaryEntries;
            }
        }

        public static BestiaryMonsterEntry GetPlanetaryMonster(string speciesId)
        {
            if (string.IsNullOrWhiteSpace(speciesId)) return null;
            var list = PlanetaryMonsterCodexEntries;
            string clean = speciesId.Trim();
            for (int i = 0; i < list.Count; i++)
            {
                if (string.Equals(list[i].SpeciesId, clean, StringComparison.OrdinalIgnoreCase))
                    return list[i];
            }
            return null;
        }

        private static List<BestiaryMonsterEntry> BuildPlanetaryMonsterCodexEntries()
        {
            var species = PlanetaryMonsterCatalog.AllSpecies;
            var result = new List<BestiaryMonsterEntry>(species.Count);
            for (int i = 0; i < species.Count; i++)
            {
                var def = species[i];
                if (def == null) continue;

                bool isApex = def.ThreatTier == PlanetaryMonsterThreatTier.Apex;
                bool isElite = def.ThreatTier == PlanetaryMonsterThreatTier.Elite;

                MonsterCombatRank rank = isApex
                    ? MonsterCombatRank.UniqueBoss
                    : (isElite ? MonsterCombatRank.General : MonsterCombatRank.Soldier);

                MonsterTier mTier;
                string planetDisplayName;
                PlanetBiome biome;
                ElementType strongEl;
                ElementType weakEl;
                var drops = new List<MonsterDropEntry>();

                switch (def.MapId)
                {
                    case PlanetaryMonsterMapId.FerrumIX:
                        planetDisplayName = "Ferrum-IX";
                        biome = PlanetBiome.Volcanic;
                        strongEl = ElementType.Fire;
                        weakEl = ElementType.Water;
                        mTier = isApex ? MonsterTier.Tier4_Legendary : (isElite ? MonsterTier.Tier3_Epic : MonsterTier.Tier2_Rare);
                        drops.Add(D("drop_magma", isApex ? 0.95f : (isElite ? 0.78f : 0.62f), 1, isApex ? 3 : 2, 2));
                        drops.Add(D("ore_meteor", isApex ? 0.85f : (isElite ? 0.60f : 0.42f), 1, isApex ? 2 : 1, 3));
                        drops.Add(D("pot_fury_t2", isApex ? 0.55f : (isElite ? 0.36f : 0.24f), 1, 1, 3));
                        if (isElite || isApex)
                        {
                            drops.Add(D("eq_t3_hv_fortaleza", isApex ? 0.28f : 0.14f, 1, 1, 3));
                            drops.Add(D("ring_str_t3", isApex ? 0.26f : 0.12f, 1, 1, 3));
                        }
                        break;

                    case PlanetaryMonsterMapId.NoZero:
                        planetDisplayName = "Aetherion / Nó-Zero";
                        biome = PlanetBiome.Crystalline;
                        strongEl = ElementType.Cosmic;
                        weakEl = ElementType.Lightning;
                        mTier = isApex ? MonsterTier.Tier4_Legendary : (isElite ? MonsterTier.Tier3_Epic : MonsterTier.Tier2_Rare);
                        drops.Add(D("ore_crystal", isApex ? 0.95f : (isElite ? 0.80f : 0.65f), 1, isApex ? 3 : 2, 2));
                        drops.Add(D("drop_void", isApex ? 0.85f : (isElite ? 0.62f : 0.44f), 1, isApex ? 2 : 1, 3));
                        drops.Add(D("pot_arcane_t2", isApex ? 0.55f : (isElite ? 0.36f : 0.24f), 1, 1, 3));
                        if (isElite || isApex)
                        {
                            drops.Add(D("eq_t3_lt_nebulosa", isApex ? 0.28f : 0.14f, 1, 1, 3));
                            drops.Add(D("ring_prot_t3", isApex ? 0.26f : 0.12f, 1, 1, 3));
                        }
                        break;

                    case PlanetaryMonsterMapId.MiragemDeVidro:
                        planetDisplayName = "Miragem de Vidro";
                        biome = PlanetBiome.Arid;
                        strongEl = ElementType.Light;
                        weakEl = ElementType.Dark;
                        mTier = isApex ? MonsterTier.Tier5_UltraLegendary : (isElite ? MonsterTier.Tier4_Legendary : MonsterTier.Tier3_Epic);
                        drops.Add(D("drop_void", isApex ? 0.95f : (isElite ? 0.80f : 0.64f), 1, isApex ? 3 : 2, 3));
                        drops.Add(D("ore_meteor", isApex ? 0.85f : (isElite ? 0.64f : 0.45f), 1, isApex ? 2 : 1, 3));
                        drops.Add(D("pot_crit_t1", isApex ? 0.58f : (isElite ? 0.40f : 0.26f), 1, 1, 3));
                        if (isElite || isApex)
                        {
                            drops.Add(D("eq_t4_md_equilibrio", isApex ? 0.28f : 0.14f, 1, 1, 4));
                            drops.Add(D("ring_int_t4", isApex ? 0.26f : 0.12f, 1, 1, 4));
                        }
                        break;

                    case PlanetaryMonsterMapId.SelvaVyr:
                        planetDisplayName = "Selva de Vyr";
                        biome = PlanetBiome.Temperate;
                        strongEl = ElementType.Earth;
                        weakEl = ElementType.Fire;
                        mTier = isApex ? MonsterTier.Tier5_UltraLegendary : (isElite ? MonsterTier.Tier4_Legendary : MonsterTier.Tier4_Legendary);
                        drops.Add(D("drop_slime", isApex ? 0.95f : (isElite ? 0.82f : 0.66f), 1, isApex ? 3 : 2, 2));
                        drops.Add(D("ore_crystal", isApex ? 0.88f : (isElite ? 0.66f : 0.48f), 1, isApex ? 2 : 1, 3));
                        drops.Add(D("pot_panacea", isApex ? 0.58f : (isElite ? 0.40f : 0.26f), 1, isApex ? 2 : 1, 3));
                        if (isElite || isApex)
                        {
                            drops.Add(D("eq_t4_hv_santuario", isApex ? 0.28f : 0.14f, 1, 1, 4));
                            drops.Add(D("ring_dex_t4", isApex ? 0.26f : 0.12f, 1, 1, 4));
                        }
                        break;

                    case PlanetaryMonsterMapId.FendaDestrocos:
                        planetDisplayName = "Fenda dos Destroços";
                        biome = PlanetBiome.Crystalline;
                        strongEl = ElementType.Cosmic;
                        weakEl = ElementType.Lightning;
                        mTier = isApex ? MonsterTier.Tier6_UniqueCosmic : (isElite ? MonsterTier.Tier5_UltraLegendary : MonsterTier.Tier4_Legendary);
                        drops.Add(D("item_warp_fuel", isApex ? 0.95f : (isElite ? 0.78f : 0.62f), 1, isApex ? 3 : 2, 3));
                        drops.Add(D("drop_void", isApex ? 0.90f : (isElite ? 0.70f : 0.52f), 1, isApex ? 3 : 2, 4));
                        drops.Add(D("ore_meteor", isApex ? 0.88f : (isElite ? 0.66f : 0.46f), 1, isApex ? 2 : 1, 4));
                        if (isElite || isApex)
                        {
                            drops.Add(D("eq_t5_hv_monolito", isApex ? 0.26f : 0.14f, 1, 1, 5));
                            drops.Add(D("ring_str_t5", isApex ? 0.24f : 0.12f, 1, 1, 5));
                        }
                        break;

                    case PlanetaryMonsterMapId.EclipsePerpetuo:
                        planetDisplayName = "Santuário do Eclipse";
                        biome = PlanetBiome.Arid;
                        strongEl = ElementType.Dark;
                        weakEl = ElementType.Light;
                        mTier = isApex ? MonsterTier.Tier6_UniqueCosmic : (isElite ? MonsterTier.Tier5_UltraLegendary : MonsterTier.Tier5_UltraLegendary);
                        drops.Add(D("drop_void", isApex ? 0.95f : (isElite ? 0.84f : 0.68f), 1, isApex ? 3 : 2, 4));
                        drops.Add(D("pot_reflect_veil", isApex ? 0.62f : (isElite ? 0.42f : 0.28f), 1, isApex ? 2 : 1, 5));
                        drops.Add(D("eq_t5_md_infinito", isApex ? 0.26f : (isElite ? 0.16f : 0.08f), 1, 1, 5));
                        if (isElite || isApex)
                        {
                            drops.Add(D("ring_int_t5", isApex ? 0.24f : 0.14f, 1, 1, 5));
                            drops.Add(D("eq_t6_lt_luz_zero", isApex ? 0.18f : 0.08f, 1, 1, 6));
                        }
                        break;

                    case PlanetaryMonsterMapId.MarDeNevoa:
                    default:
                        planetDisplayName = "Mar de Névoa";
                        biome = PlanetBiome.Oceanic;
                        strongEl = ElementType.Lightning;
                        weakEl = ElementType.Earth;
                        mTier = isApex ? MonsterTier.Tier6_UniqueCosmic : (isElite ? MonsterTier.Tier5_UltraLegendary : MonsterTier.Tier5_UltraLegendary);
                        drops.Add(D("ore_crystal", isApex ? 0.98f : (isElite ? 0.86f : 0.70f), 1, isApex ? 4 : 2, 4));
                        drops.Add(D("drop_void", isApex ? 0.94f : (isElite ? 0.78f : 0.60f), 1, isApex ? 3 : 2, 4));
                        drops.Add(D("pot_mana_rare", isApex ? 0.62f : (isElite ? 0.44f : 0.28f), 1, isApex ? 2 : 1, 5));
                        if (isElite || isApex)
                        {
                            drops.Add(D("eq_t5_md_infinito", isApex ? 0.26f : 0.15f, 1, 1, 5));
                            drops.Add(D("ring_prot_t6", isApex ? 0.20f : 0.10f, 1, 1, 6));
                        }
                        break;
                }

                result.Add(new BestiaryMonsterEntry
                {
                    SpeciesId = def.SpeciesId,
                    Name = def.NamePt,
                    PlanetId = def.PlanetId,
                    PlanetDisplayName = planetDisplayName,
                    Biome = biome,
                    MinLevel = def.MinLevel,
                    MaxLevel = def.MaxLevel,
                    Tier = mTier,
                    Rank = rank,
                    IsBoss = isApex,
                    ModelAssetId = def.SpeciesId,
                    Behavior = def.PreferredCombatRangeMeters > 5.5f
                        ? MonsterBehaviorType.Artillery
                        : MonsterBehaviorType.Aggressive,
                    StrongElement = strongEl,
                    WeakElement = weakEl,
                    HabitatNote = def.HabitatNotePt,
                    PortraitResourcePath = def.PortraitResourcePath,
                    Concept3DResourcePath = def.PortraitResourcePath,
                    Drops = drops,
                    Skills = ConvertPlanetarySkills(def.Skills)
                });
            }
            return result;
        }

        public static string ResolveCanonicalSpeciesId(string speciesId)
        {
            EnsureInitialized();
            if (string.IsNullOrWhiteSpace(speciesId)) return string.Empty;
            string clean = speciesId.Trim();
            return _speciesAliases.TryGetValue(clean, out string canonical) ? canonical : clean;
        }

        public static BestiaryMonsterEntry GetMonster(string speciesId)
        {
            EnsureInitialized();
            if (string.IsNullOrWhiteSpace(speciesId)) return null;
            return _byId.TryGetValue(speciesId.Trim(), out var e) ? e : null;
        }

        public static List<BestiaryMonsterEntry> GetMonstersForPlanet(string planetId)
        {
            EnsureInitialized();
            var list = new List<BestiaryMonsterEntry>();
            for (int i = 0; i < _entries.Count; i++)
            {
                if (string.Equals(_entries[i].PlanetId, planetId, StringComparison.OrdinalIgnoreCase))
                    list.Add(_entries[i]);
            }
            return list;
        }

        public static PlanetBestiarySummary GetPlanetSummary(string planetId)
        {
            EnsureInitialized();
            var monsters = GetMonstersForPlanet(planetId);
            if (monsters.Count == 0) return null;

            var summary = new PlanetBestiarySummary
            {
                PlanetId = planetId,
                PlanetName = monsters[0].PlanetDisplayName,
                Biome = monsters[0].Biome,
                MinLevel = int.MaxValue,
                MaxLevel = 0,
                Monsters = monsters
            };

            var tierSet = new HashSet<MonsterTier>();
            var dropSetByTier = new Dictionary<EquipmentRarityTier, HashSet<string>>();

            for (int i = 0; i < monsters.Count; i++)
            {
                var m = monsters[i];
                if (m.MinLevel < summary.MinLevel) summary.MinLevel = m.MinLevel;
                if (m.MaxLevel > summary.MaxLevel) summary.MaxLevel = m.MaxLevel;
                tierSet.Add(m.Tier);

                if (m.Drops == null) continue;
                for (int d = 0; d < m.Drops.Count; d++)
                {
                    var drop = m.Drops[d];
                    if (string.IsNullOrWhiteSpace(drop.ItemId)) continue;
                    EquipmentRarityTier tier = ResolveDropTier(drop);
                    if (!dropSetByTier.TryGetValue(tier, out var set))
                    {
                        set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                        dropSetByTier[tier] = set;
                    }
                    set.Add(drop.ItemId);
                }
            }

            foreach (MonsterTier t in Enum.GetValues(typeof(MonsterTier)))
            {
                if (tierSet.Contains(t))
                    summary.PresentMonsterTiers.Add(t);
            }

            foreach (EquipmentRarityTier rt in Enum.GetValues(typeof(EquipmentRarityTier)))
            {
                if (dropSetByTier.TryGetValue(rt, out var ids) && ids.Count > 0)
                    summary.GeneralDropsByTier[rt] = new List<string>(ids);
            }

            return summary;
        }

        public static EquipmentRarityTier ResolveDropTier(MonsterDropEntry drop)
        {
            if (drop == null) return EquipmentRarityTier.Normal;
            var def = ItemCatalog.Get(drop.ItemId);
            if (def != null && BossUniqueItemRules.IsBossExclusive(def))
                return EquipmentRarityTier.BossUnique;
            if (def != null && def.Category == ItemCategory.Equipment && (int)def.RarityTier >= 1)
                return def.RarityTier;
            return drop.DisplayTier;
        }

        public static string GetMonsterTierLabel(MonsterTier tier)
        {
            switch (tier)
            {
                case MonsterTier.Tier1_Normal: return "T1 · Normal";
                case MonsterTier.Tier2_Rare: return "T2 · Raro";
                case MonsterTier.Tier3_Epic: return "T3 · Épico";
                case MonsterTier.Tier4_Legendary: return "T4 · Lendário";
                case MonsterTier.Tier5_UltraLegendary: return "T5 · Ultra Lendário";
                case MonsterTier.Tier6_UniqueCosmic: return "T6★ · Único Cósmico";
                default: return "T1 · Normal";
            }
        }

        public static string GetRarityTierLabel(EquipmentRarityTier tier)
        {
            switch (tier)
            {
                case EquipmentRarityTier.Normal: return "TIER 1 · NORMAL";
                case EquipmentRarityTier.Rare: return "TIER 2 · RARO";
                case EquipmentRarityTier.Epic: return "TIER 3 · ÉPICO";
                case EquipmentRarityTier.Legendary: return "TIER 4 · LENDÁRIO";
                case EquipmentRarityTier.UltraLegendary: return "TIER 5 · ULTRA LENDÁRIO";
                case EquipmentRarityTier.Unique: return "TIER 6★ · ÚNICO";
                case EquipmentRarityTier.BossUnique: return "★ ÚNICO DE CHEFE";
                default: return "TIER 1 · NORMAL";
            }
        }

        public static string GetMonsterRankLabel(MonsterCombatRank rank)
        {
            switch (rank)
            {
                case MonsterCombatRank.Soldier:    return "SOLDADO";
                case MonsterCombatRank.General:    return "GENERAL";
                case MonsterCombatRank.UniqueBoss: return "ÚNICO (BOSS)";
                default:                           return "SOLDADO";
            }
        }

        public static float GetRankDropChanceMultiplier(MonsterCombatRank rank)
        {
            switch (rank)
            {
                case MonsterCombatRank.General:    return 1.85f; // General: drops bem melhores!
                case MonsterCombatRank.UniqueBoss: return 2.50f; // Único (BOSS): drops superiores garantidos!
                default:                           return 1.00f;
            }
        }

        /// <summary>
        /// Motor oficial de Drop Chance ponderada por monstro:
        /// avalia cada item da lista de possíveis drops com bônus de patente (Soldado / General / Único) + bônus de sorte.
        /// </summary>
        public static List<RolledDropResult> RollMonsterDrops(string speciesId, Random rng, float luckMultiplier = 1.0f)
            => RollMonsterDrops(speciesId, rng, luckMultiplier, 0, null);

        /// <summary>
        /// Versão consciente de nível (t670u). Com <paramref name="monsterLevel"/> &gt; 0, o equipamento deixa de ser rolado item a item
        /// e passa pela regra única <see cref="MonsterEquipmentDropRules"/> (Nv.1: nenhum; Nv.2+: chance por nível; General/Único: garantido).
        /// Consumíveis/materiais seguem a tabela da espécie. <paramref name="rankOverride"/> cobre espécies sem entrada no Bestiário (ex.: Vael-Mora).
        /// Com <paramref name="monsterLevel"/> &lt;= 0 mantém o comportamento legado.
        /// </summary>
        public static List<RolledDropResult> RollMonsterDrops(string speciesId, Random rng, float luckMultiplier, int monsterLevel, MonsterCombatRank? rankOverride)
        {
            EnsureInitialized();
            var results = new List<RolledDropResult>();
            var entry = GetMonster(speciesId);
            if (entry == null)
                entry = GetPlanetaryMonster(speciesId);
            bool levelAware = monsterLevel > 0;
            if (!levelAware && (entry == null || entry.Drops == null || entry.Drops.Count == 0))
                return results;

            Random safeRng = rng ?? new Random();
            MonsterCombatRank rank = rankOverride ?? (entry != null ? entry.Rank : MonsterCombatRank.Soldier);
            bool allowBossUnique = BossUniqueItemRules.CanDropFromMonster(entry, rankOverride);
            float mult = KillDropRules.ComputeChanceMultiplier(luckMultiplier, rank); // taxa base × (Sorte de quem matou × patente)

            if (entry != null && entry.Drops != null)
            {
                for (int i = 0; i < entry.Drops.Count; i++)
                {
                    var d = entry.Drops[i];
                    if (d == null || string.IsNullOrWhiteSpace(d.ItemId)) continue;
                    if (!allowBossUnique && BossUniqueItemRules.IsBossExclusive(d.ItemId)) continue; // BossUnique NUNCA dropa de mobs comuns/elites!
                    if (levelAware && MonsterEquipmentDropRules.IsEquipmentItem(d.ItemId)) continue; // equipamento: regra única abaixo
                    double effectiveChance = Math.Min(1.0, d.DropChance * mult);
                    if (safeRng.NextDouble() <= effectiveChance)
                    {
                        int minQ = Math.Max(1, d.MinQty);
                        int maxQ = Math.Max(minQ, d.MaxQty);
                        int qty = minQ == maxQ ? minQ : safeRng.Next(minQ, maxQ + 1);
                        results.Add(new RolledDropResult
                        {
                            ItemId = d.ItemId,
                            Quantity = qty,
                            RarityTier = ResolveDropTier(d)
                        });
                    }
                }
            }

            if (levelAware)
            {
                var seenIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                for (int i = 0; i < results.Count; i++)
                    seenIds.Add(results[i].ItemId);

                var eqDrops = MonsterEquipmentDropRules.RollEquipment(entry, monsterLevel, rank, safeRng, luckMultiplier);
                for (int i = 0; i < eqDrops.Count; i++)
                {
                    if (seenIds.Add(eqDrops[i].ItemId))
                        results.Add(eqDrops[i]);
                }

                if (rank == MonsterCombatRank.UniqueBoss)
                {
                    var gemDrops = MonsterEquipmentDropRules.RollBossBonusGems(entry, monsterLevel, safeRng, seenIds, luckMultiplier);
                    for (int i = 0; i < gemDrops.Count; i++)
                    {
                        if (seenIds.Add(gemDrops[i].ItemId))
                            results.Add(gemDrops[i]);
                    }
                }

                var bpDrop = PlanetDiscover.Core.Cosmos.ShipBlueprintDropRules.RollMonsterBlueprintDrop(monsterLevel, rank, safeRng, luckMultiplier);
                if (bpDrop != null && seenIds.Add(bpDrop.ItemId))
                    results.Add(bpDrop);
                return results;
            }

            // General e Único (BOSS) garantem pelo menos 1 drop de qualidade elevada se a rolagem padrão vier vazia
            if ((rank == MonsterCombatRank.General || rank == MonsterCombatRank.UniqueBoss) && results.Count == 0)
            {
                MonsterDropEntry best = null;
                for (int i = entry.Drops.Count - 1; i >= 0; i--)
                {
                    var cand = entry.Drops[i];
                    if (cand == null || string.IsNullOrWhiteSpace(cand.ItemId)) continue;
                    if (!allowBossUnique && BossUniqueItemRules.IsBossExclusive(cand.ItemId)) continue;
                    best = cand;
                    break;
                }
                if (best != null)
                {
                    results.Add(new RolledDropResult
                    {
                        ItemId = best.ItemId,
                        Quantity = Math.Max(1, best.MinQty),
                        RarityTier = ResolveDropTier(best)
                    });
                }
            }

            return results;
        }

        public static void EnsureInitialized()
        {
            if (_initialized) return;
            _initialized = true;
            _entries.Clear();
            _byId.Clear();
            _speciesAliases.Clear();

            // 01. TERRA NOVA (Lv. 1–10 · T1–T2)
            Add("slime_sprout", "Slime Broto", "planet_terra_verde", "Terra Nova", PlanetBiome.Temperate, 1, 5, MonsterTier.Tier1_Normal, false,
                MonsterBehaviorType.Aggressive, ElementType.Water, ElementType.Fire, "Florestas úmidas da colônia inicial.",
                D("drop_slime", 0.85f, 1, 2, 1), D("pot_heal", 0.35f, 1, 1, 1), D("seed_turnip", 0.30f, 1, 1, 1), D("ring_sta_t1", 0.08f, 1, 1, 1));
            Add("mecha_raccoon_scrapper", "Guaxinim-Sucateiro Mecânico", "planet_terra_verde", "Terra Nova", PlanetBiome.Temperate, 3, 7, MonsterTier.Tier1_Normal, false,
                MonsterBehaviorType.Flanker, ElementType.Lightning, ElementType.Earth, "Ronda destroços metálicos nos arredores da base.",
                D("ore_iron", 0.70f, 1, 2, 1), D("item_animal_feed", 0.35f, 1, 1, 1), D("eq_t1_lt_espectro", 0.10f, 1, 1, 1), D("neck_suc_rush_t1", 0.06f, 1, 1, 1));
            Add("mecha_bee_sentinel", "Vespa-Drone Sentinela", "planet_terra_verde", "Terra Nova", PlanetBiome.Temperate, 5, 9, MonsterTier.Tier2_Rare, false,
                MonsterBehaviorType.Artillery, ElementType.Wind, ElementType.Lightning, "Patrulha aérea com ferrão de plasma.",
                D("ore_iron", 0.75f, 1, 2, 1), D("pot_haste_t1", 0.28f, 1, 1, 2), D("ring_dex_t2", 0.10f, 1, 1, 2), D("neck_ati_focused_shot_t2", 0.07f, 1, 1, 2));
            Add("shroom_warden_alpha", "Guardião Micélio Alfa", "planet_terra_verde", "Terra Nova", PlanetBiome.Temperate, 8, 10, MonsterTier.Tier2_Rare, true,
                MonsterBehaviorType.Support, ElementType.Earth, ElementType.Fire, "Chefe territorial dos bosques bioluminescentes.",
                D("item_fertilizer", 0.90f, 1, 2, 1), D("pot_vital_regen", 0.45f, 1, 1, 2), D("eq_t2_md_vanguarda", 0.22f, 1, 1, 2), D("ring_prot_t2", 0.18f, 1, 1, 2), D("neck_ter_spore_mist_t2", 0.15f, 1, 1, 2),
                DBoss(BossUniqueItemRules.AnelMicelioSoberanoId, 0.35f));

            // 02. KHAR-DÛN — CAPÍTULO I (Lv. 1–15 · Patentes: Soldado, General e Único!)
            Add("khardun_scout_weak", "Batedor Fraco da Horda", "planet_khardun", "Khar-Dûn", PlanetBiome.Arid, 1, 3, MonsterTier.Tier1_Normal, false,
                MonsterBehaviorType.Aggressive, ElementType.Earth, ElementType.Ice, "Soldado comum que saqueia destroços da nave caída na cratera.",
                D("ore_iron", 0.80f, 1, 2, 1), D("pot_heal", 0.45f, 1, 1, 1), D("eq_t1_md_explorador", 0.12f, 1, 1, 1), D("neck_skill_basic_strike_t1", 0.08f, 1, 1, 1));
            Add("khardun_scout_strong", "Batedor Pesado da Horda", "planet_khardun", "Khar-Dûn", PlanetBiome.Arid, 2, MapDepthLevelRules.CenarioCMaxNormalLevel, MonsterTier.Tier2_Rare, false,
                MonsterBehaviorType.Aggressive, ElementType.Earth, ElementType.Water, "Soldado veterano treinado por Valerius Korr.",
                D("ore_iron", 0.85f, 1, 2, 1), D("pot_iron_t1", 0.40f, 1, 1, 2), D("eq_t2_hv_colosso", 0.14f, 1, 1, 2), D("ring_str_t2", 0.11f, 1, 1, 2), D("neck_van_break_armor_t2", 0.08f, 1, 1, 2));
            Add("cavern_stone_monster", "Monstro de Pedra da Caverna", "planet_khardun", "Khar-Dûn", PlanetBiome.Crystalline, 3, 5, MonsterTier.Tier2_Rare, false,
                MonsterBehaviorType.Aggressive, ElementType.Earth, ElementType.Wind, "Soldado de pedra que despenca do teto quando o selo dos 4 pilares falha.",
                D("ore_crystal", 0.75f, 1, 2, 2), D("pot_heal_high", 0.35f, 1, 1, 2), D("eq_t2_hv_aegis", 0.15f, 1, 1, 2), D("neck_skill_shield_bash_t2", 0.10f, 1, 1, 2));
            AddWithRank("monster_colosso_pedra_general", "Colosso de Pedra da Crosta", "planet_khardun", "Khar-Dûn", PlanetBiome.Crystalline, 4, 6, MonsterTier.Tier2_Rare, MonsterCombatRank.General, "monster_colosso_pedra_general",
                MonsterBehaviorType.Aggressive, ElementType.Earth, ElementType.Ice, "GENERAL de pedra vulcânica com núcleo carmesim: luta muito mais difícil e drops superiores nas raízes de Khar-Dûn.",
                D("ore_crystal", 0.95f, 2, 3, 2), D("pot_heal_high", 0.65f, 1, 2, 2), D("pot_mana", 0.50f, 1, 2, 2), D("eq_t2_hv_colosso", 0.34f, 1, 1, 2), D("ring_prot_t2", 0.28f, 1, 1, 2), D("neck_van_break_armor_t2", 0.22f, 1, 1, 2));
            AddWithRank(KharDunCrabRules.ScarabGeneralSpeciesId, KharDunCrabRules.ScarabGeneralDisplayName, "planet_khardun", "Khar-Dûn", PlanetBiome.Crystalline, 4, 6, MonsterTier.Tier2_Rare, MonsterCombatRank.General, KharDunCrabRules.ScarabGeneralAssetId,
                MonsterBehaviorType.Aggressive, ElementType.Earth, ElementType.Fire, "GENERAL escaravelho de carapaça óssea das galerias profundas: mais resistente e letal que os monstros comuns da caverna, com mandíbulas trituradoras e drops de General.",
                D("ore_crystal", 0.95f, 2, 3, 2), D("pot_heal_high", 0.60f, 1, 2, 2), D("pot_iron_t1", 0.45f, 1, 1, 2), D("eq_t2_hv_aegis", 0.32f, 1, 1, 2), D("ring_str_t2", 0.26f, 1, 1, 2), D("neck_van_break_armor_t2", 0.20f, 1, 1, 2));
            // Caranguejo comum das cavernas (modelo monster_devorador_crosta): espécie e drops próprios no mapa de Khar-Dûn.
            AddWithRank(KharDunCrabRules.CommonCrabSpeciesId, KharDunCrabRules.CommonCrabDisplayName, "planet_khardun", "Khar-Dûn", PlanetBiome.Arid, 1, 5, MonsterTier.Tier1_Normal, MonsterCombatRank.Soldier, KharDunCrabRules.CommonCrabAssetId,
                MonsterBehaviorType.Aggressive, ElementType.Fire, ElementType.Water, "Caranguejo de carapaça vulcânica com rachaduras de lava; anda de lado pelas galerias e ataca com as pinças.",
                D("ore_iron", 0.80f, 1, 2, 1), D("pot_heal", 0.40f, 1, 1, 1), D("ore_crystal", 0.25f, 1, 1, 1), D("eq_t1_md_explorador", 0.08f, 1, 1, 1));
            // Lobo de Magma da Crosta (modelo monster_besta_crosta): espécie e drops próprios (antes caía em Batedor Pesado da Horda no Cenário C).
            AddWithRank(KharDunLavaWolfRules.WolfSpeciesId, KharDunLavaWolfRules.WolfDisplayName, "planet_khardun", "Khar-Dûn", PlanetBiome.Arid, 2, 11, MonsterTier.Tier2_Rare, MonsterCombatRank.Soldier, KharDunLavaWolfRules.WolfAssetId,
                MonsterBehaviorType.Aggressive, ElementType.Fire, ElementType.Water, "Besta quadrúpede de crosta vulcânica com chaminés de lava no dorso; cospe bolas de fogo à distância e dispara Rajada de Magma.",
                D("ore_iron", 0.78f, 1, 2, 1), D("ore_crystal", 0.42f, 1, 2, 2), D("pot_heal", 0.45f, 1, 1, 1), D("eq_t1_md_explorador", 0.10f, 1, 1, 1));
            // Escorpião de Cristal das Dunas (área externa da 1ª fase — Khar-Dûn Cenário A)
            AddWithRank(KharDunCrabRules.CrystalScorpionSpeciesId, KharDunCrabRules.CrystalScorpionDisplayName, "planet_khardun", "Khar-Dûn", PlanetBiome.Arid, 2, 5, MonsterTier.Tier2_Rare, MonsterCombatRank.Soldier, KharDunCrabRules.CrystalScorpionAssetId,
                MonsterBehaviorType.Flanker, ElementType.Cosmic, ElementType.Fire, "Escorpião blindado branco e dourado com ferrão de cristal ciano que patrulha as dunas e ravinas externas de Khar-Dûn.",
                D("ore_crystal", 0.65f, 1, 2, 2), D("ore_iron", 0.72f, 1, 2, 1), D("pot_heal", 0.42f, 1, 1, 1), D("eq_t1_md_explorador", 0.11f, 1, 1, 1));
            // Besouro de Cristal das profundezas da caverna (antes do Boss) + Mini-Chefe Alfa (+4 níveis, gigante, dropa Super Baú garantido!)
            AddWithRank(KharDunCrabRules.CrystalBeetleSpeciesId, KharDunCrabRules.CrystalBeetleDisplayName, "planet_khardun", "Khar-Dûn", PlanetBiome.Crystalline, 8, 9, MonsterTier.Tier2_Rare, MonsterCombatRank.Soldier, KharDunCrabRules.CrystalBeetleAssetId,
                MonsterBehaviorType.Aggressive, ElementType.Earth, ElementType.Lightning, "Besouro rinoceronte de carapaça estelar e cristal ametista pulsante nas galerias mais profundas de Khar-Dûn antes da Cidadela do Boss.",
                D("ore_crystal", 0.88f, 1, 3, 2), D("pot_heal_high", 0.45f, 1, 1, 2), D("eq_t2_hv_aegis", 0.16f, 1, 1, 2), D("ring_prot_t2", 0.14f, 1, 1, 2));
            AddWithRank(KharDunCrabRules.CrystalBeetleBroodSpeciesId, KharDunCrabRules.CrystalBeetleBroodDisplayName, "planet_khardun", "Khar-Dûn", PlanetBiome.Crystalline, KharDunCrabRules.CrystalBeetleBroodMinLevel, KharDunCrabRules.CrystalBeetleBroodMaxLevel, MonsterTier.Tier1_Normal, MonsterCombatRank.Soldier, KharDunCrabRules.CrystalBeetleAssetId,
                MonsterBehaviorType.Aggressive, ElementType.Earth, ElementType.Lightning, "Filhotes menores do Besouro de Cristal Alfa que circulam em bando pela arena profunda antes da Cidadela do Boss; ágeis, porém bem mais frágeis que o Alfa.",
                D("ore_crystal", 0.45f, 1, 1, 1), D("pot_heal", 0.25f, 1, 1, 1));
            AddWithRank(KharDunCrabRules.CrystalBeetleAlphaSpeciesId, KharDunCrabRules.CrystalBeetleAlphaDisplayName, "planet_khardun", "Khar-Dûn", PlanetBiome.Crystalline, 13, 13, MonsterTier.Tier3_Epic, MonsterCombatRank.General, KharDunCrabRules.CrystalBeetleAssetId,
                MonsterBehaviorType.Aggressive, ElementType.Earth, ElementType.Lightning, "MINI-CHEFE colossal (+4 níveis acima dos monstros das profundezas) guardando a entrada final antes do Boss: chifre de obsidiana, núcleo cristalino ametista e drop garantido de Super Baú do Tesouro.",
                D("ore_crystal", 1.00f, 3, 5, 2), D("pot_heal_high", 0.75f, 1, 2, 2), D("pot_mana", 0.60f, 1, 2, 2),
                D("eq_t3_hv_basalto", 0.34f, 1, 1, 3), D("ring_str_t2", 0.30f, 1, 1, 2), D("neck_van_break_armor_t2", 0.26f, 1, 1, 2));
            AddWithRank("khardun_crust_devourer", "Colosso Caranguejo Cósmico das Espadas", "planet_khardun", "Khar-Dûn", PlanetBiome.Arid, 6, 10, MonsterTier.Tier3_Epic, MonsterCombatRank.UniqueBoss, "boss_colosso_caranguejo_cosmico",
                MonsterBehaviorType.Aggressive, ElementType.Earth, ElementType.Lightning, "BOSS ÚNICO da 1ª Fase: caranguejo cósmico gigante meio biológico, meio cristal, com espadas de guerreiros caídos cravadas nas costas.",
                D("ore_crystal", 1.00f, 2, 4, 2), D("pot_heal_high", 0.70f, 1, 2, 2), D("pot_mana", 0.55f, 1, 2, 2), D("pot_iron_t1", 0.40f, 1, 1, 2),
                D("w1m_t3_katana_prisma", 0.24f, 1, 1, 3), D("w1m_t2_sabre_foton", 0.28f, 1, 1, 2), D("esc_t3_egide_obsidiana", 0.24f, 1, 1, 3),
                D("eq_t3_hv_basalto", 0.24f, 1, 1, 3), D("eq_t3_md_horizonte", 0.24f, 1, 1, 3), D("eq_t3_lt_nebulosa", 0.24f, 1, 1, 3),
                D("ring_prot_t3", 0.24f, 1, 1, 3), D("neck_leg_orl_armor_shatter_t3", 0.20f, 1, 1, 3),
                DBoss(BossUniqueItemRules.CoracaoMagmaColossoId, 0.55f), DBoss(BossUniqueItemRules.LaminaCarapacaColossoId, 0.45f));

            // 03. VAEL-MORA / OCEANIA PRIME — CAPÍTULO II (Lv. 12–24 · T1–T3)
            Add("tide_weaver", "Tecelão das Marés", "planet_oceania", "Vael-Mora / Oceania Prime", PlanetBiome.Oceanic, 12, 17, MonsterTier.Tier1_Normal, false,
                MonsterBehaviorType.Support, ElementType.Water, ElementType.Lightning, "Controla correntes bioluminescentes nos pântanos.",
                D("drop_slime", 0.75f, 1, 2, 1), D("seed_moonwheat", 0.45f, 1, 1, 1), D("pot_heal", 0.40f, 1, 1, 1), D("ring_int_t2", 0.09f, 1, 1, 2));
            Add("mecha_frog_marsh", "Anfíbio-Meca do Pântano", "planet_oceania", "Vael-Mora / Oceania Prime", PlanetBiome.Oceanic, 14, 19, MonsterTier.Tier2_Rare, false,
                MonsterBehaviorType.Flanker, ElementType.Water, ElementType.Ice, "Salta sobre espelhos d'água ácidos em emboscada.",
                D("drop_slime", 0.80f, 1, 2, 1), D("pot_arcane_t1", 0.32f, 1, 1, 2), D("eq_t2_lt_plasma", 0.12f, 1, 1, 2), D("neck_ter_tidal_t2", 0.08f, 1, 1, 2));
            Add("mecha_flamingo_prism", "Flamingo-Prisma Vítreo", "planet_oceania", "Vael-Mora / Oceania Prime", PlanetBiome.Oceanic, 16, 22, MonsterTier.Tier2_Rare, false,
                MonsterBehaviorType.Artillery, ElementType.Light, ElementType.Dark, "Refrata feixes solares através das asas de vidro.",
                D("ore_crystal", 0.70f, 1, 2, 2), D("pot_crit_t1", 0.30f, 1, 1, 2), D("ring_dex_t2", 0.14f, 1, 1, 2), D("neck_lum_restore_t2", 0.09f, 1, 1, 2));
            Add("vaelmora_glass_hydra", "Leviatã de Vidro de Vael-Mora", "planet_oceania", "Vael-Mora / Oceania Prime", PlanetBiome.Oceanic, 20, 24, MonsterTier.Tier3_Epic, true,
                MonsterBehaviorType.Artillery, ElementType.Water, ElementType.Lightning, "Chefe prismático das águas vítreas de Vael-Mora.",
                D("ore_crystal", 0.95f, 2, 3, 2), D("eq_t3_lt_lamina_luz", 0.26f, 1, 1, 3), D("ring_int_t3", 0.20f, 1, 1, 3), D("neck_leg_pal_nova_t3", 0.15f, 1, 1, 3),
                DBoss(BossUniqueItemRules.ColarEspelhoLeviataId, 0.40f));
            AddWithRank("vaelmora_aracnideoosseo", "Aracnídeo Ósseo", "planet_oceania", "Vael-Mora / Oceania Prime", PlanetBiome.Oceanic, 15, 18, MonsterTier.Tier2_Rare, MonsterCombatRank.Soldier, "mob_aracnideo_osseo",
                MonsterBehaviorType.Flanker, ElementType.Earth, ElementType.Fire, "Predador aracnídeo de exoesqueleto fóssil que ronda a Grande Caverna da Serpente; dispara Teia Venenosa e salta com presas ósseas.",
                D("ore_crystal", 0.72f, 1, 2, 2), D("drop_slime", 0.65f, 1, 2, 1), D("pot_heal", 0.38f, 1, 1, 2), D("ring_dex_t2", 0.12f, 1, 1, 2));
            AddWithRank("vaelmora_aracnideovenenocaverna", "Matriarca Abissal", "planet_oceania", "Vael-Mora / Oceania Prime", PlanetBiome.Oceanic, 16, 19, MonsterTier.Tier3_Epic, MonsterCombatRank.General, "mob_aracnideo_veneno",
                MonsterBehaviorType.Artillery, ElementType.Dark, ElementType.Light, "Elite couraçada de obsidiana e veios de veneno esmeralda da Grande Caverna da Serpente; convoca Erupção de Espinhos Ósseos e Rajada de Ácido tripla.",
                D("ore_crystal", 0.92f, 2, 3, 2), D("pot_arcane_t1", 0.45f, 1, 1, 2), D("eq_t2_md_cronos", 0.16f, 1, 1, 2), D("ring_int_t2", 0.15f, 1, 1, 2));

            // 04. FERRUM-IX — CAPÍTULO III (Lv. 22–34 · T2–T3)
            Add("ferrum_slag_hound", "Cão de Escória Industrial", "planet_ferrum", "Ferrum-IX", PlanetBiome.Volcanic, 22, 27, MonsterTier.Tier2_Rare, false,
                MonsterBehaviorType.Aggressive, ElementType.Fire, ElementType.Water, "Fera cibernética das fundições de Ferrum-IX.",
                D("ore_iron", 0.80f, 1, 3, 1), D("drop_magma", 0.55f, 1, 2, 2), D("pot_fury_t1", 0.28f, 1, 1, 2), D("ring_str_t2", 0.12f, 1, 1, 2));
            Add("ferrum_smog_drone", "Drone de Fumaça Ácida", "planet_ferrum", "Ferrum-IX", PlanetBiome.Volcanic, 24, 29, MonsterTier.Tier2_Rare, false,
                MonsterBehaviorType.Support, ElementType.Earth, ElementType.Lightning, "Espalha névoa tóxica nas cúpulas industriais.",
                D("item_warp_fuel", 0.60f, 1, 1, 2), D("pot_panacea", 0.35f, 1, 1, 2), D("eq_t2_md_cronos", 0.12f, 1, 1, 2), D("neck_alq_acid_flask_t2", 0.09f, 1, 1, 2));
            Add("ferrum_rail_trooper", "Soldado Balístico da Ordem", "planet_ferrum", "Ferrum-IX", PlanetBiome.Volcanic, 27, 32, MonsterTier.Tier3_Epic, false,
                MonsterBehaviorType.Artillery, ElementType.Lightning, ElementType.Earth, "Tropa pesada de canhão magnético da Ordem Crepuscular.",
                D("ore_meteor", 0.65f, 1, 2, 3), D("pot_fury_t2", 0.30f, 1, 1, 3), D("eq_t3_hv_fortaleza", 0.14f, 1, 1, 3), D("neck_ati_armor_pierce_t3", 0.09f, 1, 1, 3));
            Add("ferrum_iron_general", "General Blindado Kargos", "planet_ferrum", "Ferrum-IX", PlanetBiome.Volcanic, 30, 34, MonsterTier.Tier3_Epic, true,
                MonsterBehaviorType.Aggressive, ElementType.Fire, ElementType.Ice, "Chefe comandante das fábricas de guerra de Ferrum-IX.",
                D("ore_meteor", 1.00f, 2, 3, 3), D("eq_t3_hv_fortaleza", 0.30f, 1, 1, 3), D("ring_str_t3", 0.22f, 1, 1, 3), D("neck_leg_mus_seal_t3", 0.16f, 1, 1, 3),
                DBoss(BossUniqueItemRules.EscudoFornalhaKargosId, 0.40f));

            // 05. AETHERION / NÓ-ZERO — CAPÍTULO IV (Lv. 30–44 · T2–T4)
            Add("crystal_crab", "Caranguejo-Cristal", "planet_cristal", "Aetherion / Nó-Zero", PlanetBiome.Crystalline, 30, 36, MonsterTier.Tier2_Rare, false,
                MonsterBehaviorType.Flanker, ElementType.Cosmic, ElementType.Lightning, "Carapaça de safira que refrata magias cósmicas.",
                D("ore_crystal", 0.80f, 1, 2, 2), D("pot_heal_high", 0.35f, 1, 1, 2), D("ring_prot_t2", 0.12f, 1, 1, 2), D("neck_skill_species_prism_shard_t2", 0.08f, 1, 1, 2));
            Add("nozero_loop_wraith", "Espectro de Loop Quântico", "planet_cristal", "Aetherion / Nó-Zero", PlanetBiome.Crystalline, 33, 39, MonsterTier.Tier3_Epic, false,
                MonsterBehaviorType.Artillery, ElementType.Cosmic, ElementType.Dark, "Entidade holográfica presa em ciclos de memória.",
                D("drop_void", 0.70f, 1, 2, 3), D("pot_arcane_t2", 0.32f, 1, 1, 3), D("eq_t3_lt_nebulosa", 0.14f, 1, 1, 3), D("neck_ora_chrono_dart_t3", 0.09f, 1, 1, 3));
            Add("monster_abyssal_paladin", "Paladino Abissal Alado", "planet_cristal", "Aetherion / Nó-Zero", PlanetBiome.Crystalline, 36, 42, MonsterTier.Tier3_Epic, false,
                MonsterBehaviorType.Flanker, ElementType.Dark, ElementType.Light, "Guardião alado que salta entre platôs cristalinos.",
                D("ore_crystal", 0.85f, 1, 2, 2), D("drop_void", 0.65f, 1, 2, 3), D("eq_t3_md_horizonte", 0.18f, 1, 1, 3), D("ring_prot_t3", 0.14f, 1, 1, 3), D("neck_cav_abis_t3", 0.10f, 1, 1, 3));
            Add("nozero_prism_architect", "Sentinela Prismática de Nó-Zero", "planet_cristal", "Aetherion / Nó-Zero", PlanetBiome.Crystalline, 40, 44, MonsterTier.Tier4_Legendary, true,
                MonsterBehaviorType.Artillery, ElementType.Cosmic, ElementType.Dark, "Chefe guardião geométrico da megaestrutura Nó-Zero.",
                D("ore_crystal", 1.00f, 2, 4, 2), D("w2r_t4_cajado_arcano_lendario", 0.18f, 1, 1, 4), D("eq_t4_md_constelacao", 0.24f, 1, 1, 4), D("neck_leg_mel_system_crash_t4", 0.15f, 1, 1, 4),
                DBoss(BossUniqueItemRules.DiademaPrismaNoZeroId, 0.40f));

            // 06. PYROS IV (Lv. 42–56 · T3–T4)
            Add("magma_stalker", "Predador Magma", "planet_vulcan", "Pyros IV", PlanetBiome.Volcanic, 42, 48, MonsterTier.Tier3_Epic, false,
                MonsterBehaviorType.Artillery, ElementType.Fire, ElementType.Water, "Caçador ígneo das caldeiras de Pyros IV.",
                D("drop_magma", 0.85f, 1, 2, 3), D("pot_ct", 0.35f, 1, 1, 2), D("seed_solarpepper", 0.30f, 1, 1, 2), D("ring_str_t3", 0.12f, 1, 1, 3), D("neck_arc_fire_t3", 0.09f, 1, 1, 3));
            Add("pyros_obsidian_hound", "Cérbero de Obsidiana", "planet_vulcan", "Pyros IV", PlanetBiome.Volcanic, 45, 51, MonsterTier.Tier3_Epic, false,
                MonsterBehaviorType.Aggressive, ElementType.Fire, ElementType.Ice, "Besta vulcânica tricéfala blindada em basalto.",
                D("drop_magma", 0.80f, 1, 2, 3), D("ore_meteor", 0.60f, 1, 2, 3), D("eq_t3_hv_basalto", 0.15f, 1, 1, 3), D("neck_skill_flare_burst_t3", 0.10f, 1, 1, 3));
            Add("pyros_ember_seraph", "Serafim das Brasas", "planet_vulcan", "Pyros IV", PlanetBiome.Volcanic, 48, 54, MonsterTier.Tier4_Legendary, false,
                MonsterBehaviorType.Artillery, ElementType.Fire, ElementType.Water, "Elemental solar de seis asas incandescentes.",
                D("ore_meteor", 0.75f, 1, 2, 3), D("pot_phoenix_serum", 0.28f, 1, 1, 4), D("eq_t4_lt_supernova", 0.14f, 1, 1, 4), D("w1m_t4_lamina_supernova", 0.09f, 1, 1, 4));
            Add("monster_mechanical_dragon", "Hidra Mecânica de ANU", "planet_vulcan", "Pyros IV", PlanetBiome.Volcanic, 52, 56, MonsterTier.Tier4_Legendary, true,
                MonsterBehaviorType.Aggressive, ElementType.Fire, ElementType.Ice, "Chefe relojoaria ancestral de 4 cabeças térmicas.",
                D("ore_meteor", 1.00f, 2, 4, 3), D("drop_magma", 0.95f, 2, 3, 3), D("w2m_t4_espada_solar_2m", 0.22f, 1, 1, 4), D("eq_t4_hv_tita_solar", 0.25f, 1, 1, 4), D("ring_prot_t4", 0.18f, 1, 1, 4), D("neck_arc_flare_t4", 0.16f, 1, 1, 4),
                DBoss(BossUniqueItemRules.NucleoRelojoeiroHidraId, 0.40f));

            // 07. KHARAK DUNA / MIRAGEM DE VIDRO — CAPÍTULO V (Lv. 54–68 · T3–T5)
            Add("void_beetle", "Besouro do Vazio", "planet_duna", "Kharak Duna / Miragem", PlanetBiome.Arid, 54, 60, MonsterTier.Tier3_Epic, false,
                MonsterBehaviorType.Flanker, ElementType.Lightning, ElementType.Cosmic, "Escaravelho gravitacional das dunas vitrificadas.",
                D("drop_void", 0.80f, 1, 2, 3), D("ore_meteor", 0.45f, 1, 2, 3), D("ring_dex_t3", 0.14f, 1, 1, 3), D("neck_skill_species_void_rift_t3", 0.10f, 1, 1, 3));
            Add("dune_photon_scorpion", "Escorpião-Fóton das Dunas", "planet_duna", "Kharak Duna / Miragem", PlanetBiome.Arid, 57, 63, MonsterTier.Tier4_Legendary, false,
                MonsterBehaviorType.Flanker, ElementType.Earth, ElementType.Ice, "Ferrão de laser concentrado escondido na areia de vidro.",
                D("ore_meteor", 0.75f, 1, 2, 3), D("pot_crit_t1", 0.40f, 1, 1, 3), D("eq_t4_md_equilibrio", 0.15f, 1, 1, 4), D("w2m_t4_alabarda_solar", 0.08f, 1, 1, 4));
            Add("monster_abyssal_eye", "Olho Abissal Flutuante", "planet_duna", "Kharak Duna / Miragem", PlanetBiome.Arid, 60, 66, MonsterTier.Tier4_Legendary, false,
                MonsterBehaviorType.Artillery, ElementType.Earth, ElementType.Wind, "Levita em platôs disparando raios petrificantes.",
                D("drop_void", 0.90f, 1, 2, 3), D("pot_ct", 0.55f, 1, 2, 3), D("eq_t4_lt_eclipse", 0.16f, 1, 1, 4), D("ring_int_t4", 0.15f, 1, 1, 4), D("neck_psi_petrify_t4", 0.11f, 1, 1, 4));
            Add("mirage_oracle_sphinx", "Esfinge de Vidro da Miragem", "planet_duna", "Kharak Duna / Miragem", PlanetBiome.Arid, 64, 68, MonsterTier.Tier5_UltraLegendary, true,
                MonsterBehaviorType.Artillery, ElementType.Light, ElementType.Dark, "Chefe guardiã dos espelhos psíquicos da Miragem de Vidro.",
                D("drop_void", 1.00f, 2, 3, 3), D("eq_t5_md_espiral", 0.22f, 1, 1, 5), D("ring_int_t5", 0.16f, 1, 1, 5), D("neck_leg_beo_shock_t5", 0.14f, 1, 1, 5),
                DBoss(BossUniqueItemRules.CoroaOraculoMiragemId, 0.40f));

            // 08. SELVA VENENOSA DE VYR — CAPÍTULO VI (Lv. 65–78 · T4–T5)
            Add("vyr_carnivore_bloom", "Planta Carnívora de Vyr", "planet_vyr", "Selva de Vyr", PlanetBiome.Temperate, 65, 71, MonsterTier.Tier4_Legendary, false,
                MonsterBehaviorType.Support, ElementType.Earth, ElementType.Fire, "Flora colossal que dissolve armaduras com néctar ácido.",
                D("drop_slime", 0.85f, 2, 3, 2), D("pot_panacea", 0.45f, 1, 2, 3), D("eq_t4_hv_santuario", 0.14f, 1, 1, 4), D("neck_alq_panacea_nova_t4", 0.10f, 1, 1, 4));
            Add("vyr_venom_stalker", "Predador de Esporos Ácidos", "planet_vyr", "Selva de Vyr", PlanetBiome.Temperate, 68, 74, MonsterTier.Tier4_Legendary, false,
                MonsterBehaviorType.Flanker, ElementType.Earth, ElementType.Wind, "Emboscador veloz camuflado na neblina bioluminescente.",
                D("drop_slime", 0.80f, 2, 3, 2), D("pot_haste_t1", 0.40f, 1, 1, 3), D("ring_dex_t4", 0.15f, 1, 1, 4), D("luv_t4_manoplas_ouro_solar", 0.09f, 1, 1, 4));
            Add("vyr_crystal_wyvern", "Serpe-Cristal de Vyr", "planet_vyr", "Selva de Vyr", PlanetBiome.Temperate, 71, 76, MonsterTier.Tier5_UltraLegendary, false,
                MonsterBehaviorType.Flanker, ElementType.Wind, ElementType.Lightning, "Dragão menor de asas esmeralda que rasga a copa tóxica.",
                D("ore_crystal", 0.90f, 2, 3, 3), D("eq_t5_lt_taquion", 0.16f, 1, 1, 5), D("wpn_ultra_meialua_runica", 0.08f, 1, 1, 5), D("neck_leg_rei_solar_breath_t5", 0.11f, 1, 1, 5));
            Add("vyr_bio_sovereign", "Soberana Bioluminescente de Vyr", "planet_vyr", "Selva de Vyr", PlanetBiome.Temperate, 74, 78, MonsterTier.Tier5_UltraLegendary, true,
                MonsterBehaviorType.Support, ElementType.Earth, ElementType.Fire, "Chefe matriz orgânica que rege toda a selva de Vyr.",
                D("pot_supreme_anu", 0.35f, 1, 1, 5), D("wpn_ultra_leques_eclipse", 0.18f, 1, 1, 5), D("eq_t5_hv_leviata", 0.22f, 1, 1, 5), D("ring_sta_t5", 0.18f, 1, 1, 5),
                DBoss(BossUniqueItemRules.ManoplasSoberanaVyrId, 0.40f));

            // 09. FENDA DOS DESTROÇOS — CAPÍTULO VII (Lv. 75–88 · T4–T6)
            Add("rift_corsair_raider", "Corsário da Fenda Dimensional", "planet_fenda", "Fenda dos Destroços", PlanetBiome.Crystalline, 75, 81, MonsterTier.Tier4_Legendary, false,
                MonsterBehaviorType.Flanker, ElementType.Lightning, ElementType.Earth, "Saqueador interdimensional armado com lâminas de dobra.",
                D("item_warp_fuel", 0.80f, 1, 2, 3), D("drop_void", 0.70f, 1, 2, 3), D("eq_t4_md_constelacao", 0.15f, 1, 1, 4), D("neck_saq_steal_gear_t4", 0.10f, 1, 1, 4));
            Add("rift_chrono_golem", "Colosso de Destroços Estelares", "planet_fenda", "Fenda dos Destroços", PlanetBiome.Crystalline, 78, 84, MonsterTier.Tier5_UltraLegendary, false,
                MonsterBehaviorType.Aggressive, ElementType.Earth, ElementType.Cosmic, "Cascos de naves fundidos por um núcleo gravitacional.",
                D("ore_meteor", 0.90f, 2, 3, 4), D("eq_t5_hv_monolito", 0.16f, 1, 1, 5), D("ring_str_t5", 0.14f, 1, 1, 5), D("neck_cro_gravity_t5", 0.10f, 1, 1, 5));
            Add("rift_dimensional_reaper", "Ceifador da Ampulheta Partida", "planet_fenda", "Fenda dos Destroços", PlanetBiome.Crystalline, 81, 86, MonsterTier.Tier5_UltraLegendary, false,
                MonsterBehaviorType.Artillery, ElementType.Dark, ElementType.Light, "Espectro temporal que ceifa turnos de combate.",
                D("drop_void", 0.95f, 2, 3, 4), D("wpn_ultra_foice_ampulheta", 0.10f, 1, 1, 5), D("eq_t5_lt_vazio_puro", 0.16f, 1, 1, 5), D("neck_ora_temporal_collapse_t5", 0.11f, 1, 1, 5));
            Add("rift_void_dreadnought", "Leviatã-Casco da Fenda", "planet_fenda", "Fenda dos Destroços", PlanetBiome.Crystalline, 84, 88, MonsterTier.Tier6_UniqueCosmic, true,
                MonsterBehaviorType.Aggressive, ElementType.Cosmic, ElementType.Lightning, "Chefe colosso biomecânico do cemitério de naves.",
                D("pot_supreme_anu", 0.45f, 1, 1, 5), D("wpn_ultra_espada_lira", 0.16f, 1, 1, 5), D("eq_t6_md_soberano", 0.14f, 1, 1, 6), D("ring_dex_t6", 0.12f, 1, 1, 6), D("neck_leg_bal_barrage_t6", 0.10f, 1, 1, 6),
                DBoss(BossUniqueItemRules.AnelSingularidadeFendaId, 0.40f));

            // 10. SANTUÁRIO DO ECLIPSE PERPÉTUO — CAPÍTULO VIII (Lv. 85–96 · T5–T6)
            Add("eclipse_hollow_knight", "Cavaleiro Oco do Eclipse", "planet_eclipse", "Santuário do Eclipse", PlanetBiome.Arid, 85, 90, MonsterTier.Tier5_UltraLegendary, false,
                MonsterBehaviorType.Aggressive, ElementType.Dark, ElementType.Light, "Guardião silencioso corrompido pelo eclipse eterno.",
                D("drop_void", 0.95f, 2, 3, 4), D("eq_t5_md_infinito", 0.16f, 1, 1, 5), D("wpn_ultra_foice_abissal", 0.09f, 1, 1, 5), D("neck_cav_colap_t5", 0.12f, 1, 1, 5));
            Add("eclipse_shadow_inquisitor", "Inquisidor do Véu Sombrio", "planet_eclipse", "Santuário do Eclipse", PlanetBiome.Arid, 88, 93, MonsterTier.Tier5_UltraLegendary, false,
                MonsterBehaviorType.Artillery, ElementType.Dark, ElementType.Cosmic, "Drena fé e magia sob a coroa do eclipse.",
                D("drop_void", 0.90f, 2, 3, 4), D("pot_reflect_veil", 0.45f, 1, 2, 5), D("ring_int_t5", 0.16f, 1, 1, 5), D("neck_psi_drain_t5", 0.12f, 1, 1, 5));
            Add("eclipse_twin_seraph", "Anomalia Gêmea do Eclipse", "planet_eclipse", "Santuário do Eclipse", PlanetBiome.Arid, 90, 95, MonsterTier.Tier6_UniqueCosmic, false,
                MonsterBehaviorType.Flanker, ElementType.Cosmic, ElementType.Light, "Entidade dual dividida entre luz solar e vazio.",
                D("eq_ultra_escudo_nacar", 0.12f, 1, 1, 5), D("eq_t6_lt_luz_zero", 0.12f, 1, 1, 6), D("ring_prot_t6", 0.10f, 1, 1, 6), D("neck_leg_gem_eclipse_t6", 0.09f, 1, 1, 6));
            Add("eclipse_umbral_warden", "Guardião Umbral do Santuário", "planet_eclipse", "Santuário do Eclipse", PlanetBiome.Arid, 93, 96, MonsterTier.Tier6_UniqueCosmic, true,
                MonsterBehaviorType.Aggressive, ElementType.Dark, ElementType.Light, "Chefe paladino sombrio que protege o altar do Eclipse.",
                D("pot_supreme_anu", 0.60f, 1, 2, 5), D("eq_t6_hv_deus_muralha", 0.18f, 1, 1, 6), D("ring_str_t6", 0.15f, 1, 1, 6), D("neck_leg_cld_omnislash_t6", 0.14f, 1, 1, 6),
                DBoss(BossUniqueItemRules.BaluarteEclipseEternoId, 0.40f));

            // 11. O CORAÇÃO ESTILHAÇADO DE ANU — CAPÍTULOS IX & X (Lv. 92–105 · T5–T6)
            Add("anu_omega_sentinel", "Sentinela Ômega de Névoa", "planet_anu_core", "Coração de ANU", PlanetBiome.Crystalline, 92, 98, MonsterTier.Tier5_UltraLegendary, false,
                MonsterBehaviorType.Support, ElementType.Cosmic, ElementType.Lightning, "Autômato soberano remanescente da capital de ANU.",
                D("ore_crystal", 1.00f, 2, 4, 4), D("pot_mana_rare", 0.45f, 1, 2, 5), D("eq_t5_md_infinito", 0.18f, 1, 1, 5), D("neck_ora_rollback_t5", 0.12f, 1, 1, 5));
            Add("anu_fractured_titan", "Titã Fraturado de ANU", "planet_anu_core", "Coração de ANU", PlanetBiome.Crystalline, 95, 101, MonsterTier.Tier6_UniqueCosmic, false,
                MonsterBehaviorType.Aggressive, ElementType.Light, ElementType.Dark, "Colosso de mármore e ouro sustentado por uma supernova.",
                D("ore_meteor", 1.00f, 2, 4, 4), D("eq_t6_hv_coracao_anu", 0.14f, 1, 1, 6), D("ring_sta_t6", 0.14f, 1, 1, 6), D("neck_nuc_big_bang_t6", 0.11f, 1, 1, 6));
            Add("anu_twilight_herald", "Arauto da Ordem Crepuscular", "planet_anu_core", "Coração de ANU", PlanetBiome.Crystalline, 98, 103, MonsterTier.Tier6_UniqueCosmic, false,
                MonsterBehaviorType.Artillery, ElementType.Dark, ElementType.Cosmic, "Comandante supremo da guarda pessoal de Malakor.",
                D("drop_void", 1.00f, 2, 4, 4), D("eq_t6_lt_oraculo_sup", 0.15f, 1, 1, 6), D("ring_int_t6", 0.15f, 1, 1, 6), D("neck_leg_orl_trinity_blade_t6", 0.12f, 1, 1, 6));
            Add("malakor_sovereign_eclipse", "Malakor — Soberano do Éter Partido", "planet_anu_core", "Coração de ANU", PlanetBiome.Crystalline, 100, 105, MonsterTier.Tier6_UniqueCosmic, true,
                MonsterBehaviorType.Artillery, ElementType.Cosmic, ElementType.Light, "Chefe Final Supremo empunhando os fragmentos corrompidos de ANU.",
                D("pot_supreme_anu", 1.00f, 1, 2, 6), D("eq_t6_md_borboleta", 0.25f, 1, 1, 6), D("ring_prot_t6", 0.22f, 1, 1, 6), D("neck_skill_grad_tier3_t6", 0.20f, 1, 1, 6),
                DBoss(BossUniqueItemRules.MedalhaoEterMalakorId, 0.50f));

            // Aliases canônicos das Fases 7–10 (Fenda, Eclipse, Mar de Névoa e Coração de ANU).
            // Apontam para as entradas oficiais em _byId sem duplicar AllMonsters (preserva 11 Chefes planetários e blindagem anti-mob comum).
            RegisterSpeciesAlias("fenda_rift_hunter", "rift_corsair_raider");
            RegisterSpeciesAlias("fenda_hull_raider", "rift_chrono_golem");
            RegisterSpeciesAlias("fenda_dark_cruiser_commander", "rift_void_dreadnought");
            RegisterSpeciesAlias("eclipse_bicephalous_vanguard", "eclipse_umbral_warden");
            RegisterSpeciesAlias("nevoa_imperial_dreadnought_captain", "eclipse_umbral_warden");
            RegisterSpeciesAlias("boss_arquiteto_malakor", "malakor_sovereign_eclipse");
        }

        private static void RegisterSpeciesAlias(string aliasSpeciesId, string canonicalSpeciesId)
        {
            if (string.IsNullOrWhiteSpace(aliasSpeciesId) || string.IsNullOrWhiteSpace(canonicalSpeciesId))
                return;
            if (!_byId.TryGetValue(canonicalSpeciesId, out var entry) || entry == null)
                return;
            string alias = aliasSpeciesId.Trim();
            _speciesAliases[alias] = entry.SpeciesId;
            _byId[alias] = entry;
        }

        private static MonsterDropEntry D(string itemId, float chance, int minQ, int maxQ, int displayTier)
        {
            return new MonsterDropEntry
            {
                ItemId = itemId,
                DropChance = chance,
                MinQty = minQ,
                MaxQty = maxQ,
                DisplayTier = (EquipmentRarityTier)Math.Max(1, Math.Min(7, displayTier))
            };
        }

        private static MonsterDropEntry DBoss(string itemId, float chance, int minQ = 1, int maxQ = 1)
        {
            return new MonsterDropEntry
            {
                ItemId = itemId,
                DropChance = chance,
                MinQty = minQ,
                MaxQty = maxQ,
                DisplayTier = EquipmentRarityTier.BossUnique
            };
        }

        private static void Add(
            string speciesId,
            string name,
            string planetId,
            string planetDisplayName,
            PlanetBiome biome,
            int minLv,
            int maxLv,
            MonsterTier tier,
            bool isBoss,
            MonsterBehaviorType behavior,
            ElementType strongEl,
            ElementType weakEl,
            string habitatNote,
            params MonsterDropEntry[] drops)
        {
            var rank = isBoss ? MonsterCombatRank.UniqueBoss : MonsterCombatRank.Soldier;
            AddWithRank(speciesId, name, planetId, planetDisplayName, biome, minLv, maxLv, tier, rank, speciesId,
                behavior, strongEl, weakEl, habitatNote, drops);
        }

        private static void AddWithRank(
            string speciesId,
            string name,
            string planetId,
            string planetDisplayName,
            PlanetBiome biome,
            int minLv,
            int maxLv,
            MonsterTier tier,
            MonsterCombatRank rank,
            string modelAssetId,
            MonsterBehaviorType behavior,
            ElementType strongEl,
            ElementType weakEl,
            string habitatNote,
            params MonsterDropEntry[] drops)
        {
            string resolvedModelId = string.IsNullOrWhiteSpace(modelAssetId) ? speciesId : modelAssetId;
            var battleProf = MonsterBattleCatalog.Get(speciesId);
            if (battleProf != null && !string.IsNullOrWhiteSpace(battleProf.ModelResourcePath))
            {
                int slash = battleProf.ModelResourcePath.LastIndexOf('/');
                resolvedModelId = slash >= 0 ? battleProf.ModelResourcePath.Substring(slash + 1) : battleProf.ModelResourcePath;
            }

            bool isBoss = rank == MonsterCombatRank.UniqueBoss;
            var sanitizedDrops = new List<MonsterDropEntry>(drops != null ? drops.Length : 0);
            if (drops != null)
            {
                for (int i = 0; i < drops.Length; i++)
                {
                    var drop = drops[i];
                    if (drop == null || string.IsNullOrWhiteSpace(drop.ItemId)) continue;
                    // Blindagem estrutural: itens ÚNICO DE CHEFE NUNCA entram em tabelas de monstros comuns/elites.
                    if (!isBoss && BossUniqueItemRules.IsBossExclusive(drop.ItemId))
                        continue;
                    sanitizedDrops.Add(drop);
                }
            }

            var entry = new BestiaryMonsterEntry
            {
                SpeciesId = speciesId,
                Name = name,
                PlanetId = planetId,
                PlanetDisplayName = planetDisplayName,
                Biome = biome,
                MinLevel = minLv,
                MaxLevel = maxLv,
                Tier = tier,
                Rank = rank,
                IsBoss = isBoss,
                ModelAssetId = resolvedModelId,
                Behavior = behavior,
                StrongElement = strongEl,
                WeakElement = weakEl,
                HabitatNote = habitatNote,
                PortraitResourcePath = $"Textures/UI/Bestiary/{speciesId}",
                Concept3DResourcePath = $"Textures/UI/Bestiary/Concepts/{speciesId}_3d_ref",
                Drops = sanitizedDrops
            };
            _entries.Add(entry);
            _byId[speciesId] = entry;
        }
    }
}
