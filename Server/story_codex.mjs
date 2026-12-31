// ==============================================================================
// CRÔNICAS DE ANU — Codex Completo de História, Quests, Diárias, Cosmos & Fases
// Single Source of Truth espelhando CODEX_OFICIAL_PLANET_DISCOVER.md e Core C#
// ==============================================================================

export const PLANET_ID_ALIASES = {
  planet_terra_verde: { spaceId: 'planet_terra_verde', canonicalSpaceId: 'planet_terra_verde', fourLayerId: 'planet_01_terra_nova', phaseId: 'planet_terra_nova', discId: 'disc_01_terra_nova_citadel', chapterIndex: 0, isCanonical: true, isSpaceAnchorAlias: false, isFourLayerAlias: false },
  planet_khardun: { spaceId: 'planet_khardun', canonicalSpaceId: 'planet_khardun', fourLayerId: 'planet_02_aetherion', phaseId: 'planet_khar_dun', discId: 'disc_05_khardun_cenario_a', chapterIndex: 1, isCanonical: true, isSpaceAnchorAlias: false, isFourLayerAlias: false },
  planet_oceania: { spaceId: 'planet_oceania', canonicalSpaceId: 'planet_oceania', fourLayerId: 'planet_04_oceania', phaseId: 'planet_vael_mora', discId: 'disc_09_vael_mora_observatory', chapterIndex: 2, isCanonical: true, isSpaceAnchorAlias: false, isFourLayerAlias: false },
  planet_ferrum: { spaceId: 'planet_ferrum', canonicalSpaceId: 'planet_ferrum', fourLayerId: 'planet_03_pyros_iv', phaseId: 'planet_ferrum_ix', discId: 'disc_11_ferrum_ix_refinery', chapterIndex: 3, isCanonical: true, isSpaceAnchorAlias: false, isFourLayerAlias: false },
  planet_cristal: { spaceId: 'planet_cristal', canonicalSpaceId: 'planet_cristal', fourLayerId: 'planet_02_aetherion', fourLayerCanonicalKey: 'planet_khardun', phaseId: 'planet_no_zero', discId: 'disc_12_no_zero_metronome', chapterIndex: 4, isCanonical: true, isSpaceAnchorAlias: false, isFourLayerAlias: true },
  planet_duna: { spaceId: 'planet_duna', canonicalSpaceId: 'planet_duna', fourLayerId: 'planet_05_kharak_duna', phaseId: 'planet_miragem_vidro', discId: 'disc_13_miragem_cloister', chapterIndex: 5, isCanonical: true, isSpaceAnchorAlias: false, isFourLayerAlias: false },
  planet_vyr: { spaceId: 'planet_vyr', canonicalSpaceId: 'planet_vyr', fourLayerId: 'planet_06_veridia_flora', phaseId: 'planet_selva_vyr', discId: 'disc_14_selva_vyr_spores', chapterIndex: 6, isCanonical: true, isSpaceAnchorAlias: false, isFourLayerAlias: false },
  planet_fenda: { spaceId: 'planet_fenda', canonicalSpaceId: 'planet_fenda', fourLayerId: 'planet_07_glacius_selene', phaseId: 'planet_fenda_destrocos', discId: 'disc_15_fenda_destrocos_hub', chapterIndex: 7, isCanonical: true, isSpaceAnchorAlias: false, isFourLayerAlias: false },
  planet_eclipse: { spaceId: 'planet_eclipse', canonicalSpaceId: 'planet_eclipse', fourLayerId: 'planet_08_nyx_noxian', phaseId: 'planet_eclipse_perpetuo', discId: 'disc_16_eclipse_sanctuary', chapterIndex: 8, isCanonical: true, isSpaceAnchorAlias: false, isFourLayerAlias: false },
  planet_mar_nevoa: { spaceId: 'planet_eclipse', canonicalSpaceId: 'planet_mar_nevoa', spaceAnchorPlanetId: 'planet_eclipse', spaceCanonicalKey: 'planet_eclipse', fourLayerId: 'planet_09_krypton_locke', phaseId: 'planet_mar_nevoa', discId: 'disc_17_mar_nevoa_convoy', chapterIndex: 9, isCanonical: true, isSpaceAnchorAlias: true, isFourLayerAlias: false },
  planet_anu_core: { spaceId: 'planet_anu_core', canonicalSpaceId: 'planet_anu_core', fourLayerId: 'planet_11_omega_singularity', phaseId: 'planet_coracao_anu', discId: 'disc_18_coracao_anu_throne', chapterIndex: 10, isCanonical: true, isSpaceAnchorAlias: false, isFourLayerAlias: false },
  planet_porto_livre: { spaceId: 'planet_anu_core', canonicalSpaceId: 'planet_porto_livre', spaceAnchorPlanetId: 'planet_anu_core', spaceCanonicalKey: 'planet_anu_core', fourLayerId: 'planet_10_aurelia_relic', phaseId: 'planet_porto_livre', discId: 'disc_19_porto_livre_anu', chapterIndex: 11, isCanonical: true, isSpaceAnchorAlias: true, isFourLayerAlias: false },
  planet_secret_aether: { spaceId: 'planet_secret_aether', canonicalSpaceId: 'planet_secret_aether', fourLayerId: 'planet_secret_aether', phaseId: 'secret_santuario_eter', discId: 'disc_secret_santuario_eter', chapterIndex: 12, isSecret: true, unlocksClassId: 'arconte_eter', isCanonical: true, isSpaceAnchorAlias: false, isFourLayerAlias: false },
  cosmos_planet_14: { spaceId: 'cosmos_planet_14', canonicalSpaceId: 'cosmos_planet_14', fourLayerId: 'cosmos_planet_14', phaseId: 'secret_orbe_obsidiana', discId: 'disc_secret_orbe_obsidiana', chapterIndex: 13, isSecret: true, isCanonical: true, isSpaceAnchorAlias: false, isFourLayerAlias: false },
  cosmos_planet_17: { spaceId: 'cosmos_planet_17', canonicalSpaceId: 'cosmos_planet_17', fourLayerId: 'cosmos_planet_17', phaseId: 'secret_nebula_draconis', discId: 'disc_secret_nebula_draconis', chapterIndex: 14, isSecret: true, isCanonical: true, isSpaceAnchorAlias: false, isFourLayerAlias: false },
  cosmos_planet_19: { spaceId: 'cosmos_planet_19', canonicalSpaceId: 'cosmos_planet_19', fourLayerId: 'cosmos_planet_19', phaseId: 'secret_forja_eter', discId: 'disc_secret_forja_eter', chapterIndex: 15, isSecret: true, isCanonical: true, isSpaceAnchorAlias: false, isFourLayerAlias: false },
  cosmos_planet_25: { spaceId: 'cosmos_planet_25', canonicalSpaceId: 'cosmos_planet_25', fourLayerId: 'cosmos_planet_25', phaseId: 'secret_trono_estrelas', discId: 'disc_secret_trono_estrelas', chapterIndex: 16, isSecret: true, isCanonical: true, isSpaceAnchorAlias: false, isFourLayerAlias: false },
  cosmos_planet_18: { spaceId: 'cosmos_planet_18', canonicalSpaceId: 'cosmos_planet_18', fourLayerId: 'cosmos_planet_18', phaseId: 'secret_talassa_gelada', discId: 'disc_secret_talassa_gelada', chapterIndex: 17, isSecret: true, isCanonical: true, isSpaceAnchorAlias: false, isFourLayerAlias: false },
};

