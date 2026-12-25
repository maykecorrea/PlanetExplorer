using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Items;

namespace PlanetDiscover.Core.VaelMora
{
    /// <summary>As 7 zonas + Hub central de Vael-Mora (docs/VAEL_MORA_DESIGN.md §1).</summary>
    public enum VaelMoraZone
    {
        None = 0,
        MargemDosDestrocos = 1,   // Sul — chegada, Scanner Outpost
        BosqueDeVidro = 2,        // Oeste interno
        RuinasAfundadas = 3,      // Leste interno
        TemploDoPendulo = 4,      // Norte — Sala dos Dois Tempos
        ClareiraAncestral = 5,    // Extremo oeste — Boss 1 Gigante Árvore
        CovilDaSerpente = 6,      // Nordeste — Boss 2 Serpente de 3 Cabeças
        AbismoSubmerso = 7,       // Sudeste — Boss 3 Slime Cósmico (rio ácido)
        PortaoDeLuz = 8,          // Centro — interseção das pontes
        PontesSobreORio = 9,      // as 4 pontes sobre o rio ácido (para banter)
        RioAcido = 10             // superfície do rio (mata sem imunidade)
    }

    /// <summary>Os 3 Guardiões Ancestrais (donos das 3 chaves do Portão de Luz).</summary>
    public enum VaelMoraGuardian
    {
        GiganteArvore = 0,
        SerpenteTresCabecas = 1,
        SlimeCosmico = 2
    }

    /// <summary>Como o guardião foi resolvido: o documento exige combate OU negociação, com consequências diferentes.</summary>
    public enum GuardianOutcome
    {
        Unresolved = 0,
        ConvencidoEmPaz = 1,
        VencidoEmCombate = 2
    }

    /// <summary>Linhas do tempo do Templo do Pêndulo (`Layer_Passado` / `Layer_Presente`).</summary>
    public enum TimeLayer
    {
        Presente = 0,
        Passado = 1
    }

    /// <summary>Ids canônicos de itens / flags de Vael-Mora. Nada aqui duplica o boss do Cristal da Gênese (feat/boss-genese).</summary>
    public static class VaelMoraIds
    {
        public const string SceneName = "Scene_VaelMora";
        public const string ScenePath = "Assets/Scenes/Scene_VaelMora.unity";
        /// <summary>Id já existente no MapTransitionLoadingController (tela de loading "VAEL-MORA").</summary>
        public const string LoadingMapId = "planet_vael_mora";
        public const string ChapterId = "anu_02_vael_mora";
        public const float MapSizeMeters = 1000f;

        /// <summary>
        /// Gancho de Khar-Dûn: o Cristal da Gênese Viva. O boss e a skill são de outro agente (branch feat/boss-genese);
        /// aqui só referenciamos o Id. Se aquele branch escolher outro Id, troque SÓ esta constante.
        /// </summary>
        public const string CristalDaGeneseVivaItemId = "relic_cristal_genese_viva"; // = GenesisRootsSkill.RelicItemId (feat/boss-genese fba4f4b5)

        public const string AnelDimensionalItemId = "key_anel_dimensional";
        public const string MemoriaIntactaAnuItemId = "key_memoria_intacta_anu";
        public const string ChaveGiganteArvoreItemId = "key_vaelmora_chave_1_arvore";
        public const string ChaveSerpenteItemId = "key_vaelmora_chave_2_serpente";
        public const string ChaveSlimeItemId = "key_vaelmora_chave_3_slime";
        public const string NucleoCascaDeVidroItemId = "drop_nucleo_casca_vidro";
        public const string EscamaTrifasicaItemId = "drop_escama_trifasica";
        public const string AmostraPlasmaEstelarItemId = "drop_amostra_plasma_estelar";
        public const string CristalCianoItemId = "ore_cristal_ciano_vaelmora";
        public const string AmuletoCorrenteAbissalItemId = "amu_vaelmora_corrente_abissal";
        public const string PeleDeNevoaBuffId = "buff_pele_de_nevoa_imunidade_acida";

        /// <summary>Fragmento da Espada que este capítulo entrega (referência legada + Cristal do Destino 2/7 oficial).</summary>
        public const string FragmentoDoCapituloItemId = "frag_02_vida";
        public const string DestinyCrystalItemId = "crystal_02_chama_solar";
        public const string DestinyCrystalCanonicalName = "Fragmento 2/7 — Cristal da Chama Solar";

        public static string KeyItemFor(VaelMoraGuardian g)
        {
            switch (g)
            {
                case VaelMoraGuardian.GiganteArvore: return ChaveGiganteArvoreItemId;
                case VaelMoraGuardian.SerpenteTresCabecas: return ChaveSerpenteItemId;
                default: return ChaveSlimeItemId;
            }
        }

        public static string CombatDropFor(VaelMoraGuardian g)
        {
            switch (g)
            {
                case VaelMoraGuardian.GiganteArvore: return NucleoCascaDeVidroItemId;
                case VaelMoraGuardian.SerpenteTresCabecas: return EscamaTrifasicaItemId;
                default: return AmostraPlasmaEstelarItemId;
            }
        }
    }

