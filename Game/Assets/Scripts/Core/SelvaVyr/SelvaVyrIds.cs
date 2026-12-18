namespace PlanetDiscover.Core.SelvaVyr
{
    /// <summary>
    /// Identificadores canônicos da <b>6ª Fase — Capítulo VI: Selva Venenosa de Vyr ("A Flor Dentro do Veneno")</b>.
    /// 100% C# puro (PlanetDiscover.Core, zero UnityEngine).
    /// </summary>
    public static class SelvaVyrIds
    {
        public const string SceneName = "Scene_SelvaVyr";
        public const string SpacePlanetId = "planet_vyr";
        public const string LegacyPlanetId = "planet_selva_vyr";
        public const string LoadingMapId = "planet_selva_vyr";
        public const string ChapterId = "anu_06_selva_vyr";

        public const string DestinyCrystalItemId = "crystal_06_vida";
        public const string DestinyCrystalLegacyOreId = "frag_06_espaco";
        public const string DestinyCrystalCanonicalName = "Fragmento 6/7 — Cristal da Vida";

        // Herói Lendário que se une à Party na Selva Venenosa de Vyr
        public const string NyraHeroKey = "nyra_astria";
        public const string NyraLegendaryClassId = "hibrida_draconica";
        public const string NyraPartyUnitId = "party_nyra";
        public const string NyraUniqueWeaponId = "wpn_leg_hibrida";

        // NPC Âncora do Dilema Moral do Berçário Dracônico
        public const string CriaAlbinaNpcId = "npc_cria_albina";

        // Espécies oficiais do Bestiário & Chefes da Selva Venenosa de Vyr
        public const string CarnivoreBloomSpeciesId = "vyr_carnivore_bloom";
        public const string VenomStalkerSpeciesId = "vyr_venom_stalker";
        public const string CrystalWyvernSpeciesId = "vyr_crystal_wyvern";
        public const string BioSovereignMiniBossId = "vyr_bio_sovereign";
        public const string CorruptedAlchemistBossId = "vyr_corrupted_alchemist";

        // Drop exclusivo de Chefe (BossUniqueItemRules.ManoplasSoberanaVyrId)
        public const string BossUniqueItemId = "boss_manoplas_soberana_vyr";

        // Checkpoints oficiais da 6ª Fase
        public const string Checkpoint01Spores = "cp_vyr_01_spores";
        public const string Checkpoint02Canopy = "cp_vyr_02_canopy";
        public const string Checkpoint03Nursery = "cp_vyr_03_nursery";

        // Baús de tesouro da 6ª Fase
        public const string Chest01Spores = "chest_vyr_01_spores";
        public const string Chest02Canopy = "chest_vyr_02_canopy";
        public const string Chest03Nursery = "chest_vyr_03_nursery";
        public const string SuperChest04Dredge = "super_chest_vyr_04_dredge";

        // Prefixo plug-and-play para os modelos 3D dedicados de Selva de Vyr em Resources/
        public const string DropInModelsRoot = "Models/SelvaVyr";
    }
}