export function resolveCanonicalPlanetAlias(id, field = 'spaceId') {
  if (!id || typeof id !== 'string') return null;
  if (Object.prototype.hasOwnProperty.call(PLANET_ID_ALIASES, id)) {
    return { key: id, ...PLANET_ID_ALIASES[id] };
  }
  for (const [key, entry] of Object.entries(PLANET_ID_ALIASES)) {
    if (field === 'spaceId' && entry.isSpaceAnchorAlias) continue;
    if (field === 'fourLayerId' && entry.isFourLayerAlias) continue;
    if (entry[field] === id) return { key, ...entry };
  }
  return null;
}

export const SECRET_PLANETS = Object.freeze([
  Object.freeze({ planetId: 'planet_secret_aether', sceneName: 'Scene_Secret_SantuarioEter', namePt: 'Santuário do Éter', unlocksClassId: 'arconte_eter' }),
  Object.freeze({ planetId: 'cosmos_planet_14', sceneName: 'Scene_Secret_OrbeObsidiana', namePt: 'Orbe de Obsidiana', unlocksClassId: null }),
  Object.freeze({ planetId: 'cosmos_planet_17', sceneName: 'Scene_Secret_NebulaDraconis', namePt: 'Nébula Draconis', unlocksClassId: null }),
  Object.freeze({ planetId: 'cosmos_planet_18', sceneName: 'Scene_Secret_TalassaGelada', namePt: 'Tálassa Gelada', unlocksClassId: null }),
  Object.freeze({ planetId: 'cosmos_planet_19', sceneName: 'Scene_Secret_ForjaEter', namePt: 'Forja de Éter', unlocksClassId: null }),
  Object.freeze({ planetId: 'cosmos_planet_25', sceneName: 'Scene_Secret_TronoEstrelas', namePt: 'Trono das Estrelas', unlocksClassId: null }),
]);

export const SECRET_CLASSES = Object.freeze([
  Object.freeze({ id: 'arconte_eter', name: 'Arconte do Éter', planetId: 'planet_secret_aether' }),
]);

export const SWORD_FRAGMENTS = [
  { number: 1, itemId: 'crystal_01_materia', name: 'Cristal da Matéria', chapterId: 'anu_01_khar_dun' },
  { number: 2, itemId: 'crystal_02_chama_solar', name: 'Cristal da Chama Solar', chapterId: 'anu_02_vael_mora' },
  { number: 3, itemId: 'crystal_03_cinetico', name: 'Cristal Cinético', chapterId: 'anu_03_ferrum_ix' },
  { number: 4, itemId: 'crystal_04_passado', name: 'Cristal do Passado', chapterId: 'anu_04_no_zero' },
  { number: 5, itemId: 'crystal_05_futuro', name: 'Cristal do Futuro', chapterId: 'anu_05_miragem_vidro' },
  { number: 6, itemId: 'crystal_06_vida', name: 'Cristal da Vida', chapterId: 'anu_06_selva_vyr' },
  { number: 7, itemId: 'crystal_07_polaridade', name: 'Polaridade (7A Luz + 7B Sombra)', chapterId: 'anu_08_eclipse_perpetuo' },
];

