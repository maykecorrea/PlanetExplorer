namespace PlanetDiscover.Core.MiragemDeVidro
{
    /// <summary>
    /// Identificadores canônicos da <b>5ª Fase — Capítulo V: Miragem de Vidro ("Oráculo Silencioso · O Cirurgião das Certezas")</b>.
    /// 100% C# puro (PlanetDiscover.Core, zero UnityEngine).
    /// </summary>
    public static class MiragemIds
    {
        public const string SceneName = "Scene_MiragemDeVidro";
        public const string SpacePlanetId = "planet_duna";
        public const string LegacyPlanetId = "planet_miragem_vidro";
        public const string LoadingMapId = "planet_miragem_vidro";
        public const string ChapterId = "anu_05_miragem_vidro";

        public const string DestinyCrystalItemId = "crystal_05_futuro";
        public const string DestinyCrystalLegacyOreId = "frag_05_tempo";
        public const string DestinyCrystalCanonicalName = "Fragmento 5/7 — Cristal do Futuro";

        // Herói Lendário que se une à Party em Miragem de Vidro
        public const string LucienHeroKey = "lucien_vey";
        public const string LucienLegendaryClassId = "inquisidor_psionico";
        public const string LucienPartyUnitId = "party_lucien";
        public const string LucienUniqueWeaponId = "wpn_leg_inquisidor";

        // NPC Âncora do Dilema Moral no Pátio do Tabuleiro
        public const string ElienNpcId = "npc_elien";

        // Drop exclusivo de Chefe (BossUniqueItemRules.CoroaOraculoMiragemId)
        public const string BossUniqueItemId = "boss_coroa_oraculo_miragem";

        // Espécies oficiais do Bestiário (MonsterBestiaryCodex) + Chefe Final
        public const string VoidBeetleSpeciesId = "void_beetle";
        public const string PhotonScorpionSpeciesId = "dune_photon_scorpion";
        public const string AbyssalEyeSpeciesId = "monster_abyssal_eye";
        public const string OracleSphinxMiniBossId = "mirage_oracle_sphinx";
        public const string PsychicParasiteBossId = "mirage_psychic_parasite";

        // Checkpoints oficiais da 5ª Fase
        public const string Checkpoint01Chains = "cp_miragem_01_chains";
        public const string Checkpoint02Chessboard = "cp_miragem_02_chessboard";
        public const string Checkpoint03Crypt = "cp_miragem_03_crypt";

        // Baús de tesouro da 5ª Fase
        public const string Chest01Chains = "chest_miragem_01_chains";
        public const string Chest02Chessboard = "chest_miragem_02_chessboard";
        public const string Chest03Crypt = "chest_miragem_03_crypt";
        public const string SuperChest04Labyrinth = "super_chest_miragem_04_labyrinth";

        // Prefixo plug-and-play para modelos 3D dedicados de Miragem de Vidro em Resources/
        public const string DropInModelsRoot = "Models/MiragemDeVidro";
    }
}
