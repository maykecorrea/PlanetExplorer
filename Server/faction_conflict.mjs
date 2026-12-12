// =============================================================================
// Planet Discover — Backend de Conflito de Facções & Guerras de Clãs
// SQLite WAL (compartilhado com accounts.sqlite) + Bearer Auth + Rate Limit
// Rotas:
//   /api/factions/overview
//   /api/factions/pledge
//   /api/factions/sectors
//   /api/factions/sectors/:sectorId/contribute
//   /api/factions/leaderboard
//   /api/clans/faction
//   /api/clans/leaderboard
//   /api/clans/activity
//   /api/clans/wars
//   /api/clans/wars/declare
//   /api/clans/wars/:warId/respond
//   /api/clans/wars/:warId/score
// =============================================================================
import { CORS_HEADERS, createRateLimiter } from './account_store.mjs';
import {
  computeClanLevelFromXp,
  ensureSocialSchema,
  maxMembersForClanLevel,
  sanitizeText,
  xpRequiredForNextClanLevel,
} from './social_chat_clans.mjs';

export const OFFICIAL_FACTIONS = [
  {
    factionId: 'terran_union',
    enumIndex: 0,
    shortTag: 'UTN',
    name: 'União de Terra Nova',
    nameEn: 'Terra Nova Union',
    accentHex: '#4CC9F0',
    motto: 'Ordem, Fronteira e Soberania Estelar',
    perkBadge: '+6% EXP',
    perkDescription: 'Concede +6% de EXP em combate planetário e missões de fronteira.',
  },
  {
    factionId: 'aqua_guild',
    enumIndex: 1,
    shortTag: 'GOV',
    name: 'Guilda Oceânica de Vael-Mora',
    nameEn: 'Vael-Mora Oceanic Guild',
    accentHex: '#3BF29D',
    motto: 'Correntes do Tempo e Comércio Livre',
    perkBadge: '+8% SOB.',
    perkDescription: 'Concede +8% de Soberanos em saques, contratos e rotas estelares.',
  },
  {
    factionId: 'pyro_forge',
    enumIndex: 2,
    shortTag: 'FVP',
    name: 'Forja Vulcânica de Pyros',
    nameEn: 'Pyros Volcanic Forge',
    accentHex: '#FF6B35',
    motto: 'Aço Temperado no Coração das Estrelas',
    perkBadge: '-8% FORJA · +5% ATQ',
    perkDescription: 'Reduz em 8% o custo da Forja e concede +5% de Ataque físico.',
  },
  {
    factionId: 'crystal_conclave',
    enumIndex: 3,
    shortTag: 'CCA',
    name: 'Conclave Cristalino de Aetherion',
    nameEn: 'Aetherion Crystal Conclave',
    accentHex: '#B983FF',
    motto: 'Sabedoria Arcana e Energia do Éter',
    perkBadge: '+8% MAG · +10% CRISTAL',
    perkDescription: 'Concede +8% de Poder Mágico e +10% na coleta de Pó de Cristal.',
  },
  {
    factionId: 'nomad_freefolk',
    enumIndex: 4,
    shortTag: 'NLD',
    name: 'Nômades Livres das Dunas',
    nameEn: 'Dune Nomad Freefolk',
    accentHex: '#FFD166',
    motto: 'Liberdade nas Rotas de Dobra e Saque Rápido',
    perkBadge: '+10% VEL · +8% DROP',
    perkDescription: 'Concede +10% de Velocidade de expedição e +8% de chance de drop raro.',
  },
];

export const OFFICIAL_FACTION_MAP = new Map(OFFICIAL_FACTIONS.map((f) => [f.factionId, f]));
export const VALID_FACTION_IDS = new Set(OFFICIAL_FACTIONS.map((f) => f.factionId));

export const INITIAL_GALACTIC_SECTORS = [
  {
    sectorId: 'sector_terra_nova',
    planetId: 'planet_terra_verde',
    name: 'Setor Terra Nova',
    regionLabel: 'Órbita Central · Temperado',
    tier: 1,
    bonusType: 'xp_boost',
    bonusLabel: '+5% EXP Global da Facção',
    initialFactionId: 'terran_union',
    captureThreshold: 600,
    seedInfluence: 350,
  },
  {
    sectorId: 'sector_khardun',
    planetId: 'planet_khardun',
    name: 'Fenda de Khar-Dûn',
    regionLabel: 'Planeta Ferrugem · Cap. I',
    tier: 1,
    bonusType: 'mining_boost',
    bonusLabel: '+10% Metais & Mineração',
    initialFactionId: 'nomad_freefolk',
    captureThreshold: 650,
    seedInfluence: 360,
  },
  {
    sectorId: 'sector_vael_mora',
    planetId: 'planet_oceania',
    name: 'Abismo de Vael-Mora',
    regionLabel: 'Oceania Prime · Cap. II',
    tier: 2,
    bonusType: 'sovereigns_boost',
    bonusLabel: '+8% Soberanos em Combate',
    initialFactionId: 'aqua_guild',
    captureThreshold: 800,
    seedInfluence: 420,
  },
  {
    sectorId: 'sector_aetherion',
    planetId: 'planet_cristal',
    name: 'Prisma de Aetherion',
    regionLabel: 'Cinturão Cristalino',
    tier: 2,
    bonusType: 'crystal_drop',
    bonusLabel: '+10% Drop de Gemas & Cristais',
    initialFactionId: 'crystal_conclave',
    captureThreshold: 850,
    seedInfluence: 440,
  },
  {
    sectorId: 'sector_pyros',
    planetId: 'planet_vulcan',
    name: 'Caldeira de Pyros IV',
    regionLabel: 'Forja Vulcânica Orbital',
    tier: 3,
    bonusType: 'forge_power',
    bonusLabel: '-8% Refino & +6% ATQ',
    initialFactionId: 'pyro_forge',
    captureThreshold: 950,
    seedInfluence: 480,
  },
  {
    sectorId: 'sector_aether_citadel',
    planetId: 'planet_vyr',
    name: 'Cidadela do Éter Partido',
    regionLabel: 'Zona Neutra Suprema',
    tier: 4,
    bonusType: 'cosmic_supremacy',
    bonusLabel: '+10% Poder Cósmico & +10% Mérito',
    initialFactionId: 'neutral',
    captureThreshold: 1200,
    seedInfluence: 0,
  },
];

export const WAR_RANKS = [
  { id: 'recruit', label: 'Recruta', labelEn: 'Recruit', minMerit: 0 },
  { id: 'sentinel', label: 'Sentinela', labelEn: 'Sentinel', minMerit: 300 },
  { id: 'vanguard', label: 'Vanguarda', labelEn: 'Vanguard', minMerit: 1000 },
  { id: 'commander', label: 'Comandante', labelEn: 'Commander', minMerit: 2500 },
  { id: 'archon', label: 'Arconte', labelEn: 'Archon', minMerit: 6000 },
  { id: 'war_sovereign', label: 'Soberano de Guerra', labelEn: 'War Sovereign', minMerit: 12000 },
];

export const CONTRIBUTION_ACTIONS = {
  skirmish: { baseInfluence: 60, baseMerit: 40, warScore: 35, label: 'Assalto de Fronteira' },
  boss_kill: { baseInfluence: 140, baseMerit: 95, warScore: 90, label: 'Abate de Chefe Planetário' },
  fleet_clear: { baseInfluence: 120, baseMerit: 80, warScore: 75, label: 'Frota Orbital Destruída' },
  pvp_win: { baseInfluence: 150, baseMerit: 110, warScore: 115, label: 'Vitória em Duelo PvP' },
  raid: { baseInfluence: 110, baseMerit: 75, warScore: 85, label: 'Incursão de Esquadrão' },
  supply_drop: { baseInfluence: 0, baseMerit: 0, warScore: 45, label: 'Suprimentos de Guerra' },
};

export const CLAN_FACTION_SYNERGY_MULTIPLIER = 1.25;
export const SECTOR_CAPTURE_LEAD_MARGIN = 150;
export const SECTOR_CAPTURE_BONUS_MERIT = 150;
export const SECTOR_CAPTURE_BONUS_CLAN_WAR_POINTS = 250;
export const SECTOR_CAPTURE_BONUS_CLAN_XP = 250;
export const DEFAULT_FACTION_SWITCH_COOLDOWN_MS = 24 * 60 * 60 * 1000;
export const DEFAULT_CLAN_FACTION_COOLDOWN_MS = 24 * 60 * 60 * 1000;
export const MAX_CONCURRENT_CLAN_WARS = 3;
export const MAX_WAR_WAGER_SOVEREIGNS = 50000;
export const MIN_WAR_TARGET_SCORE = 100;
export const MAX_WAR_TARGET_SCORE = 5000;
export const MIN_WAR_DURATION_HOURS = 1;
export const MAX_WAR_DURATION_HOURS = 72;
export const WAR_WIN_XP_REWARD = 500;
export const WAR_LOSS_XP_REWARD = 100;
export const WAR_WIN_POINTS_REWARD = 300;
export const WAR_LOSS_POINTS_REWARD = 50;

const MAX_CONFLICT_BODY = 32 * 1024;
const LOOPBACK = new Set(['127.0.0.1', '::1', '::ffff:127.0.0.1']);

function nowIso(ms) {
  return new Date(ms).toISOString();
}

export function normalizeFactionId(raw, fallback = 'terran_union') {
  const s = String(raw ?? '').trim().toLowerCase();
  if (VALID_FACTION_IDS.has(s)) return s;
  // Compatibilidade com nomes do enum C# (TerranUnion -> terran_union)
  const mapEnum = {
    terranunion: 'terran_union',
    aquaguild: 'aqua_guild',
    pyroforge: 'pyro_forge',
    crystalconclave: 'crystal_conclave',
    nomadfreefolk: 'nomad_freefolk',
  };
  if (mapEnum[s]) return mapEnum[s];
  return fallback;
}