export const ANCHOR_NPCS = [
  { anchorNpcId: 'npc_toren', chapterId: 'anu_00_prologo', name: 'Aprendiz Toren', role: 'Mecânico de Hangar de ANU', savedNote: 'Lidera as docas abertas do Porto Livre.', fallenEpitaph: 'Segurou o cabo de energia até o último segundo para que sua cápsula levantasse voo.' },
  { anchorNpcId: 'npc_mako', chapterId: 'anu_01_khar_dun', name: 'Ferreiro Mako & 12 Sucateiros', role: 'Mestre Forjador da Bocca de Ferro', savedNote: 'Ensina metalurgia cooperativa de Khar-Dûn no Porto Livre.', fallenEpitaph: 'Você venceu mais rápido, mas o silêncio da forja vazia ecoou mais alto que o monstro.' },
  { anchorNpcId: 'npc_lir', chapterId: 'anu_02_vael_mora', name: 'Escudeiro Lir', role: 'Guia dos Pântanos de Vael-Mora', savedNote: 'Guardião oficial do Farol Solar do Porto Livre.', fallenEpitaph: 'Guiou Angelica pelos pântanos de vidro e desapareceu sob a maré prateada.' },
  { anchorNpcId: 'npc_neda', chapterId: 'anu_03_ferrum_ix', name: 'Doutora Neda & 400 Operários', role: 'Médica Chefe da Cúpula Sul', savedNote: 'Fundou o hospital comunitário do Porto Livre.', fallenEpitaph: 'A física não perdoa quem economiza no filtro dos outros.' },
  { anchorNpcId: 'npc_solenne', chapterId: 'anu_04_no_zero', name: 'Violinista Solenne', role: 'Última Mente Desperta em Nó-Zero', savedNote: 'Toca a melodia de abertura de cada manhã no Porto Livre.', fallenEpitaph: 'Seu violino calado lembra que desligar uma ilusão sem cuidado também mata quem sonha.' },
  { anchorNpcId: 'npc_elien', chapterId: 'anu_05_miragem_vidro', name: 'Noviço Cego Elien', role: 'Aprendiz do Mosteiro de Vidro', savedNote: 'Historiador das escolhas livres no Porto Livre.', fallenEpitaph: 'Sua faixa branca no altar lembra o custo de destruir a doença junto com o doente.' },
  { anchorNpcId: 'npc_cria_albina', chapterId: 'anu_06_selva_vyr', name: 'Cria Albina da Copa-Mãe', role: 'Filhote Dracônico de Vyr', savedNote: 'Sobrevoa o jardim vivo ao redor de ANU.', fallenEpitaph: 'Asas que nunca tocaram o céu porque o cálculo veio antes do cuidado.' },
  { anchorNpcId: 'npc_vex', chapterId: 'anu_07_fenda_destrocos', name: 'Piloto-Batedora Vex', role: 'Comandante de Rebocador Civil', savedNote: 'Comanda o estaleiro civil aberto de ANU.', fallenEpitaph: 'Seu sinalizador partido lembra que pragmatismo sem alma deixa gente no vácuo.' },
  { anchorNpcId: 'npc_irma_orla', chapterId: 'anu_08_eclipse_perpetuo', name: 'Guardiã Irmã Orla', role: 'Zeladora dos Arquivos do Eclipse', savedNote: 'Abençoou o Porto Livre e guarda a biblioteca aberta.', fallenEpitaph: 'Caiu sob as colunas de basalto guardando a memória do equilíbrio.' },
  { anchorNpcId: 'npc_comboio_180', chapterId: 'anu_09_mar_nevoa', name: '180 Refugiados do Setor Sul', role: 'Três Cargueiros Civis Desarmados', savedNote: 'Primeiros moradores e construtores das casas de ANU.', fallenEpitaph: 'O silêncio do canal de rádio aberto é a cicatriz mais pesada do Memorial.' },
  { anchorNpcId: 'npc_livre_arbitrio', chapterId: 'anu_10_coracao_anu', name: 'O Livre-Arbítrio da Galáxia', role: 'Guarnição Orbital & Setores Civis', savedNote: 'O pólen luminoso reacende o céu livre sem destruir setores.', fallenEpitaph: 'Guarnição Orbital de Contenção — segurou a estase para que você chegasse mais rápido.' },
];

