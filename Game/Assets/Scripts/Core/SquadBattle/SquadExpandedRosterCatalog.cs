using System;
using System.Collections.Generic;

namespace PlanetDiscover.Core.SquadBattle
{
    /// <summary>
    /// Expansao do elenco RTS (WC3 + SC2):
    /// - 13 tropas exclusivas do Imperio Arconde (infantaria, enxame suicida, detector, anti-ar, cerco, mini-boss e naves)
    /// - 7 tropas taticas novas da Alianca ANU (sonda detectora, interditora, vespa EMP, infiltrador, porta-drones, purificador e mini-boss)
    /// - 4 unidades-token invocadas (Summoned, supply 0, bounty 0)
    /// - 12 novos creeps neutros (6 originais + 12 = 18 creeps neutros oficiais nos tiers Verde/Laranja/Vermelho/Boss)
    /// - 42 variantes tematicas de creeps planetarios (Ferrum-IX, No-Zero, Miragem de Vidro, Selva de Vyr, Fenda dos Destrocos,
    ///   Eclipse Perpetuo, Mar de Nevoa Omega, Terra Nova, Khar-Dun, Vael-Mora e Planetas Secretos/Cosmos)
    /// - 8 tropas Lote D de combate vertical em 3 camadas (Ground -> Air -> Cosmic) + distribuicao vertical de naves/voadores/sm_*
    /// - Enriquecimento sistematico de Tags SC2, bonus vs tags, Detector, Cloaked, SpellResistanceFactor e prioridades de Autocast
    ///   para todo o elenco existente (coletores, 22 classes Arcanas, 13 unicas, monstros, naves e 6 generais Arconde).
    /// 12 caminhos primarios ModelPath aguardam drop-in externo (todos respaldados por FallbackModelPath existente em disco):
    ///   Models/SquadBattle/Units/{anu_det_probe,anu_inf_stealth} e
    ///   Models/ArchonBase/Units/{arc_inf_acolyte,arc_inf_marksman,arc_inf_stalker,arc_inf_warlock,arc_inf_bombardier,
    ///     arc_inf_templar,archon_aa_orbital_flak,archon_cosmic_wraith_fighter,archon_cosmic_harpoon_corvette,archon_air_siphon_frigate}.
    /// Todos os demais caminhos ModelPath e todos os FallbackModelPath foram verificados em disco em Game/Assets/Resources/.
    /// </summary>
    public static class SquadExpandedRosterCatalog
    {
        private static readonly List<SquadUnitDef> _archonExclusiveUnits = new List<SquadUnitDef>();
        private static readonly List<SquadUnitDef> _anuTacticalUnits = new List<SquadUnitDef>();
        private static readonly List<SquadUnitDef> _lotDVerticalCombatUnits = new List<SquadUnitDef>();
        private static readonly List<SquadUnitDef> _summonTokenUnits = new List<SquadUnitDef>();
        private static readonly List<SquadUnitDef> _coreNeutralCreeps = new List<SquadUnitDef>();
        private static readonly List<SquadUnitDef> _theaterCreepVariants = new List<SquadUnitDef>();
        private static bool _initialized;

        public static IReadOnlyList<SquadUnitDef> ArchonExclusiveUnits { get { SquadConquestCatalog.EnsureInitialized(); return _archonExclusiveUnits; } }
        public static IReadOnlyList<SquadUnitDef> AnuTacticalUnits { get { SquadConquestCatalog.EnsureInitialized(); return _anuTacticalUnits; } }
        /// <summary>8 tropas Lote D de combate vertical em 3 camadas (Ground -> Air -> Cosmic).</summary>
        public static IReadOnlyList<SquadUnitDef> LotDVerticalCombatUnits { get { SquadConquestCatalog.EnsureInitialized(); return _lotDVerticalCombatUnits; } }
        public static IReadOnlyList<SquadUnitDef> SummonTokenUnits { get { SquadConquestCatalog.EnsureInitialized(); return _summonTokenUnits; } }
        /// <summary>Exatamente 18 creeps neutros oficiais (4 Verde, 5 Laranja, 5 Vermelho, 4 Boss).</summary>
        public static IReadOnlyList<SquadUnitDef> CoreNeutralCreeps { get { SquadConquestCatalog.EnsureInitialized(); return _coreNeutralCreeps; } }
        /// <summary>Variantes tematicas por planeta usadas nos pools de SquadPlanetTheaterCatalog.</summary>
        public static IReadOnlyList<SquadUnitDef> TheaterCreepVariants { get { SquadConquestCatalog.EnsureInitialized(); return _theaterCreepVariants; } }

        private static readonly string[] CoreCreepIdsOrder =
        {
            // Verde (Lv 1-2)
            "creep_sapo", "creep_trilobita", "creep_guaxinim", "creep_calice",
            // Laranja (Lv 3-5)
            "creep_cao", "creep_espreitador", "creep_farol", "creep_pangolim", "creep_goblin",
            // Vermelho (Lv 6-7)
            "creep_wyvern", "creep_hidra_orq", "creep_escorp_carm", "creep_devorador_fauces", "creep_dragao_3cab",
            // Boss (Lv 8-10)
            "creep_dragao", "creep_cosmo_leviata", "creep_cosmo_hierof", "creep_cosmo_dragon"
        };

        internal static void ApplyEnrichmentsAndRegister(
            Action<SquadUnitDef> addUnit,
            Func<string, SquadBuildingDef> getBuilding,
            Dictionary<string, SquadUnitDef> allUnits)
        {
            if (_initialized) return;
            _initialized = true;

            RegisterSummonTokens(addUnit);
            RegisterArchonExclusiveTroops(addUnit);
            RegisterAnuTacticalTroops(addUnit);
            RegisterLotDVerticalCombatUnits(addUnit);
            RegisterExpandedNeutralCreeps(addUnit);
            RegisterTheaterCreepVariants(addUnit);

            EnrichExistingBaseUnits(allUnits);
            EnrichExistingArcanaClasses(allUnits);
            EnrichExistingUniqueHeroes(allUnits);
            EnrichExistingAnuMonsters(allUnits);
            EnrichExistingAnuShips(allUnits);
            EnrichExistingArchonMonsters(allUnits);
            EnrichExistingArchonShips(allUnits);
            EnrichExistingArchonGenerals();
            EnrichAllCreepsAndBuildCoreList(allUnits);

            ApplyVerticalAltitudeLayers(allUnits);
            WireProductionBuildings(getBuilding);
        }

        private static SquadAbilityDef MakeAb(
            string id, string name, SquadAbilityKind kind, int power, float cd, float range,
            float radius = 0f, int mana = 25, float duration = 0f, float effectValue = 0f,
            int minEnemies = 1, float hpThreshold = 0.68f, float manaReserve = 0f, int priority = 0,
            SquadUnitTags targetTags = SquadUnitTags.None, SquadUnitTags bonusVsTags = SquadUnitTags.None,
            string summonUnitId = null, int summonCount = 1, bool isAura = false, bool isUlt = false,
            SquadSuicideEffectFlags suicideEffects = SquadSuicideEffectFlags.None)
        {
            return new SquadAbilityDef
            {
                SkillId = id,
                NamePt = name,
                IconKey = SquadConquestCatalog.ResolveCatalogAbilityIconKey(id, kind),
                Kind = kind,
                Power = power,
                Cooldown = cd,
                Range = range,
                Radius = radius,
                ManaCost = mana,
                Duration = duration,
                DurationSeconds = duration,
                EffectValue = effectValue,
                AutocastEnabled = true,
                AutocastMinEnemies = minEnemies,
                AutocastHpThreshold = hpThreshold,
                AutocastManaReserve = manaReserve,
                AutocastPriority = priority,
                TargetTags = targetTags,
                BonusVsTags = bonusVsTags,
                SummonUnitId = summonUnitId,
                SummonCount = summonCount,
                IsAura = isAura,
                SuicideEffects = suicideEffects,
                RequiredHeroLevel = 1,
                IsUltimate = isUlt
            };
        }

        private static void RegisterSummonTokens(Action<SquadUnitDef> addUnit)
        {
            SquadUnitDef AddToken(string id, string name, SquadFaction faction, SquadUnitRole role, int hp, int armor,
                int dmg, SquadAttackType atkType, SquadArmorType armorType, float range, float speed,
                string modelPath, float height, bool flying, SquadUnitTags extraTags)
            {
                var def = new SquadUnitDef
                {
                    Id = id,
                    NamePt = name,
                    DescriptionPt = "Unidade invocada temporaria. Sem custo de suprimento e sem recompensa ao cair.",
                    Faction = faction,
                    Role = role,
                    Branch = flying ? SquadTroopBranch.AirShip : SquadTroopBranch.Monster,
                    MaxHp = hp,
                    MaxMana = 0,
                    HpRegen = 0.5f,
                    Armor = armor,
                    ArmorType = armorType,
                    Damage = dmg,
                    DamageSpread = 3,
                    AttackType = atkType,
                    AttackRange = range,
                    AttackCooldown = 1.25f,
                    MoveSpeed = speed,
                    SightRange = 11f,
                    Radius = flying ? 0.55f : 0.7f,
                    Supply = 0,
                    CostMinerals = 0,
                    CostMetals = 0,
                    TrainSeconds = 1f,
                    ModelPath = modelPath,
                    ModelHeight = height,
                    IconKey = "Textures/UI/PlanetaryConquest/Units/" + id,
                    PortraitPath = "Textures/UI/PlanetaryConquest/Units/" + id,
                    IsFlying = flying,
                    FlightAltitude = flying ? 5.6f : 0f,
                    CanTargetAir = true,
                    CanTargetGround = true,
                    Tags = SquadUnitTags.Summoned | extraTags,
                    XpValue = 0,
                    BountyMinerals = 0,
                    Level = 3
                };
                addUnit(def);
                _summonTokenUnits.Add(def);
                return def;
            }

            AddToken("sum_titan_solar", "Tita Solar Invocado", SquadFaction.Expedition, SquadUnitRole.Melee,
                680, 4, 34, SquadAttackType.Magic, SquadArmorType.Heavy, 2.2f, 4.3f,
                "Models/Monsters/monster_anu_titan", 2.8f, false, SquadUnitTags.Massive | SquadUnitTags.ArmoredTag);

            AddToken("sum_bahamut_drake", "Draco de Nebulas Invocado", SquadFaction.Expedition, SquadUnitRole.Ranged,
                560, 3, 38, SquadAttackType.Chaos, SquadArmorType.Medium, 7.5f, 5.2f,
                "Models/SpaceMonsters/sm_cosmic_dragon", 2.7f, true, SquadUnitTags.Biological | SquadUnitTags.Massive);

            AddToken("sum_interceptor_drone", "Drone Interceptador ANU", SquadFaction.Expedition, SquadUnitRole.Ranged,
                160, 1, 16, SquadAttackType.Pierce, SquadArmorType.Light, 6.5f, 6.6f,
                "Models/Props/collector_concept_02_hover_drone", 0.95f, true, SquadUnitTags.Mechanical | SquadUnitTags.LightTag | SquadUnitTags.Hover);

            AddToken("sum_void_mite", "Enxameador do Vazio", SquadFaction.Void, SquadUnitRole.Ranged,
                170, 1, 17, SquadAttackType.Pierce, SquadArmorType.Light, 6.5f, 6.5f,
                "Models/KharDun/monster_besouro_cristal", 0.95f, true, SquadUnitTags.Biological | SquadUnitTags.LightTag);
        }

