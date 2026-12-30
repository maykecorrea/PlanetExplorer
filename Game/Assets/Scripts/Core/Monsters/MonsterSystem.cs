using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.World;

namespace PlanetDiscover.Core.Monsters
{
    public enum MonsterBehaviorType
    {
        Aggressive = 0,
        Flanker = 1,
        Artillery = 2,
        Support = 3
    }

    public enum SporeMutationTrait
    {
        None = 0,
        ArmoredShell = 1,
        WingedJump = 2,
        ThermalSkin = 3,
        ToxicGlands = 4
    }

    public class LootEntry
    {
        public string ItemId;
        public float Chance; // 0..1
        public int MinQty = 1;
        public int MaxQty = 1;
    }

    public class MonsterSpeciesDefinition
    {
        public string SpeciesId;
        public string Name;
        public PlanetBiome NativeBiome;
        public MonsterBehaviorType Behavior;
        public int BaseHp;
        public int BaseAtk;
        public int BaseMag;
        public int BaseDef;
        public int BaseSpeed;
        public string SignatureSkillId;
        public string UniqueSpeciesSkillId; // 1 habilidade única característica da própria espécie (drop raro da ossada)
        public string RemainsName;          // Ossada respectiva a este tipo de monstro
        public ElementType StrongElement;   // Vantagem única ligada ao habitat (-30% dano recebido)
        public ElementType WeakElement;     // Desvantagem única ligada ao habitat (+45% dano recebido)
        public string AdvantageDescription;
        public string DisadvantageDescription;
        public List<LootEntry> LootTable;
    }

    public class MonsterAIDecision
    {
        public TileCoord Destination;
        public string SkillId;
        public TileCoord TargetCoord;
    }