export const MAIN_STORY_CHAPTERS = [
  { chapterId: 'anu_00_prologo', index: 0, actLabel: 'PRÓLOGO', title: 'A Primeira Rachadura do Casulo', planetId: 'planet_terra_verde', legendaryId: null, fragmentNumber: 0, anchorNpcId: 'npc_toren', hordeMultiplier: 2.5, rewardGold: 200, rewardDust: 45, rewardXp: 85, rewardJp: 85, unlocksClassId: 'vanguarda', shortcutGold: 180, shortcutXp: 0, shortcutJp: 0, compassionDust: 45, thirdWayDust: 35 },
  { chapterId: 'anu_01_khar_dun', index: 1, actLabel: 'CAPÍTULO I', title: 'O Ferro que Aprendeu a Escutar', planetId: 'planet_khardun', legendaryId: 'grao_arquiteto_lamina', fragmentNumber: 1, anchorNpcId: 'npc_mako', hordeMultiplier: 2.8, rewardGold: 320, rewardDust: 70, rewardXp: 130, rewardJp: 130, unlocksClassId: null, shortcutGold: 260, shortcutXp: 70, shortcutJp: 0, compassionDust: 75, thirdWayDust: 60 },
  { chapterId: 'anu_02_vael_mora', index: 2, actLabel: 'CAPÍTULO II', title: 'O Pêndulo e a Ponte', planetId: 'planet_oceania', legendaryId: 'paladina_solar', fragmentNumber: 2, anchorNpcId: 'npc_lir', hordeMultiplier: 3.0, rewardGold: 450, rewardDust: 95, rewardXp: 185, rewardJp: 170, unlocksClassId: 'luminar', triggersSovereignSacrifice: true, shortcutGold: 220, shortcutXp: 0, shortcutJp: 0, compassionDust: 95, thirdWayDust: 80 },
  { chapterId: 'anu_03_ferrum_ix', index: 3, actLabel: 'CAPÍTULO III', title: 'Karma é Só Recuo de Cano', planetId: 'planet_ferrum', legendaryId: 'engenheiro_balistico', fragmentNumber: 3, anchorNpcId: 'npc_neda', hordeMultiplier: 2.8, rewardGold: 520, rewardDust: 105, rewardXp: 220, rewardJp: 190, unlocksClassId: null, shortcutGold: 350, shortcutXp: 0, shortcutJp: 0, compassionDust: 110, thirdWayDust: 90 },
  { chapterId: 'anu_04_no_zero', index: 4, actLabel: 'CAPÍTULO IV', title: 'Jailbreak na Nostalgia', planetId: 'planet_cristal', legendaryId: 'quebradora_sistemas', fragmentNumber: 4, anchorNpcId: 'npc_solenne', hordeMultiplier: 2.8, rewardGold: 600, rewardDust: 120, rewardXp: 260, rewardJp: 210, unlocksClassId: null, shortcutGold: 0, shortcutXp: 0, shortcutJp: 240, compassionDust: 125, thirdWayDust: 105 },
  { chapterId: 'anu_05_miragem_vidro', index: 5, actLabel: 'CAPÍTULO V', title: 'O Cirurgião das Certezas', planetId: 'planet_duna', legendaryId: 'inquisidor_psionico', fragmentNumber: 5, anchorNpcId: 'npc_elien', hordeMultiplier: 3.0, rewardGold: 700, rewardDust: 135, rewardXp: 310, rewardJp: 250, unlocksClassId: null, shortcutGold: 0, shortcutXp: 300, shortcutJp: 0, compassionDust: 140, thirdWayDust: 115 },
  { chapterId: 'anu_06_selva_vyr', index: 6, actLabel: 'CAPÍTULO VI', title: 'A Flor Dentro do Veneno', planetId: 'planet_vyr', legendaryId: 'hibrida_draconica', fragmentNumber: 6, anchorNpcId: 'npc_cria_albina', hordeMultiplier: 3.0, rewardGold: 780, rewardDust: 150, rewardXp: 350, rewardJp: 270, unlocksClassId: null, shortcutGold: 450, shortcutXp: 0, shortcutJp: 0, compassionDust: 155, thirdWayDust: 130 },
  { chapterId: 'anu_07_fenda_destrocos', index: 7, actLabel: 'CAPÍTULO VII', title: 'O Mercenário que Esqueceu de Cobrar', planetId: 'planet_fenda', legendaryId: 'mercenario_dimensional', fragmentNumber: 0, anchorNpcId: 'npc_vex', hordeMultiplier: 2.8, rewardGold: 900, rewardDust: 170, rewardXp: 410, rewardJp: 310, unlocksClassId: null, shortcutGold: 550, shortcutXp: 0, shortcutJp: 0, compassionDust: 175, thirdWayDust: 145 },
  { chapterId: 'anu_08_eclipse_perpetuo', index: 8, actLabel: 'CAPÍTULO VIII', title: 'A Dança do Crepúsculo', planetId: 'planet_eclipse', legendaryId: 'gemeos_anomalia', fragmentNumber: 7, anchorNpcId: 'npc_irma_orla', hordeMultiplier: 3.0, rewardGold: 1050, rewardDust: 195, rewardXp: 490, rewardJp: 350, unlocksClassId: null, shortcutGold: 0, shortcutXp: 380, shortcutJp: 0, compassionDust: 200, thirdWayDust: 170 },
  { chapterId: 'anu_09_mar_nevoa', index: 9, actLabel: 'CAPÍTULO IX', title: 'O Vento que Ninguém Comprou', planetId: 'planet_mar_nevoa', legendaryId: 'corsario_estelar', fragmentNumber: 0, anchorNpcId: 'npc_comboio_180', hordeMultiplier: 3.0, rewardGold: 1250, rewardDust: 230, rewardXp: 580, rewardJp: 420, unlocksClassId: null, shortcutGold: 900, shortcutXp: 0, shortcutJp: 0, compassionDust: 240, thirdWayDust: 200 },
  { chapterId: 'anu_10_coracao_anu', index: 10, actLabel: 'CAPÍTULO X', title: 'A Borboleta no Centro do Tempo', planetId: 'planet_anu_core', legendaryId: null, fragmentNumber: 0, anchorNpcId: 'npc_livre_arbitrio', hordeMultiplier: 3.0, rewardGold: 2500, rewardDust: 480, rewardXp: 1000, rewardJp: 850, unlocksClassId: 'nucleo_primordial', shortcutGold: 1200, shortcutXp: 0, shortcutJp: 0, compassionDust: 320, thirdWayDust: 260 },
  { chapterId: 'anu_11_epilogo', index: 11, actLabel: 'EPÍLOGO', title: 'Sem Mapa e Sem Medo', planetId: 'planet_porto_livre', legendaryId: null, fragmentNumber: 0, anchorNpcId: null, hordeMultiplier: 1.0, rewardGold: 1500, rewardDust: 360, rewardXp: 600, rewardJp: 600, unlocksClassId: null, shortcutGold: 0, shortcutXp: 0, shortcutJp: 0, compassionDust: 0, thirdWayDust: 0 },
];

