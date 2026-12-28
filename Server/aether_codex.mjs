// ==============================================================================
// CRÔNICAS DO ÉTER PARTIDO — Backend Node.js Codex (API REST)
// 25 Status Effects (9 Buffs + 16 Debuffs) | 23 Classes Arcanas (22 + arconte_eter) | 9 Lendários
// ==============================================================================

export const AETHER_STATUS_EFFECTS = {
  buffs: [
    { id: 'protect', name: 'Campo Físico', base: 'Protect', mechanics: 'Reduz dano físico recebido em 33%.', vfx3d: 'Placas âmbar-douradas metálicas pulsando nos ombros e tórax.', color: '#F5B841' },
    { id: 'shell', name: 'Campo Arcano', base: 'Shell', mechanics: 'Reduz dano mágico recebido em 33% e diminui chance de debuffs.', vfx3d: 'Runas prateadas e violeta orbitando a cintura com poeira estelar.', color: '#B58CFF' },
    { id: 'haste', name: 'Aceleração', base: 'Haste', mechanics: 'Velocidade de turno (CT) aumentada em +50%.', vfx3d: 'Linhas de vento dourado e faíscas cinéticas nos calcanhares e ombros.', color: '#FFD95A' },
    { id: 'regen', name: 'Nanoregeneração', base: 'Regen', mechanics: 'Recupera 10% do HP máximo no início de cada turno.', vfx3d: 'Micro-esporos luminosos verde-jade subindo da armadura.', color: '#2EE59D' },
    { id: 'reraise', name: 'Backup Vital', base: 'Reraise', mechanics: 'Ao cair a 0 HP, revive automaticamente no turno seguinte.', vfx3d: 'Chama branca estelar em formato de fênix sobre o ombro direito.', color: '#F0F8FF' },
    { id: 'reflect', name: 'Espelho de Fase', base: 'Reflect', mechanics: 'Rebate a próxima magia direcionada para o lado oposto.', vfx3d: 'Três escudos de cristal lapidado prismático girando ao redor.', color: '#7AE8FF' },
    { id: 'float', name: 'Antigravidade', base: 'Float', mechanics: 'Flutua 1m acima do piso; imune a ataques terrestres e terreno.', vfx3d: 'Pedregulhos e poeira levitando sob as botas com distorção de ar.', color: '#64D2FF' },
    { id: 'invisible', name: 'Camuflagem', base: 'Invisible', mechanics: 'Inimigos ignoram o alvo; próximo ataque dá dano dobrado.', vfx3d: 'Refração óptica estilo camaleão/vidro líquido quase transparente.', color: '#A8D5E5' },
    { id: 'faith', name: 'Super-Sintonia', base: 'Faith', mechanics: 'Força Sintonia para 100 (maximiza dano e cura mágica).', vfx3d: 'Olhos brilham em azul-celeste com anéis de constelações sobre a cabeça.', color: '#48BFFF' },
  ],
  debuffs: [
    { id: 'poison', name: 'Radiação', base: 'Poison', mechanics: 'Perde 12,5% do HP máximo ao fim de cada turno.', vfx3d: 'Névoa tóxica verde-ácido escorrendo do corpo com bolhas químicas.', color: '#7CFF3A' },
    { id: 'blind', name: 'Blefe Óptico', base: 'Blind', mechanics: 'Reduz precisão física em -50%.', vfx3d: 'Fumaça escura densa com cinzas cintilantes cobrindo os olhos.', color: '#3C3E4A' },
    { id: 'silence', name: 'Silenciador', base: 'Silence', mechanics: 'Impede uso de magias e habilidades vocais.', vfx3d: 'Faixas de selos rúnicos vermelhos travados em X diante do rosto.', color: '#E0485A' },
    { id: 'sleep', name: 'Hibernação', base: 'Sleep', mechanics: 'Perde turnos até o tempo acabar ou receber dano físico.', vfx3d: 'Corpo inclinado; esporos azuis soníferos em espiral sobre a cabeça.', color: '#5B84FF' },
    { id: 'immobilize', name: 'Âncora Gravitacional', base: 'Immobilize', mechanics: 'Zera movimento (não anda), mas ainda ataca e usa skills.', vfx3d: 'Pesos gravitacionais roxo-ferro prendendo as botas ao chão.', color: '#7F4CFF' },
    { id: 'disable', name: 'Travamento Motor', base: 'Disable', mechanics: 'Impede ações (ataques/skills), mas permite caminhar.', vfx3d: 'Filamentos de eletricidade estática laranja travando braços e mãos.', color: '#FF8A2B' },
    { id: 'slow', name: 'Desaceleração', base: 'Slow', mechanics: 'Velocidade de turno (CT) reduzida em -50%.', vfx3d: 'Lama temporal azul-escura escorrendo pelas pernas em câmera lenta.', color: '#284B8C' },
    { id: 'stop', name: 'Estase', base: 'Stop', mechanics: 'Congela totalmente a unidade (sem turno, ação, movimento ou esquiva).', vfx3d: 'Travado no frame exato em película de gelo temporal transparente.', color: '#9BE8FF' },
    { id: 'petrify', name: 'Cristalização', base: 'Petrify', mechanics: 'Transforma em estátua mineral inativa.', vfx3d: 'Malha 3D coberta por shader de quartzo cinza-azulado rachado.', color: '#7E8C9E' },
    { id: 'confuse', name: 'Curto-Circuito', base: 'Confuse', mechanics: 'Ataca aliados/inimigos aleatoriamente; cura com dano físico.', vfx3d: 'Faíscas desordenadas e estrelas de luz caótica girando tortas.', color: '#FFDC42' },
    { id: 'berserk', name: 'Fúria Neural', base: 'Berserk', mechanics: 'Perde controle, +50% PA, só ataque físico no inimigo mais próximo.', vfx3d: 'Vapor escaldante vermelho-sangue nos ombros com veias luminosas.', color: '#D92626' },
    { id: 'charm', name: 'Sedução Neural', base: 'Charm', mechanics: 'Luta pelo time oposto; cura ao sofrer dano físico.', vfx3d: 'Pétalas rosadas bioluminescentes orbitando a cabeça.', color: '#FF6EB4' },
    { id: 'doom', name: 'Sentença', base: 'Doom', mechanics: 'Contagem regressiva de 3 turnos; ao zerar, 0 HP.', vfx3d: 'Chama roxo-negra formando relógio de caveira com 3, 2, 1.', color: '#6D1B99' },
    { id: 'toad', name: 'Mutação', base: 'Toad', mechanics: 'Transforma em anfíbio bioluminescente (dano mínimo, sem skills).', vfx3d: 'Substituição por sapo-cristal pós-apocalíptico saltitante.', color: '#52D66A' },
    { id: 'undead', name: 'Necro-Vírus', base: 'Undead', mechanics: 'Curas causam dano; pode voltar à vida sozinho.', vfx3d: 'Pele/armadura desaturada com esporos cinzentos e olhos roxo pálido.', color: '#8B7AA8' },
    { id: 'atheist', name: 'Corte de Sinal', base: 'Atheist', mechanics: 'Força Sintonia para 0 (imune a toda magia).', vfx3d: 'Poeira de ferro cinzenta em aura opaca que apaga brilho mágico.', color: '#6E737D' },
  ],
};