    public static class MonsterCatalog
    {
        public static readonly Dictionary<string, MonsterSpeciesDefinition> Species =
            new Dictionary<string, MonsterSpeciesDefinition>
            {
                ["slime_sprout"] = new MonsterSpeciesDefinition
                {
                    SpeciesId = "slime_sprout",
                    Name = "Slime Broto",
                    NativeBiome = PlanetBiome.Temperate,
                    Behavior = MonsterBehaviorType.Aggressive,
                    BaseHp = 70,
                    BaseAtk = 14,
                    BaseMag = 10,
                    BaseDef = 6,
                    BaseSpeed = 9,
                    SignatureSkillId = "skill_basic_strike",
                    UniqueSpeciesSkillId = "skill_species_acid_gel",
                    RemainsName = "Ossada Gelatinosa de Slime Broto",
                    StrongElement = ElementType.Water,
                    WeakElement = ElementType.Fire,
                    AdvantageDescription = "Habitat Temperado: +20% atributos na floresta e resistência a Água/Veneno.",
                    DisadvantageDescription = "Corpo úmido: recebe +45% de dano de Fogo e perde 15% atributos fora do habitat.",
                    LootTable = new List<LootEntry>
                    {
                        new LootEntry { ItemId = "drop_slime", Chance = 0.85f, MinQty = 1, MaxQty = 2 },
                        new LootEntry { ItemId = "pot_heal", Chance = 0.45f, MinQty = 1, MaxQty = 1 },
                        new LootEntry { ItemId = "seed_turnip", Chance = 0.35f, MinQty = 1, MaxQty = 1 }
                    }
                },
                ["crystal_crab"] = new MonsterSpeciesDefinition
                {
                    SpeciesId = "crystal_crab",
                    Name = "Caranguejo-Cristal",
                    NativeBiome = PlanetBiome.Crystalline,
                    Behavior = MonsterBehaviorType.Flanker,
                    BaseHp = 95,
                    BaseAtk = 19,
                    BaseMag = 12,
                    BaseDef = 11,
                    BaseSpeed = 11,
                    SignatureSkillId = "skill_shield_bash",
                    UniqueSpeciesSkillId = "skill_species_prism_shard",
                    RemainsName = "Ossada Cristalina de Caranguejo-Cristal",
                    StrongElement = ElementType.Cosmic,
                    WeakElement = ElementType.Lightning,
                    AdvantageDescription = "Habitat Cristalino: +20% atributos e carapaça refrata magia Cósmica (-30% dano).",
                    DisadvantageDescription = "Condutor mineral: vulnerável a Raio (+45% dano) e lento fora de cavernas de cristal.",
                    LootTable = new List<LootEntry>
                    {
                        new LootEntry { ItemId = "ore_crystal", Chance = 0.70f, MinQty = 1, MaxQty = 2 },
                        new LootEntry { ItemId = "pot_heal", Chance = 0.40f, MinQty = 1, MaxQty = 1 },
                        new LootEntry { ItemId = "drop_slime", Chance = 0.50f, MinQty = 1, MaxQty = 1 }
                    }
                },
                ["khardun_crystal_scorpion"] = new MonsterSpeciesDefinition
                {
                    SpeciesId = "khardun_crystal_scorpion",
                    Name = "Escorpião de Cristal das Dunas",
                    NativeBiome = PlanetBiome.Arid,
                    Behavior = MonsterBehaviorType.Flanker,
                    BaseHp = 92,
                    BaseAtk = 21,
                    BaseMag = 14,
                    BaseDef = 11,
                    BaseSpeed = 13,
                    SignatureSkillId = "skill_basic_strike",
                    UniqueSpeciesSkillId = "skill_species_prism_shard",
                    RemainsName = "Ferrão Cristalino de Escorpião das Dunas",
                    StrongElement = ElementType.Cosmic,
                    WeakElement = ElementType.Fire,
                    AdvantageDescription = "Carapaça marfim-dourada e ferrão de cristal ciano: ágil nas dunas e resistente a energia Cósmica.",
                    DisadvantageDescription = "Juntas mecânicas superaquecem sob Fogo (+45% dano).",
                    LootTable = new List<LootEntry>
                    {
                        new LootEntry { ItemId = "ore_crystal", Chance = 0.65f, MinQty = 1, MaxQty = 2 },
                        new LootEntry { ItemId = "ore_iron", Chance = 0.70f, MinQty = 1, MaxQty = 2 },
                        new LootEntry { ItemId = "pot_heal", Chance = 0.42f, MinQty = 1, MaxQty = 1 }
                    }
                },
                ["khardun_sapo_automato"] = new MonsterSpeciesDefinition
                {
                    SpeciesId = "khardun_sapo_automato", Name = "Sapo Autômato do Oásis",
                    NativeBiome = PlanetBiome.Temperate, Behavior = MonsterBehaviorType.Flanker,
                    BaseHp = 115, BaseAtk = 22, BaseMag = 18, BaseDef = 13, BaseSpeed = 12,
                    SignatureSkillId = "ms_sapo_onda_safira", UniqueSpeciesSkillId = "ms_sapo_onda_safira",
                    RemainsName = "Núcleo de Safira do Sapo Autômato", StrongElement = ElementType.Water, WeakElement = ElementType.Lightning,
                    AdvantageDescription = "Oásis da Miragem: salta em terreno úmido e dispara Ondas de Safira.",
                    DisadvantageDescription = "Engrenagens úmidas sofrem +45% de dano de Raio.",
                    LootTable = new List<LootEntry> { new LootEntry { ItemId = "ore_crystal", Chance = 0.65f, MinQty = 1, MaxQty = 2 }, new LootEntry { ItemId = "pot_heal", Chance = 0.45f, MinQty = 1, MaxQty = 1 } }
                },
                ["khardun_garca_mecanica"] = new MonsterSpeciesDefinition
                {
                    SpeciesId = "khardun_garca_mecanica", Name = "Ave Relojoeira do Oásis",
                    NativeBiome = PlanetBiome.Temperate, Behavior = MonsterBehaviorType.Flanker,
                    BaseHp = 125, BaseAtk = 26, BaseMag = 16, BaseDef = 11, BaseSpeed = 16,
                    SignatureSkillId = "ms_garca_rasante_relojoeiro", UniqueSpeciesSkillId = "ms_garca_rasante_relojoeiro",
                    RemainsName = "Pluma Relojoeira Dourada", StrongElement = ElementType.Water, WeakElement = ElementType.Fire,
                    AdvantageDescription = "Patrulha o Oásis com rasantes velozes de lâminas douradas.",
                    DisadvantageDescription = "Asas leves vulneráveis a Fogo (+45% dano).",
                    LootTable = new List<LootEntry> { new LootEntry { ItemId = "ore_crystal", Chance = 0.70f, MinQty = 1, MaxQty = 2 }, new LootEntry { ItemId = "pot_heal", Chance = 0.40f, MinQty = 1, MaxQty = 1 } }
                },
                ["khardun_general_dragao_tres_cabecas"] = new MonsterSpeciesDefinition
                {
                    SpeciesId = "khardun_general_dragao_tres_cabecas", Name = "General Hidra-Dragão de 3 Cabeças",
                    NativeBiome = PlanetBiome.Volcanic, Behavior = MonsterBehaviorType.Aggressive,
                    BaseHp = 1650, BaseAtk = 68, BaseMag = 58, BaseDef = 32, BaseSpeed = 13,
                    SignatureSkillId = "ms_hidra_sopro_triplo", UniqueSpeciesSkillId = "ms_hidra_cataclismo_engrenagem",
                    RemainsName = "Coração Triplo da Pedreira", StrongElement = ElementType.Fire, WeakElement = ElementType.Water,
                    AdvantageDescription = "General Nível 7 da Pedreira: 3 cabeças independentes, Sopro Triplo e Cataclismo das Engrenagens.",
                    DisadvantageDescription = "Superaquecimento dos cilindros: vulnerável a Água/Gelo (+45% dano).",
                    LootTable = new List<LootEntry> { new LootEntry { ItemId = "ore_crystal", Chance = 1.0f, MinQty = 4, MaxQty = 6 }, new LootEntry { ItemId = "ore_iron", Chance = 1.0f, MinQty = 4, MaxQty = 6 } }
                },
                ["khardun_planta_carnivora"] = new MonsterSpeciesDefinition
                {
                    SpeciesId = "khardun_planta_carnivora", Name = "Planta Carnívora da Fenda",
                    NativeBiome = PlanetBiome.Temperate, Behavior = MonsterBehaviorType.Aggressive,
                    BaseHp = 88, BaseAtk = 18, BaseMag = 15, BaseDef = 8, BaseSpeed = 9,
                    SignatureSkillId = "ms_planta_esporo_acido", UniqueSpeciesSkillId = "ms_planta_esporo_acido",
                    RemainsName = "Bulbo Ácido da Fenda", StrongElement = ElementType.Water, WeakElement = ElementType.Fire,
                    AdvantageDescription = "Raízes ambulantes no Jardim Hostil com nuvem de esporos ácidos.",
                    DisadvantageDescription = "Flora seca nas bordas: vulnerável a Fogo (+45% dano).",
                    LootTable = new List<LootEntry> { new LootEntry { ItemId = "drop_slime", Chance = 0.75f, MinQty = 1, MaxQty = 2 }, new LootEntry { ItemId = "pot_heal", Chance = 0.45f, MinQty = 1, MaxQty = 1 } }
                },
                ["khardun_golem_cogumelo"] = new MonsterSpeciesDefinition
                {
                    SpeciesId = "khardun_golem_cogumelo", Name = "Golem-Cogumelo Rúnico",
                    NativeBiome = PlanetBiome.Crystalline, Behavior = MonsterBehaviorType.Aggressive,
                    BaseHp = 165, BaseAtk = 25, BaseMag = 20, BaseDef = 18, BaseSpeed = 8,
                    SignatureSkillId = "ms_golem_micelio_runico", UniqueSpeciesSkillId = "ms_golem_micelio_runico",
                    RemainsName = "Chapéu Rúnico de Micélio", StrongElement = ElementType.Cosmic, WeakElement = ElementType.Fire,
                    AdvantageDescription = "Armadura de pedra e esporos rúnicos com pulso sísmico de lentidão.",
                    DisadvantageDescription = "Movimento pesado e vulnerável a Fogo (+45% dano).",
                    LootTable = new List<LootEntry> { new LootEntry { ItemId = "ore_crystal", Chance = 0.75f, MinQty = 1, MaxQty = 2 }, new LootEntry { ItemId = "ore_iron", Chance = 0.65f, MinQty = 1, MaxQty = 2 } }
                },
                ["khardun_vespa_mecanica"] = new MonsterSpeciesDefinition
                {
                    SpeciesId = "khardun_vespa_mecanica", Name = "Vespa Mecânica Cristalina",
                    NativeBiome = PlanetBiome.Crystalline, Behavior = MonsterBehaviorType.Artillery,
                    BaseHp = 110, BaseAtk = 27, BaseMag = 22, BaseDef = 10, BaseSpeed = 17,
                    SignatureSkillId = "ms_vespa_enxame_cristal", UniqueSpeciesSkillId = "ms_vespa_enxame_cristal",
                    RemainsName = "Asa Prismática de Vespa", StrongElement = ElementType.Lightning, WeakElement = ElementType.Cosmic,
                    AdvantageDescription = "Alta mobilidade aérea nos Pináculos com rajada de ferroadas.",
                    DisadvantageDescription = "Chassi leve vulnerável a dano Cósmico (+45% dano).",
                    LootTable = new List<LootEntry> { new LootEntry { ItemId = "ore_crystal", Chance = 0.70f, MinQty = 1, MaxQty = 2 } }
                },
                ["khardun_dragaozinho_cristal"] = new MonsterSpeciesDefinition
                {
                    SpeciesId = "khardun_dragaozinho_cristal", Name = "Dragãozinho de Cristal Jade",
                    NativeBiome = PlanetBiome.Crystalline, Behavior = MonsterBehaviorType.Artillery,
                    BaseHp = 148, BaseAtk = 31, BaseMag = 28, BaseDef = 15, BaseSpeed = 15,
                    SignatureSkillId = "ms_dragaozinho_cristal_jade", UniqueSpeciesSkillId = "ms_dragaozinho_cristal_jade",
                    RemainsName = "Escama de Cristal Jade", StrongElement = ElementType.Cosmic, WeakElement = ElementType.Lightning,
                    AdvantageDescription = "Domina os Pináculos de Cristal com sopro prismático em leque.",
                    DisadvantageDescription = "Cristais condutores sofrem +45% de Raio.",
                    LootTable = new List<LootEntry> { new LootEntry { ItemId = "ore_crystal", Chance = 0.80f, MinQty = 2, MaxQty = 3 } }
                },
                ["khardun_olho_cosmico"] = new MonsterSpeciesDefinition
                {
                    SpeciesId = "khardun_olho_cosmico", Name = "Olho Cósmico da Fenda",
                    NativeBiome = PlanetBiome.Crystalline, Behavior = MonsterBehaviorType.Artillery,
                    BaseHp = 160, BaseAtk = 28, BaseMag = 36, BaseDef = 14, BaseSpeed = 13,
                    SignatureSkillId = "ms_olho_fenda_solar", UniqueSpeciesSkillId = "ms_olho_fenda_solar",
                    RemainsName = "Lente de Obsidiana Solar", StrongElement = ElementType.Cosmic, WeakElement = ElementType.Water,
                    AdvantageDescription = "Anéis gravitacionais ao redor do Obelisco Cósmico com rajada solar.",
                    DisadvantageDescription = "Núcleo incandescente vulnerável a Água (+45% dano).",
                    LootTable = new List<LootEntry> { new LootEntry { ItemId = "ore_crystal", Chance = 0.85f, MinQty = 2, MaxQty = 3 } }
                },
                ["khardun_cavaleiro_espectral"] = new MonsterSpeciesDefinition
                {
                    SpeciesId = "khardun_cavaleiro_espectral", Name = "Cavaleiro Espectral do Obelisco",
                    NativeBiome = PlanetBiome.Arid, Behavior = MonsterBehaviorType.Flanker,
                    BaseHp = 195, BaseAtk = 38, BaseMag = 24, BaseDef = 18, BaseSpeed = 15,
                    SignatureSkillId = "ms_cavaleiro_corte_vazio", UniqueSpeciesSkillId = "ms_cavaleiro_corte_vazio",
                    RemainsName = "Elmo Fendido do Vazio", StrongElement = ElementType.Cosmic, WeakElement = ElementType.Fire,
                    AdvantageDescription = "Guardião veloz das Ruínas com Corte do Vazio que reduz armadura.",
                    DisadvantageDescription = "Armadura etérea vulnerável a Fogo (+45% dano).",
                    LootTable = new List<LootEntry> { new LootEntry { ItemId = "ore_iron", Chance = 0.85f, MinQty = 2, MaxQty = 3 } }
                },
                ["khardun_juggernaut_blindado"] = new MonsterSpeciesDefinition
                {
                    SpeciesId = "khardun_juggernaut_blindado", Name = "Juggernaut Blindado do Bastião",
                    NativeBiome = PlanetBiome.Volcanic, Behavior = MonsterBehaviorType.Aggressive,
                    BaseHp = 290, BaseAtk = 46, BaseMag = 18, BaseDef = 28, BaseSpeed = 10,
                    SignatureSkillId = "ms_juggernaut_martelo_catedral", UniqueSpeciesSkillId = "ms_juggernaut_martelo_catedral",
                    RemainsName = "Placa Catedral Blindada", StrongElement = ElementType.Fire, WeakElement = ElementType.Lightning,
                    AdvantageDescription = "Colosso do Bastião Quebrado com impacto atordoante em área.",
                    DisadvantageDescription = "Blindagem pesada vulnerável a Raio (+45% dano).",
                    LootTable = new List<LootEntry> { new LootEntry { ItemId = "ore_iron", Chance = 0.90f, MinQty = 2, MaxQty = 4 } }
                },
                ["fase2_general_carapaca"] = new MonsterSpeciesDefinition
                {
                    SpeciesId = "fase2_general_carapaca", Name = "General Carapaça de Safira",
                    NativeBiome = PlanetBiome.Crystalline, Behavior = MonsterBehaviorType.Aggressive,
                    BaseHp = 4200, BaseAtk = 145, BaseMag = 95, BaseDef = 68, BaseSpeed = 14,
                    SignatureSkillId = "ms_f2_carapaca_terremoto", UniqueSpeciesSkillId = "ms_f2_carapaca_muralha",
                    RemainsName = "Carapaça Real de Safira", StrongElement = ElementType.Water, WeakElement = ElementType.Lightning,
                    AdvantageDescription = "General da 2ª Fase (Lv. 22): Terremoto de Safira e Couraça Cristalina.",
                    DisadvantageDescription = "Vulnerável a Raio (+45% dano).",
                    LootTable = new List<LootEntry> { new LootEntry { ItemId = "ore_crystal", Chance = 1.0f, MinQty = 5, MaxQty = 8 } }
                },
                ["fase2_colosso_dourado"] = new MonsterSpeciesDefinition
                {
                    SpeciesId = "fase2_colosso_dourado", Name = "Colosso de Âmbar",
                    NativeBiome = PlanetBiome.Arid, Behavior = MonsterBehaviorType.Aggressive,
                    BaseHp = 1350, BaseAtk = 105, BaseMag = 60, BaseDef = 52, BaseSpeed = 12,
                    SignatureSkillId = "ms_f2_colosso_erupcao_ouro", UniqueSpeciesSkillId = "ms_f2_colosso_erupcao_ouro",
                    RemainsName = "Cristal de Âmbar Bruto", StrongElement = ElementType.Fire, WeakElement = ElementType.Water,
                    AdvantageDescription = "Colosso inicial da 2ª Fase (Lv. 17–20).",
                    DisadvantageDescription = "Vulnerável a Água (+45% dano).",
                    LootTable = new List<LootEntry> { new LootEntry { ItemId = "ore_crystal", Chance = 0.85f, MinQty = 2, MaxQty = 4 } }
                },
                ["fase2_guerreiro_arvore"] = new MonsterSpeciesDefinition
                {
                    SpeciesId = "fase2_guerreiro_arvore", Name = "Guerreiro Árvore Cristalina",
                    NativeBiome = PlanetBiome.Temperate, Behavior = MonsterBehaviorType.Aggressive,
                    BaseHp = 1520, BaseAtk = 112, BaseMag = 75, BaseDef = 54, BaseSpeed = 12,
                    SignatureSkillId = "ms_f2_arvore_raizes", UniqueSpeciesSkillId = "ms_f2_arvore_raizes",
                    RemainsName = "Cervo-Galho Cristalino", StrongElement = ElementType.Water, WeakElement = ElementType.Fire,
                    AdvantageDescription = "Guardião da Floresta da 2ª Fase (Lv. 20).",
                    DisadvantageDescription = "Vulnerável a Fogo (+45% dano).",
                    LootTable = new List<LootEntry> { new LootEntry { ItemId = "ore_crystal", Chance = 0.85f, MinQty = 2, MaxQty = 4 } }
                },
                ["fase2_mago_arvore"] = new MonsterSpeciesDefinition
                {
                    SpeciesId = "fase2_mago_arvore", Name = "Mago Árvore Arcano",
                    NativeBiome = PlanetBiome.Temperate, Behavior = MonsterBehaviorType.Artillery,
                    BaseHp = 1180, BaseAtk = 78, BaseMag = 128, BaseDef = 38, BaseSpeed = 13,
                    SignatureSkillId = "ms_f2_mago_orbita_arcana", UniqueSpeciesSkillId = "ms_f2_mago_orbita_arcana",
                    RemainsName = "Orbe do Cajado Silvestre", StrongElement = ElementType.Cosmic, WeakElement = ElementType.Fire,
                    AdvantageDescription = "Conjurador da Floresta da 2ª Fase (Lv. 20).",
                    DisadvantageDescription = "Vulnerável a Fogo (+45% dano).",
                    LootTable = new List<LootEntry> { new LootEntry { ItemId = "ore_crystal", Chance = 0.90f, MinQty = 2, MaxQty = 4 } }
                },
                ["fase2_robo_sentinela"] = new MonsterSpeciesDefinition
                {
                    SpeciesId = "fase2_robo_sentinela", Name = "Robô Sentinela Rubi",
                    NativeBiome = PlanetBiome.Crystalline, Behavior = MonsterBehaviorType.Artillery,
                    BaseHp = 1240, BaseAtk = 96, BaseMag = 110, BaseDef = 46, BaseSpeed = 15,
                    SignatureSkillId = "ms_f2_robo_varredura_laser", UniqueSpeciesSkillId = "ms_f2_robo_varredura_laser",
                    RemainsName = "Lente Rubi de Sentinela", StrongElement = ElementType.Lightning, WeakElement = ElementType.Water,
                    AdvantageDescription = "Patrulha inicial da 2ª Fase (Lv. 17–20) com varredura laser.",
                    DisadvantageDescription = "Vulnerável a Água (+45% dano).",
                    LootTable = new List<LootEntry> { new LootEntry { ItemId = "ore_iron", Chance = 0.85f, MinQty = 2, MaxQty = 4 } }
                },
                ["fase2_soldado_serpente"] = new MonsterSpeciesDefinition
                {
                    SpeciesId = "fase2_soldado_serpente", Name = "Soldado Serpente Real",
                    NativeBiome = PlanetBiome.Temperate, Behavior = MonsterBehaviorType.Flanker,
                    BaseHp = 1680, BaseAtk = 132, BaseMag = 92, BaseDef = 50, BaseSpeed = 16,
                    SignatureSkillId = "ms_f2_serpente_lanca_veneno", UniqueSpeciesSkillId = "ms_f2_serpente_lanca_veneno",
                    RemainsName = "Escama Real da Naja", StrongElement = ElementType.Water, WeakElement = ElementType.Fire,
                    AdvantageDescription = "Elite do setor das cobras na 2ª Fase (Lv. 22).",
                    DisadvantageDescription = "Vulnerável a Fogo (+45% dano).",
                    LootTable = new List<LootEntry> { new LootEntry { ItemId = "ore_crystal", Chance = 0.90f, MinQty = 3, MaxQty = 5 } }
                },
                ["magma_stalker"] = new MonsterSpeciesDefinition
                {
                    SpeciesId = "magma_stalker",
                    Name = "Predador Magma",
                    NativeBiome = PlanetBiome.Volcanic,
                    Behavior = MonsterBehaviorType.Artillery,
                    BaseHp = 88,
                    BaseAtk = 15,
                    BaseMag = 21,
                    BaseDef = 8,
                    BaseSpeed = 11,
                    SignatureSkillId = "skill_flare_burst",
                    UniqueSpeciesSkillId = "skill_species_magma_eruption",
                    RemainsName = "Ossada Vulcânica de Predador Magma",
                    StrongElement = ElementType.Fire,
                    WeakElement = ElementType.Water,
                    AdvantageDescription = "Habitat Vulcânico: +20% atributos na lava e pele ignífuga (-30% dano de Fogo).",
                    DisadvantageDescription = "Resfriamento térmico: recebe +45% de dano de Água e perde vigor fora do vulcão.",
                    LootTable = new List<LootEntry>
                    {
                        new LootEntry { ItemId = "drop_magma", Chance = 0.80f, MinQty = 1, MaxQty = 2 },
                        new LootEntry { ItemId = "pot_ct", Chance = 0.35f, MinQty = 1, MaxQty = 1 },
                        new LootEntry { ItemId = "seed_solarpepper", Chance = 0.30f, MinQty = 1, MaxQty = 1 }
                    }
                },
                ["tide_weaver"] = new MonsterSpeciesDefinition
                {
                    SpeciesId = "tide_weaver",
                    Name = "Tecelão das Marés",
                    NativeBiome = PlanetBiome.Oceanic,
                    Behavior = MonsterBehaviorType.Support,
                    BaseHp = 82,
                    BaseAtk = 11,
                    BaseMag = 19,
                    BaseDef = 8,
                    BaseSpeed = 10,
                    SignatureSkillId = "skill_first_aid",
                    UniqueSpeciesSkillId = "skill_species_tidal_surge",
                    RemainsName = "Ossada Coralina de Tecelão das Marés",
                    StrongElement = ElementType.Water,
                    WeakElement = ElementType.Lightning,
                    AdvantageDescription = "Habitat Oceânico: +20% atributos na água e resistência a ataques de Água.",
                    DisadvantageDescription = "Choque condutor: recebe +45% de dano de Raio e sofre em climas áridos.",
                    LootTable = new List<LootEntry>
                    {
                        new LootEntry { ItemId = "pot_heal", Chance = 0.50f, MinQty = 1, MaxQty = 1 },
                        new LootEntry { ItemId = "seed_moonwheat", Chance = 0.45f, MinQty = 1, MaxQty = 1 },
                        new LootEntry { ItemId = "drop_slime", Chance = 0.75f, MinQty = 1, MaxQty = 2 }
                    }
                },
                ["void_beetle"] = new MonsterSpeciesDefinition
                {
                    SpeciesId = "void_beetle",
                    Name = "Besouro do Vazio",
                    NativeBiome = PlanetBiome.Arid,
                    Behavior = MonsterBehaviorType.Flanker,
                    BaseHp = 135,
                    BaseAtk = 24,
                    BaseMag = 18,
                    BaseDef = 13,
                    BaseSpeed = 12,
                    SignatureSkillId = "skill_volt_chain",
                    UniqueSpeciesSkillId = "skill_species_void_rift",
                    RemainsName = "Ossada Quitinizada de Besouro do Vazio",
                    StrongElement = ElementType.Lightning,
                    WeakElement = ElementType.Cosmic,
                    AdvantageDescription = "Habitat Árido: +20% atributos no deserto e carapaça isolante (-30% dano de Raio).",
                    DisadvantageDescription = "Instabilidade dimensional: recebe +45% de dano Cósmico e perde precisão fora do deserto.",
                    LootTable = new List<LootEntry>
                    {
                        new LootEntry { ItemId = "drop_void", Chance = 0.75f, MinQty = 1, MaxQty = 1 },
                        new LootEntry { ItemId = "pot_ct", Chance = 0.40f, MinQty = 1, MaxQty = 1 },
                        new LootEntry { ItemId = "ore_meteor", Chance = 0.40f, MinQty = 1, MaxQty = 1 }
                    }
                },
                ["monster_mechanical_dragon"] = new MonsterSpeciesDefinition
                {
                    SpeciesId = "monster_mechanical_dragon",
                    Name = "Hidra Mecânica de ANU",
                    NativeBiome = PlanetBiome.Volcanic,
                    Behavior = MonsterBehaviorType.Aggressive,
                    BaseHp = 420,
                    BaseAtk = 38,
                    BaseMag = 32,
                    BaseDef = 22,
                    BaseSpeed = 11,
                    SignatureSkillId = "arc_fire",
                    UniqueSpeciesSkillId = "arc_flare",
                    RemainsName = "Núcleo Relojoeiro de Hidra de ANU",
                    StrongElement = ElementType.Fire,
                    WeakElement = ElementType.Ice,
                    AdvantageDescription = "Chassi de Latão Térmico (4 Cabeças): -30% dano de Fogo e retalia ataques nas costas com Spike Flail.",
                    DisadvantageDescription = "Engrenagens sensíveis a choque criogênico: recebe +45% de dano de Gelo.",
                    LootTable = new List<LootEntry>
                    {
                        new LootEntry { ItemId = "ore_meteor", Chance = 0.90f, MinQty = 2, MaxQty = 3 },
                        new LootEntry { ItemId = "drop_magma", Chance = 0.85f, MinQty = 1, MaxQty = 2 },
                        new LootEntry { ItemId = "pot_ct", Chance = 0.65f, MinQty = 1, MaxQty = 2 }
                    }
                },
                ["monster_abyssal_paladin"] = new MonsterSpeciesDefinition
                {
                    SpeciesId = "monster_abyssal_paladin",
                    Name = "Paladino Abissal Alado",
                    NativeBiome = PlanetBiome.Crystalline,
                    Behavior = MonsterBehaviorType.Flanker,
                    BaseHp = 240,
                    BaseAtk = 30,
                    BaseMag = 18,
                    BaseDef = 24,
                    BaseSpeed = 13,
                    SignatureSkillId = "mon_aura",
                    UniqueSpeciesSkillId = "arc_death",
                    RemainsName = "Carapaça Alada de Paladino Abissal",
                    StrongElement = ElementType.Dark,
                    WeakElement = ElementType.Light,
                    AdvantageDescription = "Carapaça Frontal Osso-Titânio (-28% dano físico frontal) e salto alado direto em platôs.",
                    DisadvantageDescription = "Vulnerável a ataques pelas costas/flanco e recebe +45% de dano de Luz.",
                    LootTable = new List<LootEntry>
                    {
                        new LootEntry { ItemId = "ore_crystal", Chance = 0.80f, MinQty = 1, MaxQty = 2 },
                        new LootEntry { ItemId = "drop_void", Chance = 0.65f, MinQty = 1, MaxQty = 2 },
                        new LootEntry { ItemId = "pot_heal", Chance = 0.50f, MinQty = 1, MaxQty = 2 }
                    }
                },
                ["monster_abyssal_eye"] = new MonsterSpeciesDefinition
                {
                    SpeciesId = "monster_abyssal_eye",
                    Name = "Olho Abissal Flutuante",
                    NativeBiome = PlanetBiome.Arid,
                    Behavior = MonsterBehaviorType.Artillery,
                    BaseHp = 165,
                    BaseAtk = 16,
                    BaseMag = 34,
                    BaseDef = 14,
                    BaseSpeed = 14,
                    SignatureSkillId = "arc_thun",
                    UniqueSpeciesSkillId = "ora_stasis_prison",
                    RemainsName = "Íris Ígnea de Olho Abissal",
                    StrongElement = ElementType.Earth,
                    WeakElement = ElementType.Wind,
                    AdvantageDescription = "Levitação permanente (Float +1m, imune a Terra), Olhar Petrificante frontal e Piscar Dimensional para Platô Alto.",
                    DisadvantageDescription = "Corpo etéreo frágil: recebe +45% de dano de Ar e baixo HP se cercado.",
                    LootTable = new List<LootEntry>
                    {
                        new LootEntry { ItemId = "drop_void", Chance = 0.85f, MinQty = 1, MaxQty = 2 },
                        new LootEntry { ItemId = "pot_ct", Chance = 0.55f, MinQty = 1, MaxQty = 1 },
                        new LootEntry { ItemId = "ore_crystal", Chance = 0.45f, MinQty = 1, MaxQty = 1 }
                    }
                }
            };