export function computeWarRank(merit) {
  const m = Math.max(0, Math.floor(Number(merit) || 0));
  let rank = WAR_RANKS[0];
  for (const r of WAR_RANKS) {
    if (m >= r.minMerit) rank = r;
  }
  const idx = WAR_RANKS.indexOf(rank);
  const next = idx < WAR_RANKS.length - 1 ? WAR_RANKS[idx + 1] : null;
  return {
    rankId: rank.id,
    rankLabel: rank.label,
    rankLabelEn: rank.labelEn,
    nextRankMerit: next ? next.minMerit : rank.minMerit,
  };
}

function addColumnIfMissing(db, tableName, columnName, columnDefSql) {
  const cols = db.prepare(`PRAGMA table_info(${tableName})`).all();
  if (!cols.some((c) => c.name === columnName)) {
    db.exec(`ALTER TABLE ${tableName} ADD COLUMN ${columnName} ${columnDefSql}`);
  }
}

export function ensureFactionConflictSchema(db, nowMs = Date.now()) {
  ensureSocialSchema(db);

  // Migração idempotente na tabela clans para bancos já existentes em produção
  addColumnIfMissing(db, 'clans', 'faction_id', `TEXT NOT NULL DEFAULT 'terran_union'`);
  addColumnIfMissing(db, 'clans', 'faction_changed_at', `TEXT NOT NULL DEFAULT ''`);
  addColumnIfMissing(db, 'clans', 'war_points', `INTEGER NOT NULL DEFAULT 0`);
  addColumnIfMissing(db, 'clans', 'war_wins', `INTEGER NOT NULL DEFAULT 0`);
  addColumnIfMissing(db, 'clans', 'war_losses', `INTEGER NOT NULL DEFAULT 0`);
  addColumnIfMissing(db, 'clans', 'territories_held', `INTEGER NOT NULL DEFAULT 0`);

  db.exec(`
    CREATE TABLE IF NOT EXISTS faction_seasons (
      id TEXT PRIMARY KEY,
      season_number INTEGER NOT NULL UNIQUE,
      title TEXT NOT NULL,
      status TEXT NOT NULL DEFAULT 'active',
      starts_at TEXT NOT NULL,
      ends_at TEXT NOT NULL,
      winning_faction_id TEXT NOT NULL DEFAULT '',
      created_at TEXT NOT NULL
    );

    CREATE TABLE IF NOT EXISTS faction_sectors (
      sector_id TEXT PRIMARY KEY,
      planet_id TEXT NOT NULL,
      name TEXT NOT NULL,
      region_label TEXT NOT NULL DEFAULT '',
      tier INTEGER NOT NULL DEFAULT 1,
      bonus_type TEXT NOT NULL DEFAULT 'xp_boost',
      bonus_label TEXT NOT NULL DEFAULT '',
      controlling_faction_id TEXT NOT NULL DEFAULT 'neutral',
      controlling_clan_id TEXT NOT NULL DEFAULT '',
      controlling_clan_tag TEXT NOT NULL DEFAULT '',
      controlling_clan_name TEXT NOT NULL DEFAULT '',
      capture_threshold INTEGER NOT NULL DEFAULT 600,
      is_contested INTEGER NOT NULL DEFAULT 0,
      last_captured_at TEXT NOT NULL DEFAULT '',
      updated_at TEXT NOT NULL
    );

    CREATE TABLE IF NOT EXISTS faction_sector_influence (
      season_id TEXT NOT NULL REFERENCES faction_seasons(id) ON DELETE CASCADE,
      sector_id TEXT NOT NULL REFERENCES faction_sectors(sector_id) ON DELETE CASCADE,
      faction_id TEXT NOT NULL,
      influence_points INTEGER NOT NULL DEFAULT 0,
      updated_at TEXT NOT NULL,
      PRIMARY KEY (season_id, sector_id, faction_id)
    );
    CREATE INDEX IF NOT EXISTS idx_sector_inf_season_sector ON faction_sector_influence(season_id, sector_id);

    CREATE TABLE IF NOT EXISTS player_factions (
      account_id TEXT PRIMARY KEY REFERENCES accounts(id) ON DELETE CASCADE,
      faction_id TEXT NOT NULL,
      hero_name TEXT NOT NULL DEFAULT '',
      season_merit INTEGER NOT NULL DEFAULT 0,
      lifetime_merit INTEGER NOT NULL DEFAULT 0,
      contributions_count INTEGER NOT NULL DEFAULT 0,
      sectors_captured INTEGER NOT NULL DEFAULT 0,
      pledged_at TEXT NOT NULL,
      last_switched_at TEXT NOT NULL DEFAULT '',
      updated_at TEXT NOT NULL
    );
    CREATE INDEX IF NOT EXISTS idx_player_factions_faction ON player_factions(faction_id, season_merit DESC);

    CREATE TABLE IF NOT EXISTS faction_contributions (
      id INTEGER PRIMARY KEY AUTOINCREMENT,
      season_id TEXT NOT NULL REFERENCES faction_seasons(id) ON DELETE CASCADE,
      sector_id TEXT NOT NULL REFERENCES faction_sectors(sector_id) ON DELETE CASCADE,
      account_id TEXT NOT NULL REFERENCES accounts(id) ON DELETE CASCADE,
      hero_name TEXT NOT NULL DEFAULT '',
      faction_id TEXT NOT NULL,
      clan_id TEXT NOT NULL DEFAULT '',
      action_type TEXT NOT NULL,
      influence_delta INTEGER NOT NULL DEFAULT 0,
      merit_awarded INTEGER NOT NULL DEFAULT 0,
      sovereigns_spent INTEGER NOT NULL DEFAULT 0,
      created_at TEXT NOT NULL
    );
    CREATE INDEX IF NOT EXISTS idx_faction_contrib_season_acc ON faction_contributions(season_id, account_id);

    CREATE TABLE IF NOT EXISTS clan_wars (
      id INTEGER PRIMARY KEY AUTOINCREMENT,
      season_id TEXT NOT NULL REFERENCES faction_seasons(id) ON DELETE CASCADE,
      attacker_clan_id TEXT NOT NULL REFERENCES clans(id) ON DELETE CASCADE,
      defender_clan_id TEXT NOT NULL REFERENCES clans(id) ON DELETE CASCADE,
      attacker_faction_id TEXT NOT NULL DEFAULT 'terran_union',
      defender_faction_id TEXT NOT NULL DEFAULT 'terran_union',
      status TEXT NOT NULL DEFAULT 'pending',
      wager_sovereigns INTEGER NOT NULL DEFAULT 0,
      target_score INTEGER NOT NULL DEFAULT 500,
      attacker_score INTEGER NOT NULL DEFAULT 0,
      defender_score INTEGER NOT NULL DEFAULT 0,
      winner_clan_id TEXT NOT NULL DEFAULT '',
      declared_by_account_id TEXT NOT NULL DEFAULT '',
      accepted_by_account_id TEXT NOT NULL DEFAULT '',
      starts_at TEXT NOT NULL DEFAULT '',
      ends_at TEXT NOT NULL DEFAULT '',
      finished_at TEXT NOT NULL DEFAULT '',
      created_at TEXT NOT NULL
    );
    CREATE INDEX IF NOT EXISTS idx_clan_wars_status ON clan_wars(status);
    CREATE INDEX IF NOT EXISTS idx_clan_wars_attacker ON clan_wars(attacker_clan_id);
    CREATE INDEX IF NOT EXISTS idx_clan_wars_defender ON clan_wars(defender_clan_id);

    CREATE TABLE IF NOT EXISTS clan_activity_log (
      id INTEGER PRIMARY KEY AUTOINCREMENT,
      clan_id TEXT NOT NULL REFERENCES clans(id) ON DELETE CASCADE,
      event_type TEXT NOT NULL,
      actor_name TEXT NOT NULL DEFAULT '',
      summary TEXT NOT NULL,
      created_at TEXT NOT NULL
    );
    CREATE INDEX IF NOT EXISTS idx_clan_activity_clan ON clan_activity_log(clan_id, id DESC);
  `);

  // Seed da Temporada 1 & dos 6 setores galácticos contestados (idempotente)
  const activeSeason = db.prepare(`SELECT id FROM faction_seasons WHERE status = 'active' LIMIT 1`).get();
  const ts = nowIso(nowMs);
  let seasonId = activeSeason?.id;
  if (!seasonId) {
    seasonId = 'season_1_aether_war';
    const endsAt = nowIso(nowMs + 30 * 24 * 60 * 60 * 1000);
    db.prepare(`
      INSERT OR IGNORE INTO faction_seasons (id, season_number, title, status, starts_at, ends_at, winning_faction_id, created_at)
      VALUES (?, 1, 'Temporada I — Guerra do Éter Partido', 'active', ?, ?, '', ?)
    `).run(seasonId, ts, endsAt, ts);
  }

  const insSector = db.prepare(`
    INSERT OR IGNORE INTO faction_sectors (
      sector_id, planet_id, name, region_label, tier, bonus_type, bonus_label,
      controlling_faction_id, controlling_clan_id, controlling_clan_tag, controlling_clan_name,
      capture_threshold, is_contested, last_captured_at, updated_at
    ) VALUES (?, ?, ?, ?, ?, ?, ?, ?, '', '', '', ?, ?, '', ?)
  `);
  const insInf = db.prepare(`
    INSERT OR IGNORE INTO faction_sector_influence (season_id, sector_id, faction_id, influence_points, updated_at)
    VALUES (?, ?, ?, ?, ?)
  `);

  const seedTx = db.transaction(() => {
    for (const sec of INITIAL_GALACTIC_SECTORS) {
      const isNeutral = sec.initialFactionId === 'neutral';
      insSector.run(
        sec.sectorId,
        sec.planetId,
        sec.name,
        sec.regionLabel,
        sec.tier,
        sec.bonusType,
        sec.bonusLabel,
        sec.initialFactionId,
        sec.captureThreshold,
        isNeutral ? 1 : 0,
        ts,
      );
      for (const f of OFFICIAL_FACTIONS) {
        const pts = (!isNeutral && f.factionId === sec.initialFactionId) ? sec.seedInfluence : 0;
        insInf.run(seasonId, sec.sectorId, f.factionId, pts, ts);
      }
    }
  });
  seedTx();
}

