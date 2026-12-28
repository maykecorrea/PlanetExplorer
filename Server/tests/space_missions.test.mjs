import test from 'node:test';
import assert from 'node:assert/strict';
import { createAccountHttpHandler, createAccountStore, openAccountDatabase } from '../account_store.mjs';
import { createCompleteGameDatabase } from '../game_database.mjs';
import {
  COSMIC_ACTS_CATALOG,
  SPACE_BOUNTY_TYPES,
  createSpaceMissionsHttpHandler,
  createSpaceMissionsStore,
  generateDailyBounties,
} from '../space_missions.mjs';
import { createMatchApp, createPvPServerState } from '../server.mjs';

async function startSpaceTestServer() {
  let fakeNowMs = Date.parse('2026-12-25T12:00:00Z');
  const db = openAccountDatabase(':memory:');
  const accountStore = createAccountStore(db);
  const spaceStore = createSpaceMissionsStore(db, { now: () => fakeNowMs });
  const accountHandler = createAccountHttpHandler(accountStore);
  const spaceMissionsHandler = createSpaceMissionsHttpHandler(accountStore, spaceStore, {
    limiter: { hit: () => ({ allowed: true }) },
  });
  const app = createMatchApp(createPvPServerState(), async () => {}, {
    accountHandler,
    spaceMissionsHandler,
    accountStore,
  });

  await new Promise((resolve) => app.listen(0, '127.0.0.1', resolve));
  const { port } = app.address();
  const baseUrl = `http://127.0.0.1:${port}`;
  return {
    baseUrl,
    advanceSeconds: (sec) => { fakeNowMs += Math.round(sec * 1000); },
    advanceDays: (days) => { fakeNowMs += Math.round(days * 86400 * 1000); },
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

test('Space Missions unit: 10 Atos Cósmicos oficiais, determinismo das bounties e CRUD game_database', () => {
  assert.equal(COSMIC_ACTS_CATALOG.length, 10);
  const expectedIds = [
    'cosmic_act_01_orion_ambush',
    'cosmic_act_02_cathedral_blockade',
    'cosmic_act_03_aetherion_siege',
    'cosmic_act_04_leviathan_horizon',
    'cosmic_act_05_planetary_ark_defense',
    'cosmic_act_06_world_eater_twilight',
    'cosmic_act_07_debris_rift_ambush',
    'cosmic_act_08_eclipse_fleet_clash',
    'cosmic_act_09_omega_storm_convoy',
    'cosmic_act_10_anu_core_convergence',
  ];
  assert.deepEqual(COSMIC_ACTS_CATALOG.map((a) => a.actId), expectedIds);

  const b1 = generateDailyBounties({ accountId: 'acc_1', utcDay: '2026-12-25', pilotLevel: 25, chapterOrder: 3 });
  const b2 = generateDailyBounties({ accountId: 'acc_1', utcDay: '2026-12-25', pilotLevel: 25, chapterOrder: 3 });
  const bNextDay = generateDailyBounties({ accountId: 'acc_1', utcDay: '2026-12-26', pilotLevel: 25, chapterOrder: 3 });
  assert.equal(b1.length, 4);
  assert.deepEqual(b1.map((b) => b.type), SPACE_BOUNTY_TYPES.map((t) => t.type));
  assert.deepEqual(b1, b2);
  assert.notEqual(b1[0].bountyId, bNextDay[0].bountyId);

  // CRUD em game_database.mjs
  const gameDb = createCompleteGameDatabase();
  assert.equal(gameDb.upsertCosmicAct('acc_1', expectedIds[0], { clearsCount: 1 }).ok, true);
  assert.equal(gameDb.listCosmicActs('acc_1').length, 1);
  assert.equal(gameDb.getCosmicAct('acc_1', expectedIds[0]).clearsCount, 1);

  assert.equal(gameDb.upsertSpaceBounty('acc_1', 'bty_test_1', { status: 'active' }).ok, true);
  assert.equal(gameDb.listSpaceBounties('acc_1').length, 1);
  assert.equal(gameDb.deleteSpaceBounty('acc_1', 'bty_test_1').ok, true);
  assert.equal(gameDb.listSpaceBounties('acc_1').length, 0);
});

test('Space Missions HTTP: auth, 10 Atos Cósmicos I-X idempotentes, Bounties determinísticas, accept/complete anti-replay', async () => {
  const srv = await startSpaceTestServer();
  try {
    // 1. Auth 401
    assert.equal((await reqJson(srv.baseUrl, 'GET', '/api/space/state')).status, 401);
    assert.equal((await reqJson(srv.baseUrl, 'GET', '/api/space/bounties')).status, 401);

    const p1 = await registerPlayer(srv.baseUrl, 'StarPilot1', 'pilot1@planetdiscover.test');
    const p2 = await registerPlayer(srv.baseUrl, 'StarPilot2', 'pilot2@planetdiscover.test');

    // Spoofing accountId -> 403
    assert.equal((await reqJson(srv.baseUrl, 'GET', `/api/space/state?accountId=${p2.accountId}`, p1.token)).status, 403);

    // Ato inválido -> 404
    const badAct = await reqJson(srv.baseUrl, 'POST', '/api/space/act/complete', p1.token, {
      accountId: p1.accountId,
      actId: 'cosmic_act_99_fake',
    });
    assert.equal(badAct.status, 404);
    assert.equal(badAct.body.code, 'cosmic_act_not_found');

    // Anti-skip: tentar Ato II antes do Ato I -> 409
    const skipAct = await reqJson(srv.baseUrl, 'POST', '/api/space/act/complete', p1.token, {
      accountId: p1.accountId,
      actId: 'cosmic_act_02_cathedral_blockade',
    });
    assert.equal(skipAct.status, 409);
    assert.equal(skipAct.body.code, 'previous_act_required');

    // Completa todos os 10 Atos Cósmicos em sequência
    for (const act of COSMIC_ACTS_CATALOG) {
      const first = await reqJson(srv.baseUrl, 'POST', '/api/space/act/complete', p1.token, {
        accountId: p1.accountId,
        actId: act.actId,
        playerKills: 12,
        objectiveIntegrity01: 0.92,
        durationSeconds: 145,
      });
      assert.equal(first.status, 200);
      assert.equal(first.body.ok, true);
      assert.equal(first.body.firstTime, true);
      assert.equal(first.body.actId, act.actId);
      assert.equal(first.body.revealedPlanetId, act.revealedPlanetId);
      assert.equal(first.body.rewards.sovereigns, act.rewards.sovereigns);
      assert.equal(first.body.rewards.crystalDust, act.rewards.crystalDust);
    }

    // Replay idempotente do Ato I: firstTime = false e recompensa zerada
    const replay = await reqJson(srv.baseUrl, 'POST', '/api/space/act/complete', p1.token, {
      accountId: p1.accountId,
      actId: 'cosmic_act_01_orion_ambush',
      playerKills: 20,
      objectiveIntegrity01: 1.0,
      durationSeconds: 110,
    });
    assert.equal(replay.status, 200);
    assert.equal(replay.body.firstTime, false);
    assert.equal(replay.body.rewards.sovereigns, 0);
    assert.equal(replay.body.rewards.crystalDust, 0);

    // Verifica state consolidado
    const st = await reqJson(srv.baseUrl, 'GET', `/api/space/state?accountId=${p1.accountId}`, p1.token);
    assert.equal(st.status, 200);
    assert.equal(st.body.completedActIds.length, 10);
    assert.equal(st.body.actRecords.length, 10);
    const act1Rec = st.body.actRecords.find((r) => r.actId === 'cosmic_act_01_orion_ambush');
    assert.equal(act1Rec.clearsCount, 2);
    assert.equal(act1Rec.bestPlayerKills, 20);
    assert.equal(act1Rec.bestDurationSeconds, 110);

    // Bounties determinísticas diárias/setor (formato unificado bounty_{YYYYMMDD}_ch{chapterOrder}_{kindKey}_{slotIndex})
    const bList = await reqJson(srv.baseUrl, 'GET', `/api/space/bounties?accountId=${p1.accountId}&pilotLevel=35&chapterOrder=4`, p1.token);
    assert.equal(bList.status, 200);
    assert.equal(bList.body.bounties.length, 4);
    const canonicalRegex = /^bounty_\d{8}_ch4_(corsair_hunt|distress_beacon|convoy_intercept|anomaly_scan)_[0-3]$/;
    for (const b of bList.body.bounties) {
      assert.match(b.bountyId, canonicalRegex);
      assert.equal(typeof b.planetId, 'string');
      assert.ok(b.planetId.length > 0);
      assert.equal(typeof b.sectorName, 'string');
      assert.ok(b.sectorName.length > 0);
      assert.equal(typeof b.title, 'string');
      assert.ok(b.title.length > 0);
      assert.equal(typeof b.description, 'string');
      assert.ok(b.description.length > 0);
      assert.equal(typeof b.difficulty, 'number');
      assert.equal(typeof b.targetCount, 'number');
      assert.equal(typeof b.progress, 'number');
      assert.equal(typeof b.timeLimitSeconds, 'number');
      assert.ok(b.timeLimitSeconds > 0);
      assert.equal(typeof b.acceptedAt, 'string');
      assert.equal(typeof b.completedAt, 'string');
    }
    assert.equal(bList.body.bounties[0].bountyId, 'bounty_20261225_ch4_corsair_hunt_0');

    const bListAgain = await reqJson(srv.baseUrl, 'GET', `/api/space/bounties?accountId=${p1.accountId}&pilotLevel=35&chapterOrder=4`, p1.token);
    assert.deepEqual(
      bList.body.bounties.map((b) => b.bountyId),
      bListAgain.body.bounties.map((b) => b.bountyId),
    );

    const targetBounty = bList.body.bounties[0];

    // Completar sem aceitar -> 404
    const notActive = await reqJson(srv.baseUrl, 'POST', '/api/space/bounties/complete', p1.token, {
      accountId: p1.accountId,
      bountyId: targetBounty.bountyId,
      success: true,
      elapsedSeconds: 90,
    });
    assert.equal(notActive.status, 404);

    // Bounty canônica com slot inválido / forjada -> 404
    const forgedCanonical = await reqJson(srv.baseUrl, 'POST', '/api/space/bounties/accept', p2.token, {
      accountId: p2.accountId,
      bountyId: 'bounty_20261225_ch4_corsair_hunt_2',
    });
    assert.equal(forgedCanonical.status, 404);

    // Retrocompatibilidade: bounty legado bty_* de outra conta continua sendo rejeitada com 404
    const p1Legacy = generateDailyBounties({ accountId: p1.accountId, utcDay: '2026-12-25', pilotLevel: 35, chapterOrder: 4, legacyFormat: true })[0];
    const foreignLegacyAccept = await reqJson(srv.baseUrl, 'POST', '/api/space/bounties/accept', p2.token, {
      accountId: p2.accountId,
      bountyId: p1Legacy.bountyId,
    });
    assert.equal(foreignLegacyAccept.status, 404);

    // Aceita bounty válida no formato unificado
    const acc = await reqJson(srv.baseUrl, 'POST', '/api/space/bounties/accept', p1.token, {
      accountId: p1.accountId,
      bountyId: targetBounty.bountyId,
    });
    assert.equal(acc.status, 200);
    assert.equal(acc.body.alreadyActive, false);
    assert.equal(acc.body.bounty.status, 'active');
    assert.equal(acc.body.bounty.planetId, targetBounty.planetId);
    assert.equal(acc.body.bounty.sectorName, targetBounty.sectorName);
    assert.equal(acc.body.bounty.title, targetBounty.title);
    assert.equal(acc.body.bounty.description, targetBounty.description);
    assert.equal(acc.body.bounty.difficulty, targetBounty.difficulty);
    assert.equal(acc.body.bounty.targetCount, targetBounty.targetCount);
    assert.equal(acc.body.bounty.progress, 0);
    assert.equal(acc.body.bounty.timeLimitSeconds, targetBounty.timeLimitSeconds);
    assert.ok(acc.body.bounty.acceptedAt.length > 0);
    assert.equal(acc.body.bounty.completedAt, '');

    // Aceitar novamente é idempotente
    const accDup = await reqJson(srv.baseUrl, 'POST', '/api/space/bounties/accept', p1.token, {
      accountId: p1.accountId,
      bountyId: targetBounty.bountyId,
    });
    assert.equal(accDup.status, 200);
    assert.equal(accDup.body.alreadyActive, true);

    // Falhar bounty -> zero recompensa, permite re-aceitar e concluir depois
    const failBty = await reqJson(srv.baseUrl, 'POST', '/api/space/bounties/complete', p1.token, {
      accountId: p1.accountId,
      bountyId: targetBounty.bountyId,
      success: false,
      elapsedSeconds: 60,
    });
    assert.equal(failBty.status, 200);
    assert.equal(failBty.body.success, false);
    assert.equal(failBty.body.rewards.sovereigns, 0);

    const reAcc = await reqJson(srv.baseUrl, 'POST', '/api/space/bounties/accept', p1.token, {
      accountId: p1.accountId,
      bountyId: targetBounty.bountyId,
    });
    assert.equal(reAcc.status, 200);
    assert.equal(reAcc.body.bounty.status, 'active');

    // Tentar concluir instantaneamente enviando elapsedSeconds: 999 -> 422 bounty_too_fast
    const forgedFast = await reqJson(srv.baseUrl, 'POST', '/api/space/bounties/complete', p1.token, {
      accountId: p1.accountId,
      bountyId: targetBounty.bountyId,
      success: true,
      elapsedSeconds: 999,
    });
    assert.equal(forgedFast.status, 422);
    assert.equal(forgedFast.body.code, 'bounty_too_fast');

    // Avança relógio real do servidor (>= 5s) -> conclui com recompensas autoritativas
    srv.advanceSeconds(125);
    const winBty = await reqJson(srv.baseUrl, 'POST', '/api/space/bounties/complete', p1.token, {
      accountId: p1.accountId,
      bountyId: targetBounty.bountyId,
      success: true,
      elapsedSeconds: 125,
    });
    assert.equal(winBty.status, 200);
    assert.equal(winBty.body.success, true);
    assert.equal(winBty.body.elapsedSeconds, 125);
    assert.equal(winBty.body.rewards.sovereigns, targetBounty.rewards.sovereigns);
    assert.equal(winBty.body.rewards.pilotXp, targetBounty.rewards.pilotXp);
    assert.equal(winBty.body.rewards.crystalDust, targetBounty.rewards.crystalDust);
    assert.equal(winBty.body.rewards.blueprintId, targetBounty.rewards.blueprintId);

    // Anti-replay na bounty concluída -> 409
    const replayBty = await reqJson(srv.baseUrl, 'POST', '/api/space/bounties/complete', p1.token, {
      accountId: p1.accountId,
      bountyId: targetBounty.bountyId,
      success: true,
      elapsedSeconds: 100,
    });
    assert.equal(replayBty.status, 409);
    assert.equal(replayBty.body.code, 'bounty_already_completed');

    // Verifica state final com completedBountyIds
    const stFinal = await reqJson(srv.baseUrl, 'GET', `/api/space/state?accountId=${p1.accountId}`, p1.token);
    assert.equal(stFinal.body.activeBounties.length, 0);
    assert.ok(stFinal.body.completedBountyIds.includes(targetBounty.bountyId));

    // Verifica campos DTO preenchidos em listBounties após conclusão
    const bListAfter = await reqJson(srv.baseUrl, 'GET', `/api/space/bounties?accountId=${p1.accountId}&pilotLevel=35&chapterOrder=4`, p1.token);
    const doneRow = bListAfter.body.bounties.find((b) => b.bountyId === targetBounty.bountyId);
    assert.equal(doneRow.completed, true);
    assert.equal(doneRow.progress, doneRow.targetCount);
    assert.ok(doneRow.acceptedAt.length > 0);
    assert.ok(doneRow.completedAt.length > 0);

    // Novo dia UTC gera novo pool de bounties
    srv.advanceDays(1);
    const nextDayList = await reqJson(srv.baseUrl, 'GET', `/api/space/bounties?accountId=${p1.accountId}&pilotLevel=35&chapterOrder=4`, p1.token);
    assert.equal(nextDayList.status, 200);
    assert.notEqual(nextDayList.body.bounties[0].bountyId, targetBounty.bountyId);
    assert.equal(nextDayList.body.bounties[0].bountyId, 'bounty_20261226_ch4_corsair_hunt_0');
  } finally {
    await srv.close();
  }
});
