// =============================================================================
// Planet Discover — Loja Oficial do Portal, Carteira, Pedidos & Dashboard Vivo
// SQLite WAL (compartilha accounts.sqlite) + Bearer Auth + Catálogo Autoritativo
// Rotas:
//   GET  /api/store/catalog
//   POST /api/store/checkout
//   GET  /api/account/dashboard
//   GET  /api/account/orders
//   POST /api/account/game-profile
//   POST /api/account/entitlements/claim
// =============================================================================
import crypto from 'node:crypto';
import { CORS_HEADERS, createRateLimiter } from './account_store.mjs';
import { isPremiumActive } from './gem_sockets.mjs';

const LOOPBACK = new Set(['127.0.0.1', '::1', '::ffff:127.0.0.1']);
const MAX_CHECKOUT_BODY = 16 * 1024;
const MAX_GAME_PROFILE_BODY = 384 * 1024;
const MAX_ORDER_QUANTITY = 10;
const VALID_PAYMENT_METHODS = new Set(['card', 'pix', 'paypal']);
const VALID_CURRENCIES = new Set(['USD', 'BRL']);
const USD_TO_BRL_ESTIMATE = 5.65;

// Catálogo autoritativo no servidor (espelho exato dos 18 SKUs de store-catalog.js).
// O cliente envia apenas { sku, quantity, paymentMethod, currency } — preços e quantidades
// de Soberanos, Minerais e Matéria Orgânica são sempre calculados aqui no servidor.
export const PORTAL_STORE_PACKAGES = Object.freeze([
  // SOBERANOS
  {
    sku: 'sob_spark_1',
    category: 'sovereigns',
    tier: 'rare',
    name: 'Centelha do Viajante',
    priceUsdCents: 100,
    image: 'assets/store/pack_sob_01_spark.jpg',
    grants: { sovereigns: 350, minerals: 0, organic: 0 },
    perks: [],
  },
  {
    sku: 'sob_pouch_5',
    category: 'sovereigns',
    tier: 'rare',
    name: 'Bolsa do Mercador Estelar',
    priceUsdCents: 499,
    image: 'assets/store/pack_sob_02_pouch.jpg',
    grants: { sovereigns: 1950, minerals: 0, organic: 0 },
    perks: [],
  },
  {
    sku: 'sob_chest_10',
    category: 'sovereigns',
    tier: 'epic',
    name: 'Cofre da Frota Imperial',
    priceUsdCents: 999,
    image: 'assets/store/pack_sob_03_chest.jpg',
    grants: { sovereigns: 4200, minerals: 0, organic: 0 },
    perks: [],
  },
  {
    sku: 'sob_vault_25',
    category: 'sovereigns',
    tier: 'legendary',
    name: 'Tesouro de Áurea-Nexo',
    priceUsdCents: 2499,
    image: 'assets/store/pack_sob_04_vault.jpg',
    grants: { sovereigns: 11500, minerals: 0, organic: 0 },
    perks: [],
  },
  {
    sku: 'sob_sovereignty_50',
    category: 'sovereigns',
    tier: 'mythic',
    name: 'Soberania Eterna de Anu',
    priceUsdCents: 4999,
    image: 'assets/store/pack_sob_05_sovereignty.jpg',
    grants: { sovereigns: 25000, minerals: 0, organic: 0 },
    perks: [],
  },
  {
    sku: 'sob_empire_100',
    category: 'sovereigns',
    tier: 'mythic',
    name: 'Império do Éter Partido',
    priceUsdCents: 9999,
    image: 'assets/store/pack_sob_06_empire.jpg',
    grants: { sovereigns: 56000, minerals: 0, organic: 0 },
    perks: [],
  },

  // MINERAIS CÓSMICOS
  {
    sku: 'min_vein_1',
    category: 'minerals',
    tier: 'rare',
    name: 'Fragmento de Veio Cristalino',
    priceUsdCents: 100,
    image: 'assets/store/pack_min_01_vein.jpg',
    grants: { sovereigns: 0, minerals: 15, organic: 0 },
    perks: [],
  },
  {
    sku: 'min_crate_5',
    category: 'minerals',
    tier: 'rare',
    name: 'Caixa de Extração Orbital',
    priceUsdCents: 499,
    image: 'assets/store/pack_min_02_crate.jpg',
    grants: { sovereigns: 0, minerals: 85, organic: 0 },
    perks: [],
  },
  {
    sku: 'min_asteroid_15',
    category: 'minerals',
    tier: 'epic',
    name: 'Núcleo de Asteroide Prismático',
    priceUsdCents: 1499,
    image: 'assets/store/pack_min_03_asteroid.jpg',
    grants: { sovereigns: 0, minerals: 290, organic: 0 },
    perks: [],
  },
  {
    sku: 'min_heart_40',
    category: 'minerals',
    tier: 'mythic',
    name: 'Coração Cristalino de Khar-Dûn',
    priceUsdCents: 3999,
    image: 'assets/store/pack_min_04_heart.jpg',
    grants: { sovereigns: 0, minerals: 900, organic: 0 },
    perks: [],
  },

  // MATÉRIA ORGÂNICA
  {
    sku: 'org_ampoule_1',
    category: 'organic',
    tier: 'rare',
    name: 'Ampola de Esporos Vivos',
    priceUsdCents: 100,
    image: 'assets/store/pack_org_01_ampoule.jpg',
    grants: { sovereigns: 0, minerals: 0, organic: 20 },
    perks: [],
  },
  {
    sku: 'org_cylinder_5',
    category: 'organic',
    tier: 'rare',
    name: 'Cilindro do Biodomo',
    priceUsdCents: 499,
    image: 'assets/store/pack_org_02_cylinder.jpg',
    grants: { sovereigns: 0, minerals: 0, organic: 115 },
    perks: [],
  },
  {
    sku: 'org_genesis_15',
    category: 'organic',
    tier: 'epic',
    name: 'Câmara Gênese de Terra Nova',
    priceUsdCents: 1499,
    image: 'assets/store/pack_org_03_genesis.jpg',
    grants: { sovereigns: 0, minerals: 0, organic: 390 },
    perks: [],
  },
  {
    sku: 'org_primordial_40',
    category: 'organic',
    tier: 'mythic',
    name: 'Essência Primordial da Criação',
    priceUsdCents: 3999,
    image: 'assets/store/pack_org_04_primordial.jpg',
    grants: { sovereigns: 0, minerals: 0, organic: 1200 },
    perks: [],
  },

  // COMBOS SUPREMOS
  {
    sku: 'combo_colonizer_3',
    category: 'bundles',
    tier: 'rare',
    name: 'Kit Colonizador de Terra Nova',
    priceUsdCents: 299,
    image: 'assets/store/pack_combo_01_colonizer.jpg',
    grants: { sovereigns: 750, minerals: 20, organic: 28 },
    perks: [],
  },
  {
    sku: 'combo_commander_13',
    category: 'bundles',
    tier: 'epic',
    name: 'Arsenal do Comandante Orbital',
    priceUsdCents: 1299,
    image: 'assets/store/pack_combo_02_commander.jpg',
    grants: { sovereigns: 3800, minerals: 110, organic: 150 },
    perks: [],
  },
  {
    sku: 'combo_guardian_30',
    category: 'bundles',
    tier: 'legendary',
    name: 'Relíquia dos Guardiões do Éter',
    priceUsdCents: 2999,
    image: 'assets/store/pack_combo_03_guardian.jpg',
    grants: { sovereigns: 10500, minerals: 320, organic: 440 },
    perks: [],
  },
  {
    sku: 'combo_sovereign_80',
    category: 'bundles',
    tier: 'mythic',
    name: 'Domínio Supremo — Herdeiro de Anu',
    priceUsdCents: 7999,
    image: 'assets/store/pack_combo_04_sovereign.jpg',
    grants: { sovereigns: 36000, minerals: 1000, organic: 1400 },
    perks: ['Título Exclusivo "Herdeiro de Anu"', 'Entrega prioritária na conta'],
    unlockTitle: { id: 'title_herdeiro_de_anu', label: 'Herdeiro de Anu' },
  },
]);

