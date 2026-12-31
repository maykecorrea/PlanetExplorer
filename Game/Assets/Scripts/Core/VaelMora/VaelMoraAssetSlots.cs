using System;
using System.Collections.Generic;
using System.Text;

namespace PlanetDiscover.Core.VaelMora
{
    public enum AssetSlotKind { Modelo3D = 0, Material = 1, Icone2D = 2, Audio = 3 }

    public sealed class VaelMoraAssetSlot
    {
        public string Id;
        public AssetSlotKind Kind;
        public string Zone;
        public string ExpectedPt;
        /// <summary>Onde a arte final do Mayke entra (Resources/…, sem extensão). Basta soltar o arquivo com esse nome.</summary>
        public string DropInResourcePath;
        /// <summary>Placeholder atual: caminho Resources de um asset que JÁ existe no repo, ou "procedural".</summary>
        public string Fallback;
    }

    /// <summary>
    /// Registro ÚNICO de slots de arte de Vael-Mora. A apresentação sempre tenta DropInResourcePath primeiro;
    /// se não existir, usa Fallback (asset já existente) ou gera geometria procedural.
    /// docs/ASSET_SLOTS_VAEL_MORA.md é gerado a partir desta lista (ver <see cref="ToMarkdown"/>).
    /// Nenhuma arte por gerador de imagem de IA.
    /// </summary>
    public static class VaelMoraAssetSlots
    {
        public const string DropInRoot = "Models/VaelMora/";
        public const string Procedural = "procedural";

        private static VaelMoraAssetSlot S(string id, string zone, string expected, string fallback, AssetSlotKind kind = AssetSlotKind.Modelo3D, string dropInOverride = null) =>
            new VaelMoraAssetSlot { Id = id, Kind = kind, Zone = zone, ExpectedPt = expected, Fallback = fallback,
                DropInResourcePath = !string.IsNullOrEmpty(dropInOverride) ? dropInOverride
                    : kind == AssetSlotKind.Icone2D ? "Textures/UI/Items/" + id
                    : kind == AssetSlotKind.Audio ? "Audio/VaelMora/" + id
                    : DropInRoot + id };

