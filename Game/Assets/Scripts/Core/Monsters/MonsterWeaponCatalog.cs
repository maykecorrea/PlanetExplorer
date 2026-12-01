using System;
using System.Collections.Generic;
namespace PlanetDiscover.Core.Monsters
{
    public enum MonsterWeaponMotionKind
    {
        OneHand = 0,
        TwoHandHeavy = 1,
        DualWield = 2
    }

    public enum MonsterWeaponHold
    {
        MainHand = 0,
        DualWield = 1
    }

    public enum MonsterWeaponMoveKind
    {
        Light = 0,
        Heavy = 1,
        ComboFinisher = 2,
        Block = 3,
        Dodge = 4,
        Skill = 5
    }

    public sealed class MonsterWeaponSkillDef
    {
        public string SkillId;
        public string DisplayName;
        public string TelegraphKind; // "circle", "line", "cone", "ring", "cross"
        public float TelegraphSeconds;
        public float TelegraphRadius;
        public float CooldownSeconds;
        public float DamageMultiplier;
        public float RangeMeters;
        public string VfxTintHex;
    }

    public sealed class MonsterWeaponDef
    {
        public string WeaponId;
        public string DisplayName;
        public string ResourcePath;
        public string OffHandResourcePath;
        public MonsterWeaponHold Hold;
        public MonsterWeaponMotionKind MotionKind;
        public float WorldLengthMeters;
        public float AttackRangeMeters;
        public float AttackIntervalSeconds;
        public float BlockChance;
        public float DodgeChance;
        public float BlockDamageFactor;
        public string[] ComboMoveIds;
        public MonsterWeaponSkillDef[] Skills;
        public string[] CompatibleSpeciesIds;
    }

    public sealed class MonsterWeaponLoadout
    {
        public string SpeciesId;
        public string WeaponId;
        public MonsterWeaponDef Weapon;
    }

    /// <summary>
    /// Catálogo das 8 armas de monstro (9 malhas de BlenderSource/weapons/monstros: o par de adagas A/B é uma só arma de duas mãos).
    /// A partir do nível 1, todo monstro humanoide compatível recebe arma (rotacionando todas as 8 armas entre as instâncias).
    /// Bestas, caranguejos, olhos e dragões sem mãos ficam de fora.
    /// </summary>
    public static class MonsterWeaponCatalog
    {
        public const int MinArmedLevel = 1;

        public const string GlaiveId = "wpn_mon_bone_crystal_glaive";
        public const string SpearId = "wpn_mon_crystal_spear";
        public const string AxeId = "wpn_mon_void_cleaver_axe";
        public const string ClubId = "wpn_mon_spike_club";
        public const string CleaverId = "wpn_mon_chitin_cleaver";
        public const string MaulId = "wpn_mon_rune_maul";
        public const string FlailId = "wpn_mon_bone_flail";
        public const string DualDaggersId = "wpn_mon_hook_daggers";
        public const string DaggerAId = "wpn_mon_hook_dagger_a";
        public const string DaggerBId = "wpn_mon_hook_dagger_b";

        /// <summary>Todas as 8 armas de monstro disponíveis para distribuição entre humanoides.</summary>
        public static readonly string[] AllWeaponIds =
        {
            SpearId, ClubId, CleaverId, DualDaggersId, AxeId, GlaiveId, FlailId, MaulId
        };

        private static readonly string[] HeavyHumanoidWeaponIds =
        {
            MaulId, AxeId, FlailId, GlaiveId, ClubId, CleaverId, SpearId, DualDaggersId
        };

        private static readonly string[] GeneralHumanoidWeaponIds =
        {
            AxeId, GlaiveId, FlailId, MaulId, SpearId, CleaverId, ClubId, DualDaggersId
        };

        private static readonly Dictionary<string, MonsterWeaponDef> Weapons =
            new Dictionary<string, MonsterWeaponDef>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, string> SpeciesToWeapon =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private static bool _ready;

        static MonsterWeaponCatalog() => Ensure();

