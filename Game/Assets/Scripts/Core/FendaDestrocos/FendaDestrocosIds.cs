namespace PlanetDiscover.Core.FendaDestrocos
{
    /// <summary>
    /// Identificadores canônicos da <b>7ª Fase — Capítulo VII: Fenda dos Destroços ("O Mercenário Que Esqueceu de Cobrar")</b>.
    /// 100% C# puro (PlanetDiscover.Core, zero UnityEngine).
    /// </summary>
    public static class FendaDestrocosIds
    {
        public const string SceneName = "Scene_FendaDestrocos";
        public const string SpacePlanetId = "planet_fenda";
        public const string LegacyPlanetId = "planet_fenda_destrocos";
        public const string ChapterId = "anu_07_fenda_destrocos";

        // Chave narrativa do Cap. VII (não concede fragmento numérico; entrega o Mapa do Santuário do Eclipse)
        public const string EclipseMapRelicId = "relic_mapa_eclipse";
        public const string EclipseMapCanonicalName = "Mapa do Santuário do Eclipse";

        // Herói Lendário recrutado na Fenda dos Destroços (7/9)
        public const string KieranHeroKey = "kieran_ashvale";
        public const string KieranLegendaryClassId = "mercenario_dimensional";
        public const string KieranPartyUnitId = "party_kieran";
        public const string KieranUniqueWeaponId = "wpn_leg_mercenario";

        // NPC Âncora do Dilema Moral da Passarela sobre o Abismo
        public const string VexNpcId = "npc_vex";

        // Inimigos & Chefe
        public const string RiftHunterSpeciesId = "fenda_rift_hunter";
        public const string HullRaiderSpeciesId = "fenda_hull_raider";
        public const string DarkCruiserCommanderBossId = "fenda_dark_cruiser_commander";

        // Drop exclusivo de Chefe já existente em BossUniqueItemRules.cs
        public const string BossUniqueItemId = "boss_anel_singularidade_fenda";

        // Checkpoints & Baús oficiais
        public const string Checkpoint01DebrisField = "cp_fenda_01_debris";
        public const string Checkpoint02SplitBridge = "cp_fenda_02_bridge";
        public const string Checkpoint03CruiserLock = "cp_fenda_03_cruiser";

        public const string Chest01HullCache = "chest_fenda_01_hull";
        public const string Chest02TugLocker = "chest_fenda_02_tug";
        public const string SuperChest03CruiserVault = "super_chest_fenda_03_vault";

        public const string DropInModelsRoot = "Models/FendaDestrocos";
    }
}
