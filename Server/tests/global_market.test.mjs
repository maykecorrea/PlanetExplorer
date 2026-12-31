import test from 'node:test';
import assert from 'node:assert/strict';
import fs from 'node:fs';
import http from 'node:http';
import {
  createAccountHttpHandler,
  createAccountStore,
  openAccountDatabase,
} from '../account_store.mjs';
import { createGemRules, loadGemCatalog } from '../gem_sockets.mjs';
import {
  AUCTION_MAX_DURATION_HOURS,
  AUCTION_MIN_DURATION_HOURS,
  AUCTION_SOFT_CLOSE_WINDOW_MS,
  MARKET_DEFAULT_EXPIRY_MS,
  MARKET_EQUIP_SLOT_FILTERS,
  MARKET_MAX_ACTIVE_AUCTIONS_PER_ACCOUNT,
  MARKET_MAX_ACTIVE_BUY_ORDERS_PER_ACCOUNT,
  MARKET_MAX_ACTIVE_LISTINGS_PER_ACCOUNT,
  MARKET_MAX_STREAMS_PER_ACCOUNT,
  MARKET_MAX_WISHLIST_ITEMS,
  MARKET_NON_ALL_CATEGORIES,
  MARKET_TAX_RATE,
  MERCHANT_MISSION_POOL,
  MERCHANT_RANK_THRESHOLDS,
  NPC_MARKET_SELLER_ID,
  NPC_MARKET_SELLER_NAME,
  computeFnv1a32,
  computeMarketFee,
  computeMerchantTier,
  computeMerchantXp,
  createGlobalMarketHttpHandler,
  createGlobalMarketStore,
  ensureGlobalMarketSchema,
  getUtcDayKey,
  matchesSlotFilter,
  seedStarterMarketListingsIfEmpty,
  selectDailyMissionIds,
} from '../global_market.mjs';
import { createMatchApp, createPvPServerState } from '../server.mjs';

const UNLIMITED_LIMITER = { hit: () => ({ allowed: true, retryAfterSec: 0 }) };

const MARKET_SCHEMA_TABLES = Object.freeze([
  'market_listings',
  'market_sales_history',
  'market_mailbox',
  'market_merchant_progress',
  'market_merchant_counted_events',
  'market_auctions',
  'market_auction_bids',
  'market_buy_orders',
  'market_wishlist',
  'market_notifications',
]);

const CANONICAL_INDEX_NAMES = Object.freeze([
  'idx_market_listings_status_cat_price',
  'idx_market_listings_browse_slot',
  'idx_market_listings_seller_status',
  'idx_market_listings_item_status',
  'idx_market_sales_item_sold_at',
  'idx_market_sales_seller_sold_at',
  'idx_market_sales_buyer_sold_at',
  'idx_market_mailbox_account_claimed',
  'idx_market_auctions_status_cat_ends',
  'idx_market_auctions_seller_status',
  'idx_market_auctions_item_status',
  'idx_market_auctions_status_ends',
  'idx_market_auction_bids_auction_created',
  'idx_market_auction_bids_bidder_created',
  'idx_market_buy_orders_status_cat_price',
  'idx_market_buy_orders_buyer_status',
  'idx_market_buy_orders_item_status',
  'idx_market_buy_orders_status_expires',
  'idx_market_wishlist_item',
  'idx_market_notifications_account_id',
  'idx_market_notifications_account_read',
]);

const LEGACY_INDEX_NAMES = Object.freeze([
  'idx_market_listings_browse',
  'idx_market_listings_seller',
  'idx_market_listings_item',
  'idx_market_sales_item',
  'idx_market_sales_seller',
  'idx_market_sales_buyer',
  'idx_market_mailbox_account',
]);

function findUtcDayMsWithMission(missionId, startMs = Date.UTC(2026, 5, 1, 12, 0, 0)) {
  for (let offsetDays = 0; offsetDays < 365; offsetDays++) {
    const ts = startMs + offsetDays * 86_400_000;
    if (selectDailyMissionIds(getUtcDayKey(ts)).includes(missionId)) {
      return ts;
    }
  }
  throw new Error(`mission ${missionId} not found in 365-day scan`);
}

async function startTestServer(options = {}) {
  const db = openAccountDatabase(':memory:');
  const accountStore = createAccountStore(db);
  const marketStore = createGlobalMarketStore(db, {
    now: options.now ?? (() => Date.now()),
    seedStarter: options.seedStarter ?? true,
    gemRules: options.gemRules ?? null,
  });
  const accountHandler = createAccountHttpHandler(accountStore);
  const globalMarketHandler = createGlobalMarketHttpHandler(accountStore, marketStore, {
    limiter: options.limiter,
  });
  const app = createMatchApp(createPvPServerState(), async () => {}, {
    accountHandler,
    globalMarketHandler,
  });
  await new Promise((resolve) => app.listen(0, '127.0.0.1', resolve));
  const { port } = app.address();
  const baseUrl = `http://127.0.0.1:${port}`;
  return {
    db,
    accountStore,
    marketStore,
    baseUrl,
    close: () => new Promise((resolve) => {
      marketStore.close();
      if (typeof app.closeAllConnections === 'function') app.closeAllConnections();
      app.close(() => { db.close(); resolve(); });
    }),
  };
}

async function reqJson(baseUrl, method, path, token = null, body = null) {
  const headers = { Accept: 'application/json' };
  if (token) headers.Authorization = `Bearer ${token}`;
  if (body !== null) headers['Content-Type'] = 'application/json';
  const res = await fetch(baseUrl + path, {
    method,
    headers,
    body: body !== null ? JSON.stringify(body) : undefined,
  });
  const json = await res.json();
  return { status: res.status, headers: res.headers, body: json };
}

async function registerPlayer(baseUrl, username, email) {
  const r = await reqJson(baseUrl, 'POST', '/api/account/register', null, {
    email,
    username,
    password: 'StrongPassword123!',
    displayName: username,
    remember30d: false,
  });
  assert.equal(r.status, 201, `register ${username} failed: ${JSON.stringify(r.body)}`);
  return { accountId: r.body.account.accountId, token: r.body.token, username };
}

test('computeMarketFee boundary cases and 5% floor rounding', () => {
  assert.equal(MARKET_TAX_RATE, 0.05);
  assert.equal(computeMarketFee(0), 0);
  assert.equal(computeMarketFee(19), 0);
  assert.equal(computeMarketFee(20), 1);
  assert.equal(computeMarketFee(100), 5);
  assert.equal(computeMarketFee(1000), 50);
  assert.equal(computeMarketFee(999999), 49999);
  assert.equal(computeMarketFee(-50), 0);
  assert.equal(computeMarketFee(Number.NaN), 0);
  assert.equal(computeMarketFee(19.9), 0);
  assert.equal(computeMarketFee(20.9), 1);
  assert.equal(computeMarketFee(39), 1);
  assert.equal(computeMarketFee(40), 2);
});

test('schema creation and idempotent 26-listing starter seed with 6 sales rows', () => {
  const db = openAccountDatabase(':memory:');
  try {
    ensureGlobalMarketSchema(db);

    const tables = new Set(
      db.prepare("SELECT name FROM sqlite_master WHERE type = 'table'").all().map((r) => r.name),
    );
    for (const table of ['market_listings', 'market_sales_history', 'market_mailbox']) {
      assert.ok(tables.has(table), `missing table ${table}`);
      const cols = new Set(db.prepare(`PRAGMA table_info(${table})`).all().map((c) => c.name));
      for (const col of ['equip_slot', 'rarity_tier', 'required_level', 'meta_json']) {
        assert.ok(cols.has(col), `missing column ${table}.${col}`);
      }
    }
    for (const table of MARKET_SCHEMA_TABLES) {
      assert.ok(tables.has(table), `missing table ${table}`);
    }

    assert.equal(CANONICAL_INDEX_NAMES.length, 21);
    const indexes = new Set(
      db.prepare("SELECT name FROM sqlite_master WHERE type = 'index' AND name LIKE 'idx_market_%'").all().map((r) => r.name),
    );
    assert.equal(indexes.size, CANONICAL_INDEX_NAMES.length);
    for (const idx of CANONICAL_INDEX_NAMES) {
      assert.ok(indexes.has(idx), `missing canonical index ${idx}`);
    }
    for (const legacyIdx of LEGACY_INDEX_NAMES) {
      assert.ok(!indexes.has(legacyIdx), `legacy index should not exist: ${legacyIdx}`);
    }

    // Exact 1:1 parity between ensureGlobalMarketSchema and Server/database_schema.sql.
    const schemaSql = fs.readFileSync(new URL('../database_schema.sql', import.meta.url), 'utf8');
    const sqlDb = openAccountDatabase(':memory:');
    try {
      const marketSectionStart = schemaSql.indexOf('CREATE TABLE IF NOT EXISTS market_listings');
      assert.ok(marketSectionStart >= 0, 'market_listings DDL missing from database_schema.sql');
      sqlDb.exec(schemaSql.slice(marketSectionStart));

      const normalizeSql = (s) => String(s || '').replace(/\s+/g, ' ').trim();
      for (const table of MARKET_SCHEMA_TABLES) {
        const runtimeCols = db.prepare(`PRAGMA table_info(${table})`).all()
          .map(({ name, type, notnull, dflt_value, pk }) => ({ name, type, notnull, dflt_value, pk }));
        const fileCols = sqlDb.prepare(`PRAGMA table_info(${table})`).all()
          .map(({ name, type, notnull, dflt_value, pk }) => ({ name, type, notnull, dflt_value, pk }));
        assert.deepEqual(runtimeCols, fileCols, `column parity mismatch for ${table}`);
      }

      const runtimeIdxRows = db.prepare(
        "SELECT name, tbl_name, sql FROM sqlite_master WHERE type = 'index' AND name LIKE 'idx_market_%' ORDER BY name",
      ).all().map((r) => ({ name: r.name, tbl_name: r.tbl_name, sql: normalizeSql(r.sql) }));
      const fileIdxRows = sqlDb.prepare(
        "SELECT name, tbl_name, sql FROM sqlite_master WHERE type = 'index' AND name LIKE 'idx_market_%' ORDER BY name",
      ).all().map((r) => ({ name: r.name, tbl_name: r.tbl_name, sql: normalizeSql(r.sql) }));
      assert.equal(runtimeIdxRows.length, 21);
      assert.deepEqual(runtimeIdxRows, fileIdxRows, 'idx_market_* parity mismatch vs database_schema.sql');
    } finally {
      sqlDb.close();
    }

    const fixedNow = 1_750_000_000_000;
    const insertedFirst = seedStarterMarketListingsIfEmpty(db, fixedNow);
    assert.equal(insertedFirst, 26);

    const listings = db.prepare('SELECT * FROM market_listings ORDER BY id ASC').all();
    assert.equal(listings.length, 26);
    for (const row of listings) {
      assert.equal(row.seller_account_id, NPC_MARKET_SELLER_ID);
      assert.equal(row.seller_name, NPC_MARKET_SELLER_NAME);
      assert.equal(NPC_MARKET_SELLER_NAME, 'Consórcio Áurea');
      assert.equal(row.status, 'active');
      assert.equal(row.remaining_qty, row.quantity);
      assert.equal(row.expires_at, fixedNow + MARKET_DEFAULT_EXPIRY_MS * 4);
      assert.equal(row.meta_json, '{}');
    }

    const equipRows = listings.filter((r) => r.category === 'equipment');
    assert.equal(equipRows.length, 12);
    assert.deepEqual(
      equipRows.map((r) => r.id),
      [
        'mkt_seed_15',
        'mkt_seed_16',
        'mkt_seed_17',
        'mkt_seed_18',
        'mkt_seed_19',
        'mkt_seed_20',
        'mkt_seed_21',
        'mkt_seed_22',
        'mkt_seed_23',
        'mkt_seed_24',
        'mkt_seed_25',
        'mkt_seed_26',
      ],
    );
    const byId = new Map(equipRows.map((r) => [r.id, r]));
    assert.equal(byId.get('mkt_seed_15').item_id, 'w1m_t1_lamina_titanio');
    assert.equal(byId.get('mkt_seed_15').equip_slot, 'Weapon');
    assert.equal(byId.get('mkt_seed_15').rarity_tier, 1);
    assert.equal(byId.get('mkt_seed_15').required_level, 1);
    assert.equal(byId.get('mkt_seed_18').item_id, 'w2r_t2_cajado_eter');
    assert.equal(byId.get('mkt_seed_18').equip_slot, 'Weapon');
    assert.equal(byId.get('mkt_seed_18').rarity_tier, 2);
    assert.equal(byId.get('mkt_seed_18').required_level, 15);
    assert.equal(byId.get('mkt_seed_20').equip_slot, 'Shield');
    assert.equal(byId.get('mkt_seed_22').item_id, 'eq_t2_hv_colosso');
    assert.equal(byId.get('mkt_seed_22').required_level, 15);
    assert.equal(byId.get('mkt_seed_26').item_id, 'col_t2_colar_prisma_azul');
    assert.equal(byId.get('mkt_seed_26').equip_slot, 'Necklace');

    const sales = db.prepare('SELECT * FROM market_sales_history ORDER BY id ASC').all();
    assert.equal(sales.length, 6);
    assert.deepEqual(
      sales.map((s) => s.id),
      ['mks_seed_01', 'mks_seed_02', 'mks_seed_03', 'mks_seed_04', 'mks_seed_05', 'mks_seed_06'],
    );
    assert.equal(sales[4].item_id, 'w1m_t2_sabre_foton');
    assert.equal(sales[4].equip_slot, 'Weapon');
    assert.equal(sales[4].rarity_tier, 2);
    assert.equal(sales[4].required_level, 15);
    assert.equal(sales[4].unit_price_sob, 675);
    assert.equal(sales[4].meta_json, '{}');
    assert.equal(sales[5].item_id, 'eq_t2_hv_colosso');
    assert.equal(sales[5].equip_slot, 'Armor');
    assert.equal(sales[5].rarity_tier, 2);
    assert.equal(sales[5].required_level, 15);
    assert.equal(sales[5].unit_price_sob, 840);
    assert.equal(sales[5].meta_json, '{}');

    const insertedSecond = seedStarterMarketListingsIfEmpty(db, fixedNow + 5000);
    assert.equal(insertedSecond, 0);
    assert.equal(db.prepare('SELECT COUNT(*) AS cnt FROM market_listings').get().cnt, 26);
    assert.equal(db.prepare('SELECT COUNT(*) AS cnt FROM market_sales_history').get().cnt, 6);

    // Calling createGlobalMarketStore again against the same DB stays idempotent.
    createGlobalMarketStore(db, { now: () => fixedNow + 9000, seedStarter: true });
    assert.equal(db.prepare('SELECT COUNT(*) AS cnt FROM market_listings').get().cnt, 26);
    assert.equal(db.prepare('SELECT COUNT(*) AS cnt FROM market_sales_history').get().cnt, 6);
  } finally {
    db.close();
  }
});

test('GET /api/market/listings: CORS, category filters, LIKE escaping, sort, and pagination', async () => {
  let clock = 1_750_000_000_000;
  const srv = await startTestServer({ now: () => clock, seedStarter: true, limiter: UNLIMITED_LIMITER });
  try {
    const seller = await registerPlayer(srv.baseUrl, 'MercadorUm', 'm1@planetdiscover.test');

    // Public OPTIONS preflight with CORS headers.
    const optRes = await fetch(srv.baseUrl + '/api/market/listings', { method: 'OPTIONS' });
    assert.equal(optRes.status, 204);
    assert.ok(optRes.headers.get('access-control-allow-origin'));

    // Public GET without Bearer token includes CORS & no-store headers.
    const allRes = await reqJson(srv.baseUrl, 'GET', '/api/market/listings?category=all');
    assert.equal(allRes.status, 200);
    assert.equal(allRes.body.ok, true);
    assert.ok(allRes.headers.get('access-control-allow-origin'));
    assert.equal(allRes.headers.get('cache-control'), 'no-store');
    assert.equal(allRes.body.total, 26);
    assert.equal(allRes.body.activeCount, 26);

    // Starter category counts.
    const equipment = await reqJson(srv.baseUrl, 'GET', '/api/market/listings?category=equipment');
    assert.equal(equipment.status, 200);
    assert.equal(equipment.body.total, 12);
    assert.ok(equipment.body.listings.every((l) => l.category === 'equipment'));

    const equipAllSlot = await reqJson(srv.baseUrl, 'GET', '/api/market/listings?category=equipment&slot=all');
    assert.equal(equipAllSlot.status, 200);
    assert.equal(equipAllSlot.body.total, 12);

    const slotExpectations = [
      ['weapons', 5, ['Weapon', 'HiddenWeapon']],
      ['shields', 1, ['Shield']],
      ['armor', 2, ['Armor']],
      ['accessories', 2, ['Headpiece', 'Gloves', 'LegShinKnee', 'Feet', 'Forearm', 'Arm']],
      ['jewelry', 2, ['Ring', 'Necklace']],
    ];
    for (const [slotKey, expectedCount, allowedSlots] of slotExpectations) {
      const slotRes = await reqJson(srv.baseUrl, 'GET', `/api/market/listings?category=equipment&slot=${slotKey}`);
      assert.equal(slotRes.status, 200, `slot=${slotKey} failed`);
      assert.equal(slotRes.body.total, expectedCount, `slot=${slotKey} count mismatch`);
      assert.ok(
        slotRes.body.listings.every((l) => allowedSlots.includes(l.equipSlot)),
        `slot=${slotKey} returned unexpected equipSlot`,
      );
    }

    const invalidSlot = await reqJson(srv.baseUrl, 'GET', '/api/market/listings?category=equipment&slot=helmets_only');
    assert.equal(invalidSlot.status, 400);
    assert.equal(invalidSlot.body.code, 'invalid_slot');

    const potions = await reqJson(srv.baseUrl, 'GET', '/api/market/listings?category=potions');
    assert.equal(potions.body.total, 3);
    assert.ok(potions.body.listings.every((l) => l.category === 'potions'));

    const minerals = await reqJson(srv.baseUrl, 'GET', '/api/market/listings?category=minerals');
    assert.equal(minerals.body.total, 6);
    assert.ok(minerals.body.listings.every((l) => l.category === 'minerals'));

    const gems = await reqJson(srv.baseUrl, 'GET', '/api/market/listings?category=gems');
    assert.equal(gems.body.total, 3);
    assert.ok(gems.body.listings.every((l) => l.category === 'gems'));

    const food = await reqJson(srv.baseUrl, 'GET', '/api/market/listings?category=food');
    assert.equal(food.body.total, 1);
    assert.equal(food.body.listings[0].itemId, 'food_travel_ration');

    const seededBlueprints = await reqJson(srv.baseUrl, 'GET', '/api/market/listings?category=blueprints');
    assert.equal(seededBlueprints.status, 200);
    assert.equal(seededBlueprints.body.total, 1);
    assert.equal(seededBlueprints.body.listings[0].itemId, 'item_warp_fuel');

    const emptyOther = await reqJson(srv.baseUrl, 'GET', '/api/market/listings?category=other');
    assert.equal(emptyOther.status, 200);
    assert.equal(emptyOther.body.total, 0);

    const invalidCat = await reqJson(srv.baseUrl, 'GET', '/api/market/listings?category=ships');
    assert.equal(invalidCat.status, 400);
    assert.equal(invalidCat.body.code, 'invalid_category');

    // Add listings with literal '%', '_', and decoy text to prove SQL LIKE escaping.
    clock += 1000;
    const pct = await reqJson(srv.baseUrl, 'POST', '/api/market/listings', seller.token, {
      itemId: 'bp_alpha_test',
      itemName: 'Projeto z%q Especial',
      category: 'blueprints',
      quality: 1,
      quantity: 1,
      unitPriceSob: 500,
    });
    assert.equal(pct.status, 201);

    clock += 1000;
    const und = await reqJson(srv.baseUrl, 'POST', '/api/market/listings', seller.token, {
      itemId: 'bp_beta_test',
      itemName: 'Projeto z_q Raro',
      category: 'blueprints',
      quality: 2,
      quantity: 2,
      unitPriceSob: 15,
    });
    assert.equal(und.status, 201);

    clock += 1000;
    const decoy = await reqJson(srv.baseUrl, 'POST', '/api/market/listings', seller.token, {
      itemId: 'bp_gamma_test',
      itemName: 'Projeto zxq Comum',
      category: 'blueprints',
      quality: 0,
      quantity: 3,
      unitPriceSob: 900,
    });
    assert.equal(decoy.status, 201);

    const bpAll = await reqJson(srv.baseUrl, 'GET', '/api/market/listings?category=blueprints');
    assert.equal(bpAll.body.total, 4);

    const qPercent = await reqJson(srv.baseUrl, 'GET', '/api/market/listings?q=' + encodeURIComponent('z%q'));
    assert.equal(qPercent.body.total, 1);
    assert.equal(qPercent.body.listings[0].id, pct.body.listing.id);

    const qOnlyPercent = await reqJson(srv.baseUrl, 'GET', '/api/market/listings?q=' + encodeURIComponent('%'));
    assert.equal(qOnlyPercent.body.total, 1);
    assert.equal(qOnlyPercent.body.listings[0].id, pct.body.listing.id);

    const qUnderscore = await reqJson(srv.baseUrl, 'GET', '/api/market/listings?q=' + encodeURIComponent('z_q'));
    assert.equal(qUnderscore.body.total, 1);
    assert.equal(qUnderscore.body.listings[0].id, und.body.listing.id);

    // search= alias and seller_name search.
    const bySeller = await reqJson(srv.baseUrl, 'GET', '/api/market/listings?search=mercadorum');
    assert.equal(bySeller.body.total, 3);

    // Sorting checks.
    const priceAsc = await reqJson(srv.baseUrl, 'GET', '/api/market/listings?category=all&sort=price_asc');
    for (let i = 1; i < priceAsc.body.listings.length; i++) {
      assert.ok(priceAsc.body.listings[i - 1].unitPriceSob <= priceAsc.body.listings[i].unitPriceSob);
    }
    assert.equal(priceAsc.body.listings[0].id, und.body.listing.id);

    const priceDesc = await reqJson(srv.baseUrl, 'GET', '/api/market/listings?category=all&sort=price_desc');
    for (let i = 1; i < priceDesc.body.listings.length; i++) {
      assert.ok(priceDesc.body.listings[i - 1].unitPriceSob >= priceDesc.body.listings[i].unitPriceSob);
    }
    assert.equal(priceDesc.body.listings[0].id, decoy.body.listing.id);

    const newest = await reqJson(srv.baseUrl, 'GET', '/api/market/listings?category=blueprints&sort=newest');
    assert.deepEqual(
      newest.body.listings.map((l) => l.id),
      [decoy.body.listing.id, und.body.listing.id, pct.body.listing.id, 'mkt_seed_10'],
    );

    // Pagination preserves total and activeCount.
    const page1 = await reqJson(srv.baseUrl, 'GET', '/api/market/listings?category=all&sort=price_asc&limit=5&offset=0');
    const page2 = await reqJson(srv.baseUrl, 'GET', '/api/market/listings?category=all&sort=price_asc&limit=5&offset=5');
    assert.equal(page1.body.listings.length, 5);
    assert.equal(page2.body.listings.length, 5);
    assert.equal(page1.body.total, 29);
    assert.equal(page1.body.activeCount, 29);
    assert.equal(page2.body.total, 29);
    const page1Ids = new Set(page1.body.listings.map((l) => l.id));
    assert.ok(page2.body.listings.every((l) => !page1Ids.has(l.id)));
  } finally {
    await srv.close();
  }
});