        public static void Ensure()
        {
            if (_ready) return;
            _ready = true;
            RegisterWeapons();
            AssignSpecies();
        }

        public static IEnumerable<MonsterWeaponDef> AllWeapons
        {
            get { Ensure(); return Weapons.Values; }
        }

        public static IReadOnlyDictionary<string, string> SpeciesPrimaryWeapon
        {
            get { Ensure(); return SpeciesToWeapon; }
        }

        public static bool TryGetWeapon(string weaponId, out MonsterWeaponDef def)
        {
            Ensure();
            return Weapons.TryGetValue(weaponId ?? "", out def);
        }

        public static bool IsHumanoidCompatible(string speciesId)
        {
            Ensure();
            return !string.IsNullOrEmpty(speciesId) && SpeciesToWeapon.ContainsKey(speciesId);
        }

        public static bool ShouldWieldWeapon(string speciesId, int level)
        {
            return level >= MinArmedLevel && IsHumanoidCompatible(speciesId);
        }

        public static bool TryGetLoadout(string speciesId, int level, out MonsterWeaponLoadout loadout)
        {
            loadout = null;
            if (!ShouldWieldWeapon(speciesId, level)) return false;
            if (!SpeciesToWeapon.TryGetValue(speciesId, out string wid)) return false;
            if (!Weapons.TryGetValue(wid, out var def)) return false;
            loadout = new MonsterWeaponLoadout { SpeciesId = speciesId, WeaponId = wid, Weapon = def };
            return true;
        }

        /// <summary>
        /// Escolhe deterministicamente uma das 8 armas para esta instância humanoide (repetindo
        /// naturalmente quando há mais monstros que armas), garantindo que todas as 8 armas apareçam
        /// nos monstros humanoides já presentes no mapa.
        /// </summary>
        public static bool TryGetLoadoutForInstance(string speciesId, int level, int instanceIndex, out MonsterWeaponLoadout loadout)
        {
            loadout = null;
            if (!ShouldWieldWeapon(speciesId, level)) return false;
            if (instanceIndex < 0) return TryGetLoadout(speciesId, level, out loadout);

            string[] pool = SelectWeaponPoolForSpecies(speciesId);
            if (pool == null || pool.Length == 0) return TryGetLoadout(speciesId, level, out loadout);

            string wid = pool[instanceIndex % pool.Length];
            if (!Weapons.TryGetValue(wid, out var def)) return TryGetLoadout(speciesId, level, out loadout);
            loadout = new MonsterWeaponLoadout { SpeciesId = speciesId, WeaponId = wid, Weapon = def };
            return true;
        }

        private static string[] SelectWeaponPoolForSpecies(string speciesId)
        {
            if (string.IsNullOrEmpty(speciesId)) return AllWeaponIds;
            if (string.Equals(speciesId, "cavern_stone_monster", StringComparison.OrdinalIgnoreCase)
                || string.Equals(speciesId, "rift_chrono_golem", StringComparison.OrdinalIgnoreCase)
                || string.Equals(speciesId, "anu_fractured_titan", StringComparison.OrdinalIgnoreCase))
                return HeavyHumanoidWeaponIds;
            if (string.Equals(speciesId, "monster_colosso_pedra_general", StringComparison.OrdinalIgnoreCase)
                || string.Equals(speciesId, "ferrum_iron_general", StringComparison.OrdinalIgnoreCase)
                || string.Equals(speciesId, "monster_abyssal_paladin", StringComparison.OrdinalIgnoreCase))
                return GeneralHumanoidWeaponIds;
            return AllWeaponIds;
        }

        public static MonsterWeaponDef WeaponForSpecies(string speciesId)
        {
            Ensure();
            if (speciesId != null && SpeciesToWeapon.TryGetValue(speciesId, out string wid) && Weapons.TryGetValue(wid, out var def))
                return def;
            return null;
        }

        public static IEnumerable<string> SpeciesForWeapon(string weaponId)
        {
            Ensure();
            foreach (var kv in SpeciesToWeapon)
                if (string.Equals(kv.Value, weaponId, StringComparison.OrdinalIgnoreCase))
                    yield return kv.Key;
        }

