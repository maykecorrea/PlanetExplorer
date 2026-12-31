using System;
using System.Collections.Generic;

namespace PlanetDiscover.Core.SquadBattle
{
    /// <summary>
    /// Elenco oficial do modo Batalha de Esquadrão: Expedição ANU (jogador) x Legião do Vazio (IA) + criaturas neutras.
    /// Modelos apontam para os FBX já existentes em Resources (classes, coletores e monstros) até a arte AAA dedicada chegar.
    /// </summary>
    public static class SquadCatalog
    {
        public const string ExpWorker = "exp_coletor";
        public const string ExpMelee = "exp_vanguarda";
        public const string ExpRanged = "exp_atirador";
        public const string ExpCaster = "exp_luminar";
        public const string ExpSiege = "exp_lancador";
        public const string ExpElite = "exp_ronin";
        public const string VoidWorker = "void_drone";
        public const string VoidMelee = "void_saqueador";
        public const string VoidRanged = "void_espectro";
        public const string VoidCaster = "void_tecela";
        public const string VoidSiege = "void_arcanista";
        public const string VoidElite = "void_holografico";

        public const string ExpMain = "exp_bastiao";
        public const string ExpSupply = "exp_silo";
        public const string ExpBarracks = "exp_quartel";
        public const string ExpForge = "exp_forja";
        public const string ExpSanctum = "exp_santuario";
        public const string ExpTower = "exp_torre";
        public const string VoidMain = "void_nucleo";
        public const string VoidSupply = "void_pilar";
        public const string VoidBarracks = "void_covil";
        public const string VoidForge = "void_altar";
        public const string VoidSanctum = "void_obelisco";
        public const string VoidTower = "void_espinho";

        public const string ResCrystal = "res_cristal";
        public const string ResMetal = "res_metal";
        public const string ResOrganic = "res_organico";

        public const int MaxSupply = 100;

        private static readonly Dictionary<string, SquadUnitDef> _units = new Dictionary<string, SquadUnitDef>(StringComparer.Ordinal);
        private static readonly Dictionary<string, SquadBuildingDef> _buildings = new Dictionary<string, SquadBuildingDef>(StringComparer.Ordinal);
        private static readonly Dictionary<string, SquadUpgradeDef> _upgrades = new Dictionary<string, SquadUpgradeDef>(StringComparer.Ordinal);

        public static IEnumerable<SquadUnitDef> AllUnits => _units.Values;
        public static IEnumerable<SquadBuildingDef> AllBuildings => _buildings.Values;
        public static IEnumerable<SquadUpgradeDef> AllUpgrades => _upgrades.Values;

        public static SquadUnitDef Unit(string id) => id != null && _units.TryGetValue(id, out var d) ? d : null;
        public static SquadBuildingDef Building(string id) => id != null && _buildings.TryGetValue(id, out var d) ? d : null;
        public static SquadUpgradeDef Upgrade(string id) => id != null && _upgrades.TryGetValue(id, out var d) ? d : null;

        public static string WorkerOf(SquadFaction f) => f == SquadFaction.Void ? VoidWorker : ExpWorker;
        public static string MainOf(SquadFaction f) => f == SquadFaction.Void ? VoidMain : ExpMain;
        public static string SupplyOf(SquadFaction f) => f == SquadFaction.Void ? VoidSupply : ExpSupply;
        public static string BarracksOf(SquadFaction f) => f == SquadFaction.Void ? VoidBarracks : ExpBarracks;
        public static string ForgeOf(SquadFaction f) => f == SquadFaction.Void ? VoidForge : ExpForge;
        public static string SanctumOf(SquadFaction f) => f == SquadFaction.Void ? VoidSanctum : ExpSanctum;
        public static string TowerOf(SquadFaction f) => f == SquadFaction.Void ? VoidTower : ExpTower;
        public static string FactionNamePt(SquadFaction f) => f == SquadFaction.Void ? "Império Arconde" : f == SquadFaction.Expedition ? "Aliança ANU" : "Criaturas Selvagens";

        /// <summary>Construções que o trabalhador da facção pode erguer, na ordem do cartão de comando.</summary>
        public static string[] BuildMenuOf(SquadFaction f) => f == SquadFaction.Void
            ? new[] { VoidMain, VoidSupply, VoidBarracks, SquadConquestCatalog.VoidMonsterPit, SquadConquestCatalog.VoidShipyard, VoidForge, VoidSanctum, VoidTower, SquadConquestCatalog.VoidMineExtractor }
            : new[] { ExpMain, ExpSupply, ExpBarracks, SquadConquestCatalog.ExpMonsterDen, SquadConquestCatalog.ExpShipHangar, ExpForge, ExpSanctum, ExpTower, SquadConquestCatalog.ExpMineRefinery };