test('GET /api/market/item-stats/:itemId returns sales aggregates, activeLowest, and recentSales', async () => {
  let clock = 1_750_000_000_000;
  const srv = await startTestServer({ now: () => clock, seedStarter: true, limiter: UNLIMITED_LIMITER });
  try {
    const seller = await registerPlayer(srv.baseUrl, 'VendedorStats', 'vs@planetdiscover.test');
    const buyer = await registerPlayer(srv.baseUrl, 'CompradorStats', 'cs@planetdiscover.test');

    // Seeded item: pot_heal has 1 sale at 36 and 1 active NPC listing at 38.
    const seededStats = await reqJson(srv.baseUrl, 'GET', '/api/market/item-stats/POT_HEAL');
    assert.equal(seededStats.status, 200);
    assert.equal(seededStats.body.itemId, 'pot_heal');
    assert.equal(seededStats.body.avgPrice, 36);
    assert.equal(seededStats.body.minPrice, 36);
    assert.equal(seededStats.body.maxPrice, 36);
    assert.equal(seededStats.body.activeLowest, 38);
    assert.equal(seededStats.body.recentSalesCount, 1);
    assert.equal(seededStats.body.recentSales.length, 1);

    // Add two listings (price 30 and 54), sell the 54 one and keep the 30 one active.
    clock += 1000;
    const low = await reqJson(srv.baseUrl, 'POST', '/api/market/listings', seller.token, {
      itemId: 'pot_heal',
      itemName: 'Poção de Vida Inicial (T1)',
      category: 'potions',
      quantity: 3,
      unitPriceSob: 30,
    });
    assert.equal(low.status, 201);

    clock += 1000;
    const high = await reqJson(srv.baseUrl, 'POST', '/api/market/listings', seller.token, {
      itemId: 'pot_heal',
      itemName: 'Poção de Vida Inicial (T1)',
      category: 'potions',
      quantity: 2,
      unitPriceSob: 54,
    });
    assert.equal(high.status, 201);

    clock += 1000;
    const buyHigh = await reqJson(srv.baseUrl, 'POST', `/api/market/listings/${high.body.listing.id}/buy`, buyer.token, {
      quantity: 2,
    });
    assert.equal(buyHigh.status, 200);

    const updated = await reqJson(srv.baseUrl, 'GET', '/api/market/item-stats/pot_heal');
    assert.equal(updated.status, 200);
    assert.equal(updated.body.recentSalesCount, 2);
    assert.equal(updated.body.avgPrice, 45); // ROUND((36 + 54) / 2) = 45
    assert.equal(updated.body.minPrice, 36);
    assert.equal(updated.body.maxPrice, 54);
    assert.equal(updated.body.activeLowest, 30);
    assert.equal(updated.body.recentSales.length, 2);
    assert.equal(updated.body.recentSales[0].unitPriceSob, 54);
    assert.equal(updated.body.recentSales[1].unitPriceSob, 36);

    const unknown = await reqJson(srv.baseUrl, 'GET', '/api/market/item-stats/item_inexistente_xyz');
    assert.equal(unknown.status, 200);
    assert.equal(unknown.body.avgPrice, 0);
    assert.equal(unknown.body.minPrice, 0);
    assert.equal(unknown.body.maxPrice, 0);
    assert.equal(unknown.body.activeLowest, 0);
    assert.equal(unknown.body.recentSalesCount, 0);
    assert.deepEqual(unknown.body.recentSales, []);

    const badId = await reqJson(srv.baseUrl, 'GET', '/api/market/item-stats/' + encodeURIComponent('bad!id'));
    assert.equal(badId.status, 400);
    assert.equal(badId.body.code, 'invalid_item_id');
  } finally {
    await srv.close();
  }
});

test('POST /api/market/listings: auth, protected items, validation, 30-listing cap, and valid categories', async () => {
  const realGemRules = createGemRules(loadGemCatalog());
  const srv = await startTestServer({
    seedStarter: false,
    gemRules: realGemRules,
    limiter: UNLIMITED_LIMITER,
  });
  try {
    const seller = await registerPlayer(srv.baseUrl, 'ArtesaoReal', 'ar@planetdiscover.test');

    // Auth required without Bearer or with invalid token.
    const noAuth = await reqJson(srv.baseUrl, 'POST', '/api/market/listings', null, {
      itemId: 'ore_iron',
      category: 'minerals',
      quantity: 1,
      unitPriceSob: 10,
    });
    assert.equal(noAuth.status, 401);
    assert.equal(noAuth.body.code, 'invalid_session');

    const badAuth = await reqJson(srv.baseUrl, 'POST', '/api/market/listings', 'invalid_token_1234567890123456', {
      itemId: 'ore_iron',
      category: 'minerals',
      quantity: 1,
      unitPriceSob: 10,
    });
    assert.equal(badAuth.status, 401);

    // Blocked backpacks, fallback prefixes, and real gem_socket_catalog.json historical items.
    const blockedIds = [
      'eq_backpack_t1',
      'eq_backpack_t2',
      'eq_backpack_t3',
      'eq_escudo_do_destino',
      'pet_pug',
      'pet_custom_companion',
      'frag_01_materia',
      'frag_custom_shard',
      'key_vaelmora_chave_1_arvore',
      'key_custom_vault',
      'relic_cristal_genese_viva',
      'relic_dimensional_ring',
      'relic_custom_ancient',
      'crystal_01_materia',
      'crystal_07_polaridade',
      'crystal_test_01',
      'wpn_espada_do_destino',
    ];
    for (const itemId of blockedIds) {
      const r = await reqJson(srv.baseUrl, 'POST', '/api/market/listings', seller.token, {
        itemId,
        itemName: `Item ${itemId}`,
        category: 'other',
        quantity: 1,
        unitPriceSob: 100,
      });
      assert.equal(r.status, 422, `expected 422 for ${itemId}, got ${r.status}`);
      assert.equal(r.body.code, 'item_protected', `expected item_protected for ${itemId}`);
      if (itemId === 'eq_escudo_do_destino' || itemId === 'crystal_test_01') {
        assert.equal(r.body.reason, 'historical', `expected historical reason for ${itemId}`);
      }
      if (itemId.startsWith('eq_backpack_')) {
        assert.equal(r.body.reason, 'backpack_bound', `expected backpack_bound reason for ${itemId}`);
      }
    }

    // Fallback protection also works without gemRules (including eq_escudo_do_destino and crystal_ prefix).
    const fallbackDb = openAccountDatabase(':memory:');
    try {
      const fallbackStore = createGlobalMarketStore(fallbackDb, { seedStarter: false, gemRules: null });
      const fallbackCases = [
        ['eq_backpack_t1', 'backpack_bound'],
        ['eq_backpack_t2', 'backpack_bound'],
        ['eq_backpack_t3', 'backpack_bound'],
        ['eq_escudo_do_destino', 'historical'],
        ['pet_test', 'pet'],
        ['frag_test', 'historical'],
        ['key_test', 'historical'],
        ['relic_test', 'historical'],
        ['crystal_test_01', 'historical'],
      ];
      for (const [itemId, expectedReason] of fallbackCases) {
        const out = fallbackStore.createListing({ id: 'acc_fallback', display_name: 'Tester' }, {
          itemId,
          category: 'other',
          quantity: 1,
          unitPriceSob: 50,
        });
        assert.equal(out.status, 422, `fallback expected 422 for ${itemId}`);
        assert.equal(out.body.code, 'item_protected', `fallback expected item_protected for ${itemId}`);
        assert.equal(out.body.reason, expectedReason, `fallback expected reason ${expectedReason} for ${itemId}`);
      }
    } finally {
      fallbackDb.close();
    }

    // Invalid quantity, price, quality, category, rarityTier, and requiredLevel.
    for (const quantity of [0, -1, 1.5, 10000, 'abc', null]) {
      const r = await reqJson(srv.baseUrl, 'POST', '/api/market/listings', seller.token, {
        itemId: 'ore_iron',
        category: 'minerals',
        quantity,
        unitPriceSob: 50,
      });
      assert.equal(r.status, 400, `expected 400 for qty=${String(quantity)}`);
      assert.equal(r.body.code, 'invalid_quantity');
    }

    for (const unitPriceSob of [0, -10, 12.5, 100000000, 'gratis', null]) {
      const r = await reqJson(srv.baseUrl, 'POST', '/api/market/listings', seller.token, {
        itemId: 'ore_iron',
        category: 'minerals',
        quantity: 1,
        unitPriceSob,
      });
      assert.equal(r.status, 400, `expected 400 for price=${String(unitPriceSob)}`);
      assert.equal(r.body.code, 'invalid_price');
    }

    for (const quality of [-1, 4, 1.2, 'lendario']) {
      const r = await reqJson(srv.baseUrl, 'POST', '/api/market/listings', seller.token, {
        itemId: 'ore_iron',
        category: 'minerals',
        quantity: 1,
        unitPriceSob: 50,
        quality,
      });
      assert.equal(r.status, 400, `expected 400 for quality=${String(quality)}`);
      assert.equal(r.body.code, 'invalid_quality');
    }

    for (const category of ['all', 'unknown_cat']) {
      const r = await reqJson(srv.baseUrl, 'POST', '/api/market/listings', seller.token, {
        itemId: 'ore_iron',
        category,
        quantity: 1,
        unitPriceSob: 50,
      });
      assert.equal(r.status, 400, `expected 400 for category=${category}`);
      assert.equal(r.body.code, 'invalid_category');
    }

    for (const rarityTier of [-1, 7, 1.5, 'raro']) {
      const r = await reqJson(srv.baseUrl, 'POST', '/api/market/listings', seller.token, {
        itemId: 'ore_iron',
        category: 'minerals',
        quantity: 1,
        unitPriceSob: 50,
        rarityTier,
      });
      assert.equal(r.status, 400, `expected 400 for rarityTier=${String(rarityTier)}`);
      assert.equal(r.body.code, 'invalid_payload');
    }

    for (const requiredLevel of [-1, 1000, 'abc', 12.5]) {
      const r = await reqJson(srv.baseUrl, 'POST', '/api/market/listings', seller.token, {
        itemId: 'ore_iron',
        category: 'minerals',
        quantity: 1,
        unitPriceSob: 50,
        requiredLevel,
      });
      assert.equal(r.status, 400, `expected 400 for requiredLevel=${String(requiredLevel)}`);
      assert.equal(r.body.code, 'invalid_payload');
    }

    // Valid listings succeed for potion, mineral, gem, and equipment (including rarityTier/requiredLevel defaults & max bounds).
    const validItems = [
      { itemId: 'pot_heal', itemName: 'Poção de Vida', category: 'potions', quality: 0, quantity: 5, unitPriceSob: 40, rarityTier: null, requiredLevel: '' },
      { itemId: 'ore_iron', itemName: 'Minério de Ferro', category: 'minerals', quality: 0, quantity: 10, unitPriceSob: 35, rarityTier: 0, requiredLevel: 0 },
      { itemId: 'gem_rubi_t1', itemName: 'Gema Rubi T1', category: 'gems', quality: 1, quantity: 2, unitPriceSob: 150 },
      { itemId: 'anl_t2_anel_foco_ciano', itemName: 'Anel de Foco Ciano', category: 'equipment', quality: 2, quantity: 1, unitPriceSob: 420, rarityTier: 6, requiredLevel: 999 },
    ];
    for (const payload of validItems) {
      const r = await reqJson(srv.baseUrl, 'POST', '/api/market/listings', seller.token, payload);
      assert.equal(r.status, 201, `expected 201 for ${payload.itemId}: ${JSON.stringify(r.body)}`);
      assert.equal(r.body.listing.itemId, payload.itemId);
      assert.equal(r.body.listing.status, 'active');
      assert.equal(r.body.listing.remainingQty, payload.quantity);
      const expectedRarity = payload.rarityTier === 6 ? 6 : 0;
      const expectedLevel = payload.requiredLevel === 999 ? 999 : 0;
      assert.equal(r.body.listing.rarityTier, expectedRarity);
      assert.equal(r.body.listing.requiredLevel, expectedLevel);
    }

    // Fill remaining slots up to 30 active listings, then verify #31 returns 409.
    for (let i = validItems.length; i < MARKET_MAX_ACTIVE_LISTINGS_PER_ACCOUNT; i++) {
      const r = await reqJson(srv.baseUrl, 'POST', '/api/market/listings', seller.token, {
        itemId: `ore_slot_${i}`,
        itemName: `Minério Slot ${i}`,
        category: 'minerals',
        quantity: 1,
        unitPriceSob: 20 + i,
      });
      assert.equal(r.status, 201, `slot ${i + 1} failed: ${JSON.stringify(r.body)}`);
    }

    const overLimit = await reqJson(srv.baseUrl, 'POST', '/api/market/listings', seller.token, {
      itemId: 'ore_overflow_31',
      itemName: 'Minério Excedente',
      category: 'minerals',
      quantity: 1,
      unitPriceSob: 100,
    });
    assert.equal(overLimit.status, 409);
    assert.equal(overLimit.body.code, 'listing_limit_reached');
  } finally {
    await srv.close();
  }
});

test('POST /api/market/listings/:id/buy: self-buy, partial/final buy, fee, overflow mail, NPC buy, insufficient qty', async () => {
  const srv = await startTestServer({ seedStarter: true, limiter: UNLIMITED_LIMITER });
  try {
    const seller = await registerPlayer(srv.baseUrl, 'VendedorCompra', 'vbuy@planetdiscover.test');
    const buyer = await registerPlayer(srv.baseUrl, 'CompradorCompra', 'bbuy@planetdiscover.test');

    const created = await reqJson(srv.baseUrl, 'POST', '/api/market/listings', seller.token, {
      itemId: 'ore_meteor',
      itemName: 'Fragmento Meteórico',
      category: 'minerals',
      quality: 2,
      quantity: 10,
      unitPriceSob: 100,
    });
    assert.equal(created.status, 201);
    const listingId = created.body.listing.id;

    // Self-buy rejected.
    const selfBuy = await reqJson(srv.baseUrl, 'POST', `/api/market/listings/${listingId}/buy`, seller.token, {
      quantity: 1,
    });
    assert.equal(selfBuy.status, 400);
    assert.equal(selfBuy.body.code, 'cannot_buy_own_listing');

    // Partial buy: 4 * 100 = 400 SOB, fee 5% = 20 SOB, seller receives 380 SOB.
    const partial = await reqJson(srv.baseUrl, 'POST', `/api/market/listings/${listingId}/buy`, buyer.token, {
      quantity: 4,
    });
    assert.equal(partial.status, 200);
    assert.equal(partial.body.totalSob, 400);
    assert.equal(partial.body.feeSob, 20);
    assert.equal(partial.body.deliveredToMailbox, false);
    assert.equal(partial.body.listing.remainingQty, 6);
    assert.equal(partial.body.listing.status, 'active');

    // Insufficient quantity rejected.
    const tooMany = await reqJson(srv.baseUrl, 'POST', `/api/market/listings/${listingId}/buy`, buyer.token, {
      quantity: 7,
    });
    assert.equal(tooMany.status, 400);
    assert.equal(tooMany.body.code, 'insufficient_quantity');
    assert.equal(tooMany.body.remainingQty, 6);

    // Final buy with deliverToMailboxOnly: true transitions listing to sold.
    const finalBuy = await reqJson(srv.baseUrl, 'POST', `/api/market/listings/${listingId}/buy`, buyer.token, {
      quantity: 6,
      deliverToMailboxOnly: true,
    });
    assert.equal(finalBuy.status, 200);
    assert.equal(finalBuy.body.totalSob, 600);
    assert.equal(finalBuy.body.feeSob, 30);
    assert.equal(finalBuy.body.deliveredToMailbox, true);
    assert.equal(finalBuy.body.listing.remainingQty, 0);
    assert.equal(finalBuy.body.listing.status, 'sold');

    // Buying a sold listing returns 409.
    const afterSold = await reqJson(srv.baseUrl, 'POST', `/api/market/listings/${listingId}/buy`, buyer.token, {
      quantity: 1,
    });
    assert.equal(afterSold.status, 409);
    assert.equal(afterSold.body.code, 'listing_not_active');

    // Seller mailbox has both proceeds rows minus 5% fee; buyer has purchase_overflow row.
    const sellerMy = await reqJson(srv.baseUrl, 'GET', '/api/market/my', seller.token);
    assert.equal(sellerMy.status, 200);
    const proceedsAmounts = sellerMy.body.mailbox
      .filter((m) => m.kind === 'proceeds')
      .map((m) => m.sobAmount)
      .sort((a, b) => a - b);
    assert.deepEqual(proceedsAmounts, [380, 570]);

    const buyerMy = await reqJson(srv.baseUrl, 'GET', '/api/market/my', buyer.token);
    assert.equal(buyerMy.status, 200);
    const overflow = buyerMy.body.mailbox.filter((m) => m.kind === 'purchase_overflow');
    assert.equal(overflow.length, 1);
    assert.equal(overflow[0].listingId, listingId);
    assert.equal(overflow[0].quantity, 6);
    assert.equal(overflow[0].sobAmount, 0);

    // Fee-exempt sale under 20 SOB credits full amount.
    const small = await reqJson(srv.baseUrl, 'POST', '/api/market/listings', seller.token, {
      itemId: 'ore_iron',
      itemName: 'Minério de Ferro',
      category: 'minerals',
      quantity: 1,
      unitPriceSob: 19,
    });
    const smallBuy = await reqJson(srv.baseUrl, 'POST', `/api/market/listings/${small.body.listing.id}/buy`, buyer.token, {
      quantity: 1,
    });
    assert.equal(smallBuy.status, 200);
    assert.equal(smallBuy.body.feeSob, 0);
    const sellerMy2 = await reqJson(srv.baseUrl, 'GET', '/api/market/my', seller.token);
    assert.ok(sellerMy2.body.mailbox.some((m) => m.listingId === small.body.listing.id && m.kind === 'proceeds' && m.sobAmount === 19));

    // NPC starter buy creates sale history but leaves zero NPC mailbox rows.
    const npcBuy = await reqJson(srv.baseUrl, 'POST', '/api/market/listings/mkt_seed_01/buy', buyer.token, {
      quantity: 2,
    });
    assert.equal(npcBuy.status, 200);
    assert.equal(npcBuy.body.listing.remainingQty, 23);
    const npcMailCount = srv.db
      .prepare('SELECT COUNT(*) AS cnt FROM market_mailbox WHERE account_id = ?')
      .get(NPC_MARKET_SELLER_ID).cnt;
    assert.equal(npcMailCount, 0);
  } finally {
    await srv.close();
  }
});