        static MonsterCatalog()
        {
            SyncCodexSpecies();
        }

        public static void SyncCodexSpecies()
        {
            MonsterBestiaryCodex.EnsureInitialized();
            var codex = MonsterBestiaryCodex.AllMonsters;
            if (codex == null) return;
            foreach (var entry in codex)
            {
                if (entry == null || string.IsNullOrEmpty(entry.SpeciesId) || Species.ContainsKey(entry.SpeciesId))
                    continue;

                int tierMult = Math.Max(1, (int)entry.Tier);
                int bossBoost = entry.IsBoss ? 2 : 1;
                var loot = new List<LootEntry>();
                if (entry.Drops != null)
                {
                    foreach (var d in entry.Drops)
                        loot.Add(new LootEntry { ItemId = d.ItemId, Chance = d.DropChance, MinQty = d.MinQty, MaxQty = d.MaxQty });
                }

                Species[entry.SpeciesId] = new MonsterSpeciesDefinition
                {
                    SpeciesId = entry.SpeciesId,
                    Name = entry.Name,
                    NativeBiome = entry.Biome,
                    Behavior = entry.Behavior,
                    BaseHp = (75 + entry.MinLevel * 4 + tierMult * 22) * bossBoost,
                    BaseAtk = 12 + entry.MinLevel / 2 + tierMult * 5,
                    BaseMag = 12 + entry.MinLevel / 2 + tierMult * 5,
                    BaseDef = 7 + entry.MinLevel / 3 + tierMult * 3,
                    BaseSpeed = 9 + tierMult,
                    SignatureSkillId = entry.Behavior == MonsterBehaviorType.Artillery ? "skill_flare_burst" :
                                       (entry.Behavior == MonsterBehaviorType.Support ? "skill_first_aid" : "skill_shield_bash"),
                    UniqueSpeciesSkillId = "skill_species_void_rift",
                    RemainsName = $"Ossada de {entry.Name}",
                    StrongElement = entry.StrongElement,
                    WeakElement = entry.WeakElement,
                    AdvantageDescription = $"Habitat {entry.PlanetDisplayName}: resistência elemental a {ElementDisplayNames.Pt(entry.StrongElement)}.",
                    DisadvantageDescription = $"Vulnerabilidade elemental: recebe +45% de dano de {ElementDisplayNames.Pt(entry.WeakElement)}.",
                    LootTable = loot
                };
            }
        }