        private static void RegisterArchonExclusiveTroops(Action<SquadUnitDef> addUnit)
        {
            SquadUnitDef Add(SquadUnitDef def)
            {
                addUnit(def);
                _archonExclusiveUnits.Add(def);
                return def;
            }

            Add(new SquadUnitDef
            {
                Id = "arc_inf_acolyte", NamePt = "Flagelador Carmesim",
                DescriptionPt = "T1 Arconde - Infantaria fanatica de enxame. Sacrifica vida com Frenesi para acelerar ataques.",
                Faction = SquadFaction.Void, Role = SquadUnitRole.Melee, Branch = SquadTroopBranch.GroundClass, Hotkey = "A",
                MaxHp = 280, MaxMana = 60, HpRegen = 0.6f, ManaRegen = 2.0f, Armor = 1, ArmorType = SquadArmorType.Light,
                Damage = 11, DamageSpread = 2, AttackType = SquadAttackType.Normal, AttackRange = 1.6f, AttackCooldown = 1.15f,
                MoveSpeed = 5.0f, SightRange = 11f, Radius = 0.52f, Supply = 1, CostMinerals = 85, CostMetals = 0, CostOrganic = 15, TrainSeconds = 13f,
                RequiredStructureLevel = 1,
                ModelPath = "Models/ArchonBase/Units/arc_inf_acolyte",
                FallbackModelPath = "Models/KharDun/khardun_scout_weak",
                ModelHeight = 1.75f, IconKey = "Textures/UI/PlanetaryConquest/Units/arc_inf_acolyte",
                PortraitPath = "Textures/UI/PlanetaryConquest/Units/arc_inf_acolyte", Level = 1, XpValue = 20, BountyMinerals = 8,
                Tags = SquadUnitTags.Biological | SquadUnitTags.LightTag,
                BonusDamageAmount = 3, BonusVsTags = SquadUnitTags.LightTag,
                PreferredTargetTags = SquadUnitTags.LightTag | SquadUnitTags.Biological,
                UnitAbilities = new[]
                {
                    MakeAb("arc_aco_frenzy", "Frenesi Carmesim", SquadAbilityKind.Stimpack, 0, 12f, 0f, mana: 0, duration: 6f, effectValue: 0.32f, hpThreshold: 0.55f, priority: 3),
                    MakeAb("arc_aco_rend", "Lamina Sanguinea", SquadAbilityKind.PoisonDoT, 18, 9f, 2.5f, mana: 15, duration: 5f, effectValue: 8f, priority: 1)
                }
            });

            Add(new SquadUnitDef
            {
                Id = "arc_inf_marksman", NamePt = "Atirador de Fenda",
                DescriptionPt = "T2 Arconde - Franco-atirador anti-blindagem capaz de rasgar armadura e abater aeronaves.",
                Faction = SquadFaction.Void, Role = SquadUnitRole.Ranged, Branch = SquadTroopBranch.GroundClass, Hotkey = "D",
                MaxHp = 330, MaxMana = 90, HpRegen = 0.6f, ManaRegen = 2.6f, Armor = 1, ArmorType = SquadArmorType.Medium,
                Damage = 23, DamageSpread = 4, AttackType = SquadAttackType.Pierce, AttackRange = 10.5f, AttackCooldown = 1.45f,
                MoveSpeed = 4.5f, SightRange = 13f, Radius = 0.55f, Supply = 2, CostMinerals = 135, CostMetals = 40, CostOrganic = 25, TrainSeconds = 18f,
                RequiredStructureLevel = 2,
                ModelPath = "Models/ArchonBase/Units/arc_inf_marksman",
                FallbackModelPath = "Models/Characters/Classes/Class_16_AtiradorFotons",
                ModelHeight = 1.85f, IconKey = "Textures/UI/PlanetaryConquest/Units/arc_inf_marksman",
                PortraitPath = "Textures/UI/PlanetaryConquest/Units/arc_inf_marksman", Level = 2, XpValue = 40, BountyMinerals = 16,
                Tags = SquadUnitTags.Biological | SquadUnitTags.LightTag,
                BonusDamageAmount = 8, BonusVsTags = SquadUnitTags.ArmoredTag,
                PreferredTargetTags = SquadUnitTags.ArmoredTag | SquadUnitTags.LightTag,
                UnitAbilities = new[]
                {
                    MakeAb("arc_mrk_shred", "Projetil Perfurador", SquadAbilityKind.ArmorShred, 42, 9f, 10.5f, mana: 20, duration: 6f, effectValue: 3f, priority: 2, targetTags: SquadUnitTags.ArmoredTag),
                    MakeAb("arc_mrk_lock", "Tiro de Fenda", SquadAbilityKind.Damage, 78, 10f, 11.5f, mana: 25, priority: 1)
                }
            });

            Add(new SquadUnitDef
            {
                Id = "arc_inf_stalker", NamePt = "Ceifador do Eclipse",
                DescriptionPt = "T3 Arconde - Assassino furtivo com salto sombrio e silencio contra conjuradores.",
                Faction = SquadFaction.Void, Role = SquadUnitRole.Elite, Branch = SquadTroopBranch.GroundClass, Hotkey = "E",
                MaxHp = 430, MaxMana = 130, HpRegen = 0.8f, ManaRegen = 3.2f, Armor = 2, ArmorType = SquadArmorType.Light,
                Damage = 31, DamageSpread = 5, AttackType = SquadAttackType.Pierce, AttackRange = 1.8f, AttackCooldown = 1.0f,
                MoveSpeed = 5.4f, SightRange = 12f, Radius = 0.56f, Supply = 3, CostMinerals = 190, CostMetals = 85, CostOrganic = 40, TrainSeconds = 24f,
                RequiredStructureLevel = 3, StartsCloaked = true,
                ModelPath = "Models/ArchonBase/Units/arc_inf_stalker",
                FallbackModelPath = "Models/Characters/Classes/Class_12_Saqueador",
                ModelHeight = 1.88f, IconKey = "Textures/UI/PlanetaryConquest/Units/arc_inf_stalker",
                PortraitPath = "Textures/UI/PlanetaryConquest/Units/arc_inf_stalker", Level = 3, XpValue = 60, BountyMinerals = 26,
                Tags = SquadUnitTags.Biological | SquadUnitTags.LightTag | SquadUnitTags.Cloaked,
                BonusDamageAmount = 10, BonusVsTags = SquadUnitTags.Psionic | SquadUnitTags.LightTag,
                PreferredTargetTags = SquadUnitTags.Psionic | SquadUnitTags.LightTag,
                UnitAbilities = new[]
                {
                    MakeAb("arc_stk_blink", "Salto do Eclipse", SquadAbilityKind.BlinkStrike, 90, 9f, 7.0f, mana: 25, priority: 2),
                    MakeAb("arc_stk_silence", "Selo Silenciador", SquadAbilityKind.Silence, 30, 12f, 5.5f, mana: 30, duration: 4f, priority: 3, targetTags: SquadUnitTags.Psionic)
                }
            });

            Add(new SquadUnitDef
            {
                Id = "arc_inf_warlock", NamePt = "Cantor Entropico",
                DescriptionPt = "T2 Arconde - Suporte sombrio com cura canalizada e dissipacao em area contra escudos e invocacoes.",
                Faction = SquadFaction.Void, Role = SquadUnitRole.Caster, Branch = SquadTroopBranch.GroundClass, Hotkey = "W",
                MaxHp = 330, MaxMana = 220, HpRegen = 0.6f, ManaRegen = 4.0f, Armor = 1, ArmorType = SquadArmorType.Unarmored,
                Damage = 13, DamageSpread = 2, AttackType = SquadAttackType.Magic, AttackRange = 7.5f, AttackCooldown = 1.6f,
                MoveSpeed = 4.3f, SightRange = 12f, Radius = 0.55f, Supply = 2, CostMinerals = 140, CostMetals = 65, CostOrganic = 30, TrainSeconds = 21f,
                RequiredStructureLevel = 2, HealPower = 26, HealCooldown = 2.6f, HealManaCost = 9,
                ModelPath = "Models/ArchonBase/Units/arc_inf_warlock",
                FallbackModelPath = "Models/Characters/Classes/Class_17_TecelaNeon",
                ModelHeight = 1.85f, IconKey = "Textures/UI/PlanetaryConquest/Units/arc_inf_warlock",
                PortraitPath = "Textures/UI/PlanetaryConquest/Units/arc_inf_warlock", Level = 2, XpValue = 45, BountyMinerals = 18,
                Tags = SquadUnitTags.Biological | SquadUnitTags.Psionic | SquadUnitTags.LightTag,
                UnitAbilities = new[]
                {
                    MakeAb("arc_war_mend", "Sutura Entropica", SquadAbilityKind.Heal, 78, 7.5f, 8.0f, radius: 4.5f, mana: 25, hpThreshold: 0.68f, manaReserve: 15f, priority: 3),
                    MakeAb("arc_war_purge", "Expurgo Sombrio", SquadAbilityKind.Dispel, 110, 10f, 9.0f, radius: 5.0f, mana: 30, priority: 3, targetTags: SquadUnitTags.Summoned)
                }
            });

            Add(new SquadUnitDef
            {
                Id = "arc_inf_bombardier", NamePt = "Morteiro de Obsidiana",
                DescriptionPt = "T3 Arconde - Artilharia pesada de cerco com modo ancorado. Nao atinge unidades aereas.",
                Faction = SquadFaction.Void, Role = SquadUnitRole.Siege, Branch = SquadTroopBranch.GroundClass, Hotkey = "B",
                MaxHp = 450, MaxMana = 120, HpRegen = 0.6f, ManaRegen = 2.5f, Armor = 3, ArmorType = SquadArmorType.Heavy,
                Damage = 58, DamageSpread = 8, AttackType = SquadAttackType.Siege, AttackRange = 13.0f, AttackCooldown = 3.1f,
                SplashRadius = 2.8f, MoveSpeed = 3.4f, SightRange = 13.5f, Radius = 0.72f, Supply = 3,
                CostMinerals = 210, CostMetals = 110, TrainSeconds = 29f, RequiredStructureLevel = 3,
                CanTargetAir = false, CanTargetGround = true,
                ModelPath = "Models/ArchonBase/Units/arc_inf_bombardier",
                FallbackModelPath = "Models/Characters/Classes/Class_07_LancadorOrbital",
                ModelHeight = 1.95f, IconKey = "Textures/UI/PlanetaryConquest/Units/arc_inf_bombardier",
                PortraitPath = "Textures/UI/PlanetaryConquest/Units/arc_inf_bombardier", Level = 3, XpValue = 65, BountyMinerals = 28,
                Tags = SquadUnitTags.Mechanical | SquadUnitTags.ArmoredTag,
                BonusDamageAmount = 18, BonusVsTags = SquadUnitTags.Structure,
                PreferredTargetTags = SquadUnitTags.Structure | SquadUnitTags.ArmoredTag,
                UnitAbilities = new[]
                {
                    MakeAb("arc_bom_siege", "Ancorar Morteiro", SquadAbilityKind.SiegeToggle, 0, 4f, 15.5f, mana: 0, duration: 2f, priority: 1),
                    MakeAb("arc_bom_shell", "Salva de Obsidiana", SquadAbilityKind.AreaDamage, 108, 12f, 13.0f, radius: 3.4f, mana: 30, minEnemies: 2, priority: 2)
                }
            });

            Add(new SquadUnitDef
            {
                Id = "arc_inf_templar", NamePt = "Vanguarda Astral Arconde",
                DescriptionPt = "T4 Arconde - Duelista psionico blindado que queima mana inimiga e ergue escudo astral.",
                Faction = SquadFaction.Void, Role = SquadUnitRole.Elite, Branch = SquadTroopBranch.GroundClass, Hotkey = "V",
                MaxHp = 780, MaxMana = 210, HpRegen = 1.0f, ManaRegen = 3.8f, Armor = 5, ArmorType = SquadArmorType.Heavy,
                Damage = 38, DamageSpread = 5, AttackType = SquadAttackType.Magic, AttackRange = 3.2f, AttackCooldown = 1.25f,
                MoveSpeed = 4.6f, SightRange = 12.5f, Radius = 0.65f, Supply = 4, CostMinerals = 260, CostMetals = 135, CostOrganic = 55, TrainSeconds = 30f,
                RequiredStructureLevel = 4, SpellResistanceFactor = 0.85f,
                ModelPath = "Models/ArchonBase/Units/arc_inf_templar",
                FallbackModelPath = "Models/Characters/Classes/Class_09_Psionico",
                ModelHeight = 1.98f, IconKey = "Textures/UI/PlanetaryConquest/Units/arc_inf_templar",
                PortraitPath = "Textures/UI/PlanetaryConquest/Units/arc_inf_templar", Level = 4, XpValue = 85, BountyMinerals = 36,
                Tags = SquadUnitTags.Biological | SquadUnitTags.Psionic | SquadUnitTags.ArmoredTag,
                BonusDamageAmount = 14, BonusVsTags = SquadUnitTags.Psionic,
                PreferredTargetTags = SquadUnitTags.Psionic,
                UnitAbilities = new[]
                {
                    MakeAb("arc_tmp_burn", "Queima de Eter", SquadAbilityKind.ManaBurn, 95, 9f, 7.5f, mana: 25, effectValue: 95f, priority: 3, targetTags: SquadUnitTags.Psionic),
                    MakeAb("arc_tmp_shield", "Egide Astral", SquadAbilityKind.Shield, 160, 12f, 6.0f, mana: 30, duration: 8f, hpThreshold: 0.72f, priority: 3)
                }
            });

            Add(new SquadUnitDef
            {
                Id = "arc_sw_volatile", NamePt = "Semente Volatil",
                DescriptionPt = "T2 Arconde - Organismo suicida terrestre que detona em area contra enxames e estruturas.",
                Faction = SquadFaction.Void, Role = SquadUnitRole.Melee, Branch = SquadTroopBranch.Monster, Hotkey = "Z",
                MaxHp = 190, MaxMana = 0, HpRegen = 0.8f, Armor = 0, ArmorType = SquadArmorType.Light,
                Damage = 18, DamageSpread = 4, AttackType = SquadAttackType.Siege, AttackRange = 1.5f, AttackCooldown = 1.2f,
                MoveSpeed = 5.6f, SightRange = 11f, Radius = 0.55f, Supply = 1, CostMinerals = 75, CostMetals = 25, CostOrganic = 20, TrainSeconds = 10f,
                RequiredStructureLevel = 2, CanTargetAir = false, CanTargetGround = true,
                ModelPath = "Models/ArchonBase/Units/archon_sw_volatile_spore",
                FallbackModelPath = "Models/PlanetaryMonsters/pm_helio_semente_carnivora",
                ModelHeight = 1.45f, IconKey = "Textures/UI/PlanetaryMonsters/Portraits/portrait_pm_helio_semente_carnivora",
                PortraitPath = "Textures/UI/PlanetaryMonsters/Portraits/portrait_pm_helio_semente_carnivora",
                SourceClassOrSpeciesId = "pm_helio_semente_carnivora", Level = 2, XpValue = 28, BountyMinerals = 12,
                Tags = SquadUnitTags.Biological | SquadUnitTags.LightTag | SquadUnitTags.Suicide,
                BonusDamageAmount = 35, BonusVsTags = SquadUnitTags.LightTag | SquadUnitTags.Structure,
                PreferredTargetTags = SquadUnitTags.Structure | SquadUnitTags.LightTag,
                UnitAbilities = new[]
                {
                    MakeAb("arc_vol_detonate", "Detonacao Esporo-Acida", SquadAbilityKind.SuicideDetonate, 115, 1f, 1.6f, radius: 3.4f, mana: 0, effectValue: 3f, priority: 4, suicideEffects: SquadSuicideEffectFlags.AcidShred),
                    MakeAb("arc_vol_shred", "Corrosao Inicial", SquadAbilityKind.ArmorShred, 20, 6f, 2.4f, mana: 0, duration: 5f, effectValue: 3f, priority: 2)
                }
            });

            Add(new SquadUnitDef
            {
                Id = "arc_det_eye", NamePt = "Olho Cosmico Detector",
                DescriptionPt = "T2 Arconde - Sentinela aerea detectora que revela furtivos e desacelera tropas inimigas.",
                Faction = SquadFaction.Void, Role = SquadUnitRole.Caster, Branch = SquadTroopBranch.Monster, Hotkey = "Y",
                MaxHp = 310, MaxMana = 180, HpRegen = 0.8f, ManaRegen = 3.5f, Armor = 1, ArmorType = SquadArmorType.Light,
                Damage = 14, DamageSpread = 2, AttackType = SquadAttackType.Magic, AttackRange = 8.0f, AttackCooldown = 1.55f,
                MoveSpeed = 5.3f, SightRange = 15f, Radius = 0.65f, Supply = 2, CostMinerals = 120, CostMetals = 55, CostOrganic = 25, TrainSeconds = 17f,
                RequiredStructureLevel = 2, IsFlying = true, FlightAltitude = 5.0f, IsDetector = true, DetectionRadius = 15f,
                ModelPath = "Models/KharDun/monster_olho_cosmico",
                ModelHeight = 1.9f, IconKey = "Textures/UI/PlanetaryConquest/Units/arc_det_eye",
                PortraitPath = "Textures/UI/PlanetaryConquest/Units/arc_det_eye", Level = 2, XpValue = 40, BountyMinerals = 18,
                Tags = SquadUnitTags.Biological | SquadUnitTags.Psionic | SquadUnitTags.LightTag | SquadUnitTags.Detector,
                UnitAbilities = new[]
                {
                    MakeAb("arc_eye_reveal", "Olhar Revelador", SquadAbilityKind.Reveal, 0, 12f, 12.0f, radius: 10.0f, mana: 25, duration: 8f, priority: 3, targetTags: SquadUnitTags.Cloaked),
                    MakeAb("arc_eye_slow", "Campo de Estase", SquadAbilityKind.Slow, 20, 9f, 8.5f, mana: 20, duration: 4f, effectValue: 0.35f, priority: 2)
                }
            });

            Add(new SquadUnitDef
            {
                Id = "arc_aa_webber", NamePt = "Aracno Tecedor Anti-Ar",
                DescriptionPt = "T2 Arconde - Predador que prende aeronaves na teia (Ensnare), derrubando-as para combate terrestre.",
                Faction = SquadFaction.Void, Role = SquadUnitRole.Ranged, Branch = SquadTroopBranch.Monster, Hotkey = "N",
                MaxHp = 460, MaxMana = 130, HpRegen = 0.8f, ManaRegen = 3.0f, Armor = 2, ArmorType = SquadArmorType.Medium,
                Damage = 24, DamageSpread = 4, AttackType = SquadAttackType.Pierce, AttackRange = 9.0f, AttackCooldown = 1.4f,
                MoveSpeed = 4.6f, SightRange = 13f, Radius = 0.72f, Supply = 2, CostMinerals = 135, CostMetals = 45, CostOrganic = 20, TrainSeconds = 19f,
                RequiredStructureLevel = 2, CanTargetAir = true, CanTargetGround = true,
                ModelPath = "Models/PlanetaryMonsters/pm_aracno_osseo",
                ModelHeight = 1.9f, IconKey = "Textures/UI/PlanetaryMonsters/Portraits/portrait_pm_aracno_osseo",
                PortraitPath = "Textures/UI/PlanetaryMonsters/Portraits/portrait_pm_aracno_osseo",
                SourceClassOrSpeciesId = "pm_aracno_osseo", Level = 2, XpValue = 45, BountyMinerals = 20,
                Tags = SquadUnitTags.Biological | SquadUnitTags.ArmoredTag,
                BonusDamageAmount = 12, BonusVsTags = SquadUnitTags.LightTag,
                UnitAbilities = new[]
                {
                    MakeAb("arc_web_ensnare", "Teia Gravitacional", SquadAbilityKind.Ensnare, 25, 10f, 9.5f, mana: 20, duration: 6f, priority: 3),
                    MakeAb("arc_web_poison", "Peconha Ossea", SquadAbilityKind.PoisonDoT, 20, 9f, 8.5f, mana: 20, duration: 5f, effectValue: 10f, priority: 1)
                }
            });

            Add(new SquadUnitDef
            {
                Id = "arc_sw_scourge", NamePt = "Mariposa Esporo-Bomba",
                DescriptionPt = "T3 Arconde - Suicida exclusivamente anti-aereo. Nao atinge alvos terrestres.",
                Faction = SquadFaction.Void, Role = SquadUnitRole.Melee, Branch = SquadTroopBranch.Monster, Hotkey = "G",
                MaxHp = 180, MaxMana = 0, HpRegen = 0.8f, Armor = 0, ArmorType = SquadArmorType.Light,
                Damage = 24, DamageSpread = 4, AttackType = SquadAttackType.Pierce, AttackRange = 1.6f, AttackCooldown = 1.1f,
                MoveSpeed = 6.9f, SightRange = 13f, Radius = 0.56f, Supply = 1, CostMinerals = 85, CostMetals = 40, CostOrganic = 25, TrainSeconds = 11f,
                RequiredStructureLevel = 3, IsFlying = true, FlightAltitude = 5.4f, CanTargetAir = true, CanTargetGround = false,
                ModelPath = "Models/PlanetaryMonsters/pm_esfinge_mariposa",
                ModelHeight = 1.6f, IconKey = "Textures/UI/PlanetaryMonsters/Portraits/portrait_pm_esfinge_mariposa",
                PortraitPath = "Textures/UI/PlanetaryMonsters/Portraits/portrait_pm_esfinge_mariposa",
                SourceClassOrSpeciesId = "pm_esfinge_mariposa", Level = 3, XpValue = 35, BountyMinerals = 14,
                Tags = SquadUnitTags.Biological | SquadUnitTags.LightTag | SquadUnitTags.Suicide,
                BonusDamageAmount = 45, BonusVsTags = SquadUnitTags.ArmoredTag | SquadUnitTags.Massive,
                PreferredTargetTags = SquadUnitTags.Massive | SquadUnitTags.ArmoredTag,
                UnitAbilities = new[]
                {
                    MakeAb("arc_scg_detonate", "Ruptura Anti-Aerea", SquadAbilityKind.SuicideDetonate, 150, 1f, 1.6f, radius: 2.6f, mana: 0, effectValue: 3f, priority: 4, suicideEffects: SquadSuicideEffectFlags.AcidShred),
                    MakeAb("arc_scg_shred", "Estilhaco Corrosivo", SquadAbilityKind.ArmorShred, 22, 6f, 2.2f, mana: 0, duration: 5f, effectValue: 3f, priority: 2)
                }
            });

            Add(new SquadUnitDef
            {
                Id = "arc_mon_mb_cerbero", NamePt = "Cerbero do Ossario",
                DescriptionPt = "T4 Arconde - Mini-boss brutal de vanguarda que provoca inimigos nao-heroicos e varre em area.",
                Faction = SquadFaction.Void, Role = SquadUnitRole.Elite, Branch = SquadTroopBranch.Monster, Hotkey = "C",
                MaxHp = 1520, MaxMana = 160, HpRegen = 1.5f, ManaRegen = 3.2f, Armor = 6, ArmorType = SquadArmorType.Heavy,
                Damage = 52, DamageSpread = 6, AttackType = SquadAttackType.Chaos, AttackRange = 2.4f, AttackCooldown = 1.35f,
                SplashRadius = 2.2f, MoveSpeed = 4.6f, SightRange = 13f, Radius = 0.95f, Supply = 5,
                CostMinerals = 320, CostMetals = 165, CostOrganic = 75, TrainSeconds = 34f, RequiredStructureLevel = 4, SpellResistanceFactor = 0.80f,
                ModelPath = "Models/StrategicMiniBosses/mb_cerbero_ossario",
                ModelHeight = 2.95f, IconKey = "Textures/UI/StrategicMiniBosses/Portraits/portrait_mb_cerbero_ossario",
                PortraitPath = "Textures/UI/StrategicMiniBosses/Portraits/portrait_mb_cerbero_ossario",
                SourceClassOrSpeciesId = "mb_cerbero_ossario", Level = 4, XpValue = 120, BountyMinerals = 50,
                Tags = SquadUnitTags.Biological | SquadUnitTags.ArmoredTag | SquadUnitTags.Massive,
                BonusDamageAmount = 16, BonusVsTags = SquadUnitTags.Biological,
                UnitAbilities = new[]
                {
                    MakeAb("arc_cer_taunt", "Uivo do Ossario", SquadAbilityKind.Taunt, 0, 12f, 0f, radius: 6.5f, mana: 25, duration: 4f, priority: 3),
                    MakeAb("arc_cer_cleave", "Investida Tripla", SquadAbilityKind.AreaDamage, 125, 11f, 5.5f, radius: 3.6f, mana: 35, minEnemies: 2, priority: 2)
                }
            });

            Add(new SquadUnitDef
            {
                Id = "arc_ship_sniper", NamePt = "Atiradora do Vazio",
                DescriptionPt = "T3 Armada Arconde - Fragata sniper de alcance extremo contra encouracados e unidades massivas.",
                Faction = SquadFaction.Void, Role = SquadUnitRole.Ranged, Branch = SquadTroopBranch.AirShip, Hotkey = "S",
                MaxHp = 710, MaxMana = 150, HpRegen = 1.2f, ManaRegen = 3.5f, Armor = 4, ArmorType = SquadArmorType.Light,
                Damage = 64, DamageSpread = 6, AttackType = SquadAttackType.Pierce, AttackRange = 14.5f, AttackCooldown = 1.85f,
                MoveSpeed = 5.4f, SightRange = 16f, Radius = 1.15f, Supply = 4,
                CostMinerals = 255, CostMetals = 150, TrainSeconds = 30f, RequiredStructureLevel = 3,
                IsFlying = true, FlightAltitude = 7.4f, CanTargetAir = true, CanTargetGround = true,
                ModelPath = "Models/Ships/Enemies/enemy_space_sniper",
                ModelHeight = 2.9f, IconKey = "Textures/UI/PlanetaryConquest/Units/arc_ship_sniper",
                PortraitPath = "Textures/UI/PlanetaryConquest/Units/arc_ship_sniper",
                SourceClassOrSpeciesId = "enemy_space_sniper", Level = 3, XpValue = 90, BountyMinerals = 40,
                Tags = SquadUnitTags.Mechanical | SquadUnitTags.ArmoredTag,
                BonusDamageAmount = 22, BonusVsTags = SquadUnitTags.Massive | SquadUnitTags.ArmoredTag,
                PreferredTargetTags = SquadUnitTags.Massive | SquadUnitTags.ArmoredTag,
                UnitAbilities = new[]
                {
                    MakeAb("arc_snp_rail", "Raio Ruptor de Casco", SquadAbilityKind.ArmorShred, 95, 10f, 14.5f, mana: 30, duration: 6f, effectValue: 4f, priority: 2, targetTags: SquadUnitTags.ArmoredTag),
                    MakeAb("arc_snp_lock", "Perfura-Nucleo", SquadAbilityKind.Damage, 160, 11f, 14.5f, mana: 35, priority: 1)
                }
            });

            Add(new SquadUnitDef
            {
                Id = "arc_ship_carrier", NamePt = "Porta-Naves Leviata",
                DescriptionPt = "T5 Armada Arconde - Nave-mae detectora que lanca enxameadores do vazio continuamente.",
                Faction = SquadFaction.Void, Role = SquadUnitRole.Elite, Branch = SquadTroopBranch.AirShip, Hotkey = "L",
                MaxHp = 2250, MaxMana = 260, HpRegen = 2.2f, ManaRegen = 4.2f, Armor = 8, ArmorType = SquadArmorType.Fortified,
                Damage = 58, DamageSpread = 6, AttackType = SquadAttackType.Chaos, AttackRange = 12.0f, AttackCooldown = 1.65f,
                MoveSpeed = 4.0f, SightRange = 16.5f, Radius = 1.6f, Supply = 6,
                CostMinerals = 430, CostMetals = 270, TrainSeconds = 42f, RequiredStructureLevel = 5,
                IsFlying = true, FlightAltitude = 8.4f, IsDetector = true, DetectionRadius = 16f, CanTargetAir = true, CanTargetGround = true,
                ModelPath = "Models/Ships/Enemies/enemy_leviathan_dreadnought",
                ModelHeight = 4.4f, IconKey = "Textures/UI/PlanetaryConquest/Units/arc_ship_carrier",
                PortraitPath = "Textures/UI/PlanetaryConquest/Units/arc_ship_carrier",
                SourceClassOrSpeciesId = "enemy_leviathan_dreadnought", Level = 5, XpValue = 180, BountyMinerals = 85,
                Tags = SquadUnitTags.Mechanical | SquadUnitTags.Massive | SquadUnitTags.ArmoredTag | SquadUnitTags.Detector,
                UnitAbilities = new[]
                {
                    MakeAb("arc_car_launch", "Lancar Enxameadores", SquadAbilityKind.Summon, 0, 24f, 6.0f, mana: 45, duration: 18f, summonUnitId: "sum_void_mite", summonCount: 2, priority: 2),
                    MakeAb("arc_car_reveal", "Varredura Abissal", SquadAbilityKind.Reveal, 0, 14f, 14.0f, radius: 10.0f, mana: 30, duration: 8f, priority: 3, targetTags: SquadUnitTags.Cloaked)
                }
            });
        }