export function createFactionConflictStore(
  db,
  {
    now = () => Date.now(),
    factionSwitchCooldownMs = DEFAULT_FACTION_SWITCH_COOLDOWN_MS,
    clanFactionCooldownMs = DEFAULT_CLAN_FACTION_COOLDOWN_MS,
  } = {},
) {
  ensureFactionConflictSchema(db, now());

  const st = {
    getActiveSeason: db.prepare(`SELECT * FROM faction_seasons WHERE status = 'active' ORDER BY season_number DESC LIMIT 1`),
    listSectors: db.prepare(`SELECT * FROM faction_sectors ORDER BY tier ASC, sector_id ASC`),
    findSector: db.prepare(`SELECT * FROM faction_sectors WHERE sector_id = ?`),
    listSectorInfluences: db.prepare(`
      SELECT faction_id, influence_points
      FROM faction_sector_influence
      WHERE season_id = ? AND sector_id = ?
      ORDER BY influence_points DESC, faction_id ASC
    `),
    listAllSeasonInfluences: db.prepare(`
      SELECT sector_id, faction_id, influence_points
      FROM faction_sector_influence
      WHERE season_id = ?
    `),
    upsertSectorInfluence: db.prepare(`
      INSERT INTO faction_sector_influence (season_id, sector_id, faction_id, influence_points, updated_at)
      VALUES (?, ?, ?, ?, ?)
      ON CONFLICT(season_id, sector_id, faction_id) DO UPDATE SET
        influence_points = faction_sector_influence.influence_points + excluded.influence_points,
        updated_at = excluded.updated_at
    `),
    updateSectorControl: db.prepare(`
      UPDATE faction_sectors
      SET controlling_faction_id = ?,
          controlling_clan_id = ?,
          controlling_clan_tag = ?,
          controlling_clan_name = ?,
          is_contested = ?,
          last_captured_at = CASE WHEN ? != '' THEN ? ELSE last_captured_at END,
          updated_at = ?
      WHERE sector_id = ?
    `),
    updateSectorContested: db.prepare(`
      UPDATE faction_sectors SET is_contested = ?, updated_at = ? WHERE sector_id = ?
    `),
    getPlayerFaction: db.prepare(`SELECT * FROM player_factions WHERE account_id = ?`),
    upsertPlayerFaction: db.prepare(`
      INSERT INTO player_factions (account_id, faction_id, hero_name, season_merit, lifetime_merit, contributions_count, sectors_captured, pledged_at, last_switched_at, updated_at)
      VALUES (?, ?, ?, 0, 0, 0, 0, ?, '', ?)
      ON CONFLICT(account_id) DO UPDATE SET
        faction_id = excluded.faction_id,
        hero_name = CASE WHEN excluded.hero_name != '' THEN excluded.hero_name ELSE player_factions.hero_name END,
        last_switched_at = excluded.updated_at,
        updated_at = excluded.updated_at
    `),
    addPlayerMerit: db.prepare(`
      UPDATE player_factions
      SET hero_name = CASE WHEN ? != '' THEN ? ELSE hero_name END,
          season_merit = season_merit + ?,
          lifetime_merit = lifetime_merit + ?,
          contributions_count = contributions_count + 1,
          sectors_captured = sectors_captured + ?,
          updated_at = ?
      WHERE account_id = ?
    `),
    insertContribution: db.prepare(`
      INSERT INTO faction_contributions (
        season_id, sector_id, account_id, hero_name, faction_id, clan_id,
        action_type, influence_delta, merit_awarded, sovereigns_spent, created_at
      ) VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?)
    `),
    countFactionMembers: db.prepare(`
      SELECT faction_id, COUNT(*) AS cnt FROM player_factions GROUP BY faction_id
    `),
    countFactionClans: db.prepare(`
      SELECT faction_id, COUNT(*) AS cnt FROM clans GROUP BY faction_id
    `),
    topCommanders: db.prepare(`
      SELECT pf.*, a.username, cm.clan_id, c.tag AS clan_tag
      FROM player_factions pf
      JOIN accounts a ON a.id = pf.account_id
      LEFT JOIN clan_members cm ON cm.account_id = pf.account_id
      LEFT JOIN clans c ON c.id = cm.clan_id
      WHERE (? = '' OR pf.faction_id = ?)
      ORDER BY pf.season_merit DESC, pf.sectors_captured DESC, pf.contributions_count DESC
      LIMIT ?
    `),
    findMemberByAccount: db.prepare(`SELECT * FROM clan_members WHERE account_id = ?`),
    findClanById: db.prepare(`SELECT * FROM clans WHERE id = ?`),
    countClanMembers: db.prepare(`SELECT COUNT(*) AS cnt FROM clan_members WHERE clan_id = ?`),
    recalcClanTerritories: db.prepare(`
      UPDATE clans
      SET territories_held = (
        SELECT COUNT(*) FROM faction_sectors s WHERE s.controlling_clan_id = clans.id
      )
    `),
    updateClanFaction: db.prepare(`
      UPDATE clans SET faction_id = ?, faction_changed_at = ?, updated_at = ? WHERE id = ?
    `),
    addClanWarProgress: db.prepare(`
      UPDATE clans
      SET war_points = war_points + ?,
          xp = ?,
          level = ?,
          max_members = ?,
          updated_at = ?
      WHERE id = ?
    `),
    adjustClanTreasury: db.prepare(`
      UPDATE clans SET treasury_sovereigns = treasury_sovereigns + ?, updated_at = ? WHERE id = ?
    `),
    addClanWarResult: db.prepare(`
      UPDATE clans
      SET war_points = war_points + ?,
          war_wins = war_wins + ?,
          war_losses = war_losses + ?,
          treasury_sovereigns = treasury_sovereigns + ?,
          xp = ?,
          level = ?,
          max_members = ?,
          updated_at = ?
      WHERE id = ?
    `),
    addMemberContribXp: db.prepare(`
      UPDATE clan_members SET contribution_xp = contribution_xp + ?, last_seen_at = ? WHERE clan_id = ? AND account_id = ?
    `),
    listClanLeaderboard: db.prepare(`
      SELECT c.*,
             (SELECT COUNT(*) FROM clan_members m WHERE m.clan_id = c.id) AS member_count
      FROM clans c
      WHERE (? = '' OR c.faction_id = ?)
      ORDER BY c.war_points DESC, c.territories_held DESC, c.war_wins DESC, c.level DESC, c.xp DESC
      LIMIT ?
    `),
    insertClanActivity: db.prepare(`
      INSERT INTO clan_activity_log (clan_id, event_type, actor_name, summary, created_at)
      VALUES (?, ?, ?, ?, ?)
    `),
    listClanActivity: db.prepare(`
      SELECT * FROM clan_activity_log WHERE clan_id = ? ORDER BY id DESC LIMIT ?
    `),
    insertSystemChat: db.prepare(`
      INSERT INTO chat_messages (
        channel, clan_id, sender_account_id, sender_name, sender_clan_tag, sender_clan_role,
        sender_level, message, trade_item_id, trade_item_name, trade_price, is_system, created_at
      ) VALUES (?, ?, 'system', 'SISTEMA', '', 'system', 0, ?, '', '', 0, 1, ?)
    `),
    findWarById: db.prepare(`SELECT * FROM clan_wars WHERE id = ?`),
    findPairOpenWar: db.prepare(`
      SELECT * FROM clan_wars
      WHERE status IN ('pending', 'active')
        AND ((attacker_clan_id = ? AND defender_clan_id = ?) OR (attacker_clan_id = ? AND defender_clan_id = ?))
      LIMIT 1
    `),
    countOpenWarsForClan: db.prepare(`
      SELECT COUNT(*) AS cnt FROM clan_wars
      WHERE status IN ('pending', 'active') AND (attacker_clan_id = ? OR defender_clan_id = ?)
    `),
    findActiveWarsForClan: db.prepare(`
      SELECT * FROM clan_wars
      WHERE status = 'active' AND (attacker_clan_id = ? OR defender_clan_id = ?)
      ORDER BY id DESC
    `),
    listExpiredActiveWars: db.prepare(`
      SELECT * FROM clan_wars WHERE status = 'active' AND ends_at != '' AND ends_at <= ?
    `),
    listWarsWithClans: db.prepare(`
      SELECT w.*,
             a.name AS attacker_name, a.tag AS attacker_tag, a.emblem_id AS attacker_emblem,
             d.name AS defender_name, d.tag AS defender_tag, d.emblem_id AS defender_emblem
      FROM clan_wars w
      JOIN clans a ON a.id = w.attacker_clan_id
      JOIN clans d ON d.id = w.defender_clan_id
      WHERE (? = '' OR w.attacker_clan_id = ? OR w.defender_clan_id = ?)
      ORDER BY
        CASE w.status WHEN 'active' THEN 0 WHEN 'pending' THEN 1 ELSE 2 END ASC,
        w.id DESC
      LIMIT ?
    `),
    insertWar: db.prepare(`
      INSERT INTO clan_wars (
        season_id, attacker_clan_id, defender_clan_id, attacker_faction_id, defender_faction_id,
        status, wager_sovereigns, target_score, attacker_score, defender_score, winner_clan_id,
        declared_by_account_id, accepted_by_account_id, starts_at, ends_at, finished_at, created_at
      ) VALUES (?, ?, ?, ?, ?, 'pending', ?, ?, 0, 0, '', ?, '', '', ?, '', ?)
    `),
    acceptWar: db.prepare(`
      UPDATE clan_wars
      SET status = 'active', accepted_by_account_id = ?, starts_at = ?, ends_at = ?
      WHERE id = ?
    `),
    declineWar: db.prepare(`
      UPDATE clan_wars SET status = 'declined', finished_at = ? WHERE id = ?
    `),
    updateWarScores: db.prepare(`
      UPDATE clan_wars SET attacker_score = ?, defender_score = ? WHERE id = ?
    `),
    finishWar: db.prepare(`
      UPDATE clan_wars
      SET status = 'finished', attacker_score = ?, defender_score = ?, winner_clan_id = ?, finished_at = ?
      WHERE id = ?
    `),
  };

  function postGlobalSystem(text) {
    st.insertSystemChat.run('chat', null, sanitizeText(text, 280), nowIso(now()));
  }

  function postClanSystem(clanId, text) {
    if (!clanId) return;
    st.insertSystemChat.run('clan', clanId, sanitizeText(text, 280), nowIso(now()));
  }

  function logClanActivity(clanId, eventType, actorName, summary) {
    if (!clanId) return;
    st.insertClanActivity.run(clanId, eventType, sanitizeText(actorName, 40), sanitizeText(summary, 240), nowIso(now()));
  }

  function awardClanXpAndWarPoints(clanId, xpDelta, warPointsDelta) {
    const clan = st.findClanById.get(clanId);
    if (!clan) return null;
    const newXp = Math.max(0, clan.xp + Math.max(0, Math.floor(xpDelta)));
    const newLv = computeClanLevelFromXp(newXp);
    const newMax = maxMembersForClanLevel(newLv);
    st.addClanWarProgress.run(Math.max(0, Math.floor(warPointsDelta)), newXp, newLv, newMax, nowIso(now()), clanId);
    return { leveledUp: newLv > clan.level, newLevel: newLv, newXp };
  }

  function finalizeWar(warRow, attackerScore, defenderScore) {
    const ts = nowIso(now());
    const attacker = st.findClanById.get(warRow.attacker_clan_id);
    const defender = st.findClanById.get(warRow.defender_clan_id);
    const wager = Math.max(0, Number(warRow.wager_sovereigns) || 0);

    let winnerClanId = '';
    let loserClanId = '';
    if (attackerScore > defenderScore) {
      winnerClanId = warRow.attacker_clan_id;
      loserClanId = warRow.defender_clan_id;
    } else if (defenderScore > attackerScore) {
      winnerClanId = warRow.defender_clan_id;
      loserClanId = warRow.attacker_clan_id;
    }

    st.finishWar.run(attackerScore, defenderScore, winnerClanId, ts, warRow.id);

    if (winnerClanId) {
      const winner = winnerClanId === attacker?.id ? attacker : defender;
      const loser = loserClanId === attacker?.id ? attacker : defender;
      if (winner) {
        const wXp = winner.xp + WAR_WIN_XP_REWARD;
        const wLv = computeClanLevelFromXp(wXp);
        st.addClanWarResult.run(
          WAR_WIN_POINTS_REWARD, 1, 0, wager * 2,
          wXp, wLv, maxMembersForClanLevel(wLv), ts, winner.id,
        );
      }
      if (loser) {
        const lXp = loser.xp + WAR_LOSS_XP_REWARD;
        const lLv = computeClanLevelFromXp(lXp);
        st.addClanWarResult.run(
          WAR_LOSS_POINTS_REWARD, 0, 1, 0,
          lXp, lLv, maxMembersForClanLevel(lLv), ts, loser.id,
        );
      }
      const winLabel = winner ? `[${winner.tag}] ${winner.name}` : winnerClanId;
      const loseLabel = loser ? `[${loser.tag}] ${loser.name}` : loserClanId;
      const prizeTxt = wager > 0 ? ` Prêmio do cofre: +${wager * 2} Soberanos!` : '';
      const msg = `⚔ GUERRA ENCERRADA! ${winLabel} venceu ${loseLabel} (${attackerScore} × ${defenderScore}).${prizeTxt}`;
      postGlobalSystem(msg);
      postClanSystem(warRow.attacker_clan_id, msg);
      postClanSystem(warRow.defender_clan_id, msg);
      logClanActivity(winnerClanId, 'war_won', 'GUERRA', `Vitória contra ${loseLabel} (${attackerScore} × ${defenderScore}).`);
      logClanActivity(loserClanId, 'war_lost', 'GUERRA', `Derrota frente a ${winLabel} (${attackerScore} × ${defenderScore}).`);
    } else {
      // Empate: devolve aposta do escrow para ambos os cofres
      if (wager > 0) {
        st.adjustClanTreasury.run(wager, ts, warRow.attacker_clan_id);
        st.adjustClanTreasury.run(wager, ts, warRow.defender_clan_id);
      }
      const msg = `⚔ GUERRA EMPATADA! [${attacker?.tag || '?'}] × [${defender?.tag || '?'}] terminou em ${attackerScore} × ${defenderScore}.`;
      postClanSystem(warRow.attacker_clan_id, msg);
      postClanSystem(warRow.defender_clan_id, msg);
      logClanActivity(warRow.attacker_clan_id, 'war_draw', 'GUERRA', msg);
      logClanActivity(warRow.defender_clan_id, 'war_draw', 'GUERRA', msg);
    }

    return winnerClanId;
  }

  function resolveExpiredWars() {
    const expired = st.listExpiredActiveWars.all(nowIso(now()));
    if (!expired.length) return 0;
    const tx = db.transaction(() => {
      for (const w of expired) {
        finalizeWar(w, w.attacker_score, w.defender_score);
      }
    });
    tx();
    return expired.length;
  }

  function formatSector(row, infRows) {
    const byFaction = new Map(infRows.map((r) => [r.faction_id, Number(r.influence_points) || 0]));
    let totalInfluence = 0;
    for (const f of OFFICIAL_FACTIONS) totalInfluence += byFaction.get(f.factionId) || 0;

    const influences = OFFICIAL_FACTIONS.map((f) => {
      const pts = byFaction.get(f.factionId) || 0;
      return {
        factionId: f.factionId,
        factionName: f.name,
        shortTag: f.shortTag,
        accentHex: f.accentHex,
        points: pts,
        percent: totalInfluence > 0 ? Math.round((pts / totalInfluence) * 1000) / 10 : 0,
      };
    }).sort((a, b) => b.points - a.points);

    const ctrlFaction = OFFICIAL_FACTION_MAP.get(row.controlling_faction_id);
    return {
      sectorId: row.sector_id,
      planetId: row.planet_id,
      name: row.name,
      regionLabel: row.region_label,
      tier: row.tier,
      bonusType: row.bonus_type,
      bonusLabel: row.bonus_label,
      controllingFactionId: row.controlling_faction_id,
      controllingFactionName: ctrlFaction ? ctrlFaction.name : 'Zona Neutra',
      controllingFactionHex: ctrlFaction ? ctrlFaction.accentHex : '#90A4AE',
      controllingClanId: row.controlling_clan_id || '',
      controllingClanTag: row.controlling_clan_tag || '',
      controllingClanName: row.controlling_clan_name || '',
      captureThreshold: row.capture_threshold,
      totalInfluence,
      isContested: row.is_contested === 1,
      lastCapturedAt: row.last_captured_at || '',
      influences,
    };
  }

  function formatWar(row) {
    const aFac = OFFICIAL_FACTION_MAP.get(row.attacker_faction_id);
    const dFac = OFFICIAL_FACTION_MAP.get(row.defender_faction_id);
    return {
      warId: row.id,
      seasonId: row.season_id,
      status: row.status,
      attackerClanId: row.attacker_clan_id,
      attackerName: row.attacker_name,
      attackerTag: row.attacker_tag,
      attackerEmblemId: row.attacker_emblem,
      attackerFactionId: row.attacker_faction_id,
      attackerFactionName: aFac ? aFac.name : row.attacker_faction_id,
      defenderClanId: row.defender_clan_id,
      defenderName: row.defender_name,
      defenderTag: row.defender_tag,
      defenderEmblemId: row.defender_emblem,
      defenderFactionId: row.defender_faction_id,
      defenderFactionName: dFac ? dFac.name : row.defender_faction_id,
      wagerSovereigns: row.wager_sovereigns,
      targetScore: row.target_score,
      attackerScore: row.attacker_score,
      defenderScore: row.defender_score,
      winnerClanId: row.winner_clan_id || '',
      startsAt: row.starts_at || '',
      endsAt: row.ends_at || '',
      finishedAt: row.finished_at || '',
      createdAt: row.created_at,
    };
  }

  function formatLeaderboardClan(row, rank) {
    const fac = OFFICIAL_FACTION_MAP.get(row.faction_id);
    return {
      rank,
      clanId: row.id,
      name: row.name,
      tag: row.tag,
      emblemId: row.emblem_id,
      accentHex: row.accent_hex,
      factionId: row.faction_id || 'terran_union',
      factionName: fac ? fac.name : 'União de Terra Nova',
      factionHex: fac ? fac.accentHex : '#4CC9F0',
      level: row.level,
      xp: row.xp,
      nextLevelXp: xpRequiredForNextClanLevel(row.level),
      memberCount: Number(row.member_count ?? st.countClanMembers.get(row.id)?.cnt ?? 0),
      maxMembers: row.max_members,
      treasurySovereigns: row.treasury_sovereigns,
      warPoints: row.war_points || 0,
      warWins: row.war_wins || 0,
      warLosses: row.war_losses || 0,
      territoriesHeld: row.territories_held || 0,
      recruitmentMode: row.recruitment_mode,
    };
  }

  // -------------------- OVERVIEW & SETORES --------------------
  function getOverview(auth) {
    resolveExpiredWars();
    const season = st.getActiveSeason.get();
    const sectorsRaw = st.listSectors.all();
    const allInf = season ? st.listAllSeasonInfluences.all(season.id) : [];

    const infBySector = new Map();
    const totalInfByFaction = new Map();
    for (const row of allInf) {
      if (!infBySector.has(row.sector_id)) infBySector.set(row.sector_id, []);
      infBySector.get(row.sector_id).push(row);
      totalInfByFaction.set(row.faction_id, (totalInfByFaction.get(row.faction_id) || 0) + Number(row.influence_points || 0));
    }

    const sectors = sectorsRaw.map((s) => formatSector(s, infBySector.get(s.sector_id) || []));
    const controlledCountByFaction = new Map();
    for (const s of sectorsRaw) {
      if (VALID_FACTION_IDS.has(s.controlling_faction_id)) {
        controlledCountByFaction.set(s.controlling_faction_id, (controlledCountByFaction.get(s.controlling_faction_id) || 0) + 1);
      }
    }

    const memberCountByFaction = new Map(st.countFactionMembers.all().map((r) => [r.faction_id, Number(r.cnt)]));
    const clanCountByFaction = new Map(st.countFactionClans.all().map((r) => [r.faction_id, Number(r.cnt)]));

    let grandTotalInf = 0;
    for (const f of OFFICIAL_FACTIONS) grandTotalInf += totalInfByFaction.get(f.factionId) || 0;

    const factions = OFFICIAL_FACTIONS.map((f) => {
      const totalInfluence = totalInfByFaction.get(f.factionId) || 0;
      const controlledSectors = controlledCountByFaction.get(f.factionId) || 0;
      return {
        factionId: f.factionId,
        shortTag: f.shortTag,
        name: f.name,
        nameEn: f.nameEn,
        accentHex: f.accentHex,
        motto: f.motto,
        perkBadge: f.perkBadge,
        perkDescription: f.perkDescription,
        totalInfluence,
        dominancePercent: grandTotalInf > 0 ? Math.round((totalInfluence / grandTotalInf) * 1000) / 10 : 0,
        controlledSectors,
        memberCount: memberCountByFaction.get(f.factionId) || 0,
        clanCount: clanCountByFaction.get(f.factionId) || 0,
      };
    }).sort((a, b) => b.controlledSectors - a.controlledSectors || b.totalInfluence - a.totalInfluence);

    let playerProfile = {
      hasPledged: false,
      factionId: '',
      factionName: '',
      seasonMerit: 0,
      lifetimeMerit: 0,
      contributionsCount: 0,
      sectorsCaptured: 0,
      rankId: WAR_RANKS[0].id,
      rankLabel: WAR_RANKS[0].label,
      nextRankMerit: WAR_RANKS[1].minMerit,
      clanFactionId: '',
      hasClanSynergy: false,
      switchCooldownRemainingSec: 0,
    };

    if (auth) {
      const pf = st.getPlayerFaction.get(auth.account.id);
      const mem = st.findMemberByAccount.get(auth.account.id);
      const myClan = mem ? st.findClanById.get(mem.clan_id) : null;
      const clanFactionId = myClan ? (myClan.faction_id || 'terran_union') : '';

      if (pf) {
        const fac = OFFICIAL_FACTION_MAP.get(pf.faction_id);
        const rankInfo = computeWarRank(pf.season_merit);
        let cdSec = 0;
        if (pf.last_switched_at) {
          const elapsed = now() - Date.parse(pf.last_switched_at);
          if (elapsed < factionSwitchCooldownMs) {
            cdSec = Math.ceil((factionSwitchCooldownMs - elapsed) / 1000);
          }
        }
        playerProfile = {
          hasPledged: true,
          factionId: pf.faction_id,
          factionName: fac ? fac.name : pf.faction_id,
          seasonMerit: pf.season_merit,
          lifetimeMerit: pf.lifetime_merit,
          contributionsCount: pf.contributions_count,
          sectorsCaptured: pf.sectors_captured,
          rankId: rankInfo.rankId,
          rankLabel: rankInfo.rankLabel,
          nextRankMerit: rankInfo.nextRankMerit,
          clanFactionId,
          hasClanSynergy: !!clanFactionId && clanFactionId === pf.faction_id,
          switchCooldownRemainingSec: Math.max(0, cdSec),
        };
      } else {
        playerProfile.clanFactionId = clanFactionId;
      }
    }

    const topClans = st.listClanLeaderboard.all('', '', 10).map((r, i) => formatLeaderboardClan(r, i + 1));

    return {
      status: 200,
      body: {
        ok: true,
        season: season
          ? {
            seasonId: season.id,
            seasonNumber: season.season_number,
            title: season.title,
            status: season.status,
            startsAt: season.starts_at,
            endsAt: season.ends_at,
          }
          : null,
        factions,
        sectors,
        playerProfile,
        topClans,
      },
    };
  }

  function getSectors() {
    const season = st.getActiveSeason.get();
    const sectorsRaw = st.listSectors.all();
    const allInf = season ? st.listAllSeasonInfluences.all(season.id) : [];
    const infBySector = new Map();
    for (const row of allInf) {
      if (!infBySector.has(row.sector_id)) infBySector.set(row.sector_id, []);
      infBySector.get(row.sector_id).push(row);
    }
    return {
      status: 200,
      body: {
        ok: true,
        seasonId: season?.id || '',
        sectors: sectorsRaw.map((s) => formatSector(s, infBySector.get(s.sector_id) || [])),
      },
    };
  }

  function pledgeFaction(auth, body = {}) {
    const rawFaction = String(body.factionId || '').trim();
    const factionId = normalizeFactionId(rawFaction, '');
    if (!factionId || !VALID_FACTION_IDS.has(factionId)) {
      return { status: 400, body: { ok: false, code: 'invalid_faction', error: 'Facção inválida. Escolha uma das 5 facções oficiais.' } };
    }

    const existing = st.getPlayerFaction.get(auth.account.id);
    const nowMs = now();
    if (existing && existing.faction_id === factionId) {
      const ov = getOverview(auth);
      return { status: 200, body: { ...ov.body, message: 'Você já jurou lealdade a esta facção.' } };
    }
    if (existing && existing.last_switched_at && factionSwitchCooldownMs > 0) {
      const elapsed = nowMs - Date.parse(existing.last_switched_at);
      if (elapsed < factionSwitchCooldownMs) {
        const remMin = Math.max(1, Math.ceil((factionSwitchCooldownMs - elapsed) / 60000));
        return {
          status: 429,
          body: {
            ok: false,
            code: 'faction_switch_cooldown',
            error: `Aguarde ${remMin} min antes de trocar novamente de facção.`,
            retryAfterSec: Math.ceil((factionSwitchCooldownMs - elapsed) / 1000),
          },
        };
      }
    }

    const heroName = sanitizeText(body.heroName, 32) || auth.account.display_name || auth.account.username;
    const ts = nowIso(nowMs);
    if (!existing) {
      db.prepare(`
        INSERT INTO player_factions (account_id, faction_id, hero_name, season_merit, lifetime_merit, contributions_count, sectors_captured, pledged_at, last_switched_at, updated_at)
        VALUES (?, ?, ?, 0, 0, 0, 0, ?, '', ?)
      `).run(auth.account.id, factionId, heroName, ts, ts);
    } else {
      st.upsertPlayerFaction.run(auth.account.id, factionId, heroName, ts, ts);
    }

    const fac = OFFICIAL_FACTION_MAP.get(factionId);
    const ov = getOverview(auth);
    return {
      status: 200,
      body: {
        ...ov.body,
        message: `Lealdade jurada à ${fac.name}! (${fac.perkBadge})`,
      },
    };
  }

  function contributeToSector(auth, sectorId, body = {}) {
    const sector = st.findSector.get(sectorId);
    if (!sector) {
      return { status: 404, body: { ok: false, code: 'sector_not_found', error: 'Setor galáctico não encontrado.' } };
    }
    const season = st.getActiveSeason.get();
    if (!season) {
      return { status: 409, body: { ok: false, code: 'no_active_season', error: 'Nenhuma temporada de conflito ativa.' } };
    }

    let pf = st.getPlayerFaction.get(auth.account.id);
    const heroName = sanitizeText(body.heroName, 32) || auth.account.display_name || auth.account.username;
    const nowMs = now();
    const ts = nowIso(nowMs);

    // Se o jogador ainda não jurou facção, aceita factionId opcional ou usa a do seu Clã
    if (!pf) {
      const mem = st.findMemberByAccount.get(auth.account.id);
      const myClan = mem ? st.findClanById.get(mem.clan_id) : null;
      const autoFaction = normalizeFactionId(body.factionId || myClan?.faction_id || '', '');
      if (!autoFaction) {
        return {
          status: 409,
          body: { ok: false, code: 'faction_required', error: 'Jure lealdade a uma das 5 Facções antes de lutar por um setor.' },
        };
      }
      db.prepare(`
        INSERT INTO player_factions (account_id, faction_id, hero_name, season_merit, lifetime_merit, contributions_count, sectors_captured, pledged_at, last_switched_at, updated_at)
        VALUES (?, ?, ?, 0, 0, 0, 0, ?, '', ?)
      `).run(auth.account.id, autoFaction, heroName, ts, ts);
      pf = st.getPlayerFaction.get(auth.account.id);
    }

    const actionType = String(body.actionType || 'skirmish').trim().toLowerCase();
    const actionDef = CONTRIBUTION_ACTIONS[actionType];
    if (!actionDef) {
      return {
        status: 400,
        body: { ok: false, code: 'invalid_action', error: 'Ação de guerra inválida. Use skirmish, boss_kill, fleet_clear, pvp_win, raid ou supply_drop.' },
      };
    }

    let baseInfluence = actionDef.baseInfluence;
    let baseMerit = actionDef.baseMerit;
    let sovereignsSpent = 0;

    if (actionType === 'supply_drop') {
      const amt = Math.floor(Number(body.sovereignsAmount) || 0);
      if (amt < 100 || amt > 25000) {
        return {
          status: 400,
          body: { ok: false, code: 'invalid_supply_amount', error: 'Envio de suprimentos deve ser entre 100 e 25.000 Soberanos.' },
        };
      }
      sovereignsSpent = amt;
      baseInfluence = Math.min(350, Math.max(20, Math.floor(amt / 5)));
      baseMerit = Math.min(260, Math.max(15, Math.floor(amt / 8)));
    }

    const mem = st.findMemberByAccount.get(auth.account.id);
    const clan = mem ? st.findClanById.get(mem.clan_id) : null;
    const hasSynergy = !!(clan && clan.faction_id === pf.faction_id);
    const mult = hasSynergy ? CLAN_FACTION_SYNERGY_MULTIPLIER : 1.0;

    const influenceDelta = Math.round(baseInfluence * mult);
    let meritAwarded = Math.round(baseMerit * mult);
    let sectorCaptured = false;
    let warBonusScoreApplied = 0;

    const tx = db.transaction(() => {
      st.upsertSectorInfluence.run(season.id, sector.sector_id, pf.faction_id, influenceDelta, ts);

      const infRows = st.listSectorInfluences.all(season.id, sector.sector_id);
      const leader = infRows[0];
      const runnerUp = infRows[1];
      const currentCtrlRow = infRows.find((r) => r.faction_id === sector.controlling_faction_id);
      const currentCtrlPts = currentCtrlRow ? Number(currentCtrlRow.influence_points) : 0;

      if (leader && leader.faction_id === pf.faction_id && leader.faction_id !== sector.controlling_faction_id) {
        const marginNeeded = sector.controlling_faction_id === 'neutral' ? 0 : SECTOR_CAPTURE_LEAD_MARGIN;
        if (leader.influence_points >= sector.capture_threshold && leader.influence_points >= currentCtrlPts + marginNeeded) {
          sectorCaptured = true;
          meritAwarded += SECTOR_CAPTURE_BONUS_MERIT;
          const capClanId = hasSynergy && clan ? clan.id : '';
          const capClanTag = hasSynergy && clan ? clan.tag : '';
          const capClanName = hasSynergy && clan ? clan.name : '';

          st.updateSectorControl.run(
            pf.faction_id, capClanId, capClanTag, capClanName,
            0, ts, ts, ts, sector.sector_id,
          );
          st.recalcClanTerritories.run();

          const fac = OFFICIAL_FACTION_MAP.get(pf.faction_id);
          const clanCredit = capClanTag ? ` liderado pelo Clã [${capClanTag}] ${capClanName}` : '';
          const msg = `⚑ SETOR CONQUISTADO! ${fac.name}${clanCredit} dominou ${sector.name} (${sector.bonusLabel})!`;
          postGlobalSystem(msg);
          if (capClanId) {
            awardClanXpAndWarPoints(capClanId, SECTOR_CAPTURE_BONUS_CLAN_XP, SECTOR_CAPTURE_BONUS_CLAN_WAR_POINTS);
            postClanSystem(capClanId, `★ Nosso Clã conquistou o setor ${sector.name} (+${SECTOR_CAPTURE_BONUS_CLAN_WAR_POINTS} Pts Guerra, +${SECTOR_CAPTURE_BONUS_CLAN_XP} XP)!`);
            logClanActivity(capClanId, 'sector_captured', heroName, `Conquistou ${sector.name} para ${fac.name}.`);
          }
        }
      }

      if (!sectorCaptured && leader) {
        const isContested = sector.controlling_faction_id === 'neutral'
          || (runnerUp && runnerUp.influence_points >= Math.max(150, leader.influence_points - 250))
          || (leader.faction_id !== sector.controlling_faction_id && leader.influence_points >= Math.floor(sector.capture_threshold * 0.75));
        st.updateSectorContested.run(isContested ? 1 : 0, ts, sector.sector_id);
      }

      st.addPlayerMerit.run(heroName, heroName, meritAwarded, meritAwarded, sectorCaptured ? 1 : 0, ts, auth.account.id);
      st.insertContribution.run(
        season.id, sector.sector_id, auth.account.id, heroName,
        pf.faction_id, clan ? clan.id : '', actionType,
        influenceDelta, meritAwarded, sovereignsSpent, ts,
      );

      if (clan) {
        const clanWarPts = Math.max(10, Math.floor(influenceDelta / 2));
        const clanXpGain = Math.max(15, Math.floor(meritAwarded / 2));
        awardClanXpAndWarPoints(clan.id, clanXpGain, clanWarPts);
        st.addMemberContribXp.run(clanXpGain, ts, clan.id, auth.account.id);

        // Bônus automático em guerras ativas do Clã
        const activeWars = st.findActiveWarsForClan.all(clan.id, clan.id);
        for (const w of activeWars) {
          const bonus = 20;
          const nextA = w.attacker_clan_id === clan.id ? w.attacker_score + bonus : w.attacker_score;
          const nextD = w.defender_clan_id === clan.id ? w.defender_score + bonus : w.defender_score;
          warBonusScoreApplied += bonus;
          if (nextA >= w.target_score || nextD >= w.target_score) {
            finalizeWar(w, nextA, nextD);
          } else {
            st.updateWarScores.run(nextA, nextD, w.id);
          }
        }
      }
    });
    tx();

    const updatedSectorRow = st.findSector.get(sector.sector_id);
    const updatedInf = st.listSectorInfluences.all(season.id, sector.sector_id);
    const ov = getOverview(auth);

    return {
      status: 200,
      body: {
        ...ov.body,
        contribution: {
          sectorId: sector.sector_id,
          actionType,
          influenceDelta,
          meritAwarded,
          sovereignsSpent,
          clanSynergyApplied: hasSynergy,
          sectorCaptured,
          warBonusScoreApplied,
        },
        updatedSector: formatSector(updatedSectorRow, updatedInf),
        message: sectorCaptured
          ? `⚑ VITÓRIA! ${sector.name} foi conquistado para sua facção! (+${influenceDelta} Inf. · +${meritAwarded} Mérito)`
          : `${actionDef.label} em ${sector.name}: +${influenceDelta} Influência · +${meritAwarded} Mérito${hasSynergy ? ' (Sinergia Clã +25%)' : ''}!`,
      },
    };
  }

  function getLeaderboard({ factionId = '', limit = 20 } = {}) {
    resolveExpiredWars();
    const facFilter = factionId ? normalizeFactionId(factionId, '') : '';
    const lim = Math.max(1, Math.min(50, Math.floor(Number(limit) || 20)));
    const ov = getOverview(null);
    const clans = st.listClanLeaderboard.all(facFilter, facFilter, lim).map((r, i) => formatLeaderboardClan(r, i + 1));
    const commanders = st.topCommanders.all(facFilter, facFilter, lim).map((r, i) => {
      const fac = OFFICIAL_FACTION_MAP.get(r.faction_id);
      const rk = computeWarRank(r.season_merit);
      return {
        rank: i + 1,
        accountId: r.account_id,
        heroName: r.hero_name || r.username,
        factionId: r.faction_id,
        factionName: fac ? fac.name : r.faction_id,
        factionHex: fac ? fac.accentHex : '#4CC9F0',
        clanTag: r.clan_tag || '',
        seasonMerit: r.season_merit,
        sectorsCaptured: r.sectors_captured,
        contributionsCount: r.contributions_count,
        rankId: rk.rankId,
        rankLabel: rk.rankLabel,
      };
    });

    return {
      status: 200,
      body: {
        ok: true,
        season: ov.body.season,
        factions: ov.body.factions,
        clans,
        commanders,
      },
    };
  }

  // -------------------- CLÃS: FACÇÃO, RANKING, ATIVIDADE & GUERRAS --------------------
  function setClanFaction(auth, body = {}) {
    const actor = st.findMemberByAccount.get(auth.account.id);
    if (!actor || actor.role !== 'leader') {
      return { status: 403, body: { ok: false, code: 'leader_only', error: 'Apenas o Líder pode alterar a Facção do Clã.' } };
    }
    const clan = st.findClanById.get(actor.clan_id);
    if (!clan) return { status: 404, body: { ok: false, code: 'clan_not_found', error: 'Clã não encontrado.' } };

    const factionId = normalizeFactionId(body.factionId, '');
    if (!factionId || !VALID_FACTION_IDS.has(factionId)) {
      return { status: 400, body: { ok: false, code: 'invalid_faction', error: 'Facção inválida.' } };
    }
    if (clan.faction_id === factionId) {
      const fac = OFFICIAL_FACTION_MAP.get(factionId);
      return { status: 200, body: { ok: true, factionId, factionName: fac.name, message: 'O Clã já está alinhado a esta Facção.' } };
    }

    resolveExpiredWars();
    const activeWars = st.findActiveWarsForClan.all(clan.id, clan.id);
    if (activeWars.length > 0) {
      return {
        status: 409,
        body: { ok: false, code: 'active_war_lock', error: 'Não é possível mudar a Facção do Clã durante uma Guerra ativa.' },
      };
    }

    const nowMs = now();
    if (clan.faction_changed_at && clanFactionCooldownMs > 0) {
      const elapsed = nowMs - Date.parse(clan.faction_changed_at);
      if (elapsed < clanFactionCooldownMs) {
        const remMin = Math.max(1, Math.ceil((clanFactionCooldownMs - elapsed) / 60000));
        return {
          status: 429,
          body: { ok: false, code: 'clan_faction_cooldown', error: `Aguarde ${remMin} min para realinhar a Facção do Clã.` },
        };
      }
    }

    const ts = nowIso(nowMs);
    const fac = OFFICIAL_FACTION_MAP.get(factionId);
    const tx = db.transaction(() => {
      st.updateClanFaction.run(factionId, ts, ts, clan.id);
      postClanSystem(clan.id, `⚑ ${actor.hero_name} alinhou o Clã [${clan.tag}] à facção ${fac.name}!`);
      logClanActivity(clan.id, 'faction_aligned', actor.hero_name, `Alinhou o Clã à facção ${fac.name}.`);
    });
    tx();

    return {
      status: 200,
      body: {
        ok: true,
        clanId: clan.id,
        factionId,
        factionName: fac.name,
        message: `Clã [${clan.tag}] agora combate pela ${fac.name}!`,
      },
    };
  }

  function getClanLeaderboard({ factionId = '', limit = 30 } = {}) {
    resolveExpiredWars();
    const facFilter = factionId ? normalizeFactionId(factionId, '') : '';
    const lim = Math.max(1, Math.min(60, Math.floor(Number(limit) || 30)));
    const clans = st.listClanLeaderboard.all(facFilter, facFilter, lim).map((r, i) => formatLeaderboardClan(r, i + 1));
    return { status: 200, body: { ok: true, clans } };
  }

  function getClanActivity(auth, { limit = 40 } = {}) {
    const actor = st.findMemberByAccount.get(auth.account.id);
    if (!actor) {
      return { status: 200, body: { ok: true, inClan: false, activities: [] } };
    }
    const lim = Math.max(1, Math.min(80, Math.floor(Number(limit) || 40)));
    const rows = st.listClanActivity.all(actor.clan_id, lim);
    return {
      status: 200,
      body: {
        ok: true,
        inClan: true,
        clanId: actor.clan_id,
        activities: rows.map((r) => ({
          id: r.id,
          eventType: r.event_type,
          actorName: r.actor_name,
          summary: r.summary,
          createdAt: r.created_at,
        })),
      },
    };
  }

  function listClanWars(auth, { scope = 'mine', limit = 30 } = {}) {
    resolveExpiredWars();
    const lim = Math.max(1, Math.min(50, Math.floor(Number(limit) || 30)));
    const mem = auth ? st.findMemberByAccount.get(auth.account.id) : null;
    const filterClanId = (scope === 'mine' && mem) ? mem.clan_id : '';
    const rows = st.listWarsWithClans.all(filterClanId, filterClanId, filterClanId, lim);
    return {
      status: 200,
      body: {
        ok: true,
        myClanId: mem ? mem.clan_id : '',
        wars: rows.map(formatWar),
      },
    };
  }

  function declareClanWar(auth, body = {}) {
    resolveExpiredWars();
    const actor = st.findMemberByAccount.get(auth.account.id);
    if (!actor || (actor.role !== 'leader' && actor.role !== 'officer')) {
      return { status: 403, body: { ok: false, code: 'forbidden', error: 'Apenas Líderes e Oficiais podem declarar Guerra de Clã.' } };
    }
    const attacker = st.findClanById.get(actor.clan_id);
    if (!attacker) return { status: 404, body: { ok: false, code: 'clan_not_found', error: 'Seu Clã não foi encontrado.' } };

    const defenderClanId = String(body.defenderClanId || '').trim();
    if (!defenderClanId || defenderClanId === attacker.id) {
      return { status: 400, body: { ok: false, code: 'invalid_target_clan', error: 'Selecione um Clã rival válido.' } };
    }
    const defender = st.findClanById.get(defenderClanId);
    if (!defender) {
      return { status: 404, body: { ok: false, code: 'target_clan_not_found', error: 'Clã rival não encontrado.' } };
    }

    const existingPair = st.findPairOpenWar.get(attacker.id, defender.id, defender.id, attacker.id);
    if (existingPair) {
      return { status: 409, body: { ok: false, code: 'war_already_open', error: 'Já existe uma Guerra ativa ou pendente entre esses dois Clãs.' } };
    }

    const openCount = Number(st.countOpenWarsForClan.get(attacker.id, attacker.id)?.cnt || 0);
    if (openCount >= MAX_CONCURRENT_CLAN_WARS) {
      return { status: 409, body: { ok: false, code: 'max_wars_reached', error: `Limite máximo de ${MAX_CONCURRENT_CLAN_WARS} guerras simultâneas atingido.` } };
    }

    const wager = Math.max(0, Math.min(MAX_WAR_WAGER_SOVEREIGNS, Math.floor(Number(body.wagerSovereigns) || 0)));
    if (wager > attacker.treasury_sovereigns) {
      return {
        status: 400,
        body: { ok: false, code: 'insufficient_treasury', error: `Cofre do Clã insuficiente para aposta de ${wager} Soberanos.` },
      };
    }

    const targetScore = Math.max(MIN_WAR_TARGET_SCORE, Math.min(MAX_WAR_TARGET_SCORE, Math.floor(Number(body.targetScore) || 500)));
    const durationHours = Math.max(MIN_WAR_DURATION_HOURS, Math.min(MAX_WAR_DURATION_HOURS, Math.floor(Number(body.durationHours) || 24)));

    const season = st.getActiveSeason.get();
    const nowMs = now();
    const ts = nowIso(nowMs);
    const tentativeEndsAt = nowIso(nowMs + durationHours * 3600 * 1000);

    let warId = 0;
    const tx = db.transaction(() => {
      const info = st.insertWar.run(
        season.id,
        attacker.id,
        defender.id,
        attacker.faction_id || 'terran_union',
        defender.faction_id || 'terran_union',
        wager,
        targetScore,
        auth.account.id,
        tentativeEndsAt,
        ts,
      );
      warId = Number(info.lastInsertRowid);
      const wagerTxt = wager > 0 ? ` · Aposta: ${wager} Sob.` : '';
      postClanSystem(attacker.id, `⚔ ${actor.hero_name} desafiou [${defender.tag}] ${defender.name} para Guerra (Meta: ${targetScore} pts${wagerTxt})!`);
      postClanSystem(defender.id, `⚔ DESAFIO DE GUERRA! [${attacker.tag}] ${attacker.name} declarou guerra (Meta: ${targetScore} pts${wagerTxt}). Líder/Oficial pode aceitar ou recusar.`);
      logClanActivity(attacker.id, 'war_declared', actor.hero_name, `Declarou guerra contra [${defender.tag}] ${defender.name}.`);
      logClanActivity(defender.id, 'war_challenged', actor.hero_name, `Recebeu desafio de guerra de [${attacker.tag}] ${attacker.name}.`);
    });
    tx();

    const row = st.listWarsWithClans.all(attacker.id, attacker.id, attacker.id, 10).find((w) => w.id === warId);
    return {
      status: 201,
      body: {
        ok: true,
        war: row ? formatWar(row) : null,
        message: `Desafio de Guerra enviado para [${defender.tag}] ${defender.name}!`,
      },
    };
  }

  function respondClanWar(auth, warId, body = {}) {
    resolveExpiredWars();
    const actor = st.findMemberByAccount.get(auth.account.id);
    if (!actor || (actor.role !== 'leader' && actor.role !== 'officer')) {
      return { status: 403, body: { ok: false, code: 'forbidden', error: 'Apenas Líderes e Oficiais podem responder a uma Guerra.' } };
    }
    const war = st.findWarById.get(Number(warId));
    if (!war || war.status !== 'pending') {
      return { status: 404, body: { ok: false, code: 'war_not_found', error: 'Desafio de guerra não encontrado ou já respondido.' } };
    }
    if (war.defender_clan_id !== actor.clan_id) {
      return { status: 403, body: { ok: false, code: 'not_defender', error: 'Somente o Clã desafiado pode aceitar ou recusar.' } };
    }

    const accept = body.accept === true;
    const nowMs = now();
    const ts = nowIso(nowMs);
    const attacker = st.findClanById.get(war.attacker_clan_id);
    const defender = st.findClanById.get(war.defender_clan_id);

    if (!accept) {
      const tx = db.transaction(() => {
        st.declineWar.run(ts, war.id);
        postClanSystem(war.attacker_clan_id, `⚑ [${defender?.tag || '?'}] recusou o desafio de guerra.`);
        postClanSystem(war.defender_clan_id, `⚑ ${actor.hero_name} recusou o desafio de guerra de [${attacker?.tag || '?'}].`);
        logClanActivity(war.defender_clan_id, 'war_declined', actor.hero_name, `Recusou guerra contra [${attacker?.tag || '?'}].`);
      });
      tx();
      return { status: 200, body: { ok: true, accepted: false, message: 'Desafio de Guerra recusado.' } };
    }

    const wager = Math.max(0, Number(war.wager_sovereigns) || 0);
    if (wager > 0) {
      if (!attacker || attacker.treasury_sovereigns < wager) {
        return { status: 409, body: { ok: false, code: 'attacker_insufficient_treasury', error: 'O Clã desafiante não possui mais Soberanos no cofre para a aposta.' } };
      }
      if (!defender || defender.treasury_sovereigns < wager) {
        return { status: 409, body: { ok: false, code: 'insufficient_treasury', error: `Seu Clã precisa de ${wager} Soberanos no cofre para aceitar a aposta.` } };
      }
    }

    // Recalcula ends_at a partir do aceite mantendo a duração solicitada
    const prevDurationMs = Math.max(
      MIN_WAR_DURATION_HOURS * 3600 * 1000,
      Math.min(MAX_WAR_DURATION_HOURS * 3600 * 1000, (Date.parse(war.ends_at) - Date.parse(war.created_at)) || 24 * 3600 * 1000),
    );
    const endsAt = nowIso(nowMs + prevDurationMs);

    const tx = db.transaction(() => {
      if (wager > 0) {
        st.adjustClanTreasury.run(-wager, ts, war.attacker_clan_id);
        st.adjustClanTreasury.run(-wager, ts, war.defender_clan_id);
      }
      st.acceptWar.run(auth.account.id, ts, endsAt, war.id);
      const msg = `⚔ GUERRA INICIADA! [${attacker.tag}] ${attacker.name} × [${defender.tag}] ${defender.name} (Meta: ${war.target_score} pts)!`;
      postGlobalSystem(msg);
      postClanSystem(war.attacker_clan_id, msg);
      postClanSystem(war.defender_clan_id, msg);
      logClanActivity(war.attacker_clan_id, 'war_started', actor.hero_name, `Guerra ativa contra [${defender.tag}] ${defender.name}!`);
      logClanActivity(war.defender_clan_id, 'war_started', actor.hero_name, `Guerra aceita contra [${attacker.tag}] ${attacker.name}!`);
    });
    tx();

    const updated = st.listWarsWithClans.all(defender.id, defender.id, defender.id, 10).find((w) => w.id === war.id);
    return {
      status: 200,
      body: {
        ok: true,
        accepted: true,
        war: updated ? formatWar(updated) : null,
        message: `⚔ Guerra iniciada contra [${attacker.tag}] ${attacker.name}!`,
      },
    };
  }

  function submitClanWarScore(auth, warId, body = {}) {
    resolveExpiredWars();
    const actor = st.findMemberByAccount.get(auth.account.id);
    if (!actor) {
      return { status: 403, body: { ok: false, code: 'not_in_clan', error: 'Você precisa pertencer a um Clã.' } };
    }
    const war = st.findWarById.get(Number(warId));
    if (!war) {
      return { status: 404, body: { ok: false, code: 'war_not_found', error: 'Guerra não encontrada.' } };
    }
    if (war.status !== 'active') {
      return { status: 409, body: { ok: false, code: 'war_not_active', error: 'Esta Guerra não está ativa.' } };
    }

    const isAttacker = war.attacker_clan_id === actor.clan_id;
    const isDefender = war.defender_clan_id === actor.clan_id;
    if (!isAttacker && !isDefender) {
      return { status: 403, body: { ok: false, code: 'not_participant', error: 'Seu Clã não participa desta Guerra.' } };
    }

    const actionType = String(body.actionType || 'skirmish').trim().toLowerCase();
    const actionDef = CONTRIBUTION_ACTIONS[actionType];
    if (!actionDef) {
      return { status: 400, body: { ok: false, code: 'invalid_action', error: 'Ação de combate inválida.' } };
    }

    const points = actionDef.warScore;
    const nextA = isAttacker ? war.attacker_score + points : war.attacker_score;
    const nextD = isDefender ? war.defender_score + points : war.defender_score;
    const finished = nextA >= war.target_score || nextD >= war.target_score;
    const ts = nowIso(now());

    let winnerClanId = '';
    const tx = db.transaction(() => {
      st.addMemberContribXp.run(points, ts, actor.clan_id, auth.account.id);
      if (finished) {
        winnerClanId = finalizeWar(war, nextA, nextD);
      } else {
        st.updateWarScores.run(nextA, nextD, war.id);
        postClanSystem(actor.clan_id, `⚔ ${actor.hero_name} marcou +${points} pts na Guerra (${actionDef.label})! Placar: ${nextA} × ${nextD}.`);
      }
    });
    tx();

    const updated = st.listWarsWithClans.all(actor.clan_id, actor.clan_id, actor.clan_id, 20).find((w) => w.id === war.id);
    return {
      status: 200,
      body: {
        ok: true,
        pointsAdded: points,
        warFinished: finished,
        winnerClanId,
        war: updated ? formatWar(updated) : null,
        message: finished
          ? (winnerClanId === actor.clan_id ? `★ VITÓRIA NA GUERRA! (+${points} pts)` : `Guerra encerrada (${nextA} × ${nextD}).`)
          : `+${points} pts registrados na Guerra (${nextA} × ${nextD})!`,
      },
    };
  }

  return {
    getOverview,
    getSectors,
    pledgeFaction,
    contributeToSector,
    getLeaderboard,
    setClanFaction,
    getClanLeaderboard,
    getClanActivity,
    listClanWars,
    declareClanWar,
    respondClanWar,
    submitClanWarScore,
    resolveExpiredWars,
    logClanActivity,
  };
}