        private static void RegisterWeapons()
        {
            Add(new MonsterWeaponDef
            {
                WeaponId = GlaiveId,
                DisplayName = "Glaive Óssea de Cristal Abissal",
                ResourcePath = "Models/Weapons/Monsters/" + GlaiveId,
                Hold = MonsterWeaponHold.MainHand,
                MotionKind = MonsterWeaponMotionKind.TwoHandHeavy,
                WorldLengthMeters = 1.35f,
                AttackRangeMeters = 2.85f,
                AttackIntervalSeconds = 2.05f,
                BlockChance = 0.18f,
                DodgeChance = 0.10f,
                BlockDamageFactor = 0.40f,
                ComboMoveIds = new[] { "slash", "reverse_slash", "reap" },
                Skills = new[]
                {
                    Skill("mw_glaive_abyssal_reap", "Ceifar Abissal", "cone", 0.55f, 2.8f, 9f, 1.85f, 3.2f, "5CE6FF"),
                    Skill("mw_glaive_skull_rain", "Chuva de Crânios", "circle", 0.70f, 3.4f, 14f, 1.55f, 3.4f, "9BE8FF")
                },
                CompatibleSpeciesIds = new[]
                {
                    "monster_abyssal_paladin", "eclipse_umbral_warden", "anu_twilight_herald", "eclipse_hollow_knight"
                }
            });

            Add(new MonsterWeaponDef
            {
                WeaponId = SpearId,
                DisplayName = "Lança Tribal de Cristais Violeta",
                ResourcePath = "Models/Weapons/Monsters/" + SpearId,
                Hold = MonsterWeaponHold.MainHand,
                MotionKind = MonsterWeaponMotionKind.TwoHandHeavy,
                WorldLengthMeters = 1.15f,
                AttackRangeMeters = 3.05f,
                AttackIntervalSeconds = 1.85f,
                BlockChance = 0.14f,
                DodgeChance = 0.14f,
                BlockDamageFactor = 0.45f,
                ComboMoveIds = new[] { "thrust", "thrust_double", "sweep" },
                Skills = new[]
                {
                    Skill("mw_spear_prism_thrust", "Estocada Prismática", "line", 0.45f, 4.2f, 8f, 1.90f, 4.4f, "C084FF"),
                    Skill("mw_spear_crystal_burst", "Rajada de Cristais", "cone", 0.60f, 3.0f, 12f, 1.50f, 3.6f, "B388FF")
                },
                CompatibleSpeciesIds = new[] { "khardun_scout_strong", "khardun_scout_weak", "ferrum_rail_trooper" }
            });

            Add(new MonsterWeaponDef
            {
                WeaponId = AxeId,
                DisplayName = "Machado Abissal de Veios Ciano",
                ResourcePath = "Models/Weapons/Monsters/" + AxeId,
                Hold = MonsterWeaponHold.MainHand,
                MotionKind = MonsterWeaponMotionKind.TwoHandHeavy,
                WorldLengthMeters = 1.25f,
                AttackRangeMeters = 2.65f,
                AttackIntervalSeconds = 2.25f,
                BlockChance = 0.16f,
                DodgeChance = 0.08f,
                BlockDamageFactor = 0.38f,
                ComboMoveIds = new[] { "overhead", "horizontal", "slam" },
                Skills = new[]
                {
                    Skill("mw_axe_cyan_fissure", "Fenda Ciano", "line", 0.65f, 4.0f, 11f, 2.10f, 4.0f, "3CFFF0"),
                    Skill("mw_axe_abyss_spin", "Giro Abissal", "ring", 0.70f, 3.2f, 15f, 1.70f, 3.2f, "2EE6D6")
                },
                CompatibleSpeciesIds = new[]
                {
                    "monster_colosso_pedra_general", "ferrum_iron_general", "anu_fractured_titan",
                    "ferrum_rail_trooper", "eclipse_hollow_knight"
                }
            });

            Add(new MonsterWeaponDef
            {
                WeaponId = ClubId,
                DisplayName = "Porrete de Espinhos Violeta",
                ResourcePath = "Models/Weapons/Monsters/" + ClubId,
                Hold = MonsterWeaponHold.MainHand,
                MotionKind = MonsterWeaponMotionKind.OneHand,
                WorldLengthMeters = 1.05f,
                AttackRangeMeters = 2.25f,
                AttackIntervalSeconds = 1.95f,
                BlockChance = 0.12f,
                DodgeChance = 0.12f,
                BlockDamageFactor = 0.50f,
                ComboMoveIds = new[] { "bash", "hook", "smash" },
                Skills = new[]
                {
                    Skill("mw_club_spore_burst", "Esporos Espinhosos", "circle", 0.55f, 2.8f, 10f, 1.60f, 2.8f, "C45CFF"),
                    Skill("mw_club_seismic_smash", "Porrete Sísmico", "ring", 0.60f, 2.6f, 13f, 1.85f, 2.6f, "FF8A3C")
                },
                CompatibleSpeciesIds = new[] { "shroom_warden_alpha" }
            });

            Add(new MonsterWeaponDef
            {
                WeaponId = CleaverId,
                DisplayName = "Cutelo de Quitina da Crosta",
                ResourcePath = "Models/Weapons/Monsters/" + CleaverId,
                Hold = MonsterWeaponHold.MainHand,
                MotionKind = MonsterWeaponMotionKind.OneHand,
                WorldLengthMeters = 1.15f,
                AttackRangeMeters = 2.35f,
                AttackIntervalSeconds = 1.90f,
                BlockChance = 0.15f,
                DodgeChance = 0.16f,
                BlockDamageFactor = 0.42f,
                ComboMoveIds = new[] { "slash", "upper", "chop" },
                Skills = new[]
                {
                    Skill("mw_cleaver_tide_serration", "Maré Serrilhada", "cone", 0.50f, 2.9f, 9f, 1.75f, 3.0f, "D8C4A8"),
                    Skill("mw_cleaver_cosmic_pincer", "Pinça Cósmica", "line", 0.55f, 3.4f, 12f, 1.80f, 3.6f, "E8DCC8")
                },
                CompatibleSpeciesIds = new[] { "tide_weaver" }
            });

            Add(new MonsterWeaponDef
            {
                WeaponId = MaulId,
                DisplayName = "Malho Rúnico da Crosta",
                ResourcePath = "Models/Weapons/Monsters/" + MaulId,
                Hold = MonsterWeaponHold.MainHand,
                MotionKind = MonsterWeaponMotionKind.TwoHandHeavy,
                WorldLengthMeters = 1.10f,
                AttackRangeMeters = 2.55f,
                AttackIntervalSeconds = 2.35f,
                BlockChance = 0.20f,
                DodgeChance = 0.06f,
                BlockDamageFactor = 0.35f,
                ComboMoveIds = new[] { "overhead", "smash", "quake" },
                Skills = new[]
                {
                    Skill("mw_maul_runic_seal", "Selo Rúnico", "circle", 0.75f, 3.0f, 12f, 2.00f, 3.0f, "7FD7FF"),
                    Skill("mw_maul_crust_quake", "Tremor da Crosta", "ring", 0.80f, 3.6f, 16f, 1.65f, 3.6f, "9AE0FF")
                },
                CompatibleSpeciesIds = new[]
                {
                    "cavern_stone_monster", "rift_chrono_golem", "anu_fractured_titan"
                }
            });

            Add(new MonsterWeaponDef
            {
                WeaponId = FlailId,
                DisplayName = "Mangual Ósseo de Cristal",
                ResourcePath = "Models/Weapons/Monsters/" + FlailId,
                Hold = MonsterWeaponHold.MainHand,
                MotionKind = MonsterWeaponMotionKind.TwoHandHeavy,
                WorldLengthMeters = 1.20f,
                AttackRangeMeters = 2.90f,
                AttackIntervalSeconds = 2.15f,
                BlockChance = 0.14f,
                DodgeChance = 0.10f,
                BlockDamageFactor = 0.44f,
                ComboMoveIds = new[] { "wrap", "smash", "overhead" },
                Skills = new[]
                {
                    Skill("mw_flail_crystal_orbit", "Órbita Cristalina", "ring", 0.60f, 3.0f, 11f, 1.70f, 3.0f, "8EC8FF"),
                    Skill("mw_flail_chain_meteor", "Meteoro Encadeado", "circle", 0.80f, 2.7f, 15f, 2.15f, 3.2f, "A8D4FF")
                },
                CompatibleSpeciesIds = new[] { "ferrum_iron_general", "eclipse_shadow_inquisitor" }
            });

            Add(new MonsterWeaponDef
            {
                WeaponId = DualDaggersId,
                DisplayName = "Adagas-Gancho de Cristal (par A/B)",
                ResourcePath = "Models/Weapons/Monsters/" + DaggerAId,
                OffHandResourcePath = "Models/Weapons/Monsters/" + DaggerBId,
                Hold = MonsterWeaponHold.DualWield,
                MotionKind = MonsterWeaponMotionKind.DualWield,
                WorldLengthMeters = 0.62f,
                AttackRangeMeters = 1.95f,
                AttackIntervalSeconds = 1.45f,
                BlockChance = 0.10f,
                DodgeChance = 0.28f,
                BlockDamageFactor = 0.55f,
                ComboMoveIds = new[] { "slash_r", "slash_l", "cross" },
                Skills = new[]
                {
                    Skill("mw_daggers_sickle_dance", "Dança das Foicezinhas", "cross", 0.40f, 2.2f, 8f, 1.65f, 2.4f, "B56CFF"),
                    Skill("mw_daggers_double_hook", "Gancho Duplo", "line", 0.50f, 3.2f, 11f, 1.90f, 3.4f, "C888FF")
                },
                CompatibleSpeciesIds = new[]
                {
                    "rift_corsair_raider", "rift_dimensional_reaper", "eclipse_shadow_inquisitor"
                }
            });
        }