        private static void RegisterAnuTacticalTroops(Action<SquadUnitDef> addUnit)
        {
            SquadUnitDef Add(SquadUnitDef def)
            {
                addUnit(def);
                _anuTacticalUnits.Add(def);
                return def;
            }

            Add(new SquadUnitDef
            {
                Id = "anu_det_probe", NamePt = "Sonda Detectora ANU",
                DescriptionPt = "T2 ANU - Sonda aerea furtiva e detectora que revela emboscadas e retarda inimigos.",
                Faction = SquadFaction.Expedition, Role = SquadUnitRole.Caster, Branch = SquadTroopBranch.AirShip, Hotkey = "P",
                MaxHp = 220, MaxMana = 170, HpRegen = 0.7f, ManaRegen = 3.6f, Armor = 1, ArmorType = SquadArmorType.Light,
                Damage = 9, DamageSpread = 2, AttackType = SquadAttackType.Magic, AttackRange = 7.5f, AttackCooldown = 1.6f,
                MoveSpeed = 5.8f, SightRange = 15.5f, Radius = 0.52f, Supply = 1, CostMinerals = 95, CostMetals = 40, TrainSeconds = 15f,
                RequiredStructureLevel = 2, IsFlying = true, FlightAltitude = 4.6f, IsDetector = true, DetectionRadius = 15f, StartsCloaked = true,
                ModelPath = "Models/SquadBattle/Units/anu_det_probe",
                FallbackModelPath = "Models/Props/collector_concept_02_hover_drone",
                ModelHeight = 1.3f, IconKey = "Textures/UI/PlanetaryConquest/Units/anu_det_probe",
                PortraitPath = "Textures/UI/PlanetaryConquest/Units/anu_det_probe", Level = 2, XpValue = 32, BountyMinerals = 14,
                Tags = SquadUnitTags.Mechanical | SquadUnitTags.LightTag | SquadUnitTags.Detector | SquadUnitTags.Cloaked | SquadUnitTags.Hover,
                UnitAbilities = new[]
                {
                    MakeAb("anu_prb_reveal", "Pulso Detector", SquadAbilityKind.Reveal, 0, 12f, 12.0f, radius: 10.0f, mana: 25, duration: 8f, priority: 3, targetTags: SquadUnitTags.Cloaked),
                    MakeAb("anu_prb_slow", "Campo Retardador", SquadAbilityKind.Slow, 16, 9f, 8.0f, mana: 20, duration: 4f, effectValue: 0.30f, priority: 2)
                }
            });

            Add(new SquadUnitDef
            {
                Id = "anu_aa_harpy", NamePt = "Garca Interditora",
                DescriptionPt = "T2 ANU - Sentinela mecanica anti-aerea que imobiliza voadores com rede magnetica (Ensnare).",
                Faction = SquadFaction.Expedition, Role = SquadUnitRole.Ranged, Branch = SquadTroopBranch.Monster, Hotkey = "I",
                MaxHp = 440, MaxMana = 130, HpRegen = 0.8f, ManaRegen = 3.0f, Armor = 2, ArmorType = SquadArmorType.Medium,
                Damage = 24, DamageSpread = 4, AttackType = SquadAttackType.Pierce, AttackRange = 9.5f, AttackCooldown = 1.35f,
                MoveSpeed = 4.9f, SightRange = 13f, Radius = 0.68f, Supply = 2, CostMinerals = 145, CostMetals = 55, TrainSeconds = 19f,
                RequiredStructureLevel = 2, CanTargetAir = true, CanTargetGround = true,
                ModelPath = "Models/KharDun/monster_garca_mecanica",
                ModelHeight = 2.0f, IconKey = "Textures/UI/PlanetaryConquest/Units/anu_aa_harpy",
                PortraitPath = "Textures/UI/PlanetaryConquest/Units/anu_aa_harpy", Level = 2, XpValue = 45, BountyMinerals = 20,
                Tags = SquadUnitTags.Mechanical | SquadUnitTags.LightTag,
                BonusDamageAmount = 12, BonusVsTags = SquadUnitTags.LightTag,
                UnitAbilities = new[]
                {
                    MakeAb("anu_hrp_ensnare", "Rede Magnetica", SquadAbilityKind.Ensnare, 22, 10f, 9.5f, mana: 20, duration: 6f, priority: 3),
                    MakeAb("anu_hrp_lance", "Dardo Perfurador", SquadAbilityKind.Damage, 58, 8.5f, 9.5f, mana: 20, priority: 1)
                }
            });

            Add(new SquadUnitDef
            {
                Id = "anu_sw_spark", NamePt = "Vespa Centelha EMP",
                DescriptionPt = "T2 ANU - Drone biologico-mecanico suicida que detona pulso EMP drenando energia em area.",
                Faction = SquadFaction.Expedition, Role = SquadUnitRole.Melee, Branch = SquadTroopBranch.Monster, Hotkey = "X",
                MaxHp = 175, MaxMana = 80, HpRegen = 0.7f, ManaRegen = 2.5f, Armor = 0, ArmorType = SquadArmorType.Light,
                Damage = 18, DamageSpread = 3, AttackType = SquadAttackType.Spell, AttackRange = 1.6f, AttackCooldown = 1.15f,
                MoveSpeed = 6.2f, SightRange = 12f, Radius = 0.52f, Supply = 1, CostMinerals = 80, CostMetals = 35, TrainSeconds = 11f,
                RequiredStructureLevel = 2, IsFlying = true, FlightAltitude = 4.8f, CanTargetAir = true, CanTargetGround = true,
                ModelPath = "Models/KharDun/monster_vespa_mecanica",
                ModelHeight = 1.35f, IconKey = "Textures/UI/PlanetaryConquest/Units/anu_sw_spark",
                PortraitPath = "Textures/UI/PlanetaryConquest/Units/anu_sw_spark", Level = 2, XpValue = 30, BountyMinerals = 12,
                Tags = SquadUnitTags.Mechanical | SquadUnitTags.LightTag | SquadUnitTags.Suicide,
                BonusDamageAmount = 30, BonusVsTags = SquadUnitTags.Mechanical | SquadUnitTags.Psionic,
                PreferredTargetTags = SquadUnitTags.Psionic | SquadUnitTags.Mechanical,
                UnitAbilities = new[]
                {
                    MakeAb("anu_spk_detonate", "Sobrecarga EMP", SquadAbilityKind.SuicideDetonate, 110, 1f, 1.6f, radius: 3.2f, mana: 0, effectValue: 60f, priority: 4, suicideEffects: SquadSuicideEffectFlags.Emp | SquadSuicideEffectFlags.Stun),
                    MakeAb("anu_spk_burn", "Descarga Ionica", SquadAbilityKind.ManaBurn, 60, 8f, 3.5f, mana: 15, effectValue: 60f, priority: 2, targetTags: SquadUnitTags.Psionic)
                }
            });

            Add(new SquadUnitDef
            {
                Id = "anu_inf_stealth", NamePt = "Espectro Infiltrador ANU",
                DescriptionPt = "T3 ANU - Operativo furtivo de alta velocidade com salto de fase e silencio contra conjuradores.",
                Faction = SquadFaction.Expedition, Role = SquadUnitRole.Elite, Branch = SquadTroopBranch.GroundClass, Hotkey = "F",
                MaxHp = 450, MaxMana = 140, HpRegen = 0.9f, ManaRegen = 3.2f, Armor = 2, ArmorType = SquadArmorType.Light,
                Damage = 32, DamageSpread = 4, AttackType = SquadAttackType.Pierce, AttackRange = 1.9f, AttackCooldown = 1.05f,
                MoveSpeed = 5.4f, SightRange = 12.5f, Radius = 0.56f, Supply = 3, CostMinerals = 195, CostMetals = 85, CostOrganic = 40, TrainSeconds = 24f,
                RequiredStructureLevel = 3, StartsCloaked = true,
                ModelPath = "Models/SquadBattle/Units/anu_inf_stealth",
                FallbackModelPath = "Models/Characters/Classes/Class_18_EspectroFase",
                ModelHeight = 1.88f, IconKey = "Textures/UI/PlanetaryConquest/Units/anu_inf_stealth",
                PortraitPath = "Textures/UI/PlanetaryConquest/Units/anu_inf_stealth", Level = 3, XpValue = 62, BountyMinerals = 26,
                Tags = SquadUnitTags.Biological | SquadUnitTags.LightTag | SquadUnitTags.Cloaked,
                BonusDamageAmount = 10, BonusVsTags = SquadUnitTags.Psionic | SquadUnitTags.LightTag,
                PreferredTargetTags = SquadUnitTags.Psionic | SquadUnitTags.LightTag,
                UnitAbilities = new[]
                {
                    MakeAb("anu_stl_blink", "Salto de Fase", SquadAbilityKind.BlinkStrike, 92, 9f, 6.5f, mana: 25, priority: 2),
                    MakeAb("anu_stl_silence", "Interferencia Neural", SquadAbilityKind.Silence, 28, 12f, 5.5f, mana: 30, duration: 4f, priority: 3, targetTags: SquadUnitTags.Psionic)
                }
            });

            Add(new SquadUnitDef
            {
                Id = "anu_ship_carrier", NamePt = "Porta-Drones Cosmico ANU",
                DescriptionPt = "T5 Armada ANU - Nave-mae detectora que lanca drones interceptadores e projeta escudo de frota.",
                Faction = SquadFaction.Expedition, Role = SquadUnitRole.Elite, Branch = SquadTroopBranch.AirShip, Hotkey = "C",
                MaxHp = 2300, MaxMana = 260, HpRegen = 2.2f, ManaRegen = 4.2f, Armor = 8, ArmorType = SquadArmorType.Fortified,
                Damage = 55, DamageSpread = 6, AttackType = SquadAttackType.Chaos, AttackRange = 12.0f, AttackCooldown = 1.65f,
                MoveSpeed = 4.0f, SightRange = 16.5f, Radius = 1.6f, Supply = 6,
                CostMinerals = 420, CostMetals = 265, TrainSeconds = 42f, RequiredStructureLevel = 5,
                IsFlying = true, FlightAltitude = 8.4f, IsDetector = true, DetectionRadius = 16f, CanTargetAir = true, CanTargetGround = true,
                ModelPath = "Models/Ships/ship_cosmic_base",
                ModelHeight = 4.4f, IconKey = "Textures/UI/PlanetaryConquest/Units/anu_ship_carrier",
                PortraitPath = "Textures/UI/PlanetaryConquest/Units/anu_ship_carrier",
                SourceClassOrSpeciesId = "ship_cosmic_base", Level = 5, XpValue = 180, BountyMinerals = 85,
                Tags = SquadUnitTags.Mechanical | SquadUnitTags.Massive | SquadUnitTags.ArmoredTag | SquadUnitTags.Detector,
                UnitAbilities = new[]
                {
                    MakeAb("anu_car_launch", "Lancar Drones", SquadAbilityKind.Summon, 0, 24f, 6.0f, mana: 45, duration: 18f, summonUnitId: "sum_interceptor_drone", summonCount: 2, priority: 2),
                    MakeAb("anu_car_shield", "Escudo de Frota", SquadAbilityKind.Shield, 180, 13f, 9.0f, radius: 6.5f, mana: 35, duration: 8f, hpThreshold: 0.72f, priority: 3)
                }
            });

            Add(new SquadUnitDef
            {
                Id = "anu_mon_purge", NamePt = "Polipo Purificador",
                DescriptionPt = "T3 ANU - Organismo acustico que dissipa buffs inimigos, limpa debuffs aliados e pune invocacoes.",
                Faction = SquadFaction.Expedition, Role = SquadUnitRole.Caster, Branch = SquadTroopBranch.Monster, Hotkey = "U",
                MaxHp = 540, MaxMana = 220, HpRegen = 1.0f, ManaRegen = 4.0f, Armor = 2, ArmorType = SquadArmorType.Light,
                Damage = 22, DamageSpread = 4, AttackType = SquadAttackType.Magic, AttackRange = 8.5f, AttackCooldown = 1.5f,
                MoveSpeed = 4.4f, SightRange = 13f, Radius = 0.72f, Supply = 3, CostMinerals = 175, CostMetals = 85, CostOrganic = 40, TrainSeconds = 22f,
                RequiredStructureLevel = 3,
                ModelPath = "Models/PlanetaryMonsters/pm_polipo_acustico",
                ModelHeight = 2.0f, IconKey = "Textures/UI/PlanetaryMonsters/Portraits/portrait_pm_polipo_acustico",
                PortraitPath = "Textures/UI/PlanetaryMonsters/Portraits/portrait_pm_polipo_acustico",
                SourceClassOrSpeciesId = "pm_polipo_acustico", Level = 3, XpValue = 60, BountyMinerals = 26,
                Tags = SquadUnitTags.Biological | SquadUnitTags.Psionic | SquadUnitTags.LightTag,
                UnitAbilities = new[]
                {
                    MakeAb("anu_prg_dispel", "Onda Purificadora", SquadAbilityKind.Dispel, 120, 10f, 9.0f, radius: 5.0f, mana: 30, priority: 3, targetTags: SquadUnitTags.Summoned),
                    MakeAb("anu_prg_slow", "Ressonancia Viscosa", SquadAbilityKind.Slow, 24, 9f, 8.5f, mana: 20, duration: 4.5f, effectValue: 0.35f, priority: 2)
                }
            });

            Add(new SquadUnitDef
            {
                Id = "anu_mon_mb_basalto", NamePt = "Cao de Basalto-Magma",
                DescriptionPt = "T4 ANU - Mini-boss blindado que provoca inimigos nao-heroicos e derrete armaduras.",
                Faction = SquadFaction.Expedition, Role = SquadUnitRole.Elite, Branch = SquadTroopBranch.Monster, Hotkey = "B",
                MaxHp = 1580, MaxMana = 150, HpRegen = 1.5f, ManaRegen = 3.0f, Armor = 6, ArmorType = SquadArmorType.Heavy,
                Damage = 50, DamageSpread = 6, AttackType = SquadAttackType.Chaos, AttackRange = 2.3f, AttackCooldown = 1.35f,
                SplashRadius = 2.0f, MoveSpeed = 4.6f, SightRange = 13f, Radius = 0.95f, Supply = 5,
                CostMinerals = 315, CostMetals = 160, CostOrganic = 75, TrainSeconds = 34f, RequiredStructureLevel = 4, SpellResistanceFactor = 0.80f,
                ModelPath = "Models/StrategicMiniBosses/mb_cao_basalto_magma",
                ModelHeight = 2.85f, IconKey = "Textures/UI/StrategicMiniBosses/Portraits/portrait_mb_cao_basalto_magma",
                PortraitPath = "Textures/UI/StrategicMiniBosses/Portraits/portrait_mb_cao_basalto_magma",
                SourceClassOrSpeciesId = "mb_cao_basalto_magma", Level = 4, XpValue = 120, BountyMinerals = 48,
                Tags = SquadUnitTags.Biological | SquadUnitTags.ArmoredTag | SquadUnitTags.Massive,
                BonusDamageAmount = 16, BonusVsTags = SquadUnitTags.ArmoredTag,
                UnitAbilities = new[]
                {
                    MakeAb("anu_bas_taunt", "Rugido de Basalto", SquadAbilityKind.Taunt, 0, 12f, 0f, radius: 6.5f, mana: 25, duration: 4f, priority: 3),
                    MakeAb("anu_bas_shred", "Mordida de Magma", SquadAbilityKind.ArmorShred, 90, 9.5f, 4.5f, mana: 25, duration: 6f, effectValue: 4f, priority: 2, targetTags: SquadUnitTags.ArmoredTag)
                }
            });
        }