        private static MonsterSpeciesDefinition ResolveSpeciesOrFallback(string speciesId)
        {
            if (!string.IsNullOrEmpty(speciesId) && Species.TryGetValue(speciesId, out var def))
                return def;

            SyncCodexSpecies();
            if (!string.IsNullOrEmpty(speciesId) && Species.TryGetValue(speciesId, out def))
                return def;

            if (Species.TryGetValue("slime_sprout", out def))
                return def;

            foreach (var kvp in Species)
                return kvp.Value;

            return new MonsterSpeciesDefinition
            {
                SpeciesId = string.IsNullOrEmpty(speciesId) ? "slime_sprout" : speciesId,
                Name = "Criatura Desconhecida",
                NativeBiome = PlanetBiome.Temperate,
                Behavior = MonsterBehaviorType.Aggressive,
                BaseHp = 70,
                BaseAtk = 14,
                BaseMag = 10,
                BaseDef = 6,
                BaseSpeed = 9,
                SignatureSkillId = "skill_basic_strike",
                UniqueSpeciesSkillId = "skill_basic_strike",
                RemainsName = "Ossada Desconhecida",
                StrongElement = ElementType.Physical,
                WeakElement = ElementType.Cosmic,
                LootTable = new List<LootEntry>()
            };
        }