        static SquadCatalog()
        {
            // -- Expedição ANU --
            AddUnit(new SquadUnitDef { Id = ExpWorker, NamePt = "Coletor Aranha", DescriptionPt = "Robô coletor: extrai cristais, metal e matéria orgânica e ergue construções.", Faction = SquadFaction.Expedition, Role = SquadUnitRole.Worker, Branch = SquadTroopBranch.Worker, Hotkey = "E",
                MaxHp = 220, Armor = 0, ArmorType = SquadArmorType.Light, Damage = 5, AttackRange = 1.3f, AttackCooldown = 1.3f, MoveSpeed = 4.4f, SightRange = 9f, Radius = 0.5f,
                Supply = 1, CostMinerals = 50, CostOrganic = 0, TrainSeconds = 12f, ModelPath = "Models/SquadBattle/Units/exp_coletor", FallbackModelPath = "Models/Props/collector_concept_01_spider_rover", ModelHeight = 1.1f,
                IconKey = "Textures/UI/PlanetaryConquest/Modules/icon_mod_harvester_mine", PortraitPath = "Textures/UI/PlanetaryConquest/Modules/icon_mod_harvester_mine", XpValue = 15, BountyMinerals = 5 });
            AddUnit(new SquadUnitDef { Id = ExpMelee, NamePt = "Vanguarda", DescriptionPt = "Infantaria pesada de linha de frente. Forte contra perfurante.", Faction = SquadFaction.Expedition, Role = SquadUnitRole.Melee, Hotkey = "V",
                MaxHp = 440, Armor = 2, ArmorType = SquadArmorType.Heavy, Damage = 13, AttackRange = 1.6f, AttackCooldown = 1.35f, MoveSpeed = 4.3f, SightRange = 11f, Radius = 0.6f,
                Supply = 2, CostMinerals = 120, CostOrganic = 20, TrainSeconds = 18f, ModelPath = "Models/Characters/Classes/Class_04_Vanguarda",
                IconKey = "Textures/UI/Professions/Cards/card_vanguarda", PortraitPath = "Textures/UI/Professions/Cards/card_vanguarda", XpValue = 30, BountyMinerals = 12 });
            AddUnit(new SquadUnitDef { Id = ExpRanged, NamePt = "Atirador de Fótons", DescriptionPt = "Disparo perfurante de longo alcance. Fraco no corpo a corpo.", Faction = SquadFaction.Expedition, Role = SquadUnitRole.Ranged, Hotkey = "A",
                MaxHp = 300, Armor = 0, ArmorType = SquadArmorType.Medium, Damage = 17, AttackType = SquadAttackType.Pierce, AttackRange = 8f, AttackCooldown = 1.5f, MoveSpeed = 4.4f, SightRange = 12f,
                Supply = 2, CostMinerals = 130, CostMetals = 20, CostOrganic = 20, TrainSeconds = 20f, ModelPath = "Models/Characters/Classes/Class_16_AtiradorFotons",
                IconKey = "Textures/UI/Professions/Cards/card_atirador_fotons", PortraitPath = "Textures/UI/Professions/Cards/card_atirador_fotons", XpValue = 30, BountyMinerals = 13 });
            AddUnit(new SquadUnitDef { Id = ExpElite, NamePt = "Ronin de Cristal", DescriptionPt = "Duelista de elite com lâmina de cristal. Exige a Forja Arcana.", Faction = SquadFaction.Expedition, Role = SquadUnitRole.Elite, Hotkey = "R",
                MaxHp = 680, Armor = 4, ArmorType = SquadArmorType.Heavy, Damage = 29, DamageSpread = 4, AttackRange = 1.8f, AttackCooldown = 1.3f, MoveSpeed = 4.6f, SightRange = 12f, Radius = 0.65f,
                Supply = 3, CostMinerals = 215, CostMetals = 100, CostOrganic = 35, TrainSeconds = 30f, RequiresBuilding = ExpForge, ModelPath = "Models/Characters/Classes/Class_11_RoninCristal",
                IconKey = "Textures/UI/Professions/Cards/card_ronin_cristal", PortraitPath = "Textures/UI/Professions/Cards/card_ronin_cristal", XpValue = 60, BountyMinerals = 30 });
            AddUnit(new SquadUnitDef { Id = ExpCaster, NamePt = "Luminar", DescriptionPt = "Conjuradora de luz: cura aliados feridos automaticamente.", Faction = SquadFaction.Expedition, Role = SquadUnitRole.Caster, Hotkey = "L",
                MaxHp = 270, MaxMana = 200, Armor = 0, ArmorType = SquadArmorType.Unarmored, Damage = 11, AttackType = SquadAttackType.Magic, AttackRange = 7f, AttackCooldown = 1.7f, MoveSpeed = 4.2f, SightRange = 12f,
                Supply = 2, CostMinerals = 120, CostMetals = 35, CostOrganic = 20, TrainSeconds = 22f, ModelPath = "Models/Characters/Classes/Class_02_Luminar",
                IconKey = "Textures/UI/Professions/Cards/card_luminar", PortraitPath = "Textures/UI/Professions/Cards/card_luminar", XpValue = 35, BountyMinerals = 15,
                HealPower = 24, HealCooldown = 2.6f, HealManaCost = 7 });
            AddUnit(new SquadUnitDef { Id = ExpSiege, NamePt = "Lançador Orbital", DescriptionPt = "Artilharia de cerco: dano em área devastador contra construções.", Faction = SquadFaction.Expedition, Role = SquadUnitRole.Siege, Hotkey = "O",
                MaxHp = 380, Armor = 1, ArmorType = SquadArmorType.Heavy, Damage = 44, DamageSpread = 6, AttackType = SquadAttackType.Siege, AttackRange = 11.5f, AttackCooldown = 3.2f, SplashRadius = 2.2f, MoveSpeed = 3.5f, SightRange = 13f, Radius = 0.7f,
                Supply = 3, CostMinerals = 185, CostMetals = 80, CostOrganic = 0, TrainSeconds = 30f, ModelPath = "Models/Characters/Classes/Class_07_LancadorOrbital",
                IconKey = "Textures/UI/Professions/Cards/card_lancador_orbital", PortraitPath = "Textures/UI/Professions/Cards/card_lancador_orbital", XpValue = 45, BountyMinerals = 22 });

            AddBuilding(new SquadBuildingDef { Id = ExpMain, NamePt = "Bastião ANU", DescriptionPt = "Centro de comando: treina coletores, recebe recursos e revive campeões.", Faction = SquadFaction.Expedition, StructureBranch = SquadStructureBranch.Citadel, Hotkey = "B",
                MaxHp = 2400, Armor = 5, FootprintTiles = 4, CostMinerals = 400, BuildSeconds = 18f, SupplyProvided = 12, IsMain = true, IsDropoff = true, RevivesHeroes = true,
                Trains = new[] { ExpWorker }, SightRange = 14f, ModelHeight = 9f,
                IconKey = "Textures/UI/PlanetaryConquest/Modules/icon_mod_anu_citadel", ThumbnailPath = "Textures/UI/PlanetaryConquest/Modules/icon_mod_anu_citadel", XpValue = 200 });
            AddBuilding(new SquadBuildingDef { Id = ExpSupply, NamePt = "Silo de Suprimentos", DescriptionPt = "+8 de suprimento.", Faction = SquadFaction.Expedition, StructureBranch = SquadStructureBranch.SupplyPylon, Hotkey = "S",
                MaxHp = 550, Armor = 3, FootprintTiles = 2, CostMinerals = 100, BuildSeconds = 22f, SupplyProvided = 8, ModelHeight = 3.5f,
                IconKey = "Textures/UI/PlanetaryConquest/Modules/icon_mod_anu_supply_pylon", ThumbnailPath = "Textures/UI/PlanetaryConquest/Modules/icon_mod_anu_supply_pylon", XpValue = 40 });
            AddBuilding(new SquadBuildingDef { Id = ExpBarracks, NamePt = "Quartel da Vanguarda", DescriptionPt = "Treina a infantaria da Expedição.", Faction = SquadFaction.Expedition, StructureBranch = SquadStructureBranch.GroundBarracks, Hotkey = "Q",
                MaxHp = 1250, Armor = 5, FootprintTiles = 3, CostMinerals = 150, BuildSeconds = 35f, Trains = new[] { ExpMelee, ExpRanged, ExpElite }, ModelHeight = 6f,
                IconKey = "Textures/UI/PlanetaryConquest/Modules/icon_mod_barracks_classes", ThumbnailPath = "Textures/UI/PlanetaryConquest/Modules/icon_mod_barracks_classes", XpValue = 90 });
            AddBuilding(new SquadBuildingDef { Id = ExpForge, NamePt = "Forja Arcana", DescriptionPt = "Pesquisa melhorias de armas, couraça e coleta.", Faction = SquadFaction.Expedition, StructureBranch = SquadStructureBranch.Forge, Hotkey = "F",
                MaxHp = 900, Armor = 5, FootprintTiles = 3, CostMinerals = 150, CostMetals = 50, BuildSeconds = 35f, RequiresBuilding = ExpBarracks,
                Researches = new[] { "exp_up_laminas", "exp_up_fotons", "exp_up_couraca", "exp_up_coleta" }, ModelHeight = 5.5f,
                IconKey = "Textures/UI/PlanetaryConquest/Modules/icon_mod_anu_forge", ThumbnailPath = "Textures/UI/PlanetaryConquest/Modules/icon_mod_anu_forge", XpValue = 80 });
            AddBuilding(new SquadBuildingDef { Id = ExpSanctum, NamePt = "Santuário Luminar", DescriptionPt = "Treina conjuradores e a artilharia orbital.", Faction = SquadFaction.Expedition, StructureBranch = SquadStructureBranch.Sanctum, Hotkey = "U",
                MaxHp = 950, Armor = 5, FootprintTiles = 3, CostMinerals = 150, CostMetals = 100, BuildSeconds = 40f, RequiresBuilding = ExpBarracks,
                Trains = new[] { ExpCaster, ExpSiege }, Researches = new[] { "exp_up_luz" }, ModelHeight = 7f,
                IconKey = "Textures/UI/PlanetaryConquest/Modules/icon_mod_anu_astral_lyceum", ThumbnailPath = "Textures/UI/PlanetaryConquest/Modules/icon_mod_anu_astral_lyceum", XpValue = 90 });
            AddBuilding(new SquadBuildingDef { Id = ExpTower, NamePt = "Torre de Cristal", DescriptionPt = "Defesa estática com feixe perfurante. Detecta unidades camufladas.", Faction = SquadFaction.Expedition, StructureBranch = SquadStructureBranch.Tower, Hotkey = "T",
                MaxHp = 650, Armor = 4, FootprintTiles = 2, CostMinerals = 120, CostMetals = 40, BuildSeconds = 25f, RequiresBuilding = ExpBarracks,
                AttackDamage = 22, AttackRange = 10f, AttackCooldown = 1.1f, SightRange = 13f, IsDetector = true, DetectionRadius = 11f, ModelHeight = 7f,
                IconKey = "Textures/UI/PlanetaryConquest/Modules/icon_mod_tower_upgrade", ThumbnailPath = "Textures/UI/PlanetaryConquest/Modules/icon_mod_tower_upgrade", XpValue = 60 });

            AddUpgrade(new SquadUpgradeDef { Id = "exp_up_laminas", NamePt = "Lâminas de Éter", DescriptionPt = "+2 de dano corpo a corpo por nível.", Faction = SquadFaction.Expedition, Hotkey = "L", Effect = SquadUpgradeEffect.MeleeDamage, AmountPerLevel = 2, IconKey = "Textures/UI/PlanetaryConquest/Icons/icon_pc_attack_move" });
            AddUpgrade(new SquadUpgradeDef { Id = "exp_up_fotons", NamePt = "Munição de Fótons", DescriptionPt = "+2 de dano à distância por nível.", Faction = SquadFaction.Expedition, Hotkey = "M", Effect = SquadUpgradeEffect.RangedDamage, AmountPerLevel = 2, IconKey = "Textures/UI/PlanetaryConquest/Icons/icon_pc_orbital" });
            AddUpgrade(new SquadUpgradeDef { Id = "exp_up_couraca", NamePt = "Couraça de Cristal", DescriptionPt = "+1 de armadura por nível em todas as tropas.", Faction = SquadFaction.Expedition, Hotkey = "C", Effect = SquadUpgradeEffect.UnitArmor, AmountPerLevel = 1, IconKey = "Textures/UI/PlanetaryConquest/Icons/icon_pc_upgrade" });
            AddUpgrade(new SquadUpgradeDef { Id = "exp_up_coleta", NamePt = "Eficiência de Mineração", DescriptionPt = "Coletores carregam +2 e mineram +20% mais rápido por nível.", Faction = SquadFaction.Expedition, Hotkey = "G", Effect = SquadUpgradeEffect.WorkerCarry, AmountPerLevel = 2, MaxLevel = 3, CostMinerals = 90, CostMetals = 40, CostStepPerLevel = 55, ResearchSeconds = 26f, IconKey = "Textures/UI/PlanetaryConquest/Icons/icon_pc_worker" });
            AddUpgrade(new SquadUpgradeDef { Id = "exp_up_luz", NamePt = "Luz Restauradora", DescriptionPt = "+40% de cura dos conjuradores por nível.", Faction = SquadFaction.Expedition, Hotkey = "Z", Effect = SquadUpgradeEffect.CasterPower, AmountPerLevel = 40, MaxLevel = 2, IconKey = "Textures/UI/PlanetaryConquest/Icons/icon_pc_star" });

            // -- Império Arconde / Legião do Vazio --
            AddUnit(new SquadUnitDef { Id = VoidWorker, NamePt = "Drone Arconde", DescriptionPt = "Drone flutuante de coleta e construção do Império Arconde.", Faction = SquadFaction.Void, Role = SquadUnitRole.Worker, Branch = SquadTroopBranch.Worker, Hotkey = "E",
                MaxHp = 210, Armor = 0, ArmorType = SquadArmorType.Light, Damage = 5, AttackRange = 1.3f, AttackCooldown = 1.3f, MoveSpeed = 4.5f, SightRange = 9f, Radius = 0.5f,
                Supply = 1, CostMinerals = 50, CostOrganic = 0, TrainSeconds = 12f, ModelPath = "Models/ArchonBase/Units/void_drone", FallbackModelPath = "Models/Props/collector_concept_02_hover_drone", ModelHeight = 1.2f,
                IconKey = "Textures/UI/PlanetaryConquest/Modules/icon_mod_archon_extractor", PortraitPath = "Textures/UI/PlanetaryConquest/Modules/icon_mod_archon_extractor", XpValue = 15, BountyMinerals = 5 });
            AddUnit(new SquadUnitDef { Id = VoidMelee, NamePt = "Saqueador Abissal", DescriptionPt = "Infantaria feroz do Império Arconde.", Faction = SquadFaction.Void, Role = SquadUnitRole.Melee, Hotkey = "S",
                MaxHp = 420, Armor = 1, ArmorType = SquadArmorType.Heavy, Damage = 14, AttackRange = 1.6f, AttackCooldown = 1.3f, MoveSpeed = 4.4f, SightRange = 11f, Radius = 0.6f,
                Supply = 2, CostMinerals = 115, CostOrganic = 20, TrainSeconds = 18f, ModelPath = "Models/Characters/Classes/Class_12_Saqueador",
                IconKey = "Textures/UI/Professions/Cards/card_saqueador", PortraitPath = "Textures/UI/Professions/Cards/card_saqueador", XpValue = 30, BountyMinerals = 12 });
            AddUnit(new SquadUnitDef { Id = VoidRanged, NamePt = "Espectro de Fase", DescriptionPt = "Atirador espectral que dispara rajadas perfurantes.", Faction = SquadFaction.Void, Role = SquadUnitRole.Ranged, Hotkey = "F",
                MaxHp = 290, Armor = 0, ArmorType = SquadArmorType.Medium, Damage = 16, AttackType = SquadAttackType.Pierce, AttackRange = 8f, AttackCooldown = 1.45f, MoveSpeed = 4.5f, SightRange = 12f,
                Supply = 2, CostMinerals = 125, CostMetals = 25, CostOrganic = 20, TrainSeconds = 20f, ModelPath = "Models/Characters/Classes/Class_18_EspectroFase",
                IconKey = "Textures/UI/Professions/Cards/card_espectro_fase", PortraitPath = "Textures/UI/Professions/Cards/card_espectro_fase", XpValue = 30, BountyMinerals = 13 });
            AddUnit(new SquadUnitDef { Id = VoidElite, NamePt = "Holográfico Profano", DescriptionPt = "Guerreiro de elite feito de luz corrompida.", Faction = SquadFaction.Void, Role = SquadUnitRole.Elite, Hotkey = "H",
                MaxHp = 660, Armor = 3, ArmorType = SquadArmorType.Heavy, Damage = 30, DamageSpread = 4, AttackRange = 1.8f, AttackCooldown = 1.3f, MoveSpeed = 4.6f, SightRange = 12f, Radius = 0.65f,
                Supply = 3, CostMinerals = 215, CostMetals = 100, CostOrganic = 35, TrainSeconds = 30f, RequiresBuilding = VoidForge, ModelPath = "Models/Characters/Classes/Class_20_Holografico",
                IconKey = "Textures/UI/Professions/Cards/card_holografico", PortraitPath = "Textures/UI/Professions/Cards/card_holografico", XpValue = 60, BountyMinerals = 30 });
            AddUnit(new SquadUnitDef { Id = VoidCaster, NamePt = "Tecelã Neon", DescriptionPt = "Conjuradora que remenda a Legião com fios de neon.", Faction = SquadFaction.Void, Role = SquadUnitRole.Caster, Hotkey = "T",
                MaxHp = 260, MaxMana = 200, Armor = 0, ArmorType = SquadArmorType.Unarmored, Damage = 12, AttackType = SquadAttackType.Magic, AttackRange = 7f, AttackCooldown = 1.7f, MoveSpeed = 4.2f, SightRange = 12f,
                Supply = 2, CostMinerals = 120, CostMetals = 35, CostOrganic = 20, TrainSeconds = 22f, ModelPath = "Models/Characters/Classes/Class_17_TecelaNeon",
                IconKey = "Textures/UI/Professions/Cards/card_tecela_neon", PortraitPath = "Textures/UI/Professions/Cards/card_tecela_neon", XpValue = 35, BountyMinerals = 15,
                HealPower = 23, HealCooldown = 2.6f, HealManaCost = 7 });
            AddUnit(new SquadUnitDef { Id = VoidSiege, NamePt = "Arcanista de Plasma", DescriptionPt = "Artilharia de plasma em área.", Faction = SquadFaction.Void, Role = SquadUnitRole.Siege, Hotkey = "P",
                MaxHp = 370, Armor = 1, ArmorType = SquadArmorType.Heavy, Damage = 45, DamageSpread = 6, AttackType = SquadAttackType.Siege, AttackRange = 11.5f, AttackCooldown = 3.2f, SplashRadius = 2.2f, MoveSpeed = 3.6f, SightRange = 13f, Radius = 0.7f,
                Supply = 3, CostMinerals = 185, CostMetals = 80, CostOrganic = 0, TrainSeconds = 30f, ModelPath = "Models/Characters/Classes/Class_15_ArcanistaPlasma",
                IconKey = "Textures/UI/Professions/Cards/card_arcanista_plasma", PortraitPath = "Textures/UI/Professions/Cards/card_arcanista_plasma", XpValue = 45, BountyMinerals = 22 });

            AddBuilding(new SquadBuildingDef { Id = VoidMain, NamePt = "Núcleo do Vazio", DescriptionPt = "Coração Arconde: treina drones e revive os Generais.", Faction = SquadFaction.Void, StructureBranch = SquadStructureBranch.Citadel, Hotkey = "N",
                MaxHp = 2400, Armor = 5, FootprintTiles = 4, CostMinerals = 400, BuildSeconds = 18f, SupplyProvided = 12, IsMain = true, IsDropoff = true, RevivesHeroes = true,
                Trains = new[] { VoidWorker }, SightRange = 14f, ModelHeight = 9f,
                IconKey = "Textures/UI/PlanetaryConquest/Modules/icon_mod_archon_citadel", ThumbnailPath = "Textures/UI/PlanetaryConquest/Modules/icon_mod_archon_citadel", XpValue = 200 });
            AddBuilding(new SquadBuildingDef { Id = VoidSupply, NamePt = "Pilar de Sombra", DescriptionPt = "+8 de suprimento.", Faction = SquadFaction.Void, StructureBranch = SquadStructureBranch.SupplyPylon, Hotkey = "P",
                MaxHp = 520, Armor = 3, FootprintTiles = 2, CostMinerals = 100, BuildSeconds = 22f, SupplyProvided = 8, ModelHeight = 4f,
                IconKey = "Textures/UI/PlanetaryConquest/Modules/icon_mod_archon_pylon", ThumbnailPath = "Textures/UI/PlanetaryConquest/Modules/icon_mod_archon_pylon", XpValue = 40 });
            AddBuilding(new SquadBuildingDef { Id = VoidBarracks, NamePt = "Covil Abissal", DescriptionPt = "Treina a infantaria Arconde.", Faction = SquadFaction.Void, StructureBranch = SquadStructureBranch.GroundBarracks, Hotkey = "C",
                MaxHp = 1250, Armor = 5, FootprintTiles = 3, CostMinerals = 150, BuildSeconds = 35f, Trains = new[] { VoidMelee, VoidRanged, VoidElite }, ModelHeight = 6f,
                IconKey = "Textures/UI/PlanetaryConquest/Modules/icon_mod_archon_barracks", ThumbnailPath = "Textures/UI/PlanetaryConquest/Modules/icon_mod_archon_barracks", XpValue = 90 });
            AddBuilding(new SquadBuildingDef { Id = VoidForge, NamePt = "Altar de Distorção", DescriptionPt = "Pesquisa melhorias profanas e invoca Generais.", Faction = SquadFaction.Void, StructureBranch = SquadStructureBranch.GeneralAltar, Hotkey = "A",
                MaxHp = 900, Armor = 5, FootprintTiles = 3, CostMinerals = 150, CostMetals = 50, BuildSeconds = 35f, RequiresBuilding = VoidBarracks,
                Researches = new[] { "void_up_garras", "void_up_rajadas", "void_up_carapaca", "void_up_coleta" }, ModelHeight = 5.5f,
                IconKey = "Textures/UI/PlanetaryConquest/Modules/icon_mod_archon_altar", ThumbnailPath = "Textures/UI/PlanetaryConquest/Modules/icon_mod_archon_altar", XpValue = 80 });
            AddBuilding(new SquadBuildingDef { Id = VoidSanctum, NamePt = "Obelisco Profano", DescriptionPt = "Treina tecelãs e arcanistas.", Faction = SquadFaction.Void, StructureBranch = SquadStructureBranch.Sanctum, Hotkey = "O",
                MaxHp = 950, Armor = 5, FootprintTiles = 3, CostMinerals = 150, CostMetals = 100, BuildSeconds = 40f, RequiresBuilding = VoidBarracks,
                Trains = new[] { VoidCaster, VoidSiege }, Researches = new[] { "void_up_neon" }, ModelHeight = 7.5f,
                IconKey = "Textures/UI/PlanetaryConquest/Modules/icon_mod_archon_obelisk", ThumbnailPath = "Textures/UI/PlanetaryConquest/Modules/icon_mod_archon_obelisk", XpValue = 90 });
            AddBuilding(new SquadBuildingDef { Id = VoidTower, NamePt = "Espinho Sentinela", DescriptionPt = "Espinho defensivo que dispara estilhaços. Detecta unidades camufladas.", Faction = SquadFaction.Void, StructureBranch = SquadStructureBranch.Tower, Hotkey = "E",
                MaxHp = 650, Armor = 4, FootprintTiles = 2, CostMinerals = 120, CostMetals = 40, BuildSeconds = 25f, RequiresBuilding = VoidBarracks,
                AttackDamage = 22, AttackRange = 10f, AttackCooldown = 1.1f, SightRange = 13f, IsDetector = true, DetectionRadius = 11f, ModelHeight = 7f,
                IconKey = "Textures/UI/PlanetaryConquest/Modules/icon_mod_archon_tower", ThumbnailPath = "Textures/UI/PlanetaryConquest/Modules/icon_mod_archon_tower", XpValue = 60 });

            AddUpgrade(new SquadUpgradeDef { Id = "void_up_garras", NamePt = "Garras Abissais", DescriptionPt = "+2 de dano corpo a corpo por nível.", Faction = SquadFaction.Void, Hotkey = "L", Effect = SquadUpgradeEffect.MeleeDamage, AmountPerLevel = 2, IconKey = "Textures/UI/PlanetaryConquest/Icons/icon_pc_attack_move" });
            AddUpgrade(new SquadUpgradeDef { Id = "void_up_rajadas", NamePt = "Rajadas de Fase", DescriptionPt = "+2 de dano à distância por nível.", Faction = SquadFaction.Void, Hotkey = "M", Effect = SquadUpgradeEffect.RangedDamage, AmountPerLevel = 2, IconKey = "Textures/UI/PlanetaryConquest/Icons/icon_pc_orbital" });
            AddUpgrade(new SquadUpgradeDef { Id = "void_up_carapaca", NamePt = "Carapaça Profana", DescriptionPt = "+1 de armadura por nível.", Faction = SquadFaction.Void, Hotkey = "C", Effect = SquadUpgradeEffect.UnitArmor, AmountPerLevel = 1, IconKey = "Textures/UI/PlanetaryConquest/Icons/icon_pc_upgrade" });
            AddUpgrade(new SquadUpgradeDef { Id = "void_up_coleta", NamePt = "Sifão do Vazio", DescriptionPt = "Drones carregam +2 e mineram +20% mais rápido por nível.", Faction = SquadFaction.Void, Hotkey = "G", Effect = SquadUpgradeEffect.WorkerCarry, AmountPerLevel = 2, MaxLevel = 3, CostMinerals = 90, CostMetals = 40, CostStepPerLevel = 55, ResearchSeconds = 26f, IconKey = "Textures/UI/PlanetaryConquest/Icons/icon_pc_worker" });
            AddUpgrade(new SquadUpgradeDef { Id = "void_up_neon", NamePt = "Fios Restauradores", DescriptionPt = "+40% de cura das tecelãs por nível.", Faction = SquadFaction.Void, Hotkey = "Z", Effect = SquadUpgradeEffect.CasterPower, AmountPerLevel = 40, MaxLevel = 2, IconKey = "Textures/UI/PlanetaryConquest/Icons/icon_pc_star" });

            // ── Criaturas neutras (acampamentos de XP) ─────────────────────
            AddCreep("creep_sapo", "Sapo Mecânico", "Models/ConquestMonsters/cq01_lebre_farpa_quartzo", 1, 230, 9, 1.4f, 25, 12, 1.0f, "Models/Monsters/monster_mecha_frog");
            var guaxinim = AddCreep("creep_guaxinim", "Guaxinim Sucateiro", "Models/ConquestMonsters/cq03_morcego_lodo_fosforico", 2, 340, 12, 1.5f, 40, 18, 1.1f, "Models/Monsters/monster_mecha_raccoon");
            AddCreep("creep_cao", "Cão de Obsidiana", "Models/ConquestMonsters/cq05_hiena_escoria", 3, 480, 16, 1.6f, 60, 25, 1.3f, "Models/Monsters/monster_obsidian_hound");
            AddCreep("creep_espreitador", "Espreitador Venenoso", "Models/ConquestMonsters/cq06_camaleao_lamina", 4, 620, 20, 1.7f, 85, 32, 1.6f, "Models/Monsters/monster_venom_stalker");
            var wyvern = AddCreep("creep_wyvern", "Serpe de Cristal", "Models/ConquestMonsters/cq10_serpe_tempestade_ionica", 6, 1000, 30, 6.5f, 150, 55, 2.6f, "Models/Monsters/monster_crystal_wyvern");
            wyvern.AttackType = SquadAttackType.Pierce;
            wyvern.IsFlying = true;
            wyvern.AltitudeLayer = SquadAltitudeLayer.Air;
            wyvern.FlightAltitude = 5.2f;
            wyvern.TargetLayers = SquadAltitudeLayer.Ground | SquadAltitudeLayer.Air;
            var dragon = AddCreep("creep_dragao", "Dragão Mecânico Ancestral", "Models/ConquestMonsters/cq15_tita_escavador_ancestral", 8, 2600, 52, 3.2f, 420, 150, 5.5f, "Models/Monsters/monster_mechanical_dragon");
            dragon.AttackType = SquadAttackType.Chaos; dragon.SplashRadius = 3f; dragon.Armor = 4; dragon.ArmorType = SquadArmorType.Heavy; dragon.Radius = 1.6f;

            // Registra o elenco completo da Conquista Planetária (22 Classes + 13 Únicas + Monstros + Naves + Base ANU/Arconde + 6 Generais)
            SquadConquestCatalog.RegisterAll(AddUnit, AddBuilding, Building);
            // Registra as expansoes WC3+SC2 (Arconde exclusivas, ANU taticas, tokens Summon, 18 creeps neutros + variantes planetarias) e aplica tags/autocast
            SquadExpandedRosterCatalog.ApplyEnrichmentsAndRegister(AddUnit, Building, _units);
            // Aplica Hover apos ApplyEnrichmentsAndRegister (que sobrescreve guax.Tags em EnrichAllCreepsAndBuildCoreList)
            // para o modelo voador cq03_morcego_lodo_fosforico flutuar (2.6m + bob) sem alterar camada ou alcance de combate.
            guaxinim.Tags |= SquadUnitTags.Hover;
        }