        private static void AssignSpecies()
        {
            // Uma arma primária por espécie humana compatível (MaxLevel >= 4 no bestiário, ou stand-in).
            // A mesma arma entra em várias espécies (não é 1 arma = 1 monstro).
            Map("khardun_scout_weak", SpearId);          // só aparece armado se o spawn for Nv.4+
            Map("khardun_scout_strong", SpearId);
            Map("ferrum_rail_trooper", SpearId);
            Map("cavern_stone_monster", MaulId);
            Map("rift_chrono_golem", MaulId);
            Map("anu_fractured_titan", MaulId);
            Map("monster_colosso_pedra_general", AxeId);
            Map("eclipse_hollow_knight", AxeId);
            Map("ferrum_iron_general", FlailId);
            Map("eclipse_shadow_inquisitor", FlailId);
            Map("monster_abyssal_paladin", GlaiveId);
            Map("eclipse_umbral_warden", GlaiveId);
            Map("anu_twilight_herald", GlaiveId);
            Map("shroom_warden_alpha", ClubId);
            Map("tide_weaver", CleaverId);
            Map("rift_corsair_raider", DualDaggersId);
            Map("rift_dimensional_reaper", DualDaggersId);
        }

        private static void Add(MonsterWeaponDef def)
        {
            Weapons[def.WeaponId] = def;
        }

        private static void Map(string speciesId, string weaponId)
        {
            SpeciesToWeapon[speciesId] = weaponId;
        }

        private static MonsterWeaponSkillDef Skill(string id, string name, string kind, float tele, float rad, float cd, float dmg, float range, string hex)
        {
            return new MonsterWeaponSkillDef
            {
                SkillId = id,
                DisplayName = name,
                TelegraphKind = kind,
                TelegraphSeconds = tele,
                TelegraphRadius = rad,
                CooldownSeconds = cd,
                DamageMultiplier = dmg,
                RangeMeters = range,
                VfxTintHex = hex
            };
        }
    }
}