test('POST /api/market/listings/:id/cancel: rejects non-owner and returns remainingQty to mailbox', async () => {
  const srv = await startTestServer({ seedStarter: false, limiter: UNLIMITED_LIMITER });
  try {
    const owner = await registerPlayer(srv.baseUrl, 'DonoCancel', 'owner@planetdiscover.test');
    const other = await registerPlayer(srv.baseUrl, 'OutroCancel', 'other@planetdiscover.test');

    const created = await reqJson(srv.baseUrl, 'POST', '/api/market/listings', owner.token, {
      itemId: 'ore_crystal',
      itemName: 'Cristal Aether',
      category: 'minerals',
      quality: 1,
      quantity: 10,
      unitPriceSob: 80,
    });
    const listingId = created.body.listing.id;

    // Partial buy leaves 7 units.
    const buy = await reqJson(srv.baseUrl, 'POST', `/api/market/listings/${listingId}/buy`, other.token, {
      quantity: 3,
    });
    assert.equal(buy.status, 200);
    assert.equal(buy.body.listing.remainingQty, 7);

    // Non-owner rejected.
    const denied = await reqJson(srv.baseUrl, 'POST', `/api/market/listings/${listingId}/cancel`, other.token);
    assert.equal(denied.status, 403);
    assert.equal(denied.body.code, 'not_owner');

    // Owner cancels and receives item_return row for remainingQty (7).
    const cancelled = await reqJson(srv.baseUrl, 'POST', `/api/market/listings/${listingId}/cancel`, owner.token);
    assert.equal(cancelled.status, 200);
    assert.equal(cancelled.body.listing.status, 'cancelled');
    assert.ok(cancelled.body.mail);
    assert.equal(cancelled.body.mail.kind, 'item_return');
    assert.equal(cancelled.body.mail.quantity, 7);
    assert.equal(cancelled.body.mail.sobAmount, 0);
    assert.equal(cancelled.body.mail.claimed, false);

    // Cancelling again fails with 409.
    const again = await reqJson(srv.baseUrl, 'POST', `/api/market/listings/${listingId}/cancel`, owner.token);
    assert.equal(again.status, 409);
    assert.equal(again.body.code, 'listing_not_active');
  } finally {
    await srv.close();
  }
});

test('mailbox claim and claim-all: ownership check, double-claim guard, and atomic batch claim', async () => {
  const srv = await startTestServer({ seedStarter: false, limiter: UNLIMITED_LIMITER });
  try {
    const seller = await registerPlayer(srv.baseUrl, 'SellerMail', 'smail@planetdiscover.test');
    const buyer = await registerPlayer(srv.baseUrl, 'BuyerMail', 'bmail@planetdiscover.test');

    // Listing 1: partial buy generates proceeds for seller, then cancel generates item_return for seller.
    const l1 = await reqJson(srv.baseUrl, 'POST', '/api/market/listings', seller.token, {
      itemId: 'pot_heal_t2',
      itemName: 'Poção T2',
      category: 'potions',
      quantity: 5,
      unitPriceSob: 100,
    });
    await reqJson(srv.baseUrl, 'POST', `/api/market/listings/${l1.body.listing.id}/buy`, buyer.token, {
      quantity: 2,
      deliverToMailboxOnly: true,
    });
    await reqJson(srv.baseUrl, 'POST', `/api/market/listings/${l1.body.listing.id}/cancel`, seller.token);

    // Listing 2: full buy generates a second proceeds row for seller.
    const l2 = await reqJson(srv.baseUrl, 'POST', '/api/market/listings', seller.token, {
      itemId: 'gem_safira_t1',
      itemName: 'Gema Safira T1',
      category: 'gems',
      quantity: 1,
      unitPriceSob: 200,
    });
    await reqJson(srv.baseUrl, 'POST', `/api/market/listings/${l2.body.listing.id}/buy`, buyer.token, {
      quantity: 1,
    });

    const sellerBefore = await reqJson(srv.baseUrl, 'GET', '/api/market/my', seller.token);
    assert.equal(sellerBefore.body.pendingClaimCount, 3);
    const [firstMail, ...restMail] = sellerBefore.body.mailbox;
    assert.equal(restMail.length, 2);

    // Non-owner cannot claim seller mail.
    const forbidden = await reqJson(srv.baseUrl, 'POST', `/api/market/mailbox/${firstMail.id}/claim`, buyer.token);
    assert.equal(forbidden.status, 403);
    assert.equal(forbidden.body.code, 'not_owner');

    // Unknown mail ID returns 404.
    const missing = await reqJson(srv.baseUrl, 'POST', '/api/market/mailbox/mkm_inexistente/claim', seller.token);
    assert.equal(missing.status, 404);
    assert.equal(missing.body.code, 'mail_not_found');

    // First claim succeeds.
    const claimed = await reqJson(srv.baseUrl, 'POST', `/api/market/mailbox/${firstMail.id}/claim`, seller.token);
    assert.equal(claimed.status, 200);
    assert.equal(claimed.body.claim.id, firstMail.id);
    assert.equal(claimed.body.claim.claimed, true);
    assert.ok(Number.isFinite(claimed.body.claim.claimedAt));

    // Double-claim rejected.
    const dup = await reqJson(srv.baseUrl, 'POST', `/api/market/mailbox/${firstMail.id}/claim`, seller.token);
    assert.equal(dup.status, 409);
    assert.equal(dup.body.code, 'already_claimed');

    // claim-all atomically claims remaining 2 rows for seller without touching buyer's overflow row.
    const batch = await reqJson(srv.baseUrl, 'POST', '/api/market/mailbox/claim-all', seller.token);
    assert.equal(batch.status, 200);
    assert.equal(batch.body.claims.length, 2);
    assert.ok(batch.body.claims.every((c) => c.claimed === true));
    assert.deepEqual(
      new Set(batch.body.claims.map((c) => c.id)),
      new Set(restMail.map((m) => m.id)),
    );

    const sellerAfter = await reqJson(srv.baseUrl, 'GET', '/api/market/my', seller.token);
    assert.equal(sellerAfter.body.pendingClaimCount, 0);

    // Repeating claim-all returns empty array.
    const emptyBatch = await reqJson(srv.baseUrl, 'POST', '/api/market/mailbox/claim-all', seller.token);
    assert.equal(emptyBatch.status, 200);
    assert.deepEqual(emptyBatch.body.claims, []);

    // Buyer's purchase_overflow mail remains unclaimed.
    const buyerAfter = await reqJson(srv.baseUrl, 'GET', '/api/market/my', buyer.token);
    assert.equal(buyerAfter.body.pendingClaimCount, 1);
  } finally {
    await srv.close();
  }
});

test('lazy expiration moves expired non-NPC active listings to item_return mailbox row', async () => {
  let clock = 1_750_000_000_000;
  const srv = await startTestServer({ now: () => clock, seedStarter: true, limiter: UNLIMITED_LIMITER });
  try {
    const seller = await registerPlayer(srv.baseUrl, 'ExpiradoSeller', 'exp1@planetdiscover.test');
    const buyer = await registerPlayer(srv.baseUrl, 'ExpiradoBuyer', 'exp2@planetdiscover.test');

    const created = await reqJson(srv.baseUrl, 'POST', '/api/market/listings', seller.token, {
      itemId: 'item_warp_fuel',
      itemName: 'Célula de Dobra',
      category: 'blueprints',
      quantity: 8,
      unitPriceSob: 60,
    });
    assert.equal(created.status, 201);
    const listingId = created.body.listing.id;

    // Partial buy leaves 5 units.
    clock += 1000;
    const buy = await reqJson(srv.baseUrl, 'POST', `/api/market/listings/${listingId}/buy`, buyer.token, {
      quantity: 3,
    });
    assert.equal(buy.status, 200);
    assert.equal(buy.body.listing.remainingQty, 5);

    // Advance exactly to player listing expiry timestamp.
    clock = created.body.listing.expiresAt;

    // Public browse triggers lazy expiration.
    const browse = await reqJson(srv.baseUrl, 'GET', '/api/market/listings?category=materials');
    assert.equal(browse.status, 200);
    assert.ok(browse.body.listings.every((l) => l.id !== listingId));

    const sellerMy = await reqJson(srv.baseUrl, 'GET', '/api/market/my', seller.token);
    const expiredListing = sellerMy.body.listings.find((l) => l.id === listingId);
    assert.equal(expiredListing.status, 'expired');

    const returnMail = sellerMy.body.mailbox.filter((m) => m.listingId === listingId && m.kind === 'item_return');
    assert.equal(returnMail.length, 1);
    assert.equal(returnMail[0].quantity, 5);
    assert.equal(returnMail[0].sobAmount, 0);
    assert.equal(returnMail[0].claimed, false);

    // Buying or cancelling after expiration fails with 409.
    const buyExpired = await reqJson(srv.baseUrl, 'POST', `/api/market/listings/${listingId}/buy`, buyer.token, {
      quantity: 1,
    });
    assert.equal(buyExpired.status, 409);
    assert.equal(buyExpired.body.code, 'listing_not_active');

    // Advancing past NPC expiry expires starter rows without creating NPC mailbox rows.
    clock += MARKET_DEFAULT_EXPIRY_MS * 4;
    const afterNpcExpiry = await reqJson(srv.baseUrl, 'GET', '/api/market/listings?category=all');
    assert.equal(afterNpcExpiry.status, 200);
    assert.equal(afterNpcExpiry.body.total, 0);
    const npcMailCount = srv.db
      .prepare('SELECT COUNT(*) AS cnt FROM market_mailbox WHERE account_id = ?')
      .get(NPC_MARKET_SELLER_ID).cnt;
    assert.equal(npcMailCount, 0);
  } finally {
    await srv.close();
  }
});

test('createMatchApp routes /api/market/* through Server/server.mjs and rate limits with 429 Retry-After', async () => {
  // Uses default createRateLimiter inside createGlobalMarketHttpHandler.
  const srv = await startTestServer({ seedStarter: true });
  try {
    const seller = await registerPlayer(srv.baseUrl, 'RateLimitUser', 'rl@planetdiscover.test');

    // Health endpoint remains unaffected.
    const health = await reqJson(srv.baseUrl, 'GET', '/api/health');
    assert.equal(health.status, 200);
    assert.equal(health.body.ok, true);

    // Public market listing route works end-to-end through createMatchApp.
    const listings = await reqJson(srv.baseUrl, 'GET', '/api/market/listings');
    assert.equal(listings.status, 200);
    assert.equal(listings.body.total, 26);

    // Unknown subroute returns 404 from market handler.
    const notFound = await reqJson(srv.baseUrl, 'GET', '/api/market/rota-desconhecida', seller.token);
    assert.equal(notFound.status, 404);
    assert.equal(notFound.body.code, 'not_found');

    // POST /api/market/listings enforces 15 requests/minute; the 16th returns 429 with Retry-After.
    for (let i = 0; i < 15; i++) {
      const r = await reqJson(srv.baseUrl, 'POST', '/api/market/listings', seller.token, {
        itemId: `ore_rl_${i}`,
        itemName: `Minério ${i}`,
        category: 'minerals',
        quantity: 1,
        unitPriceSob: 10 + i,
      });
      assert.equal(r.status, 201, `request ${i + 1} expected 201, got ${r.status}`);
    }

    const limited = await reqJson(srv.baseUrl, 'POST', '/api/market/listings', seller.token, {
      itemId: 'ore_rl_15',
      itemName: 'Minério 15',
      category: 'minerals',
      quantity: 1,
      unitPriceSob: 25,
    });
    assert.equal(limited.status, 429);
    assert.equal(limited.body.code, 'rate_limited');
    const retryAfter = Number(limited.headers.get('retry-after'));
    assert.ok(Number.isFinite(retryAfter) && retryAfter >= 1, `invalid Retry-After: ${limited.headers.get('retry-after')}`);
    assert.ok(Number.isFinite(limited.body.retryAfterSec) && limited.body.retryAfterSec >= 1);
  } finally {
    await srv.close();
  }
});

test('MARKET_EQUIP_SLOT_FILTERS and matchesSlotFilter handle all canonical groups and edge cases', () => {
  assert.deepEqual(
    [...MARKET_EQUIP_SLOT_FILTERS],
    ['all', 'weapons', 'shields', 'armor', 'accessories', 'jewelry'],
  );

  assert.equal(matchesSlotFilter('Weapon', 'all'), true);
  assert.equal(matchesSlotFilter('', 'all'), true);
  assert.equal(matchesSlotFilter('Weapon', 'weapons'), true);
  assert.equal(matchesSlotFilter('hiddenweapon', 'WEAPONS'), true);
  assert.equal(matchesSlotFilter('Shield', 'weapons'), false);
  assert.equal(matchesSlotFilter('Shield', 'shields'), true);
  assert.equal(matchesSlotFilter('Armor', 'armor'), true);
  for (const slot of ['Headpiece', 'Gloves', 'LegShinKnee', 'Feet', 'Forearm', 'Arm']) {
    assert.equal(matchesSlotFilter(slot, 'accessories'), true, `expected ${slot} in accessories`);
    assert.equal(matchesSlotFilter(slot, 'armor'), false, `did not expect ${slot} in armor`);
  }
  assert.equal(matchesSlotFilter('Ring', 'jewelry'), true);
  assert.equal(matchesSlotFilter('necklace', 'jewelry'), true);
  assert.equal(matchesSlotFilter('', 'weapons'), false);
  assert.equal(matchesSlotFilter('Weapon', 'unknown_group'), false);
});

test('additive migration from old PR #67 schema adds columns, tops up 12 equipment seeds + 2 sales, and stays idempotent', () => {
  const db = openAccountDatabase(':memory:');
  try {
    const fixedNow = 1_750_000_000_000;
    const oldExpiresAt = fixedNow + MARKET_DEFAULT_EXPIRY_MS * 4;

    // Exact PR #67 schema WITHOUT equip_slot, rarity_tier, required_level, meta_json.
    db.exec(`
      CREATE TABLE market_listings (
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
      CREATE INDEX idx_market_listings_browse ON market_listings(status, category, unit_price_sob);
      CREATE INDEX idx_market_listings_seller ON market_listings(seller_account_id, status);
      CREATE INDEX idx_market_listings_item ON market_listings(item_id, status);

      CREATE TABLE market_sales_history (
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
      CREATE INDEX idx_market_sales_item ON market_sales_history(item_id, sold_at);
      CREATE INDEX idx_market_sales_seller ON market_sales_history(seller_account_id, sold_at);
      CREATE INDEX idx_market_sales_buyer ON market_sales_history(buyer_account_id, sold_at);

      CREATE TABLE market_mailbox (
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
      CREATE INDEX idx_market_mailbox_account ON market_mailbox(account_id, claimed_at);
    `);

    const insOldListing = db.prepare(`
      INSERT INTO market_listings (
        id, seller_account_id, seller_name, item_id, item_name, category,
        quality, quantity, remaining_qty, unit_price_sob, status,
        expires_at, created_at, updated_at
      ) VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?, 'active', ?, ?, ?)
    `);
    const oldListings = [
      ['mkt_seed_01', 'pot_heal', 'Poção de Vida Inicial (T1)', 'potions', 0, 25, 38],
      ['mkt_seed_02', 'pot_mana', 'Poção de Mana Inicial (T1)', 'potions', 0, 20, 48],
      ['mkt_seed_03', 'pot_heal_t2', 'Poção de Vida Refinada (T2)', 'potions', 1, 12, 105],
      ['mkt_seed_04', 'ore_iron', 'Minério de Ferro', 'minerals', 0, 40, 36],
      ['mkt_seed_05', 'ore_crystal', 'Cristal Aether', 'minerals', 1, 18, 102],
      ['mkt_seed_06', 'ore_meteor', 'Fragmento Meteórico', 'minerals', 2, 8, 195],
      ['mkt_seed_07', 'res_metals', 'Metais', 'minerals', 0, 50, 52],
      ['mkt_seed_08', 'res_minerals', 'Minerais', 'minerals', 0, 45, 64],
      ['mkt_seed_09', 'res_organic', 'Matéria Orgânica', 'minerals', 0, 50, 46],
      ['mkt_seed_10', 'item_warp_fuel', 'Célula de Dobra', 'blueprints', 0, 16, 68],
      ['mkt_seed_11', 'food_travel_ration', 'Ração de Viagem Comum', 'food', 0, 30, 24],
      ['mkt_seed_12', 'gem_rubi_t1', 'Gema Rubi Bruta (T1)', 'gems', 0, 6, 135],
      ['mkt_seed_13', 'gem_safira_t1', 'Gema Safira Bruta (T1)', 'gems', 0, 6, 130],
      ['mkt_seed_14', 'gem_diamante_t1', 'Gema Diamante Bruta (T1)', 'gems', 0, 5, 140],
    ];
    for (let i = 0; i < oldListings.length; i++) {
      const [id, itemId, itemName, category, quality, qty, price] = oldListings[i];
      const ts = fixedNow - (14 - i) * 60_000;
      insOldListing.run(id, NPC_MARKET_SELLER_ID, NPC_MARKET_SELLER_NAME, itemId, itemName, category, quality, qty, qty, price, oldExpiresAt, ts, ts);
    }

    // Legacy player rows for a seeded equipment ID verify additive backfill across all 3 tables.
    insOldListing.run('mkt_legacy_p1', 'acc_legacy', 'Veterano', 'w1m_t2_sabre_foton', 'Sabre Legado', 'equipment', 1, 1, 1, 700, oldExpiresAt, fixedNow - 10_000, fixedNow - 10_000);

    const insOldSale = db.prepare(`
      INSERT INTO market_sales_history (
        id, listing_id, item_id, item_name, category, quality, quantity,
        unit_price_sob, total_sob, fee_sob, seller_account_id, seller_name,
        buyer_account_id, buyer_name, sold_at
      ) VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?)
    `);
    const oldSales = [
      ['mks_seed_01', 'mkt_seed_01', 'pot_heal', 'Poção de Vida Inicial (T1)', 'potions', 0, 5, 36],
      ['mks_seed_02', 'mkt_seed_04', 'ore_iron', 'Minério de Ferro', 'minerals', 0, 10, 34],
      ['mks_seed_03', 'mkt_seed_05', 'ore_crystal', 'Cristal Aether', 'minerals', 1, 4, 98],
      ['mks_seed_04', 'mkt_seed_12', 'gem_rubi_t1', 'Gema Rubi Bruta (T1)', 'gems', 0, 2, 132],
    ];
    for (const [id, listingId, itemId, itemName, category, quality, qty, price] of oldSales) {
      const total = qty * price;
      insOldSale.run(id, listingId, itemId, itemName, category, quality, qty, price, total, computeMarketFee(total), NPC_MARKET_SELLER_ID, NPC_MARKET_SELLER_NAME, 'npc_archive_buyer', 'Mercador de Órbita', fixedNow - 60_000);
    }
    insOldSale.run('mks_legacy_p1', 'mkt_legacy_p1', 'eq_t2_hv_colosso', 'Couraça Legada', 'equipment', 2, 1, 850, 850, computeMarketFee(850), 'acc_legacy', 'Veterano', 'acc_buyer', 'Explorador', fixedNow - 30_000);

    db.prepare(`
      INSERT INTO market_mailbox (
        id, account_id, kind, listing_id, item_id, item_name, category,
        quality, quantity, sob_amount, note, created_at, claimed_at
      ) VALUES ('mkm_legacy_p1', 'acc_legacy', 'item_return', 'mkt_legacy_p1', 'anl_t2_anel_foco_ciano', 'Anel Legado', 'equipment', 1, 1, 0, 'Retorno legado', ?, NULL)
    `).run(fixedNow - 20_000);

    // Run migration + top-up via createGlobalMarketStore.
    const store = createGlobalMarketStore(db, { now: () => fixedNow + 1000, seedStarter: true });

    // Verify all 4 columns were added cleanly on all 3 tables, new market tables exist, legacy indexes dropped, and all 21 canonical indexes created.
    const tables = new Set(
      db.prepare("SELECT name FROM sqlite_master WHERE type = 'table'").all().map((r) => r.name),
    );
    for (const table of ['market_listings', 'market_sales_history', 'market_mailbox']) {
      const cols = new Set(db.prepare(`PRAGMA table_info(${table})`).all().map((c) => c.name));
      for (const col of ['equip_slot', 'rarity_tier', 'required_level', 'meta_json']) {
        assert.ok(cols.has(col), `migration missing column ${table}.${col}`);
      }
    }
    for (const table of MARKET_SCHEMA_TABLES) {
      assert.ok(tables.has(table), `migration missing table ${table}`);
    }
    const indexes = new Set(
      db.prepare("SELECT name FROM sqlite_master WHERE type = 'index'").all().map((r) => r.name),
    );
    for (const idx of CANONICAL_INDEX_NAMES) {
      assert.ok(indexes.has(idx), `migration missing canonical index ${idx}`);
    }
    for (const legacyIdx of LEGACY_INDEX_NAMES) {
      assert.ok(!indexes.has(legacyIdx), `migration failed to drop legacy index ${legacyIdx}`);
    }

    // Original 14 + 12 equipment seeds + 1 legacy player row = 27 listings; 4 + 2 + 1 = 7 sales.
    assert.equal(db.prepare('SELECT COUNT(*) AS cnt FROM market_listings').get().cnt, 27);
    assert.equal(db.prepare("SELECT COUNT(*) AS cnt FROM market_listings WHERE id LIKE 'mkt_seed_%'").get().cnt, 26);
    assert.equal(db.prepare("SELECT COUNT(*) AS cnt FROM market_listings WHERE id LIKE 'mkt_seed_%' AND category = 'equipment'").get().cnt, 12);
    assert.equal(db.prepare('SELECT COUNT(*) AS cnt FROM market_sales_history').get().cnt, 7);
    assert.equal(db.prepare("SELECT COUNT(*) AS cnt FROM market_sales_history WHERE id LIKE 'mks_seed_%'").get().cnt, 6);

    // Original row data preserved untouched with safe defaults.
    const orig01 = db.prepare("SELECT * FROM market_listings WHERE id = 'mkt_seed_01'").get();
    assert.equal(orig01.item_id, 'pot_heal');
    assert.equal(orig01.quantity, 25);
    assert.equal(orig01.equip_slot, '');
    assert.equal(orig01.rarity_tier, 0);
    assert.equal(orig01.required_level, 0);
    assert.equal(orig01.meta_json, '{}');

    // Legacy player rows backfilled cleanly across all 3 tables.
    const legacyListing = db.prepare("SELECT * FROM market_listings WHERE id = 'mkt_legacy_p1'").get();
    assert.equal(legacyListing.equip_slot, 'Weapon');
    assert.equal(legacyListing.rarity_tier, 2);
    assert.equal(legacyListing.required_level, 15);
    assert.equal(legacyListing.meta_json, '{}');

    const legacySale = db.prepare("SELECT * FROM market_sales_history WHERE id = 'mks_legacy_p1'").get();
    assert.equal(legacySale.equip_slot, 'Armor');
    assert.equal(legacySale.rarity_tier, 2);
    assert.equal(legacySale.required_level, 15);
    assert.equal(legacySale.meta_json, '{}');

    const legacyMail = db.prepare("SELECT * FROM market_mailbox WHERE id = 'mkm_legacy_p1'").get();
    assert.equal(legacyMail.equip_slot, 'Ring');
    assert.equal(legacyMail.rarity_tier, 2);
    assert.equal(legacyMail.required_level, 15);
    assert.equal(legacyMail.meta_json, '{}');

    // Mark all equipment starter rows as sold, then re-run store init and seed helper to prove idempotency.
    db.prepare("UPDATE market_listings SET status = 'sold', remaining_qty = 0 WHERE id LIKE 'mkt_seed_%' AND category = 'equipment'").run();
    assert.equal(seedStarterMarketListingsIfEmpty(db, fixedNow + 5000), 0);
    createGlobalMarketStore(db, { now: () => fixedNow + 9000, seedStarter: true });
    assert.equal(db.prepare('SELECT COUNT(*) AS cnt FROM market_listings').get().cnt, 27);
    assert.equal(db.prepare('SELECT COUNT(*) AS cnt FROM market_sales_history').get().cnt, 7);

    // Public listListings sees the 14 original NPC listings + 1 legacy player weapon.
    const active = store.listListings({ category: 'all' });
    assert.equal(active.status, 200);
    assert.equal(active.body.total, 15);
    const activeWeapons = store.listListings({ category: 'equipment', slot: 'weapons' });
    assert.equal(activeWeapons.status, 200);
    assert.equal(activeWeapons.body.total, 1);
    assert.equal(activeWeapons.body.listings[0].id, 'mkt_legacy_p1');
  } finally {
    db.close();
  }
});