        private static SquadUnitDef AddCreep(string id, string name, string model, int level, int hp, int dmg, float range, int xp, int bounty, float height, string fallbackModel = null)
        {
            var d = new SquadUnitDef
            {
                Id = id, NamePt = name, DescriptionPt = "Criatura selvagem (nível " + level + "). Derrote para ganhar XP e cristais.",
                Faction = SquadFaction.Neutral, Role = SquadUnitRole.Creep, Branch = SquadTroopBranch.Monster, MaxHp = hp, Armor = 1 + level / 3, ArmorType = SquadArmorType.Medium,
                Damage = dmg, DamageSpread = 2 + level, AttackRange = range, AttackCooldown = 1.5f, MoveSpeed = 4.0f, SightRange = 9f,
                Radius = 0.6f + height * 0.12f, Supply = 0, ModelPath = model, FallbackModelPath = fallbackModel, ModelHeight = height, IconKey = "squad_" + id, Level = level, XpValue = xp, BountyMinerals = bounty,
                HpRegen = 1.0f
            };
            SquadCombatRules.ApplyCreepTierRules(d);
            AddUnit(d);
            return d;
        }

        private static void AddUnit(SquadUnitDef d) => _units[d.Id] = d;
        private static void AddBuilding(SquadBuildingDef d) { if (string.IsNullOrEmpty(d.ModelPath)) d.ModelPath = ""; _buildings[d.Id] = d; }
        private static void AddUpgrade(SquadUpgradeDef d) => _upgrades[d.Id] = d;
    }
}