// =============================================================================
// HTTP HANDLER (/api/factions/* e rotas estendidas de /api/clans/*)
// =============================================================================
async function readJsonBody(req, limit) {
  const declared = Number(req.headers['content-length'] || 0);
  if (declared > limit) throw Object.assign(new Error('Corpo grande demais.'), { status: 413, code: 'too_large' });
  const chunks = [];
  let total = 0;
  for await (const chunk of req) {
    total += chunk.length;
    if (total > limit) throw Object.assign(new Error('Corpo grande demais.'), { status: 413, code: 'too_large' });
    chunks.push(chunk);
  }
  const raw = Buffer.concat(chunks).toString('utf8');
  if (!raw) return {};
  try {
    const parsed = JSON.parse(raw);
    if (!parsed || typeof parsed !== 'object' || Array.isArray(parsed)) throw new Error('x');
    return parsed;
  } catch {
    throw Object.assign(new Error('JSON inválido.'), { status: 400, code: 'invalid_json' });
  }
}

function bearer(req) {
  const h = req.headers.authorization || '';
  const m = /^Bearer\s+([A-Za-z0-9_\-]{20,200})$/.exec(h);
  return m ? m[1] : null;
}

export function createFactionConflictHttpHandler(
  accountStore,
  conflictStore,
  { trustProxy = false, limiter = createRateLimiter() } = {},
) {
  function clientIp(req) {
    const remote = req.socket?.remoteAddress || 'unknown';
    if (LOOPBACK.has(remote)) {
      const real = String(req.headers['x-real-ip'] || '').trim();
      if (real && real.length <= 64) return real;
    }
    if (trustProxy) {
      const xff = String(req.headers['x-forwarded-for'] || '').split(',')[0].trim();
      if (xff) return xff;
    }
    return remote;
  }

  function send(res, status, body, extra = {}) {
    res.writeHead(status, {
      'Content-Type': 'application/json; charset=utf-8',
      'Cache-Control': 'no-store',
      ...CORS_HEADERS,
      ...extra,
    });
    res.end(JSON.stringify(body));
  }

  function isOwnedRoute(pathname) {
    if (pathname.startsWith('/api/factions')) return true;
    if (pathname === '/api/clans/faction') return true;
    if (pathname === '/api/clans/leaderboard') return true;
    if (pathname === '/api/clans/activity') return true;
    if (pathname === '/api/clans/wars' || pathname.startsWith('/api/clans/wars/')) return true;
    return false;
  }

  return async function handle(req, res, pathname, url) {
    if (!isOwnedRoute(pathname)) return false;

    const ip = clientIp(req);
    const token = bearer(req);
    const auth = token ? accountStore.authenticate(token) : null;
    const method = req.method;

    try {
      // Rotas públicas de leitura (também enriquecem se auth estiver presente)
      if (method === 'GET' && pathname === '/api/factions/overview') {
        const out = conflictStore.getOverview(auth);
        send(res, out.status, out.body);
        return true;
      }
      if (method === 'GET' && pathname === '/api/factions/sectors') {
        const out = conflictStore.getSectors();
        send(res, out.status, out.body);
        return true;
      }
      if (method === 'GET' && pathname === '/api/factions/leaderboard') {
        const out = conflictStore.getLeaderboard({
          factionId: url.searchParams.get('factionId') || '',
          limit: url.searchParams.get('limit') || 20,
        });
        send(res, out.status, out.body);
        return true;
      }
      if (method === 'GET' && pathname === '/api/clans/leaderboard') {
        const out = conflictStore.getClanLeaderboard({
          factionId: url.searchParams.get('factionId') || '',
          limit: url.searchParams.get('limit') || 30,
        });
        send(res, out.status, out.body);
        return true;
      }
      if (method === 'GET' && pathname === '/api/clans/wars') {
        const out = conflictStore.listClanWars(auth, {
          scope: url.searchParams.get('scope') || (auth ? 'mine' : 'all'),
          limit: url.searchParams.get('limit') || 30,
        });
        send(res, out.status, out.body);
        return true;
      }

      // A partir daqui, sessão Bearer obrigatória
      if (!auth) {
        send(res, 401, { ok: false, code: 'invalid_session', error: 'Faça login online para participar do Conflito de Facções e Guerras de Clã.' });
        return true;
      }

      if (method === 'POST' && pathname === '/api/factions/pledge') {
        const out = conflictStore.pledgeFaction(auth, await readJsonBody(req, MAX_CONFLICT_BODY));
        send(res, out.status, out.body);
        return true;
      }

      let m;
      if (method === 'POST' && (m = /^\/api\/factions\/sectors\/([^/]+)\/contribute$/.exec(pathname))) {
        const rl = limiter.hit(`faction-contrib:${auth.account.id}:${ip}`, 12, 60_000);
        if (!rl.allowed) {
          send(res, 429, {
            ok: false,
            code: 'rate_limited',
            error: `Limite de contribuições de guerra atingido. Aguarde ${rl.retryAfterSec}s.`,
            retryAfterSec: rl.retryAfterSec,
          }, { 'Retry-After': String(rl.retryAfterSec) });
          return true;
        }
        const out = conflictStore.contributeToSector(auth, decodeURIComponent(m[1]), await readJsonBody(req, MAX_CONFLICT_BODY));
        send(res, out.status, out.body);
        return true;
      }

      if (method === 'POST' && pathname === '/api/clans/faction') {
        const out = conflictStore.setClanFaction(auth, await readJsonBody(req, MAX_CONFLICT_BODY));
        send(res, out.status, out.body);
        return true;
      }

      if (method === 'GET' && pathname === '/api/clans/activity') {
        const out = conflictStore.getClanActivity(auth, {
          limit: url.searchParams.get('limit') || 40,
        });
        send(res, out.status, out.body);
        return true;
      }

      if (method === 'POST' && pathname === '/api/clans/wars/declare') {
        const rl = limiter.hit(`clan-war-declare:${auth.account.id}`, 6, 60 * 60 * 1000);
        if (!rl.allowed) {
          send(res, 429, { ok: false, code: 'rate_limited', error: 'Muitas declarações de guerra em sequência. Aguarde.' });
          return true;
        }
        const out = conflictStore.declareClanWar(auth, await readJsonBody(req, MAX_CONFLICT_BODY));
        send(res, out.status, out.body);
        return true;
      }

      if (method === 'POST' && (m = /^\/api\/clans\/wars\/(\d+)\/respond$/.exec(pathname))) {
        const out = conflictStore.respondClanWar(auth, Number(m[1]), await readJsonBody(req, MAX_CONFLICT_BODY));
        send(res, out.status, out.body);
        return true;
      }

      if (method === 'POST' && (m = /^\/api\/clans\/wars\/(\d+)\/score$/.exec(pathname))) {
        const rl = limiter.hit(`clan-war-score:${auth.account.id}:${ip}`, 15, 60_000);
        if (!rl.allowed) {
          send(res, 429, {
            ok: false,
            code: 'rate_limited',
            error: `Aguarde ${rl.retryAfterSec}s antes de registrar outro combate de guerra.`,
            retryAfterSec: rl.retryAfterSec,
          }, { 'Retry-After': String(rl.retryAfterSec) });
          return true;
        }
        const out = conflictStore.submitClanWarScore(auth, Number(m[1]), await readJsonBody(req, MAX_CONFLICT_BODY));
        send(res, out.status, out.body);
        return true;
      }

      send(res, 404, { ok: false, code: 'not_found', error: 'Rota de conflito de facções não encontrada.' });
      return true;
    } catch (err) {
      const status = err?.status || 500;
      send(res, status, { ok: false, code: err?.code || 'internal', error: status < 500 ? err.message : 'Erro interno.' });
      return true;
    }
  };
}