const PACKAGE_BY_SKU = new Map(PORTAL_STORE_PACKAGES.map((p) => [p.sku, p]));

function cleanText(raw, maxLen) {
  return String(raw ?? '')
    .replace(/[\r\n\t]+/g, ' ')
    .replace(/[\x00-\x1F\x7F]/g, '')
    .trim()
    .slice(0, maxLen);
}

function clampNonNegInt(raw, max = 999_999_999) {
  const n = Math.floor(Number(raw) || 0);
  if (!Number.isFinite(n) || n < 0) return 0;
  return Math.min(max, n);
}

function newOrderId() {
  return 'ord_' + crypto.randomBytes(10).toString('hex');
}

function newReceiptCode(nowMs = Date.now()) {
  const d = new Date(nowMs);
  const y = d.getUTCFullYear();
  const m = String(d.getUTCMonth() + 1).padStart(2, '0');
  const day = String(d.getUTCDate()).padStart(2, '0');
  const suffix = crypto.randomBytes(3).toString('hex').toUpperCase();
  return `PD-${y}${m}${day}-${suffix}`;
}

export function ensurePortalStoreSchema(db) {
  db.exec(`
    CREATE TABLE IF NOT EXISTS portal_store_orders (
      id TEXT PRIMARY KEY,
      receipt_code TEXT NOT NULL UNIQUE,
      account_id TEXT NOT NULL REFERENCES accounts(id) ON DELETE CASCADE,
      sku TEXT NOT NULL,
      pack_name TEXT NOT NULL,
      category TEXT NOT NULL,
      tier TEXT NOT NULL,
      image TEXT NOT NULL DEFAULT '',
      quantity INTEGER NOT NULL,
      unit_price_usd_cents INTEGER NOT NULL,
      total_usd_cents INTEGER NOT NULL,
      display_currency TEXT NOT NULL DEFAULT 'USD',
      payment_method TEXT NOT NULL DEFAULT 'card',
      status TEXT NOT NULL DEFAULT 'completed',
      grant_sovereigns INTEGER NOT NULL DEFAULT 0,
      grant_minerals INTEGER NOT NULL DEFAULT 0,
      grant_organic INTEGER NOT NULL DEFAULT 0,
      perks_json TEXT NOT NULL DEFAULT '[]',
      delivered_to_game INTEGER NOT NULL DEFAULT 0,
      delivered_at TEXT,
      created_at TEXT NOT NULL
    );
    CREATE INDEX IF NOT EXISTS idx_portal_orders_account_time
      ON portal_store_orders(account_id, created_at DESC);
    CREATE INDEX IF NOT EXISTS idx_portal_orders_pending
      ON portal_store_orders(account_id, delivered_to_game);

    CREATE TABLE IF NOT EXISTS account_portal_titles (
      account_id TEXT NOT NULL REFERENCES accounts(id) ON DELETE CASCADE,
      title_id TEXT NOT NULL,
      title_label TEXT NOT NULL,
      source_order_id TEXT,
      unlocked_at TEXT NOT NULL,
      PRIMARY KEY (account_id, title_id)
    );

    CREATE TABLE IF NOT EXISTS account_game_profiles (
      account_id TEXT PRIMARY KEY REFERENCES accounts(id) ON DELETE CASCADE,
      hero_name TEXT NOT NULL DEFAULT '',
      hero_level INTEGER NOT NULL DEFAULT 1,
      hero_class TEXT NOT NULL DEFAULT '',
      combat_power INTEGER NOT NULL DEFAULT 0,
      planet_name TEXT NOT NULL DEFAULT '',
      location_label TEXT NOT NULL DEFAULT '',
      cosmic_day INTEGER NOT NULL DEFAULT 1,
      stamina INTEGER NOT NULL DEFAULT 100,
      max_stamina INTEGER NOT NULL DEFAULT 100,
      sovereigns INTEGER NOT NULL DEFAULT 0,
      crystal_dust INTEGER NOT NULL DEFAULT 0,
      minerals INTEGER NOT NULL DEFAULT 0,
      organic_matter INTEGER NOT NULL DEFAULT 0,
      metals INTEGER NOT NULL DEFAULT 0,
      destiny_crystals INTEGER NOT NULL DEFAULT 0,
      conquered_planets_count INTEGER NOT NULL DEFAULT 0,
      profile_json TEXT NOT NULL DEFAULT '{}',
      source_slot TEXT NOT NULL DEFAULT '',
      synced_at TEXT NOT NULL
    );
  `);
}