        private static SquadUnitDef BuildCreep(
            string id, string name, string model, int level, int hp, int dmg, float range,
            int xp, int bounty, float height, SquadAttackType atkType = SquadAttackType.Normal,
            SquadArmorType armType = SquadArmorType.Medium, int armor = -1, float speed = 4.0f,
            float splash = 0f, bool flying = false, float flightAlt = 0f, bool detector = false,
            float detRadius = 0f, bool cloaked = false, SquadUnitTags extraTags = SquadUnitTags.None,
            SquadAbilityDef[] abilities = null, string descExtra = null, string fallbackModel = null)
        {
            var d = new SquadUnitDef
            {
                Id = id,
                NamePt = name,
                DescriptionPt = "Criatura selvagem (nivel " + level + ")." + (string.IsNullOrEmpty(descExtra) ? " Derrote para ganhar XP e cristais." : " " + descExtra),
                Faction = SquadFaction.Neutral,
                Role = SquadUnitRole.Creep,
                Branch = SquadTroopBranch.Monster,
                MaxHp = hp,
                MaxMana = abilities != null && abilities.Length > 0 ? 150 : 0,
                HpRegen = 1.0f + level * 0.15f,
                ManaRegen = 2.5f,
                Armor = armor >= 0 ? armor : (1 + level / 3),
                ArmorType = armType,
                Damage = dmg,
                DamageSpread = 2 + level,
                AttackType = atkType,
                AttackRange = range,
                AttackCooldown = level >= 8 ? 1.55f : 1.45f,
                SplashRadius = splash,
                MoveSpeed = speed,
                SightRange = Math.Max(9f, detRadius > 0f ? detRadius : 9f + level * 0.4f),
                Radius = 0.6f + height * 0.12f,
                Supply = 0,
                ModelPath = model,
                FallbackModelPath = fallbackModel,
                ModelHeight = height,
                IconKey = "squad_" + id,
                Level = level,
                XpValue = xp,
                BountyMinerals = bounty,
                IsFlying = flying,
                FlightAltitude = flying ? (flightAlt > 0f ? flightAlt : 5.2f) : 0f,
                IsDetector = detector,
                DetectionRadius = detRadius,
                StartsCloaked = cloaked,
                Tags = SquadUnitTags.Biological | extraTags
                    | (detector ? SquadUnitTags.Detector : SquadUnitTags.None)
                    | (cloaked ? SquadUnitTags.Cloaked : SquadUnitTags.None),
                UnitAbilities = abilities ?? Array.Empty<SquadAbilityDef>()
            };
            SquadCombatRules.ApplyCreepTierRules(d);
            return d;
        }

        private static void RegisterExpandedNeutralCreeps(Action<SquadUnitDef> addUnit)
        {
            // Verde (Lv 1-2) - 2 novos (somados a creep_sapo e creep_guaxinim = 4)
            addUnit(BuildCreep("creep_trilobita", "Trilobita Ciano", "Models/ConquestMonsters/cq02_acaro_ferreiro",
                1, 260, 10, 1.5f, 30, 14, 1.05f, armType: SquadArmorType.Heavy, armor: 2, extraTags: SquadUnitTags.ArmoredTag,
                fallbackModel: "Models/PlanetaryMonsters/pm_trilobita_ciano"));

            addUnit(BuildCreep("creep_calice", "Calice de Ametista", "Models/ConquestMonsters/cq04_andarilho_fungico",
                2, 310, 14, 6.5f, 45, 20, 1.3f, atkType: SquadAttackType.Magic, armType: SquadArmorType.Unarmored, armor: 0, extraTags: SquadUnitTags.Psionic,
                fallbackModel: "Models/PlanetaryMonsters/pm_calice_ametista"));

            // Laranja (Lv 3-5) - 3 novos (somados a creep_cao e creep_espreitador = 5)
            addUnit(BuildCreep("creep_farol", "Farol Abissal", "Models/ConquestMonsters/cq07_vigia_mil_olhos",
                4, 580, 19, 7.0f, 80, 34, 1.9f, atkType: SquadAttackType.Magic, armType: SquadArmorType.Light, armor: 2,
                detector: true, detRadius: 14f, extraTags: SquadUnitTags.Psionic,
                abilities: new[] { MakeAb("crp_farol_rev", "Claridade Abissal", SquadAbilityKind.Reveal, 0, 14f, 11f, radius: 10f, mana: 20, duration: 8f, priority: 3, targetTags: SquadUnitTags.Cloaked) },
                descExtra: "Detector natural que revela unidades furtivas.",
                fallbackModel: "Models/PlanetaryMonsters/pm_farol_abissal"));

            addUnit(BuildCreep("creep_pangolim", "Pangolim de Ametista", "Models/ConquestMonsters/cq08_bisao_basalto",
                4, 720, 18, 1.8f, 90, 38, 1.7f, atkType: SquadAttackType.Normal, armType: SquadArmorType.Heavy, armor: 5,
                speed: 3.8f, extraTags: SquadUnitTags.ArmoredTag,
                abilities: new[] { MakeAb("crp_pang_slow", "Rolo de Quartzo", SquadAbilityKind.Slow, 28, 11f, 3.5f, mana: 20, duration: 3.5f, effectValue: 0.30f, priority: 2) },
                fallbackModel: "Models/PlanetaryMonsters/pm_pangolim_ametista"));

            addUnit(BuildCreep("creep_goblin", "Goblin do Tesouro", "Models/ConquestMonsters/cq09_rato_garimpeiro",
                5, 650, 16, 1.6f, 160, 180, 1.45f, atkType: SquadAttackType.Normal, armType: SquadArmorType.Light, armor: 2,
                speed: 4.9f, extraTags: SquadUnitTags.LightTag,
                descExtra: "Acampamento Jackpot: recompensa macica de cristais e XP!",
                fallbackModel: "Models/Monsters/monster_jackpot_goblin"));

            // Vermelho (Lv 6-7) - 4 novos (somados a creep_wyvern = 5)
            addUnit(BuildCreep("creep_hidra_orq", "Hidra Orquidea", "Models/ConquestMonsters/cq11_colosso_luloide_pantano",
                6, 1180, 32, 6.2f, 165, 62, 2.7f, atkType: SquadAttackType.Magic, armType: SquadArmorType.Heavy, armor: 3,
                extraTags: SquadUnitTags.ArmoredTag,
                abilities: new[] { MakeAb("crp_hidra_psn", "Nectar Peconhento", SquadAbilityKind.PoisonDoT, 25, 9f, 7f, mana: 25, duration: 5f, effectValue: 14f, priority: 2) },
                fallbackModel: "Models/PlanetaryMonsters/pm_hidra_orquidea"));

            addUnit(BuildCreep("creep_escorp_carm", "Escorpiao Carmesim", "Models/ConquestMonsters/cq12_centauro_aranha_obsidiana",
                7, 1580, 42, 2.3f, 220, 88, 2.85f, atkType: SquadAttackType.Chaos, armType: SquadArmorType.Heavy, armor: 5,
                speed: 4.4f, extraTags: SquadUnitTags.ArmoredTag | SquadUnitTags.Massive,
                abilities: new[] { MakeAb("crp_esc_shred", "Ferrao Corrosivo", SquadAbilityKind.ArmorShred, 58, 10f, 4f, mana: 25, duration: 6f, effectValue: 4f, priority: 2) },
                fallbackModel: "Models/StrategicMiniBosses/mb_escorpiao_carmesim"));

            addUnit(BuildCreep("creep_devorador_fauces", "Devorador de Fauces", "Models/ConquestMonsters/cq13_ogro_ferro_fundido",
                7, 1720, 45, 2.5f, 240, 95, 3.1f, atkType: SquadAttackType.Chaos, armType: SquadArmorType.Heavy, armor: 5,
                speed: 4.1f, splash: 2.6f, extraTags: SquadUnitTags.ArmoredTag | SquadUnitTags.Massive,
                fallbackModel: "Models/StrategicMiniBosses/mb_devorador_fauces"));

            addUnit(BuildCreep("creep_dragao_3cab", "Dragao Tricefalo de Cristal", "Models/ConquestMonsters/cq14_manticora_alada_elemental",
                7, 1840, 44, 7.2f, 260, 105, 3.8f, atkType: SquadAttackType.Chaos, armType: SquadArmorType.Heavy, armor: 4,
                speed: 4.6f, splash: 2.2f, flying: true, flightAlt: 5.8f, extraTags: SquadUnitTags.ArmoredTag | SquadUnitTags.Massive,
                fallbackModel: "Models/KharDun/monster_dragao_tres_cabecas"));

            // Boss (Lv 8-10) - 3 novos (somados a creep_dragao = 4)
            addUnit(BuildCreep("creep_cosmo_leviata", "Leviata Cosmico", "Models/ConquestMonsters/cq16_raia_vazio_abissal",
                9, 3250, 62, 7.8f, 520, 195, 5.8f, atkType: SquadAttackType.Chaos, armType: SquadArmorType.Heavy, armor: 6,
                speed: 4.2f, splash: 3.0f, flying: true, flightAlt: 7.2f, detector: true, detRadius: 15f,
                extraTags: SquadUnitTags.Massive | SquadUnitTags.ArmoredTag,
                fallbackModel: "Models/SpaceMonsters/sm_leviathan_evo"));

            addUnit(BuildCreep("creep_cosmo_hierof", "Hierofante do Vazio", "Models/ConquestMonsters/cq17_arauto_cefalopode_eclipse",
                9, 2950, 58, 9.0f, 540, 210, 5.4f, atkType: SquadAttackType.Chaos, armType: SquadArmorType.Hero, armor: 5,
                speed: 4.3f, splash: 2.6f, flying: true, flightAlt: 7.0f,
                extraTags: SquadUnitTags.Psionic | SquadUnitTags.Massive | SquadUnitTags.MagicImmune,
                abilities: new[] { MakeAb("crp_hier_sil", "Decreto do Vazio", SquadAbilityKind.Silence, 65, 13f, 9f, mana: 35, duration: 3.5f, priority: 3) },
                descExtra: "Imune a ataques magicos comuns (MagicImmune).",
                fallbackModel: "Models/SpaceMonsters/sm_void_hierophant"));

            addUnit(BuildCreep("creep_cosmo_dragon", "Dragao Cosmico Primordial", "Models/ConquestMonsters/cq18_serpente_dragao_estelar",
                10, 4200, 74, 8.2f, 700, 280, 6.2f, atkType: SquadAttackType.Chaos, armType: SquadArmorType.Divine, armor: 7,
                speed: 4.6f, splash: 3.4f, flying: true, flightAlt: 7.8f, detector: true, detRadius: 16f,
                extraTags: SquadUnitTags.Psionic | SquadUnitTags.Massive | SquadUnitTags.Heroic | SquadUnitTags.ArmoredTag,
                abilities: new[] { MakeAb("crp_cdrg_nova", "Sopro Primordial", SquadAbilityKind.AreaDamage, 145, 12f, 8.5f, radius: 4.4f, mana: 40, minEnemies: 2, priority: 2) },
                descExtra: "Chefe supremo com armadura Divina: apenas dano Chaos atravessa 100%.",
                fallbackModel: "Models/SpaceMonsters/sm_cosmic_dragon"));
        }

