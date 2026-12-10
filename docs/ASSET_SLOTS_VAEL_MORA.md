# ASSET SLOTS — VAEL-MORA (3ª fase)

> Gerado de `Game/Assets/Scripts/Core/VaelMora/VaelMoraAssetSlots.cs` (fonte única). Para trocar um placeholder pela arte final,
> solte o arquivo em `Game/Assets/Resources/<Drop-in>` (FBX/Prefab para modelos, PNG para ícones, WAV/OGG para áudio) com **exatamente esse nome**.
> O jogo usa o drop-in automaticamente; sem ele, usa o placeholder da última coluna. Nada aqui foi feito com gerador de imagem de IA.

| # | Slot | Tipo | Zona | O que é esperado | Drop-in (Resources/…) | Placeholder atual |
| :-- | :-- | :-- | :-- | :-- | :-- | :-- |
| 1 | `env_terreno_vaelmora` | Modelo3D | Mapa | Terreno 500×500 m (cunhas de terra entre os 4 braços do rio, canais rebaixados). | `Models/VaelMora/env_terreno_vaelmora` | procedural (gerado em código) |
| 2 | `env_rio_acido` | Material | Mapa | Superfície do rio de ácido vivo (verde luminoso, vapor). | `Models/VaelMora/env_rio_acido` | procedural (gerado em código) |
| 3 | `env_ponte_principal` | Modelo3D | Mapa | Ponte de pedra ANU (uma das 4 pontes até a ilha central), ~34 m. | `Models/VaelMora/env_ponte_principal` | procedural (gerado em código) |
| 4 | `nave_exploracao_pousada` | Modelo3D | Margem dos Destroços | Nave de Exploração pousada com rampa. | `Models/VaelMora/nave_exploracao_pousada` | `Models/KharDun/crashed_ship_anu` |
| 5 | `scanner_outpost` | Modelo3D | Margem dos Destroços | Scanner Outpost (posto de telemetria com antena/holo). | `Models/VaelMora/scanner_outpost` | `Models/Stage01Props/prop_cyberpunk_platform` |
| 6 | `cristal_ciano_nodulo` | Modelo3D | Margem dos Destroços | Nódulo de cristal ciano coletável. | `Models/VaelMora/cristal_ciano_nodulo` | `Models/KharDun/prop_crystal_cluster` |
| 7 | `ponto_descanso` | Modelo3D | Margem dos Destroços | Ponto de descanso/ajuste de equipamento. | `Models/VaelMora/ponto_descanso` | `Models/KharDun/camp_shelter_khardun` |
| 8 | `arvore_vidro_a` | Modelo3D | Bosque de Vidro | Árvore de vidro translúcido — variação A. | `Models/VaelMora/arvore_vidro_a` | `Models/Props/tree` |
| 9 | `arvore_vidro_b` | Modelo3D | Bosque de Vidro | Árvore de vidro translúcido — variação B. | `Models/VaelMora/arvore_vidro_b` | `Models/Stage01Props/prop_tree_ancient_dead` |
| 10 | `trilha_raizes_elevada` | Modelo3D | Bosque de Vidro | Trilha elevada de raízes (flanqueamento). | `Models/VaelMora/trilha_raizes_elevada` | procedural (gerado em código) |
| 11 | `drone_engolido_pelo_vidro` | Modelo3D | Bosque de Vidro | Drone antigo da Ordem Crepuscular partido por uma árvore que cresceu através dele. | `Models/VaelMora/drone_engolido_pelo_vidro` | `Models/Props/collector_concept_02_hover_drone` |
| 12 | `bau_reliquia` | Modelo3D | Geral | Baú de relíquia (Bosque, Ruínas, Estátua, Labirinto). | `Models/VaelMora/bau_reliquia` | `Models/KharDun/treasure_chest_anu` |
| 13 | `tronco_rachado` | Modelo3D | Bosque de Vidro | Tronco rachado que esconde baú. | `Models/VaelMora/tronco_rachado` | `Models/Stage01Props/prop_tree_ancient_dead` |
| 14 | `pilar_anu_quebrado` | Modelo3D | Ruínas Afundadas | Pilar quebrado de ANU. | `Models/VaelMora/pilar_anu_quebrado` | `Models/KharDun/prop_basalt_columns` |
| 15 | `bloco_caido_cobertura` | Modelo3D | Ruínas Afundadas | Bloco caído que vira cobertura. | `Models/VaelMora/bloco_caido_cobertura` | `Models/KharDun/prop_cliff_ledge_block` |
| 16 | `pedestal_prisma_secundario` | Modelo3D | Ruínas Afundadas | Pedestal de Prisma Secundário (3 prismas giratórios). | `Models/VaelMora/pedestal_prisma_secundario` | `Models/KharDun/prop_crystal_pedestal` |
| 17 | `inscricao_ruinas` | Modelo3D | Ruínas Afundadas | Placa/inscrição legível (3 unidades; dicas do Tribunal). | `Models/VaelMora/inscricao_ruinas` | `Models/KharDun/floor_inscription_tablet` |
| 18 | `templo_salao_octogonal` | Modelo3D | Templo do Pêndulo | Salão Octogonal modular (paredes, pórtico, ala leste). | `Models/VaelMora/templo_salao_octogonal` | procedural (gerado em código) |
| 19 | `templo_teto_marmore` | Modelo3D | Templo do Pêndulo | Teto de mármore intacto (Passado) / escombros (Presente). | `Models/VaelMora/templo_teto_marmore` | procedural (gerado em código) |
| 20 | `templo_ponte_intacta` | Modelo3D | Templo do Pêndulo | Ponte de mármore inteira (Passado). | `Models/VaelMora/templo_ponte_intacta` | procedural (gerado em código) |
| 21 | `templo_ponte_quebrada` | Modelo3D | Templo do Pêndulo | Ponte quebrada com vão (Presente). | `Models/VaelMora/templo_ponte_quebrada` | procedural (gerado em código) |
| 22 | `templo_pedestal_prisma` | Modelo3D | Templo do Pêndulo | 4 pedestais de prisma. | `Models/VaelMora/templo_pedestal_prisma` | `Models/KharDun/prop_crystal_pedestal` |
| 23 | `templo_corrente_pesada` | Modelo3D | Templo do Pêndulo | Corrente Pesada de contenção (Trava 1). | `Models/VaelMora/templo_corrente_pesada` | procedural (gerado em código) |
| 24 | `templo_redoma_energetica` | Modelo3D | Templo do Pêndulo | Redoma Energética do núcleo. | `Models/VaelMora/templo_redoma_energetica` | procedural (gerado em código) |
| 25 | `templo_nucleo_pendulo` | Modelo3D | Templo do Pêndulo | Núcleo do Pêndulo (orbitando). | `Models/VaelMora/templo_nucleo_pendulo` | `Models/Crystals/cristal_destino_02` |
| 26 | `estatua_sabio_anu` | Modelo3D | Templo do Pêndulo | Estátua do sábio de ANU (em pé no Passado / caída-rampa no Presente). | `Models/VaelMora/estatua_sabio_anu` | procedural (gerado em código) |
| 27 | `boss_gigante_arvore` | Modelo3D | Clareira Ancestral | Boss 1 — Árvore Ancestral (galhos de vidro, casca pesada, cerne que abre). Modelo do Mayke pendente; placeholder procedural em pé (o prop antigo deitava). | `Models/VaelMora/boss_gigante_arvore` | procedural (gerado em código) |
| 28 | `ponte_colossal_raizes` | Modelo3D | Clareira Ancestral | Ponte colossal de raízes sobre a ravina. | `Models/VaelMora/ponte_colossal_raizes` | procedural (gerado em código) |
| 29 | `bolsa_acido_raizes` | Modelo3D | Clareira Ancestral | Bolsão de ácido corroendo raízes (3). | `Models/VaelMora/bolsa_acido_raizes` | procedural (gerado em código) |
| 30 | `veios_cristal_solo` | Modelo3D | Clareira Ancestral | Veios verdes no solo apontando para os focos ácidos. | `Models/VaelMora/veios_cristal_solo` | procedural (gerado em código) |
| 31 | `boss_serpente_corpo` | Modelo3D | Covil da Serpente | Serpente de 3 Cabeças — CORPO enrolado no penhasco/pilar do canto NE (escala Shadow of the Colossus). O modelo atual do Mayke tem o corpo bugado. | `Models/VaelMora/boss_serpente_corpo` | procedural (gerado em código) |
| 32 | `boss_serpente_cabeca_passado` | Modelo3D | Covil da Serpente | Cabeça do Passado (melancólica). | `Models/VaelMora/boss_serpente_cabeca_passado` | procedural (gerado em código) |
| 33 | `boss_serpente_cabeca_presente` | Modelo3D | Covil da Serpente | Cabeça do Presente (cínica). | `Models/VaelMora/boss_serpente_cabeca_presente` | procedural (gerado em código) |
| 34 | `boss_serpente_cabeca_futuro` | Modelo3D | Covil da Serpente | Cabeça do Futuro (calma e cortante). | `Models/VaelMora/boss_serpente_cabeca_futuro` | procedural (gerado em código) |
| 35 | `covil_penhasco_pilar` | Modelo3D | Covil da Serpente | Penhasco/pilar gigante onde o corpo se enrola. | `Models/VaelMora/covil_penhasco_pilar` | procedural (gerado em código) |
| 36 | `covil_altar_tres_niveis` | Modelo3D | Covil da Serpente | Altar de julgamento em três níveis. | `Models/VaelMora/covil_altar_tres_niveis` | procedural (gerado em código) |
| 37 | `covil_muralha_gravada` | Modelo3D | Covil da Serpente | Muralhas gravadas com a história de ANU. | `Models/VaelMora/covil_muralha_gravada` | `Models/KharDun/floor_inscription_tablet` |
| 38 | `covil_ossos_antigos` | Modelo3D | Covil da Serpente | Ossos antigos no caminho silencioso. | `Models/VaelMora/covil_ossos_antigos` | procedural (gerado em código) |
| 39 | `boss_slime_cosmico` | Modelo3D | Abismo Submerso | Boss 3 — Slime Cósmico (verde-neon ↔ nebulosa violeta, espinhos de cristal internos). | `Models/VaelMora/boss_slime_cosmico` | procedural (gerado em código) |
| 40 | `arena_nicho_arco` | Modelo3D | Arena do Boss Final | Nicho com arco de pedra escura e filetes de bronze + pedestal (36 no anel, r 40 m, 11,25 m de altura). | `Models/VaelMora/arena_nicho_arco` | procedural (gerado em código) |
| 41 | `arena_passagem_arco` | Modelo3D | Arena do Boss Final | Mesmo arco, aberto: passagem sul (entrada selada pela barreira). | `Models/VaelMora/arena_passagem_arco` | procedural (gerado em código) |
| 42 | `arena_cristal` | Modelo3D | Arena do Boss Final | Cristal lilás/azul sobre rocha escura (um por nicho, ~5 m; endereçável para os feixes). | `Models/VaelMora/arena_cristal` | procedural (gerado em código) |
| 43 | `arena_pilar_cristal` | Modelo3D | Arena do Boss Final | Pilar de cobertura: pedestal torneado + cristal 1,5× (6 no anel de 20 m). | `Models/VaelMora/arena_pilar_cristal` | procedural (gerado em código) |
| 44 | `arena_piso_circulo` | Modelo3D | Arena do Boss Final | Piso r 41 m em lajes; mandala r 11 m (floor_circle) e 8 anéis de bronze/runas separados (ArenaRing_0..7). | `Models/VaelMora/arena_piso_circulo` | procedural (gerado em código) |
| 45 | `arena_ceu_cosmico` | Modelo3D | Arena do Boss Final | Céu cósmico aberto (sky_ceiling) em domo distante, sem teto; gira devagar. | `Models/VaelMora/arena_ceu_cosmico` | procedural (gerado em código) |
| 46 | `arena_raios_luz` | Modelo3D | Arena do Boss Final | Raios de luz do cosmos (cone central sobre a mandala + 6 feixes), aditivo. | `Models/VaelMora/arena_raios_luz` | procedural (gerado em código) |
| 47 | `arena_vestibulo` | Modelo3D | Arena do Boss Final | Piso do vestíbulo com o círculo de retorno (checkpoint fora da câmara). | `Models/VaelMora/arena_vestibulo` | procedural (gerado em código) |
| 48 | `abismo_cristal_ressonante` | Modelo3D | Abismo Submerso | Cristal ressonante instável (4 nas bordas da câmara). | `Models/VaelMora/abismo_cristal_ressonante` | `Models/KharDun/prop_crystal_cluster` |
| 49 | `abismo_bolha_pressao` | Modelo3D | Abismo Submerso | Bolha de pressão translúcida. | `Models/VaelMora/abismo_bolha_pressao` | procedural (gerado em código) |
| 50 | `labirinto_modulo_rocha_4x4` | Modelo3D | Labirinto do Abismo | Módulo de rocha 4×4 m (plano médio, colisor de caixa liso). | `Models/VaelMora/labirinto_modulo_rocha_4x4` | procedural (gerado em código) |
| 51 | `labirinto_arco_anu` | Modelo3D | Labirinto do Abismo | Arco de ruína de ANU (cobertura contra estilhaços). | `Models/VaelMora/labirinto_arco_anu` | `Models/KharDun/prop_mine_support_arch` |
| 52 | `labirinto_parede_cristal` | Modelo3D | Labirinto do Abismo | Parede de cristal rachada quebrável + VFX de estilhaço. | `Models/VaelMora/labirinto_parede_cristal` | `Models/KharDun/prop_crystal_cluster` |
| 53 | `labirinto_ancora_de_luz` | Modelo3D | Labirinto do Abismo | Âncora de Luz (save/cura, aura segura). | `Models/VaelMora/labirinto_ancora_de_luz` | `Models/Props/checkpoint_disc_anu` |
| 54 | `labirinto_fundo_ruinas` | Modelo3D | Labirinto do Abismo | Ruínas profundas de fundo (sem colisão, na névoa). | `Models/VaelMora/labirinto_fundo_ruinas` | `Models/KharDun/prop_basalt_columns` |
| 55 | `labirinto_primeiro_plano` | Modelo3D | Labirinto do Abismo | Rochas/algas de primeiro plano (sem colisão, DoF). | `Models/VaelMora/labirinto_primeiro_plano` | `Models/KharDun/prop_rock_cluster` |
| 56 | `portao_de_luz_arco` | Modelo3D | Portão de Luz | Arco do Portão de Luz com 3 encaixes de chave. | `Models/VaelMora/portao_de_luz_arco` | `Models/KharDun/cave_entrance_arch_khardun` |
| 57 | `portao_encaixe_chave` | Modelo3D | Portão de Luz | Encaixe de chave (3). | `Models/VaelMora/portao_encaixe_chave` | procedural (gerado em código) |
| 58 | `mob_slime_acido_comum` | Modelo3D | Labirinto do Abismo | Slime Ácido Comum — modelo SLIMERAPIDO do Mayke (rig por script). | `Models/VaelMora/mob_slime_acido_comum` | procedural (gerado em código) |
| 59 | `mob_slime_espinho_cristal` | Modelo3D | Labirinto do Abismo | Slime Espinho-Cristal (preso no teto/parede) — modelo rangeslime do Mayke. | `Models/VaelMora/mob_slime_espinho_cristal` | procedural (gerado em código) |
| 60 | `mob_slime_divisor_meduso` | Modelo3D | Labirinto do Abismo | Slime Divisor / Meduso (elite) + mini — modelo monstrobrutoslime do Mayke. | `Models/VaelMora/mob_slime_divisor_meduso` | procedural (gerado em código) |
| 61 | `mob_criatura_fossa` | Modelo3D | Labirinto do Abismo | Criatura da Fossa (Fossa Baixa) — modelo MONSTRO1 do Mayke. | `Models/VaelMora/mob_criatura_fossa` | procedural (gerado em código) |
| 62 | `mob_slime_bruto` | Modelo3D | Ruínas externas / rota do Abismo | Slime Bruto — monstrobrutoslime do Mayke. | `Models/VaelMora/mob_slime_bruto` | procedural (gerado em código) |
| 63 | `mob_slime_atirador` | Modelo3D | Ruínas externas / rota do Abismo | Slime Atirador — rangeslime do Mayke. | `Models/VaelMora/mob_slime_atirador` | procedural (gerado em código) |
| 64 | `mob_slime_rapido` | Modelo3D | Ruínas externas / rota do Abismo | Slime Rápido — SLIMERAPIDO do Mayke. | `Models/VaelMora/mob_slime_rapido` | procedural (gerado em código) |
| 65 | `mob_guardiao_cristal_bosque` | Modelo3D | Bosque de Vidro | Guardião de Cristal errante — monstro43d do Mayke. | `Models/VaelMora/mob_guardiao_cristal_bosque` | procedural (gerado em código) |
| 66 | `mob_arvore_broto_de_vidro` | Modelo3D | Bosque/Clareira | Broto de Vidro (enxame). | `Models/VaelMora/mob_arvore_broto_de_vidro` | procedural (gerado em código) |
| 67 | `mob_arvore_tronco_escudo` | Modelo3D | Bosque/Clareira | Tronco-Escudo (escudo frontal de galhos). | `Models/VaelMora/mob_arvore_tronco_escudo` | `Models/Props/tree` |
| 68 | `mob_arvore_flor_esporo` | Modelo3D | Bosque/Clareira | Flor-Esporo / Tecelã de Raiz. | `Models/VaelMora/mob_arvore_flor_esporo` | `Models/Stage01Props/prop_flower_alien_01` |
| 69 | `mob_drone_ordem_crepuscular` | Modelo3D | Bosque de Vidro | Drone de patrulha da Ordem Crepuscular. | `Models/VaelMora/mob_drone_ordem_crepuscular` | `Models/Props/collector_concept_02_hover_drone` |
| 70 | `mob_sentinela_elite_anu` | Modelo3D | Ruínas Afundadas | Elite opcional (marcador de caveira). | `Models/VaelMora/mob_sentinela_elite_anu` | `Models/Monsters/monster_abyssal_paladin` |
| 71 | `mob_sentinela_de_cristal` | Modelo3D | Templo do Pêndulo | Sentinela de Cristal (só no Passado). | `Models/VaelMora/mob_sentinela_de_cristal` | `Models/Monsters/monster_anu_titan` |
| 72 | `party_aurelia_solis` | Modelo3D | Party | Modelo DEDICADO da Aurelia Solis (nome canônico 'Aurelia' em todo texto). Placeholder atual: malha Legendary_01_AngelicaSolis (só a malha; nome nunca exibido). | `Models/VaelMora/party_aurelia_solis` | `Models/Characters/Legendaries/Legendary_01_AngelicaSolis` |
| 73 | `party_valerius_korr` | Modelo3D | Party | Valerius Korr. | `Models/VaelMora/party_valerius_korr` | `Models/Characters/Legendaries/Legendary_02_ValeriusKorr` |
| 74 | `key_anel_dimensional` | Icone2D | Itens | Ícone 256×256 — Anel Dimensional (ressonante). | `Textures/UI/Items/key_anel_dimensional` | `Textures/UI/Items/relic_dimensional_ring` |
| 75 | `key_memoria_intacta_anu` | Icone2D | Itens | Ícone 256×256 — Memória Intacta de ANU. | `Textures/UI/Items/key_memoria_intacta_anu` | `Textures/UI/Items/gem_diamante_t6` |
| 76 | `key_vaelmora_chave_1_arvore` | Icone2D | Itens | Ícone — Chave 1. | `Textures/UI/Items/key_vaelmora_chave_1_arvore` | `Textures/UI/Items/gem_esmeralda_t5` |
| 77 | `key_vaelmora_chave_2_serpente` | Icone2D | Itens | Ícone — Chave 2. | `Textures/UI/Items/key_vaelmora_chave_2_serpente` | `Textures/UI/Items/gem_ametista_t5` |
| 78 | `key_vaelmora_chave_3_slime` | Icone2D | Itens | Ícone — Chave 3. | `Textures/UI/Items/key_vaelmora_chave_3_slime` | `Textures/UI/Items/gem_safira_t5` |
| 79 | `drop_nucleo_casca_vidro` | Icone2D | Itens | Ícone — Núcleo de Casca de Vidro. | `Textures/UI/Items/drop_nucleo_casca_vidro` | `Textures/UI/Items/gem_esmeralda_t6` |
| 80 | `drop_escama_trifasica` | Icone2D | Itens | Ícone — Escama Trifásica. | `Textures/UI/Items/drop_escama_trifasica` | `Textures/UI/Items/gem_ametista_t6` |
| 81 | `drop_amostra_plasma_estelar` | Icone2D | Itens | Ícone — Amostra de Plasma Estelar. | `Textures/UI/Items/drop_amostra_plasma_estelar` | `Textures/UI/Items/eq_antimatter_orb` |
| 82 | `amu_vaelmora_corrente_abissal` | Icone2D | Itens | Ícone — Amuleto da Corrente Abissal. | `Textures/UI/Items/amu_vaelmora_corrente_abissal` | `Textures/UI/Items/col_t3_amuleto_constelacao` |
| 83 | `ore_cristal_ciano_vaelmora` | Icone2D | Itens | Ícone — Cristal Ciano. | `Textures/UI/Items/ore_cristal_ciano_vaelmora` | `Textures/UI/Items/ore_crystal` |
| 84 | `sfx_estalo_vacuo` | Audio | Templo do Pêndulo | Estalo grave de vácuo da troca de tempo. | `Audio/VaelMora/sfx_estalo_vacuo` | procedural (gerado em código) |
| 85 | `sfx_bracada` | Audio | Labirinto do Abismo | Braçada (substitui passos na água). | `Audio/VaelMora/sfx_bracada` | procedural (gerado em código) |
| 86 | `amb_subaquatico` | Audio | Labirinto do Abismo | Ambiente subaquático. | `Audio/VaelMora/amb_subaquatico` | procedural (gerado em código) |
| 87 | `vo_slime_graves` | Audio | Abismo Submerso | Graves profundos do Slime Cósmico. | `Audio/VaelMora/vo_slime_graves` | procedural (gerado em código) |
| 88 | `sfx_impact_deep` | Audio | Geral | Impacto grave (Abismo / Bosses). | `Audio/VaelMora/sfx_impact_deep` | procedural (gerado em código) |
| 89 | `sfx_impact` | Audio | Geral | Impacto seco de superfície / prismas. | `Audio/VaelMora/sfx_impact` | procedural (gerado em código) |
| 90 | `sfx_chime` | Audio | Geral | Sino cristalino de conquista / chave / purificação. | `Audio/VaelMora/sfx_chime` | procedural (gerado em código) |
| 91 | `sfx_acid_hiss` | Audio | Geral | Chiado de ácido corrosivo. | `Audio/VaelMora/sfx_acid_hiss` | procedural (gerado em código) |
| 92 | `sfx_ring_deny` | Audio | Templo do Pêndulo | Pulso negado do Anel Dimensional. | `Audio/VaelMora/sfx_ring_deny` | procedural (gerado em código) |