export const ARCANA_CLASSES = [
  { id: 'sucateiro', name: 'Sucateiro', baseJob: 'Squire', arcanaNumber: 0, arcana: 'O Louco', commandSet: 'Sobrevivência', prereqs: [] },
  { id: 'bio_alquimista', name: 'Bio-Alquimista', baseJob: 'Chemist', arcanaNumber: 1, arcana: 'O Mago', commandSet: 'Bio-Insumos', prereqs: [] },
  { id: 'vanguarda', name: 'Vanguarda', baseJob: 'Knight', arcanaNumber: 4, arcana: 'O Imperador', commandSet: 'Sabotagem Tática', prereqs: [{ id: 'sucateiro', level: 2 }] },
  { id: 'atirador_fotons', name: 'Atirador de Fótons', baseJob: 'Archer', arcanaNumber: 16, arcana: 'A Torre', commandSet: 'Mira Calibrada', prereqs: [{ id: 'sucateiro', level: 2 }] },
  { id: 'cibermonge', name: 'Cibermonge', baseJob: 'Monk', arcanaNumber: 8, arcana: 'A Força', commandSet: 'Artes Cinéticas', prereqs: [{ id: 'vanguarda', level: 3 }] },
  { id: 'saqueador', name: 'Saqueador', baseJob: 'Thief', arcanaNumber: 12, arcana: 'O Enforcado', commandSet: 'Extração', prereqs: [{ id: 'atirador_fotons', level: 3 }] },
  { id: 'luminar', name: 'Luminar', baseJob: 'White Mage', arcanaNumber: 2, arcana: 'A Sacerdotisa', commandSet: 'Luz Estelar', prereqs: [{ id: 'bio_alquimista', level: 2 }] },
  { id: 'arcanista_plasma', name: 'Arcanista de Plasma', baseJob: 'Black Mage', arcanaNumber: 15, arcana: 'O Diabo', commandSet: 'Fissão Elemental', prereqs: [{ id: 'bio_alquimista', level: 2 }] },
  { id: 'psionico', name: 'Psiônico', baseJob: 'Mystic', arcanaNumber: 9, arcana: 'O Eremita', commandSet: 'Artes Psiônicas', prereqs: [{ id: 'luminar', level: 3 }] },
  { id: 'cronomante_estelar', name: 'Cronomante Estelar', baseJob: 'Time Mage', arcanaNumber: 10, arcana: 'A Roda da Fortuna', commandSet: 'Astro-Cronomancia', prereqs: [{ id: 'arcanista_plasma', level: 3 }] },
  { id: 'terraformador', name: 'Terraformador', baseJob: 'Geomancer', arcanaNumber: 3, arcana: 'A Imperatriz', commandSet: 'Ressonância Ambiental', prereqs: [{ id: 'cibermonge', level: 4 }] },
  { id: 'lancador_orbital', name: 'Lançador Orbital', baseJob: 'Dragoon', arcanaNumber: 7, arcana: 'O Carro', commandSet: 'Salto Orbital', prereqs: [{ id: 'saqueador', level: 4 }] },
  { id: 'emissario', name: 'Emissário', baseJob: 'Orator', arcanaNumber: 5, arcana: 'O Hierofante', commandSet: 'Frequência Neural', prereqs: [{ id: 'psionico', level: 3 }] },
  { id: 'invocador_cosmico', name: 'Invocador Cósmico', baseJob: 'Summoner', arcanaNumber: 19, arcana: 'O Sol', commandSet: 'Projeção Astral', prereqs: [{ id: 'cronomante_estelar', level: 3 }] },
  { id: 'ronin_cristal', name: 'Ronin de Cristal', baseJob: 'Samurai', arcanaNumber: 11, arcana: 'A Justiça', commandSet: 'Descarga de Lâmina (Iaido)', prereqs: [{ id: 'vanguarda', level: 4 }, { id: 'cibermonge', level: 5 }, { id: 'lancador_orbital', level: 2 }] },
  { id: 'espectro_fase', name: 'Espectro de Fase', baseJob: 'Ninja', arcanaNumber: 18, arcana: 'A Lua', commandSet: 'Arremesso Tático (Throw)', prereqs: [{ id: 'atirador_fotons', level: 4 }, { id: 'saqueador', level: 5 }, { id: 'terraformador', level: 2 }] },
  { id: 'oraculo_quantico', name: 'Oráculo Quântico', baseJob: 'Arithmetician', arcanaNumber: 14, arcana: 'A Temperança', commandSet: 'Algoritmo Arcano', prereqs: [{ id: 'luminar', level: 5 }, { id: 'arcanista_plasma', level: 5 }, { id: 'cronomante_estelar', level: 4 }, { id: 'psionico', level: 4 }] },
  { id: 'sintetizador', name: 'Sintetizador', baseJob: 'Bard', arcanaNumber: 6, arcana: 'Os Enamorados', commandSet: 'Frequência Harmônica', prereqs: [{ id: 'invocador_cosmico', level: 5 }, { id: 'emissario', level: 5 }] },
  { id: 'tecela_neon', name: 'Tecelã de Néon', baseJob: 'Dancer', arcanaNumber: 17, arcana: 'A Estrela', commandSet: 'Dissonância Cinética', prereqs: [{ id: 'terraformador', level: 5 }, { id: 'lancador_orbital', level: 5 }] },
  { id: 'holografico', name: 'Holográfico', baseJob: 'Mime', arcanaNumber: 20, arcana: 'O Julgamento', commandSet: 'Espelhamento (Mimic)', prereqs: [{ id: 'sucateiro', level: 8 }, { id: 'bio_alquimista', level: 8 }, { id: 'terraformador', level: 5 }, { id: 'lancador_orbital', level: 5 }, { id: 'emissario', level: 5 }, { id: 'invocador_cosmico', level: 5 }] },
  { id: 'cavaleiro_vazio', name: 'Cavaleiro do Vazio', baseJob: 'Dark Knight', arcanaNumber: 13, arcana: 'A Morte', commandSet: 'Entropia', requiredCrystallizedKills: 20, prereqs: [{ id: 'vanguarda', level: 8 }, { id: 'arcanista_plasma', level: 8 }, { id: 'terraformador', level: 8 }, { id: 'lancador_orbital', level: 8 }, { id: 'ronin_cristal', level: 8 }, { id: 'espectro_fase', level: 8 }] },
  { id: 'nucleo_primordial', name: 'Núcleo Primordial', baseJob: 'Onion Knight', arcanaNumber: 21, arcana: 'O Mundo', commandSet: 'Plenitude Cósmica', prereqs: [{ id: 'sucateiro', level: 6 }, { id: 'bio_alquimista', level: 6 }] },
  { id: 'arconte_eter', name: 'Arconte do Éter', baseJob: 'Void Chronomancer', arcanaNumber: 22, arcana: 'O Éter', commandSet: 'Soberania Etérea', secretPlanetId: 'planet_secret_aether', prereqs: [] },
];