test('equipment metadata propagates through createListing, buyListing, cancelListing, expiry, and claimMailboxItem with metaJson sanitization', async () => {
  let clock = 1_750_000_000_000;
  const srv = await startTestServer({ now: () => clock, seedStarter: false, limiter: UNLIMITED_LIMITER });
  try {
    const seller = await registerPlayer(srv.baseUrl, 'ForjadorMeta', 'meta_s@planetdiscover.test');
    const buyer = await registerPlayer(srv.baseUrl, 'CompradorMeta', 'meta_b@planetdiscover.test');

    const richMetaObj = { enchant: 5, gems: ['gem_rubi_t1'], note: 'forja-especial' };
    const richMetaJson = JSON.stringify(richMetaObj);

    // 1) createListing -> buyListing (overflow mailbox) -> claimMailboxItem preserves all metadata fields.
    const created = await reqJson(srv.baseUrl, 'POST', '/api/market/listings', seller.token, {
      itemId: 'w1m_t2_sabre_foton',
      itemName: 'Sabre de Fótons Safira',
      category: 'equipment',
      quality: 2,
      quantity: 2,
      unitPriceSob: 750,
      equipSlot: 'weapon', // lowercase should canonicalize to 'Weapon'
      rarityTier: 2,
      requiredLevel: 15,
      metaJson: `  ${richMetaJson}  `,
    });
    assert.equal(created.status, 201);
    assert.equal(created.body.listing.equipSlot, 'Weapon');
    assert.equal(created.body.listing.rarityTier, 2);
    assert.equal(created.body.listing.requiredLevel, 15);
    assert.equal(created.body.listing.metaJson, richMetaJson);

    const listingId = created.body.listing.id;

    // Partial buy to buyer mailbox.
    clock += 1000;
    const bought = await reqJson(srv.baseUrl, 'POST', `/api/market/listings/${listingId}/buy`, buyer.token, {
      quantity: 1,
      deliverToMailboxOnly: true,
    });
    assert.equal(bought.status, 200);
    assert.equal(bought.body.sale.equipSlot, 'Weapon');
    assert.equal(bought.body.sale.rarityTier, 2);
    assert.equal(bought.body.sale.requiredLevel, 15);
    assert.equal(bought.body.sale.metaJson, richMetaJson);
    assert.equal(bought.body.listing.equipSlot, 'Weapon');
    assert.equal(bought.body.listing.metaJson, richMetaJson);

    // Buyer overflow mailbox row carries full metadata and claim returns it faithfully.
    const buyerMy = await reqJson(srv.baseUrl, 'GET', '/api/market/my', buyer.token);
    assert.equal(buyerMy.body.mailbox.length, 1);
    const buyerMail = buyerMy.body.mailbox[0];
    assert.equal(buyerMail.kind, 'purchase_overflow');
    assert.equal(buyerMail.equipSlot, 'Weapon');
    assert.equal(buyerMail.rarityTier, 2);
    assert.equal(buyerMail.requiredLevel, 15);
    assert.equal(buyerMail.metaJson, richMetaJson);

    const claimedBuyer = await reqJson(srv.baseUrl, 'POST', `/api/market/mailbox/${buyerMail.id}/claim`, buyer.token);
    assert.equal(claimedBuyer.status, 200);
    assert.equal(claimedBuyer.body.claim.equipSlot, 'Weapon');
    assert.equal(claimedBuyer.body.claim.rarityTier, 2);
    assert.equal(claimedBuyer.body.claim.requiredLevel, 15);
    assert.equal(claimedBuyer.body.claim.metaJson, richMetaJson);

    // Item stats recentSales also preserves metadata.
    const stats = await reqJson(srv.baseUrl, 'GET', '/api/market/item-stats/w1m_t2_sabre_foton');
    assert.equal(stats.status, 200);
    assert.equal(stats.body.recentSales.length, 1);
    assert.equal(stats.body.recentSales[0].equipSlot, 'Weapon');
    assert.equal(stats.body.recentSales[0].rarityTier, 2);
    assert.equal(stats.body.recentSales[0].requiredLevel, 15);
    assert.equal(stats.body.recentSales[0].metaJson, richMetaJson);

    // 2) cancelListing propagates metadata to item_return mailbox row and claimMailboxItem returns it.
    clock += 1000;
    const cancelled = await reqJson(srv.baseUrl, 'POST', `/api/market/listings/${listingId}/cancel`, seller.token);
    assert.equal(cancelled.status, 200);
    assert.equal(cancelled.body.mail.kind, 'item_return');
    assert.equal(cancelled.body.mail.equipSlot, 'Weapon');
    assert.equal(cancelled.body.mail.rarityTier, 2);
    assert.equal(cancelled.body.mail.requiredLevel, 15);
    assert.equal(cancelled.body.mail.metaJson, richMetaJson);

    const claimedReturn = await reqJson(srv.baseUrl, 'POST', `/api/market/mailbox/${cancelled.body.mail.id}/claim`, seller.token);
    assert.equal(claimedReturn.status, 200);
    assert.equal(claimedReturn.body.claim.equipSlot, 'Weapon');
    assert.equal(claimedReturn.body.claim.rarityTier, 2);
    assert.equal(claimedReturn.body.claim.requiredLevel, 15);
    assert.equal(claimedReturn.body.claim.metaJson, richMetaJson);

    // Seller proceeds mailbox row also retained full metadata.
    const sellerMy = await reqJson(srv.baseUrl, 'GET', '/api/market/my', seller.token);
    const proceeds = sellerMy.body.mailbox.find((m) => m.kind === 'proceeds' && m.listingId === listingId);
    assert.ok(proceeds);
    assert.equal(proceeds.equipSlot, 'Weapon');
    assert.equal(proceeds.rarityTier, 2);
    assert.equal(proceeds.requiredLevel, 15);
    assert.equal(proceeds.metaJson, richMetaJson);

    // 3) Lazy expiration propagates metadata into item_return mailbox row.
    const expCreated = await reqJson(srv.baseUrl, 'POST', '/api/market/listings', seller.token, {
      itemId: 'esc_t2_escudo_safira',
      itemName: 'Escudo Hexagonal Safira',
      category: 'equipment',
      quality: 1,
      quantity: 1,
      unitPriceSob: 600,
      equipSlot: 'Shield',
      rarityTier: 2,
      requiredLevel: 15,
      metaJson: { enchant: 3 }, // object payload accepted and serialized
    });
    assert.equal(expCreated.status, 201);
    assert.equal(expCreated.body.listing.metaJson, '{"enchant":3}');
    clock = expCreated.body.listing.expiresAt;
    const afterExp = await reqJson(srv.baseUrl, 'GET', '/api/market/my', seller.token);
    const expMail = afterExp.body.mailbox.find((m) => m.listingId === expCreated.body.listing.id && m.kind === 'item_return');
    assert.ok(expMail);
    assert.equal(expMail.equipSlot, 'Shield');
    assert.equal(expMail.rarityTier, 2);
    assert.equal(expMail.requiredLevel, 15);
    assert.equal(expMail.metaJson, '{"enchant":3}');

    // 4) Malformed, non-object, and oversized metaJson sanitize safely to '{}' and 'None' equipSlot maps to ''.
    const oversized = JSON.stringify({ pad: 'x'.repeat(2100) });
    const badMetaCases = [
      ['malformed', '{not-json'],
      ['array', '[1,2,3]'],
      ['string_primitive', '"hello"'],
      ['number_primitive', '42'],
      ['oversized', oversized],
    ];
    for (let i = 0; i < badMetaCases.length; i++) {
      const [label, metaJson] = badMetaCases[i];
      const r = await reqJson(srv.baseUrl, 'POST', '/api/market/listings', seller.token, {
        itemId: `eq_sanitize_${i}`,
        itemName: `Sanitize ${label}`,
        category: 'equipment',
        quantity: 1,
        unitPriceSob: 100,
        equipSlot: i === 0 ? 'None' : 'Armor',
        rarityTier: 1,
        requiredLevel: 10,
        metaJson,
      });
      assert.equal(r.status, 201, `expected 201 for metaJson case=${label}`);
      assert.equal(r.body.listing.metaJson, '{}', `expected '{}' sanitization for case=${label}`);
      if (i === 0) {
        assert.equal(r.body.listing.equipSlot, '');
      }
    }
  } finally {
    await srv.close();
  }
});

test('GET /api/market/listings: hasMore, totalActive, categoryCounts, itemAvgPrices, hotDealsCount, deals filter, and featured non-own preference', async () => {
  // 1) Empty DB contract and non-integer AVG rounding + zero featuredAvgPrice when no sales exist.
  const emptySrv = await startTestServer({ seedStarter: false, limiter: UNLIMITED_LIMITER });
  try {
    const alice = await registerPlayer(emptySrv.baseUrl, 'EmptyAlice', 'ealice@planetdiscover.test');
    const emptyRes = await reqJson(emptySrv.baseUrl, 'GET', '/api/market/listings?category=all');
    assert.equal(emptyRes.status, 200);
    assert.equal(emptyRes.body.total, 0);
    assert.equal(emptyRes.body.totalActive, 0);
    assert.equal(emptyRes.body.activeCount, 0);
    assert.equal(emptyRes.body.hasMore, false);
    assert.equal(emptyRes.body.hotDealsCount, 0);
    assert.equal(emptyRes.body.featured, null);
    assert.equal(emptyRes.body.featuredAvgPrice, 0);
    assert.deepEqual(emptyRes.body.itemAvgPrices, []);
    assert.equal(emptyRes.body.categoryCounts.length, 9);
    assert.deepEqual(
      emptyRes.body.categoryCounts.map((c) => c.category),
      ['all', ...MARKET_NON_ALL_CATEGORIES],
    );
    assert.ok(emptyRes.body.categoryCounts.every((c) => c.count === 0));

    const noHist = await reqJson(emptySrv.baseUrl, 'POST', '/api/market/listings', alice.token, {
      itemId: 'ore_no_hist',
      itemName: 'Minério Sem Histórico',
      category: 'minerals',
      quantity: 1,
      unitPriceSob: 100,
    });
    assert.equal(noHist.status, 201);

    const noHistRes = await reqJson(emptySrv.baseUrl, 'GET', '/api/market/listings');
    assert.equal(noHistRes.status, 200);
    assert.equal(noHistRes.body.featured.id, noHist.body.listing.id);
    assert.equal(noHistRes.body.featuredAvgPrice, 0);
    assert.deepEqual(noHistRes.body.itemAvgPrices, []);

    const insSale = emptySrv.db.prepare(`
      INSERT INTO market_sales_history (
        id, listing_id, item_id, item_name, category, quality, quantity,
        unit_price_sob, total_sob, fee_sob, seller_account_id, seller_name,
        buyer_account_id, buyer_name, sold_at, equip_slot, rarity_tier, required_level, meta_json
      ) VALUES (?, 'l_hist', 'ore_no_hist', 'Minério Sem Histórico', 'minerals', 0, 1, ?, ?, 0, 'npc_global_exchange', 'Consórcio Áurea', 'npc_archive_buyer', 'Mercador', ?, '', 0, 0, '{}')
    `);
    insSale.run('mks_round_1', 10, 10, Date.now() - 2000);
    insSale.run('mks_round_2', 11, 11, Date.now() - 1000);

    const roundedRes = await reqJson(emptySrv.baseUrl, 'GET', '/api/market/listings');
    assert.equal(roundedRes.status, 200);
    assert.equal(roundedRes.body.featuredAvgPrice, 11);
    assert.deepEqual(roundedRes.body.itemAvgPrices, [
      { itemId: 'ore_no_hist', avgPrice: 11, salesCount: 2 },
    ]);
  } finally {
    await emptySrv.close();
  }

  // 2) Seeded DB global summaries, pagination hasMore, hot deals filter, and featured non-own preference.
  let clock = Date.UTC(2026, 5, 1, 12, 0, 0);
  const srv = await startTestServer({ now: () => clock, seedStarter: true, limiter: UNLIMITED_LIMITER });
  try {
    const alice = await registerPlayer(srv.baseUrl, 'ResumoAlice', 'ralice@planetdiscover.test');
    const bob = await registerPlayer(srv.baseUrl, 'ResumoBob', 'rbob@planetdiscover.test');

    const baseRes = await reqJson(srv.baseUrl, 'GET', '/api/market/listings?category=all');
    assert.equal(baseRes.status, 200);
    assert.equal(baseRes.body.total, 26);
    assert.equal(baseRes.body.totalActive, baseRes.body.activeCount);
    assert.equal(baseRes.body.totalActive, 26);
    assert.equal(baseRes.body.hasMore, false);
    assert.equal(baseRes.body.hotDealsCount, 0);
    assert.equal(baseRes.body.categoryCounts.length, 9);
    const baseCatMap = new Map(baseRes.body.categoryCounts.map((c) => [c.category, c.count]));
    assert.deepEqual(Object.fromEntries(baseCatMap), {
      all: 26,
      equipment: 12,
      potions: 3,
      minerals: 6,
      gems: 3,
      food: 1,
      materials: 0,
      blueprints: 1,
      other: 0,
    });
    assert.deepEqual(baseRes.body.itemAvgPrices, [
      { itemId: 'eq_t2_hv_colosso', avgPrice: 840, salesCount: 1 },
      { itemId: 'gem_rubi_t1', avgPrice: 132, salesCount: 1 },
      { itemId: 'ore_crystal', avgPrice: 98, salesCount: 1 },
      { itemId: 'ore_iron', avgPrice: 34, salesCount: 1 },
      { itemId: 'pot_heal', avgPrice: 36, salesCount: 1 },
      { itemId: 'w1m_t2_sabre_foton', avgPrice: 675, salesCount: 1 },
    ]);

    // Alice adds 4 listings -> 30 total active, exactly 3 hot deals (<= 80% of rounded sales avg).
    clock += 1000;
    const ironHot = await reqJson(srv.baseUrl, 'POST', '/api/market/listings', alice.token, {
      itemId: 'ore_iron',
      itemName: 'Minério de Ferro Oferta',
      category: 'minerals',
      quantity: 1,
      unitPriceSob: 27, // 27 * 100 = 2700 <= 34 * 80 = 2720 (hot deal)
    });
    assert.equal(ironHot.status, 201);

    clock += 1000;
    const ironWarm = await reqJson(srv.baseUrl, 'POST', '/api/market/listings', alice.token, {
      itemId: 'ore_iron',
      itemName: 'Minério de Ferro Quase',
      category: 'minerals',
      quantity: 1,
      unitPriceSob: 28, // 28 * 100 = 2800 > 2720 (not hot deal)
    });
    assert.equal(ironWarm.status, 201);

    clock += 1000;
    const potHot = await reqJson(srv.baseUrl, 'POST', '/api/market/listings', alice.token, {
      itemId: 'pot_heal',
      itemName: 'Poção de Vida Promoção',
      category: 'potions',
      quantity: 1,
      unitPriceSob: 28, // 28 * 100 = 2800 <= 36 * 80 = 2880 (hot deal)
    });
    assert.equal(potHot.status, 201);

    clock += 1000;
    const aliceArmor = await reqJson(srv.baseUrl, 'POST', '/api/market/listings', alice.token, {
      itemId: 'eq_t2_hv_colosso',
      itemName: 'Couraça Colosso Oferta',
      category: 'equipment',
      equipSlot: 'Armor',
      rarityTier: 4,
      requiredLevel: 15,
      quality: 3,
      quantity: 1,
      unitPriceSob: 500, // 500 * 100 <= 840 * 80 (hot deal + top featured score)
    });
    assert.equal(aliceArmor.status, 201);

    // Pagination hasMore boundary checks.
    const page1 = await reqJson(srv.baseUrl, 'GET', '/api/market/listings?limit=10&offset=0');
    const pageLast = await reqJson(srv.baseUrl, 'GET', '/api/market/listings?limit=10&offset=20');
    const pageBeyond = await reqJson(srv.baseUrl, 'GET', '/api/market/listings?limit=10&offset=50');
    assert.equal(page1.body.listings.length, 10);
    assert.equal(page1.body.total, 30);
    assert.equal(page1.body.totalActive, 30);
    assert.equal(page1.body.activeCount, 30);
    assert.equal(page1.body.hasMore, true);
    assert.equal(pageLast.body.listings.length, 10);
    assert.equal(pageLast.body.hasMore, false);
    assert.equal(pageBeyond.body.listings.length, 0);
    assert.equal(pageBeyond.body.hasMore, false);

    // Filtered query still returns global totalActive, categoryCounts, hotDealsCount, featured & featured's itemAvgPrices entry.
    const foodOnly = await reqJson(srv.baseUrl, 'GET', '/api/market/listings?category=food&limit=1');
    assert.equal(foodOnly.status, 200);
    assert.equal(foodOnly.body.total, 1);
    assert.equal(foodOnly.body.totalActive, 30);
    assert.equal(foodOnly.body.hotDealsCount, 3);
    assert.equal(foodOnly.body.featured.id, aliceArmor.body.listing.id);
    assert.equal(foodOnly.body.featuredAvgPrice, 840);
    assert.ok(foodOnly.body.itemAvgPrices.some((p) => p.itemId === 'eq_t2_hv_colosso' && p.avgPrice === 840 && p.salesCount === 1));

    // Hot deal global filters: deals=hot, hotDealsOnly=true, hotDealsOnly=1.
    const expectedHotIds = new Set([
      ironHot.body.listing.id,
      potHot.body.listing.id,
      aliceArmor.body.listing.id,
    ]);
    for (const qs of ['deals=hot', 'hotDealsOnly=true', 'hotDealsOnly=1']) {
      const r = await reqJson(srv.baseUrl, 'GET', `/api/market/listings?${qs}`);
      assert.equal(r.status, 200, `${qs} status`);
      assert.equal(r.body.total, 3, `${qs} total`);
      assert.equal(r.body.totalActive, 30, `${qs} totalActive stays global`);
      assert.equal(r.body.activeCount, 30, `${qs} activeCount stays global`);
      assert.equal(r.body.hotDealsCount, 3, `${qs} hotDealsCount`);
      assert.deepEqual(new Set(r.body.listings.map((l) => l.id)), expectedHotIds, `${qs} ids`);
      const catMap = new Map(r.body.categoryCounts.map((c) => [c.category, c.count]));
      assert.equal(catMap.get('all'), 30);
      assert.equal(catMap.get('equipment'), 13);
      assert.equal(catMap.get('minerals'), 8);
      assert.equal(catMap.get('potions'), 4);
    }

    for (const qs of ['hotDealsOnly=false', 'hotDealsOnly=0']) {
      const r = await reqJson(srv.baseUrl, 'GET', `/api/market/listings?${qs}`);
      assert.equal(r.status, 200);
      assert.equal(r.body.total, 30, `${qs} should not filter`);
    }

    // Featured prefers non-own listing when authenticated, and stays public with missing/invalid Bearer.
    const unauth = await reqJson(srv.baseUrl, 'GET', '/api/market/listings');
    assert.equal(unauth.status, 200);
    assert.equal(unauth.body.featured.id, aliceArmor.body.listing.id);
    assert.equal(unauth.body.featuredAvgPrice, 840);

    const invalidBearer = await reqJson(srv.baseUrl, 'GET', '/api/market/listings', 'invalid_token_1234567890123456');
    assert.equal(invalidBearer.status, 200);
    assert.equal(invalidBearer.body.featured.id, aliceArmor.body.listing.id);
    assert.equal(invalidBearer.body.featuredAvgPrice, 840);

    const asBob = await reqJson(srv.baseUrl, 'GET', '/api/market/listings', bob.token);
    assert.equal(asBob.status, 200);
    assert.equal(asBob.body.featured.id, aliceArmor.body.listing.id);
    assert.equal(asBob.body.featuredAvgPrice, 840);

    const asAlice = await reqJson(srv.baseUrl, 'GET', '/api/market/listings', alice.token);
    assert.equal(asAlice.status, 200);
    assert.ok(asAlice.body.featured);
    assert.notEqual(asAlice.body.featured.sellerAccountId, alice.accountId);
    assert.equal(asAlice.body.featured.sellerAccountId, NPC_MARKET_SELLER_ID);
  } finally {
    await srv.close();
  }
});

