import test from 'node:test';
import assert from 'node:assert/strict';
import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';
import { createAccountHttpHandler, createAccountStore, openAccountDatabase } from '../account_store.mjs';
import { createStoryProgressionStore } from '../story_progression.mjs';
import {
  createSpaceMissionsHttpHandler,
  createSpaceMissionsStore,
} from '../space_missions.mjs';
import {
  computeCycleYield,
  computeGalacticBonuses,
  computeSiegeVictoryRewards,
  createPlanetConquestHttpHandler,
  createPlanetConquestStore,
  getConquestPlanetDef,
} from '../planet_conquest.mjs';
import { createMatchApp, createPvPServerState } from '../server.mjs';

const __filename = fileURLToPath(import.meta.url);
const __dirname = path.dirname(__filename);

async function reqJson(baseUrl, method, urlPath, token = null, body = null) {
  const headers = { Accept: 'application/json' };
  if (token) headers.Authorization = `Bearer ${token}`;
  if (body !== null) headers['Content-Type'] = 'application/json';
  const res = await fetch(baseUrl + urlPath, {
    method,
    headers,
    body: body !== null ? JSON.stringify(body) : undefined,
  });
  const json = await res.json();
  return { status: res.status, body: json };
}

async function registerPlayer(baseUrl, username, email) {
  const r = await reqJson(baseUrl, 'POST', '/api/account/register', null, {
    email,
    username,
    password: 'StrongPassword123!',
    displayName: username,
    remember30d: false,
  });
  assert.equal(r.status, 201);
  return { accountId: r.body.account.accountId, token: r.body.token };
}

test('Story progression: replay de Ato Cosmico paga 0 e nao altera saldo server', () => {
  const db = openAccountDatabase(':memory:');
  try {
    const store = createStoryProgressionStore(db);
    const accountId = 'acc_story_qa_1';
    db.prepare(`
      INSERT INTO accounts (id, username, username_norm, display_name, password_hash, created_at, updated_at)
      VALUES (?, 'story_qa_1', 'story_qa_1', 'Story QA 1', 'hash', '2026-12-31T00:00:00.000Z', '2026-12-31T00:00:00.000Z')
    `).run(accountId);
    const actId = 'cosmic_act_01_orion_ambush';

    const first = store.completeCosmicAct(accountId, { actId, enemyShipsDestroyed: 10 });
    assert.equal(first.status, 200);
    assert.equal(first.body.firstClear, true);
    assert.ok(first.body.rewards.gold > 0);
    assert.ok(first.body.rewards.dust > 0);

    const rowAfterFirst = db.prepare(
      'SELECT sovereigns_earned_server, crystal_dust_earned_server FROM account_story_progress WHERE account_id = ?',
    ).get(accountId);
    assert.equal(rowAfterFirst.sovereigns_earned_server, first.body.rewards.gold);
    assert.equal(rowAfterFirst.crystal_dust_earned_server, first.body.rewards.dust);

    const replay = store.completeCosmicAct(accountId, { actId, enemyShipsDestroyed: 25 });
    assert.equal(replay.status, 200);
    assert.equal(replay.body.firstClear, false);
    assert.equal(replay.body.rewards.gold, 0);
    assert.equal(replay.body.rewards.dust, 0);

    const rowAfterReplay = db.prepare(
      'SELECT sovereigns_earned_server, crystal_dust_earned_server FROM account_story_progress WHERE account_id = ?',
    ).get(accountId);
    assert.equal(rowAfterReplay.sovereigns_earned_server, rowAfterFirst.sovereigns_earned_server);
    assert.equal(rowAfterReplay.crystal_dust_earned_server, rowAfterFirst.crystal_dust_earned_server);
  } finally {
    db.close();
  }
});

