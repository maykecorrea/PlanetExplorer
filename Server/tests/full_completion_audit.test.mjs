import test from 'node:test';
import assert from 'node:assert/strict';
import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';
import { createAccountHttpHandler, createAccountStore, openAccountDatabase } from '../account_store.mjs';
import {
  PLANET_CONQUEST_CATALOG,
  computeBattleRewards,
  computeColonyUpgradeCost,
  createPlanetConquestHttpHandler,
  createPlanetConquestStore,
  getConquestPlanetDef,
} from '../planet_conquest.mjs';
import { ARCANA_CLASSES } from '../aether_codex.mjs';
import { PLANET_ID_ALIASES, SECRET_CLASSES, SECRET_PLANETS } from '../story_codex.mjs';
import { createStoryProgressionStore } from '../story_progression.mjs';
import {
  BASE_BUILDING_CATALOG,
  DEFAULT_BUILD_ZONE,
  EXPANDED_BASE_BUILDING_CATALOG,
  EXPANDED_BUILD_ZONE,
} from '../terra_nova_base.mjs';
import { createMatchApp, createPvPServerState } from '../server.mjs';

const __dirname = path.dirname(fileURLToPath(import.meta.url));
const SECRET_IDS = ['planet_secret_aether', 'cosmos_planet_14', 'cosmos_planet_17', 'cosmos_planet_18', 'cosmos_planet_19', 'cosmos_planet_25'];

async function startServer() {
  let fakeNowMs = Date.parse('2026-12-28T12:00:00Z');
  const db = openAccountDatabase(':memory:');
  const accountStore = createAccountStore(db);
  const conquestStore = createPlanetConquestStore(db, { now: () => fakeNowMs });
  const storyStore = createStoryProgressionStore(db, { now: () => fakeNowMs, planetConquestStore: conquestStore });
  const app = createMatchApp(createPvPServerState(), async () => {}, {
    accountHandler: createAccountHttpHandler(accountStore),
    planetConquestHandler: createPlanetConquestHttpHandler(accountStore, conquestStore, {
      limiter: { hit: () => ({ allowed: true }) },
    }),
    accountStore,
  });
  await new Promise((resolve) => app.listen(0, '127.0.0.1', resolve));
  const { port } = app.address();
  return {
    db,
    storyStore,
    baseUrl: `http://127.0.0.1:${port}`,
    advanceSeconds: (sec) => { fakeNowMs += Math.round(sec * 1000); },
    close: () => new Promise((resolve) => app.close(() => { db.close(); resolve(); })),
  };
}

async function reqJson(baseUrl, method, urlPath, token = null, body = null) {
  const headers = { Accept: 'application/json' };
  if (token) headers.Authorization = `Bearer ${token}`;
  if (body !== null) headers['Content-Type'] = 'application/json';
  const res = await fetch(baseUrl + urlPath, {
    method,
    headers,
    body: body !== null ? JSON.stringify(body) : undefined,
  });
  return { status: res.status, body: await res.json() };
}

test('Secret planets catalog: all 6 secret planets present in planet_conquest, story_codex and aether_codex', () => {
  for (const id of SECRET_IDS) {
    const def = getConquestPlanetDef(id);
    assert.ok(def, `Missing ${id} in PLANET_CONQUEST_CATALOG`);
    assert.equal(def.isSecret, true);
    assert.ok(PLANET_CONQUEST_CATALOG.some((p) => p.planetId === id));
    assert.ok(SECRET_PLANETS.some((p) => p.planetId === id), `Missing ${id} in SECRET_PLANETS`);
    assert.ok(PLANET_ID_ALIASES[id], `Missing ${id} in PLANET_ID_ALIASES`);
  }

  assert.equal(ARCANA_CLASSES.length, 23, 'ARCANA_CLASSES must contain 22 base + arconte_eter');
  assert.ok(ARCANA_CLASSES.some((c) => c.id === 'arconte_eter' && c.secretPlanetId === 'planet_secret_aether'));
  assert.ok(SECRET_CLASSES.some((c) => c.id === 'arconte_eter' && c.planetId === 'planet_secret_aether'));
});