function sanitizeGameProfilePayload(body = {}) {
  const src = body && typeof body === 'object' ? body : {};
  const currencies = src.currencies && typeof src.currencies === 'object' ? src.currencies : src;

  const sanitizeItems = (arr, limit = 400) => {
    if (!Array.isArray(arr)) return [];
    const out = [];
    for (let i = 0; i < arr.length && out.length < limit; i++) {
      const it = arr[i];
      if (!it || typeof it !== 'object') continue;
      const itemId = cleanText(it.itemId ?? it.id, 64);
      const name = cleanText(it.name, 96) || itemId;
      if (!itemId && !name) continue;
      out.push({
        itemId,
        name,
        category: cleanText(it.category, 32) || 'Misc',
        rarity: cleanText(it.rarity ?? it.rarityTier, 24) || 'Normal',
        quality: cleanText(it.quality, 24) || 'Normal',
        quantity: Math.max(1, clampNonNegInt(it.quantity ?? 1, 999999)),
        requiredLevel: clampNonNegInt(it.requiredLevel ?? 1, 999),
        bonusAtk: clampNonNegInt(it.bonusAtk, 999999),
        bonusMag: clampNonNegInt(it.bonusMag, 999999),
        bonusDef: clampNonNegInt(it.bonusDef, 999999),
        isHistorical: Boolean(it.isHistorical),
        isGem: Boolean(it.isGem),
        description: cleanText(it.description, 180),
      });
    }
    return out;
  };

  const sanitizeEquipped = (arr, limit = 160) => {
    if (!Array.isArray(arr)) return [];
    const out = [];
    for (let i = 0; i < arr.length && out.length < limit; i++) {
      const eq = arr[i];
      if (!eq || typeof eq !== 'object') continue;
      const itemId = cleanText(eq.itemId ?? eq.id, 64);
      const name = cleanText(eq.name, 96) || itemId;
      if (!itemId && !name) continue;
      out.push({
        heroName: cleanText(eq.heroName, 48),
        slot: cleanText(eq.slot, 32),
        itemId,
        name,
        category: cleanText(eq.category, 32) || 'Equipment',
        rarity: cleanText(eq.rarity ?? eq.rarityTier, 24) || 'Normal',
        bonusAtk: clampNonNegInt(eq.bonusAtk, 999999),
        bonusMag: clampNonNegInt(eq.bonusMag, 999999),
        bonusDef: clampNonNegInt(eq.bonusDef, 999999),
        isHistorical: Boolean(eq.isHistorical),
        socketedGems: Array.isArray(eq.socketedGems)
          ? eq.socketedGems.slice(0, 6).map((g) => cleanText(g, 64)).filter(Boolean)
          : [],
      });
    }
    return out;
  };

  const sanitizeHeroes = (arr, limit = 24) => {
    if (!Array.isArray(arr)) return [];
    const out = [];
    for (let i = 0; i < arr.length && out.length < limit; i++) {
      const h = arr[i];
      if (!h || typeof h !== 'object') continue;
      const name = cleanText(h.name, 48);
      if (!name) continue;
      out.push({
        unitId: cleanText(h.unitId, 48),
        name,
        className: cleanText(h.className ?? h.arcanaClassId ?? h.job, 48),
        level: Math.max(1, clampNonNegInt(h.level ?? 1, 999)),
        combatPower: clampNonNegInt(h.combatPower, 99_999_999),
        hp: clampNonNegInt(h.hp, 9_999_999),
        maxHp: Math.max(1, clampNonNegInt(h.maxHp ?? h.hp ?? 100, 9_999_999)),
        mp: clampNonNegInt(h.mp, 9_999_999),
        maxMp: Math.max(0, clampNonNegInt(h.maxMp ?? h.mp ?? 0, 9_999_999)),
        isReserve: Boolean(h.isReserve),
      });
    }
    return out;
  };

  const sanitizeShips = (arr, limit = 60) => {
    if (!Array.isArray(arr)) return [];
    const out = [];
    for (let i = 0; i < arr.length && out.length < limit; i++) {
      const s = arr[i];
      if (!s || typeof s !== 'object') continue;
      const name = cleanText(s.name ?? s.callsign ?? s.shipId, 64);
      if (!name) continue;
      out.push({
        instanceId: cleanText(s.instanceId, 64),
        shipId: cleanText(s.shipId ?? s.shipCatalogId, 64),
        name,
        shipClass: cleanText(s.shipClass, 32) || 'Interceptor',
        wingRole: cleanText(s.wingRole, 24) || 'Escort',
        upgradeLevel: Math.max(1, clampNonNegInt(s.upgradeLevel ?? 1, 50)),
        deployed: Boolean(s.deployed),
        kills: clampNonNegInt(s.kills, 999999),
      });
    }
    return out;
  };

  const sanitizePlanets = (arr, limit = 40) => {
    if (!Array.isArray(arr)) return [];
    const out = [];
    for (let i = 0; i < arr.length && out.length < limit; i++) {
      const p = arr[i];
      if (!p || typeof p !== 'object') continue;
      const planetId = cleanText(p.planetId ?? p.id, 64);
      if (!planetId) continue;
      out.push({
        planetId,
        name: cleanText(p.name, 64) || planetId,
        colonyLevel: Math.max(1, clampNonNegInt(p.colonyLevel ?? 1, 20)),
        isFirstBase: Boolean(p.isFirstBase),
      });
    }
    return out;
  };

  const items = sanitizeItems(src.items);
  const equipped = sanitizeEquipped(src.equipped);
  const gems = sanitizeItems(src.gems, 200);
  const squad = sanitizeHeroes(src.squad, 12);
  const reserveSquad = sanitizeHeroes(src.reserveSquad, 24);
  const ships = sanitizeShips(src.ships, 60);
  const planets = sanitizePlanets(src.planets, 40);

  const hero0 = squad[0] || null;
  const computedDestinyCrystals = clampNonNegInt(
    currencies.destinyCrystals ?? currencies.destiny_crystals ?? gems.reduce((acc, g) => acc + g.quantity, 0),
  );

  return {
    heroName: cleanText(src.heroName ?? hero0?.name, 48) || 'Explorador',
    heroLevel: Math.max(1, clampNonNegInt(src.heroLevel ?? hero0?.level ?? 1, 999)),
    heroClass: cleanText(src.heroClass ?? hero0?.className, 48),
    combatPower: clampNonNegInt(src.combatPower ?? hero0?.combatPower, 99_999_999),
    planetName: cleanText(src.planetName, 64),
    locationLabel: cleanText(src.locationLabel ?? src.planetName, 120),
    cosmicDay: Math.max(1, clampNonNegInt(src.cosmicDay ?? 1, 999999)),
    stamina: clampNonNegInt(src.stamina ?? 100, 9999),
    maxStamina: Math.max(1, clampNonNegInt(src.maxStamina ?? 100, 9999)),
    sovereigns: clampNonNegInt(currencies.sovereigns ?? currencies.gold),
    crystalDust: clampNonNegInt(currencies.crystalDust ?? currencies.starDust ?? currencies.crystals),
    minerals: clampNonNegInt(currencies.minerals),
    organicMatter: clampNonNegInt(currencies.organicMatter ?? currencies.organic),
    metals: clampNonNegInt(currencies.metals),
    destinyCrystals: computedDestinyCrystals,
    conqueredPlanetsCount: Math.max(planets.length, clampNonNegInt(src.conqueredPlanetsCount, 99)),
    sourceSlot: cleanText(src.sourceSlot, 64),
    details: {
      items,
      equipped,
      gems,
      squad,
      reserveSquad,
      ships,
      planets,
    },
  };
}