test('Migration 20261225: idempotente 2x, cria v_unified_cosmic_acts e player_space_bounty_quotes sem duplicar atos', () => {
  const db = openAccountDatabase(':memory:');
  try {
    // Cria prerequisitos existentes no banco de producao
    db.exec(`
      CREATE TABLE IF NOT EXISTS account_cosmic_acts (
        account_id TEXT NOT NULL,
        act_id TEXT NOT NULL,
        enemy_ships_destroyed INTEGER NOT NULL DEFAULT 0,
        revealed_body_id TEXT NOT NULL DEFAULT '',
        completed_at TEXT NOT NULL,
        PRIMARY KEY (account_id, act_id)
      );
      CREATE TABLE IF NOT EXISTS player_cosmic_acts (
        account_id TEXT NOT NULL,
        act_id TEXT NOT NULL,
        act_number INTEGER NOT NULL DEFAULT 0,
        revealed_planet_id TEXT NOT NULL DEFAULT '',
        best_player_kills INTEGER NOT NULL DEFAULT 0,
        clears_count INTEGER NOT NULL DEFAULT 1,
        first_completed_at TEXT NOT NULL,
        last_completed_at TEXT NOT NULL,
        PRIMARY KEY (account_id, act_id)
      );
    `);

    const sqlPath = path.resolve(__dirname, '../migrations/20261225_campaign_and_open_world_habitats.sql');
    const sql = fs.readFileSync(sqlPath, 'utf8');
    db.exec(sql);
    db.exec(sql); // segunda execucao garante idempotencia

    const viewRow = db.prepare("SELECT type FROM sqlite_master WHERE name = 'v_unified_cosmic_acts'").get();
    assert.equal(viewRow?.type, 'view');
    const quoteRow = db.prepare("SELECT type FROM sqlite_master WHERE name = 'player_space_bounty_quotes'").get();
    assert.equal(quoteRow?.type, 'table');

    db.prepare(`
      INSERT INTO account_cosmic_acts (account_id, act_id, enemy_ships_destroyed, revealed_body_id, completed_at)
      VALUES ('acc_u', 'cosmic_act_01_orion_ambush', 10, 'planet_terra_verde', '2026-12-27T00:00:00Z'),
             ('acc_u', 'cosmic_act_02_cathedral_blockade', 15, 'planet_oceania', '2026-12-27T01:00:00Z')
    `).run();
    db.prepare(`
      INSERT INTO player_cosmic_acts (account_id, act_id, act_number, revealed_planet_id, best_player_kills, clears_count, first_completed_at, last_completed_at)
      VALUES ('acc_u', 'cosmic_act_01_orion_ambush', 1, 'planet_terra_verde', 12, 2, '2026-12-27T00:00:00Z', '2026-12-27T02:00:00Z')
    `).run();

    const unified = db.prepare('SELECT act_id, clears_count FROM v_unified_cosmic_acts WHERE account_id = ? ORDER BY act_id ASC').all('acc_u');
    assert.equal(unified.length, 2);
    assert.equal(unified[0].act_id, 'cosmic_act_01_orion_ambush');
    assert.equal(unified[0].clears_count, 2);
    assert.equal(unified[1].act_id, 'cosmic_act_02_cathedral_blockade');
    assert.equal(unified[1].clears_count, 1);
  } finally {
    db.close();
  }
});

