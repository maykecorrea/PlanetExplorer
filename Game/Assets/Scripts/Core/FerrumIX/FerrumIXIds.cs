namespace PlanetDiscover.Core.FerrumIX
{
    /// <summary>
    /// Identificadores canônicos da <b>3ª Fase — Capítulo III: Ferrum-IX ("Karma é Só Recuo de Cano")</b>.
    /// 100% C# puro (PlanetDiscover.Core, zero UnityEngine).
    /// </summary>
    public static class FerrumIXIds
    {
        public const string SceneName = "Scene_FerrumIX";
        public const string SpacePlanetId = "planet_ferrum";
        public const string LegacyPlanetId = "planet_ferrum_ix";
        public const string LoadingMapId = "planet_ferrum";
        public const string ChapterId = "anu_03_ferrum_ix";

        public const string DestinyCrystalItemId = "crystal_03_cinetico";
        public const string DestinyCrystalLegacyOreId = "frag_03_energia";
        public const string DestinyCrystalCanonicalName = "Fragmento 3/7 — Cristal Cinético";

        // Herói Lendário que se une à Party em Ferrum-IX
        public const string DanteHeroKey = "dante_ferros";
        public const string DanteLegendaryClassId = "engenheiro_balistico";
        public const string DantePartyUnitId = "party_dante";
        public const string DanteUniqueWeaponId = "wpn_leg_engenheiro";

        // NPC Âncora do Dilema da Cúpula Sul
        public const string DoctorNedaNpcId = "npc_neda";

        // Espécies de monstros e chefes de Ferrum-IX (Bestiário + MonsterBattleLogicSystem)
        public const string SlagHoundSpeciesId = "ferrum_slag_hound";
        public const string SmogDroneSpeciesId = "ferrum_smog_drone";
        public const string RailTrooperSpeciesId = "ferrum_rail_trooper";
        public const string SiegeWalkerSpeciesId = "ferrum_siege_walker";
        public const string IronGeneralBossId = "ferrum_iron_general";

        // Drop exclusivo de Chefe (BossUniqueItemRules.EscudoFornalhaKargosId)
        public const string KargosBossUniqueShieldId = "boss_escudo_fornalha_kargos";

        // Checkpoints oficiais da 3ª Fase
        public const string Checkpoint01Platform = "cp_ferrum_01_platform";
        public const string Checkpoint02SouthDome = "cp_ferrum_02_south_dome";
        public const string Checkpoint03Refinery = "cp_ferrum_03_refinery";

        // Baús de tesouro da 3ª Fase
        public const string Chest01Platform = "chest_ferrum_01_platform";
        public const string Chest02SouthDome = "chest_ferrum_02_south_dome";
        public const string Chest03PressureGrid = "chest_ferrum_03_pressure_grid";
        public const string SuperChest04Refinery = "super_chest_ferrum_04_refinery";

        // Prefixo plug-and-play para os modelos 3D dedicados de Ferrum-IX em Resources/
        public const string DropInModelsRoot = "Models/FerrumIX";
    }
}
