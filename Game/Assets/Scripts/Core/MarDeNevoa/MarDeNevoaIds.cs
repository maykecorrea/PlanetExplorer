namespace PlanetDiscover.Core.MarDeNevoa
{
    /// <summary>
    /// Identificadores canônicos da <b>9ª Fase — Capítulo IX: Mar de Névoa Ômega ("O Vento Que Ninguém Comprou")</b>.
    /// Corredor orbital tempestuoso antes do Coração Estilhaçado de ANU.
    /// </summary>
    public static class MarDeNevoaIds
    {
        public const string SceneName = "Scene_MarDeNevoa";
        public const string SectorId = "planet_mar_nevoa";
        /// <summary>ID canônico da fase Mar de Névoa Ômega (para telemetria/visitas de planeta).</summary>
        public const string CanonicalPlanetId = SectorId;
        /// <summary>Âncora espacial no Atlas Estelar (intencionalmente vinculada a planet_eclipse em StarMapAtlasRules/CanonicalPlanetRegistry).</summary>
        public const string SpaceAnchorPlanetId = "planet_eclipse";
        public const string ChapterId = "anu_09_mar_nevoa";

        // Relíquia-guia para o Coração de ANU
        public const string LivingSextantRelicId = "relic_sextante_vivo";
        public const string LivingSextantCanonicalName = "Sextante Vivo";

        // Darian Locke — Corsário Estelar (9/9 na espinha linear)
        public const string DarianHeroKey = "darian_locke";
        public const string DarianLegendaryClassId = "corsario_estelar";
        public const string DarianPartyUnitId = "party_darian";
        public const string DarianUniqueWeaponId = "wpn_leg_corsario";

        // NPC Âncora do Dilema Moral: 180 Refugiados do Setor Sul (3 Cargueiros Civis)
        public const string ConvoyNpcId = "npc_comboio_180";

        public const string DreadnoughtCaptainBossId = "nevoa_imperial_dreadnought_captain";
        public const string Checkpoint01DeckProa = "cp_nevoa_01_proa";
        public const string Checkpoint02StormEye = "cp_nevoa_02_storm";
        public const string SuperChest01CorsairHold = "super_chest_nevoa_01_hold";
    }
}