export const SIDE_QUESTS = [
  // 20 Class Unlock Trials (Tiers I-V)
  { questId: 'sq_class_luminar', category: 'class_trial', tier: 'I', requiredChapter: 0, requiredCount: 2, unlocksClassId: 'luminar', rewardGold: 180, rewardDust: 45, rewardXp: 90, rewardJp: 120 },
  { questId: 'sq_class_vanguarda', category: 'class_trial', tier: 'I', requiredChapter: 0, requiredCount: 2, unlocksClassId: 'vanguarda', rewardGold: 220, rewardDust: 50, rewardXp: 110, rewardJp: 130 },
  { questId: 'sq_class_terraformador', category: 'class_trial', tier: 'I', requiredChapter: 0, requiredCount: 4, unlocksClassId: 'terraformador', rewardGold: 210, rewardDust: 55, rewardXp: 100, rewardJp: 120 },
  { questId: 'sq_class_emissario', category: 'class_trial', tier: 'I', requiredChapter: 0, requiredCount: 1, unlocksClassId: 'emissario', rewardGold: 260, rewardDust: 55, rewardXp: 110, rewardJp: 130 },
  { questId: 'sq_class_sintetizador', category: 'class_trial', tier: 'I', requiredChapter: 0, requiredCount: 3, unlocksClassId: 'sintetizador', rewardGold: 240, rewardDust: 60, rewardXp: 120, rewardJp: 140 },
  { questId: 'sq_class_lancador_orbital', category: 'class_trial', tier: 'II', requiredChapter: 1, requiredCount: 1, unlocksClassId: 'lancador_orbital', rewardGold: 300, rewardDust: 70, rewardXp: 150, rewardJp: 150 },
  { questId: 'sq_class_cibermonge', category: 'class_trial', tier: 'II', requiredChapter: 1, requiredCount: 4, unlocksClassId: 'cibermonge', rewardGold: 310, rewardDust: 75, rewardXp: 160, rewardJp: 160 },
  { questId: 'sq_class_psionico', category: 'class_trial', tier: 'II', requiredChapter: 1, requiredCount: 4, unlocksClassId: 'psionico', rewardGold: 330, rewardDust: 80, rewardXp: 170, rewardJp: 170 },
  { questId: 'sq_class_saqueador', category: 'class_trial', tier: 'II', requiredChapter: 1, requiredCount: 2, unlocksClassId: 'saqueador', rewardGold: 360, rewardDust: 85, rewardXp: 180, rewardJp: 180 },
  { questId: 'sq_class_atirador_fotons', category: 'class_trial', tier: 'II', requiredChapter: 1, requiredCount: 1, unlocksClassId: 'atirador_fotons', rewardGold: 380, rewardDust: 90, rewardXp: 200, rewardJp: 190 },
  { questId: 'sq_class_cronomante', category: 'class_trial', tier: 'III', requiredChapter: 2, requiredCount: 3, unlocksClassId: 'cronomante_estelar', rewardGold: 420, rewardDust: 95, rewardXp: 210, rewardJp: 220 },
  { questId: 'sq_class_ronin_cristal', category: 'class_trial', tier: 'III', requiredChapter: 2, requiredCount: 3, unlocksClassId: 'ronin_cristal', rewardGold: 440, rewardDust: 100, rewardXp: 230, rewardJp: 220 },
  { questId: 'sq_class_tecela_neon', category: 'class_trial', tier: 'III', requiredChapter: 2, requiredCount: 1, unlocksClassId: 'tecela_neon', rewardGold: 450, rewardDust: 105, rewardXp: 240, rewardJp: 230 },
  { questId: 'sq_class_oraculo_quantico', category: 'class_trial', tier: 'III', requiredChapter: 2, requiredCount: 2, unlocksClassId: 'oraculo_quantico', rewardGold: 460, rewardDust: 110, rewardXp: 250, rewardJp: 240 },
  { questId: 'sq_class_arcanista_plasma', category: 'class_trial', tier: 'III', requiredChapter: 2, requiredCount: 6, unlocksClassId: 'arcanista_plasma', rewardGold: 480, rewardDust: 115, rewardXp: 260, rewardJp: 250 },
  { questId: 'sq_class_espectro_fase', category: 'class_trial', tier: 'IV', requiredChapter: 3, requiredCount: 4, unlocksClassId: 'espectro_fase', rewardGold: 540, rewardDust: 125, rewardXp: 280, rewardJp: 270 },
  { questId: 'sq_class_cavaleiro_vazio', category: 'class_trial', tier: 'IV', requiredChapter: 3, requiredCount: 6, unlocksClassId: 'cavaleiro_vazio', rewardGold: 580, rewardDust: 130, rewardXp: 300, rewardJp: 280 },
  { questId: 'sq_class_invocador_cosmico', category: 'class_trial', tier: 'IV', requiredChapter: 3, requiredCount: 1, unlocksClassId: 'invocador_cosmico', rewardGold: 620, rewardDust: 145, rewardXp: 340, rewardJp: 320 },
  { questId: 'sq_class_holografico', category: 'class_trial', tier: 'V', requiredChapter: 4, requiredCount: 3, unlocksClassId: 'holografico', rewardGold: 680, rewardDust: 160, rewardXp: 380, rewardJp: 350 },
  { questId: 'sq_class_nucleo_primordial', category: 'class_trial', tier: 'V', requiredChapter: 5, requiredCount: 8, unlocksClassId: 'nucleo_primordial', rewardGold: 950, rewardDust: 240, rewardXp: 520, rewardJp: 480 },
  // 6 World Reward Contracts (Tiers C, B, A, A+)
  { questId: 'sq_world_botanical_supply', category: 'world_contract', tier: 'C', requiredChapter: 0, requiredCount: 5, unlocksClassId: null, rewardGold: 320, rewardDust: 75, rewardXp: 140, rewardJp: 100 },
  { questId: 'sq_world_alchemy_mastery', category: 'world_contract', tier: 'C', requiredChapter: 0, requiredCount: 3, unlocksClassId: null, rewardGold: 350, rewardDust: 90, rewardXp: 150, rewardJp: 130 },
  { questId: 'sq_world_deep_vein_mining', category: 'world_contract', tier: 'B', requiredChapter: 0, requiredCount: 6, unlocksClassId: null, rewardGold: 380, rewardDust: 110, rewardXp: 160, rewardJp: 110 },
  { questId: 'sq_world_monster_bounty', category: 'world_contract', tier: 'B', requiredChapter: 0, requiredCount: 5, unlocksClassId: null, rewardGold: 480, rewardDust: 120, rewardXp: 220, rewardJp: 180 },
  { questId: 'sq_world_galactic_merchant', category: 'world_contract', tier: 'A', requiredChapter: 1, requiredCount: 3, unlocksClassId: null, rewardGold: 620, rewardDust: 135, rewardXp: 240, rewardJp: 160 },
  { questId: 'sq_world_orbital_ace', category: 'world_contract', tier: 'A+', requiredChapter: 1, requiredCount: 2, unlocksClassId: null, rewardGold: 850, rewardDust: 200, rewardXp: 380, rewardJp: 260 },
];

