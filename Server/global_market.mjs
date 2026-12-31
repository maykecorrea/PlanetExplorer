// =============================================================================
// Planet Discover — Mercado Global Online (Leilao / Casa de Comercio Galactica)
// SQLite WAL (compartilha o banco de contas) + Bearer Auth + Rate Limit
// Rotas: /api/market/*
// =============================================================================
import crypto from 'node:crypto';
import { CORS_HEADERS, createRateLimiter } from './account_store.mjs';

export const MARKET_TAX_RATE = 0.05;
export const MARKET_MAX_ACTIVE_LISTINGS_PER_ACCOUNT = 30;
export const MARKET_DEFAULT_EXPIRY_MS = 7 * 24 * 60 * 60 * 1000;
export const MARKET_CATEGORIES = new Set([
  'all',
  'equipment',
  'potions',
  'minerals',
  'gems',
  'food',
  'materials',
  'blueprints',
  'other',
]);
export const MARKET_BLOCKED_ITEM_IDS = new Set([
  'eq_backpack_t1',
  'eq_backpack_t2',
  'eq_backpack_t3',
]);

export const NPC_MARKET_SELLER_ID = 'npc_global_exchange';
export const NPC_MARKET_SELLER_NAME = 'Consórcio Áurea';
const NPC_ARCHIVE_BUYER_ID = 'npc_archive_buyer';
const NPC_ARCHIVE_BUYER_NAME = 'Mercador de Órbita';

const VALID_SORTS = new Set(['price_asc', 'price_desc', 'newest']);
const ITEM_ID_RE = /^[A-Za-z0-9_\-.]{1,96}$/;
const FALLBACK_BLOCKED_PREFIXES = ['pet_', 'frag_', 'key_', 'relic_'];
const MAX_QUANTITY = 9999;
const MAX_UNIT_PRICE_SOB = 99999999;
const MAX_QUALITY = 3;
const MAX_MARKET_BODY = 32 * 1024;
const MAX_EXPIRE_BATCH = 500;
const LOOPBACK = new Set(['127.0.0.1', '::1', '::ffff:127.0.0.1']);

const STARTER_LISTINGS = Object.freeze([
  { id: 'mkt_seed_01', itemId: 'pot_heal', itemName: 'Poção de Vida Inicial (T1)', category: 'potions', quality: 0, quantity: 25, unitPriceSob: 38 },
  { id: 'mkt_seed_02', itemId: 'pot_mana', itemName: 'Poção de Mana Inicial (T1)', category: 'potions', quality: 0, quantity: 20, unitPriceSob: 48 },
  { id: 'mkt_seed_03', itemId: 'pot_heal_t2', itemName: 'Poção de Vida Refinada (T2)', category: 'potions', quality: 1, quantity: 12, unitPriceSob: 105 },
  { id: 'mkt_seed_04', itemId: 'ore_iron', itemName: 'Minério de Ferro', category: 'minerals', quality: 0, quantity: 40, unitPriceSob: 36 },
  { id: 'mkt_seed_05', itemId: 'ore_crystal', itemName: 'Cristal Aether', category: 'minerals', quality: 1, quantity: 18, unitPriceSob: 102 },
  { id: 'mkt_seed_06', itemId: 'ore_meteor', itemName: 'Fragmento Meteórico', category: 'minerals', quality: 2, quantity: 8, unitPriceSob: 195 },
  { id: 'mkt_seed_07', itemId: 'res_metals', itemName: 'Metais', category: 'minerals', quality: 0, quantity: 50, unitPriceSob: 52 },
  { id: 'mkt_seed_08', itemId: 'res_minerals', itemName: 'Minerais', category: 'minerals', quality: 0, quantity: 45, unitPriceSob: 64 },
  { id: 'mkt_seed_09', itemId: 'res_organic', itemName: 'Matéria Orgânica', category: 'minerals', quality: 0, quantity: 50, unitPriceSob: 46 },
  { id: 'mkt_seed_10', itemId: 'item_warp_fuel', itemName: 'Célula de Dobra', category: 'blueprints', quality: 0, quantity: 16, unitPriceSob: 68 },
  { id: 'mkt_seed_11', itemId: 'food_travel_ration', itemName: 'Ração de Viagem Comum', category: 'food', quality: 0, quantity: 30, unitPriceSob: 24 },
  { id: 'mkt_seed_12', itemId: 'gem_rubi_t1', itemName: 'Gema Rubi Bruta (T1)', category: 'gems', quality: 0, quantity: 6, unitPriceSob: 135 },
  { id: 'mkt_seed_13', itemId: 'gem_safira_t1', itemName: 'Gema Safira Bruta (T1)', category: 'gems', quality: 0, quantity: 6, unitPriceSob: 130 },
  { id: 'mkt_seed_14', itemId: 'gem_diamante_t1', itemName: 'Gema Diamante Bruta (T1)', category: 'gems', quality: 0, quantity: 5, unitPriceSob: 140 },
]);