        public static readonly VaelMoraAssetSlot[] All =
        {
            // Mapa
            S("env_terreno_vaelmora", "Mapa", "Terreno 500×500 m (cunhas de terra entre os 4 braços do rio, canais rebaixados).", "Models/VaelMora/env_terreno_vaelmora"),
            S("env_rio_acido", "Mapa", "Superfície do rio de ácido vivo (verde luminoso, vapor).", "Models/VaelMora/env_rio_acido", AssetSlotKind.Material),
            S("env_ponte_principal", "Mapa", "Ponte de pedra ANU (uma das 4 pontes até a ilha central), ~34 m.", "Models/VaelMora/env_ponte_principal"),
            // 1 Margem dos Destroços
            S("nave_exploracao_pousada", "Margem dos Destroços", "Nave de Exploração pousada com rampa.", "Models/KharDun/crashed_ship_anu"),
            S("scanner_outpost", "Margem dos Destroços", "Scanner Outpost (posto de telemetria com antena/holo).", "Models/Stage01Props/prop_cyberpunk_platform"),
            S("cristal_ciano_nodulo", "Margem dos Destroços", "Nódulo de cristal ciano coletável.", "Models/KharDun/prop_crystal_cluster"),
            S("ponto_descanso", "Margem dos Destroços", "Ponto de descanso/ajuste de equipamento.", "Models/KharDun/camp_shelter_khardun"),
            // 2 Bosque de Vidro
            S("arvore_vidro_a", "Bosque de Vidro", "Árvore de vidro translúcido — variação A.", "Models/Props/tree"),
            S("arvore_vidro_b", "Bosque de Vidro", "Árvore de vidro translúcido — variação B.", "Models/Stage01Props/prop_tree_ancient_dead"),
            S("trilha_raizes_elevada", "Bosque de Vidro", "Trilha elevada de raízes (flanqueamento).", "Models/VaelMora/trilha_raizes_elevada"),
            S("drone_engolido_pelo_vidro", "Bosque de Vidro", "Drone antigo da Ordem Crepuscular partido por uma árvore que cresceu através dele.", "Models/Props/collector_concept_02_hover_drone"),
            S("bau_reliquia", "Geral", "Baú de relíquia (Bosque, Ruínas, Estátua, Labirinto).", "Models/KharDun/treasure_chest_anu"),
            S("tronco_rachado", "Bosque de Vidro", "Tronco rachado que esconde baú.", "Models/Stage01Props/prop_tree_ancient_dead"),
            // 3 Ruínas Afundadas
            S("pilar_anu_quebrado", "Ruínas Afundadas", "Pilar quebrado de ANU.", "Models/KharDun/prop_basalt_columns"),
            S("bloco_caido_cobertura", "Ruínas Afundadas", "Bloco caído que vira cobertura.", "Models/KharDun/prop_cliff_ledge_block"),
            S("pedestal_prisma_secundario", "Ruínas Afundadas", "Pedestal de Prisma Secundário (3 prismas giratórios).", "Models/KharDun/prop_crystal_pedestal"),
            S("inscricao_ruinas", "Ruínas Afundadas", "Placa/inscrição legível (3 unidades; dicas do Tribunal).", "Models/KharDun/floor_inscription_tablet"),
            // 4 Templo do Pêndulo
            S("templo_salao_octogonal", "Templo do Pêndulo", "Salão Octogonal modular (paredes, pórtico, ala leste).", "Models/VaelMora/templo_salao_octogonal"),
            S("templo_teto_marmore", "Templo do Pêndulo", "Teto de mármore intacto (Passado) / escombros (Presente).", "Models/VaelMora/templo_teto_marmore"),
            S("templo_ponte_intacta", "Templo do Pêndulo", "Ponte de mármore inteira (Passado).", "Models/VaelMora/templo_ponte_intacta"),
            S("templo_ponte_quebrada", "Templo do Pêndulo", "Ponte quebrada com vão (Presente).", "Models/VaelMora/templo_ponte_quebrada"),
            S("templo_pedestal_prisma", "Templo do Pêndulo", "4 pedestais de prisma.", "Models/KharDun/prop_crystal_pedestal"),
            S("templo_corrente_pesada", "Templo do Pêndulo", "Corrente Pesada de contenção (Trava 1).", "Models/VaelMora/templo_corrente_pesada"),
            S("templo_redoma_energetica", "Templo do Pêndulo", "Redoma Energética do núcleo.", "Models/VaelMora/templo_redoma_energetica"),
            S("templo_nucleo_pendulo", "Templo do Pêndulo", "Núcleo do Pêndulo (orbitando).", "Models/Crystals/cristal_destino_02"),
            S("estatua_sabio_anu", "Templo do Pêndulo", "Estátua do sábio de ANU (em pé no Passado / caída-rampa no Presente).", "Models/VaelMora/estatua_sabio_anu"),
            // 5 Clareira Ancestral
            S("boss_gigante_arvore", "Clareira Ancestral", "Boss 1 — Árvore Ancestral (galhos de vidro, casca pesada, cerne que abre). Modelo real rigado em Models/VaelMora/Bosses/boss_arvore_ancestral (12 clipes, LOD0/1/2).", "Models/VaelMora/Bosses/boss_arvore_ancestral", dropInOverride: "Models/VaelMora/Bosses/boss_arvore_ancestral"),
            S("ponte_colossal_raizes", "Clareira Ancestral", "Ponte colossal de raízes sobre a ravina.", "Models/VaelMora/ponte_colossal_raizes"),
            S("bolsa_acido_raizes", "Clareira Ancestral", "Bolsão de ácido corroendo raízes (3).", "Models/VaelMora/bolsa_acido_raizes"),
            S("veios_cristal_solo", "Clareira Ancestral", "Veios verdes no solo apontando para os focos ácidos.", "Models/VaelMora/veios_cristal_solo"),
            // 6 Covil da Serpente
            S("boss_serpente_corpo", "Covil da Serpente", "Serpente de 3 Cabeças — CORPO enrolado no penhasco/pilar do canto NE (escala Shadow of the Colossus). O modelo atual do Mayke tem o corpo bugado.", "Models/VaelMora/boss_serpente_corpo"),
            S("boss_serpente_cabeca_passado", "Covil da Serpente", "Cabeça do Passado (melancólica).", "Models/VaelMora/boss_serpente_cabeca_passado"),
            S("boss_serpente_cabeca_presente", "Covil da Serpente", "Cabeça do Presente (cínica).", "Models/VaelMora/boss_serpente_cabeca_presente"),
            S("boss_serpente_cabeca_futuro", "Covil da Serpente", "Cabeça do Futuro (calma e cortante).", "Models/VaelMora/boss_serpente_cabeca_futuro"),
            S("covil_penhasco_pilar", "Covil da Serpente", "Penhasco/pilar gigante onde o corpo se enrola.", "Models/VaelMora/covil_penhasco_pilar"),
            S("covil_altar_tres_niveis", "Covil da Serpente", "Altar de julgamento em três níveis.", "Models/VaelMora/covil_altar_tres_niveis"),
            S("covil_muralha_gravada", "Covil da Serpente", "Muralhas gravadas com a história de ANU.", "Models/KharDun/floor_inscription_tablet"),
            S("covil_ossos_antigos", "Covil da Serpente", "Ossos antigos no caminho silencioso.", "Models/VaelMora/covil_ossos_antigos"),
            // 7 Abismo Submerso
            S("boss_slime_cosmico", "Abismo Submerso", "Boss 3 — Slime Cósmico (verde-neon ↔ nebulosa violeta, espinhos de cristal internos).", "Models/VaelMora/boss_slime_cosmico"),
            // Arena do boss final (salão circular; arte 3D do Mayke limpa no Blender — Assets/Art/VaelMora/Arena)
            S("arena_nicho_arco", "Arena do Boss Final", "Nicho com arco de pedra escura e filetes de bronze + pedestal (36 no anel, r 40 m, 11,25 m de altura).", "Models/VaelMora/arena_nicho_arco"),
            S("arena_passagem_arco", "Arena do Boss Final", "Mesmo arco, aberto: passagem sul (entrada selada pela barreira).", "Models/VaelMora/arena_passagem_arco"),
            S("arena_cristal", "Arena do Boss Final", "Cristal lilás/azul sobre rocha escura (um por nicho, ~5 m; endereçável para os feixes).", "Models/VaelMora/arena_cristal"),
            S("arena_pilar_cristal", "Arena do Boss Final", "Pilar de cobertura: pedestal torneado + cristal 1,5× (6 no anel de 20 m).", "Models/VaelMora/arena_pilar_cristal"),
            S("arena_piso_circulo", "Arena do Boss Final", "Piso r 41 m em lajes; mandala r 11 m (floor_circle) e 8 anéis de bronze/runas separados (ArenaRing_0..7).", "Models/VaelMora/arena_piso_circulo"),
            S("arena_ceu_cosmico", "Arena do Boss Final", "Céu cósmico aberto (sky_ceiling) em domo distante, sem teto; gira devagar.", "Models/VaelMora/arena_ceu_cosmico"),
            S("arena_raios_luz", "Arena do Boss Final", "Raios de luz do cosmos (cone central sobre a mandala + 6 feixes), aditivo.", "Models/VaelMora/arena_raios_luz"),
            S("arena_vestibulo", "Arena do Boss Final", "Piso do vestíbulo com o círculo de retorno (checkpoint fora da câmara).", "Models/VaelMora/arena_vestibulo"),
            S("abismo_cristal_ressonante", "Abismo Submerso", "Cristal ressonante instável (4 nas bordas da câmara).", "Models/KharDun/prop_crystal_cluster"),
            S("abismo_bolha_pressao", "Abismo Submerso", "Bolha de pressão translúcida.", "Models/VaelMora/abismo_bolha_pressao"),
            // Labirinto 2.5D
            S("labirinto_modulo_rocha_4x4", "Labirinto do Abismo", "Módulo de rocha 4×4 m (plano médio, colisor de caixa liso).", "Models/VaelMora/labirinto_modulo_rocha_4x4"),
            S("labirinto_arco_anu", "Labirinto do Abismo", "Arco de ruína de ANU (cobertura contra estilhaços).", "Models/KharDun/prop_mine_support_arch"),
            S("labirinto_parede_cristal", "Labirinto do Abismo", "Parede de cristal rachada quebrável + VFX de estilhaço.", "Models/KharDun/prop_crystal_cluster"),
            S("labirinto_ancora_de_luz", "Labirinto do Abismo", "Âncora de Luz (save/cura, aura segura).", "Models/Props/checkpoint_disc_anu"),
            S("labirinto_fundo_ruinas", "Labirinto do Abismo", "Ruínas profundas de fundo (sem colisão, na névoa).", "Models/KharDun/prop_basalt_columns"),
            S("labirinto_primeiro_plano", "Labirinto do Abismo", "Rochas/algas de primeiro plano (sem colisão, DoF).", "Models/KharDun/prop_rock_cluster"),
            // Centro
            S("portao_de_luz_arco", "Portão de Luz", "Arco do Portão de Luz com 3 encaixes de chave.", "Models/KharDun/cave_entrance_arch_khardun"),
            S("portao_encaixe_chave", "Portão de Luz", "Encaixe de chave (3).", "Models/VaelMora/portao_encaixe_chave"),
            // Mobs
            S("mob_slime_acido_comum", "Labirinto do Abismo", "Slime Ácido Comum — modelo SLIMERAPIDO do Mayke (rig por script).", "Models/VaelMora/mob_slime_acido_comum"),
            S("mob_slime_espinho_cristal", "Labirinto do Abismo", "Slime Espinho-Cristal (preso no teto/parede) — modelo rangeslime do Mayke.", "Models/VaelMora/mob_slime_espinho_cristal"),
            S("mob_slime_divisor_meduso", "Labirinto do Abismo", "Slime Divisor / Meduso (elite) + mini — modelo monstrobrutoslime do Mayke.", "Models/VaelMora/mob_slime_divisor_meduso"),
            S("mob_criatura_fossa", "Labirinto do Abismo", "Criatura da Fossa (Fossa Baixa) — modelo MONSTRO1 do Mayke.", "Models/VaelMora/mob_criatura_fossa"),
            S("mob_slime_bruto", "Ruínas externas / rota do Abismo", "Slime Bruto — monstrobrutoslime do Mayke.", "Models/VaelMora/mob_slime_bruto"),
            S("mob_slime_atirador", "Ruínas externas / rota do Abismo", "Slime Atirador — rangeslime do Mayke.", "Models/VaelMora/mob_slime_atirador"),
            S("mob_slime_rapido", "Ruínas externas / rota do Abismo", "Slime Rápido — SLIMERAPIDO do Mayke.", "Models/VaelMora/mob_slime_rapido"),
            S("mob_guardiao_cristal_bosque", "Bosque de Vidro", "Guardião de Cristal errante — monstro43d do Mayke.", "Models/VaelMora/mob_guardiao_cristal_bosque"),
            S("mob_aracnideo_osseo", "Grande Caverna da Serpente", "Aracnídeo Ósseo da Caverna — modelo 3D rigado multi-LOD (Salto Ósseo + Teia Venenosa).", "Models/VaelMora/Mobs/mob_aracnideo_osseo"),
            S("mob_aracnideo_veneno", "Grande Caverna da Serpente", "Matriarca Abissal de Obsidiana — variante elite rigada multi-LOD (Erupção de Espinhos + Rajada de Ácido).", "Models/VaelMora/Mobs/mob_aracnideo_veneno"),
            S("mob_arvore_broto_de_vidro", "Bosque/Clareira", "Broto de Vidro (enxame rápido).", "Models/Fase2/monster_f2_general_carapaca"),
            S("mob_arvore_tronco_escudo", "Bosque/Clareira", "Tronco-Escudo (escudo frontal de galhos).", "Models/Fase2/monster_f2_guerreiro_arvore"),
            S("mob_arvore_flor_esporo", "Bosque/Clareira", "Flor-Esporo / Tecelã de Raiz.", "Models/Fase2/monster_f2_mago_arvore"),
            S("mob_drone_ordem_crepuscular", "Bosque de Vidro", "Drone de patrulha da Ordem Crepuscular.", "Models/Fase2/monster_f2_robo_sentinela"),
            S("mob_sentinela_elite_anu", "Ruínas Afundadas", "Elite opcional (marcador de caveira).", "Models/Fase2/monster_f2_colosso_dourado"),
            S("mob_sentinela_de_cristal", "Templo do Pêndulo", "Sentinela de Cristal (só no Passado).", "Models/Fase2/monster_f2_soldado_serpente"),
            // Party
            S("party_aurelia_solis", "Party", "Modelo DEDICADO da Aurelia Solis (nome canônico 'Aurelia' em todo texto). Placeholder atual: malha Legendary_01_AngelicaSolis (só a malha; nome nunca exibido).", "Models/Characters/Legendaries/Legendary_01_AngelicaSolis"),
            S("party_valerius_korr", "Party", "Valerius Korr.", "Models/Characters/Legendaries/Legendary_02_ValeriusKorr"),
            // Ícones 2D (Flow, nunca gerador de IA — fallbacks apontam para ícones reais existentes no repo)
            S(VaelMoraIds.AnelDimensionalItemId, "Itens", "Ícone 256×256 — Anel Dimensional (ressonante).", "Textures/UI/Items/relic_dimensional_ring", AssetSlotKind.Icone2D),
            S(VaelMoraIds.MemoriaIntactaAnuItemId, "Itens", "Ícone 256×256 — Memória Intacta de ANU.", "Textures/UI/Items/gem_diamante_t6", AssetSlotKind.Icone2D),
            S(VaelMoraIds.ChaveGiganteArvoreItemId, "Itens", "Ícone — Chave 1.", "Textures/UI/Items/gem_esmeralda_t5", AssetSlotKind.Icone2D),
            S(VaelMoraIds.ChaveSerpenteItemId, "Itens", "Ícone — Chave 2.", "Textures/UI/Items/gem_ametista_t5", AssetSlotKind.Icone2D),
            S(VaelMoraIds.ChaveSlimeItemId, "Itens", "Ícone — Chave 3.", "Textures/UI/Items/gem_safira_t5", AssetSlotKind.Icone2D),
            S(VaelMoraIds.NucleoCascaDeVidroItemId, "Itens", "Ícone — Núcleo de Casca de Vidro.", "Textures/UI/Items/gem_esmeralda_t6", AssetSlotKind.Icone2D),
            S(VaelMoraIds.EscamaTrifasicaItemId, "Itens", "Ícone — Escama Trifásica.", "Textures/UI/Items/gem_ametista_t6", AssetSlotKind.Icone2D),
            S(VaelMoraIds.AmostraPlasmaEstelarItemId, "Itens", "Ícone — Amostra de Plasma Estelar.", "Textures/UI/Items/eq_antimatter_orb", AssetSlotKind.Icone2D),
            S(VaelMoraIds.AmuletoCorrenteAbissalItemId, "Itens", "Ícone — Amuleto da Corrente Abissal.", "Textures/UI/Items/col_t3_amuleto_constelacao", AssetSlotKind.Icone2D),
            S(VaelMoraIds.CristalCianoItemId, "Itens", "Ícone — Cristal Ciano.", "Textures/UI/Items/ore_crystal", AssetSlotKind.Icone2D),
            // Áudio (drop-in automático em Resources/Audio/VaelMora/<id> ou Resources/Audio/Voices/<id>; fallback procedural)
            S("sfx_estalo_vacuo", "Templo do Pêndulo", "Estalo grave de vácuo da troca de tempo.", "Audio/VaelMora/sfx_estalo_vacuo", AssetSlotKind.Audio),
            S("sfx_bracada", "Labirinto do Abismo", "Braçada (substitui passos na água).", "Audio/VaelMora/sfx_bracada", AssetSlotKind.Audio),
            S("amb_subaquatico", "Labirinto do Abismo", "Ambiente subaquático.", "Audio/VaelMora/amb_subaquatico", AssetSlotKind.Audio),
            S("vo_slime_graves", "Abismo Submerso", "Graves profundos do Slime Cósmico.", "Audio/VaelMora/vo_slime_graves", AssetSlotKind.Audio),
            S("sfx_impact_deep", "Geral", "Impacto grave (Abismo / Bosses).", "Audio/VaelMora/sfx_impact_deep", AssetSlotKind.Audio),
            S("sfx_impact", "Geral", "Impacto seco de superfície / prismas.", "Audio/VaelMora/sfx_impact", AssetSlotKind.Audio),
            S("sfx_chime", "Geral", "Sino cristalino de conquista / chave / purificação.", "Audio/VaelMora/sfx_chime", AssetSlotKind.Audio),
            S("sfx_acid_hiss", "Geral", "Chiado de ácido corrosivo.", "Audio/VaelMora/sfx_acid_hiss", AssetSlotKind.Audio),
            S("sfx_ring_deny", "Templo do Pêndulo", "Pulso negado do Anel Dimensional.", "Audio/VaelMora/sfx_ring_deny", AssetSlotKind.Audio),
        };