test('Space Missions: quotes persistem em SQLite apos restart, pilotLevel e clampado por saves e completeBounty exige tempo minimo', async () => {
  let fakeNowMs = Date.parse('2026-12-28T12:00:00Z');
  const db = openAccountDatabase(':memory:');
  const accountStore = createAccountStore(db);
  const spaceStore1 = createSpaceMissionsStore(db, { now: () => fakeNowMs });
  const app1 = createMatchApp(createPvPServerState(), async () => {}, {
    accountHandler: createAccountHttpHandler(accountStore),
    spaceMissionsHandler: createSpaceMissionsHttpHandler(accountStore, spaceStore1, { limiter: { hit: () => ({ allowed: true }) } }),
    accountStore,
  });
  await new Promise((r) => app1.listen(0, '127.0.0.1', r));
  const baseUrl1 = `http://127.0.0.1:${app1.address().port}`;
  let app1Closed = false;
  let app2 = null;

  try {
    const p1 = await registerPlayer(baseUrl1, 'AuditPilot1', 'auditpilot1@planetdiscover.test');

    // Insere save valido na tabela saves migrada (heroi nivel 10)
    db.prepare(
      'INSERT INTO saves (account_id, slot, data, version, size_bytes, updated_at, hero_level) VALUES (?, ?, ?, ?, ?, ?, ?)',
    ).run(p1.accountId, 'slot_1', '{}', 1, 2, '2026-12-28T12:00:00Z', 10);

    // Tenta spoofar pilotLevel=120 em chapterOrder=0 -> deve ser clampado para <= 15 (10 + 5 grace)
    const listCh0 = await reqJson(baseUrl1, 'GET', `/api/space/bounties?accountId=${p1.accountId}&pilotLevel=120&chapterOrder=0`, p1.token);
    assert.equal(listCh0.status, 200);
    assert.equal(listCh0.body.bounties.length, 4);
    const quoteRow = db.prepare(
      'SELECT pilot_level FROM player_space_bounty_quotes WHERE account_id = ? AND chapter_order = 0',
    ).get(p1.accountId);
    assert.equal(quoteRow?.pilot_level, 15);
    const targetBounty = listCh0.body.bounties[0];

    app1.closeAllConnections?.();
    await new Promise((r) => app1.close(r));
    app1Closed = true;

    // Reinicia store/servidor reutilizando o mesmo DB (sem RAM compartilhada)
    const spaceStore2 = createSpaceMissionsStore(db, { now: () => fakeNowMs });
    app2 = createMatchApp(createPvPServerState(), async () => {}, {
      accountHandler: createAccountHttpHandler(accountStore),
      spaceMissionsHandler: createSpaceMissionsHttpHandler(accountStore, spaceStore2, { limiter: { hit: () => ({ allowed: true }) } }),
      accountStore,
    });
    await new Promise((r) => app2.listen(0, '127.0.0.1', r));
    const baseUrl2 = `http://127.0.0.1:${app2.address().port}`;

    const acceptRes = await reqJson(baseUrl2, 'POST', '/api/space/bounties/accept', p1.token, {
      accountId: p1.accountId,
      bountyId: targetBounty.bountyId,
      pilotLevel: 120,
    });
    assert.equal(acceptRes.status, 200);
    assert.equal(acceptRes.body.alreadyActive, false);
    assert.equal(acceptRes.body.bounty.rewards.sovereigns, targetBounty.rewards.sovereigns, 'Quote deve persistir em SQLite apos restart sem escalar para Nv.120.');

    // Completar instantaneamente mesmo enviando elapsedSeconds: 999 -> 422 bounty_too_fast (valida relógio real do server)
    const tooFast = await reqJson(baseUrl2, 'POST', '/api/space/bounties/complete', p1.token, {
      accountId: p1.accountId,
      bountyId: targetBounty.bountyId,
      success: true,
      elapsedSeconds: 999,
    });
    assert.equal(tooFast.status, 422);
    assert.equal(tooFast.body.code, 'bounty_too_fast');

    // Avança relógio real do servidor >= 5s -> 200 OK
    fakeNowMs += 12 * 1000;
    const okComplete = await reqJson(baseUrl2, 'POST', '/api/space/bounties/complete', p1.token, {
      accountId: p1.accountId,
      bountyId: targetBounty.bountyId,
      success: true,
      elapsedSeconds: 1,
    });
    assert.equal(okComplete.status, 200);
    assert.equal(okComplete.body.ok, true);
    assert.equal(okComplete.body.elapsedSeconds, 12);
  } finally {
    if (!app1Closed) {
      app1.closeAllConnections?.();
      await new Promise((r) => app1.close(r));
    }
    if (app2) {
      app2.closeAllConnections?.();
      await new Promise((r) => app2.close(r));
    }
    db.close();
  }
});