const STARTER_SALES = Object.freeze([
  { id: 'mks_seed_01', listingId: 'mkt_seed_01', itemId: 'pot_heal', itemName: 'Poção de Vida Inicial (T1)', category: 'potions', quality: 0, quantity: 5, unitPriceSob: 36, agoMs: 12 * 60 * 60 * 1000 },
  { id: 'mks_seed_02', listingId: 'mkt_seed_04', itemId: 'ore_iron', itemName: 'Minério de Ferro', category: 'minerals', quality: 0, quantity: 10, unitPriceSob: 34, agoMs: 8 * 60 * 60 * 1000 },
  { id: 'mks_seed_03', listingId: 'mkt_seed_05', itemId: 'ore_crystal', itemName: 'Cristal Aether', category: 'minerals', quality: 1, quantity: 4, unitPriceSob: 98, agoMs: 5 * 60 * 60 * 1000 },
  { id: 'mks_seed_04', listingId: 'mkt_seed_12', itemId: 'gem_rubi_t1', itemName: 'Gema Rubi Bruta (T1)', category: 'gems', quality: 0, quantity: 2, unitPriceSob: 132, agoMs: 2 * 60 * 60 * 1000 },
]);

export function computeMarketFee(totalSob) {
  const amount = Math.floor(Number(totalSob) || 0);
  if (amount < 20) return 0;
  return Math.max(1, Math.floor(amount * MARKET_TAX_RATE));
}

function sanitizeText(raw, maxLen) {
  const cleaned = String(raw ?? '')
    .replace(/[\r\n\t]+/g, ' ')
    .replace(/[\x00-\x1F\x7F]/g, '')
    .trim();
  return cleaned.slice(0, maxLen);
}

function escapeLike(str) {
  return String(str).replace(/[\\%_]/g, (ch) => `\\${ch}`);
}

function parseStrictInt(raw) {
  if (typeof raw === 'number') return Number.isInteger(raw) ? raw : null;
  if (typeof raw === 'string') {
    const trimmed = raw.trim();
    if (!/^-?\d+$/.test(trimmed)) return null;
    const n = Number(trimmed);
    return Number.isSafeInteger(n) ? n : null;
  }
  return null;
}

function resolveNowMs(nowFn) {
  const value = nowFn();
  return value instanceof Date ? value.getTime() : Math.floor(Number(value));
}

function resolveAccountName(account, override = '') {
  return sanitizeText(override, 40)
    || sanitizeText(account?.display_name, 40)
    || sanitizeText(account?.displayName, 40)
    || sanitizeText(account?.username, 40)
    || 'Explorador';
}

function newId(prefix) {
  return `${prefix}_${crypto.randomBytes(8).toString('hex')}`;
}

export function ensureGlobalMarketSchema(db) {
  db.exec(`
    CREATE TABLE IF NOT EXISTS market_listings (
      id TEXT PRIMARY KEY,
      seller_account_id TEXT NOT NULL,
      seller_name TEXT NOT NULL,
      item_id TEXT NOT NULL,
      item_name TEXT NOT NULL,
      category TEXT NOT NULL,
      quality INTEGER NOT NULL DEFAULT 0,
      quantity INTEGER NOT NULL,
      remaining_qty INTEGER NOT NULL,
      unit_price_sob INTEGER NOT NULL,
      status TEXT NOT NULL,
      expires_at INTEGER NOT NULL,
      created_at INTEGER NOT NULL,
      updated_at INTEGER NOT NULL
    );
    CREATE INDEX IF NOT EXISTS idx_market_listings_browse ON market_listings(status, category, unit_price_sob);
    CREATE INDEX IF NOT EXISTS idx_market_listings_seller ON market_listings(seller_account_id, status);
    CREATE INDEX IF NOT EXISTS idx_market_listings_item ON market_listings(item_id, status);

    CREATE TABLE IF NOT EXISTS market_sales_history (
      id TEXT PRIMARY KEY,
      listing_id TEXT NOT NULL,
      item_id TEXT NOT NULL,
      item_name TEXT NOT NULL,
      category TEXT NOT NULL,
      quality INTEGER NOT NULL,
      quantity INTEGER NOT NULL,
      unit_price_sob INTEGER NOT NULL,
      total_sob INTEGER NOT NULL,
      fee_sob INTEGER NOT NULL,
      seller_account_id TEXT NOT NULL,
      seller_name TEXT NOT NULL,
      buyer_account_id TEXT NOT NULL,
      buyer_name TEXT NOT NULL,
      sold_at INTEGER NOT NULL
    );
    CREATE INDEX IF NOT EXISTS idx_market_sales_item ON market_sales_history(item_id, sold_at);
    CREATE INDEX IF NOT EXISTS idx_market_sales_seller ON market_sales_history(seller_account_id, sold_at);
    CREATE INDEX IF NOT EXISTS idx_market_sales_buyer ON market_sales_history(buyer_account_id, sold_at);

    CREATE TABLE IF NOT EXISTS market_mailbox (
      id TEXT PRIMARY KEY,
      account_id TEXT NOT NULL,
      kind TEXT NOT NULL,
      listing_id TEXT NOT NULL DEFAULT '',
      item_id TEXT NOT NULL DEFAULT '',
      item_name TEXT NOT NULL DEFAULT '',
      category TEXT NOT NULL DEFAULT 'other',
      quality INTEGER NOT NULL DEFAULT 0,
      quantity INTEGER NOT NULL DEFAULT 0,
      sob_amount INTEGER NOT NULL DEFAULT 0,
      note TEXT NOT NULL DEFAULT '',
      created_at INTEGER NOT NULL,
      claimed_at INTEGER
    );
    CREATE INDEX IF NOT EXISTS idx_market_mailbox_account ON market_mailbox(account_id, claimed_at);
  `);
}