        public static CombatUnitState SpawnMonster(
            string unitId,
            string speciesId,
            int level,
            TileCoord spawnPos,
            SporeMutationTrait mutation = SporeMutationTrait.None,
            PlanetBiome? currentBiome = null)
        {
            var def = ResolveSpeciesOrFallback(speciesId);
            int scale = Math.Max(0, level - 1);
            var unlocked = new List<string> { "skill_basic_strike" };
            if (!string.IsNullOrEmpty(def.SignatureSkillId) && !unlocked.Contains(def.SignatureSkillId))
                unlocked.Add(def.SignatureSkillId);
            if (!string.IsNullOrEmpty(def.UniqueSpeciesSkillId) && !unlocked.Contains(def.UniqueSpeciesSkillId))
                unlocked.Add(def.UniqueSpeciesSkillId);

            var unit = new CombatUnitState
            {
                UnitId = unitId,
                Name = mutation == SporeMutationTrait.None ? def.Name : $"{def.Name} [{mutation}]",
                IsPlayerTeam = false,
                MonsterSpeciesId = string.IsNullOrEmpty(speciesId) ? def.SpeciesId : speciesId,
                OriginKind = TroopOriginKind.SporeMutant,
                ActiveJob = def.Behavior == MonsterBehaviorType.Artillery ? JobType.BioMage :
                            def.Behavior == MonsterBehaviorType.Flanker ? JobType.StarRanger : JobType.Vanguard,
                Level = level,
                BaseMaxHp = Math.Max(1, (int)Math.Round((def.BaseHp + scale * 15) * CombatEarlyGameBalanceSystem.GlobalMonsterHpMultiplier)),
                BaseMaxMp = 60,
                BaseAtk = def.BaseAtk + scale * 3,
                BaseMag = def.BaseMag + scale * 3,
                BaseDef = Math.Max(1, (int)Math.Round((def.BaseDef + scale * 2) * CombatEarlyGameBalanceSystem.GlobalMonsterDefMultiplier)),
                BaseSpeed = def.BaseSpeed + scale / 2,
                Position = spawnPos,
                UnlockedSkillIds = unlocked
            };

            // Adaptação evolutiva inspirada em Spore
            if (mutation == SporeMutationTrait.ArmoredShell) unit.BonusFlatDef += 5;
            else if (mutation == SporeMutationTrait.WingedJump) unit.BonusJump += 2;
            else if (mutation == SporeMutationTrait.ThermalSkin) unit.BonusFlatMag += 4;
            else if (mutation == SporeMutationTrait.ToxicGlands) unit.BonusFlatAtk += 4;

            // Vantagem/Desvantagem única correlacionada ao habitat em que vive
            if (currentBiome.HasValue)
            {
                if (currentBiome.Value == def.NativeBiome)
                {
                    unit.BaseAtk = (int)Math.Round(unit.BaseAtk * 1.20f);
                    unit.BaseMag = (int)Math.Round(unit.BaseMag * 1.20f);
                    unit.BaseDef = (int)Math.Round(unit.BaseDef * 1.20f);
                    unit.BaseSpeed += 1;
                }
                else
                {
                    unit.BaseAtk = Math.Max(4, (int)Math.Round(unit.BaseAtk * 0.85f));
                    unit.BaseMag = Math.Max(4, (int)Math.Round(unit.BaseMag * 0.85f));
                    unit.BaseDef = Math.Max(2, (int)Math.Round(unit.BaseDef * 0.85f));
                }
            }

            unit.CurrentHp = unit.MaxHp;
            unit.CurrentMp = unit.MaxMp;
            return unit;
        }