        private static void RegisterTheaterCreepVariants(Action<SquadUnitDef> addUnit)
        {
            void AddVar(string id, string name, string model, int level, int hp, int dmg, float range,
                int xp, int bounty, float height, SquadAttackType atkType = SquadAttackType.Normal,
                SquadArmorType armType = SquadArmorType.Medium, bool flying = false, float flightAlt = 0f,
                bool detector = false, bool cloaked = false, SquadUnitTags extraTags = SquadUnitTags.None)
            {
                var d = BuildCreep(id, name, model, level, hp, dmg, range, xp, bounty, height,
                    atkType, armType, flying: flying, flightAlt: flightAlt,
                    detector: detector, detRadius: detector ? 14f : 0f, cloaked: cloaked, extraTags: extraTags);
                addUnit(d);
                _theaterCreepVariants.Add(d);
            }

            // Ferrum-IX & Vulcao
            AddVar("creep_ferrum_sapo", "Sapo da Caldeira", "Models/PlanetaryMonsters/pm_sapo_caldeira", 2, 360, 14, 2.0f, 45, 20, 1.35f);
            AddVar("creep_ferrum_tardigrado", "Tardigrado de Ferro", "Models/PlanetaryMonsters/pm_tardigrado_ferro", 4, 690, 19, 1.7f, 85, 36, 1.65f, armType: SquadArmorType.Heavy, extraTags: SquadUnitTags.ArmoredTag);
            AddVar("creep_ferrum_espreitador", "Espreitador Dorsal", "Models/PlanetaryMonsters/pm_espreitador_dorsal", 5, 760, 25, 2.0f, 105, 42, 1.85f, atkType: SquadAttackType.Pierce);
            AddVar("creep_ferrum_coruja", "Coruja-Cogumelo", "Models/PlanetaryMonsters/pm_coruja_cogumelo", 3, 460, 17, 6.5f, 60, 26, 1.55f, atkType: SquadAttackType.Magic);
            AddVar("creep_ferrum_leviata", "Leviata de Areia", "Models/PlanetaryMonsters/pm_leviata_areia", 6, 1280, 34, 2.4f, 165, 64, 2.8f, armType: SquadArmorType.Heavy, extraTags: SquadUnitTags.Massive);

            // No-Zero & Aetherion
            AddVar("creep_nozero_sentinela", "Sentinela de Plasma", "Models/PlanetaryMonsters/pm_sentinela_plasma", 4, 590, 23, 7.8f, 88, 36, 1.9f, atkType: SquadAttackType.Magic, extraTags: SquadUnitTags.Psionic);
            AddVar("creep_nozero_orbe", "Orbe de Mobius", "Models/PlanetaryMonsters/pm_orbe_mobius", 5, 720, 27, 8.0f, 110, 46, 2.0f, atkType: SquadAttackType.Magic, flying: true, flightAlt: 4.8f, detector: true, extraTags: SquadUnitTags.Psionic);
            AddVar("creep_nozero_anemona", "Anemona de Quartzo", "Models/PlanetaryMonsters/pm_anemona_quartzo", 3, 490, 18, 6.5f, 65, 28, 1.6f, atkType: SquadAttackType.Magic);
            AddVar("creep_nozero_rei_coruja", "Rei Coruja de No-Zero", "Models/PlanetaryMonsters/pm_rei_coruja", 7, 1520, 41, 8.0f, 225, 92, 3.1f, atkType: SquadAttackType.Chaos, armType: SquadArmorType.Heavy, flying: true, flightAlt: 5.5f, extraTags: SquadUnitTags.Psionic);

            // Miragem de Vidro & Dunas
            AddVar("creep_miragem_tripode", "Tripode Espelho-Silica", "Models/PlanetaryMonsters/pm_tripode_espelho_silica", 4, 620, 23, 7.5f, 92, 38, 2.0f, atkType: SquadAttackType.Pierce);
            AddVar("creep_miragem_balanca", "Balanca Calice-Oraculo", "Models/PlanetaryMonsters/pm_balanca_calice_oraculo", 5, 740, 26, 7.8f, 115, 48, 2.1f, atkType: SquadAttackType.Magic, extraTags: SquadUnitTags.Psionic);
            AddVar("creep_miragem_peao", "Peao Litoide Ocular", "Models/PlanetaryMonsters/pm_peao_litoide_orbita_ocular", 3, 470, 17, 6.8f, 68, 28, 1.7f, detector: true);
            AddVar("creep_miragem_fole", "Fole Duna Sussurrante", "Models/PlanetaryMonsters/pm_fole_duna_vidro_sussurrante", 5, 810, 28, 7.2f, 120, 50, 2.2f, atkType: SquadAttackType.Magic, armType: SquadArmorType.Heavy);

            // Selva de Vyr & Vael-Mora
            AddVar("creep_vyr_bexiga", "Bexiga Torre-Esporos", "Models/PlanetaryMonsters/pm_bexiga_torre_esporos", 4, 660, 22, 7.0f, 90, 38, 2.1f, atkType: SquadAttackType.Magic);
            AddVar("creep_vyr_favo", "Favo Cesto Ambulante", "Models/PlanetaryMonsters/pm_favo_cesto_ambulante", 3, 510, 18, 1.8f, 68, 28, 1.75f);
            AddVar("creep_vyr_sino", "Sino Raiz Invertido", "Models/PlanetaryMonsters/pm_sino_raiz_invertido", 5, 780, 26, 6.8f, 112, 46, 2.25f, atkType: SquadAttackType.Magic);
            AddVar("creep_vyr_altar", "Altar Corola Bicefalo", "Models/PlanetaryMonsters/pm_altar_corola_bicefalo", 6, 1160, 33, 7.5f, 160, 62, 2.75f, atkType: SquadAttackType.Magic, armType: SquadArmorType.Heavy);
            AddVar("creep_vael_arac_osseo", "Aracnideo Osseo", "Models/VaelMora/Mobs/mob_aracnideo_osseo", 3, 470, 19, 1.9f, 66, 28, 1.55f, armType: SquadArmorType.Heavy);
            AddVar("creep_vael_arac_veneno", "Aracnideo Venenoso", "Models/VaelMora/Mobs/mob_aracnideo_veneno", 4, 580, 23, 2.0f, 84, 34, 1.65f, atkType: SquadAttackType.Pierce, cloaked: true);
            AddVar("creep_vael_serpente", "Serpente Cosmica Ancestral", "Models/VaelMora/Bosses/boss_serpente_cosmica", 8, 2450, 50, 5.2f, 410, 155, 4.8f, atkType: SquadAttackType.Chaos, armType: SquadArmorType.Heavy, extraTags: SquadUnitTags.Massive);

            // Fenda dos Destrocos
            AddVar("creep_fenda_quilha", "Quilha Ossaria do Vacuo", "Models/PlanetaryMonsters/pm_quilha_ossaria_vacuo", 5, 820, 29, 2.2f, 120, 48, 2.3f, armType: SquadArmorType.Heavy, extraTags: SquadUnitTags.ArmoredTag);
            AddVar("creep_fenda_mola", "Mola Abissal Ventosa", "Models/PlanetaryMonsters/pm_mola_abissal_ventosa", 4, 650, 24, 6.8f, 94, 40, 1.95f, atkType: SquadAttackType.Magic);
            AddVar("creep_fenda_vertebra", "Vertebra Catedral Ambulante", "Models/PlanetaryMonsters/pm_vertebra_catedral_ambulante", 6, 1240, 35, 2.5f, 170, 66, 2.95f, armType: SquadArmorType.Heavy, extraTags: SquadUnitTags.Massive);
            AddVar("creep_fenda_mandibula", "Fenda Mandibula Tricefala", "Models/PlanetaryMonsters/pm_fenda_mandibula_tricefala", 6, 1180, 37, 2.4f, 175, 68, 2.85f, atkType: SquadAttackType.Pierce, extraTags: SquadUnitTags.ArmoredTag);

            // Eclipse Perpetuo
            AddVar("creep_eclipse_turibulo", "Turibulo Vivo da Aurora", "Models/PlanetaryMonsters/pm_turibulo_vivo_aurora", 5, 790, 28, 7.6f, 120, 50, 2.25f, atkType: SquadAttackType.Magic, extraTags: SquadUnitTags.Psionic);
            AddVar("creep_eclipse_coluna", "Coluna Cerebro Incandescente", "Models/PlanetaryMonsters/pm_coluna_cerebro_incandescente", 6, 1150, 36, 8.2f, 168, 65, 2.8f, atkType: SquadAttackType.Magic, extraTags: SquadUnitTags.Psionic);
            AddVar("creep_eclipse_estalagmite", "Estalagmite Fossil de Gelo", "Models/PlanetaryMonsters/pm_estalagmite_fossil_gelo", 5, 920, 26, 2.2f, 125, 52, 2.4f, armType: SquadArmorType.Heavy, extraTags: SquadUnitTags.ArmoredTag);

            // Mar de Nevoa Omega & Oceania
            AddVar("creep_nevoa_boia", "Boia-Pulmao de Sal Ionico", "Models/PlanetaryMonsters/pm_boia_pulmao_sal_ionico", 3, 490, 17, 6.2f, 65, 28, 1.8f, atkType: SquadAttackType.Magic);
            AddVar("creep_nevoa_vela", "Vela Ossea da Tempestade", "Models/PlanetaryMonsters/pm_vela_ossea_tempestade", 5, 810, 28, 7.5f, 120, 48, 2.4f, atkType: SquadAttackType.Pierce, flying: true, flightAlt: 4.9f);
            AddVar("creep_nevoa_sifao", "Sifao Turbina Vivo", "Models/PlanetaryMonsters/pm_sifao_turbina_vivo", 4, 660, 23, 6.5f, 92, 38, 2.0f, atkType: SquadAttackType.Magic);
            AddVar("creep_nevoa_quilha", "Quilha Eletro-Mare", "Models/PlanetaryMonsters/pm_quilha_eletro_mare", 6, 1120, 34, 7.2f, 162, 64, 2.65f, atkType: SquadAttackType.Magic, flying: true, flightAlt: 5.0f, extraTags: SquadUnitTags.ArmoredTag);

            // Khar-Dun & Planetas Secretos / Espaco
            AddVar("creep_khardun_sapo", "Sapo Automato de Khar-Dun", "Models/KharDun/monster_sapo_automato", 2, 330, 12, 1.6f, 42, 18, 1.25f, extraTags: SquadUnitTags.Mechanical);
            AddVar("creep_khardun_besouro", "Besouro de Cristal", "Models/KharDun/monster_besouro_cristal", 3, 480, 17, 1.8f, 62, 26, 1.5f, armType: SquadArmorType.Heavy, extraTags: SquadUnitTags.ArmoredTag);
            AddVar("creep_khardun_golem", "Golem de Cogumelo", "Models/KharDun/monster_golem_cogumelo", 4, 710, 21, 2.0f, 88, 36, 2.05f, armType: SquadArmorType.Heavy);
            AddVar("creep_khardun_cavaleiro", "Cavaleiro Espectral", "Models/KharDun/monster_cavaleiro_espectral", 6, 1180, 36, 2.3f, 168, 66, 2.4f, atkType: SquadAttackType.Magic, cloaked: true, extraTags: SquadUnitTags.Psionic);
            AddVar("creep_khardun_juggernaut", "Juggernaut Blindado", "Models/KharDun/monster_juggernaut_blindado", 6, 1380, 34, 2.3f, 175, 70, 2.75f, atkType: SquadAttackType.Siege, armType: SquadArmorType.Heavy, extraTags: SquadUnitTags.Mechanical | SquadUnitTags.ArmoredTag);
            AddVar("creep_khardun_colosso", "Colosso Subterraneo", "Models/KharDun/boss_colosso_subterraneo", 8, 2550, 52, 2.8f, 400, 150, 4.5f, atkType: SquadAttackType.Chaos, armType: SquadArmorType.Heavy, extraTags: SquadUnitTags.Massive | SquadUnitTags.ArmoredTag);

            AddVar("creep_sm_bird", "Ave Celestial do Eter", "Models/SpaceMonsters/sm_celestial_bird", 6, 980, 31, 8.0f, 155, 60, 3.0f, atkType: SquadAttackType.Pierce, flying: true, flightAlt: 6.2f, extraTags: SquadUnitTags.LightTag);
            AddVar("creep_sm_jelly", "Agua-Viva Fantasma", "Models/SpaceMonsters/sm_phantom_jellyfish", 6, 940, 30, 8.2f, 152, 60, 2.9f, atkType: SquadAttackType.Magic, flying: true, flightAlt: 6.0f, cloaked: true, extraTags: SquadUnitTags.Psionic);
            AddVar("creep_sm_whale", "Baleia do Veu Estelar", "Models/SpaceMonsters/sm_whale_veil", 7, 1750, 40, 8.5f, 240, 95, 4.4f, atkType: SquadAttackType.Chaos, armType: SquadArmorType.Heavy, flying: true, flightAlt: 6.8f, extraTags: SquadUnitTags.Massive);
            AddVar("creep_sm_obsidian_drake", "Draco de Obsidiana", "Models/SpaceMonsters/sm_draco_obsidianus", 7, 1680, 45, 7.8f, 250, 100, 4.0f, atkType: SquadAttackType.Chaos, armType: SquadArmorType.Heavy, flying: true, flightAlt: 6.4f, extraTags: SquadUnitTags.Massive | SquadUnitTags.ArmoredTag);
            AddVar("creep_sm_sakura_drake", "Draco de Petalas Estelares", "Models/SpaceMonsters/sm_sakura_dragon", 7, 1620, 43, 8.0f, 245, 98, 3.9f, atkType: SquadAttackType.Chaos, armType: SquadArmorType.Medium, flying: true, flightAlt: 6.5f, extraTags: SquadUnitTags.Psionic | SquadUnitTags.Massive);
        }

        private static void EnrichExistingBaseUnits(Dictionary<string, SquadUnitDef> allUnits)
        {
            void Set(string id, SquadUnitTags tags, int bonusDmg = 0, SquadUnitTags bonusVs = SquadUnitTags.None,
                bool detector = false, float detRadius = 0f, bool cloaked = false, float spellRes = 1f,
                bool canAir = true, SquadUnitTags pref = SquadUnitTags.None)
            {
                if (!allUnits.TryGetValue(id, out var u)) return;
                u.Tags = tags;
                u.BonusDamageAmount = bonusDmg;
                u.BonusVsTags = bonusVs;
                if (detector) { u.IsDetector = true; u.DetectionRadius = detRadius; u.Tags |= SquadUnitTags.Detector; }
                if (cloaked) { u.StartsCloaked = true; u.Tags |= SquadUnitTags.Cloaked; }
                u.SpellResistanceFactor = spellRes;
                u.CanTargetAir = canAir;
                u.PreferredTargetTags = pref;
            }

            Set(SquadCatalog.ExpWorker, SquadUnitTags.Mechanical | SquadUnitTags.LightTag);
            Set(SquadConquestCatalog.ExpWorkerDrone, SquadUnitTags.Mechanical | SquadUnitTags.LightTag | SquadUnitTags.Hover);
            Set(SquadConquestCatalog.ExpWorkerGolem, SquadUnitTags.Mechanical | SquadUnitTags.ArmoredTag);
            Set(SquadCatalog.ExpMelee, SquadUnitTags.Biological | SquadUnitTags.ArmoredTag, 4, SquadUnitTags.LightTag);
            Set(SquadCatalog.ExpRanged, SquadUnitTags.Biological | SquadUnitTags.LightTag, 5, SquadUnitTags.LightTag);
            Set(SquadCatalog.ExpCaster, SquadUnitTags.Biological | SquadUnitTags.Psionic | SquadUnitTags.LightTag);
            Set(SquadCatalog.ExpSiege, SquadUnitTags.Mechanical | SquadUnitTags.ArmoredTag, 16, SquadUnitTags.Structure, canAir: false, pref: SquadUnitTags.Structure);
            Set(SquadCatalog.ExpElite, SquadUnitTags.Biological | SquadUnitTags.ArmoredTag, 8, SquadUnitTags.ArmoredTag, spellRes: 0.90f);

            Set(SquadCatalog.VoidWorker, SquadUnitTags.Mechanical | SquadUnitTags.LightTag | SquadUnitTags.Hover);
            Set(SquadCatalog.VoidMelee, SquadUnitTags.Biological | SquadUnitTags.ArmoredTag, 4, SquadUnitTags.LightTag);
            Set(SquadCatalog.VoidRanged, SquadUnitTags.Biological | SquadUnitTags.LightTag, 5, SquadUnitTags.LightTag);
            Set(SquadCatalog.VoidCaster, SquadUnitTags.Biological | SquadUnitTags.Psionic | SquadUnitTags.LightTag);
            Set(SquadCatalog.VoidSiege, SquadUnitTags.Mechanical | SquadUnitTags.ArmoredTag, 15, SquadUnitTags.Structure, canAir: false, pref: SquadUnitTags.Structure);
            Set(SquadCatalog.VoidElite, SquadUnitTags.Biological | SquadUnitTags.ArmoredTag | SquadUnitTags.Psionic, 8, SquadUnitTags.ArmoredTag, spellRes: 0.90f);
        }

        private static void SyncAbilityDuration(SquadAbilityDef ab)
        {
            if (ab == null) return;
            if (ab.Duration > 0f && ab.DurationSeconds <= 0f)
                ab.DurationSeconds = ab.Duration;
            else if (ab.DurationSeconds > 0f && ab.Duration <= 0f)
                ab.Duration = ab.DurationSeconds;
            else if (ab.Duration > 0f && Math.Abs(ab.DurationSeconds - ab.Duration) > 0.0001f)
                ab.DurationSeconds = ab.Duration;
        }

        private static void EnrichAbilities(SquadUnitDef u, int aoeMinEnemies = 2, bool keepFirstAoeAtOne = false)
        {
            if (u?.UnitAbilities == null) return;
            for (int i = 0; i < u.UnitAbilities.Length; i++)
            {
                var ab = u.UnitAbilities[i];
                if (ab == null) continue;
                ab.AutocastEnabled = true;
                SyncAbilityDuration(ab);

                switch (ab.Kind)
                {
                    case SquadAbilityKind.Heal:
                        ab.AutocastHpThreshold = 0.66f;
                        ab.AutocastManaReserve = 10f;
                        ab.AutocastPriority = Math.Max(ab.AutocastPriority, 3);
                        break;
                    case SquadAbilityKind.Shield:
                        ab.AutocastHpThreshold = 0.72f;
                        ab.AutocastManaReserve = 10f;
                        ab.AutocastPriority = Math.Max(ab.AutocastPriority, 3);
                        break;
                    case SquadAbilityKind.Reveal:
                    case SquadAbilityKind.Ensnare:
                    case SquadAbilityKind.Dispel:
                    case SquadAbilityKind.ManaBurn:
                        ab.AutocastPriority = Math.Max(ab.AutocastPriority, 3);
                        break;
                    case SquadAbilityKind.Stun:
                    case SquadAbilityKind.Silence:
                    case SquadAbilityKind.Taunt:
                    case SquadAbilityKind.ArmorShred:
                    case SquadAbilityKind.Slow:
                        ab.AutocastPriority = Math.Max(ab.AutocastPriority, 2);
                        break;
                    case SquadAbilityKind.Rally:
                        ab.AutocastManaReserve = 20f;
                        ab.AutocastPriority = Math.Max(ab.AutocastPriority, 1);
                        break;
                    case SquadAbilityKind.AreaDamage:
                        if (ab.AutocastMinEnemies <= 1)
                            ab.AutocastMinEnemies = (keepFirstAoeAtOne && i == 0) ? 1 : aoeMinEnemies;
                        ab.AutocastPriority = Math.Max(ab.AutocastPriority, 1);
                        break;
                    case SquadAbilityKind.Summon:
                        ab.AutocastPriority = Math.Max(ab.AutocastPriority, 2);
                        break;
                }
            }
        }