test('merchant gamification helpers match exact parity (FNV-1a, UTC day key, daily selection, XP/volume cap, tier thresholds)', () => {
  assert.deepEqual(MERCHANT_RANK_THRESHOLDS, {
    bronze: 0,
    silver: 150,
    gold: 450,
    platinum: 1050,
    sovereign: 2200,
  });
  assert.deepEqual(
    MERCHANT_MISSION_POOL.map((m) => m.id),
    ['list_2', 'buy_1', 'buy_deal', 'sell_1', 'equip_trade', 'volume_500', 'list_3', 'trade_2'],
  );

  assert.equal(computeFnv1a32(''), 2166136261);
  assert.equal(computeFnv1a32('a'), 0xe40c292c);
  assert.equal(computeFnv1a32('foobar'), 0xbf9cf968);

  assert.equal(getUtcDayKey(Date.UTC(2026, 0, 1, 0, 0, 0)), '2026-01-01');
  assert.equal(getUtcDayKey(Date.UTC(2026, 11, 31, 23, 59, 59, 999)), '2026-12-31');

  const dayIds1 = selectDailyMissionIds('2026-06-01');
  const dayIds2 = selectDailyMissionIds('2026-06-01');
  assert.deepEqual(dayIds1, dayIds2);
  assert.equal(dayIds1.length, 3);
  assert.equal(new Set(dayIds1).size, 3);
  const poolSet = new Set(MERCHANT_MISSION_POOL.map((m) => m.id));
  assert.ok(dayIds1.every((id) => poolSet.has(id)));

  // Volume XP requires trades > 0 and caps at trades * 60.
  assert.equal(computeMerchantXp({ totalVolumeSob: 5000 }), 0);
  assert.equal(computeMerchantXp({ totalPurchases: 1, totalVolumeSob: 10000 }), 100); // 40 + cap(60)
  assert.equal(
    computeMerchantXp({
      totalListingsCreated: 2,
      totalPurchases: 1,
      totalSales: 1,
      totalDealsSniped: 1,
      totalVolumeSob: 500,
      bonusMissionXp: 45,
    }),
    205, // 30 + 40 + 55 + 25 + 10 + 45
  );

  assert.equal(computeMerchantTier(0), 'bronze');
  assert.equal(computeMerchantTier(149), 'bronze');
  assert.equal(computeMerchantTier(150), 'silver');
  assert.equal(computeMerchantTier(449), 'silver');
  assert.equal(computeMerchantTier(450), 'gold');
  assert.equal(computeMerchantTier(1049), 'gold');
  assert.equal(computeMerchantTier(1050), 'platinum');
  assert.equal(computeMerchantTier(2199), 'platinum');
  assert.equal(computeMerchantTier(2200), 'sovereign');
  assert.equal(computeMerchantTier(9999), 'sovereign');
});

test('authoritative merchant progress: listing/buy/sell/deal XP, UTC streak transitions, daily rollover, orphan seller, and zero double counting', async () => {
  let clock = Date.UTC(2026, 5, 1, 12, 0, 0); // 2026-06-01T12:00:00Z
  const srv = await startTestServer({ now: () => clock, seedStarter: false, limiter: UNLIMITED_LIMITER });
  try {
    const seller = await registerPlayer(srv.baseUrl, 'ProgressoSeller', 'pseller@planetdiscover.test');
    const buyer = await registerPlayer(srv.baseUrl, 'ProgressoBuyer', 'pbuyer@planetdiscover.test');

    const initialMy = await reqJson(srv.baseUrl, 'GET', '/api/market/my', seller.token);
    assert.equal(initialMy.status, 200);
    assert.deepEqual(initialMy.body.merchantProgress, {
      totalListingsCreated: 0,
      totalPurchases: 0,
      totalSales: 0,
      totalVolumeSob: 0,
      totalDealsSniped: 0,
      bonusMissionXp: 0,
      streakDays: 0,
      lastTradeDayKeyUtc: '',
      dailyDayKeyUtc: '2026-06-01',
      dailyMissionIds: selectDailyMissionIds('2026-06-01'),
      dailyMissionProgress: [0, 0, 0],
      dailyMissionClaimed: [false, false, false],
      unlockedBadges: [],
      serverUpdatedAtMs: 0,
      xp: 0,
      tier: 'bronze',
    });

    // Seed historical avg price = 100 for ore_deal (deal threshold <= 95%).
    srv.db.prepare(`
      INSERT INTO market_sales_history (
        id, listing_id, item_id, item_name, category, quality, quantity,
        unit_price_sob, total_sob, fee_sob, seller_account_id, seller_name,
        buyer_account_id, buyer_name, sold_at, equip_slot, rarity_tier, required_level, meta_json
      ) VALUES ('mks_ref_deal', 'mkt_ref', 'ore_deal', 'Minério Referência', 'minerals', 0, 1, 100, 100, 5, ?, ?, 'npc_archive_buyer', 'Mercador', ?, '', 0, 0, '{}')
    `).run(NPC_MARKET_SELLER_ID, NPC_MARKET_SELLER_NAME, clock - 60_000);

    // Day 1: listing #1 at 96 SOB (above 95% of avg 100 -> not a deal).
    const l1 = await reqJson(srv.baseUrl, 'POST', '/api/market/listings', seller.token, {
      itemId: 'ore_deal',
      itemName: 'Minério Referência',
      category: 'minerals',
      quantity: 1,
      unitPriceSob: 96,
    });
    assert.equal(l1.status, 201);

    let sMy = await reqJson(srv.baseUrl, 'GET', '/api/market/my', seller.token);
    assert.equal(sMy.body.merchantProgress.totalListingsCreated, 1);
    assert.equal(sMy.body.merchantProgress.xp, 15);
    assert.equal(sMy.body.merchantProgress.tier, 'bronze');

    // Re-inserting same event PK yields 0 changes and zero double counting.
    const dupListingInsert = srv.db.prepare(
      'INSERT OR IGNORE INTO market_merchant_counted_events (account_id, event_kind, event_id, created_at) VALUES (?, ?, ?, ?)',
    ).run(seller.accountId, 'listing', l1.body.listing.id, clock);
    assert.equal(dupListingInsert.changes, 0);
    assert.throws(() => {
      srv.db.prepare(
        'INSERT INTO market_merchant_counted_events (account_id, event_kind, event_id, created_at) VALUES (?, ?, ?, ?)',
      ).run(seller.accountId, 'listing', l1.body.listing.id, clock);
    });

    const b1 = await reqJson(srv.baseUrl, 'POST', `/api/market/listings/${l1.body.listing.id}/buy`, buyer.token, {
      quantity: 1,
    });
    assert.equal(b1.status, 200);

    sMy = await reqJson(srv.baseUrl, 'GET', '/api/market/my', seller.token);
    let bMy = await reqJson(srv.baseUrl, 'GET', '/api/market/my', buyer.token);
    assert.equal(bMy.body.merchantProgress.totalPurchases, 1);
    assert.equal(bMy.body.merchantProgress.totalDealsSniped, 0);
    assert.equal(bMy.body.merchantProgress.totalVolumeSob, 96);
    assert.equal(bMy.body.merchantProgress.streakDays, 1);
    assert.equal(bMy.body.merchantProgress.lastTradeDayKeyUtc, '2026-06-01');
    assert.equal(bMy.body.merchantProgress.xp, 41); // 40 + floor(96/50)
    assert.equal(sMy.body.merchantProgress.totalSales, 1);
    assert.equal(sMy.body.merchantProgress.totalVolumeSob, 96);
    assert.equal(sMy.body.merchantProgress.streakDays, 1);
    assert.equal(sMy.body.merchantProgress.lastTradeDayKeyUtc, '2026-06-01');
    assert.equal(sMy.body.merchantProgress.xp, 71); // 15 + 55 + 1

    // Same Day 1 (23:30Z): pre-insert avg is ROUND((100+96)/2) = 98; price 93 <= 98*0.95 (93.1) -> deal sniped!
    // (Post-insert avg would be ROUND((100+96+93)/3) = 96 where 93 > 91.2, proving pre-insert avg is used.)
    clock = Date.UTC(2026, 5, 1, 23, 30, 0);
    const l2 = await reqJson(srv.baseUrl, 'POST', '/api/market/listings', seller.token, {
      itemId: 'ore_deal',
      itemName: 'Minério Referência',
      category: 'minerals',
      quantity: 1,
      unitPriceSob: 93,
    });
    const b2 = await reqJson(srv.baseUrl, 'POST', `/api/market/listings/${l2.body.listing.id}/buy`, buyer.token, {
      quantity: 1,
    });
    assert.equal(b2.status, 200);

    sMy = await reqJson(srv.baseUrl, 'GET', '/api/market/my', seller.token);
    bMy = await reqJson(srv.baseUrl, 'GET', '/api/market/my', buyer.token);
    assert.equal(bMy.body.merchantProgress.totalPurchases, 2);
    assert.equal(bMy.body.merchantProgress.totalDealsSniped, 1);
    assert.equal(bMy.body.merchantProgress.totalVolumeSob, 189);
    assert.equal(bMy.body.merchantProgress.streakDays, 1); // same UTC day does not increment streak
    assert.equal(bMy.body.merchantProgress.xp, 108); // 80 + 25 + floor(189/50)
    assert.equal(sMy.body.merchantProgress.totalListingsCreated, 2);
    assert.equal(sMy.body.merchantProgress.totalSales, 2);
    assert.equal(sMy.body.merchantProgress.xp, 143); // 30 + 110 + 3

    // Day 2 (2026-06-02T00:10:00Z): daily missions roll over cleanly while lifetime counters persist.
    clock = Date.UTC(2026, 5, 2, 0, 10, 0);
    const rollover = await reqJson(srv.baseUrl, 'GET', '/api/market/my', buyer.token);
    assert.equal(rollover.body.merchantProgress.dailyDayKeyUtc, '2026-06-02');
    assert.deepEqual(rollover.body.merchantProgress.dailyMissionIds, selectDailyMissionIds('2026-06-02'));
    assert.deepEqual(rollover.body.merchantProgress.dailyMissionProgress, [0, 0, 0]);
    assert.deepEqual(rollover.body.merchantProgress.dailyMissionClaimed, [false, false, false]);
    assert.equal(rollover.body.merchantProgress.totalPurchases, 2);

    const l3 = await reqJson(srv.baseUrl, 'POST', '/api/market/listings', seller.token, {
      itemId: 'ore_iron',
      itemName: 'Minério de Ferro',
      category: 'minerals',
      quantity: 1,
      unitPriceSob: 100,
    });
    const b3 = await reqJson(srv.baseUrl, 'POST', `/api/market/listings/${l3.body.listing.id}/buy`, buyer.token, {
      quantity: 1,
    });
    assert.equal(b3.status, 200);

    sMy = await reqJson(srv.baseUrl, 'GET', '/api/market/my', seller.token);
    bMy = await reqJson(srv.baseUrl, 'GET', '/api/market/my', buyer.token);
    assert.equal(bMy.body.merchantProgress.streakDays, 2);
    assert.equal(bMy.body.merchantProgress.lastTradeDayKeyUtc, '2026-06-02');
    assert.equal(bMy.body.merchantProgress.xp, 150); // 120 + 25 + floor(289/50)
    assert.equal(bMy.body.merchantProgress.tier, 'silver');
    assert.equal(sMy.body.merchantProgress.streakDays, 2);
    assert.equal(sMy.body.merchantProgress.lastTradeDayKeyUtc, '2026-06-02');
    assert.equal(sMy.body.merchantProgress.xp, 215); // 45 + 165 + 5
    assert.equal(sMy.body.merchantProgress.tier, 'silver');

    // Day 4 (2-day gap): streak resets to 1.
    clock = Date.UTC(2026, 5, 4, 10, 0, 0);
    const l4 = await reqJson(srv.baseUrl, 'POST', '/api/market/listings', seller.token, {
      itemId: 'ore_iron',
      itemName: 'Minério de Ferro',
      category: 'minerals',
      quantity: 1,
      unitPriceSob: 50,
    });
    const b4 = await reqJson(srv.baseUrl, 'POST', `/api/market/listings/${l4.body.listing.id}/buy`, buyer.token, {
      quantity: 1,
    });
    assert.equal(b4.status, 200);

    sMy = await reqJson(srv.baseUrl, 'GET', '/api/market/my', seller.token);
    bMy = await reqJson(srv.baseUrl, 'GET', '/api/market/my', buyer.token);
    assert.equal(bMy.body.merchantProgress.streakDays, 1);
    assert.equal(bMy.body.merchantProgress.lastTradeDayKeyUtc, '2026-06-04');
    assert.equal(bMy.body.merchantProgress.totalDealsSniped, 2); // 50 <= 95% of ore_iron prior avg (100)
    assert.equal(bMy.body.merchantProgress.xp, 216); // 160 + 50 + floor(339/50)
    assert.equal(sMy.body.merchantProgress.streakDays, 1);
    assert.equal(sMy.body.merchantProgress.lastTradeDayKeyUtc, '2026-06-04');
    assert.equal(sMy.body.merchantProgress.xp, 286); // 60 + 220 + 6

    const sellerEvents = srv.db.prepare(
      'SELECT event_kind, COUNT(*) AS cnt FROM market_merchant_counted_events WHERE account_id = ? GROUP BY event_kind',
    ).all(seller.accountId);
    assert.deepEqual(
      Object.fromEntries(sellerEvents.map((r) => [r.event_kind, r.cnt])),
      { listing: 4, sale: 4 },
    );
    const buyerEvents = srv.db.prepare(
      'SELECT event_kind, COUNT(*) AS cnt FROM market_merchant_counted_events WHERE account_id = ? GROUP BY event_kind',
    ).all(buyer.accountId);
    assert.deepEqual(
      Object.fromEntries(buyerEvents.map((r) => [r.event_kind, r.cnt])),
      { purchase: 4 },
    );

    const dupPurchaseInsert = srv.db.prepare(
      'INSERT OR IGNORE INTO market_merchant_counted_events (account_id, event_kind, event_id, created_at) VALUES (?, ?, ?, ?)',
    ).run(buyer.accountId, 'purchase', b1.body.sale.id, clock);
    assert.equal(dupPurchaseInsert.changes, 0);

    // NPC and orphan-seller listings can be bought without FK errors or ghost progress rows.
    const insDirect = srv.db.prepare(`
      INSERT INTO market_listings (
        id, seller_account_id, seller_name, item_id, item_name, category,
        quality, quantity, remaining_qty, unit_price_sob, status,
        expires_at, created_at, updated_at, equip_slot, rarity_tier, required_level, meta_json
      ) VALUES (?, ?, ?, 'ore_iron', 'Minério Direto', 'minerals', 0, 1, 1, 30, 'active', ?, ?, ?, '', 0, 0, '{}')
    `);
    insDirect.run('mkt_npc_direct', NPC_MARKET_SELLER_ID, NPC_MARKET_SELLER_NAME, clock + 60_000, clock, clock);
    insDirect.run('mkt_orphan_direct', 'acc_orphan_deleted', 'Fantasma', clock + 60_000, clock, clock);

    assert.equal((await reqJson(srv.baseUrl, 'POST', '/api/market/listings/mkt_npc_direct/buy', buyer.token, { quantity: 1 })).status, 200);
    assert.equal((await reqJson(srv.baseUrl, 'POST', '/api/market/listings/mkt_orphan_direct/buy', buyer.token, { quantity: 1 })).status, 200);
    assert.equal(srv.db.prepare('SELECT COUNT(*) AS cnt FROM market_merchant_progress WHERE account_id IN (?, ?)').get(NPC_MARKET_SELLER_ID, 'acc_orphan_deleted').cnt, 0);
  } finally {
    await srv.close();
  }
});

test('POST /api/market/missions/:id/claim: auth, validation, completion, cosmetic-only reward, duplicate/tamper 409', async () => {
  let clock = findUtcDayMsWithMission('buy_1');
  const dayKey = getUtcDayKey(clock);
  const srv = await startTestServer({ now: () => clock, seedStarter: true, limiter: UNLIMITED_LIMITER });
  try {
    // Unauthenticated returns 401.
    const noAuth = await reqJson(srv.baseUrl, 'POST', '/api/market/missions/buy_1/claim');
    assert.equal(noAuth.status, 401);
    assert.equal(noAuth.body.code, 'invalid_session');

    const player = await registerPlayer(srv.baseUrl, 'MissaoMercador', 'mission@planetdiscover.test');
    const before = await reqJson(srv.baseUrl, 'GET', '/api/market/my', player.token);
    const activeIds = before.body.merchantProgress.dailyMissionIds;
    const buyIdx = activeIds.indexOf('buy_1');
    assert.ok(buyIdx >= 0, 'expected buy_1 to be active today');

    // Unknown and inactive missions return 400 invalid_mission.
    const unknown = await reqJson(srv.baseUrl, 'POST', '/api/market/missions/missao_inexistente/claim', player.token);
    assert.equal(unknown.status, 400);
    assert.equal(unknown.body.code, 'invalid_mission');

    const inactiveId = MERCHANT_MISSION_POOL.find((m) => !activeIds.includes(m.id)).id;
    const inactive = await reqJson(srv.baseUrl, 'POST', `/api/market/missions/${inactiveId}/claim`, player.token);
    assert.equal(inactive.status, 400);
    assert.equal(inactive.body.code, 'invalid_mission');

    // Active but incomplete mission returns 400 mission_not_completed.
    const incomplete = await reqJson(srv.baseUrl, 'POST', '/api/market/missions/buy_1/claim', player.token);
    assert.equal(incomplete.status, 400);
    assert.equal(incomplete.body.code, 'mission_not_completed');

    // Complete buy_1 genuinely via NPC starter purchase.
    const buy = await reqJson(srv.baseUrl, 'POST', '/api/market/listings/mkt_seed_01/buy', player.token, { quantity: 1 });
    assert.equal(buy.status, 200);

    const ready = await reqJson(srv.baseUrl, 'GET', '/api/market/my', player.token);
    assert.equal(ready.body.merchantProgress.dailyMissionProgress[buyIdx], 1);
    assert.equal(ready.body.merchantProgress.dailyMissionClaimed[buyIdx], false);
    const xpBeforeClaim = ready.body.merchantProgress.xp;
    assert.equal(xpBeforeClaim, 40);

    // Valid claim awards XP + badge only, with zero currency/mailbox payout.
    const claim = await reqJson(srv.baseUrl, 'POST', '/api/market/missions/buy_1/claim', player.token);
    assert.equal(claim.status, 200);
    assert.equal(claim.body.ok, true);
    assert.equal(claim.body.missionId, 'buy_1');
    assert.equal(claim.body.rewardXp, 40);
    assert.equal(claim.body.sobAwarded, undefined);
    assert.equal(claim.body.sobAmount, undefined);
    assert.equal(claim.body.totalSob, undefined);
    assert.equal(claim.body.merchantProgress.dailyMissionClaimed[buyIdx], true);
    assert.equal(claim.body.merchantProgress.bonusMissionXp, 40);
    assert.ok(claim.body.merchantProgress.unlockedBadges.includes('badge_market_buy_1'));
    assert.equal(claim.body.merchantProgress.xp, xpBeforeClaim + 40);
    assert.equal(srv.db.prepare('SELECT COUNT(*) AS cnt FROM market_mailbox WHERE account_id = ?').get(player.accountId).cnt, 0);
    const hasWalletTable = !!srv.db.prepare("SELECT 1 FROM sqlite_master WHERE type = 'table' AND name = 'conquest_wallet_ledger'").get();
    if (hasWalletTable) {
      assert.equal(srv.db.prepare('SELECT COUNT(*) AS cnt FROM conquest_wallet_ledger WHERE account_id = ?').get(player.accountId).cnt, 0);
    }

    // Duplicate claim returns 409 already_claimed.
    const dup = await reqJson(srv.baseUrl, 'POST', '/api/market/missions/buy_1/claim', player.token);
    assert.equal(dup.status, 409);
    assert.equal(dup.body.code, 'already_claimed');

    // Tampering daily_missions_json back to claimed:false still yields 409 via counted_events PK.
    const tamperedRow = srv.db.prepare('SELECT daily_missions_json FROM market_merchant_progress WHERE account_id = ?').get(player.accountId);
    const tamperedMissions = JSON.parse(tamperedRow.daily_missions_json).map((m) => (m.id === 'buy_1' ? { ...m, claimed: false } : m));
    srv.db.prepare('UPDATE market_merchant_progress SET daily_missions_json = ? WHERE account_id = ?').run(JSON.stringify(tamperedMissions), player.accountId);

    const tamperRetry = await reqJson(srv.baseUrl, 'POST', '/api/market/missions/buy_1/claim', player.token);
    assert.equal(tamperRetry.status, 409);
    assert.equal(tamperRetry.body.code, 'already_claimed');
    assert.equal(
      srv.db.prepare('SELECT COUNT(*) AS cnt FROM market_merchant_counted_events WHERE account_id = ? AND event_kind = ? AND event_id = ?')
        .get(player.accountId, 'mission_claim', `${dayKey}:buy_1`).cnt,
      1,
    );

    // Next UTC day resets daily mission state while preserving bonusMissionXp and unlockedBadges.
    clock += 86_400_000;
    const nextDay = await reqJson(srv.baseUrl, 'GET', '/api/market/my', player.token);
    assert.equal(nextDay.body.merchantProgress.dailyDayKeyUtc, getUtcDayKey(clock));
    assert.deepEqual(nextDay.body.merchantProgress.dailyMissionClaimed, [false, false, false]);
    assert.equal(nextDay.body.merchantProgress.bonusMissionXp, 40);
    assert.ok(nextDay.body.merchantProgress.unlockedBadges.includes('badge_market_buy_1'));
  } finally {
    await srv.close();
  }
});