        public static float GetElementalMultiplierForSpecies(string speciesId, ElementType attackElement)
        {
            if (string.IsNullOrEmpty(speciesId) || !Species.TryGetValue(speciesId, out var def))
                return 1.0f;
            if (attackElement == def.WeakElement) return 1.45f;   // Desvantagem única do habitat
            if (attackElement == def.StrongElement) return 0.70f; // Vantagem única do habitat
            return 1.0f;
        }

        public static List<(string itemId, int quantity)> RollLoot(string speciesId, Random rng, float luckMultiplier = 1.0f, int monsterLevel = 0, MonsterCombatRank? rank = null)
        {
            var drops = new List<(string, int)>();
            if (string.IsNullOrEmpty(speciesId)) return drops;

            var codexDrops = MonsterBestiaryCodex.RollMonsterDrops(speciesId, rng, luckMultiplier, monsterLevel, rank);
            if (codexDrops.Count > 0 || MonsterBestiaryCodex.GetMonster(speciesId) != null)
            {
                for (int i = 0; i < codexDrops.Count; i++)
                    drops.Add((codexDrops[i].ItemId, codexDrops[i].Quantity));
                return drops;
            }

            if (!Species.TryGetValue(speciesId, out var def) || def.LootTable == null)
                return drops;

            foreach (var entry in def.LootTable)
            {
                if (rng.NextDouble() <= Math.Min(1.0, entry.Chance * luckMultiplier))
                {
                    int qty = rng.Next(entry.MinQty, entry.MaxQty + 1);
                    drops.Add((entry.ItemId, qty));
                }
            }
            return drops;
        }
    }

