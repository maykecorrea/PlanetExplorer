// =============================================================================
// Planet Discover — Sistema Global Online de Chat (Chat · Trade · Clan) & Clãs
// SQLite WAL (compartilha o banco de contas) + Bearer Auth + Rate Limit
// Rotas: /api/chat/* e /api/clans/*
// =============================================================================
import crypto from 'node:crypto';
import { CORS_HEADERS, createRateLimiter } from './account_store.mjs';

export const CHAT_CHANNELS = new Set(['chat', 'trade', 'clan']);
export const CLAN_ROLES = new Set(['member', 'veteran', 'officer', 'leader']);
export const RECRUITMENT_MODES = new Set(['open', 'approval', 'invite_only']);
export const VALID_EMBLEM_IDS = new Set([
  'crest_clan_solar_crown',
  'crest_clan_void_wolf',
  'crest_clan_nebula_phoenix',
  'crest_clan_aether_shield',
]);

export const MAX_CHAT_MESSAGE_LEN = 280;
export const MAX_CLAN_DESC_LEN = 240;
export const MAX_CLAN_MOTD_LEN = 180;
export const MAX_CLAN_LEVEL = 20;
export const PRESENCE_ONLINE_WINDOW_MS = 90 * 1000;

const CLAN_NAME_RE = /^[\p{L}\p{N} _\-'.]{3,28}$/u;
const CLAN_TAG_RE = /^[A-Z0-9]{2,5}$/;
const HEX_COLOR_RE = /^#[0-9A-Fa-f]{6}$/;
const MAX_SOCIAL_BODY = 32 * 1024;
const LOOPBACK = new Set(['127.0.0.1', '::1', '::ffff:127.0.0.1']);

const ROLE_WEIGHT = { member: 0, veteran: 1, officer: 2, leader: 3 };

export function maxMembersForClanLevel(level) {
  const lv = Math.max(1, Math.min(MAX_CLAN_LEVEL, Number(level) || 1));
  return Math.min(60, 30 + (lv - 1) * 2);
}

export function xpRequiredForNextClanLevel(level) {
  const lv = Math.max(1, Math.min(MAX_CLAN_LEVEL, Number(level) || 1));
  return 1000 * lv * lv;
}

export function computeClanLevelFromXp(totalXp) {
  let xp = Math.max(0, Math.floor(Number(totalXp) || 0));
  let level = 1;
  while (level < MAX_CLAN_LEVEL) {
    const need = xpRequiredForNextClanLevel(level);
    if (xp < need) break;
    xp -= need;
    level++;
  }
  return level;
}

export function sanitizeText(raw, maxLen) {
  const cleaned = String(raw ?? '')
    .replace(/[\r\n\t]+/g, ' ')
    .replace(/[\x00-\x1F\x7F]/g, '')
    .trim();
  return cleaned.slice(0, maxLen);
}

function nowIso(nowMs = Date.now()) {
  return new Date(nowMs).toISOString();
}

function newClanId() {
  return 'clan_' + crypto.randomBytes(8).toString('hex');
}

export const VALID_FACTION_IDS = new Set([
  'terran_union',
  'aqua_guild',
  'pyro_forge',
  'crystal_conclave',
  'nomad_freefolk',
]);
export const DEFAULT_FACTION_ID = 'terran_union';

function normalizeClanFactionId(raw) {
  const s = String(raw ?? '').trim().toLowerCase();
  if (VALID_FACTION_IDS.has(s)) return s;
  const mapEnum = {
    terranunion: 'terran_union',
    aquaguild: 'aqua_guild',
    pyroforge: 'pyro_forge',
    crystalconclave: 'crystal_conclave',
    nomadfreefolk: 'nomad_freefolk',
  };
  return mapEnum[s] || DEFAULT_FACTION_ID;
}

function addColumnIfMissing(db, tableName, columnName, columnDefSql) {
  const cols = db.prepare(`PRAGMA table_info(${tableName})`).all();
  if (!cols.some((c) => c.name === columnName)) {
    db.exec(`ALTER TABLE ${tableName} ADD COLUMN ${columnName} ${columnDefSql}`);
  }
}

export function ensureSocialSchema(db) {
  db.exec(`
    CREATE TABLE IF NOT EXISTS clans (
      id TEXT PRIMARY KEY,
      name TEXT NOT NULL,
      name_norm TEXT NOT NULL UNIQUE,
      tag TEXT NOT NULL,
      tag_norm TEXT NOT NULL UNIQUE,
      emblem_id TEXT NOT NULL DEFAULT 'crest_clan_solar_crown',
      accent_hex TEXT NOT NULL DEFAULT '#38E8FF',
      description TEXT NOT NULL DEFAULT '',
      motd TEXT NOT NULL DEFAULT '',
      recruitment_mode TEXT NOT NULL DEFAULT 'open',
      faction_id TEXT NOT NULL DEFAULT 'terran_union',
      faction_changed_at TEXT NOT NULL DEFAULT '',
      level INTEGER NOT NULL DEFAULT 1,
      xp INTEGER NOT NULL DEFAULT 0,
      treasury_sovereigns INTEGER NOT NULL DEFAULT 0,
      war_points INTEGER NOT NULL DEFAULT 0,
      war_wins INTEGER NOT NULL DEFAULT 0,
      war_losses INTEGER NOT NULL DEFAULT 0,
      territories_held INTEGER NOT NULL DEFAULT 0,
      max_members INTEGER NOT NULL DEFAULT 30,
      leader_account_id TEXT NOT NULL REFERENCES accounts(id),
      created_at TEXT NOT NULL,
      updated_at TEXT NOT NULL
    );

    CREATE TABLE IF NOT EXISTS clan_members (
      clan_id TEXT NOT NULL REFERENCES clans(id) ON DELETE CASCADE,
      account_id TEXT NOT NULL UNIQUE REFERENCES accounts(id) ON DELETE CASCADE,
      hero_name TEXT NOT NULL,
      role TEXT NOT NULL DEFAULT 'member',
      hero_level INTEGER NOT NULL DEFAULT 1,
      power_score INTEGER NOT NULL DEFAULT 100,
      contribution_xp INTEGER NOT NULL DEFAULT 0,
      donated_sovereigns INTEGER NOT NULL DEFAULT 0,
      joined_at TEXT NOT NULL,
      last_seen_at TEXT NOT NULL,
      PRIMARY KEY (clan_id, account_id)
    );
    CREATE INDEX IF NOT EXISTS idx_clan_members_clan ON clan_members(clan_id);

    CREATE TABLE IF NOT EXISTS clan_join_requests (
      id INTEGER PRIMARY KEY AUTOINCREMENT,
      clan_id TEXT NOT NULL REFERENCES clans(id) ON DELETE CASCADE,
      account_id TEXT NOT NULL REFERENCES accounts(id) ON DELETE CASCADE,
      hero_name TEXT NOT NULL,
      hero_level INTEGER NOT NULL DEFAULT 1,
      note TEXT NOT NULL DEFAULT '',
      status TEXT NOT NULL DEFAULT 'pending',
      created_at TEXT NOT NULL
    );
    CREATE INDEX IF NOT EXISTS idx_clan_join_requests_clan ON clan_join_requests(clan_id, status);

    CREATE TABLE IF NOT EXISTS clan_invites (
      id INTEGER PRIMARY KEY AUTOINCREMENT,
      clan_id TEXT NOT NULL REFERENCES clans(id) ON DELETE CASCADE,
      target_account_id TEXT NOT NULL REFERENCES accounts(id) ON DELETE CASCADE,
      invited_by_account_id TEXT NOT NULL,
      invited_by_name TEXT NOT NULL DEFAULT '',
      status TEXT NOT NULL DEFAULT 'pending',
      created_at TEXT NOT NULL
    );
    CREATE INDEX IF NOT EXISTS idx_clan_invites_target ON clan_invites(target_account_id, status);

    CREATE TABLE IF NOT EXISTS clan_activity_log (
      id INTEGER PRIMARY KEY AUTOINCREMENT,
      clan_id TEXT NOT NULL REFERENCES clans(id) ON DELETE CASCADE,
      event_type TEXT NOT NULL,
      actor_name TEXT NOT NULL DEFAULT '',
      summary TEXT NOT NULL,
      created_at TEXT NOT NULL
    );
    CREATE INDEX IF NOT EXISTS idx_clan_activity_clan ON clan_activity_log(clan_id, id DESC);

    CREATE TABLE IF NOT EXISTS chat_messages (
      id INTEGER PRIMARY KEY AUTOINCREMENT,
      channel TEXT NOT NULL,
      clan_id TEXT,
      sender_account_id TEXT NOT NULL,
      sender_name TEXT NOT NULL,
      sender_clan_tag TEXT NOT NULL DEFAULT '',
      sender_clan_role TEXT NOT NULL DEFAULT '',
      sender_level INTEGER NOT NULL DEFAULT 1,
      message TEXT NOT NULL,
      trade_item_id TEXT NOT NULL DEFAULT '',
      trade_item_name TEXT NOT NULL DEFAULT '',
      trade_price INTEGER NOT NULL DEFAULT 0,
      is_system INTEGER NOT NULL DEFAULT 0,
      created_at TEXT NOT NULL
    );
    CREATE INDEX IF NOT EXISTS idx_chat_channel_id ON chat_messages(channel, id);
    CREATE INDEX IF NOT EXISTS idx_chat_clan_id ON chat_messages(channel, clan_id, id);

    CREATE TABLE IF NOT EXISTS online_presence (
      account_id TEXT PRIMARY KEY,
      hero_name TEXT NOT NULL,
      location_label TEXT NOT NULL DEFAULT '',
      last_ping_at TEXT NOT NULL
    );
    CREATE INDEX IF NOT EXISTS idx_online_presence_ping ON online_presence(last_ping_at);
  `);

  // Migração aditiva segura para bancos SQLite existentes
  addColumnIfMissing(db, 'clans', 'faction_id', `TEXT NOT NULL DEFAULT 'terran_union'`);
  addColumnIfMissing(db, 'clans', 'faction_changed_at', `TEXT NOT NULL DEFAULT ''`);
  addColumnIfMissing(db, 'clans', 'war_points', `INTEGER NOT NULL DEFAULT 0`);
  addColumnIfMissing(db, 'clans', 'war_wins', `INTEGER NOT NULL DEFAULT 0`);
  addColumnIfMissing(db, 'clans', 'war_losses', `INTEGER NOT NULL DEFAULT 0`);
  addColumnIfMissing(db, 'clans', 'territories_held', `INTEGER NOT NULL DEFAULT 0`);
}

export function seedStarterClansIfEmpty(db, nowMs = Date.now()) {
  const existingCount = Number(db.prepare('SELECT COUNT(*) AS cnt FROM clans').get()?.cnt || 0);
  if (existingCount > 0) return 0;

  const ts = nowIso(nowMs);
  const starters = [
    {
      clanId: 'clan_starter_anu',
      name: 'Ordem de Anu',
      tag: 'ANU',
      emblemId: 'crest_clan_solar_crown',
      accentHex: '#FFD166',
      factionId: 'terran_union',
      description: 'Guardiões antigos explorando Khar-Dûn e defendendo Terra Nova.',
      motd: 'Bem-vindos! Raids na Caverna da Serpente e defesa do Setor Terra Nova!',
      level: 4,
      xp: 15200,
      treasury: 18500,
      warPoints: 940,
      warWins: 3,
      leaderAccId: 'sys_npc_leader_anu',
      leaderName: 'Comandante Solaris',
    },
    {
      clanId: 'clan_starter_void',
      name: 'Lobos do Vazio',
      tag: 'VOID',
      emblemId: 'crest_clan_void_wolf',
      accentHex: '#B983FF',
      factionId: 'crystal_conclave',
      description: 'Caçadores de chefes cósmicos e defensores do Prisma de Aetherion.',
      motd: 'Foco em equipamentos Tier 4+, fusão de gemas e domínio cristalino.',
      level: 3,
      xp: 6400,
      treasury: 9200,
      warPoints: 720,
      warWins: 2,
      leaderAccId: 'sys_npc_leader_void',
      leaderName: 'Arconte Vesper',
    },
    {
      clanId: 'clan_starter_nova',
      name: 'Fênix Nebulosa',
      tag: 'NOVA',
      emblemId: 'crest_clan_nebula_phoenix',
      accentHex: '#38E8FF',
      factionId: 'aqua_guild',
      description: 'Esquadrão de combate espacial 6-DOF e patrulha de Vael-Mora.',
      motd: 'Nave-Mãe pronta para dobra quântica! Recrutamento aberto.',
      level: 2,
      xp: 1850,
      treasury: 4300,
      warPoints: 480,
      warWins: 1,
      leaderAccId: 'sys_npc_leader_nova',
      leaderName: 'Capitã Lyra',
    },
    {
      clanId: 'clan_starter_pyro',
      name: 'Forja Estelar',
      tag: 'PYRO',
      emblemId: 'crest_clan_aether_shield',
      accentHex: '#FF6B35',
      factionId: 'pyro_forge',
      description: 'Ferreiros de guerra e vanguarda blindada da Caldeira de Pyros IV.',
      motd: 'Aço e plasma pela supremacia da Forja Vulcânica!',
      level: 3,
      xp: 5600,
      treasury: 7800,
      warPoints: 650,
      warWins: 2,
      leaderAccId: 'sys_npc_leader_pyro',
      leaderName: 'Mestre Ignis',
    },
    {
      clanId: 'clan_starter_duna',
      name: 'Corsários das Dunas',
      tag: 'DUNA',
      emblemId: 'crest_clan_void_wolf',
      accentHex: '#FF9E44',
      factionId: 'nomad_freefolk',
      description: 'Exploradores livres de Khar-Dûn e contrabandistas das rotas de dobra.',
      motd: 'Nenhuma fronteira segura os Nômades das Dunas!',
      level: 2,
      xp: 2100,
      treasury: 5100,
      warPoints: 510,
      warWins: 1,
      leaderAccId: 'sys_npc_leader_duna',
      leaderName: 'Soberano Kaelen',
    },
  ];

  const insAcc = db.prepare(`
    INSERT OR IGNORE INTO accounts (id, username, username_norm, display_name, password_hash, created_at, updated_at)
    VALUES (?, ?, ?, ?, '!npc_locked!', ?, ?)
  `);
  const insClan = db.prepare(`
    INSERT OR IGNORE INTO clans (
      id, name, name_norm, tag, tag_norm, emblem_id, accent_hex, description, motd,
      recruitment_mode, faction_id, faction_changed_at, level, xp, treasury_sovereigns,
      war_points, war_wins, war_losses, territories_held, max_members, leader_account_id, created_at, updated_at
    ) VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, 'open', ?, '', ?, ?, ?, ?, ?, 0, 0, ?, ?, ?, ?)
  `);
  const insMem = db.prepare(`
    INSERT OR IGNORE INTO clan_members (
      clan_id, account_id, hero_name, role, hero_level, power_score,
      contribution_xp, donated_sovereigns, joined_at, last_seen_at
    ) VALUES (?, ?, ?, 'leader', 45, 3400, 5000, 4000, ?, ?)
  `);
  const insAct = db.prepare(`
    INSERT INTO clan_activity_log (clan_id, event_type, actor_name, summary, created_at)
    VALUES (?, 'clan_founded', ?, ?, ?)
  `);

  const tx = db.transaction(() => {
    for (const s of starters) {
      insAcc.run(s.leaderAccId, s.leaderAccId, s.leaderAccId, s.leaderName, ts, ts);
      insClan.run(
        s.clanId, s.name, s.name.toLowerCase(), s.tag, s.tag, s.emblemId, s.accentHex,
        s.description, s.motd, s.factionId, s.level, s.xp, s.treasury,
        s.warPoints, s.warWins, maxMembersForClanLevel(s.level), s.leaderAccId, ts, ts,
      );
      insMem.run(s.clanId, s.leaderAccId, s.leaderName, ts, ts);
      insAct.run(s.clanId, s.leaderName, `Clã [${s.tag}] ${s.name} estabelecido na rede galáctica.`, ts);
    }
  });
  tx();
  return starters.length;
}

export function createSocialStore(db, { now = () => Date.now(), seedStarterClans = false } = {}) {
  ensureSocialSchema(db);
  if (seedStarterClans) seedStarterClansIfEmpty(db, now());

  const st = {
    upsertPresence: db.prepare(`
      INSERT INTO online_presence (account_id, hero_name, location_label, last_ping_at)
      VALUES (?, ?, ?, ?)
      ON CONFLICT(account_id) DO UPDATE SET
        hero_name = excluded.hero_name,
        location_label = CASE WHEN excluded.location_label != '' THEN excluded.location_label ELSE online_presence.location_label END,
        last_ping_at = excluded.last_ping_at
    `),
    countOnlineSince: db.prepare('SELECT COUNT(*) AS cnt FROM online_presence WHERE last_ping_at >= ?'),
    findMemberByAccount: db.prepare('SELECT * FROM clan_members WHERE account_id = ?'),
    findClanById: db.prepare('SELECT * FROM clans WHERE id = ?'),
    findClanByNameOrTag: db.prepare('SELECT id, name_norm, tag_norm FROM clans WHERE name_norm = ? OR tag_norm = ?'),
    countClanMembers: db.prepare('SELECT COUNT(*) AS cnt FROM clan_members WHERE clan_id = ?'),
    listClanMembers: db.prepare(`
      SELECT m.*, p.last_ping_at, p.location_label, a.username
      FROM clan_members m
      JOIN accounts a ON a.id = m.account_id
      LEFT JOIN online_presence p ON p.account_id = m.account_id
      WHERE m.clan_id = ?
      ORDER BY
        CASE m.role WHEN 'leader' THEN 0 WHEN 'officer' THEN 1 WHEN 'veteran' THEN 2 ELSE 3 END ASC,
        m.contribution_xp DESC,
        m.joined_at ASC
    `),
    listClansBase: db.prepare(`
      SELECT c.*,
             (SELECT COUNT(*) FROM clan_members m WHERE m.clan_id = c.id) AS member_count,
             (SELECT COUNT(*) FROM clan_members m JOIN online_presence p ON p.account_id = m.account_id
              WHERE m.clan_id = c.id AND p.last_ping_at >= ?) AS online_count
      FROM clans c
      WHERE (? = '' OR c.faction_id = ?)
      ORDER BY c.war_points DESC, c.level DESC, c.xp DESC, member_count DESC
      LIMIT ?
    `),
    searchClans: db.prepare(`
      SELECT c.*,
             (SELECT COUNT(*) FROM clan_members m WHERE m.clan_id = c.id) AS member_count,
             (SELECT COUNT(*) FROM clan_members m JOIN online_presence p ON p.account_id = m.account_id
              WHERE m.clan_id = c.id AND p.last_ping_at >= ?) AS online_count
      FROM clans c
      WHERE (c.name_norm LIKE ? OR c.tag_norm LIKE ?) AND (? = '' OR c.faction_id = ?)
      ORDER BY c.war_points DESC, c.level DESC, c.xp DESC, member_count DESC
      LIMIT ?
    `),
    insertClan: db.prepare(`
      INSERT INTO clans (id, name, name_norm, tag, tag_norm, emblem_id, accent_hex, description, motd,
        recruitment_mode, faction_id, level, xp, treasury_sovereigns, max_members, leader_account_id, created_at, updated_at)
      VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, 1, 0, 0, 30, ?, ?, ?)
    `),
    insertActivity: db.prepare(`
      INSERT INTO clan_activity_log (clan_id, event_type, actor_name, summary, created_at)
      VALUES (?, ?, ?, ?, ?)
    `),
    insertMember: db.prepare(`
      INSERT INTO clan_members (clan_id, account_id, hero_name, role, hero_level, power_score,
        contribution_xp, donated_sovereigns, joined_at, last_seen_at)
      VALUES (?, ?, ?, ?, ?, ?, 0, 0, ?, ?)
    `),
    updateMemberPresence: db.prepare(`
      UPDATE clan_members
      SET hero_name = CASE WHEN ? != '' THEN ? ELSE hero_name END,
          hero_level = CASE WHEN ? > 0 THEN ? ELSE hero_level END,
          power_score = CASE WHEN ? > 0 THEN ? ELSE power_score END,
          last_seen_at = ?
      WHERE account_id = ?
    `),
    deleteMember: db.prepare('DELETE FROM clan_members WHERE clan_id = ? AND account_id = ?'),
    deleteClan: db.prepare('DELETE FROM clans WHERE id = ?'),
    updateClanLeader: db.prepare('UPDATE clans SET leader_account_id = ?, updated_at = ? WHERE id = ?'),
    updateMemberRole: db.prepare('UPDATE clan_members SET role = ? WHERE clan_id = ? AND account_id = ?'),
    updateClanSettings: db.prepare(`
      UPDATE clans
      SET description = ?, motd = ?, recruitment_mode = ?, emblem_id = ?, accent_hex = ?, updated_at = ?
      WHERE id = ?
    `),
    updateClanTreasuryAndXp: db.prepare(`
      UPDATE clans
      SET treasury_sovereigns = treasury_sovereigns + ?,
          xp = ?,
          level = ?,
          max_members = ?,
          updated_at = ?
      WHERE id = ?
    `),
    updateMemberContribution: db.prepare(`
      UPDATE clan_members
      SET donated_sovereigns = donated_sovereigns + ?,
          contribution_xp = contribution_xp + ?,
          last_seen_at = ?
      WHERE clan_id = ? AND account_id = ?
    `),
    findPendingRequest: db.prepare(`
      SELECT * FROM clan_join_requests WHERE clan_id = ? AND account_id = ? AND status = 'pending'
    `),
    insertJoinRequest: db.prepare(`
      INSERT INTO clan_join_requests (clan_id, account_id, hero_name, hero_level, note, status, created_at)
      VALUES (?, ?, ?, ?, ?, 'pending', ?)
    `),
    listPendingRequestsForClan: db.prepare(`
      SELECT r.*, a.username
      FROM clan_join_requests r
      JOIN accounts a ON a.id = r.account_id
      WHERE r.clan_id = ? AND r.status = 'pending'
      ORDER BY r.id ASC
      LIMIT 40
    `),
    findJoinRequestById: db.prepare('SELECT * FROM clan_join_requests WHERE id = ?'),
    updateJoinRequestStatus: db.prepare('UPDATE clan_join_requests SET status = ? WHERE id = ?'),
    clearAccountPendingRequests: db.prepare(`UPDATE clan_join_requests SET status = 'rejected' WHERE account_id = ? AND status = 'pending'`),
    findAccountByUsernameOrDisplay: db.prepare(`
      SELECT id, username, display_name FROM accounts WHERE username_norm = ? OR LOWER(display_name) = ? LIMIT 1
    `),
    findPendingInvite: db.prepare(`
      SELECT * FROM clan_invites WHERE clan_id = ? AND target_account_id = ? AND status = 'pending'
    `),
    insertInvite: db.prepare(`
      INSERT INTO clan_invites (clan_id, target_account_id, invited_by_account_id, invited_by_name, status, created_at)
      VALUES (?, ?, ?, ?, 'pending', ?)
    `),
    listPendingInvitesForAccount: db.prepare(`
      SELECT i.*, c.name AS clan_name, c.tag AS clan_tag, c.emblem_id, c.level AS clan_level
      FROM clan_invites i
      JOIN clans c ON c.id = i.clan_id
      WHERE i.target_account_id = ? AND i.status = 'pending'
      ORDER BY i.id DESC
      LIMIT 20
    `),
    findInviteById: db.prepare('SELECT * FROM clan_invites WHERE id = ?'),
    updateInviteStatus: db.prepare('UPDATE clan_invites SET status = ? WHERE id = ?'),
    clearAccountPendingInvites: db.prepare(`UPDATE clan_invites SET status = 'declined' WHERE target_account_id = ? AND status = 'pending'`),
    insertMessage: db.prepare(`
      INSERT INTO chat_messages (
        channel, clan_id, sender_account_id, sender_name, sender_clan_tag, sender_clan_role,
        sender_level, message, trade_item_id, trade_item_name, trade_price, is_system, created_at
      ) VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?)
    `),
    getGlobalMessagesSince: db.prepare(`
      SELECT * FROM chat_messages
      WHERE channel = ? AND id > ?
      ORDER BY id ASC
      LIMIT ?
    `),
    getRecentGlobalMessages: db.prepare(`
      SELECT * FROM (
        SELECT * FROM chat_messages WHERE channel = ? ORDER BY id DESC LIMIT ?
      ) ORDER BY id ASC
    `),
    getClanMessagesSince: db.prepare(`
      SELECT * FROM chat_messages
      WHERE channel = 'clan' AND clan_id = ? AND id > ?
      ORDER BY id ASC
      LIMIT ?
    `),
    getRecentClanMessages: db.prepare(`
      SELECT * FROM (
        SELECT * FROM chat_messages WHERE channel = 'clan' AND clan_id = ? ORDER BY id DESC LIMIT ?
      ) ORDER BY id ASC
    `),
    pruneOldGlobalMessages: db.prepare(`
      DELETE FROM chat_messages
      WHERE channel = ? AND id NOT IN (
        SELECT id FROM chat_messages WHERE channel = ? ORDER BY id DESC LIMIT 1500
      )
    `),
  };

  function onlineCutoffIso() {
    return nowIso(now() - PRESENCE_ONLINE_WINDOW_MS);
  }

  function touchPresence(auth, heroName = '', locationLabel = '', heroLevel = 0, powerScore = 0) {
    const ts = nowIso(now());
    const safeName = sanitizeText(heroName, 32) || auth.account.display_name || auth.account.username;
    const safeLoc = sanitizeText(locationLabel, 64);
    st.upsertPresence.run(auth.account.id, safeName, safeLoc, ts);
    st.updateMemberPresence.run(
      safeName, safeName,
      Math.max(0, Math.floor(Number(heroLevel) || 0)),
      Math.max(0, Math.floor(Number(heroLevel) || 0)),
      Math.max(0, Math.floor(Number(powerScore) || 0)),
      Math.max(0, Math.floor(Number(powerScore) || 0)),
      ts,
      auth.account.id,
    );
    return safeName;
  }

  function getOnlineCount() {
    const row = st.countOnlineSince.get(onlineCutoffIso());
    return Math.max(1, Number(row?.cnt || 0));
  }

  function formatClanSummary(row) {
    if (!row) return null;
    return {
      clanId: row.id,
      name: row.name,
      tag: row.tag,
      emblemId: row.emblem_id,
      accentHex: row.accent_hex,
      description: row.description,
      motd: row.motd,
      recruitmentMode: row.recruitment_mode,
      factionId: row.faction_id || DEFAULT_FACTION_ID,
      level: row.level,
      xp: row.xp,
      nextLevelXp: xpRequiredForNextClanLevel(row.level),
      treasurySovereigns: row.treasury_sovereigns,
      warPoints: Number(row.war_points || 0),
      warWins: Number(row.war_wins || 0),
      warLosses: Number(row.war_losses || 0),
      territoriesHeld: Number(row.territories_held || 0),
      maxMembers: row.max_members,
      memberCount: Number(row.member_count ?? st.countClanMembers.get(row.id)?.cnt ?? 0),
      onlineCount: Number(row.online_count ?? 0),
      leaderAccountId: row.leader_account_id,
      createdAt: row.created_at,
    };
  }

  function formatMessage(row) {
    return {
      id: row.id,
      channel: row.channel,
      clanId: row.clan_id || '',
      senderAccountId: row.sender_account_id,
      senderName: row.sender_name,
      senderClanTag: row.sender_clan_tag || '',
      senderClanRole: row.sender_clan_role || '',
      senderLevel: row.sender_level || 1,
      message: row.message,
      tradeItemId: row.trade_item_id || '',
      tradeItemName: row.trade_item_name || '',
      tradePrice: row.trade_price || 0,
      isSystem: row.is_system === 1,
      createdAt: row.created_at,
    };
  }

  function postClanSystemMessage(clanId, text) {
    st.insertMessage.run(
      'clan', clanId, 'system', 'SISTEMA', '', 'system', 0,
      sanitizeText(text, MAX_CHAT_MESSAGE_LEN), '', '', 0, 1, nowIso(now()),
    );
  }

  function logActivity(clanId, eventType, actorName, summary) {
    try {
      st.insertActivity.run(clanId, eventType, sanitizeText(actorName, 40), sanitizeText(summary, 240), nowIso(now()));
    } catch { /* ignore */ }
  }

  // -------------------- CHAT GLOBAL (CHAT · TRADE · CLAN) --------------------
  function getMessages(auth, { channel = 'chat', sinceId = 0, limit = 60, heroName = '', locationLabel = '' } = {}) {
    const ch = String(channel || 'chat').trim().toLowerCase();
    if (!CHAT_CHANNELS.has(ch)) {
      return { status: 400, body: { ok: false, code: 'invalid_channel', error: 'Canal inválido. Use chat, trade ou clan.' } };
    }
    touchPresence(auth, heroName, locationLabel);
    const lim = Math.max(1, Math.min(100, Math.floor(Number(limit) || 60)));
    const since = Math.max(0, Math.floor(Number(sinceId) || 0));

    const mem = st.findMemberByAccount.get(auth.account.id);
    const clan = mem ? st.findClanById.get(mem.clan_id) : null;
    const onlineCount = getOnlineCount();

    if (ch === 'clan') {
      if (!clan) {
        return {
          status: 200,
          body: {
            ok: true,
            channel: 'clan',
            inClan: false,
            clanId: '',
            clanTag: '',
            onlineCount,
            messages: [],
          },
        };
      }
      const rows = since > 0
        ? st.getClanMessagesSince.all(clan.id, since, lim)
        : st.getRecentClanMessages.all(clan.id, lim);
      return {
        status: 200,
        body: {
          ok: true,
          channel: 'clan',
          inClan: true,
          clanId: clan.id,
          clanTag: clan.tag,
          onlineCount,
          messages: rows.map(formatMessage),
        },
      };
    }

    const rows = since > 0
      ? st.getGlobalMessagesSince.all(ch, since, lim)
      : st.getRecentGlobalMessages.all(ch, lim);

    return {
      status: 200,
      body: {
        ok: true,
        channel: ch,
        inClan: !!clan,
        clanId: clan ? clan.id : '',
        clanTag: clan ? clan.tag : '',
        onlineCount,
        messages: rows.map(formatMessage),
      },
    };
  }

  function sendMessage(auth, body = {}) {
    const ch = String(body.channel || 'chat').trim().toLowerCase();
    if (!CHAT_CHANNELS.has(ch)) {
      return { status: 400, body: { ok: false, code: 'invalid_channel', error: 'Canal inválido. Use chat, trade ou clan.' } };
    }

    const text = sanitizeText(body.message, MAX_CHAT_MESSAGE_LEN);
    if (!text) {
      return { status: 400, body: { ok: false, code: 'empty_message', error: 'Digite uma mensagem antes de enviar.' } };
    }

    const heroLevel = Math.max(1, Math.min(999, Math.floor(Number(body.heroLevel) || 1)));
    const senderName = touchPresence(auth, body.heroName, body.locationLabel, heroLevel);

    const mem = st.findMemberByAccount.get(auth.account.id);
    const clan = mem ? st.findClanById.get(mem.clan_id) : null;

    if (ch === 'clan' && !clan) {
      return { status: 403, body: { ok: false, code: 'not_in_clan', error: 'Você precisa entrar ou criar um Clã para usar o canal do Clã.' } };
    }

    const tradeItemId = ch === 'trade' ? sanitizeText(body.tradeItemId, 64) : '';
    const tradeItemName = ch === 'trade' ? sanitizeText(body.tradeItemName, 80) : '';
    const tradePrice = ch === 'trade' ? Math.max(0, Math.min(999999999, Math.floor(Number(body.tradePrice) || 0))) : 0;
    const createdAt = nowIso(now());

    const info = st.insertMessage.run(
      ch,
      ch === 'clan' ? clan.id : null,
      auth.account.id,
      senderName,
      clan ? clan.tag : '',
      mem ? mem.role : '',
      heroLevel,
      text,
      tradeItemId,
      tradeItemName,
      tradePrice,
      0,
      createdAt,
    );

    if (ch !== 'clan' && info.lastInsertRowid % 100 === 0) {
      try { st.pruneOldGlobalMessages.run(ch, ch); } catch { /* ignore */ }
    }

    const msg = {
      id: Number(info.lastInsertRowid),
      channel: ch,
      clanId: ch === 'clan' ? clan.id : '',
      senderAccountId: auth.account.id,
      senderName,
      senderClanTag: clan ? clan.tag : '',
      senderClanRole: mem ? mem.role : '',
      senderLevel: heroLevel,
      message: text,
      tradeItemId,
      tradeItemName,
      tradePrice,
      isSystem: false,
      createdAt,
    };

    return { status: 201, body: { ok: true, message: msg, onlineCount: getOnlineCount() } };
  }

  // -------------------- SISTEMA DE CLÃS --------------------
  function listClans(auth, { search = '', factionId = '', limit = 30 } = {}) {
    if (auth) touchPresence(auth);
    const lim = Math.max(1, Math.min(60, Math.floor(Number(limit) || 30)));
    const cutoff = onlineCutoffIso();
    const q = sanitizeText(search, 32).toLowerCase();
    const fac = factionId ? (VALID_FACTION_IDS.has(String(factionId).trim().toLowerCase()) ? String(factionId).trim().toLowerCase() : '') : '';
    const rows = q
      ? st.searchClans.all(cutoff, `%${q}%`, `%${q.toUpperCase()}%`, fac, fac, lim)
      : st.listClansBase.all(cutoff, fac, fac, lim);
    return { status: 200, body: { ok: true, clans: rows.map(formatClanSummary), onlineCount: getOnlineCount() } };
  }

  function getMyClan(auth, { heroName = '', heroLevel = 0, powerScore = 0 } = {}) {
    touchPresence(auth, heroName, '', heroLevel, powerScore);
    const cutoff = onlineCutoffIso();
    const mem = st.findMemberByAccount.get(auth.account.id);
    const invites = st.listPendingInvitesForAccount.all(auth.account.id).map((r) => ({
      inviteId: r.id,
      clanId: r.clan_id,
      clanName: r.clan_name,
      clanTag: r.clan_tag,
      emblemId: r.emblem_id,
      clanLevel: r.clan_level,
      invitedByName: r.invited_by_name,
      createdAt: r.created_at,
    }));

    if (!mem) {
      return {
        status: 200,
        body: {
          ok: true,
          inClan: false,
          myRole: '',
          clan: null,
          members: [],
          pendingRequests: [],
          myPendingInvites: invites,
          onlineCount: getOnlineCount(),
        },
      };
    }

    const clanRow = st.findClanById.get(mem.clan_id);
    if (!clanRow) {
      return {
        status: 200,
        body: {
          ok: true,
          inClan: false,
          myRole: '',
          clan: null,
          members: [],
          pendingRequests: [],
          myPendingInvites: invites,
          onlineCount: getOnlineCount(),
        },
      };
    }

    const memberRows = st.listClanMembers.all(clanRow.id);
    let onlineMembers = 0;
    const members = memberRows.map((m) => {
      const isOnline = !!(m.last_ping_at && m.last_ping_at >= cutoff);
      if (isOnline) onlineMembers++;
      return {
        accountId: m.account_id,
        username: m.username,
        heroName: m.hero_name,
        role: m.role,
        heroLevel: m.hero_level,
        powerScore: m.power_score,
        contributionXp: m.contribution_xp,
        donatedSovereigns: m.donated_sovereigns,
        isOnline,
        locationLabel: m.location_label || '',
        joinedAt: m.joined_at,
      };
    });

    const canManage = mem.role === 'leader' || mem.role === 'officer';
    const pendingRequests = canManage
      ? st.listPendingRequestsForClan.all(clanRow.id).map((r) => ({
        requestId: r.id,
        accountId: r.account_id,
        username: r.username,
        heroName: r.hero_name,
        heroLevel: r.hero_level,
        note: r.note,
        createdAt: r.created_at,
      }))
      : [];

    const summary = formatClanSummary({ ...clanRow, member_count: members.length, online_count: onlineMembers });
    return {
      status: 200,
      body: {
        ok: true,
        inClan: true,
        myRole: mem.role,
        clan: summary,
        members,
        pendingRequests,
        myPendingInvites: invites,
        onlineCount: getOnlineCount(),
      },
    };
  }

  function createClan(auth, body = {}) {
    if (st.findMemberByAccount.get(auth.account.id)) {
      return { status: 409, body: { ok: false, code: 'already_in_clan', error: 'Você já faz parte de um Clã.' } };
    }

    const name = sanitizeText(body.name, 28);
    const tag = sanitizeText(body.tag, 5).toUpperCase();
    if (!CLAN_NAME_RE.test(name)) {
      return { status: 400, body: { ok: false, code: 'invalid_clan_name', error: 'Nome do Clã deve ter entre 3 e 28 caracteres válidos.' } };
    }
    if (!CLAN_TAG_RE.test(tag)) {
      return { status: 400, body: { ok: false, code: 'invalid_clan_tag', error: 'TAG do Clã deve ter entre 2 e 5 letras ou números.' } };
    }

    const nameNorm = name.toLowerCase();
    const conflict = st.findClanByNameOrTag.get(nameNorm, tag);
    if (conflict) {
      const code = conflict.tag_norm === tag ? 'tag_taken' : 'name_taken';
      const error = code === 'tag_taken' ? 'Esta TAG já está em uso por outro Clã.' : 'Já existe um Clã com esse nome.';
      return { status: 409, body: { ok: false, code, error } };
    }

    const emblemId = VALID_EMBLEM_IDS.has(body.emblemId) ? body.emblemId : 'crest_clan_solar_crown';
    const accentHex = HEX_COLOR_RE.test(String(body.accentHex || '')) ? String(body.accentHex).toUpperCase() : '#38E8FF';
    const description = sanitizeText(body.description, MAX_CLAN_DESC_LEN);
    const motd = sanitizeText(body.motd, MAX_CLAN_MOTD_LEN) || `Bem-vindos ao clã [${tag}] ${name}!`;
    const recruitmentMode = RECRUITMENT_MODES.has(body.recruitmentMode) ? body.recruitmentMode : 'open';
    const factionId = normalizeClanFactionId(body.factionId);
    const heroLevel = Math.max(1, Math.floor(Number(body.heroLevel) || 1));
    const powerScore = Math.max(1, Math.floor(Number(body.powerScore) || 100));
    const heroName = touchPresence(auth, body.heroName, '', heroLevel, powerScore);

    const clanId = newClanId();
    const ts = nowIso(now());

    const tx = db.transaction(() => {
      st.insertClan.run(clanId, name, nameNorm, tag, tag, emblemId, accentHex, description, motd, recruitmentMode, factionId, auth.account.id, ts, ts);
      st.insertMember.run(clanId, auth.account.id, heroName, 'leader', heroLevel, powerScore, ts, ts);
      st.clearAccountPendingRequests.run(auth.account.id);
      st.clearAccountPendingInvites.run(auth.account.id);
      postClanSystemMessage(clanId, `Clã [${tag}] ${name} fundado por ${heroName}!`);
      logActivity(clanId, 'clan_founded', heroName, `Fundou o Clã [${tag}] ${name}.`);
    });
    tx();

    const detail = getMyClan(auth, { heroName, heroLevel, powerScore });
    return { status: 201, body: detail.body };
  }

  function joinClan(auth, clanId, body = {}) {
    if (st.findMemberByAccount.get(auth.account.id)) {
      return { status: 409, body: { ok: false, code: 'already_in_clan', error: 'Saia do seu Clã atual antes de entrar em outro.' } };
    }
    const clan = st.findClanById.get(clanId);
    if (!clan) {
      return { status: 404, body: { ok: false, code: 'clan_not_found', error: 'Clã não encontrado.' } };
    }
    const count = Number(st.countClanMembers.get(clan.id)?.cnt || 0);
    if (count >= clan.max_members) {
      return { status: 409, body: { ok: false, code: 'clan_full', error: 'Este Clã já atingiu o limite de membros.' } };
    }
    if (clan.recruitment_mode === 'invite_only') {
      return { status: 403, body: { ok: false, code: 'invite_only', error: 'Este Clã aceita apenas jogadores convidados.' } };
    }

    const heroLevel = Math.max(1, Math.floor(Number(body.heroLevel) || 1));
    const powerScore = Math.max(1, Math.floor(Number(body.powerScore) || 100));
    const heroName = touchPresence(auth, body.heroName, '', heroLevel, powerScore);
    const ts = nowIso(now());

    if (clan.recruitment_mode === 'approval') {
      const existing = st.findPendingRequest.get(clan.id, auth.account.id);
      if (existing) {
        return { status: 200, body: { ok: true, status: 'requested', message: 'Sua solicitação já está aguardando aprovação.' } };
      }
      st.insertJoinRequest.run(clan.id, auth.account.id, heroName, heroLevel, sanitizeText(body.note, 140), ts);
      return { status: 202, body: { ok: true, status: 'requested', message: 'Solicitação enviada! Aguarde aprovação de um Oficial ou Líder.' } };
    }

    const tx = db.transaction(() => {
      st.insertMember.run(clan.id, auth.account.id, heroName, 'member', heroLevel, powerScore, ts, ts);
      st.clearAccountPendingRequests.run(auth.account.id);
      st.clearAccountPendingInvites.run(auth.account.id);
      postClanSystemMessage(clan.id, `${heroName} entrou no Clã!`);
      logActivity(clan.id, 'member_joined', heroName, `Entrou no Clã.`);
    });
    tx();

    const detail = getMyClan(auth, { heroName, heroLevel, powerScore });
    return { status: 200, body: { ...detail.body, status: 'joined' } };
  }

  function leaveClan(auth) {
    const mem = st.findMemberByAccount.get(auth.account.id);
    if (!mem) {
      return { status: 404, body: { ok: false, code: 'not_in_clan', error: 'Você não pertence a nenhum Clã.' } };
    }
    const clan = st.findClanById.get(mem.clan_id);
    let disbanded = false;
    let newLeaderName = '';

    const tx = db.transaction(() => {
      st.deleteMember.run(mem.clan_id, auth.account.id);
      const remaining = st.listClanMembers.all(mem.clan_id);
      if (remaining.length === 0) {
        st.deleteClan.run(mem.clan_id);
        disbanded = true;
      } else {
        if (mem.role === 'leader') {
          const successor = remaining[0];
          st.updateMemberRole.run('leader', mem.clan_id, successor.account_id);
          st.updateClanLeader.run(successor.account_id, nowIso(now()), mem.clan_id);
          newLeaderName = successor.hero_name;
          postClanSystemMessage(mem.clan_id, `${mem.hero_name} saiu do Clã. ${newLeaderName} assumiu a liderança!`);
          logActivity(mem.clan_id, 'leader_changed', mem.hero_name, `Saiu do Clã; ${newLeaderName} assumiu a liderança.`);
        } else {
          postClanSystemMessage(mem.clan_id, `${mem.hero_name} saiu do Clã.`);
          logActivity(mem.clan_id, 'member_left', mem.hero_name, `Deixou o Clã.`);
        }
      }
    });
    tx();

    return {
      status: 200,
      body: {
        ok: true,
        leftClanId: clan?.id || mem.clan_id,
        disbanded,
        newLeaderName,
      },
    };
  }

  function invitePlayer(auth, body = {}) {
    const mem = st.findMemberByAccount.get(auth.account.id);
    if (!mem || (mem.role !== 'leader' && mem.role !== 'officer')) {
      return { status: 403, body: { ok: false, code: 'forbidden', error: 'Apenas Líderes e Oficiais podem convidar jogadores.' } };
    }
    const clan = st.findClanById.get(mem.clan_id);
    if (!clan) return { status: 404, body: { ok: false, code: 'clan_not_found', error: 'Clã não encontrado.' } };

    const targetQuery = sanitizeText(body.targetUsername, 32).toLowerCase();
    if (!targetQuery) {
      return { status: 400, body: { ok: false, code: 'invalid_target', error: 'Informe o nome de usuário do jogador.' } };
    }
    const target = st.findAccountByUsernameOrDisplay.get(targetQuery, targetQuery);
    if (!target) {
      return { status: 404, body: { ok: false, code: 'player_not_found', error: 'Jogador não encontrado.' } };
    }
    if (st.findMemberByAccount.get(target.id)) {
      return { status: 409, body: { ok: false, code: 'target_in_clan', error: 'Este jogador já pertence a um Clã.' } };
    }
    if (st.findPendingInvite.get(clan.id, target.id)) {
      return { status: 200, body: { ok: true, message: 'Convite já está pendente para este jogador.' } };
    }
    const info = st.insertInvite.run(clan.id, target.id, auth.account.id, mem.hero_name, nowIso(now()));
    return {
      status: 201,
      body: {
        ok: true,
        inviteId: Number(info.lastInsertRowid),
        targetUsername: target.username,
        message: `Convite enviado para ${target.display_name || target.username}!`,
      },
    };
  }

  function respondInvite(auth, inviteId, body = {}) {
    const inv = st.findInviteById.get(Number(inviteId));
    if (!inv || inv.target_account_id !== auth.account.id || inv.status !== 'pending') {
      return { status: 404, body: { ok: false, code: 'invite_not_found', error: 'Convite não encontrado ou já respondido.' } };
    }
    const accept = body.accept === true;
    if (!accept) {
      st.updateInviteStatus.run('declined', inv.id);
      return { status: 200, body: { ok: true, accepted: false } };
    }
    if (st.findMemberByAccount.get(auth.account.id)) {
      return { status: 409, body: { ok: false, code: 'already_in_clan', error: 'Você já faz parte de um Clã.' } };
    }
    const clan = st.findClanById.get(inv.clan_id);
    if (!clan) {
      st.updateInviteStatus.run('declined', inv.id);
      return { status: 404, body: { ok: false, code: 'clan_not_found', error: 'Clã não existe mais.' } };
    }
    if (Number(st.countClanMembers.get(clan.id)?.cnt || 0) >= clan.max_members) {
      return { status: 409, body: { ok: false, code: 'clan_full', error: 'O Clã está lotado.' } };
    }

    const heroLevel = Math.max(1, Math.floor(Number(body.heroLevel) || 1));
    const powerScore = Math.max(1, Math.floor(Number(body.powerScore) || 100));
    const heroName = touchPresence(auth, body.heroName, '', heroLevel, powerScore);
    const ts = nowIso(now());

    const tx = db.transaction(() => {
      st.updateInviteStatus.run('accepted', inv.id);
      st.insertMember.run(clan.id, auth.account.id, heroName, 'member', heroLevel, powerScore, ts, ts);
      st.clearAccountPendingRequests.run(auth.account.id);
      st.clearAccountPendingInvites.run(auth.account.id);
      postClanSystemMessage(clan.id, `${heroName} aceitou o convite e entrou no Clã!`);
    });
    tx();

    const detail = getMyClan(auth, { heroName, heroLevel, powerScore });
    return { status: 200, body: { ...detail.body, accepted: true } };
  }

  function respondJoinRequest(auth, requestId, body = {}) {
    const mem = st.findMemberByAccount.get(auth.account.id);
    if (!mem || (mem.role !== 'leader' && mem.role !== 'officer')) {
      return { status: 403, body: { ok: false, code: 'forbidden', error: 'Apenas Líderes e Oficiais podem aprovar solicitações.' } };
    }
    const reqRow = st.findJoinRequestById.get(Number(requestId));
    if (!reqRow || reqRow.clan_id !== mem.clan_id || reqRow.status !== 'pending') {
      return { status: 404, body: { ok: false, code: 'request_not_found', error: 'Solicitação não encontrada.' } };
    }
    const approve = body.approve === true;
    if (!approve) {
      st.updateJoinRequestStatus.run('rejected', reqRow.id);
      return { status: 200, body: { ok: true, approved: false } };
    }
    const clan = st.findClanById.get(mem.clan_id);
    if (!clan) return { status: 404, body: { ok: false, code: 'clan_not_found', error: 'Clã não encontrado.' } };
    if (st.findMemberByAccount.get(reqRow.account_id)) {
      st.updateJoinRequestStatus.run('rejected', reqRow.id);
      return { status: 409, body: { ok: false, code: 'target_in_clan', error: 'O jogador já entrou em outro Clã.' } };
    }
    if (Number(st.countClanMembers.get(clan.id)?.cnt || 0) >= clan.max_members) {
      return { status: 409, body: { ok: false, code: 'clan_full', error: 'O Clã está lotado.' } };
    }

    const ts = nowIso(now());
    const tx = db.transaction(() => {
      st.updateJoinRequestStatus.run('approved', reqRow.id);
      st.insertMember.run(clan.id, reqRow.account_id, reqRow.hero_name, 'member', reqRow.hero_level, 100, ts, ts);
      st.clearAccountPendingRequests.run(reqRow.account_id);
      st.clearAccountPendingInvites.run(reqRow.account_id);
      postClanSystemMessage(clan.id, `${reqRow.hero_name} foi aprovado por ${mem.hero_name} e entrou no Clã!`);
    });
    tx();

    return { status: 200, body: { ok: true, approved: true } };
  }

  function setMemberRole(auth, targetAccountId, body = {}) {
    const actor = st.findMemberByAccount.get(auth.account.id);
    if (!actor || actor.role !== 'leader') {
      return { status: 403, body: { ok: false, code: 'leader_only', error: 'Apenas o Líder pode alterar cargos ou transferir a liderança.' } };
    }
    const role = String(body.role || '').trim().toLowerCase();
    if (!CLAN_ROLES.has(role)) {
      return { status: 400, body: { ok: false, code: 'invalid_role', error: 'Cargo inválido.' } };
    }
    if (targetAccountId === auth.account.id) {
      return { status: 400, body: { ok: false, code: 'cannot_self_role', error: 'Você não pode alterar o próprio cargo.' } };
    }
    const target = st.findMemberByAccount.get(targetAccountId);
    if (!target || target.clan_id !== actor.clan_id) {
      return { status: 404, body: { ok: false, code: 'member_not_found', error: 'Membro não encontrado neste Clã.' } };
    }

    const tx = db.transaction(() => {
      if (role === 'leader') {
        st.updateMemberRole.run('officer', actor.clan_id, actor.account_id);
        st.updateMemberRole.run('leader', actor.clan_id, target.account_id);
        st.updateClanLeader.run(target.account_id, nowIso(now()), actor.clan_id);
        postClanSystemMessage(actor.clan_id, `${actor.hero_name} transferiu a liderança do Clã para ${target.hero_name}!`);
      } else {
        st.updateMemberRole.run(role, actor.clan_id, target.account_id);
        postClanSystemMessage(actor.clan_id, `${target.hero_name} agora tem o cargo ${role.toUpperCase()}.`);
      }
    });
    tx();

    return getMyClan(auth);
  }

  function kickMember(auth, targetAccountId) {
    const actor = st.findMemberByAccount.get(auth.account.id);
    if (!actor || (actor.role !== 'leader' && actor.role !== 'officer')) {
      return { status: 403, body: { ok: false, code: 'forbidden', error: 'Sem permissão para expulsar membros.' } };
    }
    if (targetAccountId === auth.account.id) {
      return { status: 400, body: { ok: false, code: 'cannot_kick_self', error: 'Use Sair do Clã para deixar o Clã.' } };
    }
    const target = st.findMemberByAccount.get(targetAccountId);
    if (!target || target.clan_id !== actor.clan_id) {
      return { status: 404, body: { ok: false, code: 'member_not_found', error: 'Membro não encontrado neste Clã.' } };
    }
    if ((ROLE_WEIGHT[actor.role] ?? 0) <= (ROLE_WEIGHT[target.role] ?? 0)) {
      return { status: 403, body: { ok: false, code: 'rank_too_low', error: 'Você só pode expulsar membros de patente inferior.' } };
    }

    const tx = db.transaction(() => {
      st.deleteMember.run(actor.clan_id, target.account_id);
      postClanSystemMessage(actor.clan_id, `${target.hero_name} foi removido do Clã por ${actor.hero_name}.`);
    });
    tx();

    return getMyClan(auth);
  }

  function updateSettings(auth, body = {}) {
    const actor = st.findMemberByAccount.get(auth.account.id);
    if (!actor || (actor.role !== 'leader' && actor.role !== 'officer')) {
      return { status: 403, body: { ok: false, code: 'forbidden', error: 'Apenas Líderes e Oficiais podem editar o Clã.' } };
    }
    const clan = st.findClanById.get(actor.clan_id);
    if (!clan) return { status: 404, body: { ok: false, code: 'clan_not_found', error: 'Clã não encontrado.' } };

    const description = body.description !== undefined ? sanitizeText(body.description, MAX_CLAN_DESC_LEN) : clan.description;
    const motd = body.motd !== undefined ? sanitizeText(body.motd, MAX_CLAN_MOTD_LEN) : clan.motd;
    const recruitmentMode = RECRUITMENT_MODES.has(body.recruitmentMode) ? body.recruitmentMode : clan.recruitment_mode;
    const emblemId = VALID_EMBLEM_IDS.has(body.emblemId) ? body.emblemId : clan.emblem_id;
    const accentHex = HEX_COLOR_RE.test(String(body.accentHex || '')) ? String(body.accentHex).toUpperCase() : clan.accent_hex;

    st.updateClanSettings.run(description, motd, recruitmentMode, emblemId, accentHex, nowIso(now()), clan.id);
    return getMyClan(auth);
  }

  function donateToTreasury(auth, body = {}) {
    const actor = st.findMemberByAccount.get(auth.account.id);
    if (!actor) {
      return { status: 404, body: { ok: false, code: 'not_in_clan', error: 'Você não pertence a nenhum Clã.' } };
    }
    const clan = st.findClanById.get(actor.clan_id);
    if (!clan) return { status: 404, body: { ok: false, code: 'clan_not_found', error: 'Clã não encontrado.' } };

    const amount = Math.floor(Number(body.amount) || 0);
    if (amount < 10 || amount > 1000000) {
      return { status: 400, body: { ok: false, code: 'invalid_amount', error: 'Doação deve ser entre 10 e 1.000.000 Soberanos.' } };
    }

    const newXp = clan.xp + amount;
    const newLevel = computeClanLevelFromXp(newXp);
    const newMaxMembers = maxMembersForClanLevel(newLevel);
    const leveledUp = newLevel > clan.level;
    const ts = nowIso(now());

    const tx = db.transaction(() => {
      st.updateClanTreasuryAndXp.run(amount, newXp, newLevel, newMaxMembers, ts, clan.id);
      st.updateMemberContribution.run(amount, amount, ts, clan.id, auth.account.id);
      if (leveledUp) {
        postClanSystemMessage(clan.id, `★ CLÃ SUBIU PARA O NÍVEL ${newLevel}! (${actor.hero_name} doou ${amount} Soberanos)`);
        logActivity(clan.id, 'level_up', actor.hero_name, `Doou ${amount} Soberanos e evoluiu o Clã para o Nível ${newLevel}!`);
      } else {
        postClanSystemMessage(clan.id, `${actor.hero_name} doou ${amount} Soberanos ao Cofre do Clã (+${amount} XP).`);
        logActivity(clan.id, 'donation', actor.hero_name, `Doou ${amount} Soberanos ao Cofre (+${amount} XP).`);
      }
    });
    tx();

    const detail = getMyClan(auth);
    return { status: 200, body: { ...detail.body, donatedAmount: amount, leveledUp, newLevel } };
  }

  function disbandClan(auth) {
    const actor = st.findMemberByAccount.get(auth.account.id);
    if (!actor || actor.role !== 'leader') {
      return { status: 403, body: { ok: false, code: 'leader_only', error: 'Apenas o Líder pode dissolver o Clã.' } };
    }
    st.deleteClan.run(actor.clan_id);
    return { status: 200, body: { ok: true, disbanded: true, clanId: actor.clan_id } };
  }

  return {
    getMessages,
    sendMessage,
    listClans,
    getMyClan,
    createClan,
    joinClan,
    leaveClan,
    invitePlayer,
    respondInvite,
    respondJoinRequest,
    setMemberRole,
    kickMember,
    updateSettings,
    donateToTreasury,
    disbandClan,
    getOnlineCount,
  };
}

// =============================================================================
// HTTP HANDLER (/api/chat/* e /api/clans/*)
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

export function createSocialHttpHandler(accountStore, socialStore, { trustProxy = false, limiter = createRateLimiter() } = {}) {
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

  return async function handle(req, res, pathname, url) {
    if (!pathname.startsWith('/api/chat') && !pathname.startsWith('/api/clans')) return false;
    // Rotas estendidas de Guerra de Clãs / Facção / Leaderboard / Atividade pertencem ao faction_conflict.mjs
    if (
      pathname === '/api/clans/faction'
      || pathname === '/api/clans/leaderboard'
      || pathname === '/api/clans/activity'
      || pathname === '/api/clans/wars'
      || pathname.startsWith('/api/clans/wars/')
    ) {
      return false;
    }

    const ip = clientIp(req);
    const token = bearer(req);
    const auth = token ? accountStore.authenticate(token) : null;

    // Permite listar clãs mesmo antes de autenticar se necessário, mas todas as ações exigem sessão Bearer válida
    if (!auth) {
      if (req.method === 'GET' && pathname === '/api/clans') {
        const out = socialStore.listClans(null, {
          search: url.searchParams.get('search') || '',
          factionId: url.searchParams.get('factionId') || '',
          limit: url.searchParams.get('limit') || 30,
        });
        send(res, out.status, out.body);
        return true;
      }
      send(res, 401, { ok: false, code: 'invalid_session', error: 'Faça login online para usar o Chat Global e Clãs.' });
      return true;
    }

    try {
      const method = req.method;

      // ---- CHAT ----
      if (method === 'GET' && pathname === '/api/chat/messages') {
        const out = socialStore.getMessages(auth, {
          channel: url.searchParams.get('channel') || 'chat',
          sinceId: url.searchParams.get('sinceId') || 0,
          limit: url.searchParams.get('limit') || 60,
          heroName: url.searchParams.get('heroName') || '',
          locationLabel: url.searchParams.get('location') || '',
        });
        send(res, out.status, out.body);
        return true;
      }

      if (method === 'POST' && pathname === '/api/chat/send') {
        const body = await readJsonBody(req, MAX_SOCIAL_BODY);
        const ch = String(body.channel || 'chat').toLowerCase();
        const limitCfg = ch === 'trade'
          ? { max: 3, win: 15_000 }
          : (ch === 'clan' ? { max: 10, win: 10_000 } : { max: 6, win: 10_000 });
        const rl = limiter.hit(`chat:${ch}:${auth.account.id}:${ip}`, limitCfg.max, limitCfg.win);
        if (!rl.allowed) {
          send(res, 429, { ok: false, code: 'rate_limited', error: `Aguarde ${rl.retryAfterSec}s antes de enviar outra mensagem.`, retryAfterSec: rl.retryAfterSec }, { 'Retry-After': String(rl.retryAfterSec) });
          return true;
        }
        const out = socialStore.sendMessage(auth, body);
        send(res, out.status, out.body);
        return true;
      }

      // ---- CLÃS ----
      if (method === 'GET' && pathname === '/api/clans') {
        const out = socialStore.listClans(auth, {
          search: url.searchParams.get('search') || '',
          factionId: url.searchParams.get('factionId') || '',
          limit: url.searchParams.get('limit') || 30,
        });
        send(res, out.status, out.body);
        return true;
      }

      if (method === 'GET' && pathname === '/api/clans/me') {
        const out = socialStore.getMyClan(auth, {
          heroName: url.searchParams.get('heroName') || '',
          heroLevel: url.searchParams.get('heroLevel') || 0,
          powerScore: url.searchParams.get('powerScore') || 0,
        });
        send(res, out.status, out.body);
        return true;
      }

      if (method === 'POST' && pathname === '/api/clans') {
        const rl = limiter.hit(`clan-create:${auth.account.id}`, 4, 60 * 60 * 1000);
        if (!rl.allowed) {
          send(res, 429, { ok: false, code: 'rate_limited', error: 'Muitas criações de clã. Aguarde antes de tentar novamente.' });
          return true;
        }
        const out = socialStore.createClan(auth, await readJsonBody(req, MAX_SOCIAL_BODY));
        send(res, out.status, out.body);
        return true;
      }

      if (method === 'POST' && pathname === '/api/clans/leave') {
        const out = socialStore.leaveClan(auth);
        send(res, out.status, out.body);
        return true;
      }

      if (method === 'DELETE' && pathname === '/api/clans/me') {
        const out = socialStore.disbandClan(auth);
        send(res, out.status, out.body);
        return true;
      }

      if (method === 'POST' && pathname === '/api/clans/invite') {
        const out = socialStore.invitePlayer(auth, await readJsonBody(req, MAX_SOCIAL_BODY));
        send(res, out.status, out.body);
        return true;
      }

      if ((method === 'PATCH' || method === 'POST') && pathname === '/api/clans/settings') {
        const out = socialStore.updateSettings(auth, await readJsonBody(req, MAX_SOCIAL_BODY));
        send(res, out.status, out.body);
        return true;
      }

      if (method === 'POST' && pathname === '/api/clans/donate') {
        const out = socialStore.donateToTreasury(auth, await readJsonBody(req, MAX_SOCIAL_BODY));
        send(res, out.status, out.body);
        return true;
      }

      let m;
      if (method === 'POST' && (m = /^\/api\/clans\/([^/]+)\/join$/.exec(pathname))) {
        const out = socialStore.joinClan(auth, decodeURIComponent(m[1]), await readJsonBody(req, MAX_SOCIAL_BODY));
        send(res, out.status, out.body);
        return true;
      }

      if (method === 'POST' && (m = /^\/api\/clans\/invites\/(\d+)\/respond$/.exec(pathname))) {
        const out = socialStore.respondInvite(auth, Number(m[1]), await readJsonBody(req, MAX_SOCIAL_BODY));
        send(res, out.status, out.body);
        return true;
      }

      if (method === 'POST' && (m = /^\/api\/clans\/requests\/(\d+)\/respond$/.exec(pathname))) {
        const out = socialStore.respondJoinRequest(auth, Number(m[1]), await readJsonBody(req, MAX_SOCIAL_BODY));
        send(res, out.status, out.body);
        return true;
      }

      if (method === 'POST' && (m = /^\/api\/clans\/members\/([^/]+)\/role$/.exec(pathname))) {
        const out = socialStore.setMemberRole(auth, decodeURIComponent(m[1]), await readJsonBody(req, MAX_SOCIAL_BODY));
        send(res, out.status, out.body);
        return true;
      }

      if (method === 'POST' && (m = /^\/api\/clans\/members\/([^/]+)\/kick$/.exec(pathname))) {
        const out = socialStore.kickMember(auth, decodeURIComponent(m[1]));
        send(res, out.status, out.body);
        return true;
      }

      send(res, 404, { ok: false, code: 'not_found', error: 'Rota social não encontrada.' });
      return true;
    } catch (err) {
      const status = err?.status || 500;
      send(res, status, { ok: false, code: err?.code || 'internal', error: status < 500 ? err.message : 'Erro interno.' });
      return true;
    }
  };
}