function mapOrderRow(row) {
  let perks = [];
  try {
    const parsed = JSON.parse(row.perks_json || '[]');
    if (Array.isArray(parsed)) perks = parsed;
  } catch { /* ignore */ }
  return {
    orderId: row.id,
    receiptCode: row.receipt_code,
    sku: row.sku,
    packName: row.pack_name,
    category: row.category,
    tier: row.tier,
    image: row.image,
    quantity: row.quantity,
    unitPriceUsdCents: row.unit_price_usd_cents,
    totalUsdCents: row.total_usd_cents,
    totalUsd: Number((row.total_usd_cents / 100).toFixed(2)),
    displayCurrency: row.display_currency,
    paymentMethod: row.payment_method,
    status: row.status,
    grants: {
      sovereigns: row.grant_sovereigns,
      minerals: row.grant_minerals,
      organic: row.grant_organic,
    },
    perks,
    deliveredToGame: Boolean(row.delivered_to_game),
    deliveredAt: row.delivered_at || null,
    createdAt: row.created_at,
  };
}

export function createPortalStore(db, { now = () => Date.now() } = {}) {
  ensurePortalStoreSchema(db);
  const iso = () => new Date(now()).toISOString();

  const q = {
    insOrder: db.prepare(`
      INSERT INTO portal_store_orders(
        id, receipt_code, account_id, sku, pack_name, category, tier, image,
        quantity, unit_price_usd_cents, total_usd_cents, display_currency, payment_method,
        status, grant_sovereigns, grant_minerals, grant_organic, perks_json,
        delivered_to_game, delivered_at, created_at
      ) VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, 'completed', ?, ?, ?, ?, 0, NULL, ?)
    `),
    listOrders: db.prepare(`
      SELECT * FROM portal_store_orders
      WHERE account_id = ?
      ORDER BY created_at DESC, rowid DESC
      LIMIT ?
    `),
    getOrderById: db.prepare('SELECT * FROM portal_store_orders WHERE id = ? AND account_id = ?'),
    pendingTotals: db.prepare(`
      SELECT
        COUNT(*) AS pending_orders,
        COALESCE(SUM(grant_sovereigns), 0) AS sovereigns,
        COALESCE(SUM(grant_minerals), 0) AS minerals,
        COALESCE(SUM(grant_organic), 0) AS organic
      FROM portal_store_orders
      WHERE account_id = ? AND status = 'completed' AND delivered_to_game = 0
    `),
    lifetimeTotals: db.prepare(`
      SELECT
        COUNT(*) AS total_orders,
        COALESCE(SUM(total_usd_cents), 0) AS total_usd_cents,
        COALESCE(SUM(grant_sovereigns), 0) AS sovereigns,
        COALESCE(SUM(grant_minerals), 0) AS minerals,
        COALESCE(SUM(grant_organic), 0) AS organic
      FROM portal_store_orders
      WHERE account_id = ? AND status = 'completed'
    `),
    listPendingOrders: db.prepare(`
      SELECT * FROM portal_store_orders
      WHERE account_id = ? AND status = 'completed' AND delivered_to_game = 0
      ORDER BY created_at ASC, rowid ASC
    `),
    markOrderDelivered: db.prepare(`
      UPDATE portal_store_orders
      SET delivered_to_game = 1, delivered_at = ?
      WHERE id = ? AND account_id = ? AND delivered_to_game = 0
    `),
    upsertTitle: db.prepare(`
      INSERT OR IGNORE INTO account_portal_titles(account_id, title_id, title_label, source_order_id, unlocked_at)
      VALUES (?, ?, ?, ?, ?)
    `),
    listTitles: db.prepare(`
      SELECT title_id, title_label, source_order_id, unlocked_at
      FROM account_portal_titles
      WHERE account_id = ?
      ORDER BY unlocked_at DESC
    `),
    getGameProfile: db.prepare('SELECT * FROM account_game_profiles WHERE account_id = ?'),
    upsertGameProfile: db.prepare(`
      INSERT INTO account_game_profiles(
        account_id, hero_name, hero_level, hero_class, combat_power,
        planet_name, location_label, cosmic_day, stamina, max_stamina,
        sovereigns, crystal_dust, minerals, organic_matter, metals,
        destiny_crystals, conquered_planets_count, profile_json, source_slot, synced_at
      ) VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?)
      ON CONFLICT(account_id) DO UPDATE SET
        hero_name = excluded.hero_name,
        hero_level = excluded.hero_level,
        hero_class = excluded.hero_class,
        combat_power = excluded.combat_power,
        planet_name = excluded.planet_name,
        location_label = excluded.location_label,
        cosmic_day = excluded.cosmic_day,
        stamina = excluded.stamina,
        max_stamina = excluded.max_stamina,
        sovereigns = excluded.sovereigns,
        crystal_dust = excluded.crystal_dust,
        minerals = excluded.minerals,
        organic_matter = excluded.organic_matter,
        metals = excluded.metals,
        destiny_crystals = excluded.destiny_crystals,
        conquered_planets_count = excluded.conquered_planets_count,
        profile_json = excluded.profile_json,
        source_slot = excluded.source_slot,
        synced_at = excluded.synced_at
    `),
    getAccountRow: db.prepare('SELECT id, username, display_name, email, created_at, is_premium, premium_until FROM accounts WHERE id = ?'),
    countCheckpoints: db.prepare('SELECT COUNT(*) AS n FROM checkpoint_history WHERE account_id = ?'),
  };

  function readClanSummarySafe(accountId) {
    try {
      const row = db.prepare(`
        SELECT c.id AS clan_id, c.name, c.tag, c.level, c.faction_id, c.emblem_id, m.role
        FROM clan_members m
        JOIN clans c ON c.id = m.clan_id
        WHERE m.account_id = ?
        LIMIT 1
      `).get(accountId);
      if (!row) return null;
      return {
        clanId: row.clan_id,
        name: row.name,
        tag: row.tag,
        level: row.level,
        factionId: row.faction_id,
        emblemId: row.emblem_id,
        role: row.role,
      };
    } catch {
      return null;
    }
  }

  function buildWalletSummary(accountId, profileRow) {
    const inGame = {
      sovereigns: profileRow ? profileRow.sovereigns : 0,
      minerals: profileRow ? profileRow.minerals : 0,
      organic: profileRow ? profileRow.organic_matter : 0,
      metals: profileRow ? profileRow.metals : 0,
      crystalDust: profileRow ? profileRow.crystal_dust : 0,
      destinyCrystals: profileRow ? profileRow.destiny_crystals : 0,
    };
    const pending = q.pendingTotals.get(accountId) || { pending_orders: 0, sovereigns: 0, minerals: 0, organic: 0 };
    const life = q.lifetimeTotals.get(accountId) || { total_orders: 0, total_usd_cents: 0, sovereigns: 0, minerals: 0, organic: 0 };

    return {
      inGame,
      pendingPortal: {
        pendingOrders: pending.pending_orders || 0,
        sovereigns: pending.sovereigns || 0,
        minerals: pending.minerals || 0,
        organic: pending.organic || 0,
      },
      total: {
        sovereigns: inGame.sovereigns + (pending.sovereigns || 0),
        minerals: inGame.minerals + (pending.minerals || 0),
        organic: inGame.organic + (pending.organic || 0),
        metals: inGame.metals,
        crystalDust: inGame.crystalDust,
        destinyCrystals: inGame.destinyCrystals,
      },
      purchasedLifetime: {
        totalOrders: life.total_orders || 0,
        totalUsdCents: life.total_usd_cents || 0,
        totalUsd: Number(((life.total_usd_cents || 0) / 100).toFixed(2)),
        sovereigns: life.sovereigns || 0,
        minerals: life.minerals || 0,
        organic: life.organic || 0,
      },
    };
  }

  function buildGameProfileView(profileRow) {
    if (!profileRow) {
      return {
        hasSynced: false,
        syncedAt: null,
        sourceSlot: '',
        heroName: '',
        heroLevel: 1,
        heroClass: '',
        combatPower: 0,
        planetName: '',
        locationLabel: '',
        cosmicDay: 1,
        stamina: 100,
        maxStamina: 100,
        conqueredPlanetsCount: 0,
        items: [],
        equipped: [],
        gems: [],
        squad: [],
        reserveSquad: [],
        ships: [],
        planets: [],
      };
    }

    let details = {};
    try {
      details = JSON.parse(profileRow.profile_json || '{}') || {};
    } catch {
      details = {};
    }

    return {
      hasSynced: true,
      syncedAt: profileRow.synced_at,
      sourceSlot: profileRow.source_slot || '',
      heroName: profileRow.hero_name || 'Explorador',
      heroLevel: profileRow.hero_level || 1,
      heroClass: profileRow.hero_class || '',
      combatPower: profileRow.combat_power || 0,
      planetName: profileRow.planet_name || '',
      locationLabel: profileRow.location_label || profileRow.planet_name || '',
      cosmicDay: profileRow.cosmic_day || 1,
      stamina: profileRow.stamina ?? 100,
      maxStamina: profileRow.max_stamina ?? 100,
      conqueredPlanetsCount: profileRow.conquered_planets_count || 0,
      items: Array.isArray(details.items) ? details.items : [],
      equipped: Array.isArray(details.equipped) ? details.equipped : [],
      gems: Array.isArray(details.gems) ? details.gems : [],
      squad: Array.isArray(details.squad) ? details.squad : [],
      reserveSquad: Array.isArray(details.reserveSquad) ? details.reserveSquad : [],
      ships: Array.isArray(details.ships) ? details.ships : [],
      planets: Array.isArray(details.planets) ? details.planets : [],
    };
  }

  return {
    getCatalog() {
      return {
        status: 200,
        body: {
          ok: true,
          usdToBrlEstimate: USD_TO_BRL_ESTIMATE,
          packages: PORTAL_STORE_PACKAGES.map((p) => ({
            sku: p.sku,
            category: p.category,
            tier: p.tier,
            name: p.name,
            priceUsdCents: p.priceUsdCents,
            priceUsd: Number((p.priceUsdCents / 100).toFixed(2)),
            image: p.image,
            grants: { ...p.grants },
            perks: [...p.perks],
          })),
        },
      };
    },

    checkout(auth, body = {}) {
      const sku = cleanText(body?.sku, 64);
      const pack = PACKAGE_BY_SKU.get(sku);
      if (!pack) {
        return { status: 400, body: { ok: false, error: 'Pacote inválido ou indisponível.', code: 'invalid_sku' } };
      }
      const qty = Math.floor(Number(body?.quantity ?? 1));
      if (!Number.isFinite(qty) || qty < 1 || qty > MAX_ORDER_QUANTITY) {
        return {
          status: 400,
          body: { ok: false, error: `Quantidade deve ficar entre 1 e ${MAX_ORDER_QUANTITY}.`, code: 'invalid_quantity' },
        };
      }
      const payMethod = cleanText(body?.paymentMethod ?? 'card', 16).toLowerCase();
      if (!VALID_PAYMENT_METHODS.has(payMethod)) {
        return { status: 400, body: { ok: false, error: 'Método de pagamento inválido.', code: 'invalid_payment_method' } };
      }
      const displayCurrency = cleanText(body?.currency ?? 'USD', 8).toUpperCase();
      const safeCurrency = VALID_CURRENCIES.has(displayCurrency) ? displayCurrency : 'USD';

      const totalUsdCents = pack.priceUsdCents * qty;
      const grantSovereigns = (pack.grants.sovereigns || 0) * qty;
      const grantMinerals = (pack.grants.minerals || 0) * qty;
      const grantOrganic = (pack.grants.organic || 0) * qty;
      const orderId = newOrderId();
      const receiptCode = newReceiptCode(now());
      const createdAt = iso();

      const tx = db.transaction(() => {
        q.insOrder.run(
          orderId,
          receiptCode,
          auth.account.id,
          pack.sku,
          pack.name,
          pack.category,
          pack.tier,
          pack.image,
          qty,
          pack.priceUsdCents,
          totalUsdCents,
          safeCurrency,
          payMethod,
          grantSovereigns,
          grantMinerals,
          grantOrganic,
          JSON.stringify(pack.perks || []),
          createdAt,
        );
        if (pack.unlockTitle) {
          q.upsertTitle.run(auth.account.id, pack.unlockTitle.id, pack.unlockTitle.label, orderId, createdAt);
        }
      });
      tx();

      const orderRow = q.getOrderById.get(orderId, auth.account.id);
      const profileRow = q.getGameProfile.get(auth.account.id);
      const wallet = buildWalletSummary(auth.account.id, profileRow);

      return {
        status: 201,
        body: {
          ok: true,
          message: `Compra confirmada (${receiptCode})! Seus recursos foram vinculados à conta e serão entregues automaticamente no jogo.`,
          order: mapOrderRow(orderRow),
          wallet,
        },
      };
    },

    listOrders(auth, { limit = 50, deliveryFilter = 'all' } = {}) {
      const capped = Math.max(1, Math.min(200, Math.floor(Number(limit) || 50)));
      const rows = q.listOrders.all(auth.account.id, capped);
      let orders = rows.map(mapOrderRow);
      if (deliveryFilter === 'pending') orders = orders.filter((o) => !o.deliveredToGame);
      else if (deliveryFilter === 'delivered') orders = orders.filter((o) => o.deliveredToGame);

      const profileRow = q.getGameProfile.get(auth.account.id);
      const wallet = buildWalletSummary(auth.account.id, profileRow);

      return {
        status: 200,
        body: {
          ok: true,
          orders,
          totals: wallet.purchasedLifetime,
          pendingPortal: wallet.pendingPortal,
        },
      };
    },

    upsertGameProfileForAccount(accountId, body = {}, sourceSlotOverride = null) {
      const clean = sanitizeGameProfilePayload(body);
      const slot = sourceSlotOverride ? cleanText(sourceSlotOverride, 64) : clean.sourceSlot;
      const syncedAt = iso();
      q.upsertGameProfile.run(
        accountId,
        clean.heroName,
        clean.heroLevel,
        clean.heroClass,
        clean.combatPower,
        clean.planetName,
        clean.locationLabel,
        clean.cosmicDay,
        clean.stamina,
        clean.maxStamina,
        clean.sovereigns,
        clean.crystalDust,
        clean.minerals,
        clean.organicMatter,
        clean.metals,
        clean.destinyCrystals,
        clean.conqueredPlanetsCount,
        JSON.stringify(clean.details),
        slot,
        syncedAt,
      );
      return {
        syncedAt,
        sourceSlot: slot,
        heroName: clean.heroName,
        heroLevel: clean.heroLevel,
      };
    },

    syncGameProfile(auth, body = {}) {
      const saved = this.upsertGameProfileForAccount(auth.account.id, body);
      const profileRow = q.getGameProfile.get(auth.account.id);
      return {
        status: 200,
        body: {
          ok: true,
          syncedAt: saved.syncedAt,
          wallet: buildWalletSummary(auth.account.id, profileRow),
        },
      };
    },

    claimPendingEntitlements(auth) {
      const deliveredAt = iso();
      let claimedOrders = [];
      let totalSovereigns = 0;
      let totalMinerals = 0;
      let totalOrganic = 0;

      const tx = db.transaction(() => {
        const pending = q.listPendingOrders.all(auth.account.id);
        for (const row of pending) {
          const upd = q.markOrderDelivered.run(deliveredAt, row.id, auth.account.id);
          if (upd.changes > 0) {
            claimedOrders.push(row);
            totalSovereigns += row.grant_sovereigns || 0;
            totalMinerals += row.grant_minerals || 0;
            totalOrganic += row.grant_organic || 0;
          }
        }
      });
      tx();

      const titles = q.listTitles.all(auth.account.id).map((t) => ({
        titleId: t.title_id,
        label: t.title_label,
        unlockedAt: t.unlocked_at,
      }));

      return {
        status: 200,
        body: {
          ok: true,
          claimedCount: claimedOrders.length,
          deliveredAt: claimedOrders.length > 0 ? deliveredAt : null,
          orderIds: claimedOrders.map((o) => o.id),
          receiptCodes: claimedOrders.map((o) => o.receipt_code),
          grants: {
            sovereigns: totalSovereigns,
            minerals: totalMinerals,
            organic: totalOrganic,
          },
          titles,
        },
      };
    },

    getDashboard(auth, accountStore = null) {
      const accRow = q.getAccountRow.get(auth.account.id);
      if (!accRow) {
        return { status: 404, body: { ok: false, error: 'Conta não encontrada.', code: 'not_found' } };
      }
      const nowMs = now();
      const premium = isPremiumActive(accRow, nowMs);
      const profileRow = q.getGameProfile.get(auth.account.id);
      const wallet = buildWalletSummary(auth.account.id, profileRow);
      const gameProfile = buildGameProfileView(profileRow);
      const orders = q.listOrders.all(auth.account.id, 100).map(mapOrderRow);
      const titles = q.listTitles.all(auth.account.id).map((t) => ({
        titleId: t.title_id,
        label: t.title_label,
        sourceOrderId: t.source_order_id || null,
        unlockedAt: t.unlocked_at,
      }));
      const clan = readClanSummarySafe(auth.account.id);

      let saves = [];
      if (accountStore && typeof accountStore.listSaves === 'function') {
        const savesRes = accountStore.listSaves(auth);
        if (savesRes?.status === 200 && Array.isArray(savesRes.body?.saves)) {
          saves = savesRes.body.saves;
        }
      }
      let checkpointsCount = 0;
      try {
        checkpointsCount = q.countCheckpoints.get(auth.account.id)?.n || 0;
      } catch { /* ignore */ }

      return {
        status: 200,
        body: {
          ok: true,
          serverTime: new Date(nowMs).toISOString(),
          account: {
            accountId: accRow.id,
            username: accRow.username,
            displayName: accRow.display_name || accRow.username,
            email: accRow.email || '',
            createdAt: accRow.created_at,
            isPremium: premium,
            premiumUntil: accRow.premium_until || null,
          },
          clan,
          wallet,
          gameProfile,
          titles,
          orders,
          saves,
          checkpointsCount,
        },
      };
    },
  };
}

