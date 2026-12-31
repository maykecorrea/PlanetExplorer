import test from 'node:test';
import assert from 'node:assert/strict';
import {
  createAccountHttpHandler,
  createAccountStore,
  openAccountDatabase,
} from '../account_store.mjs';
import { createGemRules, loadGemCatalog } from '../gem_sockets.mjs';
import {
  MARKET_DEFAULT_EXPIRY_MS,
  MARKET_EQUIP_SLOT_FILTERS,
  MARKET_MAX_ACTIVE_LISTINGS_PER_ACCOUNT,
  MARKET_TAX_RATE,
  NPC_MARKET_SELLER_ID,
  NPC_MARKET_SELLER_NAME,
  computeMarketFee,
  createGlobalMarketHttpHandler,
  createGlobalMarketStore,
  ensureGlobalMarketSchema,
  matchesSlotFilter,
  seedStarterMarketListingsIfEmpty,
} from '../global_market.mjs';
import { createMatchApp, createPvPServerState } from '../server.mjs';

const UNLIMITED_LIMITER = { hit: () => ({ allowed: true, retryAfterSec: 0 }) };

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
    close: () => new Promise((resolve) => app.close(() => { db.close(); resolve(); })),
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

    const indexes = new Set(
      db.prepare("SELECT name FROM sqlite_master WHERE type = 'index'").all().map((r) => r.name),
    );
    for (const idx of [
      'idx_market_listings_browse',
      'idx_market_listings_browse_slot',
      'idx_market_listings_seller',
      'idx_market_listings_item',
      'idx_market_sales_item',
      'idx_market_sales_seller',
      'idx_market_sales_buyer',
      'idx_market_mailbox_account',
    ]) {
      assert.ok(indexes.has(idx), `missing index ${idx}`);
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
    }

    // Fallback protection also works without gemRules.
    const fallbackDb = openAccountDatabase(':memory:');
    try {
      const fallbackStore = createGlobalMarketStore(fallbackDb, { seedStarter: false, gemRules: null });
      for (const itemId of ['eq_backpack_t1', 'eq_backpack_t2', 'eq_backpack_t3', 'pet_test', 'frag_test', 'key_test', 'relic_test']) {
        const out = fallbackStore.createListing({ id: 'acc_fallback', display_name: 'Tester' }, {
          itemId,
          category: 'other',
          quantity: 1,
          unitPriceSob: 50,
        });
        assert.equal(out.status, 422, `fallback expected 422 for ${itemId}`);
        assert.equal(out.body.code, 'item_protected', `fallback expected item_protected for ${itemId}`);
      }
    } finally {
      fallbackDb.close();
    }

    // Invalid quantity, price, quality, and category.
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

    // Valid listings succeed for potion, mineral, gem, and equipment.
    const validItems = [
      { itemId: 'pot_heal', itemName: 'Poção de Vida', category: 'potions', quality: 0, quantity: 5, unitPriceSob: 40 },
      { itemId: 'ore_iron', itemName: 'Minério de Ferro', category: 'minerals', quality: 0, quantity: 10, unitPriceSob: 35 },
      { itemId: 'gem_rubi_t1', itemName: 'Gema Rubi T1', category: 'gems', quality: 1, quantity: 2, unitPriceSob: 150 },
      { itemId: 'anl_t2_anel_foco_ciano', itemName: 'Anel de Foco Ciano', category: 'equipment', quality: 2, quantity: 1, unitPriceSob: 420 },
    ];
    for (const payload of validItems) {
      const r = await reqJson(srv.baseUrl, 'POST', '/api/market/listings', seller.token, payload);
      assert.equal(r.status, 201, `expected 201 for ${payload.itemId}: ${JSON.stringify(r.body)}`);
      assert.equal(r.body.listing.itemId, payload.itemId);
      assert.equal(r.body.listing.status, 'active');
      assert.equal(r.body.listing.remainingQty, payload.quantity);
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

    // Verify all 4 columns were added cleanly on all 3 tables + browse_slot index.
    for (const table of ['market_listings', 'market_sales_history', 'market_mailbox']) {
      const cols = new Set(db.prepare(`PRAGMA table_info(${table})`).all().map((c) => c.name));
      for (const col of ['equip_slot', 'rarity_tier', 'required_level', 'meta_json']) {
        assert.ok(cols.has(col), `migration missing column ${table}.${col}`);
      }
    }
    const indexes = new Set(
      db.prepare("SELECT name FROM sqlite_master WHERE type = 'index'").all().map((r) => r.name),
    );
    assert.ok(indexes.has('idx_market_listings_browse_slot'));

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