    /// <summary>Itens novos de Vael-Mora, registrados no ItemCatalog por uma única linha (RegisterAll(Add)).</summary>
    public static class VaelMoraItemCatalog
    {
        public static void RegisterAll(Action<ItemDefinition> add)
        {
            if (add == null) return;
            add(new ItemDefinition { Id = VaelMoraIds.AnelDimensionalItemId, Name = "Anel Dimensional (ressonante)", Description = "Despertado pelo Núcleo do Pêndulo: libera a Alternância Temporal (Passado ↔ Presente) no Salão Octogonal.", Category = ItemCategory.Ore, BasePrice = 0, MaxStack = 1, Weight = 0f, IsStoryBound = true, ThumbnailResourcePath = "Textures/UI/Items/relic_dimensional_ring" });
            add(new ItemDefinition { Id = VaelMoraIds.MemoriaIntactaAnuItemId, Name = "Memória Intacta de ANU", Description = "Gravada no Anel Dimensional ao estabilizar o Núcleo do Pêndulo. Prova de boa-fé diante da Serpente de 3 Cabeças.", Category = ItemCategory.Ore, BasePrice = 0, MaxStack = 1, Weight = 0f, IsStoryBound = true, ThumbnailResourcePath = "Textures/UI/Items/gem_diamante_t6" });
            add(new ItemDefinition { Id = VaelMoraIds.ChaveGiganteArvoreItemId, Name = "Chave 1 — Seiva do Gigante Árvore", Description = "Primeira chave do Portão de Luz de Vael-Mora.", Category = ItemCategory.Ore, BasePrice = 0, MaxStack = 1, Weight = 0f, IsStoryBound = true, ThumbnailResourcePath = "Textures/UI/Items/gem_esmeralda_t5" });
            add(new ItemDefinition { Id = VaelMoraIds.ChaveSerpenteItemId, Name = "Chave 2 — Julgamento da Serpente", Description = "Segunda chave do Portão de Luz de Vael-Mora.", Category = ItemCategory.Ore, BasePrice = 0, MaxStack = 1, Weight = 0f, IsStoryBound = true, ThumbnailResourcePath = "Textures/UI/Items/gem_ametista_t5" });
            add(new ItemDefinition { Id = VaelMoraIds.ChaveSlimeItemId, Name = "Chave 3 — Núcleo do Abismo", Description = "Terceira chave do Portão de Luz de Vael-Mora.", Category = ItemCategory.Ore, BasePrice = 0, MaxStack = 1, Weight = 0f, IsStoryBound = true, ThumbnailResourcePath = "Textures/UI/Items/gem_safira_t5" });
            add(new ItemDefinition { Id = VaelMoraIds.NucleoCascaDeVidroItemId, Name = "Núcleo de Casca de Vidro", Description = "Drop do Gigante Árvore vencido em combate: bônus direto de ataque/quebra de postura para forjar/equipar.", Category = ItemCategory.MonsterDrop, RarityTier = EquipmentRarityTier.BossUnique, IsBossExclusive = true, BossSourceSpeciesId = "vaelmora_gigante_arvore", BasePrice = 900, MaxStack = 1, ThumbnailResourcePath = "Textures/UI/Items/gem_esmeralda_t6" });
            add(new ItemDefinition { Id = VaelMoraIds.EscamaTrifasicaItemId, Name = "Escama Trifásica", Description = "Drop da Serpente de 3 Cabeças vencida em combate: bônus de dano crítico contra alvos em Stagger.", Category = ItemCategory.MonsterDrop, RarityTier = EquipmentRarityTier.BossUnique, IsBossExclusive = true, BossSourceSpeciesId = "vaelmora_serpente_tres_cabecas", BasePrice = 900, MaxStack = 1, ThumbnailResourcePath = "Textures/UI/Items/gem_ametista_t6" });
            add(new ItemDefinition { Id = VaelMoraIds.AmostraPlasmaEstelarItemId, Name = "Amostra de Plasma Estelar", Description = "Drop do Slime Cósmico vencido em combate: infusão de dano corrosivo na arma.", Category = ItemCategory.MonsterDrop, RarityTier = EquipmentRarityTier.BossUnique, IsBossExclusive = true, BossSourceSpeciesId = "vaelmora_slime_cosmico", BasePrice = 900, MaxStack = 1, ThumbnailResourcePath = "Textures/UI/Items/eq_antimatter_orb" });
            add(new ItemDefinition { Id = VaelMoraIds.AmuletoCorrenteAbissalItemId, Name = "Amuleto da Corrente Abissal", Description = "Colar raro do bolsão secreto do Labirinto do Abismo. Equipado: +15% de velocidade de nado e −10% na recarga do Anel Dimensional.", Category = ItemCategory.Equipment, EquipSlot = EquipmentSlot.Necklace, BasePrice = 1400, MaxStack = 1, ThumbnailResourcePath = "Textures/UI/Items/col_t3_amuleto_constelacao" });
            add(new ItemDefinition { Id = VaelMoraIds.CristalCianoItemId, Name = "Cristal Ciano de Vael-Mora", Description = "Nódulo coletável da Margem dos Destroços.", Category = ItemCategory.Ore, BasePrice = 25, MaxStack = 99, ThumbnailResourcePath = "Textures/UI/Items/ore_crystal" });
        }
    }
}