test('Unified battle reward formula matches C# PlanetConquestManager.ComputeBattleRewards exactly', () => {
  const terra = getConquestPlanetDef('planet_terra_verde'); // Common, dangerLevel=1
  const win = computeBattleRewards(terra, true, {
    creepsKilled: 24,
    relaysCaptured: 3,
    generalsDefeated: 2,
    troopsTrained: 35,
  });
  assert.deepEqual(win, {
    sovereigns: 180 * 1 + 120 * 1 + 24 * 4 + 3 * 35 + 2 * 120,
    metals: 10 + 1 * 6 + Math.floor(24 / 8) + 2 * 4,
    minerals: 8 + 1 * 5 + 3 * 3 + 2 * 3,
    organic: 6 + 1 * 4 + Math.floor(35 / 10),
    crystalDust: 25 + 1 * 20 + 1 * 10 + 2 * 25,
  });

  const lose = computeBattleRewards({ rarity: 'Legendary', dangerLevel: 4 }, false, { creepsKilled: 180 });
  assert.deepEqual(lose, {
    sovereigns: 40 * 4 + 60,
    metals: 2,
    minerals: 2,
    organic: 1,
    crystalDust: 5,
  });

  const legWin = computeBattleRewards(getConquestPlanetDef('cosmos_planet_17'), true, {
    creepsKilled: 250, // capped at 200 for sovereigns, 250/8=31 for metals
    relaysCaptured: 2,
    generalsDefeated: 1,
    troopsTrained: 20,
  });
  assert.equal(legWin.sovereigns, 180 * 3 + 120 * 4 + 200 * 4 + 2 * 35 + 1 * 120);
  assert.equal(legWin.metals, 10 + 3 * 6 + Math.floor(250 / 8) + 1 * 4);
});

test('HTTP /api/conquest/clear-orbit, secret planet report-battle, and upgradeColony wallet enforcement', async () => {
  const srv = await startServer();
  try {
    // Unauth clear-orbit -> 401
    assert.equal((await reqJson(srv.baseUrl, 'POST', '/api/conquest/clear-orbit', null, { planetId: 'planet_terra_verde' })).status, 401);

    const reg = await reqJson(srv.baseUrl, 'POST', '/api/account/register', null, {
      email: 'qa_audit@planetdiscover.test',
      username: 'QaAuditUser',
      password: 'StrongPassword123!',
      displayName: 'QaAuditUser',
      remember30d: false,
    });
    assert.equal(reg.status, 201);
    const { token, account } = reg.body;

    // clear-orbit via HTTP succeeds for planet_terra_verde
    const cleared = await reqJson(srv.baseUrl, 'POST', '/api/conquest/clear-orbit', token, {
      accountId: account.accountId,
      planetId: 'planet_terra_verde',
    });
    assert.equal(cleared.status, 200, JSON.stringify(cleared.body));
    assert.equal(cleared.body.orbitCleared, true);
    assert.equal(cleared.body.planetId, 'planet_terra_verde');

    // Secret planet battle report requires battleId nonce (422 without it) and succeeds with valid session (no 404 planet_not_found)
    const secNoNonce = await reqJson(srv.baseUrl, 'POST', '/api/conquest/report-battle', token, {
      accountId: account.accountId,
      planetId: 'cosmos_planet_14',
      won: true,
      heroLevel: 60,
      durationSeconds: 60,
    });
    assert.equal(secNoNonce.status, 422, JSON.stringify(secNoNonce.body));
    assert.equal(secNoNonce.body.code, 'battle_id_required');

    const secStart = await reqJson(srv.baseUrl, 'POST', '/api/conquest/start-battle', token, {
      accountId: account.accountId,
      planetId: 'cosmos_planet_14',
      heroLevel: 60,
    });
    assert.equal(secStart.status, 200, JSON.stringify(secStart.body));
    srv.advanceSeconds(60);

    const secWin = await reqJson(srv.baseUrl, 'POST', '/api/conquest/report-battle', token, {
      accountId: account.accountId,
      planetId: 'cosmos_planet_14',
      won: true,
      heroLevel: 60,
      battleId: secStart.body.battleId,
      creepsKilled: 12,
      relaysCaptured: 1,
      generalsDefeated: 1,
      troopsTrained: 10,
    });
    assert.equal(secWin.status, 200, JSON.stringify(secWin.body));
    assert.equal(secWin.body.won, true);
    assert.equal(secWin.body.durationSeconds, 60);

    // Found colony on planet_terra_verde requires winning ground battle after clear-orbit
    const terraStart = await reqJson(srv.baseUrl, 'POST', '/api/conquest/start-battle', token, {
      accountId: account.accountId,
      planetId: 'planet_terra_verde',
      heroLevel: 1,
    });
    assert.equal(terraStart.status, 200, JSON.stringify(terraStart.body));
    srv.advanceSeconds(10);
    const terraWin = await reqJson(srv.baseUrl, 'POST', '/api/conquest/report-battle', token, {
      accountId: account.accountId,
      planetId: 'planet_terra_verde',
      won: true,
      heroLevel: 1,
      battleId: terraStart.body.battleId,
    });
    assert.equal(terraWin.status, 200, JSON.stringify(terraWin.body));
    assert.equal(terraWin.body.groundBattleWon, true);

    const founded = await reqJson(srv.baseUrl, 'POST', '/api/conquest/found-colony', token, {
      accountId: account.accountId,
      planetId: 'planet_terra_verde',
    });
    assert.equal(founded.status, 200, JSON.stringify(founded.body));

    const noWallet = await reqJson(srv.baseUrl, 'POST', '/api/conquest/upgrade-colony', token, {
      accountId: account.accountId,
      planetId: 'planet_terra_verde',
    });
    assert.equal(noWallet.status, 422);
    assert.equal(noWallet.body.code, 'wallet_required');

    const poor = await reqJson(srv.baseUrl, 'POST', '/api/conquest/upgrade-colony', token, {
      accountId: account.accountId,
      planetId: 'planet_terra_verde',
      wallet: { sovereigns: 10, metals: 0, minerals: 0, organic: 0 },
    });
    assert.equal(poor.status, 422);
    assert.equal(poor.body.code, 'cannot_afford');

    const cost = computeColonyUpgradeCost(1);
    const okUp = await reqJson(srv.baseUrl, 'POST', '/api/conquest/upgrade-colony', token, {
      accountId: account.accountId,
      planetId: 'planet_terra_verde',
      wallet: cost,
    });
    assert.equal(okUp.status, 200, JSON.stringify(okUp.body));
  } finally {
    await srv.close();
  }
});