export function seedStarterMarketListingsIfEmpty(db, nowMs = Date.now()) {
  const existingListings = Number(db.prepare('SELECT COUNT(*) AS cnt FROM market_listings').get()?.cnt || 0);
  if (existingListings > 0) return 0;

  const ts = Math.floor(Number(nowMs) || Date.now());
  const npcExpiresAt = ts + MARKET_DEFAULT_EXPIRY_MS * 4;
  const insListing = db.prepare(`
    INSERT OR IGNORE INTO market_listings (
      id, seller_account_id, seller_name, item_id, item_name, category,
      quality, quantity, remaining_qty, unit_price_sob, status,
      expires_at, created_at, updated_at
    ) VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?, 'active', ?, ?, ?)
  `);
  const insSale = db.prepare(`
    INSERT OR IGNORE INTO market_sales_history (
      id, listing_id, item_id, item_name, category, quality, quantity,
      unit_price_sob, total_sob, fee_sob, seller_account_id, seller_name,
      buyer_account_id, buyer_name, sold_at
    ) VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?)
  `);

  const salesCount = Number(db.prepare('SELECT COUNT(*) AS cnt FROM market_sales_history').get()?.cnt || 0);
  let inserted = 0;
  const tx = db.transaction(() => {
    for (let i = 0; i < STARTER_LISTINGS.length; i++) {
      const s = STARTER_LISTINGS[i];
      const createdAt = ts - (STARTER_LISTINGS.length - i) * 60 * 1000;
      const info = insListing.run(
        s.id,
        NPC_MARKET_SELLER_ID,
        NPC_MARKET_SELLER_NAME,
        s.itemId,
        s.itemName,
        s.category,
        s.quality,
        s.quantity,
        s.quantity,
        s.unitPriceSob,
        npcExpiresAt,
        createdAt,
        createdAt,
      );
      inserted += info.changes;
    }

    if (salesCount === 0) {
      for (const h of STARTER_SALES) {
        const totalSob = h.quantity * h.unitPriceSob;
        const feeSob = computeMarketFee(totalSob);
        insSale.run(
          h.id,
          h.listingId,
          h.itemId,
          h.itemName,
          h.category,
          h.quality,
          h.quantity,
          h.unitPriceSob,
          totalSob,
          feeSob,
          NPC_MARKET_SELLER_ID,
          NPC_MARKET_SELLER_NAME,
          NPC_ARCHIVE_BUYER_ID,
          NPC_ARCHIVE_BUYER_NAME,
          ts - h.agoMs,
        );
      }
    }
  });
  tx();
  return inserted;
}

function formatListing(row) {
  if (!row) return null;
  const remainingQty = Number(row.remaining_qty || 0);
  const unitPriceSob = Number(row.unit_price_sob || 0);
  return {
    id: row.id,
    sellerAccountId: row.seller_account_id,
    sellerName: row.seller_name,
    isNpc: row.seller_account_id === NPC_MARKET_SELLER_ID,
    itemId: row.item_id,
    itemName: row.item_name,
    category: row.category,
    quality: Number(row.quality || 0),
    quantity: Number(row.quantity || 0),
    remainingQty,
    unitPriceSob,
    totalRemainingSob: remainingQty * unitPriceSob,
    status: row.status,
    expiresAt: Number(row.expires_at || 0),
    createdAt: Number(row.created_at || 0),
    updatedAt: Number(row.updated_at || 0),
  };
}

function formatSale(row) {
  if (!row) return null;
  return {
    id: row.id,
    listingId: row.listing_id,
    itemId: row.item_id,
    itemName: row.item_name,
    category: row.category,
    quality: Number(row.quality || 0),
    quantity: Number(row.quantity || 0),
    unitPriceSob: Number(row.unit_price_sob || 0),
    totalSob: Number(row.total_sob || 0),
    feeSob: Number(row.fee_sob || 0),
    sellerAccountId: row.seller_account_id,
    sellerName: row.seller_name,
    buyerAccountId: row.buyer_account_id,
    buyerName: row.buyer_name,
    soldAt: Number(row.sold_at || 0),
  };
}

function formatMailbox(row) {
  if (!row) return null;
  const claimedAt = row.claimed_at === null || row.claimed_at === undefined ? null : Number(row.claimed_at);
  return {
    id: row.id,
    accountId: row.account_id,
    kind: row.kind,
    listingId: row.listing_id || '',
    itemId: row.item_id || '',
    itemName: row.item_name || '',
    category: row.category || 'other',
    quality: Number(row.quality || 0),
    quantity: Number(row.quantity || 0),
    sobAmount: Number(row.sob_amount || 0),
    note: row.note || '',
    createdAt: Number(row.created_at || 0),
    claimedAt,
    claimed: claimedAt !== null,
  };
}