        private static void EnrichExistingArcanaClasses(Dictionary<string, SquadUnitDef> allUnits)
        {
            var classes = SquadConquestCatalog.AnuGroundClasses;
            for (int i = 0; i < classes.Count; i++)
            {
                var u = classes[i];
                if (u == null) continue;
                string cid = u.SourceClassOrSpeciesId ?? "";

                // Base tags por papel
                SquadUnitTags tags = SquadUnitTags.Biological;
                if (u.ArmorType == SquadArmorType.Heavy) tags |= SquadUnitTags.ArmoredTag;
                else if (u.ArmorType == SquadArmorType.Light || u.ArmorType == SquadArmorType.Unarmored) tags |= SquadUnitTags.LightTag;
                if (u.Role == SquadUnitRole.Caster || u.AttackType == SquadAttackType.Magic) tags |= SquadUnitTags.Psionic;

                switch (cid)
                {
                    case "sucateiro":
                        u.BonusDamageAmount = 4; u.BonusVsTags = SquadUnitTags.LightTag;
                        break;
                    case "bio_alquimista":
                        u.BonusDamageAmount = 4; u.BonusVsTags = SquadUnitTags.Biological;
                        break;
                    case "luminar":
                        u.BonusDamageAmount = 5; u.BonusVsTags = SquadUnitTags.Summoned;
                        break;
                    case "terraformador":
                        u.BonusDamageAmount = 6; u.BonusVsTags = SquadUnitTags.ArmoredTag;
                        break;
                    case "vanguarda":
                        tags |= SquadUnitTags.ArmoredTag;
                        u.BonusDamageAmount = 5; u.BonusVsTags = SquadUnitTags.LightTag;
                        if (u.UnitAbilities != null && u.UnitAbilities.Length > 0 && u.UnitAbilities[0].SkillId == "van_bastion_taunt")
                        {
                            u.UnitAbilities[0].Kind = SquadAbilityKind.Taunt;
                            u.UnitAbilities[0].Duration = 4f;
                            u.UnitAbilities[0].DurationSeconds = 4f;
                            u.UnitAbilities[0].AutocastPriority = 3;
                        }
                        break;
                    case "emissario":
                        tags |= SquadUnitTags.Psionic;
                        break;
                    case "sintetizador":
                        tags |= SquadUnitTags.Psionic;
                        break;
                    case "cibermonge":
                        tags |= SquadUnitTags.Mechanical;
                        u.BonusDamageAmount = 6; u.BonusVsTags = SquadUnitTags.LightTag;
                        break;
                    case "psionico":
                        tags |= SquadUnitTags.Psionic;
                        u.BonusDamageAmount = 6; u.BonusVsTags = SquadUnitTags.ArmoredTag;
                        break;
                    case "saqueador":
                        tags |= SquadUnitTags.Cloaked | SquadUnitTags.LightTag;
                        u.BonusDamageAmount = 8; u.BonusVsTags = SquadUnitTags.Psionic | SquadUnitTags.LightTag;
                        u.PreferredTargetTags = SquadUnitTags.Psionic | SquadUnitTags.LightTag;
                        break;
                    case "atirador_fotons":
                        u.BonusDamageAmount = 6; u.BonusVsTags = SquadUnitTags.LightTag;
                        u.PreferredTargetTags = SquadUnitTags.LightTag;
                        break;
                    case "lancador_orbital":
                        tags = SquadUnitTags.Mechanical | SquadUnitTags.ArmoredTag;
                        u.CanTargetAir = false;
                        u.BonusDamageAmount = 18; u.BonusVsTags = SquadUnitTags.Structure;
                        u.PreferredTargetTags = SquadUnitTags.Structure;
                        break;
                    case "cronomante_estelar":
                        tags |= SquadUnitTags.Psionic;
                        u.SpellResistanceFactor = 0.90f;
                        break;
                    case "ronin_cristal":
                        u.BonusDamageAmount = 10; u.BonusVsTags = SquadUnitTags.ArmoredTag;
                        u.SpellResistanceFactor = 0.90f;
                        break;
                    case "arcanista_plasma":
                        tags |= SquadUnitTags.Psionic;
                        u.BonusDamageAmount = 10; u.BonusVsTags = SquadUnitTags.ArmoredTag;
                        break;
                    case "tecela_neon":
                        tags |= SquadUnitTags.Psionic;
                        break;
                    case "espectro_fase":
                        tags |= SquadUnitTags.LightTag;
                        u.BonusDamageAmount = 8; u.BonusVsTags = SquadUnitTags.Psionic | SquadUnitTags.LightTag;
                        break;
                    case "oraculo_quantico":
                        tags |= SquadUnitTags.Psionic | SquadUnitTags.Detector;
                        u.IsDetector = true; u.DetectionRadius = 12f;
                        u.SpellResistanceFactor = 0.85f;
                        break;
                    case "invocador_cosmico":
                        tags |= SquadUnitTags.Psionic;
                        u.SpellResistanceFactor = 0.85f;
                        break;
                    case "holografico":
                        tags |= SquadUnitTags.Psionic | SquadUnitTags.Mechanical;
                        u.SpellResistanceFactor = 0.85f;
                        break;
                    case "cavaleiro_vazio":
                        tags |= SquadUnitTags.ArmoredTag | SquadUnitTags.Psionic;
                        u.BonusDamageAmount = 14; u.BonusVsTags = SquadUnitTags.ArmoredTag | SquadUnitTags.Psionic;
                        u.SpellResistanceFactor = 0.80f;
                        break;
                    case "nucleo_primordial":
                        tags |= SquadUnitTags.Heroic | SquadUnitTags.Psionic | SquadUnitTags.Detector;
                        u.IsDetector = true; u.DetectionRadius = 13f;
                        u.SpellResistanceFactor = 0.80f;
                        break;
                }

                u.Tags = tags;
                // Preserva compatibilidade com AutoSkills_TroopsMonstersAndShips_CastRealAbilitiesInCombat (1v1 Arcanista Plasma)
                EnrichAbilities(u, aoeMinEnemies: 2, keepFirstAoeAtOne: cid == "arcanista_plasma");
            }
        }

        private static void EnrichExistingUniqueHeroes(Dictionary<string, SquadUnitDef> allUnits)
        {
            var uniques = SquadConquestCatalog.AnuUniqueClasses;
            for (int i = 0; i < uniques.Count; i++)
            {
                var u = uniques[i];
                if (u == null) continue;
                string key = u.SourceClassOrSpeciesId ?? "";
                u.Tags = SquadUnitTags.Biological | SquadUnitTags.Heroic;
                u.SpellResistanceFactor = 0.80f;

                if (key == "dante_ferros" || key == "darian_locke")
                {
                    u.BonusDamageAmount = 14;
                    u.BonusVsTags = SquadUnitTags.LightTag | SquadUnitTags.ArmoredTag;
                }
                else if (key == "rhea_voss")
                {
                    u.BonusDamageAmount = 22;
                    u.BonusVsTags = SquadUnitTags.Structure | SquadUnitTags.ArmoredTag;
                    u.PreferredTargetTags = SquadUnitTags.Structure;
                }
                else if (key == "kieran_ashvale")
                {
                    u.Tags |= SquadUnitTags.Psionic;
                    u.BonusDamageAmount = 14;
                    u.BonusVsTags = SquadUnitTags.Psionic | SquadUnitTags.LightTag;
                }
                else if (key == "arconte_eter")
                {
                    u.Tags |= SquadUnitTags.Psionic | SquadUnitTags.Detector;
                    u.IsDetector = true;
                    u.DetectionRadius = 14f;
                }
                else if (key == "selene_vaelor" || key == "noxian_vaelor" || key == "lucien_vey")
                {
                    u.Tags |= SquadUnitTags.Psionic;
                    u.BonusDamageAmount = 12;
                    u.BonusVsTags = SquadUnitTags.ArmoredTag;
                }
                else if (key == "valerius_korr" || key == "angelica_solis" || key == "kael" || key == "aelira")
                {
                    u.Tags |= SquadUnitTags.ArmoredTag;
                    u.BonusDamageAmount = 12;
                    u.BonusVsTags = SquadUnitTags.ArmoredTag | SquadUnitTags.Massive;
                }
                else if (key == "nyra_astria")
                {
                    u.Tags |= SquadUnitTags.Massive | SquadUnitTags.Psionic;
                    u.BonusDamageAmount = 12;
                    u.BonusVsTags = SquadUnitTags.Biological;
                }

                EnrichAbilities(u, aoeMinEnemies: 2);
            }
        }

        private static void EnrichExistingAnuMonsters(Dictionary<string, SquadUnitDef> allUnits)
        {
            var list = SquadConquestCatalog.AnuMonsters;
            for (int i = 0; i < list.Count; i++)
            {
                var u = list[i];
                if (u == null) continue;
                string id = u.SourceClassOrSpeciesId ?? "";
                bool isMecha = id.StartsWith("mecha_", StringComparison.Ordinal) || id == "monster_mechanical_dragon";
                u.Tags = isMecha ? SquadUnitTags.Mechanical : SquadUnitTags.Biological;
                if (u.ArmorType == SquadArmorType.Heavy) u.Tags |= SquadUnitTags.ArmoredTag;
                if (u.Level >= 5) u.Tags |= SquadUnitTags.Massive | SquadUnitTags.ArmoredTag;
                if (id == "mecha_bee_sentinel") { u.Tags |= SquadUnitTags.LightTag; u.BonusDamageAmount = 6; u.BonusVsTags = SquadUnitTags.LightTag; }
                if (id == "vyr_crystal_wyvern") { u.BonusDamageAmount = 10; u.BonusVsTags = SquadUnitTags.ArmoredTag; }
                if (id == "anu_fractured_titan") { u.BonusDamageAmount = 18; u.BonusVsTags = SquadUnitTags.Structure | SquadUnitTags.Massive; u.SpellResistanceFactor = 0.85f; }
                if (id == "monster_mechanical_dragon") { u.BonusDamageAmount = 18; u.BonusVsTags = SquadUnitTags.Structure; u.SpellResistanceFactor = 0.85f; }
                EnrichAbilities(u, aoeMinEnemies: 2);
            }
        }

        private static void EnrichExistingAnuShips(Dictionary<string, SquadUnitDef> allUnits)
        {
            var list = SquadConquestCatalog.AnuShips;
            for (int i = 0; i < list.Count; i++)
            {
                var u = list[i];
                if (u == null) continue;
                string id = u.SourceClassOrSpeciesId ?? "";
                u.Tags = SquadUnitTags.Mechanical;
                if (u.Level >= 4) u.Tags |= SquadUnitTags.Massive | SquadUnitTags.ArmoredTag;
                else if (u.Level <= 2) u.Tags |= SquadUnitTags.LightTag;
                else u.Tags |= SquadUnitTags.ArmoredTag;

                if (id == "ship_falcon_light" || id == "ship_vyper_t1" || id == "ship_anu_solar_interceptor")
                {
                    u.BonusDamageAmount = 8; u.BonusVsTags = SquadUnitTags.LightTag;
                }
                else if (id == "ship_anu_astrolabe_frigate")
                {
                    u.IsDetector = true; u.DetectionRadius = 14f; u.Tags |= SquadUnitTags.Detector;
                }
                else if (id == "ship_anu_railgun_destroyer")
                {
                    u.BonusDamageAmount = 18; u.BonusVsTags = SquadUnitTags.ArmoredTag | SquadUnitTags.Massive;
                }
                else if (id == "ship_titan_mk2" || id == "ship_anu_missile_cruiser")
                {
                    u.BonusDamageAmount = 16; u.BonusVsTags = SquadUnitTags.Structure;
                }
                else if (id == "ship_anu_ark_planetary")
                {
                    u.IsDetector = true; u.DetectionRadius = 16f; u.Tags |= SquadUnitTags.Detector;
                    u.BonusDamageAmount = 22; u.BonusVsTags = SquadUnitTags.Structure | SquadUnitTags.Massive;
                    u.SpellResistanceFactor = 0.85f;
                }
                EnrichAbilities(u, aoeMinEnemies: 2);
            }
        }

        private static void EnrichExistingArchonMonsters(Dictionary<string, SquadUnitDef> allUnits)
        {
            var list = SquadConquestCatalog.ArchonMonsters;
            for (int i = 0; i < list.Count; i++)
            {
                var u = list[i];
                if (u == null) continue;
                string id = u.SourceClassOrSpeciesId ?? "";
                u.Tags = SquadUnitTags.Biological;
                if (u.ArmorType == SquadArmorType.Heavy) u.Tags |= SquadUnitTags.ArmoredTag;
                if (u.Level >= 5) u.Tags |= SquadUnitTags.Massive | SquadUnitTags.ArmoredTag;

                if (id == "monster_abyssal_eye")
                {
                    u.IsDetector = true; u.DetectionRadius = 14f;
                    u.Tags |= SquadUnitTags.Detector | SquadUnitTags.Psionic;
                }
                else if (id == "dune_photon_scorpion")
                {
                    u.BonusDamageAmount = 14; u.BonusVsTags = SquadUnitTags.ArmoredTag;
                }
                else if (id == "void_beetle" || id == "khardun_crust_devourer")
                {
                    u.BonusDamageAmount = 18; u.BonusVsTags = SquadUnitTags.Structure;
                }
                else if (id == "eclipse_hollow_knight" || id == "monster_abyssal_paladin")
                {
                    u.BonusDamageAmount = 12; u.BonusVsTags = SquadUnitTags.Psionic | SquadUnitTags.ArmoredTag;
                    u.SpellResistanceFactor = 0.85f;
                }
                EnrichAbilities(u, aoeMinEnemies: 2);
            }
        }

        private static void EnrichExistingArchonShips(Dictionary<string, SquadUnitDef> allUnits)
        {
            var list = SquadConquestCatalog.ArchonShips;
            for (int i = 0; i < list.Count; i++)
            {
                var u = list[i];
                if (u == null) continue;
                string id = u.SourceClassOrSpeciesId ?? "";
                u.Tags = SquadUnitTags.Mechanical;
                if (u.Level >= 4) u.Tags |= SquadUnitTags.Massive | SquadUnitTags.ArmoredTag;
                else if (u.Level == 1) u.Tags |= SquadUnitTags.LightTag;
                else u.Tags |= SquadUnitTags.ArmoredTag;

                if (id == "ship_archon_void_scythe") { u.BonusDamageAmount = 8; u.BonusVsTags = SquadUnitTags.LightTag; }
                else if (id == "ship_archon_lightning_lance") { u.BonusDamageAmount = 12; u.BonusVsTags = SquadUnitTags.Mechanical; }
                else if (id == "ship_archon_siege_dreadnought") { u.BonusDamageAmount = 18; u.BonusVsTags = SquadUnitTags.Structure; }
                else if (id == "ship_archon_singularity_leviathan") { u.IsDetector = true; u.DetectionRadius = 15f; u.Tags |= SquadUnitTags.Detector; }
                else if (id == "ship_archon_world_eater")
                {
                    u.IsDetector = true; u.DetectionRadius = 16f; u.Tags |= SquadUnitTags.Detector;
                    u.BonusDamageAmount = 24; u.BonusVsTags = SquadUnitTags.Structure | SquadUnitTags.Massive;
                    u.SpellResistanceFactor = 0.85f;
                }
                EnrichAbilities(u, aoeMinEnemies: 2);
            }
        }

        private static void EnrichExistingArchonGenerals()
        {
            var generals = SquadConquestCatalog.ArchonGenerals;
            for (int i = 0; i < generals.Count; i++)
            {
                var g = generals[i];
                if (g?.HeroDef?.Body == null) continue;
                var b = g.HeroDef.Body;
                b.Tags = SquadUnitTags.Biological | SquadUnitTags.Heroic | SquadUnitTags.ArmoredTag;
                b.SpellResistanceFactor = 0.75f;

                switch (g.GeneralId)
                {
                    case "gen_archon_vorath":
                        b.BonusDamageAmount = 12; b.BonusVsTags = SquadUnitTags.ArmoredTag;
                        break;
                    case "gen_archon_nyxara":
                        b.Tags |= SquadUnitTags.Psionic | SquadUnitTags.Detector;
                        b.IsDetector = true; b.DetectionRadius = 14f;
                        break;
                    case "gen_archon_kralox":
                        b.Tags |= SquadUnitTags.Massive;
                        b.BonusDamageAmount = 22; b.BonusVsTags = SquadUnitTags.Structure;
                        b.PreferredTargetTags = SquadUnitTags.Structure;
                        break;
                    case "gen_archon_zephyra":
                        b.Tags = SquadUnitTags.Biological | SquadUnitTags.Heroic | SquadUnitTags.LightTag | SquadUnitTags.Cloaked;
                        b.StartsCloaked = true;
                        b.BonusDamageAmount = 16; b.BonusVsTags = SquadUnitTags.Psionic | SquadUnitTags.LightTag;
                        b.PreferredTargetTags = SquadUnitTags.Psionic | SquadUnitTags.LightTag;
                        break;
                    case "gen_archon_morthael":
                        b.Tags |= SquadUnitTags.Psionic;
                        break;
                    case "gen_archon_malakor_avatar":
                        b.Tags |= SquadUnitTags.Psionic | SquadUnitTags.Massive | SquadUnitTags.Detector;
                        b.IsDetector = true; b.DetectionRadius = 15f;
                        b.BonusDamageAmount = 20; b.BonusVsTags = SquadUnitTags.Heroic | SquadUnitTags.ArmoredTag;
                        b.SpellResistanceFactor = 0.70f;
                        break;
                }

                for (int a = 0; a < g.HeroDef.Abilities.Count; a++)
                {
                    var ab = g.HeroDef.Abilities[a];
                    if (ab == null) continue;
                    ab.AutocastEnabled = true;
                    SyncAbilityDuration(ab);
                    if (ab.Kind == SquadAbilityKind.AreaDamage)
                        ab.AutocastMinEnemies = ab.IsUltimate ? 3 : 2;
                    else if (ab.Kind == SquadAbilityKind.Heal)
                    {
                        ab.AutocastHpThreshold = 0.65f;
                        ab.AutocastPriority = 3;
                    }
                    else if (ab.Kind == SquadAbilityKind.Rally)
                    {
                        ab.AutocastManaReserve = 25f;
                        ab.AutocastPriority = 1;
                    }
                    else if (ab.Kind == SquadAbilityKind.Stun)
                        ab.AutocastPriority = 2;
                }
            }
        }

        private static readonly Dictionary<string, string> CreepPortraitOverrides = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            // 5 creeps base que compartilham o mesmo modelo FBX dos monstros em SquadConquestCatalog
            { "creep_sapo", "Textures/UI/PlanetaryConquest/Units/mon_mecha_frog_marsh" },
            { "creep_guaxinim", "Textures/UI/PlanetaryConquest/Units/mon_mecha_raccoon_scrapper" },
            { "creep_cao", "Textures/UI/PlanetaryConquest/Units/mon_pyros_obsidian_hound" },
            { "creep_wyvern", "Textures/UI/PlanetaryConquest/Units/mon_vyr_crystal_wyvern" },
            { "creep_dragao", "Textures/UI/PlanetaryConquest/Units/mon_monster_mechanical_dragon" },
            // 3 creeps exclusivos gerados por @art-monster-portraits em Units/
            { "creep_espreitador", "Textures/UI/PlanetaryConquest/Units/creep_espreitador" },
            { "creep_vael_arac_veneno", "Textures/UI/PlanetaryConquest/Units/creep_vael_arac_veneno" },
            { "creep_vael_serpente", "Textures/UI/PlanetaryConquest/Units/creep_vael_serpente" },
            // 5 creeps novos gerados por @art-icons-units em Units/
            { "creep_goblin", "Textures/UI/PlanetaryConquest/Units/creep_goblin" },
            { "creep_khardun_sapo", "Textures/UI/PlanetaryConquest/Units/creep_khardun_sapo" },
            { "creep_khardun_golem", "Textures/UI/PlanetaryConquest/Units/creep_khardun_golem" },
            { "creep_khardun_cavaleiro", "Textures/UI/PlanetaryConquest/Units/creep_khardun_cavaleiro" },
            { "creep_khardun_juggernaut", "Textures/UI/PlanetaryConquest/Units/creep_khardun_juggernaut" },
            // 4 matches especiais ja existentes em disco
            { "creep_dragao_3cab", "Textures/UI/StrategicMiniBosses/Portraits/portrait_khardun_general_dragao_tres_cabecas" },
            { "creep_vael_arac_osseo", "Textures/UI/PlanetaryMonsters/Portraits/portrait_pm_aracno_osseo" },
            { "creep_khardun_besouro", "Textures/UI/Bestiary/monster_besouro_cristal" },
            { "creep_khardun_colosso", "Textures/UI/Portraits/portrait_boss_colosso_subterraneo" },
        };