test('story_progression avoids silent 4096 truncation and returns 413 above 65536 chars', async () => {
  const srv = await startServer();
  try {
    const reg = await reqJson(srv.baseUrl, 'POST', '/api/account/register', null, {
      email: 'story_len@planetdiscover.test',
      username: 'StoryLenUser',
      password: 'StrongPassword123!',
      displayName: 'StoryLenUser',
      remember30d: false,
    });
    assert.equal(reg.status, 201);
    const accId = reg.body.account.accountId;

    const mediumPayload = 'x'.repeat(10000);
    const ok = srv.storyStore.updatePhaseProgress(accId, 'phase_ferrum_ix', {
      progressSerialized: mediumPayload,
    });
    assert.equal(ok.status, 200, JSON.stringify(ok.body));
    const row = srv.db.prepare('SELECT progress_serialized FROM account_phase_progress WHERE account_id = ? AND phase_id = ?').get(accId, 'phase_ferrum_ix');
    assert.equal(row.progress_serialized.length, 10000);

    const tooBig = srv.storyStore.updatePhaseProgress(accId, 'phase_ferrum_ix', {
      progressSerialized: 'y'.repeat(65537),
    });
    assert.equal(tooBig.status, 413);
    assert.equal(tooBig.body.code, 'progress_payload_too_large');
  } finally {
    await srv.close();
  }
});

test('database_schema.sql aligns accounts(id) FK and defines v_unified_cosmic_acts; terra_nova_base expanded catalog', () => {
  const schemaPath = path.join(__dirname, '..', 'database_schema.sql');
  const sql = fs.readFileSync(schemaPath, 'utf8');
  assert.ok(!sql.includes('REFERENCES accounts(account_id)'), 'No stale REFERENCES accounts(account_id) allowed');
  assert.ok(sql.includes('REFERENCES accounts(id)'), 'FKs must reference accounts(id)');
  assert.ok(sql.includes('CREATE VIEW IF NOT EXISTS v_unified_cosmic_acts'), 'Unified cosmic acts view required');

  assert.deepEqual(DEFAULT_BUILD_ZONE, { minX: -15, maxX: 15, minZ: -15, maxZ: 15 });
  assert.deepEqual(EXPANDED_BUILD_ZONE, { minX: -24, maxX: 24, minZ: -24, maxZ: 24 });
  assert.equal(BASE_BUILDING_CATALOG.length, 7);
  assert.equal(EXPANDED_BASE_BUILDING_CATALOG.length, 14);
});