class HttpError extends Error {
  constructor(status, code, message) {
    super(message);
    this.status = status;
    this.code = code;
  }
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

function bearer(req) {
  const h = req.headers.authorization || '';
  const m = /^Bearer\s+([A-Za-z0-9_\-]{20,200})$/.exec(h);
  return m ? m[1] : null;
}

export function createPortalStoreHttpHandler(
  accountStore,
  portalStore,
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

  function limited(res, r) {
    send(
      res,
      429,
      { ok: false, error: 'Muitas tentativas. Aguarde e tente de novo.', code: 'rate_limited', retryAfterSec: r.retryAfterSec },
      { 'Retry-After': String(r.retryAfterSec) },
    );
  }

  return async function handle(req, res, pathname, parsedUrl = null) {
    const isStoreRoute = pathname === '/api/store/catalog' || pathname === '/api/store/checkout';
    const isPortalAccountRoute =
      pathname === '/api/account/dashboard'
      || pathname === '/api/account/orders'
      || pathname === '/api/account/game-profile'
      || pathname === '/api/account/entitlements/claim';

    if (!isStoreRoute && !isPortalAccountRoute) return false;

    const ip = clientIp(req);
    const method = req.method;

    try {
      // Catálogo público
      if (method === 'GET' && pathname === '/api/store/catalog') {
        const out = portalStore.getCatalog();
        send(res, out.status, out.body);
        return true;
      }

      // Todas as demais rotas exigem conta autenticada (Bearer token)
      const rTok = limiter.hit(`portal-ip:${ip}`, 180, 60 * 1000);
      if (!rTok.allowed) { limited(res, rTok); return true; }

      const token = bearer(req);
      const auth = token ? accountStore.authenticate(token) : null;
      if (!auth) {
        send(res, 401, {
          ok: false,
          error: 'Faça login na sua conta Planets Discover para continuar.',
          code: 'auth_required',
        });
        return true;
      }

      let out = null;

      if (method === 'POST' && pathname === '/api/store/checkout') {
        const rBuy = limiter.hit(`portal-checkout:${auth.account.id}`, 30, 15 * 60 * 1000);
        if (!rBuy.allowed) { limited(res, rBuy); return true; }
        out = portalStore.checkout(auth, await readJsonBody(req, MAX_CHECKOUT_BODY));
      } else if (method === 'GET' && pathname === '/api/account/dashboard') {
        out = portalStore.getDashboard(auth, accountStore);
      } else if (method === 'GET' && pathname === '/api/account/orders') {
        const query = (parsedUrl || new URL(req.url || '/', 'http://localhost')).searchParams;
        out = portalStore.listOrders(auth, {
          limit: query.get('limit'),
          deliveryFilter: query.get('delivery') || 'all',
        });
      } else if (method === 'POST' && pathname === '/api/account/game-profile') {
        out = portalStore.syncGameProfile(auth, await readJsonBody(req, MAX_GAME_PROFILE_BODY));
      } else if (method === 'POST' && pathname === '/api/account/entitlements/claim') {
        out = portalStore.claimPendingEntitlements(auth);
      } else {
        out = { status: 405, body: { ok: false, error: 'Método não permitido.', code: 'method_not_allowed' } };
      }

      send(res, out.status, out.body);
      return true;
    } catch (err) {
      if (err instanceof HttpError) {
        send(res, err.status, { ok: false, error: err.message, code: err.code });
      } else {
        console.error('[portal_store] erro interno:', err && err.name, err && err.code);
        send(res, 500, { ok: false, error: 'Erro interno.', code: 'internal' });
      }
      return true;
    }
  };
}
