import test from 'node:test';
import assert from 'node:assert/strict';
import {
  createAccountHttpHandler,
  createAccountStore,
  openAccountDatabase,
} from '../account_store.mjs';
import {
  PORTAL_STORE_PACKAGES,
  createPortalStore,
  createPortalStoreHttpHandler,
} from '../portal_store.mjs';
import { createSocialStore } from '../social_chat_clans.mjs';
import { createMatchApp, createPvPServerState } from '../server.mjs';

async function startTestServer() {
  const db = openAccountDatabase(':memory:');
  const portalStore = createPortalStore(db);
  const socialStore = createSocialStore(db, { seedStarterClans: false });
  const accountStore = createAccountStore(db, {
    onSaveStored: (accountId, slot, gp) => portalStore.upsertGameProfileForAccount(accountId, gp, slot),
  });
  const accountHandler = createAccountHttpHandler(accountStore);
  const portalStoreHandler = createPortalStoreHttpHandler(accountStore, portalStore);

  const server = createMatchApp(createPvPServerState(), async () => {}, {
    accountHandler,
    portalStoreHandler,
    accountStore,
  });

  await new Promise((resolve) => server.listen(0, '127.0.0.1', resolve));
  const { port } = server.address();
  const baseUrl = `http://127.0.0.1:${port}`;

  async function req(method, pathname, { token = null, body = null } = {}) {
    const headers = { 'Content-Type': 'application/json' };
    if (token) headers.Authorization = `Bearer ${token}`;
    const res = await fetch(`${baseUrl}${pathname}`, {
      method,
      headers,
      body: body !== null ? JSON.stringify(body) : undefined,
    });
    const json = await res.json();
    return { status: res.status, body: json };
  }

  return {
    db,
    portalStore,
    socialStore,
    accountStore,
    server,
    req,
    close: () => new Promise((resolve) => server.close(resolve)),
  };
}

test('Portal Store: exige login para checkout, dashboard, pedidos e sincronização', async () => {
  const ctx = await startTestServer();
  try {
    const cat = await ctx.req('GET', '/api/store/catalog');
    assert.equal(cat.status, 200);
    assert.equal(cat.body.ok, true);
    assert.equal(cat.body.packages.length, PORTAL_STORE_PACKAGES.length);
    assert.equal(cat.body.packages.length, 18);

    for (const [method, path, body] of [
      ['POST', '/api/store/checkout', { sku: 'sob_spark_1', quantity: 1, paymentMethod: 'pix' }],
      ['GET', '/api/account/dashboard', null],
      ['GET', '/api/account/orders', null],
      ['POST', '/api/account/game-profile', { sovereigns: 500 }],
      ['POST', '/api/account/entitlements/claim', {}],
    ]) {
      const r = await ctx.req(method, path, { body });
      assert.equal(r.status, 401, `${method} ${path} deve exigir autenticação`);
      assert.equal(r.body.code, 'auth_required');
    }
  } finally {
    await ctx.close();
  }
});