        private static string ResolveCreepPortraitPath(string creepId, string modelPath, string fallbackModelPath = null)
        {
            if (!string.IsNullOrEmpty(creepId) && CreepPortraitOverrides.TryGetValue(creepId, out var explicitPath))
                return explicitPath;
            string resolved = ResolvePortraitFromModelPath(modelPath) ?? ResolvePortraitFromModelPath(fallbackModelPath);
            if (!string.IsNullOrEmpty(resolved))
                return resolved;
            return "Textures/UI/PlanetaryConquest/Units/" + creepId;
        }

        private static string ResolvePortraitFromModelPath(string modelPath)
        {
            if (string.IsNullOrEmpty(modelPath)) return null;
            int slash = modelPath.LastIndexOf('/');
            string baseName = slash >= 0 ? modelPath.Substring(slash + 1) : modelPath;
            if (baseName.StartsWith("pm_", StringComparison.Ordinal))
                return "Textures/UI/PlanetaryMonsters/Portraits/portrait_" + baseName;
            if (baseName.StartsWith("sm_", StringComparison.Ordinal))
                return "Textures/UI/SpaceMonsters/Portraits/portrait_" + baseName;
            if (baseName.StartsWith("mb_", StringComparison.Ordinal))
                return "Textures/UI/StrategicMiniBosses/Portraits/portrait_" + baseName;
            return null;
        }

        private static void EnrichAllCreepsAndBuildCoreList(Dictionary<string, SquadUnitDef> allUnits)
        {
            // Enriquece os 6 creeps originais criados em SquadCatalog
            if (allUnits.TryGetValue("creep_sapo", out var sapo))
                sapo.Tags = SquadUnitTags.Biological | SquadUnitTags.LightTag;
            if (allUnits.TryGetValue("creep_guaxinim", out var guax))
                guax.Tags = SquadUnitTags.Mechanical | SquadUnitTags.LightTag;
            if (allUnits.TryGetValue("creep_cao", out var cao))
                cao.Tags = SquadUnitTags.Biological | SquadUnitTags.ArmoredTag;
            if (allUnits.TryGetValue("creep_espreitador", out var espr))
            {
                espr.StartsCloaked = true;
                espr.Tags = SquadUnitTags.Biological | SquadUnitTags.LightTag | SquadUnitTags.Cloaked;
                espr.DescriptionPt = "Criatura selvagem furtiva (nivel 4). Requer detector para ser revelada.";
            }
            if (allUnits.TryGetValue("creep_wyvern", out var wyv))
            {
                wyv.IsFlying = true;
                wyv.FlightAltitude = 5.0f;
                wyv.Tags = SquadUnitTags.Biological | SquadUnitTags.ArmoredTag;
            }
            if (allUnits.TryGetValue("creep_dragao", out var drag))
            {
                drag.Tags = SquadUnitTags.Mechanical | SquadUnitTags.Massive | SquadUnitTags.ArmoredTag;
            }

            // Aplica regras de tier WC3 (Lv6+ SpellResistanceFactor=0.7f, Lv7+ Chaos) e retratos reais em TODOS os creeps
            foreach (var u in allUnits.Values)
            {
                if (u != null && u.Role == SquadUnitRole.Creep)
                {
                    SquadCombatRules.ApplyCreepTierRules(u);
                    EnrichAbilities(u, aoeMinEnemies: 2);
                    string portrait = ResolveCreepPortraitPath(u.Id, u.ModelPath, u.FallbackModelPath);
                    u.PortraitPath = portrait;
                    u.IconKey = portrait;
                }
            }

            _coreNeutralCreeps.Clear();
            for (int i = 0; i < CoreCreepIdsOrder.Length; i++)
            {
                if (allUnits.TryGetValue(CoreCreepIdsOrder[i], out var c))
                    _coreNeutralCreeps.Add(c);
            }
        }

        private static void RegisterLotDVerticalCombatUnits(Action<SquadUnitDef> addUnit)
        {
            SquadUnitDef Add(SquadUnitDef def)
            {
                addUnit(def);
                _lotDVerticalCombatUnits.Add(def);
                return def;
            }

            // 1. anu_aa_orbital_flak (Ground -> Air | Cosmic, +30 vs Massive/Armored, Pierce 38, 14.5m)
            Add(new SquadUnitDef
            {
                Id = "anu_aa_orbital_flak", NamePt = "Canhao Flak Orbital ANU",
                DescriptionPt = "T3 ANU - Bateria antiaerea e antiorbital terrestre. Atinge Air e Cosmic a 14.5m (nao atinge solo).",
                Faction = SquadFaction.Expedition, Role = SquadUnitRole.Ranged, Branch = SquadTroopBranch.GroundClass, Hotkey = "K",
                MaxHp = 440, MaxMana = 110, HpRegen = 0.7f, ManaRegen = 2.6f, Armor = 3, ArmorType = SquadArmorType.Heavy,
                Damage = 38, DamageSpread = 5, AttackType = SquadAttackType.Pierce, AttackRange = 14.5f, AttackCooldown = 1.45f,
                MoveSpeed = 3.8f, SightRange = 15.5f, Radius = 0.7f, Supply = 3, CostMinerals = 195, CostMetals = 95, TrainSeconds = 24f,
                RequiredStructureLevel = 3, IsFlying = false, AltitudeLayer = SquadAltitudeLayer.Ground,
                CanTargetGround = false, CanTargetAir = true,
                TargetLayers = SquadAltitudeLayer.Air | SquadAltitudeLayer.Cosmic,
                ModelPath = "Models/Characters/Classes/Class_07_LancadorOrbital",
                FallbackModelPath = "Models/Characters/Classes/Class_16_AtiradorFotons",
                ModelHeight = 1.95f, IconKey = "Textures/UI/PlanetaryConquest/Units/anu_aa_orbital_flak",
                PortraitPath = "Textures/UI/PlanetaryConquest/Units/anu_aa_orbital_flak", Level = 3, XpValue = 68, BountyMinerals = 28,
                Tags = SquadUnitTags.Mechanical | SquadUnitTags.ArmoredTag,
                BonusDamageAmount = 30, BonusVsTags = SquadUnitTags.Massive | SquadUnitTags.ArmoredTag,
                PreferredTargetTags = SquadUnitTags.Massive | SquadUnitTags.ArmoredTag,
                UnitAbilities = new[]
                {
                    MakeAb("anu_flak_barrage", "Barragem Flak Orbital", SquadAbilityKind.AreaDamage, 90, 11f, 14.5f, radius: 3.2f, mana: 28, minEnemies: 2, priority: 2),
                    MakeAb("anu_flak_shred", "Trava Perfurante", SquadAbilityKind.ArmorShred, 55, 9.5f, 14.5f, mana: 22, duration: 6f, effectValue: 3f, priority: 2, targetTags: SquadUnitTags.ArmoredTag)
                }
            });

            // 2. archon_aa_orbital_flak (Ground -> Air | Cosmic, +30 vs Massive/Armored, Pierce 40, 14.5m)
            Add(new SquadUnitDef
            {
                Id = "archon_aa_orbital_flak", NamePt = "Bateria Flak Abissal Arconde",
                DescriptionPt = "T3 Arconde - Bateria antiaerea e antiorbital terrestre. Atinge Air e Cosmic a 14.5m (nao atinge solo).",
                Faction = SquadFaction.Void, Role = SquadUnitRole.Ranged, Branch = SquadTroopBranch.GroundClass, Hotkey = "K",
                MaxHp = 430, MaxMana = 110, HpRegen = 0.7f, ManaRegen = 2.6f, Armor = 3, ArmorType = SquadArmorType.Heavy,
                Damage = 40, DamageSpread = 5, AttackType = SquadAttackType.Pierce, AttackRange = 14.5f, AttackCooldown = 1.45f,
                MoveSpeed = 3.8f, SightRange = 15.5f, Radius = 0.7f, Supply = 3, CostMinerals = 200, CostMetals = 95, TrainSeconds = 24f,
                RequiredStructureLevel = 3, IsFlying = false, AltitudeLayer = SquadAltitudeLayer.Ground,
                CanTargetGround = false, CanTargetAir = true,
                TargetLayers = SquadAltitudeLayer.Air | SquadAltitudeLayer.Cosmic,
                ModelPath = "Models/ArchonBase/Units/archon_aa_orbital_flak",
                FallbackModelPath = "Models/ArchonBase/Props/archon_defense_turret",
                ModelHeight = 2.0f, IconKey = "Textures/UI/PlanetaryConquest/Units/archon_aa_orbital_flak",
                PortraitPath = "Textures/UI/PlanetaryConquest/Units/archon_aa_orbital_flak", Level = 3, XpValue = 68, BountyMinerals = 28,
                Tags = SquadUnitTags.Mechanical | SquadUnitTags.ArmoredTag,
                BonusDamageAmount = 30, BonusVsTags = SquadUnitTags.Massive | SquadUnitTags.ArmoredTag,
                PreferredTargetTags = SquadUnitTags.Massive | SquadUnitTags.ArmoredTag,
                UnitAbilities = new[]
                {
                    MakeAb("arc_flak_volley", "Salva Flak Carmesim", SquadAbilityKind.AreaDamage, 95, 11f, 14.5f, radius: 3.2f, mana: 28, minEnemies: 2, priority: 2),
                    MakeAb("arc_flak_shred", "Estilhaco Orbital", SquadAbilityKind.ArmorShred, 55, 9.5f, 14.5f, mana: 22, duration: 6f, effectValue: 3f, priority: 2, targetTags: SquadUnitTags.ArmoredTag)
                }
            });

            // 3. anu_cosmic_seraph_fighter (Cosmic, 13.5m, Ground|Air|Cosmic, +18 vs Massive, Shield)
            Add(new SquadUnitDef
            {
                Id = "anu_cosmic_seraph_fighter", NamePt = "Caca Serafim Orbital ANU",
                DescriptionPt = "T3 ANU - Interceptador espacial em orbita alta (Cosmic). Escudo astral e bonus contra alvos massivos.",
                Faction = SquadFaction.Expedition, Role = SquadUnitRole.Elite, Branch = SquadTroopBranch.AirShip, Hotkey = "S",
                MaxHp = 580, MaxMana = 150, HpRegen = 1.2f, ManaRegen = 3.5f, Armor = 4, ArmorType = SquadArmorType.Light,
                Damage = 36, DamageSpread = 5, AttackType = SquadAttackType.Pierce, AttackRange = 10.5f, AttackCooldown = 1.25f,
                MoveSpeed = 6.6f, SightRange = 15.5f, Radius = 0.95f, Supply = 3, CostMinerals = 240, CostMetals = 135, TrainSeconds = 26f,
                RequiredStructureLevel = 3, IsFlying = true, AltitudeLayer = SquadAltitudeLayer.Cosmic, FlightAltitude = 13.5f,
                CanTargetGround = true, CanTargetAir = true,
                TargetLayers = SquadAltitudeLayer.Ground | SquadAltitudeLayer.Air | SquadAltitudeLayer.Cosmic,
                ModelPath = "Models/Ships/ship_interceptor_upg",
                FallbackModelPath = "Models/Ships/Armada/ship_anu_solar_interceptor",
                ModelHeight = 2.2f, IconKey = "Textures/UI/PlanetaryConquest/Units/anu_cosmic_seraph_fighter",
                PortraitPath = "Textures/UI/PlanetaryConquest/Units/anu_cosmic_seraph_fighter", Level = 3, XpValue = 85, BountyMinerals = 38,
                Tags = SquadUnitTags.Mechanical | SquadUnitTags.ArmoredTag,
                BonusDamageAmount = 18, BonusVsTags = SquadUnitTags.Massive,
                PreferredTargetTags = SquadUnitTags.Massive,
                UnitAbilities = new[]
                {
                    MakeAb("anu_ser_shield", "Escudo Serafim", SquadAbilityKind.Shield, 180, 12f, 6.0f, mana: 30, duration: 8f, hpThreshold: 0.72f, priority: 3),
                    MakeAb("anu_ser_lance", "Lanca Orbital", SquadAbilityKind.Damage, 115, 9.5f, 11.0f, mana: 25, bonusVsTags: SquadUnitTags.Massive, priority: 1)
                }
            });

            // 4. archon_cosmic_wraith_fighter (Cosmic, 13.5m, Ground|Air|Cosmic, Cloaked, +18 vs Light, ManaBurn)
            Add(new SquadUnitDef
            {
                Id = "archon_cosmic_wraith_fighter", NamePt = "Espectro Orbital Arconde",
                DescriptionPt = "T3 Arconde - Caca furtivo em orbita alta (Cosmic). Consome energia inimiga e pune alvos leves.",
                Faction = SquadFaction.Void, Role = SquadUnitRole.Elite, Branch = SquadTroopBranch.AirShip, Hotkey = "W",
                MaxHp = 540, MaxMana = 160, HpRegen = 1.1f, ManaRegen = 3.6f, Armor = 3, ArmorType = SquadArmorType.Light,
                Damage = 38, DamageSpread = 5, AttackType = SquadAttackType.Pierce, AttackRange = 10.5f, AttackCooldown = 1.2f,
                MoveSpeed = 6.8f, SightRange = 15.5f, Radius = 0.95f, Supply = 3, CostMinerals = 245, CostMetals = 140, TrainSeconds = 26f,
                RequiredStructureLevel = 3, IsFlying = true, AltitudeLayer = SquadAltitudeLayer.Cosmic, FlightAltitude = 13.5f,
                CanTargetGround = true, CanTargetAir = true, StartsCloaked = true,
                TargetLayers = SquadAltitudeLayer.Ground | SquadAltitudeLayer.Air | SquadAltitudeLayer.Cosmic,
                ModelPath = "Models/ArchonBase/Units/archon_cosmic_wraith_fighter",
                FallbackModelPath = "Models/Ships/Enemies/enemy_void_interceptor",
                ModelHeight = 2.2f, IconKey = "Textures/UI/PlanetaryConquest/Units/archon_cosmic_wraith_fighter",
                PortraitPath = "Textures/UI/PlanetaryConquest/Units/archon_cosmic_wraith_fighter", Level = 3, XpValue = 85, BountyMinerals = 38,
                Tags = SquadUnitTags.Mechanical | SquadUnitTags.LightTag | SquadUnitTags.Cloaked,
                BonusDamageAmount = 18, BonusVsTags = SquadUnitTags.LightTag,
                PreferredTargetTags = SquadUnitTags.LightTag | SquadUnitTags.Psionic,
                UnitAbilities = new[]
                {
                    MakeAb("arc_wrt_burn", "Dreno de Eter Orbital", SquadAbilityKind.ManaBurn, 90, 9.5f, 10.5f, mana: 25, effectValue: 90f, priority: 3, targetTags: SquadUnitTags.Psionic),
                    MakeAb("arc_wrt_strike", "Rajada Espectral", SquadAbilityKind.Damage, 112, 9f, 10.5f, mana: 25, bonusVsTags: SquadUnitTags.LightTag, priority: 1)
                }
            });

            // 5. anu_cosmic_grav_corvette (Cosmic, 14.5m, Air|Cosmic|Ground, Detector 15m, GravityPull 5.5s)
            Add(new SquadUnitDef
            {
                Id = "anu_cosmic_grav_corvette", NamePt = "Corveta Gravitacional ANU",
                DescriptionPt = "T3 ANU - Nave detectora em orbita alta que puxa unidades Cosmic para camada Air via GravityPull.",
                Faction = SquadFaction.Expedition, Role = SquadUnitRole.Caster, Branch = SquadTroopBranch.AirShip, Hotkey = "G",
                MaxHp = 780, MaxMana = 210, HpRegen = 1.4f, ManaRegen = 3.8f, Armor = 5, ArmorType = SquadArmorType.Heavy,
                Damage = 32, DamageSpread = 4, AttackType = SquadAttackType.Magic, AttackRange = 11.5f, AttackCooldown = 1.45f,
                MoveSpeed = 5.4f, SightRange = 16f, Radius = 1.15f, Supply = 4, CostMinerals = 265, CostMetals = 155, TrainSeconds = 28f,
                RequiredStructureLevel = 3, IsFlying = true, AltitudeLayer = SquadAltitudeLayer.Cosmic, FlightAltitude = 14.5f,
                CanTargetGround = true, CanTargetAir = true, IsDetector = true, DetectionRadius = 15f,
                TargetLayers = SquadAltitudeLayer.Ground | SquadAltitudeLayer.Air | SquadAltitudeLayer.Cosmic,
                ModelPath = "Models/Ships/Armada/ship_anu_astrolabe_frigate",
                FallbackModelPath = "Models/Ships/ship_artillery_upg",
                ModelHeight = 2.8f, IconKey = "Textures/UI/PlanetaryConquest/Units/anu_cosmic_grav_corvette",
                PortraitPath = "Textures/UI/PlanetaryConquest/Units/anu_cosmic_grav_corvette", Level = 3, XpValue = 95, BountyMinerals = 44,
                Tags = SquadUnitTags.Mechanical | SquadUnitTags.ArmoredTag | SquadUnitTags.Detector,
                PreferredTargetTags = SquadUnitTags.Massive,
                UnitAbilities = new[]
                {
                    MakeAb("anu_grv_pull", "Ancora Gravitacional", SquadAbilityKind.GravityPull, 40, 10f, 12.5f, mana: 30, duration: 5.5f, effectValue: 0f, priority: 3),
                    MakeAb("anu_grv_reveal", "Radar Orbital", SquadAbilityKind.Reveal, 0, 12f, 13.0f, radius: 10.0f, mana: 25, duration: 8f, priority: 3, targetTags: SquadUnitTags.Cloaked)
                }
            });

            // 6. archon_cosmic_harpoon_corvette (Cosmic, 14.5m, Air|Cosmic|Ground, Detector 15m, GravityPull 5.5s + Slow 35% + ArmorShred -3)
            Add(new SquadUnitDef
            {
                Id = "archon_cosmic_harpoon_corvette", NamePt = "Corveta Arpao Arconde",
                DescriptionPt = "T3 Arconde - Nave detectora em orbita alta que puxa unidades Cosmic (Slow 35%) e rasga armadura (-3).",
                Faction = SquadFaction.Void, Role = SquadUnitRole.Caster, Branch = SquadTroopBranch.AirShip, Hotkey = "H",
                MaxHp = 760, MaxMana = 210, HpRegen = 1.4f, ManaRegen = 3.8f, Armor = 5, ArmorType = SquadArmorType.Heavy,
                Damage = 34, DamageSpread = 4, AttackType = SquadAttackType.Magic, AttackRange = 11.5f, AttackCooldown = 1.45f,
                MoveSpeed = 5.4f, SightRange = 16f, Radius = 1.15f, Supply = 4, CostMinerals = 270, CostMetals = 160, TrainSeconds = 28f,
                RequiredStructureLevel = 3, IsFlying = true, AltitudeLayer = SquadAltitudeLayer.Cosmic, FlightAltitude = 14.5f,
                CanTargetGround = true, CanTargetAir = true, IsDetector = true, DetectionRadius = 15f,
                TargetLayers = SquadAltitudeLayer.Ground | SquadAltitudeLayer.Air | SquadAltitudeLayer.Cosmic,
                ModelPath = "Models/ArchonBase/Units/archon_cosmic_harpoon_corvette",
                FallbackModelPath = "Models/Ships/Enemies/enemy_archon_cruiser",
                ModelHeight = 2.8f, IconKey = "Textures/UI/PlanetaryConquest/Units/archon_cosmic_harpoon_corvette",
                PortraitPath = "Textures/UI/PlanetaryConquest/Units/archon_cosmic_harpoon_corvette", Level = 3, XpValue = 95, BountyMinerals = 44,
                Tags = SquadUnitTags.Mechanical | SquadUnitTags.ArmoredTag | SquadUnitTags.Detector,
                PreferredTargetTags = SquadUnitTags.Massive,
                UnitAbilities = new[]
                {
                    MakeAb("arc_hrp_pull", "Arpao Gravitacional", SquadAbilityKind.GravityPull, 45, 10f, 12.5f, mana: 30, duration: 5.5f, effectValue: 0.35f, priority: 3),
                    MakeAb("arc_hrp_shred", "Correntes Corrosivas", SquadAbilityKind.ArmorShred, 60, 9f, 12.0f, mana: 20, duration: 6f, effectValue: 3f, priority: 2, targetTags: SquadUnitTags.ArmoredTag)
                }
            });

            // 7. anu_air_kamikaze_dart (Air, 6.0m, Air|Cosmic, Suicide, +65 vs Massive/Mech, EMP Stun 1.5s)
            Add(new SquadUnitDef
            {
                Id = "anu_air_kamikaze_dart", NamePt = "Dardo Kamikaze EMP",
                DescriptionPt = "T2 ANU - Interceptor suicida rapido contra Air e Cosmic. Detona pulso EMP atordoando por 1.5s.",
                Faction = SquadFaction.Expedition, Role = SquadUnitRole.Melee, Branch = SquadTroopBranch.AirShip, Hotkey = "D",
                MaxHp = 185, MaxMana = 0, HpRegen = 0.7f, Armor = 0, ArmorType = SquadArmorType.Light,
                Damage = 28, DamageSpread = 4, AttackType = SquadAttackType.Pierce, AttackRange = 1.6f, AttackCooldown = 1.05f,
                MoveSpeed = 7.4f, SightRange = 13.5f, Radius = 0.56f, Supply = 1, CostMinerals = 95, CostMetals = 50, TrainSeconds = 12f,
                RequiredStructureLevel = 2, IsFlying = true, AltitudeLayer = SquadAltitudeLayer.Air, FlightAltitude = 6.0f,
                CanTargetGround = false, CanTargetAir = true,
                TargetLayers = SquadAltitudeLayer.Air | SquadAltitudeLayer.Cosmic,
                ModelPath = "Models/Ships/ship_interceptor_t1",
                FallbackModelPath = "Models/Ships/ship_bomber_t1",
                ModelHeight = 1.4f, IconKey = "Textures/UI/PlanetaryConquest/Units/anu_air_kamikaze_dart",
                PortraitPath = "Textures/UI/PlanetaryConquest/Units/anu_air_kamikaze_dart", Level = 2, XpValue = 36, BountyMinerals = 16,
                Tags = SquadUnitTags.Mechanical | SquadUnitTags.LightTag | SquadUnitTags.Suicide,
                BonusDamageAmount = 65, BonusVsTags = SquadUnitTags.Massive | SquadUnitTags.Mechanical,
                PreferredTargetTags = SquadUnitTags.Massive | SquadUnitTags.Mechanical,
                UnitAbilities = new[]
                {
                    MakeAb("anu_kdz_emp_detonate", "Detonacao EMP Kamikaze", SquadAbilityKind.SuicideDetonate, 135, 1f, 1.6f, radius: 2.8f, mana: 0, duration: 1.5f, effectValue: 120f, priority: 4, bonusVsTags: SquadUnitTags.Massive | SquadUnitTags.Mechanical, suicideEffects: SquadSuicideEffectFlags.Emp | SquadSuicideEffectFlags.Stun),
                    MakeAb("anu_kdz_emp_stun", "Pulso Atordoante EMP", SquadAbilityKind.Stun, 45, 6f, 2.4f, mana: 0, duration: 1.5f, priority: 2)
                }
            });

            // 8. archon_air_siphon_frigate (Air, 6.2m, Ground|Air, Heal 100 centrado no alvo + ManaBurn + Slow)
            Add(new SquadUnitDef
            {
                Id = "archon_air_siphon_frigate", NamePt = "Fragata Sifao Arconde",
                DescriptionPt = "T2 Arconde - Fragata aerea de suporte com cura em area no aliado alvo, ManaBurn e Slow.",
                Faction = SquadFaction.Void, Role = SquadUnitRole.Caster, Branch = SquadTroopBranch.AirShip, Hotkey = "F",
                MaxHp = 610, MaxMana = 220, HpRegen = 1.1f, ManaRegen = 3.8f, Armor = 4, ArmorType = SquadArmorType.Light,
                Damage = 22, DamageSpread = 4, AttackType = SquadAttackType.Magic, AttackRange = 9.5f, AttackCooldown = 1.5f,
                MoveSpeed = 5.6f, SightRange = 13.5f, Radius = 1.0f, Supply = 3, CostMinerals = 210, CostMetals = 105, TrainSeconds = 24f,
                RequiredStructureLevel = 2, IsFlying = true, AltitudeLayer = SquadAltitudeLayer.Air, FlightAltitude = 6.2f,
                CanTargetGround = true, CanTargetAir = true,
                TargetLayers = SquadAltitudeLayer.Ground | SquadAltitudeLayer.Air,
                HealPower = 28, HealCooldown = 2.8f, HealManaCost = 10,
                ModelPath = "Models/ArchonBase/Units/archon_air_siphon_frigate",
                FallbackModelPath = "Models/Ships/Enemies/enemy_space_heavy",
                ModelHeight = 2.35f, IconKey = "Textures/UI/PlanetaryConquest/Units/archon_air_siphon_frigate",
                PortraitPath = "Textures/UI/PlanetaryConquest/Units/archon_air_siphon_frigate", Level = 2, XpValue = 62, BountyMinerals = 26,
                Tags = SquadUnitTags.Mechanical | SquadUnitTags.Psionic | SquadUnitTags.LightTag,
                UnitAbilities = new[]
                {
                    MakeAb("arc_sph_heal", "Sifao Restaurador", SquadAbilityKind.Heal, 100, 10.0f, 9.0f, radius: 6.0f, mana: 32, hpThreshold: 0.68f, manaReserve: 12f, priority: 3),
                    MakeAb("arc_sph_burn", "Dreno de Mana", SquadAbilityKind.ManaBurn, 60, 10.5f, 9.5f, mana: 26, effectValue: 60f, priority: 3, targetTags: SquadUnitTags.Psionic),
                    MakeAb("arc_sph_slow", "Campo Entropico", SquadAbilityKind.Slow, 20, 11.0f, 9.5f, mana: 24, duration: 3.5f, effectValue: 0.30f, priority: 2)
                }
            });
        }

