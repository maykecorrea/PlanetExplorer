// =============================================================================
// Planet Discover — Contas, Sessões e Saves na VPS (SQLite WAL + argon2id)
// Rotas em /api/account/*. Nunca loga senhas nem tokens.
// =============================================================================
import crypto from 'node:crypto';
import fs from 'node:fs';
import path from 'node:path';
import Database from 'better-sqlite3';
import argon2 from 'argon2';
import { sendPasswordRecoveryEmail } from './resend_email.mjs';
import { evaluateGemWorkbenchAccess, gemSocketSignature, gemValidationMode, getDefaultGemRules, isPremiumActive, normalizeGemVenue } from './gem_sockets.mjs';

export const PASSWORD_RESET_TTL_MS = 15 * 60 * 1000;          // 15 minutos
export const PASSWORD_RESET_MAX_ATTEMPTS = 5;

export const SESSION_REMEMBER_MS = 30 * 24 * 60 * 60 * 1000; // 30 dias
export const SESSION_SHORT_MS = 12 * 60 * 60 * 1000;         // 12 horas
export const MAX_SAVE_BYTES = 8 * 1024 * 1024;
export const MAX_SLOTS_PER_ACCOUNT = 32;
const MAX_AUTH_BODY = 16 * 1024;
export const REGISTER_OK_PER_HOUR = 5;
export const REGISTER_FAIL_PER_HOUR = 30;
const USERNAME_RE = /^[\p{L}\p{N}_.\- ]{3,24}$/u;
const SLOT_RE = /^[a-z0-9_-]{1,64}$/;
const CAMPAIGN_ID_RE = /^[a-zA-Z0-9_-]{1,64}$/;
// E-mail é a identidade estável da conta (compras/Steam no futuro). Formato simples e seguro.
const EMAIL_RE = /^[A-Za-z0-9.!#$%&'*+\/=?^_`{|}~-]+@[A-Za-z0-9](?:[A-Za-z0-9-]{0,61}[A-Za-z0-9])?(?:\.[A-Za-z0-9](?:[A-Za-z0-9-]{0,61}[A-Za-z0-9])?)+$/;
const MAX_EMAIL_LEN = 254;
const LOOPBACK = new Set(['127.0.0.1', '::1', '::ffff:127.0.0.1']);

// OWASP: argon2id m=12 MiB, t=3, p=1 (VPS com pouca RAM).
const ARGON_OPTS = { type: argon2.argon2id, memoryCost: 12288, timeCost: 3, parallelism: 1 };

export function normalizeEmail(raw) {
  return String(raw ?? '').trim().toLowerCase();
}

export function normalizeUsername(raw) {
  return String(raw ?? '').trim().toLowerCase();
}

export function normalizeCampaignId(raw) {
  const clean = String(raw ?? '').trim();
  if (!clean || !CAMPAIGN_ID_RE.test(clean)) return '';
  return clean;
}

function inferSlotKind(slot, providedKind) {
  const k = String(providedKind ?? '').trim().toLowerCase();
  if (k === 'manual' || k === 'campaign_checkpoint' || k === 'boss_autocheckpoint' || k === 'disc_checkpoint') return k;
  if (slot.startsWith('cp_')) return 'campaign_checkpoint';
  if (slot === 'boss_autocheckpoint') return 'boss_autocheckpoint';
  if (slot.startsWith('checkpoint_slot_')) return 'disc_checkpoint';
  return 'manual';
}

function sanitizeSaveMeta(slot, meta) {
  const m = meta && typeof meta === 'object' ? meta : {};
  const campaignId = normalizeCampaignId(m.campaignId);
  const heroName = String(m.heroName ?? '').trim().slice(0, 48);
  const rawLv = Number(m.heroLevel);
  const heroLevel = Number.isFinite(rawLv) && rawLv >= 1 ? Math.min(999, Math.floor(rawLv)) : null;
  const locationLabel = String(m.locationLabel ?? '').trim().slice(0, 160);
  const sceneName = String(m.sceneName ?? '').trim().slice(0, 96);
  const slotKind = inferSlotKind(slot, m.slotKind);
  const clientSavedAt = String(m.savedAtIso ?? '').trim().slice(0, 48);
  return {
    campaignId: campaignId || null,
    heroName: heroName || null,
    heroLevel,
    locationLabel: locationLabel || null,
    sceneName: sceneName || null,
    slotKind,
    clientSavedAt: clientSavedAt || null,
  };
}

function sha256Hex(s) {
  return crypto.createHash('sha256').update(s, 'utf8').digest('hex');
}

function newToken() {
  return crypto.randomBytes(32).toString('base64url');
}

function newAccountId() {
  return 'vps_' + crypto.randomBytes(12).toString('hex');
}

// --- semáforo simples para limitar hashes argon2 simultâneos (RAM) ---
function createSemaphore(max) {
  let active = 0;
  const waiters = [];
  return async function run(fn) {
    if (active >= max) await new Promise((r) => waiters.push(r));
    active++;
    try { return await fn(); } finally {
      active--;
      const next = waiters.shift();
      if (next) next();
    }
  };
}

// --- rate limiter em memória (janela fixa) ---
export function createRateLimiter() {
  const buckets = new Map();
  function hit(key, limit, windowMs, now = Date.now()) {
    let b = buckets.get(key);
    if (!b || b.resetAt <= now) {
      b = { count: 0, resetAt: now + windowMs };
      buckets.set(key, b);
    }
    b.count++;
    if (buckets.size > 50000) {
      for (const [k, v] of buckets) if (v.resetAt <= now) buckets.delete(k);
    }
    return { allowed: b.count <= limit, retryAfterSec: Math.max(1, Math.ceil((b.resetAt - now) / 1000)) };
  }
  function reset(key) { buckets.delete(key); }
  /** Consulta sem contar: allowed=false quando o balde já atingiu o limite. */
  function peek(key, limit, now = Date.now()) {
    const b = buckets.get(key);
    if (!b || b.resetAt <= now) return { allowed: true, retryAfterSec: 1 };
    return { allowed: b.count < limit, retryAfterSec: Math.max(1, Math.ceil((b.resetAt - now) / 1000)) };
  }
  return { hit, reset, peek };
}

export function openAccountDatabase(dbPath) {
  if (dbPath !== ':memory:') {
    fs.mkdirSync(path.dirname(dbPath), { recursive: true, mode: 0o700 });
  }
  const db = new Database(dbPath);
  db.pragma('journal_mode = WAL');
  db.pragma('synchronous = NORMAL');
  db.pragma('foreign_keys = ON');
  db.pragma('busy_timeout = 3000');
  db.exec(`
    CREATE TABLE IF NOT EXISTS accounts (
      id TEXT PRIMARY KEY,
      username TEXT NOT NULL,
      username_norm TEXT NOT NULL UNIQUE,
      display_name TEXT NOT NULL,
      password_hash TEXT NOT NULL,
      created_at TEXT NOT NULL,
      updated_at TEXT NOT NULL,
      last_login_at TEXT
    );
    CREATE TABLE IF NOT EXISTS sessions (
      id INTEGER PRIMARY KEY AUTOINCREMENT,
      account_id TEXT NOT NULL REFERENCES accounts(id) ON DELETE CASCADE,
      token_hash TEXT NOT NULL UNIQUE,
      remember INTEGER NOT NULL DEFAULT 0,
      created_at TEXT NOT NULL,
      expires_at TEXT NOT NULL,
      last_used_at TEXT
    );
    CREATE INDEX IF NOT EXISTS idx_sessions_account ON sessions(account_id);
    CREATE INDEX IF NOT EXISTS idx_sessions_expires ON sessions(expires_at);
    CREATE TABLE IF NOT EXISTS saves (
      account_id TEXT NOT NULL REFERENCES accounts(id) ON DELETE CASCADE,
      slot TEXT NOT NULL,
      data TEXT NOT NULL,
      version INTEGER NOT NULL,
      size_bytes INTEGER NOT NULL,
      updated_at TEXT NOT NULL,
      PRIMARY KEY (account_id, slot)
    );
  `);
  migrateAccountsSchema(db);
  if (dbPath !== ':memory:') {
    try { fs.chmodSync(dbPath, 0o600); } catch { /* ignore */ }
  }
  return db;
}

/**
 * Migração aditiva (não apaga nada): contas antigas ficam com email/steam_id NULL e
 * continuam entrando pelo usuário; saves antigos recebem colunas de campanha/checkpoint
 * (campaign_id, hero_name, hero_level, location_label, scene_name, slot_kind, content_sha256, client_saved_at)
 * + tabela checkpoint_history para auditoria e isolamento estrito entre campanhas.
 */
export function migrateAccountsSchema(db) {
  const cols = new Set(db.prepare('PRAGMA table_info(accounts)').all().map((c) => c.name));
  const hasSavesTable = !!db.prepare("SELECT name FROM sqlite_master WHERE type = 'table' AND name = 'saves'").get();
  const saveCols = hasSavesTable
    ? new Set(db.prepare('PRAGMA table_info(saves)').all().map((c) => c.name))
    : new Set();

  const tx = db.transaction(() => {
    if (!cols.has('email')) db.exec('ALTER TABLE accounts ADD COLUMN email TEXT');
    if (!cols.has('steam_id')) db.exec('ALTER TABLE accounts ADD COLUMN steam_id TEXT');
    // Premium (Dez/2026): libera engaste/fusão de gemas pelo menu em qualquer lugar. Sem Premium = só no Anão.
    if (!cols.has('is_premium')) db.exec('ALTER TABLE accounts ADD COLUMN is_premium INTEGER NOT NULL DEFAULT 0');
    if (!cols.has('premium_until')) db.exec('ALTER TABLE accounts ADD COLUMN premium_until TEXT');

    if (hasSavesTable) {
      if (!saveCols.has('campaign_id')) db.exec('ALTER TABLE saves ADD COLUMN campaign_id TEXT');
      if (!saveCols.has('hero_name')) db.exec('ALTER TABLE saves ADD COLUMN hero_name TEXT');
      if (!saveCols.has('hero_level')) db.exec('ALTER TABLE saves ADD COLUMN hero_level INTEGER');
      if (!saveCols.has('location_label')) db.exec('ALTER TABLE saves ADD COLUMN location_label TEXT');
      if (!saveCols.has('scene_name')) db.exec('ALTER TABLE saves ADD COLUMN scene_name TEXT');
      if (!saveCols.has('slot_kind')) db.exec("ALTER TABLE saves ADD COLUMN slot_kind TEXT DEFAULT 'manual'");
      if (!saveCols.has('content_sha256')) db.exec('ALTER TABLE saves ADD COLUMN content_sha256 TEXT');
      if (!saveCols.has('client_saved_at')) db.exec('ALTER TABLE saves ADD COLUMN client_saved_at TEXT');
      db.exec('CREATE INDEX IF NOT EXISTS idx_saves_account_campaign ON saves(account_id, campaign_id) WHERE campaign_id IS NOT NULL;');
    }

    db.exec(`
      CREATE UNIQUE INDEX IF NOT EXISTS idx_accounts_email ON accounts(email COLLATE NOCASE) WHERE email IS NOT NULL;
      CREATE UNIQUE INDEX IF NOT EXISTS idx_accounts_steam_id ON accounts(steam_id) WHERE steam_id IS NOT NULL;
      CREATE TABLE IF NOT EXISTS password_resets (
        id INTEGER PRIMARY KEY AUTOINCREMENT,
        account_id TEXT NOT NULL REFERENCES accounts(id) ON DELETE CASCADE,
        email TEXT NOT NULL,
        code_salt TEXT NOT NULL,
        code_hash TEXT NOT NULL,
        attempts INTEGER NOT NULL DEFAULT 0,
        created_at TEXT NOT NULL,
        expires_at TEXT NOT NULL,
        used_at TEXT
      );
      CREATE INDEX IF NOT EXISTS idx_pwreset_account ON password_resets(account_id);
      CREATE INDEX IF NOT EXISTS idx_pwreset_email ON password_resets(email COLLATE NOCASE);
      CREATE TABLE IF NOT EXISTS checkpoint_history (
        id INTEGER PRIMARY KEY AUTOINCREMENT,
        account_id TEXT NOT NULL REFERENCES accounts(id) ON DELETE CASCADE,
        campaign_id TEXT NOT NULL DEFAULT '',
        slot TEXT NOT NULL,
        version INTEGER NOT NULL,
        location_label TEXT NOT NULL DEFAULT '',
        scene_name TEXT NOT NULL DEFAULT '',
        hero_name TEXT NOT NULL DEFAULT '',
        hero_level INTEGER NOT NULL DEFAULT 1,
        content_sha256 TEXT NOT NULL DEFAULT '',
        created_at TEXT NOT NULL
      );
      CREATE INDEX IF NOT EXISTS idx_cp_history_acc_camp ON checkpoint_history(account_id, campaign_id, id DESC);
    `);
  });
  tx();
}

export function createAccountStore(db, { now = () => new Date(), sendEmail = sendPasswordRecoveryEmail, gemRules, gemMode, onSaveStored = null } = {}) {
  // Engaste de Gemas: valida o manifesto data.gems enviado junto do save (o save em si vem cifrado).
  const gems = gemRules === undefined ? getDefaultGemRules() : gemRules;
  const gemsMode = gemMode || gemValidationMode();
  const hashLimit = createSemaphore(2);
  let dummyHashPromise = null;
  const dummyHash = () => (dummyHashPromise ??= argon2.hash('pd-dummy-password-for-timing', ARGON_OPTS));

  const q = {
    accByNorm: db.prepare('SELECT * FROM accounts WHERE username_norm = ?'),
    accByEmail: db.prepare('SELECT * FROM accounts WHERE email = ? COLLATE NOCASE'),
    accById: db.prepare('SELECT * FROM accounts WHERE id = ?'),
    insAcc: db.prepare(`INSERT INTO accounts (id, username, username_norm, display_name, password_hash, created_at, updated_at, last_login_at, email)
                        VALUES (@id, @username, @username_norm, @display_name, @password_hash, @now, @now, @now, @email)`),
    touchLogin: db.prepare('UPDATE accounts SET last_login_at = ? WHERE id = ?'),
    setPw: db.prepare('UPDATE accounts SET password_hash = ?, updated_at = ? WHERE id = ?'),
    setEmailOnce: db.prepare('UPDATE accounts SET email = ?, updated_at = ? WHERE id = ? AND email IS NULL'),
    delAcc: db.prepare('DELETE FROM accounts WHERE id = ?'),
    insSess: db.prepare(`INSERT INTO sessions (account_id, token_hash, remember, created_at, expires_at, last_used_at)
                         VALUES (?, ?, ?, ?, ?, ?)`),
    sessByHash: db.prepare('SELECT * FROM sessions WHERE token_hash = ?'),
    delSessByHash: db.prepare('DELETE FROM sessions WHERE token_hash = ?'),
    delSessByAcc: db.prepare('DELETE FROM sessions WHERE account_id = ?'),
    touchSess: db.prepare('UPDATE sessions SET last_used_at = ? WHERE id = ?'),
    purgeExpired: db.prepare('DELETE FROM sessions WHERE expires_at <= ?'),
    delResetByAcc: db.prepare('DELETE FROM password_resets WHERE account_id = ?'),
    insReset: db.prepare(`INSERT INTO password_resets (account_id, email, code_salt, code_hash, attempts, created_at, expires_at, used_at)
                          VALUES (?, ?, ?, ?, 0, ?, ?, NULL)`),
    latestResetByAcc: db.prepare('SELECT * FROM password_resets WHERE account_id = ? AND used_at IS NULL ORDER BY id DESC LIMIT 1'),
    bumpResetAttempts: db.prepare('UPDATE password_resets SET attempts = attempts + 1 WHERE id = ?'),
    markResetUsed: db.prepare('UPDATE password_resets SET used_at = ? WHERE id = ?'),
    purgeExpiredResets: db.prepare('DELETE FROM password_resets WHERE expires_at <= ?'),
    listSaves: db.prepare(`SELECT slot, version, size_bytes, updated_at, campaign_id, hero_name, hero_level, location_label, scene_name, slot_kind, client_saved_at
                           FROM saves WHERE account_id = ? ORDER BY slot`),
    listSavesByCampaign: db.prepare(`SELECT slot, version, size_bytes, updated_at, campaign_id, hero_name, hero_level, location_label, scene_name, slot_kind, client_saved_at
                                     FROM saves WHERE account_id = ? AND campaign_id = ? COLLATE NOCASE ORDER BY updated_at DESC, slot`),
    countSaves: db.prepare('SELECT COUNT(*) AS n FROM saves WHERE account_id = ?'),
    getSave: db.prepare('SELECT * FROM saves WHERE account_id = ? AND slot = ?'),
    insSave: db.prepare(`INSERT INTO saves (account_id, slot, data, version, size_bytes, updated_at, campaign_id, hero_name, hero_level, location_label, scene_name, slot_kind, content_sha256, client_saved_at)
                         VALUES (?, ?, ?, 1, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?)`),
    updSave: db.prepare(`UPDATE saves
                         SET data = ?, version = version + 1, size_bytes = ?, updated_at = ?,
                             campaign_id = ?, hero_name = ?, hero_level = ?, location_label = ?,
                             scene_name = ?, slot_kind = ?, content_sha256 = ?, client_saved_at = ?
                         WHERE account_id = ? AND slot = ? AND version = ?`),
    delSave: db.prepare('DELETE FROM saves WHERE account_id = ? AND slot = ? AND version = ?'),
    insCheckpointHistory: db.prepare(`INSERT INTO checkpoint_history
      (account_id, campaign_id, slot, version, location_label, scene_name, hero_name, hero_level, content_sha256, created_at)
      VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?)`),
    trimCheckpointHistory: db.prepare(`DELETE FROM checkpoint_history
      WHERE account_id = ? AND campaign_id = ? AND id NOT IN (
        SELECT id FROM checkpoint_history WHERE account_id = ? AND campaign_id = ? ORDER BY id DESC LIMIT 50
      )`),
    listCheckpointsAll: db.prepare(`SELECT id, campaign_id, slot, version, location_label, scene_name, hero_name, hero_level, created_at
                                    FROM checkpoint_history WHERE account_id = ? ORDER BY id DESC LIMIT ?`),
    listCheckpointsByCampaign: db.prepare(`SELECT id, campaign_id, slot, version, location_label, scene_name, hero_name, hero_level, created_at
                                           FROM checkpoint_history WHERE account_id = ? AND campaign_id = ? COLLATE NOCASE ORDER BY id DESC LIMIT ?`),
    resolveCampaignCheckpoints: db.prepare(`SELECT * FROM saves
                                            WHERE account_id = ? AND campaign_id = ? COLLATE NOCASE
                                            ORDER BY CASE slot_kind
                                              WHEN 'campaign_checkpoint' THEN 0
                                              WHEN 'disc_checkpoint' THEN 1
                                              WHEN 'boss_autocheckpoint' THEN 2
                                              ELSE 3 END,
                                              updated_at DESC
                                            LIMIT 1`),
  };

  const iso = () => now().toISOString();

  function publicAccount(row) {
    return {
      accountId: row.id, username: row.username, displayName: row.display_name, email: row.email ?? null, createdAt: row.created_at,
      isPremium: isPremiumActive(row, now()), premiumUntil: row.premium_until ?? null,
    };
  }

  function issueSession(accountId, remember) {
    const token = newToken();
    const created = now();
    const expires = new Date(created.getTime() + (remember ? SESSION_REMEMBER_MS : SESSION_SHORT_MS));
    q.insSess.run(accountId, sha256Hex(token), remember ? 1 : 0, created.toISOString(), expires.toISOString(), created.toISOString());
    return { token, expiresAt: expires.toISOString(), remember: !!remember };
  }

  function validateUsername(username) {
    const clean = String(username ?? '').trim();
    if (!USERNAME_RE.test(clean)) return { error: 'Usuário inválido: use 3 a 24 letras, números, espaço, _ . - (o e-mail vai no campo E-MAIL).' };
    return { clean };
  }

  function validateEmail(email) {
    const clean = normalizeEmail(email);
    if (!clean) return { error: 'Informe seu e-mail para criar a conta.', code: 'email_required' };
    if (clean.length > MAX_EMAIL_LEN || !EMAIL_RE.test(clean)) return { error: 'E-mail inválido. Exemplo: nome@exemplo.com', code: 'invalid_email' };
    return { clean };
  }

  const emailTaken = () => ({ status: 409, body: { ok: false, error: 'Este e-mail já tem uma conta. Use a aba ENTRAR.', code: 'email_taken' } });
  const usernameTaken = (u) => ({ status: 409, body: { ok: false, error: `O usuário '${u}' já existe. Escolha outro.`, code: 'username_taken' } });

  function validatePassword(pw) {
    if (typeof pw !== 'string' || pw.length < 6 || pw.length > 128) {
      return 'Senha inválida: use de 6 a 128 caracteres.';
    }
    return null;
  }

  return {
    db,

    async register({ email, username, password, displayName, remember30d }) {
      const em = validateEmail(email);
      if (em.error) return { status: 400, body: { ok: false, error: em.error, code: em.code } };
      const u = validateUsername(username);
      if (u.error) return { status: 400, body: { ok: false, error: u.error, code: 'invalid_username' } };
      const pwErr = validatePassword(password);
      if (pwErr) return { status: 400, body: { ok: false, error: pwErr, code: 'invalid_password' } };
      const norm = normalizeUsername(u.clean);
      if (q.accByEmail.get(em.clean)) return emailTaken();
      if (q.accByNorm.get(norm)) return usernameTaken(u.clean);
      let dn = String(displayName ?? '').trim() || u.clean;
      if (dn.length > 32) dn = dn.slice(0, 32);
      const hash = await hashLimit(() => argon2.hash(password, ARGON_OPTS));
      const id = newAccountId();
      try {
        q.insAcc.run({ id, username: u.clean, username_norm: norm, display_name: dn, password_hash: hash, now: iso(), email: em.clean });
      } catch (e) {
        if (String(e.code).startsWith('SQLITE_CONSTRAINT')) {
          return /email/i.test(String(e.message)) ? emailTaken() : usernameTaken(u.clean);
        }
        throw e;
      }
      const session = issueSession(id, !!remember30d);
      return { status: 201, body: { ok: true, account: publicAccount(q.accById.get(id)), ...session } };
    },

    /** identifier = e-mail (tem '@') ou usuário. */
    async verifyCredentials(identifier, password) {
      const raw = String(identifier ?? '').trim();
      let row = null;
      if (raw.includes('@')) row = q.accByEmail.get(normalizeEmail(raw)) ?? null;
      else { const norm = normalizeUsername(raw); row = norm ? q.accByNorm.get(norm) : null; }
      if (!row || typeof password !== 'string' || password.length === 0 || password.length > 128) {
        // Mesmo custo de tempo para usuário inexistente.
        await hashLimit(async () => { try { await argon2.verify(await dummyHash(), 'x' + String(password ?? '')); } catch { /* */ } });
        return null;
      }
      const ok = await hashLimit(() => argon2.verify(row.password_hash, password));
      return ok ? row : null;
    },

    async login({ login, email, username, password, remember30d }) {
      const identifier = loginIdentifier({ login, email, username });
      const row = await this.verifyCredentials(identifier, password);
      if (!row) return { status: 401, body: { ok: false, error: 'E-mail/usuário ou senha incorretos.', code: 'invalid_credentials' } };
      q.touchLogin.run(iso(), row.id);
      const session = issueSession(row.id, !!remember30d);
      return { status: 200, body: { ok: true, account: publicAccount(row), ...session } };
    },

    authenticate(token) {
      if (typeof token !== 'string' || token.length < 20 || token.length > 200) return null;
      const s = q.sessByHash.get(sha256Hex(token));
      if (!s) return null;
      if (s.expires_at <= iso()) {
        q.delSessByHash.run(s.token_hash);
        return null;
      }
      const acc = q.accById.get(s.account_id);
      if (!acc) return null;
      q.touchSess.run(iso(), s.id);
      return { session: s, account: acc };
    },

    /** Uso administrativo (painel/loja): liga ou desliga o Premium. premiumUntil ISO opcional (null = sem validade). */
    setPremium(accountId, { isPremium, premiumUntil = null } = {}) {
      const row = q.accById.get(accountId);
      if (!row) return { ok: false, code: 'not_found' };
      db.prepare('UPDATE accounts SET is_premium = ?, premium_until = ?, updated_at = ? WHERE id = ?')
        .run(isPremium ? 1 : 0, premiumUntil ? String(premiumUntil) : null, iso(), accountId);
      return { ok: true, account: publicAccount(q.accById.get(accountId)) };
    },

    validateSession(auth) {
      return { status: 200, body: { ok: true, account: publicAccount(auth.account), expiresAt: auth.session.expires_at, remember: !!auth.session.remember } };
    },

    refreshSession(auth, { remember30d } = {}) {
      const remember = typeof remember30d === 'boolean' ? remember30d : !!auth.session.remember;
      const tx = db.transaction(() => {
        q.delSessByHash.run(auth.session.token_hash);
        return issueSession(auth.account.id, remember);
      });
      const session = tx();
      return { status: 200, body: { ok: true, account: publicAccount(auth.account), ...session } };
    },

    logout(auth, { all } = {}) {
      if (all) q.delSessByAcc.run(auth.account.id);
      else q.delSessByHash.run(auth.session.token_hash);
      return { status: 200, body: { ok: true } };
    },

    /** Conta antiga sem e-mail: define o e-mail UMA vez (mesmas regras do cadastro). */
    setEmail(auth, { email } = {}) {
      if (auth.account.email) {
        return { status: 409, body: { ok: false, error: 'Esta conta já tem e-mail.', code: 'email_already_set' } };
      }
      const em = validateEmail(email);
      if (em.error) return { status: 400, body: { ok: false, error: em.error, code: em.code } };
      const other = q.accByEmail.get(em.clean);
      if (other && other.id !== auth.account.id) return emailTaken();
      let changed;
      try {
        changed = q.setEmailOnce.run(em.clean, iso(), auth.account.id).changes;
      } catch (e) {
        if (String(e.code).startsWith('SQLITE_CONSTRAINT')) return emailTaken();
        throw e;
      }
      if (changed !== 1) return { status: 409, body: { ok: false, error: 'Esta conta já tem e-mail.', code: 'email_already_set' } };
      return { status: 200, body: { ok: true, account: publicAccount(q.accById.get(auth.account.id)) } };
    },

    async changePassword(auth, { currentPassword, newPassword, remember30d }) {
      const pwErr = validatePassword(newPassword);
      if (pwErr) return { status: 400, body: { ok: false, error: pwErr, code: 'invalid_password' } };
      const ok = typeof currentPassword === 'string' && currentPassword.length <= 128 &&
        await hashLimit(() => argon2.verify(auth.account.password_hash, currentPassword));
      if (!ok) return { status: 401, body: { ok: false, error: 'Senha atual incorreta.', code: 'invalid_credentials' } };
      const hash = await hashLimit(() => argon2.hash(newPassword, ARGON_OPTS));
      const tx = db.transaction(() => {
        q.setPw.run(hash, iso(), auth.account.id);
        q.delSessByAcc.run(auth.account.id); // revoga TODAS as sessões
        return issueSession(auth.account.id, remember30d === undefined ? !!auth.session.remember : !!remember30d);
      });
      const session = tx();
      return { status: 200, body: { ok: true, revokedOtherSessions: true, ...session } };
    },

    async deleteAccount(auth, { password }) {
      const ok = typeof password === 'string' && password.length <= 128 &&
        await hashLimit(() => argon2.verify(auth.account.password_hash, password));
      if (!ok) return { status: 401, body: { ok: false, error: 'Senha incorreta.', code: 'invalid_credentials' } };
      const accountId = auth.account.id;
      const campaignTables = [
        'account_story_progress',
        'account_anchor_fates',
        'account_quest_progress',
        'account_daily_missions',
        'account_daily_chest_claims',
        'account_cosmic_acts',
        'account_phase_progress',
        'account_crew_scenes',
        'player_planet_conquests',
        'player_cosmic_acts',
        'player_space_bounties',
        'player_space_bounty_quotes',
        'account_habitat_discoveries',
        'account_lore_shrines',
      ];
      const conquestAuxTables = [
        'conquest_battle_sessions',
        'conquest_defeat_cooldowns',
        'conquest_wallet_ledger',
      ];
      const marketTables = [
        'market_merchant_counted_events',
        'market_merchant_progress',
        'market_wishlist',
        'market_notifications',
      ];
      const tablesToPurge = [...campaignTables, ...conquestAuxTables, ...marketTables];
      const tx = db.transaction(() => {
        for (const tbl of tablesToPurge) {
          const exists = db.prepare("SELECT 1 FROM sqlite_master WHERE type = 'table' AND name = ?").get(tbl);
          if (exists) {
            db.prepare(`DELETE FROM ${tbl} WHERE account_id = ?`).run(accountId);
          }
        }
        q.delAcc.run(accountId); // sessões, saves, password_resets e checkpoint_history caem por ON DELETE CASCADE
      });
      tx();
      return {
        status: 200,
        body: {
          ok: true,
          deleted: true,
          purgedCampaignTables: campaignTables.length,
          purgedAuxTables: conquestAuxTables.length,
          purgedMarketTables: marketTables.length,
          purgedTotalTables: tablesToPurge.length,
        },
      };
    },

    listSaves(auth, { campaignId } = {}) {
      const cleanCampaign = normalizeCampaignId(campaignId);
      const rows = cleanCampaign
        ? q.listSavesByCampaign.all(auth.account.id, cleanCampaign)
        : q.listSaves.all(auth.account.id);
      const saves = rows.map((r) => ({
        slot: r.slot,
        version: r.version,
        sizeBytes: r.size_bytes,
        updatedAt: r.updated_at,
        campaignId: r.campaign_id ?? null,
        heroName: r.hero_name ?? null,
        heroLevel: r.hero_level ?? null,
        locationLabel: r.location_label ?? null,
        sceneName: r.scene_name ?? null,
        slotKind: r.slot_kind ?? inferSlotKind(r.slot),
        clientSavedAt: r.client_saved_at ?? null,
      }));
      return { status: 200, body: { ok: true, saves } };
    },

    getSave(auth, slot, { campaignId } = {}) {
      if (!SLOT_RE.test(slot)) return { status: 400, body: { ok: false, error: 'Slot inválido.', code: 'invalid_slot' } };
      const r = q.getSave.get(auth.account.id, slot);
      if (!r) return { status: 404, body: { ok: false, error: 'Save não encontrado.', code: 'not_found' } };
      const expectedCampaign = normalizeCampaignId(campaignId);
      if (expectedCampaign && r.campaign_id && r.campaign_id.toLowerCase() !== expectedCampaign.toLowerCase()) {
        return {
          status: 409,
          body: {
            ok: false,
            code: 'campaign_mismatch',
            error: 'Este slot pertence a outra campanha e foi bloqueado para evitar mistura de checkpoints.',
            serverVersion: r.version,
            serverUpdatedAt: r.updated_at,
            serverCampaignId: r.campaign_id,
          },
        };
      }
      return {
        status: 200,
        body: {
          ok: true,
          slot: r.slot,
          version: r.version,
          updatedAt: r.updated_at,
          campaignId: r.campaign_id ?? null,
          data: JSON.parse(r.data),
        },
      };
    },

    putSave(auth, slot, { data, baseVersion, meta, autoCheckpoint, gameProfile } = {}) {
      if (!SLOT_RE.test(slot)) return { status: 400, body: { ok: false, error: 'Slot inválido.', code: 'invalid_slot' } };
      if (data === undefined || data === null) return { status: 400, body: { ok: false, error: 'Campo data obrigatório.', code: 'invalid_data' } };
      const base = Number(baseVersion);
      if (!Number.isInteger(base) || base < 0) {
        return { status: 400, body: { ok: false, error: 'baseVersion inteiro >= 0 obrigatório.', code: 'invalid_version' } };
      }
      let gemReport = null;
      if (gems && gemsMode !== 'off' && typeof data === 'object' && data.gems !== undefined && data.gems !== null) {
        gemReport = gems.validateManifest(data.gems);
        if (!gemReport.ok && gemsMode === 'enforce') {
          return {
            status: 422,
            body: { ok: false, code: 'invalid_gem_sockets', error: 'Engaste de gemas inválido no save.', errors: gemReport.errors.slice(0, 20) },
          };
        }
      }
      // Regra Premium: engaste mudou desde o último save deste slot e o cliente diz que foi pelo menu.
      // Sem Premium isso só pode acontecer no Anão (gemsVenue = 'dwarf_workshop'). Cliente antigo sem o campo = só aviso.
      let gemVenueWarning = null;
      if (gems && gemsMode !== 'off' && typeof data === 'object' && data.gems && typeof data.gems === 'object') {
        const prevRow = q.getSave.get(auth.account.id, slot);
        let prevGems = null;
        if (prevRow) { try { prevGems = JSON.parse(prevRow.data)?.gems ?? null; } catch { prevGems = null; } }
        if (prevGems && gemSocketSignature(prevGems) !== gemSocketSignature(data.gems)) {
          const venue = normalizeGemVenue(data.gemsVenue);
          if (venue === null) {
            gemVenueWarning = 'legacy_client_without_gems_venue';
          } else {
            const access = evaluateGemWorkbenchAccess({ isPremium: isPremiumActive(auth.account, now()), venue });
            if (!access.ok) {
              if (gemsMode === 'enforce') {
                return { status: 403, body: { ok: false, code: access.code, error: access.error } };
              }
              gemVenueWarning = access.code;
            }
          }
        }
      }
      const text = JSON.stringify(data);
      const size = Buffer.byteLength(text, 'utf8');
      if (size > MAX_SAVE_BYTES) return { status: 413, body: { ok: false, error: 'Save grande demais.', code: 'too_large' } };
      const cleanMeta = sanitizeSaveMeta(slot, meta);
      const isAutoCp = autoCheckpoint === true
        || cleanMeta.slotKind === 'campaign_checkpoint'
        || cleanMeta.slotKind === 'boss_autocheckpoint'
        || cleanMeta.slotKind === 'disc_checkpoint';
      const contentHash = sha256Hex(text);
      const t = iso();

      const tx = db.transaction(() => {
        const cur = q.getSave.get(auth.account.id, slot);
        if (!cur) {
          if (base !== 0) return { conflict: true, cur: null };
          if (q.countSaves.get(auth.account.id).n >= MAX_SLOTS_PER_ACCOUNT) return { full: true };
          q.insSave.run(
            auth.account.id, slot, text, size, t,
            cleanMeta.campaignId, cleanMeta.heroName, cleanMeta.heroLevel,
            cleanMeta.locationLabel, cleanMeta.sceneName, cleanMeta.slotKind,
            contentHash, cleanMeta.clientSavedAt,
          );
          if (isAutoCp) {
            const histCamp = cleanMeta.campaignId || '';
            q.insCheckpointHistory.run(
              auth.account.id, histCamp, slot, 1,
              cleanMeta.locationLabel || '', cleanMeta.sceneName || '',
              cleanMeta.heroName || '', cleanMeta.heroLevel || 1, contentHash, t,
            );
            q.trimCheckpointHistory.run(auth.account.id, histCamp, auth.account.id, histCamp);
          }
          return { version: 1, campaignId: cleanMeta.campaignId };
        }

        // Guardrail anti-vazamento: auto-checkpoint NUNCA pode sobrescrever um slot pertencente a OUTRA campanha!
        if (autoCheckpoint === true && cur.campaign_id && cleanMeta.campaignId
            && cur.campaign_id.toLowerCase() !== cleanMeta.campaignId.toLowerCase()) {
          return { campaignConflict: true, cur };
        }

        if (cur.version !== base) return { conflict: true, cur };

        const finalCampaignId = cleanMeta.campaignId || cur.campaign_id || null;
        const finalHeroName = cleanMeta.heroName || cur.hero_name || null;
        const finalHeroLevel = cleanMeta.heroLevel ?? cur.hero_level ?? null;
        const finalLocation = cleanMeta.locationLabel || cur.location_label || null;
        const finalScene = cleanMeta.sceneName || cur.scene_name || null;
        const finalSlotKind = cleanMeta.slotKind || cur.slot_kind || inferSlotKind(slot);
        const finalClientSavedAt = cleanMeta.clientSavedAt || cur.client_saved_at || null;
        const nextVersion = base + 1;

        q.updSave.run(
          text, size, t,
          finalCampaignId, finalHeroName, finalHeroLevel,
          finalLocation, finalScene, finalSlotKind,
          contentHash, finalClientSavedAt,
          auth.account.id, slot, base,
        );

        if (isAutoCp) {
          const histCamp = finalCampaignId || '';
          q.insCheckpointHistory.run(
            auth.account.id, histCamp, slot, nextVersion,
            finalLocation || '', finalScene || '',
            finalHeroName || '', finalHeroLevel || 1, contentHash, t,
          );
          q.trimCheckpointHistory.run(auth.account.id, histCamp, auth.account.id, histCamp);
        }
        return { version: nextVersion, campaignId: finalCampaignId };
      });
      const r = tx();
      if (r.full) return { status: 400, body: { ok: false, error: 'Limite de slots atingido.', code: 'too_many_slots' } };
      if (r.campaignConflict) {
        return {
          status: 409,
          body: {
            ok: false,
            code: 'campaign_mismatch',
            error: 'Auto-checkpoint bloqueado: este slot pertence a outra campanha.',
            serverVersion: r.cur ? r.cur.version : 0,
            serverUpdatedAt: r.cur ? r.cur.updated_at : null,
            serverCampaignId: r.cur ? r.cur.campaign_id : null,
          },
        };
      }
      if (r.conflict) {
        return {
          status: 409,
          body: {
            ok: false,
            code: 'version_conflict',
            error: 'Save no servidor mudou (conflito de versão).',
            serverVersion: r.cur ? r.cur.version : 0,
            serverUpdatedAt: r.cur ? r.cur.updated_at : null,
            serverCampaignId: r.cur ? r.cur.campaign_id : null,
          },
        };
      }
      const okBody = { ok: true, slot, version: r.version, updatedAt: t, campaignId: r.campaignId ?? null };
      if (gemVenueWarning) okBody.gemVenueWarning = gemVenueWarning;
      if (gemReport && (gemReport.warnings.length || gemReport.errors.length)) {
        okBody.gemWarnings = [...gemReport.errors, ...gemReport.warnings].slice(0, 20);
      }
      if (onSaveStored && gameProfile && typeof gameProfile === 'object') {
        try { onSaveStored(auth.account.id, slot, gameProfile); } catch { /* não bloqueia o save */ }
      }
      return { status: 200, body: okBody };
    },

    listCheckpoints(auth, { campaignId, limit } = {}) {
      const cleanCampaign = normalizeCampaignId(campaignId);
      const parsedLimit = Number(limit);
      const capped = Number.isFinite(parsedLimit) && parsedLimit >= 1 ? Math.min(50, Math.floor(parsedLimit)) : 25;
      const rows = cleanCampaign
        ? q.listCheckpointsByCampaign.all(auth.account.id, cleanCampaign, capped)
        : q.listCheckpointsAll.all(auth.account.id, capped);
      const checkpoints = rows.map((r) => ({
        id: r.id,
        campaignId: r.campaign_id,
        slot: r.slot,
        version: r.version,
        locationLabel: r.location_label,
        sceneName: r.scene_name,
        heroName: r.hero_name,
        heroLevel: r.hero_level,
        createdAt: r.created_at,
      }));
      return { status: 200, body: { ok: true, checkpoints } };
    },

    resolveLatestCheckpoint(auth, { campaignId } = {}) {
      const cleanCampaign = normalizeCampaignId(campaignId);
      if (!cleanCampaign) {
        return { status: 400, body: { ok: false, error: 'campaignId obrigatório para resolver checkpoint.', code: 'invalid_campaign' } };
      }
      const r = q.resolveCampaignCheckpoints.get(auth.account.id, cleanCampaign);
      if (!r) {
        return { status: 404, body: { ok: false, error: 'Nenhum checkpoint encontrado para esta campanha.', code: 'not_found' } };
      }
      return {
        status: 200,
        body: {
          ok: true,
          slot: r.slot,
          version: r.version,
          updatedAt: r.updated_at,
          campaignId: r.campaign_id,
          data: JSON.parse(r.data),
        },
      };
    },

    deleteSave(auth, slot, { baseVersion }) {
      if (!SLOT_RE.test(slot)) return { status: 400, body: { ok: false, error: 'Slot inválido.', code: 'invalid_slot' } };
      const base = Number(baseVersion);
      const cur = q.getSave.get(auth.account.id, slot);
      if (!cur) return { status: 404, body: { ok: false, error: 'Save não encontrado.', code: 'not_found' } };
      if (!Number.isInteger(base) || cur.version !== base) {
        return { status: 409, body: { ok: false, code: 'version_conflict', error: 'Conflito de versão.', serverVersion: cur.version, serverUpdatedAt: cur.updated_at } };
      }
      q.delSave.run(auth.account.id, slot, base);
      return { status: 200, body: { ok: true, deleted: true } };
    },

    async requestPasswordReset(body = {}) {
      const id = loginIdentifier(body);
      if (!id) {
        return { status: 400, body: { ok: false, error: 'Informe o e-mail ou usuário da sua conta.', code: 'identifier_required' } };
      }

      const isEmail = id.includes('@');
      if (isEmail && (id.length > MAX_EMAIL_LEN || !EMAIL_RE.test(normalizeEmail(id)))) {
        return { status: 400, body: { ok: false, error: 'E-mail inválido. Exemplo: nome@exemplo.com', code: 'invalid_email' } };
      }

      const row = isEmail
        ? q.accByEmail.get(normalizeEmail(id))
        : q.accByNorm.get(normalizeUsername(id));

      // Resposta neutra quando não encontrado (evita enumeração de contas), mas avisa se conta antiga não tem e-mail.
      if (!row) {
        return {
          status: 200,
          body: { ok: true, message: 'Se a conta possuir e-mail cadastrado, enviamos um código de 6 dígitos para sua caixa de entrada.' },
        };
      }
      if (!row.email) {
        return {
          status: 400,
          body: { ok: false, error: 'Esta conta ainda não tem um e-mail vinculado para recuperação.', code: 'no_email_linked' },
        };
      }

      const code = String(crypto.randomInt(100000, 1000000));
      const salt = crypto.randomBytes(16).toString('hex');
      const codeHash = sha256Hex(`${salt}|${code}`);
      const created = now();
      const expires = new Date(created.getTime() + PASSWORD_RESET_TTL_MS);

      const tx = db.transaction(() => {
        q.delResetByAcc.run(row.id);
        q.insReset.run(row.id, row.email, salt, codeHash, created.toISOString(), expires.toISOString());
      });
      tx();

      const sent = await sendEmail({
        to: row.email,
        username: row.username,
        code,
        expiresMinutes: Math.round(PASSWORD_RESET_TTL_MS / 60000),
      });

      if (!sent || !sent.ok) {
        q.delResetByAcc.run(row.id);
        return {
          status: 502,
          body: { ok: false, error: sent?.error || 'Não foi possível enviar o e-mail de recuperação agora.', code: 'email_send_failed' },
        };
      }

      return {
        status: 200,
        body: { ok: true, message: 'Código de recuperação enviado! Verifique seu e-mail (e a caixa de spam).' },
      };
    },

    async resetPasswordWithCode(body = {}) {
      const id = loginIdentifier(body);
      const code = String(body?.code ?? '').replace(/\s+/g, '').trim();
      const newPassword = String(body?.newPassword ?? '');

      if (!id) return { status: 400, body: { ok: false, error: 'Informe o e-mail ou usuário.', code: 'identifier_required' } };
      if (!/^\d{6}$/.test(code)) return { status: 400, body: { ok: false, error: 'Informe o código de 6 dígitos enviado por e-mail.', code: 'invalid_code' } };
      const pwErr = validatePassword(newPassword);
      if (pwErr) return { status: 400, body: { ok: false, error: pwErr, code: 'invalid_password' } };

      const row = id.includes('@')
        ? q.accByEmail.get(normalizeEmail(id))
        : q.accByNorm.get(normalizeUsername(id));
      if (!row) return { status: 400, body: { ok: false, error: 'Código inválido ou expirado.', code: 'invalid_code' } };

      const resetRow = q.latestResetByAcc.get(row.id);
      const nowIso = iso();
      if (!resetRow || resetRow.expires_at <= nowIso || resetRow.attempts >= PASSWORD_RESET_MAX_ATTEMPTS) {
        return { status: 400, body: { ok: false, error: 'Código inválido ou expirado. Solicite um novo código.', code: 'code_expired' } };
      }

      const attemptHash = sha256Hex(`${resetRow.code_salt}|${code}`);
      const aBuf = Buffer.from(attemptHash, 'hex');
      const bBuf = Buffer.from(resetRow.code_hash, 'hex');
      const match = aBuf.length === bBuf.length && crypto.timingSafeEqual(aBuf, bBuf);
      if (!match) {
        q.bumpResetAttempts.run(resetRow.id);
        return { status: 400, body: { ok: false, error: 'Código incorreto. Verifique o e-mail e tente novamente.', code: 'invalid_code' } };
      }

      const hash = await hashLimit(() => argon2.hash(newPassword, ARGON_OPTS));
      const tx = db.transaction(() => {
        q.setPw.run(hash, nowIso, row.id);
        q.markResetUsed.run(nowIso, resetRow.id);
        q.delSessByAcc.run(row.id);
      });
      tx();

      return {
        status: 200,
        body: { ok: true, message: 'Senha redefinida com sucesso! Você já pode entrar com sua nova senha.', account: publicAccount(row) },
      };
    },

    purgeExpiredSessions() {
      const t = iso();
      q.purgeExpiredResets.run(t);
      return q.purgeExpired.run(t).changes;
    },
  };
}

// =============================================================================
// HTTP: /api/account/*
// =============================================================================
export const CORS_HEADERS = {
  'Access-Control-Allow-Origin': '*',
  'Access-Control-Allow-Methods': 'GET, POST, PUT, PATCH, DELETE, OPTIONS',
  'Access-Control-Allow-Headers': 'Content-Type, Authorization, Last-Event-ID, Idempotency-Key, X-Internal-Key',
};

class HttpError extends Error {
  constructor(status, code, message) { super(message); this.status = status; this.code = code; }
}

async function readJsonBody(req, limit) {
  const declared = Number(req.headers['content-length'] || 0);
  if (declared > limit) throw new HttpError(413, 'too_large', 'Corpo grande demais.');
  const chunks = [];
  let total = 0;
  for await (const chunk of req) {
    total += chunk.length;
    if (total > limit) throw new HttpError(413, 'too_large', 'Corpo grande demais.');
    chunks.push(chunk);
  }
  const raw = Buffer.concat(chunks).toString('utf8');
  if (!raw) return {};
  try {
    const parsed = JSON.parse(raw);
    if (!parsed || typeof parsed !== 'object' || Array.isArray(parsed)) throw new Error('x');
    return parsed;
  } catch {
    throw new HttpError(400, 'invalid_json', 'JSON inválido.');
  }
}

/** Campo de login: aceita "login", "email" ou "username" (builds antigos mandam só username). */
export function loginIdentifier(body) {
  for (const k of ['login', 'email', 'username']) {
    const v = String(body?.[k] ?? '').trim();
    if (v) return v;
  }
  return '';
}

function bearer(req) {
  const h = req.headers.authorization || '';
  const m = /^Bearer\s+([A-Za-z0-9_\-]{20,200})$/.exec(h);
  return m ? m[1] : null;
}

export function createAccountHttpHandler(store, { trustProxy = false, limiter = createRateLimiter() } = {}) {
  function clientIp(req) {
    const remote = req.socket?.remoteAddress || 'unknown';
    // O nginx local (HTTPS) repassa o IP real em X-Real-IP; só confia quando a conexão vem do loopback.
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
    res.writeHead(status, { 'Content-Type': 'application/json; charset=utf-8', 'Cache-Control': 'no-store', ...CORS_HEADERS, ...extra });
    res.end(JSON.stringify(body));
  }

  function limited(res, r) {
    send(res, 429, { ok: false, error: 'Muitas tentativas. Aguarde e tente de novo.', code: 'rate_limited', retryAfterSec: r.retryAfterSec },
      { 'Retry-After': String(r.retryAfterSec) });
  }

  return async function handle(req, res, pathname) {
    if (!pathname.startsWith('/api/account')) return false;
    const ip = clientIp(req);
    try {
      const method = req.method;

      if (method === 'POST' && pathname === '/api/account/register') {
        // Só cadastros bem-sucedidos contam no limite de 5/h por IP; erros de digitação
        // contam num teto anti-abuso separado e generoso (30/h por IP).
        const HOUR = 60 * 60 * 1000;
        const okKey = `reg-ok:${ip}`, failKey = `reg-fail:${ip}`;
        const rOk = limiter.peek(okKey, REGISTER_OK_PER_HOUR);
        if (!rOk.allowed) { limited(res, rOk); return true; }
        const rFail = limiter.peek(failKey, REGISTER_FAIL_PER_HOUR);
        if (!rFail.allowed) { limited(res, rFail); return true; }
        let out;
        try {
          out = await store.register(await readJsonBody(req, MAX_AUTH_BODY));
        } catch (e) {
          if (e instanceof HttpError) limiter.hit(failKey, REGISTER_FAIL_PER_HOUR, HOUR);
          throw e;
        }
        if (out.status === 201) limiter.hit(okKey, REGISTER_OK_PER_HOUR, HOUR);
        else if (out.status < 500) limiter.hit(failKey, REGISTER_FAIL_PER_HOUR, HOUR);
        send(res, out.status, out.body);
        return true;
      }

      if (method === 'POST' && pathname === '/api/account/login') {
        const body = await readJsonBody(req, MAX_AUTH_BODY);
        const userKey = normalizeUsername(loginIdentifier(body)).slice(0, 64);
        const rIp = limiter.hit(`login-ip:${ip}`, 30, 15 * 60 * 1000);
        const rUser = limiter.hit(`login-user:${ip}:${userKey}`, 8, 15 * 60 * 1000);
        const rAll = limiter.hit(`login-user-all:${userKey}`, 40, 15 * 60 * 1000); // contra força bruta distribuída
        if (!rIp.allowed) { limited(res, rIp); return true; }
        if (!rUser.allowed) { limited(res, rUser); return true; }
        if (!rAll.allowed) { limited(res, rAll); return true; }
        const out = await store.login(body);
        if (out.status === 200) limiter.reset(`login-user:${ip}:${userKey}`);
        send(res, out.status, out.body);
        return true;
      }

      if (method === 'POST' && pathname === '/api/account/forgot-password') {
        const body = await readJsonBody(req, MAX_AUTH_BODY);
        const idKey = normalizeUsername(loginIdentifier(body)).slice(0, 64);
        const rIp = limiter.hit(`pwreset-ip:${ip}`, 6, 15 * 60 * 1000);
        const rId = limiter.hit(`pwreset-id:${idKey}`, 3, 15 * 60 * 1000);
        if (!rIp.allowed) { limited(res, rIp); return true; }
        if (!rId.allowed) { limited(res, rId); return true; }
        const out = await store.requestPasswordReset(body);
        send(res, out.status, out.body);
        return true;
      }

      if (method === 'POST' && pathname === '/api/account/reset-password') {
        const body = await readJsonBody(req, MAX_AUTH_BODY);
        const rIp = limiter.hit(`pwreset-confirm-ip:${ip}`, 12, 15 * 60 * 1000);
        if (!rIp.allowed) { limited(res, rIp); return true; }
        const out = await store.resetPasswordWithCode(body);
        send(res, out.status, out.body);
        return true;
      }

      // ---- rotas autenticadas (Bearer token) ----
      const token = bearer(req);
      const rTok = limiter.hit(`auth-ip:${ip}`, 240, 60 * 1000);
      if (!rTok.allowed) { limited(res, rTok); return true; }
      const auth = token ? store.authenticate(token) : null;
      if (!auth) {
        send(res, 401, { ok: false, error: 'Sessão inválida ou expirada.', code: 'invalid_session' });
        return true;
      }

      let out = null;
      if (method === 'GET' && pathname === '/api/account/session') out = store.validateSession(auth);
      else if (method === 'POST' && pathname === '/api/account/session/refresh') out = store.refreshSession(auth, await readJsonBody(req, MAX_AUTH_BODY));
      else if (method === 'POST' && pathname === '/api/account/logout') {
        const body = await readJsonBody(req, MAX_AUTH_BODY);
        out = store.logout(auth, { all: body.all === true });
      } else if (method === 'POST' && pathname === '/api/account/email') {
        const r = limiter.hit(`email:${auth.account.id}`, 10, 15 * 60 * 1000);
        if (!r.allowed) { limited(res, r); return true; }
        out = store.setEmail(auth, await readJsonBody(req, MAX_AUTH_BODY));
      } else if (method === 'POST' && pathname === '/api/account/change-password') {
        const r = limiter.hit(`chpw:${auth.account.id}`, 5, 15 * 60 * 1000);
        if (!r.allowed) { limited(res, r); return true; }
        out = await store.changePassword(auth, await readJsonBody(req, MAX_AUTH_BODY));
      } else if (method === 'DELETE' && pathname === '/api/account') {
        const r = limiter.hit(`del:${auth.account.id}`, 5, 15 * 60 * 1000);
        if (!r.allowed) { limited(res, r); return true; }
        out = await store.deleteAccount(auth, await readJsonBody(req, MAX_AUTH_BODY));
      } else if (method === 'GET' && pathname === '/api/account/saves') {
        const query = new URL(req.url, 'http://localhost').searchParams;
        out = store.listSaves(auth, { campaignId: query.get('campaignId') });
      } else if (method === 'GET' && pathname === '/api/account/checkpoints') {
        const query = new URL(req.url, 'http://localhost').searchParams;
        out = store.listCheckpoints(auth, { campaignId: query.get('campaignId'), limit: query.get('limit') });
      } else if (method === 'POST' && pathname === '/api/account/saves/resolve-checkpoint') {
        out = store.resolveLatestCheckpoint(auth, await readJsonBody(req, MAX_AUTH_BODY));
      } else if (pathname.startsWith('/api/account/saves/')) {
        const slot = decodeURIComponent(pathname.slice('/api/account/saves/'.length));
        if (method === 'GET') {
          const query = new URL(req.url, 'http://localhost').searchParams;
          out = store.getSave(auth, slot, { campaignId: query.get('campaignId') });
        }
        else if (method === 'PUT') out = store.putSave(auth, slot, await readJsonBody(req, MAX_SAVE_BYTES + 64 * 1024));
        else if (method === 'DELETE') out = store.deleteSave(auth, slot, await readJsonBody(req, MAX_AUTH_BODY));
      }

      if (!out) out = { status: 404, body: { ok: false, error: 'Rota não encontrada', code: 'not_found' } };
      send(res, out.status, out.body);
      return true;
    } catch (err) {
      if (err instanceof HttpError) {
        send(res, err.status, { ok: false, error: err.message, code: err.code });
      } else {
        console.error('[account] erro interno:', err && err.name, err && err.code);
        send(res, 500, { ok: false, error: 'Erro interno.', code: 'internal' });
      }
      return true;
    }
  };
}