test('Planet Conquest: clear-orbit valida heroLevel, report-battle exige nivel/orbita DB, wallet estrita e paridade de cerco/galacticMult', async () => {
  let fakeNowMs = Date.parse('2026-12-28T12:00:00Z');
  const db = openAccountDatabase(':memory:');
  const accountStore = createAccountStore(db);
  const conquestStore = createPlanetConquestStore(db, { now: () => fakeNowMs });
  const app = createMatchApp(createPvPServerState(), async () => {}, {
    accountHandler: createAccountHttpHandler(accountStore),
    planetConquestHandler: createPlanetConquestHttpHandler(accountStore, conquestStore, { limiter: { hit: () => ({ allowed: true }) } }),
    accountStore,
  });
  await new Promise((r) => app.listen(0, '127.0.0.1', r));
  const baseUrl = `http://127.0.0.1:${app.address().port}`;

  try {
    const p1 = await registerPlayer(baseUrl, 'AuditConq1', 'auditconq1@planetdiscover.test');

    // clear-orbit rejeita heroLevel abaixo de requiredMinLevel
    const lowOrbit = await reqJson(baseUrl, 'POST', '/api/conquest/clear-orbit', p1.token, {
      accountId: p1.accountId,
      planetId: 'planet_eclipse',
      heroLevel: 1,
    });
    assert.equal(lowOrbit.status, 403);
    assert.equal(lowOrbit.body.code, 'level_required');

    // report-battle sem heroLevel assume 1 e rejeita planeta de nivel alto
    const missingLvlBattle = await reqJson(baseUrl, 'POST', '/api/conquest/report-battle', p1.token, {
      accountId: p1.accountId,
      planetId: 'planet_eclipse',
      won: true,
    });
    assert.equal(missingLvlBattle.status, 403);
    assert.equal(missingLvlBattle.body.code, 'level_required');

    // report-battle rejeita orbitCleared:true cego em Terra Nova
    const blindOrbit = await reqJson(baseUrl, 'POST', '/api/conquest/report-battle', p1.token, {
      accountId: p1.accountId,
      planetId: 'planet_terra_verde',
      won: true,
      orbitCleared: true,
      heroLevel: 1,
      durationSeconds: 30,
    });
    assert.equal(blindOrbit.status, 409);
    assert.equal(blindOrbit.body.code, 'orbit_not_cleared');

    // Fluxo valido -> Fundacao -> validacao estrita de wallet em upgrade-colony
    assert.equal((await reqJson(baseUrl, 'POST', '/api/conquest/clear-orbit', p1.token, {
      accountId: p1.accountId,
      planetId: 'planet_terra_verde',
      heroLevel: 1,
    })).status, 200);
    const sb = await reqJson(baseUrl, 'POST', '/api/conquest/start-battle', p1.token, {
      accountId: p1.accountId,
      planetId: 'planet_terra_verde',
      heroLevel: 1,
    });
    assert.equal(sb.status, 200);
    fakeNowMs += 30 * 1000;
    assert.equal((await reqJson(baseUrl, 'POST', '/api/conquest/report-battle', p1.token, {
      accountId: p1.accountId,
      planetId: 'planet_terra_verde',
      won: true,
      heroLevel: 1,
      durationSeconds: 30,
      battleId: sb.body.battleId,
    })).status, 200);
    assert.equal((await reqJson(baseUrl, 'POST', '/api/conquest/found-colony', p1.token, {
      accountId: p1.accountId,
      planetId: 'planet_terra_verde',
      tileX: 5,
      tileZ: 5,
    })).status, 200);

    const noWallet = await reqJson(baseUrl, 'POST', '/api/conquest/upgrade-colony', p1.token, {
      accountId: p1.accountId,
      planetId: 'planet_terra_verde',
    });
    assert.equal(noWallet.status, 422);
    assert.equal(noWallet.body.code, 'wallet_required');

    const badWallet = await reqJson(baseUrl, 'POST', '/api/conquest/upgrade-colony', p1.token, {
      accountId: p1.accountId,
      planetId: 'planet_terra_verde',
      wallet: { sovereigns: -10, metals: 100, minerals: 100, organic: 100 },
    });
    assert.equal(badWallet.status, 400);
    assert.equal(badWallet.body.code, 'invalid_wallet');

    // Paridade 1:1 de recompensas de cerco com PlanetConquestSystem.cs
    const terraDef = getConquestPlanetDef('planet_terra_verde');
    for (const lv of [1, 3, 5]) {
      const r = computeSiegeVictoryRewards(terraDef, lv);
      assert.deepEqual(r, {
        sovereigns: 260 + lv * 140,
        crystalDust: 35 + lv * 20,
        metals: 6 + lv * 4,
        minerals: 6 + lv * 4,
        organic: 4 + lv * 3,
      });
    }

    // Paridade de galacticMult nos tributos pendentes
    fakeNowMs += 3600 * 1000;
    const st = await reqJson(baseUrl, 'GET', `/api/conquest/state?accountId=${p1.accountId}`, p1.token);
    assert.equal(st.status, 200);
    const rec = st.body.state.records.find((x) => x.planetId === 'planet_terra_verde');
    const gMult = computeGalacticBonuses([{ planet_id: 'planet_terra_verde', colony_level: 1 }]).passiveProductionMultiplier;
    const baseY = computeCycleYield(terraDef, 1);
    assert.ok(gMult > 1.0);
    assert.equal(rec.pendingCycles, 12);
    assert.equal(rec.pendingSovereigns, Math.round(baseY.sovereigns * gMult) * rec.pendingCycles);
  } finally {
    app.closeAllConnections?.();
    await new Promise((r) => app.close(r));
    db.close();
  }
});