test('Portal Store + Dashboard: cadastro, compra autoritativa, título Herdeiro de Anu, sync de itens/cristais e resgate idempotente', async () => {
  const ctx = await startTestServer();
  try {
    // 1. Registra conta oficial
    const reg = await ctx.req('POST', '/api/account/register', {
      body: {
        email: 'kael@planetsdiscover.com',
        username: 'ComandanteKael',
        displayName: 'Kael Anu',
        password: 'Password#123',
        remember30d: true,
      },
    });
    assert.equal(reg.status, 201);
    const token = reg.body.token;
    assert.ok(token);

    // 2. Rejeita SKU inválido e quantidade fora do intervalo
    const badSku = await ctx.req('POST', '/api/store/checkout', {
      token,
      body: { sku: 'fake_hack_sku', quantity: 1, paymentMethod: 'card' },
    });
    assert.equal(badSku.status, 400);
    assert.equal(badSku.body.code, 'invalid_sku');

    const badQty = await ctx.req('POST', '/api/store/checkout', {
      token,
      body: { sku: 'sob_spark_1', quantity: 99, paymentMethod: 'card' },
    });
    assert.equal(badQty.status, 400);
    assert.equal(badQty.body.code, 'invalid_quantity');

    // 3. Compra 2x Cofre da Frota Imperial (ignora qualquer preço forjado do cliente)
    const buy1 = await ctx.req('POST', '/api/store/checkout', {
      token,
      body: {
        sku: 'sob_chest_10',
        quantity: 2,
        paymentMethod: 'pix',
        currency: 'BRL',
        totalUsdCents: 1, // tentativa de fraude ignorada pelo servidor
      },
    });
    assert.equal(buy1.status, 201);
    assert.equal(buy1.body.ok, true);
    assert.equal(buy1.body.order.totalUsdCents, 1998);
    assert.equal(buy1.body.order.grants.sovereigns, 8400);
    assert.equal(buy1.body.order.deliveredToGame, false);
    assert.match(buy1.body.order.receiptCode, /^PD-\d{8}-[A-F0-9]{6}$/);

    // 4. Compra Domínio Supremo — Herdeiro de Anu (desbloqueia título exclusivo)
    const buy2 = await ctx.req('POST', '/api/store/checkout', {
      token,
      body: { sku: 'combo_sovereign_80', quantity: 1, paymentMethod: 'card', currency: 'USD' },
    });
    assert.equal(buy2.status, 201);
    assert.equal(buy2.body.order.grants.sovereigns, 36000);
    assert.equal(buy2.body.order.grants.minerals, 1000);
    assert.equal(buy2.body.order.grants.organic, 1400);

    // 5. Jogo sincroniza perfil ao vivo (Soberanos, Cristais/Pó de Estrela, Minerais, Orgânica, Itens, Equipados, Naves)
    const sync = await ctx.req('POST', '/api/account/game-profile', {
      token,
      body: {
        heroName: 'Kael (Capitão)',
        heroLevel: 24,
        heroClass: 'Soberano Estelar',
        combatPower: 4890,
        planetName: 'Terra Nova',
        locationLabel: 'Base Orbital Terra Nova · Setor Norte',
        cosmicDay: 14,
        stamina: 92,
        maxStamina: 100,
        sourceSlot: 'save_slot_1',
        currencies: {
          sovereigns: 12450,
          crystalDust: 860,
          minerals: 240,
          organicMatter: 315,
          metals: 580,
          destinyCrystals: 7,
        },
        items: [
          { itemId: 'gem_destiny_solar', name: 'Cristal do Destino Solar', category: 'Gem', rarity: 'Lendário', quantity: 3, isGem: true, isHistorical: true },
          { itemId: 'pot_crystal_luck', name: 'Elixir Ressonância de Cristal', category: 'Consumable', rarity: 'Épico', quantity: 5 },
          { itemId: 'wpn_lanca_aurelia', name: 'Lança Solar de Aurélia', category: 'Weapon', rarity: 'Único', quantity: 1, bonusAtk: 142, isHistorical: true },
        ],
        equipped: [
          { heroName: 'Kael (Capitão)', slot: 'Weapon', itemId: 'wpn_espada_do_destino', name: 'Espada do Destino', rarity: 'Histórico', bonusAtk: 165, isHistorical: true, socketedGems: ['Cristal Solar T3'] },
        ],
        gems: [
          { itemId: 'gem_destiny_solar', name: 'Cristal do Destino Solar', category: 'Gem', rarity: 'Lendário', quantity: 3, isGem: true },
        ],
        squad: [
          { unitId: 'hero_captain', name: 'Kael (Capitão)', className: 'Soberano Estelar', level: 24, combatPower: 4890, hp: 620, maxHp: 620, mp: 180, maxMp: 180 },
        ],
        ships: [
          { instanceId: 'ship_1', shipId: 'anu_valkyrie_interceptor', name: 'Valquíria ANU #1', shipClass: 'Interceptor', wingRole: 'Vanguard', upgradeLevel: 4, deployed: true, kills: 38 },
        ],
        planets: [
          { planetId: 'planet_terra_verde', name: 'Terra Nova', colonyLevel: 3, isFirstBase: true },
        ],
      },
    });
    assert.equal(sync.status, 200);
    assert.equal(sync.body.ok, true);

    // 6. Consulta Dashboard Completo
    const dash = await ctx.req('GET', '/api/account/dashboard', { token });
    assert.equal(dash.status, 200);
    assert.equal(dash.body.ok, true);
    assert.equal(dash.body.account.username, 'ComandanteKael');
    assert.equal(dash.body.account.email, 'kael@planetsdiscover.com');

    // Wallet: inGame + pendingPortal = total
    assert.equal(dash.body.wallet.inGame.sovereigns, 12450);
    assert.equal(dash.body.wallet.inGame.crystalDust, 860);
    assert.equal(dash.body.wallet.inGame.destinyCrystals, 7);
    assert.equal(dash.body.wallet.pendingPortal.pendingOrders, 2);
    assert.equal(dash.body.wallet.pendingPortal.sovereigns, 44400); // 8400 + 36000
    assert.equal(dash.body.wallet.pendingPortal.minerals, 1000);
    assert.equal(dash.body.wallet.pendingPortal.organic, 1400);
    assert.equal(dash.body.wallet.total.sovereigns, 56850);
    assert.equal(dash.body.wallet.total.minerals, 1240);
    assert.equal(dash.body.wallet.total.organic, 1715);

    // Itens, equipamentos, naves, títulos e histórico de compras
    assert.equal(dash.body.gameProfile.hasSynced, true);
    assert.equal(dash.body.gameProfile.items.length, 3);
    assert.equal(dash.body.gameProfile.equipped.length, 1);
    assert.equal(dash.body.gameProfile.ships.length, 1);
    assert.equal(dash.body.orders.length, 2);
    assert.equal(dash.body.titles.length, 1);
    assert.equal(dash.body.titles[0].label, 'Herdeiro de Anu');

    // 7. Jogo resgata compras pendentes (idempotente!)
    const claim1 = await ctx.req('POST', '/api/account/entitlements/claim', { token, body: {} });
    assert.equal(claim1.status, 200);
    assert.equal(claim1.body.claimedCount, 2);
    assert.equal(claim1.body.grants.sovereigns, 44400);
    assert.equal(claim1.body.grants.minerals, 1000);
    assert.equal(claim1.body.grants.organic, 1400);

    // 2ª chamada não entrega nada duplicado!
    const claim2 = await ctx.req('POST', '/api/account/entitlements/claim', { token, body: {} });
    assert.equal(claim2.status, 200);
    assert.equal(claim2.body.claimedCount, 0);
    assert.equal(claim2.body.grants.sovereigns, 0);

    // Pedidos agora aparecem como Entregues no Jogo
    const ordersDelivered = await ctx.req('GET', '/api/account/orders?delivery=delivered', { token });
    assert.equal(ordersDelivered.status, 200);
    assert.equal(ordersDelivered.body.orders.length, 2);
    assert.equal(ordersDelivered.body.pendingPortal.pendingOrders, 0);

    // 8. Save com gameProfile embutido atualiza o dashboard em 1 chamada
    const putSave = await ctx.req('PUT', '/api/account/saves/save_slot_1', {
      token,
      body: {
        data: { format: 'pd-raw-v1', content: 'ENC1:dummy' },
        baseVersion: 0,
        meta: { heroName: 'Kael (Capitão)', heroLevel: 25, locationLabel: 'Vael-Mora' },
        gameProfile: {
          heroName: 'Kael (Capitão)',
          heroLevel: 25,
          currencies: { sovereigns: 56850, crystalDust: 990, minerals: 1240, organicMatter: 1715, metals: 600 },
        },
      },
    });
    assert.equal(putSave.status, 200);

    const dash2 = await ctx.req('GET', '/api/account/dashboard', { token });
    assert.equal(dash2.body.gameProfile.heroLevel, 25);
    assert.equal(dash2.body.wallet.inGame.sovereigns, 56850);
    assert.equal(dash2.body.wallet.inGame.crystalDust, 990);
    assert.equal(dash2.body.saves.length, 1);
  } finally {
    await ctx.close();
  }
});