        private static void ApplyVerticalAltitudeLayers(Dictionary<string, SquadUnitDef> allUnits)
        {
            void SetLayer(string id, SquadAltitudeLayer layer, float alt, SquadAltitudeLayer targetLayers, bool canGround = true, bool canAir = true)
            {
                if (!allUnits.TryGetValue(id, out var u)) return;
                u.AltitudeLayer = layer;
                u.FlightAltitude = alt;
                u.IsFlying = layer != SquadAltitudeLayer.Ground;
                u.TargetLayers = targetLayers;
                u.CanTargetGround = canGround;
                u.CanTargetAir = canAir;
            }

            const SquadAltitudeLayer G = SquadAltitudeLayer.Ground;
            const SquadAltitudeLayer A = SquadAltitudeLayer.Air;
            const SquadAltitudeLayer C = SquadAltitudeLayer.Cosmic;

            // Drones Hover (2.6m)
            if (allUnits.TryGetValue(SquadConquestCatalog.ExpWorkerDrone, out var expDrone))
            {
                expDrone.AltitudeLayer = A;
                expDrone.FlightAltitude = 2.6f;
                expDrone.IsFlying = true;
                expDrone.TargetLayers = G;
            }
            if (allUnits.TryGetValue(SquadCatalog.VoidWorker, out var voidDrone))
            {
                voidDrone.AltitudeLayer = A;
                voidDrone.FlightAltitude = 2.6f;
                voidDrone.IsFlying = true;
                voidDrone.TargetLayers = G;
            }

            // Unidades terrestres exclusivas (cerco / suicida solo / anti-ar)
            SetLayer(SquadCatalog.ExpSiege, G, 0f, G, true, false);
            SetLayer(SquadCatalog.VoidSiege, G, 0f, G, true, false);
            SetLayer("anu_cls_lancador_orbital", G, 0f, G, true, false);
            SetLayer("arc_inf_bombardier", G, 0f, G, true, false);
            SetLayer("arc_sw_volatile", G, 0f, G, true, false);
            SetLayer("anu_aa_harpy", G, 0f, G | A, true, true);
            SetLayer("arc_aa_webber", G, 0f, G | A, true, true);

            // Monstros voadores, sondas e tokens na camada Air (4.5-7.5m)
            SetLayer("anu_det_probe", A, 4.6f, G | A | C, true, true);
            SetLayer("anu_sw_spark", A, 5.0f, G | A, true, true);
            SetLayer("anu_mon_mecha_bee_sentinel", A, 5.2f, G | A, true, true);
            SetLayer("anu_mon_vyr_crystal_wyvern", A, 6.2f, G | A, true, true);
            SetLayer("arc_det_eye", A, 5.6f, G | A | C, true, true);
            SetLayer("arc_sw_scourge", A, 5.6f, A | C, false, true);
            SetLayer("arc_mon_monster_abyssal_eye", A, 6.0f, G | A, true, true);
            SetLayer("sum_interceptor_drone", A, 5.8f, G | A | C, true, true);
            SetLayer("sum_void_mite", A, 5.8f, G | A | C, true, true);
            SetLayer("sum_bahamut_drake", A, 6.6f, G | A, true, true);

            // Naves ANU & Arconde em camada Air (4.5-7.5m)
            SetLayer("anu_ship_ship_falcon_light", A, 6.0f, G | A, true, true);
            SetLayer("anu_ship_ship_vyper_t1", A, 6.2f, G | A, true, true);
            SetLayer("anu_ship_ship_anu_solar_interceptor", A, 6.5f, G | A, true, true);
            SetLayer("anu_ship_ship_anu_astrolabe_frigate", A, 6.8f, G | A | C, true, true);
            SetLayer("anu_ship_ship_titan_mk2", A, 7.0f, G | A, true, true);
            SetLayer("arc_ship_ship_archon_void_scythe", A, 6.2f, G | A, true, true);
            SetLayer("arc_ship_ship_archon_lightning_lance", A, 6.8f, G | A | C, true, true);

            // Naves Capitais / Orbitais ANU & Arconde em camada Cosmic (12.0-16.5m)
            SetLayer("anu_ship_ship_anu_railgun_destroyer", C, 12.5f, G | A | C, true, true);
            SetLayer("anu_ship_ship_anu_missile_cruiser", C, 13.8f, G | A | C, true, true);
            SetLayer("anu_ship_ship_anu_ziggurat_battlecruiser", C, 14.8f, G | A | C, true, true);
            SetLayer("anu_ship_ship_anu_ark_planetary", C, 16.2f, G | A | C, true, true);
            SetLayer("anu_ship_carrier", C, 15.6f, G | A | C, true, true);
            SetLayer("arc_ship_sniper", C, 12.8f, G | A | C, true, true);
            SetLayer("arc_ship_ship_archon_siege_dreadnought", C, 13.6f, G | A | C, true, true);
            SetLayer("arc_ship_ship_archon_singularity_leviathan", C, 15.0f, G | A | C, true, true);
            SetLayer("arc_ship_ship_archon_world_eater", C, 16.4f, G | A | C, true, true);
            SetLayer("arc_ship_carrier", C, 15.6f, G | A | C, true, true);

            // Creeps voadores em camada Air
            SetLayer("creep_wyvern", A, 5.2f, G | A, true, true);
            SetLayer("creep_dragao_3cab", A, 6.4f, G | A, true, true);
            SetLayer("creep_nozero_orbe", A, 5.0f, G | A, true, true);
            SetLayer("creep_nozero_rei_coruja", A, 5.8f, G | A, true, true);
            SetLayer("creep_nevoa_vela", A, 5.2f, G | A, true, true);
            SetLayer("creep_nevoa_quilha", A, 5.5f, G | A, true, true);

            // Creeps SpaceMonsters (sm_*) e Bosses Cosmicos em camada Cosmic (12.0-16.5m)
            SetLayer("creep_sm_bird", C, 12.4f, G | A | C, true, true);
            SetLayer("creep_sm_jelly", C, 12.8f, G | A | C, true, true);
            SetLayer("creep_sm_whale", C, 13.8f, G | A | C, true, true);
            SetLayer("creep_sm_obsidian_drake", C, 14.2f, G | A | C, true, true);
            SetLayer("creep_sm_sakura_drake", C, 14.0f, G | A | C, true, true);
            SetLayer("creep_cosmo_leviata", C, 15.0f, G | A | C, true, true);
            SetLayer("creep_cosmo_hierof", C, 14.8f, G | A | C, true, true);
            SetLayer("creep_cosmo_dragon", C, 16.2f, G | A | C, true, true);
        }

        private static void WireProductionBuildings(Func<string, SquadBuildingDef> getBuilding)
        {
            void AppendTrains(string buildingId, params string[] unitIds)
            {
                var b = getBuilding(buildingId);
                if (b == null || unitIds == null || unitIds.Length == 0) return;
                var list = new List<string>(b.Trains ?? Array.Empty<string>());
                for (int i = 0; i < unitIds.Length; i++)
                    if (!string.IsNullOrEmpty(unitIds[i]) && !list.Contains(unitIds[i]))
                        list.Add(unitIds[i]);
                b.Trains = list.ToArray();
            }

            // Alianca ANU
            AppendTrains(SquadCatalog.ExpBarracks, "anu_inf_stealth", "anu_aa_orbital_flak");
            AppendTrains(SquadConquestCatalog.ExpMonsterDen, "anu_aa_harpy", "anu_sw_spark", "anu_mon_purge", "anu_mon_mb_basalto");
            AppendTrains(SquadConquestCatalog.ExpShipHangar, "anu_det_probe", "anu_ship_carrier", "anu_air_kamikaze_dart", "anu_cosmic_seraph_fighter", "anu_cosmic_grav_corvette");

            // Imperio Arconde
            AppendTrains(SquadCatalog.VoidBarracks, "arc_inf_acolyte", "arc_inf_marksman", "arc_inf_stalker", "arc_inf_templar", "archon_aa_orbital_flak");
            AppendTrains(SquadCatalog.VoidSanctum, "arc_inf_warlock", "arc_inf_bombardier");
            AppendTrains(SquadConquestCatalog.VoidMonsterPit, "arc_sw_volatile", "arc_det_eye", "arc_aa_webber", "arc_sw_scourge", "arc_mon_mb_cerbero");
            AppendTrains(SquadConquestCatalog.VoidShipyard, "arc_ship_sniper", "arc_ship_carrier", "archon_air_siphon_frigate", "archon_cosmic_wraith_fighter", "archon_cosmic_harpoon_corvette");
        }
    }
}