test('account_store.deleteAccount purges all 4 market tables cleanly (21 total)', async () => {
  const clock = findUtcDayMsWithMission('buy_1');
  const srv = await startTestServer({ now: () => clock, seedStarter: true, limiter: UNLIMITED_LIMITER });
  try {
    const victim = await registerPlayer(srv.baseUrl, 'ExcluirMercador', 'victim@planetdiscover.test');
    const survivor = await registerPlayer(srv.baseUrl, 'ManterMercador', 'survivor@planetdiscover.test');

    // Register wishlists before listing so each player receives a wishlist_match notification.
    for (const p of [victim, survivor]) {
      const wish = await reqJson(srv.baseUrl, 'POST', '/api/market/wishlist', p.token, {
        itemId: 'ore_iron',
        itemName: 'Minério de Ferro',
        targetMaxPriceSob: 100,
      });
      assert.equal(wish.status, 200);
    }

    for (const p of [victim, survivor]) {
      const listed = await reqJson(srv.baseUrl, 'POST', '/api/market/listings', p.token, {
        itemId: 'ore_iron',
        itemName: 'Minério de Ferro',
        category: 'minerals',
        quantity: 1,
        unitPriceSob: 50,
      });
      assert.equal(listed.status, 201);
      const bought = await reqJson(srv.baseUrl, 'POST', '/api/market/listings/mkt_seed_01/buy', p.token, { quantity: 1 });
      assert.equal(bought.status, 200);
      const claimed = await reqJson(srv.baseUrl, 'POST', '/api/market/missions/buy_1/claim', p.token);
      assert.equal(claimed.status, 200);
    }

    assert.equal(srv.db.prepare('SELECT COUNT(*) AS cnt FROM market_merchant_progress WHERE account_id = ?').get(victim.accountId).cnt, 1);
    assert.equal(srv.db.prepare('SELECT COUNT(*) AS cnt FROM market_merchant_counted_events WHERE account_id = ?').get(victim.accountId).cnt, 3);
    assert.equal(srv.db.prepare('SELECT COUNT(*) AS cnt FROM market_wishlist WHERE account_id = ?').get(victim.accountId).cnt, 1);
    assert.equal(srv.db.prepare('SELECT COUNT(*) AS cnt FROM market_notifications WHERE account_id = ?').get(victim.accountId).cnt, 1);

    const del = await reqJson(srv.baseUrl, 'DELETE', '/api/account', victim.token, {
      password: 'StrongPassword123!',
    });
    assert.equal(del.status, 200);
    assert.equal(del.body.ok, true);
    assert.equal(del.body.deleted, true);
    assert.equal(del.body.purgedMarketTables, 4);
    assert.equal(del.body.purgedCampaignTables, 14);
    assert.equal(del.body.purgedAuxTables, 3);
    assert.equal(del.body.purgedTotalTables, 21);

    assert.equal(srv.db.prepare('SELECT COUNT(*) AS cnt FROM market_merchant_progress WHERE account_id = ?').get(victim.accountId).cnt, 0);
    assert.equal(srv.db.prepare('SELECT COUNT(*) AS cnt FROM market_merchant_counted_events WHERE account_id = ?').get(victim.accountId).cnt, 0);
    assert.equal(srv.db.prepare('SELECT COUNT(*) AS cnt FROM market_wishlist WHERE account_id = ?').get(victim.accountId).cnt, 0);
    assert.equal(srv.db.prepare('SELECT COUNT(*) AS cnt FROM market_notifications WHERE account_id = ?').get(victim.accountId).cnt, 0);

    // Survivor market rows remain untouched.
    assert.equal(srv.db.prepare('SELECT COUNT(*) AS cnt FROM market_merchant_progress WHERE account_id = ?').get(survivor.accountId).cnt, 1);
    assert.equal(srv.db.prepare('SELECT COUNT(*) AS cnt FROM market_merchant_counted_events WHERE account_id = ?').get(survivor.accountId).cnt, 3);
    assert.equal(srv.db.prepare('SELECT COUNT(*) AS cnt FROM market_wishlist WHERE account_id = ?').get(survivor.accountId).cnt, 1);
    assert.equal(srv.db.prepare('SELECT COUNT(*) AS cnt FROM market_notifications WHERE account_id = ?').get(survivor.accountId).cnt, 1);
  } finally {
    await srv.close();
  }
});

function openSseClient(baseUrl, path, { token = null, lastEventId = null } = {}) {
  const url = new URL(baseUrl + path);
  const headers = { Accept: 'text/event-stream' };
  if (token) headers.Authorization = `Bearer ${token}`;
  if (lastEventId !== null && lastEventId !== undefined) {
    headers['Last-Event-ID'] = String(lastEventId);
  }

  let req = null;
  let res = null;
  let buffer = '';
  const events = [];
  const waiters = [];
  let connectedResolve;
  let connectedSettled = false;

  const settleConnected = () => {
    if (connectedSettled) return;
    connectedSettled = true;
    connectedResolve();
  };
  const connected = new Promise((resolve) => {
    connectedResolve = resolve;
  });

  const parseBuffer = () => {
    let idx;
    while ((idx = buffer.indexOf('\n\n')) !== -1) {
      const rawBlock = buffer.slice(0, idx);
      buffer = buffer.slice(idx + 2);
      const lines = rawBlock.split('\n');
      let eventId = null;
      let event = null;
      const dataLines = [];
      let sawComment = false;
      for (const line of lines) {
        if (line.startsWith(':')) {
          sawComment = true;
          continue;
        }
        if (line.startsWith('id:')) eventId = Number(line.slice(3).trim());
        else if (line.startsWith('event:')) event = line.slice(6).trim();
        else if (line.startsWith('data:')) dataLines.push(line.slice(5).trim());
      }
      if (sawComment) settleConnected();
      if (event && dataLines.length > 0) {
        events.push({
          eventId,
          event,
          data: JSON.parse(dataLines.join('\n')),
        });
        const pending = waiters.splice(0, waiters.length);
        for (const w of pending) w.check();
      }
    }
  };

  const opened = new Promise((resolve, reject) => {
    req = http.request(
      {
        hostname: url.hostname,
        port: url.port,
        path: url.pathname + url.search,
        method: 'GET',
        headers,
        agent: false,
      },
      (response) => {
        res = response;
        if (response.statusCode !== 200) {
          const chunks = [];
          response.on('data', (c) => chunks.push(c));
          response.on('end', () => {
            const raw = Buffer.concat(chunks).toString('utf8');
            let body = raw;
            try {
              body = JSON.parse(raw);
            } catch {
              // keep raw body text if not JSON
            }
            settleConnected();
            resolve({ status: response.statusCode, headers: response.headers, body });
          });
          return;
        }
        response.setEncoding('utf8');
        response.on('data', (chunk) => {
          buffer += chunk;
          parseBuffer();
        });
        response.on('end', () => settleConnected());
        resolve({ status: response.statusCode, headers: response.headers, body: null });
      },
    );
    req.on('error', (err) => {
      settleConnected();
      reject(err);
    });
    req.end();
  });

  const waitForEventCount = (targetCount, timeoutMs = 3000) => {
    if (events.length >= targetCount) return Promise.resolve(events.slice(0, targetCount));
    return new Promise((resolve, reject) => {
      const timer = setTimeout(() => {
        const idx = waiters.indexOf(entry);
        if (idx >= 0) waiters.splice(idx, 1);
        reject(new Error(`Timed out waiting for ${targetCount} SSE events (got ${events.length})`));
      }, timeoutMs);
      if (typeof timer.unref === 'function') timer.unref();
      const entry = {
        check() {
          if (events.length >= targetCount) {
            clearTimeout(timer);
            resolve(events.slice(0, targetCount));
          } else {
            waiters.push(entry);
          }
        },
      };
      waiters.push(entry);
    });
  };

  const close = () => new Promise((resolve) => {
    if (!req && !res) {
      resolve();
      return;
    }
    let done = false;
    const finish = () => {
      if (done) return;
      done = true;
      resolve();
    };
    const fallback = setTimeout(finish, 200);
    if (typeof fallback.unref === 'function') fallback.unref();
    res?.once?.('close', () => { clearTimeout(fallback); finish(); });
    req?.once?.('close', () => { clearTimeout(fallback); finish(); });
    try { res?.destroy(); } catch { /* ignore */ }
    try { req?.destroy(); } catch { /* ignore */ }
  });

  return { opened, connected, events, waitForEventCount, close };
}

test('auctions: create validation, cap 20, list/filter with LIKE escaping', async () => {
  let clock = Date.UTC(2026, 5, 10, 12, 0, 0);
  const realGemRules = createGemRules(loadGemCatalog());
  const srv = await startTestServer({
    now: () => clock,
    seedStarter: false,
    gemRules: realGemRules,
    limiter: UNLIMITED_LIMITER,
  });
  try {
    const seller = await registerPlayer(srv.baseUrl, 'LeiloeiroUm', 'auc_s1@planetdiscover.test');

    // Auth required.
    const noAuth = await reqJson(srv.baseUrl, 'POST', '/api/market/auctions', null, {
      itemId: 'ore_iron',
      category: 'minerals',
      quantity: 1,
      startingBidSob: 100,
    });
    assert.equal(noAuth.status, 401);
    assert.equal(noAuth.body.code, 'invalid_session');

    // Protected items rejected.
    for (const itemId of ['eq_backpack_t1', 'eq_escudo_do_destino', 'pet_pug', 'crystal_test_01']) {
      const r = await reqJson(srv.baseUrl, 'POST', '/api/market/auctions', seller.token, {
        itemId,
        category: 'other',
        quantity: 1,
        startingBidSob: 100,
      });
      assert.equal(r.status, 422, `expected 422 for protected item ${itemId}`);
      assert.equal(r.body.code, 'item_protected');
    }

    // Invalid durationHours rejected.
    for (const durationHours of [0, -1, AUCTION_MIN_DURATION_HOURS - 1, AUCTION_MAX_DURATION_HOURS + 1, 1.5, 'abc']) {
      const r = await reqJson(srv.baseUrl, 'POST', '/api/market/auctions', seller.token, {
        itemId: 'ore_iron',
        category: 'minerals',
        quantity: 1,
        startingBidSob: 100,
        durationHours,
      });
      assert.equal(r.status, 400, `expected 400 for durationHours=${String(durationHours)}`);
      assert.equal(r.body.code, 'invalid_duration');
    }

    // Buyout below startingBidSob rejected; invalid category/status on GET rejected.
    const badBuyout = await reqJson(srv.baseUrl, 'POST', '/api/market/auctions', seller.token, {
      itemId: 'ore_iron',
      category: 'minerals',
      quantity: 1,
      startingBidSob: 200,
      buyoutPriceSob: 150,
    });
    assert.equal(badBuyout.status, 400);
    assert.equal(badBuyout.body.code, 'invalid_price');

    const badCat = await reqJson(srv.baseUrl, 'GET', '/api/market/auctions?category=ships');
    assert.equal(badCat.status, 400);
    assert.equal(badCat.body.code, 'invalid_category');

    const badStatus = await reqJson(srv.baseUrl, 'GET', '/api/market/auctions?status=paused');
    assert.equal(badStatus.status, 400);
    assert.equal(badStatus.body.code, 'invalid_status');

    // Create 20 active auctions (including LIKE special characters and categories), then #21 hits cap.
    assert.equal(MARKET_MAX_ACTIVE_AUCTIONS_PER_ACCOUNT, 20);
    const createdIds = [];
    for (let i = 0; i < MARKET_MAX_ACTIVE_AUCTIONS_PER_ACCOUNT; i++) {
      const itemName = i === 0
        ? 'Lote a%b Especial'
        : i === 1
          ? 'Lote a_b Raro'
          : i === 2
            ? 'Lote axb Comum'
            : `Item Leilao ${i}`;
      const r = await reqJson(srv.baseUrl, 'POST', '/api/market/auctions', seller.token, {
        itemId: `ore_auc_${i}`,
        itemName,
        category: i % 2 === 0 ? 'minerals' : 'equipment',
        quantity: 1 + (i % 3),
        startingBidSob: 100 + i * 10,
        minIncrementSob: 10,
        buyoutPriceSob: i === 0 ? 0 : 500 + i * 10,
        durationHours: i === 0 ? 2 : 12,
      });
      assert.equal(r.status, 201, `auction #${i + 1} failed: ${JSON.stringify(r.body)}`);
      assert.equal(r.body.auction.status, 'active');
      assert.equal(r.body.auction.bidCount, 0);
      assert.equal(r.body.auction.minNextBidSob, 100 + i * 10);
      createdIds.push(r.body.auction.id);
    }

    const overCap = await reqJson(srv.baseUrl, 'POST', '/api/market/auctions', seller.token, {
      itemId: 'ore_auc_overflow',
      itemName: 'Excedente',
      category: 'minerals',
      quantity: 1,
      startingBidSob: 100,
      durationHours: 6,
    });
    assert.equal(overCap.status, 409);
    assert.equal(overCap.body.code, 'auction_limit_reached');

    // Public list/filter/LIKE escaping/pagination checks.
    const allRes = await reqJson(srv.baseUrl, 'GET', '/api/market/auctions?category=all&status=active');
    assert.equal(allRes.status, 200);
    assert.equal(allRes.body.total, 20);
    assert.equal(allRes.body.activeCount, 20);
    assert.equal(allRes.body.auctions[0].id, createdIds[0]); // earliest endsAt first

    const equipRes = await reqJson(srv.baseUrl, 'GET', '/api/market/auctions?category=equipment&limit=5&offset=0');
    assert.equal(equipRes.status, 200);
    assert.equal(equipRes.body.total, 10);
    assert.equal(equipRes.body.auctions.length, 5);
    assert.ok(equipRes.body.auctions.every((a) => a.category === 'equipment'));

    const qPct = await reqJson(srv.baseUrl, 'GET', '/api/market/auctions?q=' + encodeURIComponent('a%b'));
    assert.equal(qPct.status, 200);
    assert.equal(qPct.body.total, 1);
    assert.equal(qPct.body.auctions[0].id, createdIds[0]);

    const qUnd = await reqJson(srv.baseUrl, 'GET', '/api/market/auctions?search=' + encodeURIComponent('a_b'));
    assert.equal(qUnd.status, 200);
    assert.equal(qUnd.body.total, 1);
    assert.equal(qUnd.body.auctions[0].id, createdIds[1]);
  } finally {
    await srv.close();
  }
});

test('auctions: bidding, own_auction, bid_too_low, outbid refund, soft-close +120s, and cancel guards', async () => {
  let clock = Date.UTC(2026, 5, 11, 12, 0, 0);
  const srv = await startTestServer({ now: () => clock, seedStarter: false, limiter: UNLIMITED_LIMITER });
  try {
    const seller = await registerPlayer(srv.baseUrl, 'VendedorLeilao', 'vs_auc@planetdiscover.test');
    const bidder1 = await registerPlayer(srv.baseUrl, 'LicitanteUm', 'b1_auc@planetdiscover.test');
    const bidder2 = await registerPlayer(srv.baseUrl, 'LicitanteDois', 'b2_auc@planetdiscover.test');

    const created = await reqJson(srv.baseUrl, 'POST', '/api/market/auctions', seller.token, {
      itemId: 'w1m_t2_sabre_foton',
      itemName: 'Sabre de Fótons',
      category: 'equipment',
      equipSlot: 'Weapon',
      rarityTier: 2,
      requiredLevel: 15,
      quantity: 1,
      startingBidSob: 200,
      minIncrementSob: 25,
      buyoutPriceSob: 1000,
      durationHours: 1,
      metaJson: { enchant: 4 },
    });
    assert.equal(created.status, 201);
    const auctionId = created.body.auction.id;
    const originalEndsAt = created.body.auction.endsAt;

    // Missing auction & own_auction.
    const missing = await reqJson(srv.baseUrl, 'POST', '/api/market/auctions/auc_missing/bid', bidder1.token, {
      amountSob: 250,
    });
    assert.equal(missing.status, 404);
    assert.equal(missing.body.code, 'auction_not_found');

    const ownBid = await reqJson(srv.baseUrl, 'POST', `/api/market/auctions/${auctionId}/bid`, seller.token, {
      amountSob: 200,
    });
    assert.equal(ownBid.status, 400);
    assert.equal(ownBid.body.code, 'own_auction');

    // First bid below startingBidSob fails with bid_too_low.
    const lowFirst = await reqJson(srv.baseUrl, 'POST', `/api/market/auctions/${auctionId}/bid`, bidder1.token, {
      amountSob: 199,
    });
    assert.equal(lowFirst.status, 400);
    assert.equal(lowFirst.body.code, 'bid_too_low');
    assert.equal(lowFirst.body.minNextBid, 200);

    // Valid first bid by bidder1 (far from close -> no soft-close).
    clock += 10_000;
    const bid1 = await reqJson(srv.baseUrl, 'POST', `/api/market/auctions/${auctionId}/bid`, bidder1.token, {
      amountSob: 250,
    });
    assert.equal(bid1.status, 200);
    assert.equal(bid1.body.auction.bidCount, 1);
    assert.equal(bid1.body.auction.currentBidSob, 250);
    assert.equal(bid1.body.auction.currentBidderAccountId, bidder1.accountId);
    assert.equal(bid1.body.minNextBid, 275);
    assert.equal(bid1.body.outbidRefundQueued, false);
    assert.equal(bid1.body.softCloseExtended, false);
    assert.equal(bid1.body.auction.endsAt, originalEndsAt);

    // Self-outbid rejected while already highest bidder.
    const selfOutbid = await reqJson(srv.baseUrl, 'POST', `/api/market/auctions/${auctionId}/bid`, bidder1.token, {
      amountSob: 300,
    });
    assert.equal(selfOutbid.status, 400);
    assert.equal(selfOutbid.body.code, 'already_highest_bidder');

    // Bid equal to or exceeding buyoutPriceSob is rejected with bid_exceeds_buyout.
    const bidAtBuyout = await reqJson(srv.baseUrl, 'POST', `/api/market/auctions/${auctionId}/bid`, bidder2.token, {
      amountSob: 1000,
    });
    assert.equal(bidAtBuyout.status, 400);
    assert.equal(bidAtBuyout.body.code, 'bid_exceeds_buyout');

    const bidAboveBuyout = await reqJson(srv.baseUrl, 'POST', `/api/market/auctions/${auctionId}/bid`, bidder2.token, {
      amountSob: 1200,
    });
    assert.equal(bidAboveBuyout.status, 400);
    assert.equal(bidAboveBuyout.body.code, 'bid_exceeds_buyout');

    // Cancel rejected once bid_count > 0.
    const cancelWithBids = await reqJson(srv.baseUrl, 'POST', `/api/market/auctions/${auctionId}/cancel`, seller.token);
    assert.equal(cancelWithBids.status, 409);
    assert.equal(cancelWithBids.body.code, 'auction_has_bids');

    // Second bid below minNextBid fails.
    const lowSecond = await reqJson(srv.baseUrl, 'POST', `/api/market/auctions/${auctionId}/bid`, bidder2.token, {
      amountSob: 274,
    });
    assert.equal(lowSecond.status, 400);
    assert.equal(lowSecond.body.code, 'bid_too_low');
    assert.equal(lowSecond.body.minNextBid, 275);

    // Advance clock to < 120s remaining -> soft-close extends endsAt by +120_000ms and refunds bidder1 exact 250 SOB.
    clock = originalEndsAt - (AUCTION_SOFT_CLOSE_WINDOW_MS - 30_000);
    const bid2 = await reqJson(srv.baseUrl, 'POST', `/api/market/auctions/${auctionId}/bid`, bidder2.token, {
      amountSob: 300,
    });
    assert.equal(bid2.status, 200);
    assert.equal(bid2.body.outbidRefundQueued, true);
    assert.equal(bid2.body.softCloseExtended, true);
    assert.equal(bid2.body.auction.bidCount, 2);
    assert.equal(bid2.body.auction.currentBidSob, 300);
    assert.equal(bid2.body.auction.endsAt, originalEndsAt + AUCTION_SOFT_CLOSE_WINDOW_MS);

    // Confirm bidder1 received EXACTLY 250 SOB bid_refund (zero free SOB) and bid row is marked refunded.
    const b1My = await reqJson(srv.baseUrl, 'GET', '/api/market/my', bidder1.token);
    const b1Refunds = b1My.body.mailbox.filter((m) => m.kind === 'bid_refund' && m.listingId === auctionId);
    assert.equal(b1Refunds.length, 1);
    assert.equal(b1Refunds[0].sobAmount, 250);
    assert.equal(b1Refunds[0].quantity, 0);
    assert.equal(b1Refunds[0].metaJson, '{"enchant":4}');

    const bidRows = srv.db.prepare('SELECT bidder_account_id, amount_sob, refunded_at FROM market_auction_bids WHERE auction_id = ? ORDER BY created_at ASC').all(auctionId);
    assert.equal(bidRows.length, 2);
    assert.equal(bidRows[0].bidder_account_id, bidder1.accountId);
    assert.equal(bidRows[0].amount_sob, 250);
    assert.ok(Number.isFinite(bidRows[0].refunded_at) && bidRows[0].refunded_at > 0);
    assert.equal(bidRows[1].bidder_account_id, bidder2.accountId);
    assert.equal(bidRows[1].refunded_at, null);

    // Notifications emitted for outbid (bidder1) and bids (seller).
    const b1Notifs = await reqJson(srv.baseUrl, 'GET', '/api/market/notifications', bidder1.token);
    assert.ok(b1Notifs.body.notifications.some((n) => n.kind === 'auction_outbid' && n.payload.refundSob === 250 && n.payload.newBidSob === 300));
    const sNotifs = await reqJson(srv.baseUrl, 'GET', '/api/market/notifications', seller.token);
    assert.equal(sNotifs.body.notifications.filter((n) => n.kind === 'auction_bid').length, 2);

    // Separate auction with bid_count === 0: non-owner denied, owner cancels cleanly and gets item_return.
    const noBidAuc = await reqJson(srv.baseUrl, 'POST', '/api/market/auctions', seller.token, {
      itemId: 'ore_meteor',
      itemName: 'Fragmento Meteórico',
      category: 'minerals',
      quantity: 4,
      startingBidSob: 150,
      durationHours: 6,
    });
    assert.equal(noBidAuc.status, 201);
    const noBidId = noBidAuc.body.auction.id;

    const deniedCancel = await reqJson(srv.baseUrl, 'POST', `/api/market/auctions/${noBidId}/cancel`, bidder1.token);
    assert.equal(deniedCancel.status, 403);
    assert.equal(deniedCancel.body.code, 'not_owner');

    const cancelled = await reqJson(srv.baseUrl, 'POST', `/api/market/auctions/${noBidId}/cancel`, seller.token);
    assert.equal(cancelled.status, 200);
    assert.equal(cancelled.body.auction.status, 'cancelled');
    assert.equal(cancelled.body.mail.kind, 'item_return');
    assert.equal(cancelled.body.mail.quantity, 4);
    assert.equal(cancelled.body.mail.sobAmount, 0);

    const doubleCancel = await reqJson(srv.baseUrl, 'POST', `/api/market/auctions/${noBidId}/cancel`, seller.token);
    assert.equal(doubleCancel.status, 409);
    assert.equal(doubleCancel.body.code, 'auction_ended');
  } finally {
    await srv.close();
  }
});