        public static VaelMoraAssetSlot Get(string id) { foreach (var s in All) if (s.Id == id) return s; return null; }

        public static string ToMarkdown()
        {
            var sb = new StringBuilder();
            sb.AppendLine("# ASSET SLOTS — VAEL-MORA (3ª fase)");
            sb.AppendLine();
            sb.AppendLine("> Gerado de `Game/Assets/Scripts/Core/VaelMora/VaelMoraAssetSlots.cs` (fonte única). Para trocar um placeholder pela arte final,");
            sb.AppendLine("> solte o arquivo em `Game/Assets/Resources/<Drop-in>` (FBX/Prefab para modelos, PNG para ícones, WAV/OGG para áudio) com **exatamente esse nome**.");
            sb.AppendLine("> O jogo usa o drop-in automaticamente; sem ele, usa o placeholder da última coluna. Nada aqui foi feito com gerador de imagem de IA.");
            sb.AppendLine();
            sb.AppendLine("| # | Slot | Tipo | Zona | O que é esperado | Drop-in (Resources/…) | Placeholder atual |");
            sb.AppendLine("| :-- | :-- | :-- | :-- | :-- | :-- | :-- |");
            int i = 1;
            foreach (var s in All)
                sb.AppendLine($"| {i++} | `{s.Id}` | {s.Kind} | {s.Zone} | {s.ExpectedPt} | `{s.DropInResourcePath}` | {(s.Fallback == Procedural ? "procedural (gerado em código)" : "`" + s.Fallback + "`")} |");
            return sb.ToString();
        }
    }
}