    /// <summary>
    /// Utility AI para monstros no combate tático: avalia elevação, flanco/costas e suporte a aliados.
    /// </summary>
    public static class MonsterTacticalAI
    {
        private static Dictionary<string, SkillDefinition> _monsterSkillDefs;

        private static Dictionary<string, SkillDefinition> GetMonsterSkillDefs()
        {
            if (_monsterSkillDefs != null) return _monsterSkillDefs;
            var map = new Dictionary<string, SkillDefinition>(StringComparer.OrdinalIgnoreCase);
            foreach (var profile in MonsterSkillCatalog.AllProfiles)
            {
                if (profile == null) continue;
                RegisterBridgedSkill(map, profile.PrimarySkill);
                RegisterBridgedSkill(map, profile.SecondarySkill);
            }
            _monsterSkillDefs = map;
            return map;
        }

        private static void RegisterBridgedSkill(Dictionary<string, SkillDefinition> map, MonsterSkillSpec spec)
        {
            if (spec == null || string.IsNullOrEmpty(spec.SkillId) || map.ContainsKey(spec.SkillId))
                return;

            map[spec.SkillId] = new SkillDefinition
            {
                Id = spec.SkillId,
                Name = spec.DisplayName ?? spec.SkillId,
                Description = spec.DisplayName ?? spec.SkillId,
                Kind = SkillKind.Active,
                MpCost = 10,
                RangeMin = 1,
                RangeMax = Math.Max(1, Math.Min(5, (int)Math.Round(spec.RangeMeters * 0.5f))),
                Shape = spec.AoeRadiusMeters > 0f ? TargetShape.Diamond : TargetShape.Single,
                AoeRadius = spec.AoeRadiusMeters > 0f ? Math.Max(1, Math.Min(3, (int)Math.Round(spec.AoeRadiusMeters * 0.4f))) : 0,
                PowerMultiplier = spec.DamageMultiplier > 0f ? spec.DamageMultiplier : 1.0f,
                IsHeal = false,
                IsMagical = false,
                Element = MapMonsterSkillElement(spec.StatusEffect),
                InflictsStatus = MapMonsterSkillStatus(spec.StatusEffect),
                CooldownSeconds = Math.Max(0f, spec.CooldownSeconds)
            };
        }

        private static StatusEffectType MapMonsterSkillStatus(string status)
        {
            if (string.IsNullOrEmpty(status)) return StatusEffectType.None;
            switch (status.ToLowerInvariant())
            {
                case "burn": return StatusEffectType.Burn;
                case "poison": return StatusEffectType.Poison;
                case "slow":
                case "chill":
                case "shock": return StatusEffectType.Slow;
                case "stun": return StatusEffectType.Stun;
                case "root": return StatusEffectType.Immobilize;
                case "armorbreak": return StatusEffectType.Pressagio;
                case "shield": return StatusEffectType.Shield;
                default: return StatusEffectType.None;
            }
        }

        private static ElementType MapMonsterSkillElement(string status)
        {
            if (string.IsNullOrEmpty(status)) return ElementType.Physical;
            switch (status.ToLowerInvariant())
            {
                case "burn": return ElementType.Fire;
                case "poison": return ElementType.Water;
                case "chill": return ElementType.Ice;
                case "shock": return ElementType.Lightning;
                default: return ElementType.Physical;
            }
        }

        public static SkillDefinition ResolveSkill(string skillId)
        {
            if (string.IsNullOrEmpty(skillId)) return null;
            var jobSkill = JobCatalog.GetSkill(skillId);
            if (jobSkill != null) return jobSkill;
            return GetMonsterSkillDefs().TryGetValue(skillId, out var monsterSkill) ? monsterSkill : null;
        }