export const DAILY_TEMPLATES = [
  { templateId: 'daily_farm_care', tier: 'D1', title: 'Cuidado com a Colônia', targetCount: 3, rewardDust: 30, rewardGold: 100, rewardJp: 25, rewardItemId: 'item_animal_feed' },
  { templateId: 'daily_harvest', tier: 'D1', title: 'Colheita Matinal', targetCount: 3, rewardDust: 35, rewardGold: 120, rewardJp: 30, rewardItemId: 'pot_vital_regen' },
  { templateId: 'daily_potion', tier: 'D1', title: 'Ritual Alquímico', targetCount: 2, rewardDust: 35, rewardGold: 110, rewardJp: 30, rewardItemId: 'pot_arcane_t1' },
  { templateId: 'daily_craft', tier: 'D2', title: 'Oficina do Dia a Dia', targetCount: 1, rewardDust: 40, rewardGold: 130, rewardJp: 40, rewardItemId: 'pot_crit_t1' },
  { templateId: 'daily_explore', tier: 'D2', title: 'Salto Estelar', targetCount: 1, rewardDust: 40, rewardGold: 150, rewardJp: 40, rewardItemId: 'item_warp_fuel' },
  { templateId: 'daily_mine', tier: 'D2', title: 'Extração de Cristais', targetCount: 4, rewardDust: 45, rewardGold: 140, rewardJp: 35, rewardItemId: 'res_minerals' },
  { templateId: 'daily_trade', tier: 'D2', title: 'Rota Comercial do Dia', targetCount: 1, rewardDust: 45, rewardGold: 200, rewardJp: 35, rewardItemId: 'item_warp_fuel' },
  { templateId: 'daily_base', tier: 'D2', title: 'Logística da Base', targetCount: 1, rewardDust: 45, rewardGold: 140, rewardJp: 40, rewardItemId: 'res_metals' },
  { templateId: 'daily_magic', tier: 'D2+', title: 'Treino de Magias & Art Effects', targetCount: 4, rewardDust: 50, rewardGold: 150, rewardJp: 75, rewardItemId: 'pot_haste_t1' },
  { templateId: 'daily_combat', tier: 'D3', title: 'Patrulha Tática Diária', targetCount: 2, rewardDust: 55, rewardGold: 180, rewardJp: 60, rewardItemId: 'pot_fury_t1' },
  { templateId: 'daily_monsters', tier: 'D3', title: 'Caça aos Hostis', targetCount: 4, rewardDust: 60, rewardGold: 170, rewardJp: 60, rewardItemId: 'pot_iron_t1' },
  { templateId: 'daily_pvp', tier: 'D3', title: 'Desafio da Arena', targetCount: 1, rewardDust: 65, rewardGold: 220, rewardJp: 70, rewardItemId: 'pot_panacea' },
];

export const DAILY_CHEST_SPEC = {
  requiredClaims: 5,
  baseDust: 150,
  baseGold: 500,
  bonusItemId: 'pot_supreme_anu',
  streakStepPercent: 10,
  maxStreakBonusPercent: 50,
};

export const PLANETARY_FOUR_LAYER_QUESTS = [
  { planetId: 'planet_01_terra_nova', questId: 'sq_01_defesa_colonia', kind: 'secondary', requiredChapter: 0, rewardDust: 120, rewardGold: 400 },
  { planetId: 'planet_01_terra_nova', questId: 'hm_01_santuario_solis', kind: 'hidden', requiredChapter: 0, unlocksLegendaryId: 'paladina_solar', rewardDust: 220, rewardGold: 600 },
  { planetId: 'planet_02_aetherion', questId: 'sq_02_minas_prisma', kind: 'secondary', requiredChapter: 1, rewardDust: 120, rewardGold: 400 },
  { planetId: 'planet_02_aetherion', questId: 'hm_02_trono_korr', kind: 'hidden', requiredChapter: 1, unlocksLegendaryId: 'grao_arquiteto_lamina', rewardDust: 220, rewardGold: 600 },
  { planetId: 'planet_03_pyros_iv', questId: 'sq_03_reator_magma', kind: 'secondary', requiredChapter: 3, rewardDust: 120, rewardGold: 400 },
  { planetId: 'planet_03_pyros_iv', questId: 'hm_03_bigorna_dante', kind: 'hidden', requiredChapter: 3, unlocksLegendaryId: 'engenheiro_balistico', rewardDust: 220, rewardGold: 600 },
  { planetId: 'planet_04_oceania', questId: 'sq_04_correntes_mares', kind: 'secondary', requiredChapter: 2, rewardDust: 120, rewardGold: 400 },
  { planetId: 'planet_04_oceania', questId: 'hm_04_arquivo_lucien', kind: 'hidden', requiredChapter: 2, unlocksLegendaryId: 'inquisidor_psionico', rewardDust: 220, rewardGold: 600 },
  { planetId: 'planet_05_kharak_duna', questId: 'sq_05_tempestade_silicio', kind: 'secondary', requiredChapter: 5, rewardDust: 120, rewardGold: 400 },
  { planetId: 'planet_05_kharak_duna', questId: 'hm_05_oasis_nyra', kind: 'hidden', requiredChapter: 5, unlocksLegendaryId: 'hibrida_draconica', rewardDust: 220, rewardGold: 600 },
  { planetId: 'planet_06_veridia_flora', questId: 'sq_06_raizes_eter', kind: 'secondary', requiredChapter: 6, rewardDust: 120, rewardGold: 400 },
  { planetId: 'planet_06_veridia_flora', questId: 'hm_06_cinzas_kieran', kind: 'hidden', requiredChapter: 6, unlocksLegendaryId: 'mercenario_dimensional', rewardDust: 220, rewardGold: 600 },
  { planetId: 'planet_07_glacius_selene', questId: 'sq_07_espelho_polar', kind: 'secondary', requiredChapter: 7, rewardDust: 120, rewardGold: 400 },
  { planetId: 'planet_07_glacius_selene', questId: 'hm_07_altar_selene', kind: 'hidden', requiredChapter: 7, unlocksLegendaryId: 'gemeos_anomalia', rewardDust: 220, rewardGold: 600 },
  { planetId: 'planet_08_nyx_noxian', questId: 'sq_08_fenda_sombra', kind: 'secondary', requiredChapter: 8, rewardDust: 120, rewardGold: 400 },
  { planetId: 'planet_08_nyx_noxian', questId: 'hm_08_trono_noxian', kind: 'hidden', requiredChapter: 8, unlocksLegendaryId: 'gemeos_anomalia', rewardDust: 220, rewardGold: 600 },
  { planetId: 'planet_09_krypton_locke', questId: 'sq_09_comboio_orbital', kind: 'secondary', requiredChapter: 9, rewardDust: 120, rewardGold: 400 },
  { planetId: 'planet_09_krypton_locke', questId: 'hm_09_cofre_darian', kind: 'hidden', requiredChapter: 9, unlocksLegendaryId: 'corsario_estelar', rewardDust: 220, rewardGold: 600 },
  { planetId: 'planet_10_aurelia_relic', questId: 'sq_10_mina_po_cristal', kind: 'secondary', requiredChapter: 10, rewardDust: 2500, rewardGold: 900 },
  { planetId: 'planet_10_aurelia_relic', questId: 'hm_10_memoria_anu', kind: 'hidden', requiredChapter: 10, unlocksLegendaryId: 'quebradora_sistemas', rewardDust: 350, rewardGold: 1200 },
  { planetId: 'planet_11_omega_singularity', questId: 'sq_11_bastiao_arquitetos', kind: 'secondary', requiredChapter: 10, rewardDust: 320, rewardGold: 1500 },
  { planetId: 'planet_11_omega_singularity', questId: 'hm_11_forja_divindade', kind: 'hidden', requiredChapter: 10, unlocksLegendaryId: null, rewardDust: 600, rewardGold: 2200 },
];