export function createGlobalMarketStore(db, { now = () => Date.now(), seedStarter = true, gemRules = null } = {}) {
  ensureGlobalMarketSchema(db);
  if (seedStarter) seedStarterMarketListingsIfEmpty(db, resolveNowMs(now));

  const st = {
    findExpiredBatch: db.prepare(`
      SELECT * FROM market_listings
      WHERE status = 'active' AND expires_at <= ?
      LIMIT ?
    `),
    markExpired: db.prepare(`
      UPDATE market_listings
      SET status = 'expired', updated_at = ?
      WHERE id = ? AND status = 'active'
    `),
    countActiveAll: db.prepare(`
      SELECT COUNT(*) AS cnt FROM market_listings
      WHERE status = 'active' AND expires_at > ? AND remaining_qty > 0
    `),
    countActiveBySeller: db.prepare(`
      SELECT COUNT(*) AS cnt FROM market_listings
      WHERE seller_account_id = ? AND status = 'active' AND expires_at > ? AND remaining_qty > 0
    `),
    findListingById: db.prepare('SELECT * FROM market_listings WHERE id = ?'),
    insertListing: db.prepare(`
      INSERT INTO market_listings (
        id, seller_account_id, seller_name, item_id, item_name, category,
        quality, quantity, remaining_qty, unit_price_sob, status,
        expires_at, created_at, updated_at
      ) VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?, 'active', ?, ?, ?)
    `),
    decrementListing: db.prepare(`
      UPDATE market_listings
      SET remaining_qty = remaining_qty - ?,
          status = CASE WHEN remaining_qty - ? <= 0 THEN 'sold' ELSE 'active' END,
          updated_at = ?
      WHERE id = ? AND status = 'active' AND expires_at > ? AND remaining_qty >= ?
    `),
    cancelListing: db.prepare(`
      UPDATE market_listings
      SET status = 'cancelled', updated_at = ?
      WHERE id = ? AND status = 'active'
    `),
    insertSale: db.prepare(`
      INSERT INTO market_sales_history (
        id, listing_id, item_id, item_name, category, quality, quantity,
        unit_price_sob, total_sob, fee_sob, seller_account_id, seller_name,
        buyer_account_id, buyer_name, sold_at
      ) VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?)
    `),
    findSaleById: db.prepare('SELECT * FROM market_sales_history WHERE id = ?'),
    insertMailbox: db.prepare(`
      INSERT INTO market_mailbox (
        id, account_id, kind, listing_id, item_id, item_name, category,
        quality, quantity, sob_amount, note, created_at, claimed_at
      ) VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, NULL)
    `),
    findMailboxById: db.prepare('SELECT * FROM market_mailbox WHERE id = ?'),
    listMyListings: db.prepare(`
      SELECT * FROM market_listings
      WHERE seller_account_id = ?
      ORDER BY CASE status WHEN 'active' THEN 0 ELSE 1 END ASC, updated_at DESC
      LIMIT 100
    `),
    listMyMailbox: db.prepare(`
      SELECT * FROM market_mailbox
      WHERE account_id = ?
      ORDER BY CASE WHEN claimed_at IS NULL THEN 0 ELSE 1 END ASC, created_at DESC
      LIMIT 100
    `),
    countPendingMailbox: db.prepare(`
      SELECT COUNT(*) AS cnt FROM market_mailbox
      WHERE account_id = ? AND claimed_at IS NULL
    `),
    listUnclaimedMailbox: db.prepare(`
      SELECT * FROM market_mailbox
      WHERE account_id = ? AND claimed_at IS NULL
      ORDER BY created_at ASC
    `),
    claimMailboxOne: db.prepare(`
      UPDATE market_mailbox
      SET claimed_at = ?
      WHERE id = ? AND account_id = ? AND claimed_at IS NULL
    `),
    claimMailboxAll: db.prepare(`
      UPDATE market_mailbox
      SET claimed_at = ?
      WHERE account_id = ? AND claimed_at IS NULL
    `),
    listMyRecentSales: db.prepare(`
      SELECT * FROM market_sales_history
      WHERE seller_account_id = ? OR buyer_account_id = ?
      ORDER BY sold_at DESC
      LIMIT 40
    `),
    itemSalesStats: db.prepare(`
      SELECT
        COUNT(*) AS cnt,
        ROUND(AVG(unit_price_sob)) AS avg_price,
        MIN(unit_price_sob) AS min_price,
        MAX(unit_price_sob) AS max_price
      FROM market_sales_history
      WHERE LOWER(item_id) = LOWER(?)
    `),
    itemRecentSales: db.prepare(`
      SELECT * FROM market_sales_history
      WHERE LOWER(item_id) = LOWER(?)
      ORDER BY sold_at DESC
      LIMIT 25
    `),
    itemActiveLowest: db.prepare(`
      SELECT MIN(unit_price_sob) AS min_price
      FROM market_listings
      WHERE LOWER(item_id) = LOWER(?) AND status = 'active' AND expires_at > ? AND remaining_qty > 0
    `),
  };

  function expireStaleListings(ts) {
    const expired = st.findExpiredBatch.all(ts, MAX_EXPIRE_BATCH);
    if (expired.length === 0) return 0;
    const tx = db.transaction(() => {
      let count = 0;
      for (const row of expired) {
        const info = st.markExpired.run(ts, row.id);
        if (info.changes !== 1) continue;
        count++;
        if (Number(row.remaining_qty || 0) > 0 && row.seller_account_id !== NPC_MARKET_SELLER_ID) {
          st.insertMailbox.run(
            newId('mkm'),
            row.seller_account_id,
            'item_return',
            row.id,
            row.item_id,
            row.item_name,
            row.category,
            row.quality,
            row.remaining_qty,
            0,
            'Anúncio expirado — item devolvido.',
            ts,
          );
        }
      }
      return count;
    });
    return tx();
  }

  function listListings({ category = 'all', search = '', sort = 'price_asc', limit = 50, offset = 0 } = {}) {
    const ts = resolveNowMs(now);
    expireStaleListings(ts);

    const rawCat = String(category ?? 'all').trim().toLowerCase() || 'all';
    if (!MARKET_CATEGORIES.has(rawCat)) {
      return {
        status: 400,
        body: { ok: false, code: 'invalid_category', error: 'Categoria de mercado inválida.' },
      };
    }

    const rawSort = String(sort ?? 'price_asc').trim().toLowerCase() || 'price_asc';
    const orderKey = VALID_SORTS.has(rawSort) ? rawSort : 'price_asc';
    const orderSql = orderKey === 'price_desc'
      ? 'unit_price_sob DESC, created_at DESC, id ASC'
      : (orderKey === 'newest' ? 'created_at DESC, id DESC' : 'unit_price_sob ASC, created_at DESC, id ASC');

    const lim = Math.max(1, Math.min(100, Math.floor(Number(limit) || 50)));
    const off = Math.max(0, Math.floor(Number(offset) || 0));
    const q = sanitizeText(search, 64).toLowerCase();

    const where = [`status = 'active'`, 'expires_at > ?', 'remaining_qty > 0'];
    const params = [ts];
    if (rawCat !== 'all') {
      where.push('category = ?');
      params.push(rawCat);
    }
    if (q) {
      const like = `%${escapeLike(q)}%`;
      where.push(`(LOWER(item_name) LIKE ? ESCAPE '\\' OR LOWER(item_id) LIKE ? ESCAPE '\\' OR LOWER(seller_name) LIKE ? ESCAPE '\\')`);
      params.push(like, like, like);
    }
    const whereSql = where.join(' AND ');

    const totalRow = db.prepare(`SELECT COUNT(*) AS cnt FROM market_listings WHERE ${whereSql}`).get(...params);
    const rows = db.prepare(`
      SELECT * FROM market_listings
      WHERE ${whereSql}
      ORDER BY ${orderSql}
      LIMIT ? OFFSET ?
    `).all(...params, lim, off);
    const activeCount = Number(st.countActiveAll.get(ts)?.cnt || 0);

    return {
      status: 200,
      body: {
        ok: true,
        listings: rows.map(formatListing),
        total: Number(totalRow?.cnt || 0),
        activeCount,
      },
    };
  }

  function getMyMarket(accountId) {
    const id = String(accountId ?? '').trim();
    if (!id) {
      return { status: 400, body: { ok: false, code: 'invalid_account', error: 'Conta inválida.' } };
    }
    const ts = resolveNowMs(now);
    expireStaleListings(ts);

    const listings = st.listMyListings.all(id).map(formatListing);
    const mailbox = st.listMyMailbox.all(id).map(formatMailbox);
    const recentSales = st.listMyRecentSales.all(id, id).map(formatSale);
    const pendingClaimCount = Number(st.countPendingMailbox.get(id)?.cnt || 0);

    return {
      status: 200,
      body: {
        ok: true,
        listings,
        mailbox,
        recentSales,
        pendingClaimCount,
      },
    };
  }

  function getItemStats(itemId) {
    const rawId = String(itemId ?? '').trim();
    if (!ITEM_ID_RE.test(rawId)) {
      return { status: 400, body: { ok: false, code: 'invalid_item_id', error: 'Identificador de item inválido.' } };
    }
    const ts = resolveNowMs(now);
    expireStaleListings(ts);

    const normalizedId = rawId.toLowerCase();
    const stats = st.itemSalesStats.get(normalizedId);
    const lowestRow = st.itemActiveLowest.get(normalizedId, ts);
    const recentSales = st.itemRecentSales.all(normalizedId).map(formatSale);
    const count = Number(stats?.cnt || 0);

    return {
      status: 200,
      body: {
        ok: true,
        itemId: normalizedId,
        avgPrice: count > 0 ? Number(stats.avg_price || 0) : 0,
        minPrice: count > 0 ? Number(stats.min_price || 0) : 0,
        maxPrice: count > 0 ? Number(stats.max_price || 0) : 0,
        activeLowest: lowestRow?.min_price === null || lowestRow?.min_price === undefined ? 0 : Number(lowestRow.min_price),
        recentSalesCount: count,
        recentSales,
      },
    };
  }

  function createListing(account, payload = {}) {
    const accountId = String(account?.id ?? '').trim();
    if (!accountId) {
      return { status: 401, body: { ok: false, code: 'invalid_session', error: 'Sessão inválida.' } };
    }
    if (!payload || typeof payload !== 'object' || Array.isArray(payload)) {
      return { status: 400, body: { ok: false, code: 'invalid_payload', error: 'Dados do anúncio inválidos.' } };
    }

    const rawItemId = String(payload.itemId ?? '').trim();
    if (!ITEM_ID_RE.test(rawItemId)) {
      return { status: 400, body: { ok: false, code: 'invalid_item_id', error: 'Identificador de item inválido.' } };
    }
    const itemId = rawItemId.toLowerCase();

    if (gemRules && typeof gemRules.validateItemAction === 'function') {
      const check = gemRules.validateItemAction({ action: 'list', itemId });
      if (!check.ok) {
        if (check.code === 'item_protected') {
          return {
            status: 422,
            body: {
              ok: false,
              code: 'item_protected',
              reason: check.reason || 'protected',
              itemId,
              error: 'Este item é protegido ou histórico e não pode ser anunciado no Mercado Global.',
            },
          };
        }
        return {
          status: 400,
          body: { ok: false, code: check.code || 'invalid_item_id', error: 'Não foi possível validar este item.' },
        };
      }
    }

    if (MARKET_BLOCKED_ITEM_IDS.has(itemId)) {
      return {
        status: 422,
        body: {
          ok: false,
          code: 'item_protected',
          reason: 'backpack_bound',
          itemId,
          error: 'Mochilas equipáveis não podem ser anunciadas no Mercado Global.',
        },
      };
    }

    if (FALLBACK_BLOCKED_PREFIXES.some((prefix) => itemId.startsWith(prefix))) {
      return {
        status: 422,
        body: {
          ok: false,
          code: 'item_protected',
          reason: itemId.startsWith('pet_') ? 'pet' : 'historical',
          itemId,
          error: 'Pets, fragmentos, chaves e relíquias não podem ser anunciados no Mercado Global.',
        },
      };
    }

    const quantity = parseStrictInt(payload.quantity);
    if (quantity === null || quantity < 1 || quantity > MAX_QUANTITY) {
      return {
        status: 400,
        body: { ok: false, code: 'invalid_quantity', error: `Quantidade deve ser um número inteiro entre 1 e ${MAX_QUANTITY}.` },
      };
    }

    const unitPriceSob = parseStrictInt(payload.unitPriceSob);
    if (unitPriceSob === null || unitPriceSob < 1 || unitPriceSob > MAX_UNIT_PRICE_SOB) {
      return {
        status: 400,
        body: { ok: false, code: 'invalid_price', error: `Preço unitário deve ser um inteiro entre 1 e ${MAX_UNIT_PRICE_SOB} SOB.` },
      };
    }

    const quality = payload.quality === undefined || payload.quality === null ? 0 : parseStrictInt(payload.quality);
    if (quality === null || quality < 0 || quality > MAX_QUALITY) {
      return {
        status: 400,
        body: { ok: false, code: 'invalid_quality', error: `Qualidade deve ser um inteiro entre 0 e ${MAX_QUALITY}.` },
      };
    }

    const category = String(payload.category ?? 'other').trim().toLowerCase() || 'other';
    if (category === 'all' || !MARKET_CATEGORIES.has(category)) {
      return {
        status: 400,
        body: { ok: false, code: 'invalid_category', error: 'Categoria de item inválida.' },
      };
    }

    const itemName = sanitizeText(payload.itemName, 80) || itemId;
    const sellerName = resolveAccountName(account, payload.sellerName);
    const ts = resolveNowMs(now);

    const tx = db.transaction(() => {
      expireStaleListings(ts);
      const activeCount = Number(st.countActiveBySeller.get(accountId, ts)?.cnt || 0);
      if (activeCount >= MARKET_MAX_ACTIVE_LISTINGS_PER_ACCOUNT) {
        return {
          status: 409,
          body: {
            ok: false,
            code: 'listing_limit_reached',
            error: `Limite de ${MARKET_MAX_ACTIVE_LISTINGS_PER_ACCOUNT} anúncios ativos atingido.`,
          },
        };
      }

      const id = newId('mkt');
      const expiresAt = ts + MARKET_DEFAULT_EXPIRY_MS;
      st.insertListing.run(
        id,
        accountId,
        sellerName,
        itemId,
        itemName,
        category,
        quality,
        quantity,
        quantity,
        unitPriceSob,
        expiresAt,
        ts,
        ts,
      );
      const created = st.findListingById.get(id);
      return {
        status: 201,
        body: { ok: true, listing: formatListing(created) },
      };
    });

    return tx();
  }

  function buyListing(account, listingId, { quantity = 1, deliverToMailboxOnly = false, buyerName = '' } = {}) {
    const buyerAccountId = String(account?.id ?? '').trim();
    if (!buyerAccountId) {
      return { status: 401, body: { ok: false, code: 'invalid_session', error: 'Sessão inválida.' } };
    }
    const id = String(listingId ?? '').trim();
    if (!id) {
      return { status: 404, body: { ok: false, code: 'listing_not_found', error: 'Anúncio não encontrado.' } };
    }
    const qty = parseStrictInt(quantity);
    if (qty === null || qty < 1 || qty > MAX_QUANTITY) {
      return { status: 400, body: { ok: false, code: 'insufficient_quantity', error: 'Quantidade solicitada inválida.' } };
    }

    const safeBuyerName = resolveAccountName(account, buyerName);
    const toMailbox = deliverToMailboxOnly === true;
    const ts = resolveNowMs(now);

    const tx = db.transaction(() => {
      expireStaleListings(ts);
      const listing = st.findListingById.get(id);
      if (!listing) {
        return { status: 404, body: { ok: false, code: 'listing_not_found', error: 'Anúncio não encontrado.' } };
      }
      if (listing.status !== 'active' || Number(listing.expires_at) <= ts || Number(listing.remaining_qty) <= 0) {
        return { status: 409, body: { ok: false, code: 'listing_not_active', error: 'Este anúncio não está mais disponível.' } };
      }
      if (listing.seller_account_id === buyerAccountId) {
        return { status: 400, body: { ok: false, code: 'cannot_buy_own_listing', error: 'Você não pode comprar o próprio anúncio.' } };
      }
      if (qty > Number(listing.remaining_qty)) {
        return {
          status: 400,
          body: {
            ok: false,
            code: 'insufficient_quantity',
            remainingQty: Number(listing.remaining_qty),
            error: `Quantidade disponível insuficiente (restam ${listing.remaining_qty}).`,
          },
        };
      }

      const upd = st.decrementListing.run(qty, qty, ts, listing.id, ts, qty);
      if (upd.changes !== 1) {
        return { status: 409, body: { ok: false, code: 'listing_not_active', error: 'Este anúncio já foi vendido ou alterado.' } };
      }

      const totalSob = qty * Number(listing.unit_price_sob);
      const feeSob = computeMarketFee(totalSob);
      const netSob = Math.max(0, totalSob - feeSob);

      const saleId = newId('mks');
      st.insertSale.run(
        saleId,
        listing.id,
        listing.item_id,
        listing.item_name,
        listing.category,
        listing.quality,
        qty,
        listing.unit_price_sob,
        totalSob,
        feeSob,
        listing.seller_account_id,
        listing.seller_name,
        buyerAccountId,
        safeBuyerName,
        ts,
      );

      if (listing.seller_account_id !== NPC_MARKET_SELLER_ID) {
        const proceedsNote = feeSob > 0
          ? `Venda concluída (taxa de 5%: ${feeSob} SOB descontados).`
          : 'Venda concluída (isento de taxa).';
        st.insertMailbox.run(
          newId('mkm'),
          listing.seller_account_id,
          'proceeds',
          listing.id,
          listing.item_id,
          listing.item_name,
          listing.category,
          listing.quality,
          qty,
          netSob,
          proceedsNote,
          ts,
        );
      }

      if (toMailbox) {
        st.insertMailbox.run(
          newId('mkm'),
          buyerAccountId,
          'purchase_overflow',
          listing.id,
          listing.item_id,
          listing.item_name,
          listing.category,
          listing.quality,
          qty,
          0,
          'Compra enviada ao Correio do Mercado.',
          ts,
        );
      }

      const updatedListing = st.findListingById.get(listing.id);
      const saleRow = st.findSaleById.get(saleId);
      return {
        status: 200,
        body: {
          ok: true,
          sale: formatSale(saleRow),
          listing: formatListing(updatedListing),
          totalSob,
          feeSob,
          deliveredToMailbox: toMailbox,
        },
      };
    });

    return tx();
  }

  function cancelListing(account, listingId) {
    const accountId = String(account?.id ?? '').trim();
    if (!accountId) {
      return { status: 401, body: { ok: false, code: 'invalid_session', error: 'Sessão inválida.' } };
    }
    const id = String(listingId ?? '').trim();
    if (!id) {
      return { status: 404, body: { ok: false, code: 'listing_not_found', error: 'Anúncio não encontrado.' } };
    }
    const ts = resolveNowMs(now);

    const tx = db.transaction(() => {
      expireStaleListings(ts);
      const listing = st.findListingById.get(id);
      if (!listing) {
        return { status: 404, body: { ok: false, code: 'listing_not_found', error: 'Anúncio não encontrado.' } };
      }
      if (listing.seller_account_id !== accountId) {
        return { status: 403, body: { ok: false, code: 'not_owner', error: 'Você só pode cancelar seus próprios anúncios.' } };
      }
      if (listing.status !== 'active') {
        return { status: 409, body: { ok: false, code: 'listing_not_active', error: 'Este anúncio não está mais ativo.' } };
      }

      const upd = st.cancelListing.run(ts, listing.id);
      if (upd.changes !== 1) {
        return { status: 409, body: { ok: false, code: 'listing_not_active', error: 'Este anúncio não está mais ativo.' } };
      }

      let mailRow = null;
      if (Number(listing.remaining_qty || 0) > 0) {
        const mailId = newId('mkm');
        st.insertMailbox.run(
          mailId,
          accountId,
          'item_return',
          listing.id,
          listing.item_id,
          listing.item_name,
          listing.category,
          listing.quality,
          listing.remaining_qty,
          0,
          'Anúncio cancelado — item devolvido.',
          ts,
        );
        mailRow = st.findMailboxById.get(mailId);
      }

      const updatedListing = st.findListingById.get(listing.id);
      return {
        status: 200,
        body: {
          ok: true,
          listing: formatListing(updatedListing),
          mail: mailRow ? formatMailbox(mailRow) : null,
        },
      };
    });

    return tx();
  }

  function claimMailboxItem(account, mailId) {
    const accountId = String(account?.id ?? '').trim();
    if (!accountId) {
      return { status: 401, body: { ok: false, code: 'invalid_session', error: 'Sessão inválida.' } };
    }
    const id = String(mailId ?? '').trim();
    if (!id) {
      return { status: 404, body: { ok: false, code: 'mail_not_found', error: 'Correspondência não encontrada.' } };
    }
    const ts = resolveNowMs(now);

    const tx = db.transaction(() => {
      const mail = st.findMailboxById.get(id);
      if (!mail) {
        return { status: 404, body: { ok: false, code: 'mail_not_found', error: 'Correspondência não encontrada.' } };
      }
      if (mail.account_id !== accountId) {
        return { status: 403, body: { ok: false, code: 'not_owner', error: 'Esta correspondência pertence a outra conta.' } };
      }
      if (mail.claimed_at !== null && mail.claimed_at !== undefined) {
        return { status: 409, body: { ok: false, code: 'already_claimed', error: 'Este item ou saldo já foi resgatado.' } };
      }

      const upd = st.claimMailboxOne.run(ts, mail.id, accountId);
      if (upd.changes !== 1) {
        return { status: 409, body: { ok: false, code: 'already_claimed', error: 'Este item ou saldo já foi resgatado.' } };
      }

      const updated = st.findMailboxById.get(mail.id);
      return { status: 200, body: { ok: true, claim: formatMailbox(updated) } };
    });

    return tx();
  }

  function claimAllMailbox(account) {
    const accountId = String(account?.id ?? '').trim();
    if (!accountId) {
      return { status: 401, body: { ok: false, code: 'invalid_session', error: 'Sessão inválida.' } };
    }
    const ts = resolveNowMs(now);

    const tx = db.transaction(() => {
      const pending = st.listUnclaimedMailbox.all(accountId);
      if (pending.length === 0) {
        return { status: 200, body: { ok: true, claims: [] } };
      }
      st.claimMailboxAll.run(ts, accountId);
      const claims = pending.map((row) => formatMailbox({ ...row, claimed_at: ts }));
      return { status: 200, body: { ok: true, claims } };
    });

    return tx();
  }

  return {
    listListings,
    getMyMarket,
    getItemStats,
    createListing,
    buyListing,
    cancelListing,
    claimMailboxItem,
    claimAllMailbox,
  };
}