export const LEGENDARY_ARCHETYPES = [
  { id: 'paladina_solar', name: 'Paladina Solar', base: 'Agrias — Holy Knight', commandSet: 'Lâmina Solar' },
  { id: 'grao_arquiteto_lamina', name: 'Grão-Arquiteto da Lâmina', base: 'Orlandeau — Sword Saint', commandSet: 'Arte Suprema da Lâmina' },
  { id: 'engenheiro_balistico', name: 'Engenheiro Balístico', base: 'Mustadio — Machinist', commandSet: 'Tiro Cirúrgico' },
  { id: 'inquisidor_psionico', name: 'Inquisidor Psiônico', base: 'Beowulf — Templar', commandSet: 'Lâmina Neural' },
  { id: 'hibrida_draconica', name: 'Híbrida Dracônica', base: 'Reis — Dragonkin', commandSet: 'Sopro Cósmico' },
  { id: 'quebradora_sistemas', name: 'Quebradora de Sistemas', base: 'Meliadoul — Divine Knight', commandSet: 'Corte Desmontador' },
  { id: 'mercenario_dimensional', name: 'Mercenário Dimensional', base: 'Cloud — Soldier', commandSet: 'Overdrive (Limit)' },
  { id: 'gemeos_anomalia', name: 'Gêmeos da Anomalia', base: 'Rapha & Marach — Skyseer & Netherseer', commandSet: 'Tempestades da Anomalia' },
  { id: 'corsario_estelar', name: 'Corsário Estelar', base: 'Balthier — Sky Pirate', commandSet: 'Pirataria Espacial' },
];

export * from './story_codex.mjs';