export const COLONY_PIONEER_QUESTS = [
  { questId: 'ch1_first_harvest', chapterNumber: 1, requiredCount: 1, rewardGold: 150, rewardXp: 60, rewardJp: 60 },
  { questId: 'ch1_first_defense', chapterNumber: 1, requiredCount: 1, rewardGold: 220, rewardXp: 80, rewardJp: 90 },
  { questId: 'ch2_oceania_trade', chapterNumber: 2, requiredCount: 1, rewardGold: 350, rewardXp: 100, rewardJp: 100 },
  { questId: 'ch3_crystal_upgrade', chapterNumber: 3, requiredCount: 2, rewardGold: 500, rewardXp: 140, rewardJp: 140 },
  { questId: 'ch4_pyros_titan', chapterNumber: 4, requiredCount: 1, rewardGold: 1200, rewardXp: 250, rewardJp: 250 },
];

export const COSMIC_STORY_ACTS = [
  { actId: 'cosmic_act_01_orion_ambush', actNumber: 1, prevActId: null, reveals: 'hub_planetary_mothership', rewardGold: 1400, rewardDust: 45 },
  { actId: 'cosmic_act_02_cathedral_blockade', actNumber: 2, prevActId: 'cosmic_act_01_orion_ambush', reveals: 'planet_oceania', rewardGold: 2200, rewardDust: 70 },
  { actId: 'cosmic_act_03_aetherion_siege', actNumber: 3, prevActId: 'cosmic_act_02_cathedral_blockade', reveals: 'planet_ferrum', rewardGold: 3400, rewardDust: 110 },
  { actId: 'cosmic_act_04_leviathan_horizon', actNumber: 4, prevActId: 'cosmic_act_03_aetherion_siege', reveals: 'planet_cristal', rewardGold: 5200, rewardDust: 165 },
  { actId: 'cosmic_act_05_planetary_ark_defense', actNumber: 5, prevActId: 'cosmic_act_04_leviathan_horizon', reveals: 'planet_duna', rewardGold: 8200, rewardDust: 260 },
  { actId: 'cosmic_act_06_world_eater_twilight', actNumber: 6, prevActId: 'cosmic_act_05_planetary_ark_defense', reveals: 'planet_vyr', rewardGold: 15000, rewardDust: 500 },
  { actId: 'cosmic_act_07_debris_rift_ambush', actNumber: 7, prevActId: 'cosmic_act_06_world_eater_twilight', reveals: 'planet_fenda', rewardGold: 6500, rewardDust: 220 },
  { actId: 'cosmic_act_08_eclipse_fleet_clash', actNumber: 8, prevActId: 'cosmic_act_07_debris_rift_ambush', reveals: 'planet_eclipse', rewardGold: 8800, rewardDust: 280 },
  { actId: 'cosmic_act_09_omega_storm_convoy', actNumber: 9, prevActId: 'cosmic_act_08_eclipse_fleet_clash', reveals: 'planet_mar_nevoa', rewardGold: 11200, rewardDust: 340 },
  { actId: 'cosmic_act_10_anu_core_convergence', actNumber: 10, prevActId: 'cosmic_act_09_omega_storm_convoy', reveals: 'planet_anu_core', rewardGold: 18000, rewardDust: 620 },
];