test('auctions: buyout (5% fee, proceeds, overflow, previous bidder refund, sales history) and lazy expireStaleAuctions', async () => {
  let clock = Date.UTC(2026, 5, 12, 12, 0, 0);
  const srv = await startTestServer({ now: () => clock, seedStarter: false, limiter: UNLIMITED_LIMITER });
  try {
    const seller = await registerPlayer(srv.baseUrl, 'BuyoutSeller', 'bo_s@planetdiscover.test');
    const bidder = await registerPlayer(srv.baseUrl, 'BuyoutBidder', 'bo_b@planetdiscover.test');
    const buyer = await registerPlayer(srv.baseUrl, 'BuyoutWinner', 'bo_w@planetdiscover.test');

    // Buyout-disabled auction rejects buyout.
    const noBuyout = await reqJson(srv.baseUrl, 'POST', '/api/market/auctions', seller.token, {
      itemId: 'ore_iron',
      itemName: 'Minério de Ferro',
      category: 'minerals',
      quantity: 3,
      startingBidSob: 100,
      buyoutPriceSob: 0,
      durationHours: 1,
    });
    assert.equal(noBuyout.status, 201);
    const disabledRes = await reqJson(srv.baseUrl, 'POST', `/api/market/auctions/${noBuyout.body.auction.id}/buyout`, buyer.token);
    assert.equal(disabledRes.status, 400);
    assert.equal(disabledRes.body.code, 'buyout_disabled');

    // Auction with buyoutPriceSob: bidder bids 400, buyer buys out at 1000.
    const aucBuyout = await reqJson(srv.baseUrl, 'POST', '/api/market/auctions', seller.token, {
      itemId: 'gem_rubi_t1',
      itemName: 'Gema Rubi',
      category: 'gems',
      quantity: 2,
      startingBidSob: 300,
      minIncrementSob: 50,
      buyoutPriceSob: 1000,
      durationHours: 2,
    });
    assert.equal(aucBuyout.status, 201);
    const buyoutId = aucBuyout.body.auction.id;

    const ownBuyout = await reqJson(srv.baseUrl, 'POST', `/api/market/auctions/${buyoutId}/buyout`, seller.token);
    assert.equal(ownBuyout.status, 400);
    assert.equal(ownBuyout.body.code, 'own_auction');

    assert.equal(
      (await reqJson(srv.baseUrl, 'POST', `/api/market/auctions/${buyoutId}/bid`, bidder.token, { amountSob: 400 })).status,
      200,
    );

    const buyoutRes = await reqJson(srv.baseUrl, 'POST', `/api/market/auctions/${buyoutId}/buyout`, buyer.token);
    assert.equal(buyoutRes.status, 200);
    assert.equal(buyoutRes.body.auction.status, 'settled');
    assert.equal(buyoutRes.body.auction.currentBidSob, 1000);
    assert.equal(buyoutRes.body.feeSob, 50); // 5% of 1000
    assert.equal(buyoutRes.body.sellerNetSob, 950);

    // Repeating buyout fails with auction_ended.
    const repeatBuyout = await reqJson(srv.baseUrl, 'POST', `/api/market/auctions/${buyoutId}/buyout`, buyer.token);
    assert.equal(repeatBuyout.status, 409);
    assert.equal(repeatBuyout.body.code, 'auction_ended');

    // Verify seller proceeds, buyer overflow, previous bidder refund, and sales history.
    const sellerMail = (await reqJson(srv.baseUrl, 'GET', '/api/market/my', seller.token)).body.mailbox;
    const boProceeds = sellerMail.find((m) => m.listingId === buyoutId && m.kind === 'proceeds');
    assert.ok(boProceeds);
    assert.equal(boProceeds.sobAmount, 950);
    assert.equal(boProceeds.quantity, 2);

    const buyerMail = (await reqJson(srv.baseUrl, 'GET', '/api/market/my', buyer.token)).body.mailbox;
    const boOverflow = buyerMail.find((m) => m.listingId === buyoutId && m.kind === 'purchase_overflow');
    assert.ok(boOverflow);
    assert.equal(boOverflow.quantity, 2);
    assert.equal(boOverflow.sobAmount, 0);

    const bidderMail = (await reqJson(srv.baseUrl, 'GET', '/api/market/my', bidder.token)).body.mailbox;
    const boRefund = bidderMail.find((m) => m.listingId === buyoutId && m.kind === 'bid_refund');
    assert.ok(boRefund);
    assert.equal(boRefund.sobAmount, 400);

    const boSale = srv.db.prepare('SELECT * FROM market_sales_history WHERE listing_id = ?').get(buyoutId);
    assert.ok(boSale);
    assert.equal(boSale.total_sob, 1000);
    assert.equal(boSale.fee_sob, 50);
    assert.equal(boSale.quantity, 2);
    assert.equal(boSale.seller_account_id, seller.accountId);
    assert.equal(boSale.buyer_account_id, buyer.accountId);

    const boBids = srv.db.prepare(
      'SELECT bidder_account_id, amount_sob, refunded_at FROM market_auction_bids WHERE auction_id = ? ORDER BY amount_sob ASC',
    ).all(buyoutId);
    assert.equal(boBids.length, 2);
    assert.equal(boBids[0].bidder_account_id, bidder.accountId);
    assert.equal(boBids[0].amount_sob, 400);
    assert.ok(Number.isFinite(boBids[0].refunded_at) && boBids[0].refunded_at > 0);
    assert.equal(boBids[1].bidder_account_id, buyer.accountId);
    assert.equal(boBids[1].amount_sob, 1000);
    assert.equal(boBids[1].refunded_at, null);

    // Buyout rejected with 409 buyout_unavailable if current_bid_sob has reached buyout_price_sob.
    const boBlockedAuc = await reqJson(srv.baseUrl, 'POST', '/api/market/auctions', seller.token, {
      itemId: 'ore_iron',
      itemName: 'Minério de Ferro',
      category: 'minerals',
      quantity: 2,
      startingBidSob: 100,
      minIncrementSob: 10,
      buyoutPriceSob: 500,
      durationHours: 2,
    });
    assert.equal(boBlockedAuc.status, 201);
    srv.db.prepare('UPDATE market_auctions SET current_bid_sob = ? WHERE id = ?').run(500, boBlockedAuc.body.auction.id);
    const unavailableBuyout = await reqJson(srv.baseUrl, 'POST', `/api/market/auctions/${boBlockedAuc.body.auction.id}/buyout`, buyer.token);
    assert.equal(unavailableBuyout.status, 409);
    assert.equal(unavailableBuyout.body.code, 'buyout_unavailable');
    assert.equal(
      (await reqJson(srv.baseUrl, 'POST', `/api/market/auctions/${boBlockedAuc.body.auction.id}/cancel`, seller.token)).status,
      200,
    );

    // Lazy expireStaleAuctions: one auction with bid (settled), one without bids (expired -> item_return).
    const expWithBid = await reqJson(srv.baseUrl, 'POST', '/api/market/auctions', seller.token, {
      itemId: 'pot_heal_t2',
      itemName: 'Poção T2',
      category: 'potions',
      quantity: 5,
      startingBidSob: 200,
      minIncrementSob: 20,
      buyoutPriceSob: 0,
      durationHours: 1,
    });
    assert.equal(expWithBid.status, 201);
    const expBidId = expWithBid.body.auction.id;
    assert.equal(
      (await reqJson(srv.baseUrl, 'POST', `/api/market/auctions/${expBidId}/bid`, bidder.token, { amountSob: 240 })).status,
      200,
    );

    clock = Math.max(noBuyout.body.auction.endsAt, expWithBid.body.auction.endsAt);

    // Trigger lazy expiration via public GET /api/market/auctions.
    const activeAfterExp = await reqJson(srv.baseUrl, 'GET', '/api/market/auctions?status=active');
    assert.equal(activeAfterExp.status, 200);
    assert.equal(activeAfterExp.body.activeCount, 0);
    assert.equal(srv.marketStore.expireStaleAuctions(clock), 0); // already processed

    const noBidRow = srv.db.prepare('SELECT status FROM market_auctions WHERE id = ?').get(noBuyout.body.auction.id);
    assert.equal(noBidRow.status, 'expired');
    const expBidRow = srv.db.prepare('SELECT status FROM market_auctions WHERE id = ?').get(expBidId);
    assert.equal(expBidRow.status, 'settled');

    const sellerMailAfter = (await reqJson(srv.baseUrl, 'GET', '/api/market/my', seller.token)).body.mailbox;
    const retMail = sellerMailAfter.find((m) => m.listingId === noBuyout.body.auction.id && m.kind === 'item_return');
    assert.ok(retMail);
    assert.equal(retMail.quantity, 3);
    assert.equal(retMail.sobAmount, 0);

    const expProceeds = sellerMailAfter.find((m) => m.listingId === expBidId && m.kind === 'proceeds');
    assert.ok(expProceeds);
    assert.equal(expProceeds.sobAmount, 240 - computeMarketFee(240)); // 240 - 12 = 228

    const bidderMailAfter = (await reqJson(srv.baseUrl, 'GET', '/api/market/my', bidder.token)).body.mailbox;
    const wonOverflow = bidderMailAfter.find((m) => m.listingId === expBidId && m.kind === 'purchase_overflow');
    assert.ok(wonOverflow);
    assert.equal(wonOverflow.quantity, 5);

    const expSale = srv.db.prepare('SELECT * FROM market_sales_history WHERE listing_id = ?').get(expBidId);
    assert.ok(expSale);
    assert.equal(expSale.total_sob, 240);
    assert.equal(expSale.fee_sob, 12);

    const postExpBid = await reqJson(srv.baseUrl, 'POST', `/api/market/auctions/${expBidId}/bid`, buyer.token, { amountSob: 500 });
    assert.equal(postExpBid.status, 409);
    assert.equal(postExpBid.body.code, 'auction_ended');
  } finally {
    await srv.close();
  }
});

test('buy orders: escrow math, protected items, cap 20, list/filter, partial/full fill, cancel atomic CAS, lazy expiry', async () => {
  let clock = Date.UTC(2026, 5, 13, 12, 0, 0);
  const realGemRules = createGemRules(loadGemCatalog());
  const srv = await startTestServer({
    now: () => clock,
    seedStarter: false,
    gemRules: realGemRules,
    limiter: UNLIMITED_LIMITER,
  });
  try {
    const buyer = await registerPlayer(srv.baseUrl, 'CompradorOrdem', 'bo_buy@planetdiscover.test');
    const seller = await registerPlayer(srv.baseUrl, 'VendedorOrdem', 'bo_sell@planetdiscover.test');
    const other = await registerPlayer(srv.baseUrl, 'OutroOrdem', 'bo_other@planetdiscover.test');

    // Auth required & protected item rejected.
    const noAuth = await reqJson(srv.baseUrl, 'POST', '/api/market/buy-orders', null, {
      itemId: 'ore_iron',
      category: 'minerals',
      quantity: 2,
      unitOfferSob: 50,
    });
    assert.equal(noAuth.status, 401);
    assert.equal(noAuth.body.code, 'invalid_session');

    for (const itemId of ['eq_backpack_t2', 'eq_escudo_do_destino', 'pet_pug', 'crystal_test_01']) {
      const r = await reqJson(srv.baseUrl, 'POST', '/api/market/buy-orders', buyer.token, {
        itemId,
        category: 'other',
        quantity: 1,
        unitOfferSob: 100,
      });
      assert.equal(r.status, 422, `expected 422 for protected item ${itemId}`);
      assert.equal(r.body.code, 'item_protected');
    }

    // Overflowing escrow rejected & invalid GET filters rejected.
    const badEscrow = await reqJson(srv.baseUrl, 'POST', '/api/market/buy-orders', buyer.token, {
      itemId: 'ore_iron',
      category: 'minerals',
      quantity: 1000,
      unitOfferSob: 5_000_000,
    });
    assert.equal(badEscrow.status, 400);
    assert.equal(badEscrow.body.code, 'invalid_price');

    assert.equal((await reqJson(srv.baseUrl, 'GET', '/api/market/buy-orders?category=nope')).body.code, 'invalid_category');
    assert.equal((await reqJson(srv.baseUrl, 'GET', '/api/market/buy-orders?status=nope')).body.code, 'invalid_status');

    // Primary order for partial fill -> cancel double-refund guard.
    const order1 = await reqJson(srv.baseUrl, 'POST', '/api/market/buy-orders', buyer.token, {
      itemId: 'ore_crystal',
      itemName: 'Cristal Aether',
      category: 'minerals',
      quantity: 10,
      unitOfferSob: 100,
      durationHours: 24,
    });
    assert.equal(order1.status, 201);
    assert.equal(order1.body.escrowSob, 1000);
    assert.equal(order1.body.order.escrowRemainingSob, 1000);
    assert.equal(order1.body.order.remainingQty, 10);
    const o1Id = order1.body.order.id;

    // Own order fulfill rejected & excessive qty rejected.
    const ownFill = await reqJson(srv.baseUrl, 'POST', `/api/market/buy-orders/${o1Id}/fulfill`, buyer.token, { quantity: 1 });
    assert.equal(ownFill.status, 400);
    assert.equal(ownFill.body.code, 'own_order');

    const tooMany = await reqJson(srv.baseUrl, 'POST', `/api/market/buy-orders/${o1Id}/fulfill`, seller.token, { quantity: 11 });
    assert.equal(tooMany.status, 400);
    assert.equal(tooMany.body.code, 'insufficient_quantity');

    // Partial fill of 4 units: gross 400, 5% fee 20, seller net 380.
    const partial = await reqJson(srv.baseUrl, 'POST', `/api/market/buy-orders/${o1Id}/fulfill`, seller.token, { quantity: 4 });
    assert.equal(partial.status, 200);
    assert.equal(partial.body.filledQty, 4);
    assert.equal(partial.body.grossSob, 400);
    assert.equal(partial.body.feeSob, 20);
    assert.equal(partial.body.netSob, 380);
    assert.equal(partial.body.order.remainingQty, 6);
    assert.equal(partial.body.order.escrowRemainingSob, 600);
    assert.equal(partial.body.order.status, 'active');

    const sellerMail1 = (await reqJson(srv.baseUrl, 'GET', '/api/market/my', seller.token)).body.mailbox;
    const o1Proceeds = sellerMail1.find((m) => m.listingId === o1Id && m.kind === 'proceeds');
    assert.ok(o1Proceeds);
    assert.equal(o1Proceeds.sobAmount, 380);
    assert.equal(o1Proceeds.quantity, 4);

    const buyerMail1 = (await reqJson(srv.baseUrl, 'GET', '/api/market/my', buyer.token)).body.mailbox;
    const o1Overflow = buyerMail1.find((m) => m.listingId === o1Id && m.kind === 'purchase_overflow');
    assert.ok(o1Overflow);
    assert.equal(o1Overflow.quantity, 4);
    assert.equal(o1Overflow.sobAmount, 0);

    const o1Sale = srv.db.prepare('SELECT * FROM market_sales_history WHERE listing_id = ?').get(o1Id);
    assert.ok(o1Sale);
    assert.equal(o1Sale.total_sob, 400);
    assert.equal(o1Sale.fee_sob, 20);
    assert.equal(o1Sale.quantity, 4);

    // Non-owner cannot cancel.
    const badCancel = await reqJson(srv.baseUrl, 'POST', `/api/market/buy-orders/${o1Id}/cancel`, other.token);
    assert.equal(badCancel.status, 403);
    assert.equal(badCancel.body.code, 'not_owner');

    // Atomic CAS cancel emits order_refund for remaining_qty * unit_offer_sob (6 * 100 = 600).
    const cancelled = await reqJson(srv.baseUrl, 'POST', `/api/market/buy-orders/${o1Id}/cancel`, buyer.token);
    assert.equal(cancelled.status, 200);
    assert.equal(cancelled.body.order.status, 'cancelled');
    assert.equal(cancelled.body.refundSob, 600);

    // Double-cancel returns order_closed and NEVER emits a second refund!
    const doubleCancel = await reqJson(srv.baseUrl, 'POST', `/api/market/buy-orders/${o1Id}/cancel`, buyer.token);
    assert.equal(doubleCancel.status, 409);
    assert.equal(doubleCancel.body.code, 'order_closed');
    const refundRows = srv.db.prepare(
      "SELECT sob_amount FROM market_mailbox WHERE listing_id = ? AND kind = 'order_refund'",
    ).all(o1Id);
    assert.equal(refundRows.length, 1);
    assert.equal(refundRows[0].sob_amount, 600);

    // Fulfill on closed order returns order_closed.
    const fillClosed = await reqJson(srv.baseUrl, 'POST', `/api/market/buy-orders/${o1Id}/fulfill`, seller.token, { quantity: 1 });
    assert.equal(fillClosed.status, 409);
    assert.equal(fillClosed.body.code, 'order_closed');

    // Full fill transitions order to 'fulfilled'.
    const order2 = await reqJson(srv.baseUrl, 'POST', '/api/market/buy-orders', buyer.token, {
      itemId: 'gem_safira_t1',
      itemName: 'Gema Safira',
      category: 'gems',
      quantity: 3,
      unitOfferSob: 150,
      durationHours: 12,
    });
    assert.equal(order2.status, 201);
    assert.equal(order2.body.escrowSob, 450);
    const fullFill = await reqJson(srv.baseUrl, 'POST', `/api/market/buy-orders/${order2.body.order.id}/fulfill`, seller.token, { quantity: 3 });
    assert.equal(fullFill.status, 200);
    assert.equal(fullFill.body.order.status, 'fulfilled');
    assert.equal(fullFill.body.order.remainingQty, 0);
    assert.equal(fullFill.body.order.escrowRemainingSob, 0);
    assert.equal(fullFill.body.grossSob, 450);
    assert.equal(fullFill.body.feeSob, 22); // floor(450 * 0.05) = 22
    assert.equal(fullFill.body.netSob, 428);

    const fillFulfilled = await reqJson(srv.baseUrl, 'POST', `/api/market/buy-orders/${order2.body.order.id}/fulfill`, seller.token, { quantity: 1 });
    assert.equal(fillFulfilled.status, 409);
    assert.equal(fillFulfilled.body.code, 'order_closed');

    // List/filter, sorting by unit_offer_sob DESC, and cap 20.
    const expOrder = await reqJson(srv.baseUrl, 'POST', '/api/market/buy-orders', buyer.token, {
      itemId: 'pot_heal',
      itemName: 'Poção Vida x%y',
      category: 'potions',
      quantity: 5,
      unitOfferSob: 40,
      durationHours: 1,
    });
    assert.equal(expOrder.status, 201);
    assert.equal(MARKET_MAX_ACTIVE_BUY_ORDERS_PER_ACCOUNT, 20);
    for (let i = 1; i < MARKET_MAX_ACTIVE_BUY_ORDERS_PER_ACCOUNT; i++) {
      const r = await reqJson(srv.baseUrl, 'POST', '/api/market/buy-orders', buyer.token, {
        itemId: `ore_ord_${i}`,
        itemName: `Ordem ${i}`,
        category: 'minerals',
        quantity: 1,
        unitOfferSob: 50 + i,
        durationHours: 48,
      });
      assert.equal(r.status, 201);
    }
    const overOrderCap = await reqJson(srv.baseUrl, 'POST', '/api/market/buy-orders', buyer.token, {
      itemId: 'ore_ord_over',
      category: 'minerals',
      quantity: 1,
      unitOfferSob: 99,
    });
    assert.equal(overOrderCap.status, 409);
    assert.equal(overOrderCap.body.code, 'order_limit_reached');

    const activeOrders = await reqJson(srv.baseUrl, 'GET', '/api/market/buy-orders?status=active');
    assert.equal(activeOrders.status, 200);
    assert.equal(activeOrders.body.total, 20);
    assert.equal(activeOrders.body.activeCount, 20);
    for (let i = 1; i < activeOrders.body.orders.length; i++) {
      assert.ok(activeOrders.body.orders[i - 1].unitOfferSob >= activeOrders.body.orders[i].unitOfferSob);
    }
    const filteredPot = await reqJson(srv.baseUrl, 'GET', '/api/market/buy-orders?category=potions&q=' + encodeURIComponent('x%y'));
    assert.equal(filteredPot.body.total, 1);
    assert.equal(filteredPot.body.orders[0].id, expOrder.body.order.id);

    // Lazy expireStaleBuyOrders refunds remaining_qty * unit_offer_sob for expired order only.
    clock = expOrder.body.order.expiresAt;
    const afterExp = await reqJson(srv.baseUrl, 'GET', '/api/market/buy-orders?status=active');
    assert.equal(afterExp.status, 200);
    assert.equal(afterExp.body.activeCount, 19);
    assert.equal(srv.marketStore.expireStaleBuyOrders(clock), 0);

    const expRow = srv.db.prepare('SELECT status FROM market_buy_orders WHERE id = ?').get(expOrder.body.order.id);
    assert.equal(expRow.status, 'expired');
    const expRefund = srv.db.prepare(
      "SELECT sob_amount FROM market_mailbox WHERE listing_id = ? AND kind = 'order_refund'",
    ).all(expOrder.body.order.id);
    assert.equal(expRefund.length, 1);
    assert.equal(expRefund[0].sob_amount, 200);
  } finally {
    await srv.close();
  }
});