// =============================================================================
// HTTP HANDLER (/api/market/*)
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

function safeDecode(raw) {
  try {
    return decodeURIComponent(raw);
  } catch {
    throw Object.assign(new Error('Identificador inválido na URL.'), { status: 400, code: 'invalid_id' });
  }
}

export function createGlobalMarketHttpHandler(accountStore, marketStore, { trustProxy = false, limiter = createRateLimiter() } = {}) {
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

  function enforceLimit(res, key, max, windowMs) {
    const rl = limiter.hit(key, max, windowMs);
    if (!rl.allowed) {
      send(
        res,
        429,
        {
          ok: false,
          code: 'rate_limited',
          error: `Aguarde ${rl.retryAfterSec}s antes de tentar novamente.`,
          retryAfterSec: rl.retryAfterSec,
        },
        { 'Retry-After': String(rl.retryAfterSec) },
      );
      return false;
    }
    return true;
  }

  return async function handle(req, res, pathname, url) {
    if (pathname !== '/api/market' && !pathname.startsWith('/api/market/')) return false;

    const method = req.method;
    const ip = clientIp(req);

    try {
      // ---- LEITURAS PUBLICAS ----
      if (method === 'GET' && pathname === '/api/market/listings') {
        const out = marketStore.listListings({
          category: url.searchParams.get('category') || 'all',
          search: url.searchParams.get('q') ?? url.searchParams.get('search') ?? '',
          sort: url.searchParams.get('sort') || 'price_asc',
          limit: url.searchParams.get('limit') || 50,
          offset: url.searchParams.get('offset') || 0,
        });
        send(res, out.status, out.body);
        return true;
      }

      let m;
      if (method === 'GET' && (m = /^\/api\/market\/item-stats\/([^/]+)$/.exec(pathname))) {
        const out = marketStore.getItemStats(safeDecode(m[1]));
        send(res, out.status, out.body);
        return true;
      }

      // ---- ROTAS AUTENTICADAS ----
      const token = bearer(req);
      const auth = token ? accountStore.authenticate(token) : null;
      if (!auth) {
        send(res, 401, { ok: false, code: 'invalid_session', error: 'Faça login online para operar no Mercado Global.' });
        return true;
      }

      if (method === 'GET' && pathname === '/api/market/my') {
        const out = marketStore.getMyMarket(auth.account.id);
        send(res, out.status, out.body);
        return true;
      }

      if (method === 'POST' && pathname === '/api/market/listings') {
        if (!enforceLimit(res, `market:list:${auth.account.id}:${ip}`, 15, 60_000)) return true;
        const body = await readJsonBody(req, MAX_MARKET_BODY);
        const out = marketStore.createListing(auth.account, body);
        send(res, out.status, out.body);
        return true;
      }

      if (method === 'POST' && (m = /^\/api\/market\/listings\/([^/]+)\/buy$/.exec(pathname))) {
        if (!enforceLimit(res, `market:buy:${auth.account.id}:${ip}`, 30, 60_000)) return true;
        const body = await readJsonBody(req, MAX_MARKET_BODY);
        const out = marketStore.buyListing(auth.account, safeDecode(m[1]), body);
        send(res, out.status, out.body);
        return true;
      }

      if (method === 'POST' && (m = /^\/api\/market\/listings\/([^/]+)\/cancel$/.exec(pathname))) {
        if (!enforceLimit(res, `market:cancel:${auth.account.id}:${ip}`, 30, 60_000)) return true;
        const out = marketStore.cancelListing(auth.account, safeDecode(m[1]));
        send(res, out.status, out.body);
        return true;
      }

      if (method === 'POST' && pathname === '/api/market/mailbox/claim-all') {
        if (!enforceLimit(res, `market:claim-all:${auth.account.id}:${ip}`, 15, 60_000)) return true;
        const out = marketStore.claimAllMailbox(auth.account);
        send(res, out.status, out.body);
        return true;
      }

      if (method === 'POST' && (m = /^\/api\/market\/mailbox\/([^/]+)\/claim$/.exec(pathname))) {
        if (!enforceLimit(res, `market:claim:${auth.account.id}:${ip}`, 30, 60_000)) return true;
        const out = marketStore.claimMailboxItem(auth.account, safeDecode(m[1]));
        send(res, out.status, out.body);
        return true;
      }

      send(res, 404, { ok: false, code: 'not_found', error: 'Rota de mercado não encontrada.' });
      return true;
    } catch (err) {
      const status = err?.status || 500;
      send(res, status, { ok: false, code: err?.code || 'internal', error: status < 500 ? err.message : 'Erro interno.' });
      return true;
    }
  };
}