        public static MonsterAIDecision DecideAction(CombatUnitState monster, TacticalCombatEngine combat)
        {
            MonsterSpeciesDefinition species;
            if (!string.IsNullOrEmpty(monster.MonsterSpeciesId) &&
                MonsterCatalog.Species.TryGetValue(monster.MonsterSpeciesId, out var s))
            {
                species = s;
            }
            else if (!MonsterCatalog.Species.TryGetValue("slime_sprout", out species))
            {
                species = null;
            }

            var reachable = combat.GetReachableTiles(monster);
            if (reachable.Count == 0) reachable.Add(monster.Position);

            // Se um monstro aliado caiu, qualquer monstro com MP suficiente tenta revivê-lo dentro dos 3 rounds!
            if (monster.CurrentMp >= 8)
            {
                CombatUnitState downedAlly = null;
                foreach (var u in combat.Units)
                {
                    if (!u.IsPlayerTeam && u.CanBeRevived)
                    {
                        downedAlly = u;
                        break;
                    }
                }
                if (downedAlly != null)
                {
                    var revSkill = JobCatalog.GetSkill("skill_revive_spark") ?? JobCatalog.GetSkill("skill_first_aid");
                    TileCoord bestRevTile = monster.Position;
                    int bestRevDist = int.MaxValue;
                    foreach (var pos in reachable)
                    {
                        int d = pos.ManhattanDistance(downedAlly.Position);
                        if (d <= revSkill.RangeMax && d < bestRevDist)
                        {
                            bestRevTile = pos;
                            bestRevDist = d;
                        }
                    }
                    if (bestRevTile.ManhattanDistance(downedAlly.Position) <= revSkill.RangeMax)
                    {
                        return new MonsterAIDecision
                        {
                            Destination = bestRevTile,
                            SkillId = revSkill.Id,
                            TargetCoord = downedAlly.Position
                        };
                    }
                }
            }

            // Suporte cura aliado ferido quando possível
            if (species != null && species.Behavior == MonsterBehaviorType.Support && monster.CurrentMp >= 8)
            {
                CombatUnitState hurtAlly = null;
                foreach (var u in combat.Units)
                {
                    if (!u.IsPlayerTeam && u.IsAlive && u.CurrentHp < u.MaxHp * 0.65f)
                    {
                        hurtAlly = u;
                        break;
                    }
                }
                if (hurtAlly != null)
                {
                    var healSkill = JobCatalog.GetSkill("skill_first_aid");
                    TileCoord bestTile = monster.Position;
                    int bestDist = int.MaxValue;
                    foreach (var pos in reachable)
                    {
                        int d = pos.ManhattanDistance(hurtAlly.Position);
                        if (d <= healSkill.RangeMax && d < bestDist)
                        {
                            bestTile = pos;
                            bestDist = d;
                        }
                    }
                    if (bestTile.ManhattanDistance(hurtAlly.Position) <= healSkill.RangeMax)
                    {
                        return new MonsterAIDecision
                        {
                            Destination = bestTile,
                            SkillId = healSkill.Id,
                            TargetCoord = hurtAlly.Position
                        };
                    }
                }
            }

            // Escolhe melhor skill ofensiva disponível (para monstros usa SignatureSkill, incluindo MonsterSkillCatalog ms_*; para rivais PvP usa a melhor skill desbloqueada)
            string chosenSkillId = species != null ? species.SignatureSkillId : "skill_basic_strike";
            if (string.IsNullOrEmpty(monster.MonsterSpeciesId) && monster.UnlockedSkillIds.Count > 1)
            {
                for (int i = monster.UnlockedSkillIds.Count - 1; i >= 0; i--)
                {
                    var cand = ResolveSkill(monster.UnlockedSkillIds[i]);
                    if (cand != null && cand.Kind == SkillKind.Active && !cand.IsHeal && monster.CurrentMp >= cand.MpCost)
                    {
                        chosenSkillId = cand.Id;
                        break;
                    }
                }
            }
            var skill = ResolveSkill(chosenSkillId);
            if (skill == null || skill.IsHeal || monster.CurrentMp < skill.MpCost)
            {
                chosenSkillId = "skill_basic_strike";
                skill = JobCatalog.GetSkill(chosenSkillId);
            }

            if (skill == null)
            {
                return new MonsterAIDecision
                {
                    Destination = monster.Position,
                    SkillId = null,
                    TargetCoord = monster.Position
                };
            }

            float bestScore = float.NegativeInfinity;
            TileCoord bestDest = monster.Position;
            TileCoord bestTarget = monster.Position;
            bool foundDirectAttack = false;

            foreach (var candidatePos in reachable)
            {
                int posHeight = combat.Grid.PeekTile(candidatePos.X, candidatePos.Z).Height;
                int maxR = skill.RangeMax + ((skill.RangeMax >= 3 && posHeight >= 2) ? 1 : 0);

                foreach (var enemy in combat.Units)
                {
                    if (!enemy.IsPlayerTeam || !enemy.IsAlive) continue;

                    int dist = candidatePos.ManhattanDistance(enemy.Position);
                    if (dist >= skill.RangeMin && dist <= maxR)
                    {
                        foundDirectAttack = true;
                        var arc = WorldMath.ComputeAttackArc(candidatePos, enemy.Position, enemy.Facing);
                        int enemyH = combat.Grid.PeekTile(enemy.Position.X, enemy.Position.Z).Height;

                        float score = 100f;
                        score += (posHeight - enemyH) * 14f;
                        score += arc == RelativeArc.Back ? 35f : arc == RelativeArc.Flank ? 18f : 0f;
                        score += (1f - (float)enemy.CurrentHp / enemy.MaxHp) * 30f;

                        if (species != null && species.Behavior == MonsterBehaviorType.Artillery)
                            score += dist * 5f + posHeight * 8f;

                        if (score > bestScore)
                        {
                            bestScore = score;
                            bestDest = candidatePos;
                            bestTarget = enemy.Position;
                        }
                    }
                }
            }

            if (foundDirectAttack)
            {
                return new MonsterAIDecision
                {
                    Destination = bestDest,
                    SkillId = chosenSkillId,
                    TargetCoord = bestTarget
                };
            }

            // Se ninguém estiver ao alcance ainda, aproxima-se do jogador mais próximo
            CombatUnitState closestPlayer = null;
            int minPlayerDist = int.MaxValue;
            foreach (var u in combat.Units)
            {
                if (!u.IsPlayerTeam || !u.IsAlive) continue;
                int d = monster.Position.ManhattanDistance(u.Position);
                if (d < minPlayerDist)
                {
                    minPlayerDist = d;
                    closestPlayer = u;
                }
            }

            if (closestPlayer != null)
            {
                int bestMoveDist = int.MaxValue;
                foreach (var pos in reachable)
                {
                    int d = pos.ManhattanDistance(closestPlayer.Position);
                    if (d < bestMoveDist)
                    {
                        bestMoveDist = d;
                        bestDest = pos;
                    }
                }
            }

            return new MonsterAIDecision
            {
                Destination = bestDest,
                SkillId = null,
                TargetCoord = bestDest
            };
        }
    }
}