test('wishlist: upsert/list/matches lowest active price, cap 50, upsert at cap, and delete', async () => {
  let clock = Date.UTC(2026, 5, 14, 12, 0, 0);
  const srv = await startTestServer({ now: () => clock, seedStarter: false, limiter: UNLIMITED_LIMITER });
  try {
    const watcher = await registerPlayer(srv.baseUrl, 'ObservadorWish', 'wish_w@planetdiscover.test');
    const seller = await registerPlayer(srv.baseUrl, 'VendedorWish', 'wish_s@planetdiscover.test');

    assert.equal((await reqJson(srv.baseUrl, 'GET', '/api/market/wishlist')).status, 401);
    assert.equal((await reqJson(srv.baseUrl, 'POST', '/api/market/wishlist', null, { itemId: 'ore_iron' })).status, 401);
    assert.equal((await reqJson(srv.baseUrl, 'DELETE', '/api/market/wishlist/ore_iron')).status, 401);

    // Validation errors.
    const badItem = await reqJson(srv.baseUrl, 'POST', '/api/market/wishlist', watcher.token, { itemId: 'bad!item' });
    assert.equal(badItem.status, 400);
    assert.equal(badItem.body.code, 'invalid_item_id');

    const protectedItem = await reqJson(srv.baseUrl, 'POST', '/api/market/wishlist', watcher.token, { itemId: 'eq_escudo_do_destino' });
    assert.equal(protectedItem.status, 422);
    assert.equal(protectedItem.body.code, 'item_protected');

    const badPrice = await reqJson(srv.baseUrl, 'POST', '/api/market/wishlist', watcher.token, {
      itemId: 'ore_iron',
      targetMaxPriceSob: -5,
    });
    assert.equal(badPrice.status, 400);
    assert.equal(badPrice.body.code, 'invalid_price');

    // Create multiple listings for ore_iron (90 and 45) plus one for ore_crystal (200).
    assert.equal(
      (await reqJson(srv.baseUrl, 'POST', '/api/market/listings', seller.token, {
        itemId: 'ore_iron', itemName: 'Minério de Ferro', category: 'minerals', quantity: 2, unitPriceSob: 90,
      })).status,
      201,
    );
    assert.equal(
      (await reqJson(srv.baseUrl, 'POST', '/api/market/listings', seller.token, {
        itemId: 'ore_iron', itemName: 'Minério de Ferro', category: 'minerals', quantity: 1, unitPriceSob: 45,
      })).status,
      201,
    );
    assert.equal(
      (await reqJson(srv.baseUrl, 'POST', '/api/market/listings', seller.token, {
        itemId: 'ore_crystal', itemName: 'Cristal Aether', category: 'minerals', quantity: 1, unitPriceSob: 200,
      })).status,
      201,
    );

    // Add ore_iron (target 60 -> matches lowest 45) and ore_crystal (target 150 -> does not match 200).
    const w1 = await reqJson(srv.baseUrl, 'POST', '/api/market/wishlist', watcher.token, {
      itemId: 'ORE_IRON',
      itemName: 'Minério Ferro',
      targetMaxPriceSob: 60,
    });
    assert.equal(w1.status, 200);
    assert.equal(w1.body.entry.itemId, 'ore_iron');
    assert.equal(w1.body.entry.activeLowestPriceSob, 45);
    assert.equal(w1.body.entry.activeListingCount, 2);
    assert.equal(w1.body.entry.hasMatch, true);

    const w2 = await reqJson(srv.baseUrl, 'POST', '/api/market/wishlist', watcher.token, {
      itemId: 'ore_crystal',
      itemName: 'Cristal Aether',
      targetMaxPriceSob: 150,
    });
    assert.equal(w2.status, 200);
    assert.equal(w2.body.entry.activeLowestPriceSob, 200);
    assert.equal(w2.body.entry.hasMatch, false);

    // Fill wishlist up to cap 50.
    assert.equal(MARKET_MAX_WISHLIST_ITEMS, 50);
    for (let i = 2; i < MARKET_MAX_WISHLIST_ITEMS; i++) {
      const r = await reqJson(srv.baseUrl, 'POST', '/api/market/wishlist', watcher.token, {
        itemId: `wish_item_${i}`,
        itemName: `Item Desejado ${i}`,
        targetMaxPriceSob: 0,
      });
      assert.equal(r.status, 200, `wishlist #${i + 1} failed`);
      assert.equal(r.body.total, i + 1);
    }

    // 51st distinct item returns 409 wishlist_full.
    const fullRes = await reqJson(srv.baseUrl, 'POST', '/api/market/wishlist', watcher.token, {
      itemId: 'wish_overflow_51',
      itemName: 'Excedente',
      targetMaxPriceSob: 100,
    });
    assert.equal(fullRes.status, 409);
    assert.equal(fullRes.body.code, 'wishlist_full');

    // Upserting existing item while at cap 50 is ALLOWED and updates targetMaxPriceSob so ore_crystal now matches.
    const upsertAtCap = await reqJson(srv.baseUrl, 'POST', '/api/market/wishlist', watcher.token, {
      itemId: 'ore_crystal',
      itemName: 'Cristal Aether Atualizado',
      targetMaxPriceSob: 250,
    });
    assert.equal(upsertAtCap.status, 200);
    assert.equal(upsertAtCap.body.total, 50);
    assert.equal(upsertAtCap.body.entry.itemName, 'Cristal Aether Atualizado');
    assert.equal(upsertAtCap.body.entry.targetMaxPriceSob, 250);
    assert.equal(upsertAtCap.body.entry.hasMatch, true);

    const listRes = await reqJson(srv.baseUrl, 'GET', '/api/market/wishlist');
    assert.equal(listRes.status, 401);
    const listAuthed = await reqJson(srv.baseUrl, 'GET', '/api/market/wishlist', watcher.token);
    assert.equal(listAuthed.status, 200);
    assert.equal(listAuthed.body.items.length, 50);
    assert.equal(listAuthed.body.matches.length, 2);
    const ironMatch = listAuthed.body.matches.find((m) => m.itemId === 'ore_iron');
    assert.equal(ironMatch.activeLowestPriceSob, 45);
    assert.equal(ironMatch.activeListingCount, 2);

    // DELETE removes entry and frees a slot; deleting again reports removed: false.
    const delRes = await reqJson(srv.baseUrl, 'DELETE', '/api/market/wishlist/ORE_IRON', watcher.token);
    assert.equal(delRes.status, 200);
    assert.equal(delRes.body.removed, true);

    const delAgain = await reqJson(srv.baseUrl, 'DELETE', '/api/market/wishlist/ore_iron', watcher.token);
    assert.equal(delAgain.status, 200);
    assert.equal(delAgain.body.removed, false);

    const addAfterDel = await reqJson(srv.baseUrl, 'POST', '/api/market/wishlist', watcher.token, {
      itemId: 'wish_replacement',
      itemName: 'Substituto',
      targetMaxPriceSob: 0,
    });
    assert.equal(addAfterDel.status, 200);
    assert.equal(addAfterDel.body.total, 50);
  } finally {
    await srv.close();
  }
});

test('notifications & SSE: wishlist_match, listing_sold, sinceId polling, read ids/upToId, live stream, Last-Event-ID catch-up, and 429 stream cap', async () => {
  let clock = Date.UTC(2026, 5, 15, 12, 0, 0);
  const srv = await startTestServer({ now: () => clock, seedStarter: false, limiter: UNLIMITED_LIMITER });
  const openStreams = [];
  try {
    const seller = await registerPlayer(srv.baseUrl, 'StreamSeller', 'sse_s@planetdiscover.test');
    const buyer = await registerPlayer(srv.baseUrl, 'StreamBuyer', 'sse_b@planetdiscover.test');

    // Unauthenticated SSE & OPTIONS CORS includes Last-Event-ID.
    const optRes = await fetch(srv.baseUrl + '/api/market/stream', { method: 'OPTIONS' });
    assert.equal(optRes.status, 204);
    assert.ok(String(optRes.headers.get('access-control-allow-headers') || '').includes('Last-Event-ID'));

    const unauthStream = openSseClient(srv.baseUrl, '/api/market/stream');
    openStreams.push(unauthStream);
    const unauthOpen = await unauthStream.opened;
    assert.equal(unauthOpen.status, 401);
    assert.equal(unauthOpen.body.code, 'invalid_session');

    // Buyer watches ore_meteor (max 200); seller also watches ore_meteor to verify no self-notification.
    assert.equal((await reqJson(srv.baseUrl, 'POST', '/api/market/wishlist', buyer.token, {
      itemId: 'ore_meteor', itemName: 'Fragmento Meteórico', targetMaxPriceSob: 200,
    })).status, 200);
    assert.equal((await reqJson(srv.baseUrl, 'POST', '/api/market/wishlist', seller.token, {
      itemId: 'ore_meteor', itemName: 'Fragmento Meteórico', targetMaxPriceSob: 0,
    })).status, 200);

    // Open live SSE stream for buyer (Bearer) and seller (?token= query param).
    const buyerStream = openSseClient(srv.baseUrl, '/api/market/stream', { token: buyer.token });
    openStreams.push(buyerStream);
    const bOpen = await buyerStream.opened;
    assert.equal(bOpen.status, 200);
    assert.ok(String(bOpen.headers['content-type'] || '').includes('text/event-stream'));
    await buyerStream.connected;

    const sellerStream = openSseClient(srv.baseUrl, `/api/market/stream?token=${encodeURIComponent(seller.token)}`);
    openStreams.push(sellerStream);
    assert.equal((await sellerStream.opened).status, 200);
    await sellerStream.connected;

    // Listing #1 priced at 250 > buyer target 200 -> no wishlist_match.
    const pricey = await reqJson(srv.baseUrl, 'POST', '/api/market/listings', seller.token, {
      itemId: 'ore_meteor', itemName: 'Fragmento Meteórico', category: 'minerals', quantity: 1, unitPriceSob: 250,
    });
    assert.equal(pricey.status, 201);

    // Listing #2 priced at 150 <= 200 -> triggers live wishlist_match for buyer (and NOT for seller).
    const matchListing = await reqJson(srv.baseUrl, 'POST', '/api/market/listings', seller.token, {
      itemId: 'ore_meteor', itemName: 'Fragmento Meteórico', category: 'minerals', quantity: 3, unitPriceSob: 150,
    });
    assert.equal(matchListing.status, 201);
    const matchId = matchListing.body.listing.id;

    const [ev1] = await buyerStream.waitForEventCount(1);
    assert.equal(ev1.event, 'wishlist_match');
    assert.ok(ev1.eventId > 0);
    assert.equal(ev1.data.kind, 'wishlist_match');
    assert.equal(ev1.data.payload.listingId, matchId);
    assert.equal(ev1.data.payload.unitPriceSob, 150);

    // Buying matchListing triggers live listing_sold SSE event for seller.
    const buyRes = await reqJson(srv.baseUrl, 'POST', `/api/market/listings/${matchId}/buy`, buyer.token, { quantity: 2 });
    assert.equal(buyRes.status, 200);
    const [sEv1] = await sellerStream.waitForEventCount(1);
    assert.equal(sEv1.event, 'listing_sold');
    assert.equal(sEv1.data.payload.listingId, matchId);
    assert.equal(sEv1.data.payload.quantity, 2);
    assert.equal(sEv1.data.payload.totalSob, 300);
    assert.equal(sEv1.data.payload.feeSob, 15);
    assert.equal(sEv1.data.payload.netSob, 285);
    assert.equal(sellerStream.events.length, 1); // seller never received own wishlist_match

    // Close buyerStream, generate 2 more wishlist_match events, then verify Last-Event-ID ring buffer catch-up.
    await buyerStream.close();
    await new Promise((r) => setTimeout(r, 30));

    const matchListing2 = await reqJson(srv.baseUrl, 'POST', '/api/market/listings', seller.token, {
      itemId: 'ore_meteor', itemName: 'Fragmento Meteórico', category: 'minerals', quantity: 1, unitPriceSob: 140,
    });
    assert.equal(matchListing2.status, 201);
    const matchListing3 = await reqJson(srv.baseUrl, 'POST', '/api/market/listings', seller.token, {
      itemId: 'ore_meteor', itemName: 'Fragmento Meteórico', category: 'minerals', quantity: 1, unitPriceSob: 130,
    });
    assert.equal(matchListing3.status, 201);

    const catchupStream = openSseClient(srv.baseUrl, '/api/market/stream', {
      token: buyer.token,
      lastEventId: ev1.eventId,
    });
    openStreams.push(catchupStream);
    assert.equal((await catchupStream.opened).status, 200);
    const missed = await catchupStream.waitForEventCount(2);
    assert.equal(missed.length, 2);
    assert.equal(missed[0].event, 'wishlist_match');
    assert.equal(missed[0].data.payload.listingId, matchListing2.body.listing.id);
    assert.equal(missed[1].event, 'wishlist_match');
    assert.equal(missed[1].data.payload.listingId, matchListing3.body.listing.id);
    assert.ok(missed[0].eventId > ev1.eventId);
    assert.ok(missed[1].eventId > missed[0].eventId);

    // Polling GET /api/market/notifications?sinceId=... and mark read via ids & upToId.
    const allBuyerNotifs = await reqJson(srv.baseUrl, 'GET', '/api/market/notifications', buyer.token);
    assert.equal(allBuyerNotifs.status, 200);
    assert.equal(allBuyerNotifs.body.unreadCount, 3);
    assert.equal(allBuyerNotifs.body.notifications.length, 3);
    const ascIds = allBuyerNotifs.body.notifications.map((n) => n.id).sort((a, b) => a - b);
    assert.equal(allBuyerNotifs.body.latestId, ascIds[2]);

    const sinceFirst = await reqJson(srv.baseUrl, 'GET', `/api/market/notifications?sinceId=${ascIds[0]}`, buyer.token);
    assert.equal(sinceFirst.status, 200);
    assert.deepEqual(sinceFirst.body.notifications.map((n) => n.id), [ascIds[1], ascIds[2]]);

    // Mark only middle ID read; invalid payload rejected.
    const badRead = await reqJson(srv.baseUrl, 'POST', '/api/market/notifications/read', buyer.token, {});
    assert.equal(badRead.status, 400);
    assert.equal(badRead.body.code, 'invalid_payload');

    const markIds = await reqJson(srv.baseUrl, 'POST', '/api/market/notifications/read', buyer.token, {
      ids: [ascIds[1]],
    });
    assert.equal(markIds.status, 200);
    assert.equal(markIds.body.updated, 1);
    assert.equal(markIds.body.unreadCount, 2);

    // Mark all upToId = latestId read -> remaining 2 updated, unreadCount 0.
    const markUpTo = await reqJson(srv.baseUrl, 'POST', '/api/market/notifications/read', buyer.token, {
      upToId: ascIds[2],
    });
    assert.equal(markUpTo.status, 200);
    assert.equal(markUpTo.body.updated, 2);
    assert.equal(markUpTo.body.unreadCount, 0);

    // Seller notification remains untouched.
    const sellerNotifs = await reqJson(srv.baseUrl, 'GET', '/api/market/notifications', seller.token);
    assert.equal(sellerNotifs.body.unreadCount, 1);
    assert.equal(sellerNotifs.body.notifications[0].kind, 'listing_sold');

    // 4th concurrent SSE stream for same account returns 429 too_many_streams (catchupStream is already #1 for buyer).
    assert.equal(MARKET_MAX_STREAMS_PER_ACCOUNT, 3);
    const buyerStream2 = openSseClient(srv.baseUrl, '/api/market/stream', { token: buyer.token });
    openStreams.push(buyerStream2);
    assert.equal((await buyerStream2.opened).status, 200);
    await buyerStream2.connected;

    const buyerStream3 = openSseClient(srv.baseUrl, '/api/market/stream', { token: buyer.token });
    openStreams.push(buyerStream3);
    assert.equal((await buyerStream3.opened).status, 200);
    await buyerStream3.connected;

    const buyerStream4 = openSseClient(srv.baseUrl, '/api/market/stream', { token: buyer.token });
    openStreams.push(buyerStream4);
    const s4Open = await buyerStream4.opened;
    assert.equal(s4Open.status, 429);
    assert.equal(s4Open.body.code, 'too_many_streams');
  } finally {
    await Promise.all(openStreams.map((s) => s.close()));
    await srv.close();
  }
});

test('createListing rejects total price overflowing MAX_INT32 with 400 invalid_price', async () => {
  const srv = await startTestServer({ seedStarter: false, limiter: UNLIMITED_LIMITER });
  try {
    const seller = await registerPlayer(srv.baseUrl, 'OverflowSeller', 'ovf_s@planetdiscover.test');
    const res = await reqJson(srv.baseUrl, 'POST', '/api/market/listings', seller.token, {
      itemId: 'ore_iron',
      itemName: 'Minério de Ferro',
      category: 'minerals',
      quantity: 1000,
      unitPriceSob: 3_000_000,
    });
    assert.equal(res.status, 400);
    assert.equal(res.body.code, 'invalid_price');
  } finally {
    await srv.close();
  }
});

test('SSE /api/market/stream enforces 20 connections per 60s rate limit', async () => {
  const srv = await startTestServer({ seedStarter: false });
  const openStreams = [];
  try {
    const listener = await registerPlayer(srv.baseUrl, 'StreamRlUser', 'sse_rl@planetdiscover.test');
    for (let i = 0; i < 20; i++) {
      const s = openSseClient(srv.baseUrl, '/api/market/stream', { token: listener.token });
      openStreams.push(s);
      const opened = await s.opened;
      assert.equal(opened.status, 200, `stream #${i + 1} expected 200`);
      await s.connected;
      await s.close();
      srv.marketStore.close();
    }
    const blocked = openSseClient(srv.baseUrl, '/api/market/stream', { token: listener.token });
    openStreams.push(blocked);
    const blockedOpen = await blocked.opened;
    assert.equal(blockedOpen.status, 429);
    assert.equal(blockedOpen.body.code, 'rate_limited');
    assert.ok(blockedOpen.headers['retry-after']);
  } finally {
    await Promise.all(openStreams.map((s) => s.close()));
    await srv.close();
  }
});