export const AUREA_NEXO_CONTRACT_SPECS = Object.freeze([
  Object.freeze({ contractId: 'ctr_aurea_crystal_supply', minLevel: 1, rewardGold: 650, rewardDust: 120, rewardXp: 320 }),
  Object.freeze({ contractId: 'ctr_aurea_khardun_patrol', minLevel: 3, rewardGold: 920, rewardDust: 120, rewardXp: 480 }),
  Object.freeze({ contractId: 'ctr_aurea_lyceum_chart', minLevel: 12, rewardGold: 1450, rewardDust: 120, rewardXp: 780 }),
  Object.freeze({ contractId: 'ctr_aurea_outer_ring_survey', minLevel: 5, rewardGold: 1100, rewardDust: 120, rewardXp: 550 }),
  Object.freeze({ contractId: 'ctr_aurea_aether_conduits', minLevel: 2, rewardGold: 840, rewardDust: 120, rewardXp: 410 }),
  Object.freeze({ contractId: 'ctr_aurea_quantum_audit', minLevel: 4, rewardGold: 1280, rewardDust: 120, rewardXp: 620 }),
]);

export const AUREA_NEXO_CONTRACTS = [
  'ctr_aurea_crystal_supply',
  'ctr_aurea_khardun_patrol',
  'ctr_aurea_lyceum_chart',
  'ctr_aurea_outer_ring_survey',
  'ctr_aurea_aether_conduits',
  'ctr_aurea_quantum_audit',
];

export const CREW_DIALOGUE_SCENES = [
  { sceneId: 'scene_01_hangar_anu', order: 1, title: 'O Peso da Espada Antes da Queda', rule: 'always', requiredChapter: 0, rewardDust: 15, rewardJp: 40 },
  { sceneId: 'scene_02_cha_ferrugem', order: 2, title: 'O Chá de Ferrugem e o Luminoso', rule: 'chapter', requiredChapter: 1, rewardDust: 15, rewardJp: 40 },
  { sceneId: 'scene_03_duas_laminas_vael', order: 3, title: 'Duas Lâminas Sob a Chuva de Vidro', rule: 'chapter', requiredChapter: 2, rewardDust: 15, rewardJp: 40 },
  { sceneId: 'scene_04_engenheiro_armario', order: 4, title: 'O Engenheiro e o Armário de Grafite', rule: 'chapter', requiredChapter: 3, rewardDust: 15, rewardJp: 40 },
  { sceneId: 'scene_05_firewall_cafe', order: 5, title: 'Quem Hackeou o Termostato e o Café?', rule: 'chapter', requiredChapter: 4, rewardDust: 15, rewardJp: 40 },
  { sceneId: 'scene_06_cirurgiao_quebradora', order: 6, title: 'O Cirurgião e a Quebradora', rule: 'chapter', requiredChapter: 5, rewardDust: 15, rewardJp: 40 },
  { sceneId: 'scene_07_orquidea_motor', order: 7, title: 'A Orquídea no Motor de Dobra', rule: 'chapter', requiredChapter: 6, rewardDust: 15, rewardJp: 40 },
  { sceneId: 'scene_08_ladrao_jantar', order: 8, title: 'O Ladrão que Ficou Para o Jantar', rule: 'chapter', requiredChapter: 7, rewardDust: 15, rewardJp: 40 },
  { sceneId: 'scene_09_luz_sombra_mesa', order: 9, title: 'Luz e Sombra na Mesma Mesa', rule: 'chapter', requiredChapter: 8, rewardDust: 15, rewardJp: 40 },
  { sceneId: 'scene_10_brinde_relampagos', order: 10, title: 'O Brinde Antes dos Relâmpagos', rule: 'chapter', requiredChapter: 9, rewardDust: 15, rewardJp: 40 },
  { sceneId: 'scene_11_ultima_noite_anu', order: 11, title: 'A Mesa Cheia: A Última Noite Antes de ANU', rule: 'chapter', requiredChapter: 9, rewardDust: 15, rewardJp: 40 },
  { sceneId: 'scene_12_cicatrizes_horda', order: 12, title: 'Cicatrizes que Valeram a Pena', rule: 'any_anchor_saved', requiredChapter: 0, rewardDust: 15, rewardJp: 40 },
  { sceneId: 'scene_13_silencio_pedra', order: 13, title: 'O Silêncio Diante da Pedra', rule: 'any_anchor_fallen', requiredChapter: 0, rewardDust: 15, rewardJp: 40 },
  { sceneId: 'scene_14_manha_porto_livre', order: 14, title: 'Manhã no Porto Livre', rule: 'epilogue', requiredChapter: 11, rewardDust: 15, rewardJp: 40 },
];

export function getFullStoryCodexSummary() {
  return {
    chaptersCount: MAIN_STORY_CHAPTERS.length,
    swordFragmentsCount: SWORD_FRAGMENTS.length,
    anchorNpcsCount: ANCHOR_NPCS.length,
    sideQuestsCount: SIDE_QUESTS.length,
    dailyTemplatesCount: DAILY_TEMPLATES.length,
    planetaryQuestsCount: PLANETARY_FOUR_LAYER_QUESTS.length,
    pioneerQuestsCount: COLONY_PIONEER_QUESTS.length,
    cosmicActsCount: COSMIC_STORY_ACTS.length,
    crewScenesCount: CREW_DIALOGUE_SCENES.length,
    totalQuestsCataloged:
      MAIN_STORY_CHAPTERS.length +
      SIDE_QUESTS.length +
      DAILY_TEMPLATES.length +
      PLANETARY_FOUR_LAYER_QUESTS.length +
      COLONY_PIONEER_QUESTS.length,
    chapters: MAIN_STORY_CHAPTERS,
    swordFragments: SWORD_FRAGMENTS,
    anchorNpcs: ANCHOR_NPCS,
    sideQuests: SIDE_QUESTS,
    dailyTemplates: DAILY_TEMPLATES,
    dailyChest: DAILY_CHEST_SPEC,
    planetaryQuests: PLANETARY_FOUR_LAYER_QUESTS,
    pioneerQuests: COLONY_PIONEER_QUESTS,
    cosmicActs: COSMIC_STORY_ACTS,
    aureaNexoContracts: AUREA_NEXO_CONTRACTS,
    crewScenes: CREW_DIALOGUE_SCENES,
    planetAliases: PLANET_ID_ALIASES,
  };
}
