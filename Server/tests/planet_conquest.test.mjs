import test from 'node:test';
import assert from 'node:assert/strict';
import fs from 'node:fs';
import os from 'node:os';
import path from 'node:path';
import { createAccountHttpHandler, createAccountStore, openAccountDatabase } from '../account_store.mjs';
import { createCompleteGameDatabase } from '../game_database.mjs';
import {
  BATTLE_NONCE_TTL_MS,
  COLONY_UPGRADE_CANCEL_REFUND_RATIO,
  COLONY_UPGRADE_DURATION_SECONDS,
  CONQUEST_STAGE,
  DEFEAT_REWARD_COOLDOWN_MS,
  IDEMPOTENCY_KEY_TTL_MS,
  MAX_ACCUMULATED_CYCLES,
  MAX_COLONY_LEVEL,
  MAX_DEFENSE_SIEGE_MITIGATION,
  MAX_IDEMPOTENCY_KEY_LENGTH,
  MAX_PENDING_BATTLES_PER_ACCOUNT,
  MIN_BATTLE_DURATION_SECONDS,
  MIN_COLONY_LEVEL_FOR_SIEGE,
  MIN_DEFEAT_REWARD_SECONDS,
  OPEN_WORLD_HALF_TILES,
  PLANET_CONQUEST_CATALOG,
  REPEAT_WIN_REWARD_CAP,
  REPEAT_WIN_REWARD_MULTIPLIER,
  SIEGE_COOLDOWN_MS,
  SIEGE_TRIBUTE_MULTIPLIER,
  computeBattleRewards,
  computeColonyUpgradeCost,
  computeColonyUpgradeRefund,
  computeCycleYield,
  computeGalacticBonuses,
  computeSiegeVictoryRewards,
  createPlanetConquestHttpHandler,
  createPlanetConquestStore,
  ensurePlanetConquestSchema,
  evaluateSiegeTributeMultiplier,
  getColonyUpgradeDurationSeconds,
  getConquestPlanetDef,
  roundHalfToEven,
} from '../planet_conquest.mjs';
import {
  createStoryProgressionHttpHandler,
  createStoryProgressionStore,
  ensureStoryProgressionSchema,
} from '../story_progression.mjs';
import { createMatchApp, createPvPServerState } from '../server.mjs';

const TEST_INTERNAL_KEY = 'test-conquest-internal-key-2026';

async function startConquestTestServer(opts = {}) {
  let fakeNowMs = opts.initialNowMs ?? Date.parse('2026-12-25T12:00:00Z');
  const dbPath = opts.dbPath || ':memory:';
  const db = openAccountDatabase(dbPath);
  const noLimit = { hit: () => ({ allowed: true }), peek: () => ({ allowed: true }), reset: () => {} };
  const conquestLimiter = opts.limiter || noLimit;
  const accountStore = createAccountStore(db);
  const conquestStore = createPlanetConquestStore(db, {
    now: () => fakeNowMs,
    ...(opts.storeOptions || {}),
  });
  const storyStore = createStoryProgressionStore(db, {
    now: () => fakeNowMs,
    planetConquestStore: conquestStore,
  });
  const accountHandler = createAccountHttpHandler(accountStore, { limiter: noLimit });
  const storyProgressionHandler = createStoryProgressionHttpHandler(accountStore, storyStore, { limiter: noLimit });
  const planetConquestHandler = createPlanetConquestHttpHandler(accountStore, conquestStore, {
    limiter: conquestLimiter,
    internalKey: opts.internalKey !== undefined ? opts.internalKey : TEST_INTERNAL_KEY,
  });
  const app = createMatchApp(createPvPServerState(), async () => {}, {
    accountHandler,
    storyProgressionHandler,
    planetConquestHandler,
    accountStore,
  });

  await new Promise((resolve) => app.listen(0, '127.0.0.1', resolve));
  const { port } = app.address();
  const baseUrl = `http://127.0.0.1:${port}`;
  return {
    baseUrl,
    db,
    accountStore,
    conquestStore,
    storyStore,
    getNowMs: () => fakeNowMs,
    advanceSeconds: (sec) => { fakeNowMs += Math.round(sec * 1000); },
    close: () => new Promise((resolve) => {
      app.closeAllConnections?.();
      app.close(() => { db.close(); resolve(); });
    }),
  };
}

async function reqJson(baseUrl, method, urlPath, token = null, body = null, extraHeaders = {}) {
  const headers = { Accept: 'application/json', ...extraHeaders };
  if (token) headers.Authorization = `Bearer ${token}`;
  if (body !== null) headers['Content-Type'] = 'application/json';
  const res = await fetch(baseUrl + urlPath, {
    method,
    headers,
    body: body !== null ? JSON.stringify(body) : undefined,
  });
  const json = await res.json();
  return { status: res.status, body: json, headers: res.headers };
}

async function reqRaw(baseUrl, method, urlPath, token = null, rawBody = undefined, extraHeaders = {}) {
  const headers = { Accept: 'application/json', ...extraHeaders };
  if (token) headers.Authorization = `Bearer ${token}`;
  if (rawBody !== undefined) headers['Content-Type'] = 'application/json';
  const res = await fetch(baseUrl + urlPath, {
    method,
    headers,
    body: rawBody,
  });
  const text = await res.text();
  let json = null;
  try {
    json = JSON.parse(text);
  } catch {
    json = null;
  }
  return { status: res.status, body: json, text, headers: res.headers };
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

async function startBattleNonce(baseUrl, token, planetId, heroLevel = 1, kind = undefined) {
  const body = { planetId, heroLevel };
  if (kind !== undefined) body.kind = kind;
  const r = await reqJson(baseUrl, 'POST', '/api/conquest/start-battle', token, body);
  assert.equal(r.status, 200, JSON.stringify(r.body));
  return r.body;
}

async function startSiegeNonce(baseUrl, token, planetId) {
  const r = await reqJson(baseUrl, 'POST', '/api/conquest/start-siege-battle', token, { planetId });
  assert.equal(r.status, 200, JSON.stringify(r.body));
  assert.equal(r.body.kind, 'siege');
  return r.body;
}

async function conquerPlanet(srv, token, planetId, { heroLevel = 1, clearOrbitFirst = true, tileX = 9, tileZ = -2 } = {}) {
  if (clearOrbitFirst) {
    const clr = await reqJson(srv.baseUrl, 'POST', '/api/conquest/clear-orbit', token, { planetId, heroLevel });
    assert.equal(clr.status, 200, JSON.stringify(clr.body));
  }
  const sb = await startBattleNonce(srv.baseUrl, token, planetId, heroLevel);
  srv.advanceSeconds(30);
  const rep = await reqJson(srv.baseUrl, 'POST', '/api/conquest/report-battle', token, {
    planetId,
    won: true,
    heroLevel,
    battleId: sb.battleId,
  });
  assert.equal(rep.status, 200, JSON.stringify(rep.body));
  const fnd = await reqJson(srv.baseUrl, 'POST', '/api/conquest/found-colony', token, {
    planetId,
    tileX,
    tileZ,
    heroLevel,
  });
  assert.equal(fnd.status, 200, JSON.stringify(fnd.body));
  return fnd.body;
}

test('Planet Conquest unit: fórmulas de rendimento, custo de upgrade, recompensas de batalha e cerco escalado', () => {
  const terra = getConquestPlanetDef('planet_terra_verde');
  assert.ok(terra);
  assert.equal(terra.defaultOrbitCleared, false);

  const y1 = computeCycleYield(terra, 1);
  assert.equal(y1.sovereigns, 55); // (35 + 20*1) * 1
  assert.equal(y1.organic, 4);
  assert.equal(y1.metals, 2);
  assert.equal(y1.minerals, 2);

  const c1 = computeColonyUpgradeCost(1);
  assert.deepEqual(c1, { sovereigns: 380, metals: 14, minerals: 10, organic: 0 });
  const c4 = computeColonyUpgradeCost(4);
  assert.deepEqual(c4, { sovereigns: 1520, metals: 56, minerals: 40, organic: 0 });

  const loseRew = computeBattleRewards(terra, false, { creepsKilled: 5 });
  assert.ok(loseRew.sovereigns > 0);
  const winRew = computeBattleRewards(terra, true, { creepsKilled: 20, relaysCaptured: 2, generalsDefeated: 1, troopsTrained: 15 });
  assert.ok(winRew.sovereigns > loseRew.sovereigns);
  assert.ok(winRew.crystalDust > loseRew.crystalDust);

  // Repeat-win constants (alinhados ao contrato endurecido)
  assert.equal(REPEAT_WIN_REWARD_MULTIPLIER, 0.20);
  assert.deepEqual(REPEAT_WIN_REWARD_CAP, {
    sovereigns: 150,
    metals: 12,
    minerals: 12,
    organic: 10,
    crystalDust: 25,
  });

  // Escala de recompensa de vitória em cerco (piso legado em Common/D1/str=1, escala por raridade/danger/strength)
  const sCommon1 = computeSiegeVictoryRewards(terra, 5, 1);
  assert.deepEqual(sCommon1, { sovereigns: 960, crystalDust: 135, metals: 26, minerals: 26, organic: 19 });
  const sCommon3 = computeSiegeVictoryRewards(terra, 5, 3);
  assert.equal(sCommon3.sovereigns, Math.round(960 * 1.2));
  assert.ok(sCommon3.crystalDust > sCommon1.crystalDust);
  assert.ok(sCommon3.metals > sCommon1.metals);
  const leg = getConquestPlanetDef('cosmos_planet_17');
  const sLeg5 = computeSiegeVictoryRewards(leg, 5, 5);
  assert.ok(sLeg5.sovereigns > sCommon3.sovereigns);

  // CRUD legado em game_database.mjs
  const gameDb = createCompleteGameDatabase();
  const up = gameDb.upsertPlanetConquest('acc_test', 'planet_oceania', { stage: 4, colonyLevel: 2 });
  assert.equal(up.ok, true);
  assert.equal(gameDb.getPlanetConquest('acc_test', 'planet_oceania').colonyLevel, 2);
  assert.equal(gameDb.listPlanetConquests('acc_test').length, 1);
  assert.equal(gameDb.deletePlanetConquest('acc_test', 'planet_oceania').ok, true);
  assert.equal(gameDb.listPlanetConquests('acc_test').length, 0);
});

test('Planet Conquest HTTP: auth, spoofing, órbita/nível, batalha com nonce, fundação, upgrade Nv.5, tributos anti-replay e cerco não-destrutivo', async () => {
  const srv = await startConquestTestServer();
  try {
    // 1. Auth 401
    assert.equal((await reqJson(srv.baseUrl, 'GET', '/api/conquest/state')).status, 401);
    assert.equal((await reqJson(srv.baseUrl, 'POST', '/api/conquest/found-colony', null, { planetId: 'planet_oceania' })).status, 401);
    assert.equal((await reqJson(srv.baseUrl, 'POST', '/api/conquest/start-siege-battle', null, { planetId: 'planet_terra_verde' })).status, 401);

    const p1 = await registerPlayer(srv.baseUrl, 'Conqueror1', 'conq1@planetdiscover.test');
    const p2 = await registerPlayer(srv.baseUrl, 'Conqueror2', 'conq2@planetdiscover.test');

    // Spoofing accountId -> 403
    const spoof = await reqJson(srv.baseUrl, 'GET', `/api/conquest/state?accountId=${p2.accountId}`, p1.token);
    assert.equal(spoof.status, 403);
    assert.equal(spoof.body.code, 'account_mismatch');

    // Estado inicial
    const s0 = await reqJson(srv.baseUrl, 'GET', `/api/conquest/state?accountId=${p1.accountId}`, p1.token);
    assert.equal(s0.status, 200);
    assert.equal(s0.body.ok, true);
    assert.equal(s0.body.state.firstBasePlanetId, '');
    assert.equal(s0.body.state.totalConquered, 0);
    assert.deepEqual(s0.body.state.activeSieges, []);
    assert.deepEqual(s0.body.state.records, []);

    // Khar-Dûn bloqueado (origem)
    const originBattle = await reqJson(srv.baseUrl, 'POST', '/api/conquest/report-battle', p1.token, {
      accountId: p1.accountId,
      planetId: 'planet_khardun',
      won: true,
    });
    assert.equal(originBattle.status, 422);
    assert.equal(originBattle.body.code, 'origin_planet_locked');

    // Terra Nova exige órbita limpa antes da batalha terrestre
    const blockedOrbit = await reqJson(srv.baseUrl, 'POST', '/api/conquest/report-battle', p1.token, {
      accountId: p1.accountId,
      planetId: 'planet_terra_verde',
      won: true,
      durationSeconds: 180,
      troopsTrained: 12,
      creepsKilled: 24,
      relaysCaptured: 3,
      generalsDefeated: 1,
    });
    assert.equal(blockedOrbit.status, 409);
    assert.equal(blockedOrbit.body.code, 'orbit_not_cleared');

    // Não permite fundar Terra Nova antes de órbita/batalha
    const earlyFound = await reqJson(srv.baseUrl, 'POST', '/api/conquest/found-colony', p1.token, {
      accountId: p1.accountId,
      planetId: 'planet_terra_verde',
      tileX: 9,
      tileZ: -2,
    });
    assert.equal(earlyFound.status, 409);
    assert.equal(earlyFound.body.code, 'conquest_not_ready');

    // Bloqueio por nível quando heroLevel < requiredMinLevel
    const lvlBlock = await reqJson(srv.baseUrl, 'POST', '/api/conquest/report-battle', p1.token, {
      accountId: p1.accountId,
      planetId: 'planet_eclipse',
      won: true,
      heroLevel: 10,
    });
    assert.equal(lvlBlock.status, 403);
    assert.equal(lvlBlock.body.code, 'level_required');

    // Não aceita orbitCleared: true cego em planeta com defaultOrbitCleared == false sem clear-orbit no DB
    const blindOrbit = await reqJson(srv.baseUrl, 'POST', '/api/conquest/report-battle', p1.token, {
      accountId: p1.accountId,
      planetId: 'planet_terra_verde',
      won: true,
      orbitCleared: true,
    });
    assert.equal(blindOrbit.status, 409);
    assert.equal(blindOrbit.body.code, 'orbit_not_cleared');

    // Limpa órbita de Terra Nova via rota autoritativa antes da batalha terrestre
    const clearTerra = await reqJson(srv.baseUrl, 'POST', '/api/conquest/clear-orbit', p1.token, {
      accountId: p1.accountId,
      planetId: 'planet_terra_verde',
      heroLevel: 1,
    });
    assert.equal(clearTerra.status, 200);
    assert.equal(clearTerra.body.orbitCleared, true);

    // Sem battleId -> 422 battle_id_required
    const noNonce = await reqJson(srv.baseUrl, 'POST', '/api/conquest/report-battle', p1.token, {
      accountId: p1.accountId,
      planetId: 'planet_terra_verde',
      won: true,
      durationSeconds: 210,
    });
    assert.equal(noNonce.status, 422);
    assert.equal(noNonce.body.code, 'battle_id_required');

    // Vitória em Terra Nova com start-battle + battleId + órbita limpa no DB -> groundBattleWon + recompensas autoritativas
    const sbTerra = await startBattleNonce(srv.baseUrl, p1.token, 'planet_terra_verde', 1);
    srv.advanceSeconds(210);
    const battleOk = await reqJson(srv.baseUrl, 'POST', '/api/conquest/report-battle', p1.token, {
      accountId: p1.accountId,
      planetId: 'planet_terra_verde',
      won: true,
      battleId: sbTerra.battleId,
      troopsTrained: 15,
      creepsKilled: 30,
      relaysCaptured: 2,
      generalsDefeated: 1,
    });
    assert.equal(battleOk.status, 200);
    assert.equal(battleOk.body.ok, true);
    assert.equal(battleOk.body.groundBattleWon, true);
    assert.equal(battleOk.body.durationSeconds, 210);
    assert.equal(battleOk.body.hasReward, true);
    assert.ok(battleOk.body.rewards.sovereigns > 0);
    assert.ok(battleOk.body.rewards.metals > 0);
    assert.ok(battleOk.body.rewards.minerals > 0);
    assert.ok(battleOk.body.rewards.organic > 0);
    assert.ok(battleOk.body.rewards.crystalDust > 0);

    // Fundar 1ª base em Terra Nova
    const found1 = await reqJson(srv.baseUrl, 'POST', '/api/conquest/found-colony', p1.token, {
      accountId: p1.accountId,
      planetId: 'planet_terra_verde',
      tileX: 11,
      tileZ: -4,
    });
    assert.equal(found1.status, 200);
    assert.equal(found1.body.alreadyConquered, false);
    assert.equal(found1.body.colonyLevel, 1);
    assert.equal(found1.body.hasReward, true);
    assert.equal(found1.body.reward.isFirstBase, true);
    assert.equal(found1.body.state.firstBasePlanetId, 'planet_terra_verde');
    assert.equal(found1.body.state.totalConquered, 1);
    assert.ok(found1.body.state.galacticBonuses.xpBonusPercent > 0);

    // Anti-dupe na fundação: sem allowRelocate não paga recompensa novamente nem reloca
    const dupFound = await reqJson(srv.baseUrl, 'POST', '/api/conquest/found-colony', p1.token, {
      accountId: p1.accountId,
      planetId: 'planet_terra_verde',
      tileX: 12,
      tileZ: -5,
    });
    assert.equal(dupFound.status, 200);
    assert.equal(dupFound.body.alreadyConquered, true);
    assert.equal(dupFound.body.hasReward, false);
    assert.equal(dupFound.body.reward, null);
    assert.deepEqual(dupFound.body.rewards, { sovereigns: 0, metals: 0, minerals: 0, organic: 0, crystalDust: 0 });

    // Upgrade sem recursos suficientes -> 422 cannot_afford
    const poorUp = await reqJson(srv.baseUrl, 'POST', '/api/conquest/upgrade-colony', p1.token, {
      accountId: p1.accountId,
      planetId: 'planet_terra_verde',
      wallet: { sovereigns: 10, metals: 0, minerals: 0, organic: 0 },
    });
    assert.equal(poorUp.status, 422);
    assert.equal(poorUp.body.code, 'cannot_afford');

    // Upgrade temporizado até Nv. 5 sem exigir Matéria Orgânica (organic: 0 / omitido), bloqueando double-start (409) e Nv. 6 (422)
    for (let targetLv = 2; targetLv <= MAX_COLONY_LEVEL; targetLv++) {
      const wallet = targetLv === MAX_COLONY_LEVEL
        ? { sovereigns: 99999, metals: 9999, minerals: 9999 }
        : { sovereigns: 99999, metals: 9999, minerals: 9999, organic: 0 };
      const expectedDur = getColonyUpgradeDurationSeconds(targetLv);
      const up = await reqJson(srv.baseUrl, 'POST', '/api/conquest/upgrade-colony', p1.token, {
        accountId: p1.accountId,
        planetId: 'planet_terra_verde',
        wallet,
      });
      assert.equal(up.status, 200);
      assert.equal(up.body.colonyLevel, targetLv - 1);
      assert.equal(up.body.upgrading, true);
      assert.equal(up.body.upgradingTargetLevel, targetLv);
      assert.equal(up.body.upgradeDurationSeconds, expectedDur);
      assert.ok(up.body.upgradeStartedAtIso);
      assert.ok(up.body.upgradeCompletesAtIso);
      assert.equal(up.body.cost.organic, 0);
      assert.equal(up.body.hasNextUpgradeCost, targetLv < MAX_COLONY_LEVEL);

      srv.advanceSeconds(expectedDur);
      const afterUp = await reqJson(srv.baseUrl, 'GET', `/api/conquest/state?accountId=${p1.accountId}`, p1.token);
      assert.equal(afterUp.status, 200);
      const upRec = afterUp.body.state.records.find((r) => r.planetId === 'planet_terra_verde');
      assert.equal(upRec.colonyLevel, targetLv);
      assert.equal(upRec.upgrading, false);
      assert.equal(upRec.upgradingTargetLevel, 0);
    }
    const overMax = await reqJson(srv.baseUrl, 'POST', '/api/conquest/upgrade-colony', p1.token, {
      accountId: p1.accountId,
      planetId: 'planet_terra_verde',
    });
    assert.equal(overMax.status, 422);
    assert.equal(overMax.body.code, 'max_level_reached');

    // Alinha o relógio de coleta após os 390s totais de timers (30+60+120+180) para testar anti-replay 0 -> 3 ciclos -> 0
    srv.advanceSeconds(30);
    assert.equal((await reqJson(srv.baseUrl, 'POST', '/api/conquest/collect-tributes', p1.token, {
      accountId: p1.accountId,
      planetId: 'planet_terra_verde',
    })).status, 200);

    // Tributos anti-replay: imediatamente após coleta -> 0; após 3 minutos -> 3 ciclos; repetir sem tempo -> 0
    const col0 = await reqJson(srv.baseUrl, 'POST', '/api/conquest/collect-tributes', p1.token, {
      accountId: p1.accountId,
      planetId: 'planet_terra_verde',
    });
    assert.equal(col0.status, 200);
    assert.equal(col0.body.collected.sovereigns, 0);

    srv.advanceSeconds(180);
    const col1 = await reqJson(srv.baseUrl, 'POST', '/api/conquest/collect-tributes', p1.token, {
      accountId: p1.accountId,
      planetId: null,
    });
    assert.equal(col1.status, 200);
    assert.equal(col1.body.collected.planetsCollected, 1);
    assert.equal(col1.body.collected.sovereigns, Math.round(computeCycleYield(getConquestPlanetDef('planet_terra_verde'), 5).sovereigns * 1.04) * 3);

    const colReplay = await reqJson(srv.baseUrl, 'POST', '/api/conquest/collect-tributes', p1.token, {
      accountId: p1.accountId,
    });
    assert.equal(colReplay.status, 200);
    assert.equal(colReplay.body.collected.sovereigns, 0);

    // Cerco: start-siege-battle exige cerco ativo; vitória exige nonce e paga recompensa escalada por strength=3
    const noActiveSiegeNonce = await reqJson(srv.baseUrl, 'POST', '/api/conquest/start-siege-battle', p1.token, {
      planetId: 'planet_terra_verde',
    });
    assert.equal(noActiveSiegeNonce.status, 409);
    assert.equal(noActiveSiegeNonce.body.code, 'siege_not_active');

    const trg1 = srv.conquestStore.triggerSiege(p1.accountId, 'planet_terra_verde', 3);
    assert.equal(trg1.status, 200);
    const expectedSiegeRew = computeSiegeVictoryRewards(getConquestPlanetDef('planet_terra_verde'), MAX_COLONY_LEVEL, 3);
    const stSiege = await reqJson(srv.baseUrl, 'GET', `/api/conquest/state?accountId=${p1.accountId}`, p1.token);
    assert.equal(stSiege.body.state.activeSieges.length, 1);
    assert.equal(stSiege.body.state.activeSieges[0].rewardSovereigns, expectedSiegeRew.sovereigns);
    assert.equal(stSiege.body.state.activeSieges[0].rewardCrystalDust, expectedSiegeRew.crystalDust);

    // resolve-siege sem battleId -> 422 battle_id_required
    const resMissingNonce = await reqJson(srv.baseUrl, 'POST', '/api/conquest/resolve-siege', p1.token, {
      accountId: p1.accountId,
      planetId: 'planet_terra_verde',
      won: true,
    });
    assert.equal(resMissingNonce.status, 422);
    assert.equal(resMissingNonce.body.code, 'battle_id_required');

    // start-siege-battle + fast win -> 422 battle_too_fast; após 20s -> 200 com recompensa escalada
    const siegeSession = await startSiegeNonce(srv.baseUrl, p1.token, 'planet_terra_verde');
    const resFast = await reqJson(srv.baseUrl, 'POST', '/api/conquest/resolve-siege', p1.token, {
      accountId: p1.accountId,
      planetId: 'planet_terra_verde',
      won: true,
      battleId: siegeSession.battleId,
    });
    assert.equal(resFast.status, 422);
    assert.equal(resFast.body.code, 'battle_too_fast');

    srv.advanceSeconds(20);
    const resWin = await reqJson(srv.baseUrl, 'POST', '/api/conquest/resolve-siege', p1.token, {
      accountId: p1.accountId,
      planetId: 'planet_terra_verde',
      won: true,
      battleId: siegeSession.battleId,
    });
    assert.equal(resWin.status, 200);
    assert.equal(resWin.body.siegeCleared, true);
    assert.equal(resWin.body.colonyRetained, true);
    assert.equal(resWin.body.hasReward, true);
    assert.deepEqual(resWin.body.rewards, expectedSiegeRew);
    assert.equal(resWin.body.state.activeSieges.length, 0);
    assert.ok(resWin.body.record.siegeLastResolvedAtIso);

    // Anti-replay de recompensa de cerco
    const resReplay = await reqJson(srv.baseUrl, 'POST', '/api/conquest/resolve-siege', p1.token, {
      accountId: p1.accountId,
      planetId: 'planet_terra_verde',
      won: true,
      battleId: siegeSession.battleId,
    });
    assert.equal(resReplay.status, 200);
    assert.equal(resReplay.body.alreadyResolved, true);
    assert.equal(resReplay.body.hasReward, false);
    assert.equal(resReplay.body.rewards.sovereigns, 0);

    // Cooldown imediato de cerco -> 429; após SIEGE_COOLDOWN_MS permite novo cerco; derrota NUNCA deleta ou rebaixa a colônia
    const trgCd = srv.conquestStore.triggerSiege(p1.accountId, 'planet_terra_verde', 2);
    assert.equal(trgCd.status, 429);
    assert.equal(trgCd.body.code, 'siege_cooldown');

    srv.advanceSeconds(SIEGE_COOLDOWN_MS / 1000 + 1);
    const trg2 = srv.conquestStore.triggerSiege(p1.accountId, 'planet_terra_verde', 2);
    assert.equal(trg2.status, 200);
    const siegeLossSession = await startSiegeNonce(srv.baseUrl, p1.token, 'planet_terra_verde');
    srv.advanceSeconds(20);
    const resLoss = await reqJson(srv.baseUrl, 'POST', '/api/conquest/resolve-siege', p1.token, {
      accountId: p1.accountId,
      planetId: 'planet_terra_verde',
      won: false,
      battleId: siegeLossSession.battleId,
    });
    assert.equal(resLoss.status, 200);
    assert.equal(resLoss.body.colonyRetained, true);
    assert.equal(resLoss.body.hasReward, false);
    assert.equal(resLoss.body.rewards.sovereigns, 0);
    assert.equal(resLoss.body.rewards.crystalDust, 0);
    assert.equal(resLoss.body.state.totalConquered, 1);
    const recAfterLoss = resLoss.body.state.records.find((r) => r.planetId === 'planet_terra_verde');
    assert.equal(recAfterLoss.stage, CONQUEST_STAGE.Conquered);
    assert.equal(recAfterLoss.colonyLevel, MAX_COLONY_LEVEL);
  } finally {
    await srv.close();
  }
});

test('Planet Conquest alignment: cerco exige Nv.2, aplica -50% nos tributos e bônus galácticos batem com C#', async () => {
  assert.equal(MIN_COLONY_LEVEL_FOR_SIEGE, 2);
  assert.equal(SIEGE_TRIBUTE_MULTIPLIER, 0.5);

  const b0 = computeGalacticBonuses([]);
  assert.equal(b0.conqueredColonyCount, 0);
  assert.equal(b0.passiveProductionBonusPct, 0);
  assert.equal(b0.passiveProductionMultiplier, 1);
  assert.equal(b0.warpFuelDiscountPct, 0);
  assert.equal(b0.warpFuelCostMultiplier, 1);
  assert.equal(b0.initialRtsSupplyBonus, 0);

  const b2 = computeGalacticBonuses([
    { planet_id: 'planet_terra_verde', colony_level: 1 },
    { planet_id: 'planet_oceania', colony_level: 2 },
  ]);
  assert.equal(b2.conqueredColonyCount, 2);
  assert.equal(b2.passiveProductionBonusPct, 8);
  assert.equal(b2.passiveProductionMultiplier, 1.08);
  assert.equal(b2.warpFuelDiscountPct, 10);
  assert.equal(b2.warpFuelCostMultiplier, 0.9);
  assert.equal(b2.initialRtsSupplyBonus, 4);

  const sevenRows = [
    'planet_terra_verde', 'planet_oceania', 'planet_cristal',
    'planet_vulcan', 'planet_duna', 'planet_ferrum', 'planet_vyr',
  ].map((planet_id) => ({ planet_id, colony_level: 1 }));
  const b7 = computeGalacticBonuses(sevenRows);
  assert.equal(b7.passiveProductionBonusPct, 28);
  assert.equal(b7.warpFuelDiscountPct, 25);
  assert.equal(b7.warpFuelCostMultiplier, 0.75);
  assert.equal(b7.initialRtsSupplyBonus, 14);

  const srv = await startConquestTestServer();
  try {
    const p = await registerPlayer(srv.baseUrl, 'SiegeCheck', 'siegecheck@planetdiscover.test');

    const fnd = await conquerPlanet(srv, p.token, 'planet_terra_verde', { heroLevel: 1, tileX: 5, tileZ: 5 });
    assert.equal(fnd.colonyLevel, 1);
    assert.equal(fnd.state.galacticBonuses.passiveProductionBonusPct, 4);
    assert.equal(fnd.state.galacticBonuses.warpFuelDiscountPct, 5);
    assert.equal(fnd.state.galacticBonuses.initialRtsSupplyBonus, 2);

    // Cerco em colônia Nv. 1 deve ser REJEITADO
    const siegeLv1 = srv.conquestStore.triggerSiege(p.accountId, 'planet_terra_verde', 1);
    assert.equal(siegeLv1.status, 409);
    assert.equal(siegeLv1.body.code, 'colony_level_too_low');

    // Evolui para Nv. 2 (temporizado 30s) -> cerco só é aceito após concluir
    const up2 = await reqJson(srv.baseUrl, 'POST', '/api/conquest/upgrade-colony', p.token, {
      accountId: p.accountId,
      planetId: 'planet_terra_verde',
      wallet: { sovereigns: 5000, metals: 500, minerals: 500, organic: 500 },
    });
    assert.equal(up2.status, 200);
    assert.equal(up2.body.colonyLevel, 1);
    assert.equal(up2.body.upgrading, true);
    assert.equal(up2.body.upgradingTargetLevel, 2);
    srv.advanceSeconds(getColonyUpgradeDurationSeconds(2));

    const siegeLv2 = srv.conquestStore.triggerSiege(p.accountId, 'planet_terra_verde', 2);
    assert.equal(siegeLv2.status, 200);
    assert.equal(siegeLv2.body.siegeActive, true);

    const gMult = 1.04;
    const baseYield = computeCycleYield(getConquestPlanetDef('planet_terra_verde'), 2);
    const expectedCycleSov = Math.max(1, Math.round(baseYield.sovereigns * gMult * SIEGE_TRIBUTE_MULTIPLIER));
    const expectedCycleMet = Math.max(1, Math.round(baseYield.metals * gMult * SIEGE_TRIBUTE_MULTIPLIER));
    const expectedCycleMin = Math.max(1, Math.round(baseYield.minerals * gMult * SIEGE_TRIBUTE_MULTIPLIER));
    const expectedCycleOrg = Math.max(1, Math.round(baseYield.organic * gMult * SIEGE_TRIBUTE_MULTIPLIER));

    srv.advanceSeconds(120);
    const colSiege = await reqJson(srv.baseUrl, 'POST', '/api/conquest/collect-tributes', p.token, {
      accountId: p.accountId,
      planetId: 'planet_terra_verde',
    });
    assert.equal(colSiege.status, 200);
    assert.equal(colSiege.body.collected.sovereigns, expectedCycleSov * 2);
    assert.equal(colSiege.body.collected.metals, expectedCycleMet * 2);
    assert.equal(colSiege.body.collected.minerals, expectedCycleMin * 2);
    assert.equal(colSiege.body.collected.organic, expectedCycleOrg * 2);
    assert.ok(colSiege.body.collected.sovereigns < Math.round(baseYield.sovereigns * gMult) * 2);

    // Resolve cerco com nonce de cerco e confirma volta a 100% (* galacticMult) no próximo ciclo
    const sbSiege = await startSiegeNonce(srv.baseUrl, p.token, 'planet_terra_verde');
    srv.advanceSeconds(20);
    const clear = await reqJson(srv.baseUrl, 'POST', '/api/conquest/resolve-siege', p.token, {
      accountId: p.accountId,
      planetId: 'planet_terra_verde',
      won: true,
      battleId: sbSiege.battleId,
    });
    assert.equal(clear.status, 200);
    assert.equal(clear.body.siegeCleared, true);

    srv.advanceSeconds(60);
    const colFull = await reqJson(srv.baseUrl, 'POST', '/api/conquest/collect-tributes', p.token, {
      accountId: p.accountId,
      planetId: 'planet_terra_verde',
    });
    assert.equal(colFull.status, 200);
    assert.equal(colFull.body.collected.sovereigns, Math.round(baseYield.sovereigns * gMult));
  } finally {
    await srv.close();
  }
});

test('Planet Conquest catalog parity: 26 conquistáveis, core 11 biome, cosmos_planet_17/19, planet_secret_aether e schema', () => {
  const conquerable = PLANET_CONQUEST_CATALOG.filter((p) => !p.isOrigin);
  assert.equal(PLANET_CONQUEST_CATALOG.length, 27);
  assert.equal(conquerable.length, 26);

  // Core 11 planetas possuem biome preenchido e defaultOrbitCleared correto
  const core11Biomes = {
    planet_terra_verde: ['Temperate', false],
    planet_oceania: ['Oceanic', false],
    planet_cristal: ['Crystalline', false],
    planet_vulcan: ['Volcanic', false],
    planet_duna: ['Arid', false],
    planet_khardun: ['Arid', true],
    planet_ferrum: ['Volcanic', false],
    planet_vyr: ['Temperate', false],
    planet_fenda: ['Crystalline', false],
    planet_eclipse: ['Arid', false],
    planet_anu_core: ['Crystalline', false],
  };
  for (const [id, [biome, defaultOrbit]] of Object.entries(core11Biomes)) {
    const def = getConquestPlanetDef(id);
    assert.ok(def, `Missing core planet ${id}`);
    assert.equal(def.biome, biome, `${id} biome mismatch`);
    assert.equal(def.defaultOrbitCleared, defaultOrbit, `${id} defaultOrbitCleared mismatch`);
    assert.equal(def.supportsRts, true, `${id} should support RTS`);
  }

  // Secretos alinhados: cosmos_planet_14/18/17/19/25 (supportsRts: true) + progressão monotônica
  const p14 = getConquestPlanetDef('cosmos_planet_14');
  const p18 = getConquestPlanetDef('cosmos_planet_18');
  const p17 = getConquestPlanetDef('cosmos_planet_17');
  const p19 = getConquestPlanetDef('cosmos_planet_19');
  const p25 = getConquestPlanetDef('cosmos_planet_25');
  assert.equal(p14.isSecret, true);
  assert.equal(p14.supportsRts, true);
  assert.equal(p14.requiredMinLevel, 45);
  assert.ok(p18);
  assert.equal(p18.name, 'Tálassa Gelada');
  assert.equal(p18.biome, 'Glacial');
  assert.equal(p18.dangerLevel, 3);
  assert.equal(p18.rarity, 'Rare');
  assert.equal(p18.isOrigin, false);
  assert.equal(p18.isSecret, true);
  assert.equal(p18.supportsRts, true);
  assert.equal(p18.requiredMinLevel, 48);
  assert.equal(p19.biome, 'Volcanic');
  assert.equal(p19.dangerLevel, 3);
  assert.equal(p19.rarity, 'Rare');
  assert.equal(p19.isSecret, true);
  assert.equal(p19.supportsRts, true);
  assert.equal(p19.requiredMinLevel, 72);
  assert.equal(p17.biome, 'Volcanic');
  assert.equal(p17.dangerLevel, 4);
  assert.equal(p17.rarity, 'Legendary');
  assert.equal(p17.isSecret, true);
  assert.equal(p17.supportsRts, true);
  assert.equal(p17.requiredMinLevel, 68);
  assert.equal(p25.isSecret, true);
  assert.equal(p25.supportsRts, true);
  assert.equal(p25.requiredMinLevel, 88);
  assert.ok(
    p14.requiredMinLevel < p18.requiredMinLevel
      && p18.requiredMinLevel < p17.requiredMinLevel
      && p17.requiredMinLevel < p19.requiredMinLevel
      && p19.requiredMinLevel < p25.requiredMinLevel,
  );

  const expectedExtras = [
    ['cosmos_planet_12', 'Vespera Prime', 'Temperate', 1, 'Common'],
    ['cosmos_planet_13', 'Kaelor Abissal', 'Oceanic', 3, 'Rare'],
    ['cosmos_planet_15', 'Zefíria IV', 'Temperate', 2, 'Rare'],
    ['cosmos_planet_16', 'Cinturão de Ágata', 'Crystalline', 2, 'Common'],
    ['cosmos_planet_20', 'Santuário de Jade', 'Temperate', 2, 'Rare'],
    ['cosmos_planet_21', 'Escarpa Carmesim', 'Arid', 2, 'Common'],
    ['cosmos_planet_22', 'Aurelia Nova', 'Crystalline', 3, 'Rare'],
    ['cosmos_planet_23', 'Bastião de Quartzo', 'Crystalline', 3, 'Rare'],
    ['cosmos_planet_24', 'Horizonte Cinza', 'Arid', 4, 'Legendary'],
    ['cosmos_planet_jupiter', 'Júpiter Titã', 'Oceanic', 4, 'Legendary'],
  ];
  assert.equal(expectedExtras.length, 10);

  for (const [id, name, biome, dangerLevel, rarity] of expectedExtras) {
    const def = getConquestPlanetDef(id);
    assert.ok(def, `Missing ${id}`);
    assert.equal(def.name, name);
    assert.equal(def.biome, biome);
    assert.equal(def.dangerLevel, dangerLevel);
    assert.equal(def.rarity, rarity);
    assert.equal(def.isOrigin, false);
    assert.equal(def.isSecret, false);
    assert.equal(def.supportsRts, true);
  }

  const secretAether = getConquestPlanetDef('planet_secret_aether');
  assert.ok(secretAether);
  assert.equal(secretAether.isSecret, true);
  assert.equal(secretAether.requiredMinLevel, 1);
  assert.equal(secretAether.supportsRts, false);

  assert.equal(PLANET_CONQUEST_CATALOG.filter((p) => p.isSecret).length, 6);
  assert.equal(PLANET_CONQUEST_CATALOG.filter((p) => !p.isSecret && p.planetId.startsWith('cosmos_')).length, 10);

  const db = openAccountDatabase(':memory:');
  try {
    createAccountStore(db);
    ensurePlanetConquestSchema(db);
    const fks = db.prepare("PRAGMA foreign_key_list('player_planet_conquests')").all();
    assert.ok(fks.some((fk) => fk.table === 'accounts' && fk.from === 'account_id' && fk.to === 'id' && fk.on_delete === 'CASCADE'));
    const indexes = db.prepare("SELECT name FROM sqlite_master WHERE type = 'index'").all().map((r) => r.name);
    assert.ok(indexes.includes('idx_planet_conquests_acc_stage'));
    assert.ok(indexes.includes('idx_planet_conquests_siege_exp'));
    assert.ok(indexes.includes('idx_conquest_battle_sessions_acc'));
    assert.ok(indexes.includes('idx_conquest_battle_sessions_exp'));
    const tables = db.prepare("SELECT name FROM sqlite_master WHERE type = 'table'").all().map((r) => r.name);
    assert.ok(tables.includes('conquest_battle_sessions'));
    assert.ok(tables.includes('conquest_defeat_cooldowns'));
  } finally {
    db.close();
  }
});

test('Planet Conquest hardening: tileX/tileZ, trigger-siege interno/dev/cooldown/expiração, nonces e anti-farm 0.20', async () => {
  const srv = await startConquestTestServer();
  const prevDev = process.env.PD_ENABLE_DEV_ROUTES;
  delete process.env.PD_ENABLE_DEV_ROUTES;
  try {
    // Rotas protegidas exigem auth 401
    assert.equal((await reqJson(srv.baseUrl, 'POST', '/api/conquest/trigger-siege', null, { planetId: 'planet_terra_verde' })).status, 401);
    assert.equal((await reqJson(srv.baseUrl, 'POST', '/api/conquest/start-battle', null, { planetId: 'planet_terra_verde' })).status, 401);

    const p1 = await registerPlayer(srv.baseUrl, 'Hardened1', 'hardened1@planetdiscover.test');
    const p2 = await registerPlayer(srv.baseUrl, 'Hardened2', 'hardened2@planetdiscover.test');

    // start-battle bloqueado antes de clear-orbit em Terra Nova
    const sbEarly = await reqJson(srv.baseUrl, 'POST', '/api/conquest/start-battle', p1.token, {
      accountId: p1.accountId,
      planetId: 'planet_terra_verde',
      heroLevel: 1,
    });
    assert.equal(sbEarly.status, 409);
    assert.equal(sbEarly.body.code, 'orbit_not_cleared');

    // clear-orbit + start-battle emite battleId + startedAtMs
    assert.equal((await reqJson(srv.baseUrl, 'POST', '/api/conquest/clear-orbit', p1.token, {
      planetId: 'planet_terra_verde',
      heroLevel: 1,
    })).status, 200);

    const sb = await startBattleNonce(srv.baseUrl, p1.token, 'planet_terra_verde', 1);
    assert.match(sb.battleId, /^btl_[0-9a-f]{24}$/);
    assert.ok(Number.isFinite(sb.startedAtMs));
    assert.equal(sb.minDurationSeconds, MIN_BATTLE_DURATION_SECONDS);

    // report-battle com battleId rejeita conta errada / planeta errado / desconhecido / rápido demais no relógio server
    const wrongAcc = await reqJson(srv.baseUrl, 'POST', '/api/conquest/report-battle', p2.token, {
      planetId: 'planet_terra_verde',
      won: true,
      heroLevel: 1,
      battleId: sb.battleId,
      durationSeconds: 999,
    });
    assert.equal(wrongAcc.status, 403);
    assert.equal(wrongAcc.body.code, 'battle_account_mismatch');

    const wrongPlanet = await reqJson(srv.baseUrl, 'POST', '/api/conquest/report-battle', p1.token, {
      planetId: 'cosmos_planet_12',
      won: true,
      heroLevel: 15,
      battleId: sb.battleId,
      durationSeconds: 999,
    });
    assert.equal(wrongPlanet.status, 409);
    assert.equal(wrongPlanet.body.code, 'battle_planet_mismatch');

    const unknownBtl = await reqJson(srv.baseUrl, 'POST', '/api/conquest/report-battle', p1.token, {
      planetId: 'planet_terra_verde',
      won: true,
      heroLevel: 1,
      battleId: 'btl_missing_nonce',
      durationSeconds: 30,
    });
    assert.equal(unknownBtl.status, 404);
    assert.equal(unknownBtl.body.code, 'battle_not_found');

    // Tempo real < 5s -> 422 mesmo com durationSeconds: 999 enviado pelo cliente
    const tooFastNonce = await reqJson(srv.baseUrl, 'POST', '/api/conquest/report-battle', p1.token, {
      planetId: 'planet_terra_verde',
      won: true,
      heroLevel: 1,
      battleId: sb.battleId,
      durationSeconds: 999,
    });
    assert.equal(tooFastNonce.status, 422);
    assert.equal(tooFastNonce.body.code, 'battle_too_fast');

    // Avança 20s e reporta vitória com battleId -> 200 OK e bloqueia replay do mesmo nonce
    srv.advanceSeconds(20);
    const firstWin = await reqJson(srv.baseUrl, 'POST', '/api/conquest/report-battle', p1.token, {
      planetId: 'planet_terra_verde',
      won: true,
      heroLevel: 1,
      battleId: sb.battleId,
      creepsKilled: 20,
      relaysCaptured: 2,
      generalsDefeated: 1,
      troopsTrained: 10,
    });
    assert.equal(firstWin.status, 200);
    assert.equal(firstWin.body.alreadyConquered, false);
    assert.equal(firstWin.body.wasAlreadyConquered, false);
    assert.equal(firstWin.body.repeatVictory, false);
    assert.equal(firstWin.body.battleId, sb.battleId);
    assert.equal(firstWin.body.durationSeconds, 20);

    const replayNonce = await reqJson(srv.baseUrl, 'POST', '/api/conquest/report-battle', p1.token, {
      planetId: 'planet_terra_verde',
      won: true,
      heroLevel: 1,
      battleId: sb.battleId,
    });
    assert.equal(replayNonce.status, 409);
    assert.equal(replayNonce.body.code, 'battle_already_reported');

    // Expiração TTL de nonce (2h)
    const expNonce = await startBattleNonce(srv.baseUrl, p1.token, 'planet_terra_verde', 1);
    srv.advanceSeconds(BATTLE_NONCE_TTL_MS / 1000 + 5);
    const expiredRep = await reqJson(srv.baseUrl, 'POST', '/api/conquest/report-battle', p1.token, {
      planetId: 'planet_terra_verde',
      won: true,
      heroLevel: 1,
      battleId: expNonce.battleId,
    });
    assert.equal(expiredRep.status, 404);
    assert.equal(expiredRep.body.code, 'battle_not_found');

    // Validação estrita tileX/tileZ
    const badDirect = srv.conquestStore.foundColony(p1.accountId, {
      planetId: 'planet_terra_verde',
      tileX: NaN,
      tileZ: Infinity,
    });
    assert.equal(badDirect.status, 422);
    assert.equal(badDirect.body.code, 'invalid_tile_coords');

    for (const badBody of [
      { planetId: 'planet_terra_verde', tileX: 'abc', tileZ: 0 },
      { planetId: 'planet_terra_verde', tileX: '', tileZ: 0 },
      { planetId: 'planet_terra_verde', tileX: null, tileZ: 0 },
      { planetId: 'planet_terra_verde', tileX: true, tileZ: 0 },
    ]) {
      const rBad = await reqJson(srv.baseUrl, 'POST', '/api/conquest/found-colony', p1.token, badBody);
      assert.equal(rBad.status, 422, JSON.stringify(badBody));
      assert.equal(rBad.body.code, 'invalid_tile_coords');
    }

    const foundedClamped = await reqJson(srv.baseUrl, 'POST', '/api/conquest/found-colony', p1.token, {
      planetId: 'planet_terra_verde',
      tileX: 999,
      tileZ: -999,
    });
    assert.equal(foundedClamped.status, 200);
    assert.equal(foundedClamped.body.tileX, OPEN_WORLD_HALF_TILES);
    assert.equal(foundedClamped.body.tileZ, -OPEN_WORLD_HALF_TILES);

    const noRelocate = await reqJson(srv.baseUrl, 'POST', '/api/conquest/found-colony', p1.token, {
      planetId: 'planet_terra_verde',
      tileX: 12,
      tileZ: -15,
    });
    assert.equal(noRelocate.status, 200);
    assert.equal(noRelocate.body.alreadyConquered, true);
    assert.equal(noRelocate.body.relocated, false);
    assert.equal(noRelocate.body.tileX, OPEN_WORLD_HALF_TILES);
    assert.equal(noRelocate.body.tileZ, -OPEN_WORLD_HALF_TILES);

    const yesRelocate = await reqJson(srv.baseUrl, 'POST', '/api/conquest/found-colony', p1.token, {
      planetId: 'planet_terra_verde',
      tileX: 12,
      tileZ: -15,
      allowRelocate: true,
    });
    assert.equal(yesRelocate.status, 200);
    assert.equal(yesRelocate.body.alreadyConquered, true);
    assert.equal(yesRelocate.body.relocated, true);
    assert.equal(yesRelocate.body.tileX, 12);
    assert.equal(yesRelocate.body.tileZ, -15);
    assert.equal(yesRelocate.body.reward, null);

    // Anti-farm: re-vencer planeta já conquistado exige nonce e paga 0.20 capped em {150, 12, 12, 10, 25}
    const fullWinEst = computeBattleRewards(getConquestPlanetDef('planet_terra_verde'), true, {
      creepsKilled: 200,
      relaysCaptured: 10,
      generalsDefeated: 5,
      troopsTrained: 100,
    });
    const sbRepeat = await startBattleNonce(srv.baseUrl, p1.token, 'planet_terra_verde', 1);
    srv.advanceSeconds(120);
    const repeatWin = await reqJson(srv.baseUrl, 'POST', '/api/conquest/report-battle', p1.token, {
      planetId: 'planet_terra_verde',
      won: true,
      heroLevel: 1,
      battleId: sbRepeat.battleId,
      creepsKilled: 200,
      relaysCaptured: 10,
      generalsDefeated: 5,
      troopsTrained: 100,
    });
    assert.equal(repeatWin.status, 200);
    assert.equal(repeatWin.body.alreadyConquered, true);
    assert.equal(repeatWin.body.repeatVictory, true);
    assert.deepEqual(repeatWin.body.rewards, {
      sovereigns: Math.min(REPEAT_WIN_REWARD_CAP.sovereigns, Math.max(20, Math.round(fullWinEst.sovereigns * REPEAT_WIN_REWARD_MULTIPLIER))),
      metals: Math.min(REPEAT_WIN_REWARD_CAP.metals, Math.max(1, Math.round(fullWinEst.metals * REPEAT_WIN_REWARD_MULTIPLIER))),
      minerals: Math.min(REPEAT_WIN_REWARD_CAP.minerals, Math.max(1, Math.round(fullWinEst.minerals * REPEAT_WIN_REWARD_MULTIPLIER))),
      organic: Math.min(REPEAT_WIN_REWARD_CAP.organic, Math.max(1, Math.round(fullWinEst.organic * REPEAT_WIN_REWARD_MULTIPLIER))),
      crystalDust: Math.min(REPEAT_WIN_REWARD_CAP.crystalDust, Math.max(5, Math.round(fullWinEst.crystalDust * REPEAT_WIN_REWARD_MULTIPLIER))),
    });
    assert.deepEqual(repeatWin.body.rewards, {
      sovereigns: 150,
      metals: 12,
      minerals: 12,
      organic: 4, // (6 + 1*4 + 100/10) * 0.20 = 4 (abaixo do teto 10)
      crystalDust: 25,
    });
    assert.ok(repeatWin.body.rewards.organic <= REPEAT_WIN_REWARD_CAP.organic);
    assert.ok(repeatWin.body.rewards.sovereigns < fullWinEst.sovereigns);

    // Anti-farm derrota: <15s paga 0; >=15s paga; cooldown 30s suprime spam seguinte; após cooldown volta a pagar
    const sbSpam = await startBattleNonce(srv.baseUrl, p1.token, 'planet_terra_verde', 1);
    srv.advanceSeconds(MIN_DEFEAT_REWARD_SECONDS - 1);
    const spamDefeat = await reqJson(srv.baseUrl, 'POST', '/api/conquest/report-battle', p1.token, {
      planetId: 'planet_terra_verde',
      won: false,
      heroLevel: 1,
      battleId: sbSpam.battleId,
      creepsKilled: 10,
    });
    assert.equal(spamDefeat.status, 200);
    assert.equal(spamDefeat.body.defeatRewardSuppressed, true);
    assert.equal(spamDefeat.body.hasReward, false);
    assert.deepEqual(spamDefeat.body.rewards, { sovereigns: 0, metals: 0, minerals: 0, organic: 0, crystalDust: 0 });

    const sbValidDefeat = await startBattleNonce(srv.baseUrl, p1.token, 'planet_terra_verde', 1);
    srv.advanceSeconds(MIN_DEFEAT_REWARD_SECONDS);
    const validDefeat = await reqJson(srv.baseUrl, 'POST', '/api/conquest/report-battle', p1.token, {
      planetId: 'planet_terra_verde',
      won: false,
      heroLevel: 1,
      battleId: sbValidDefeat.battleId,
      creepsKilled: 10,
    });
    assert.equal(validDefeat.status, 200);
    assert.equal(validDefeat.body.defeatRewardSuppressed, false);
    assert.equal(validDefeat.body.hasReward, true);
    assert.ok(validDefeat.body.rewards.sovereigns > 0);

    // Dentro do cooldown de 30s (duração >= 15s, porém elapsed desde última recompensa = 15s < 30s)
    const sbCdDefeat = await startBattleNonce(srv.baseUrl, p1.token, 'planet_terra_verde', 1);
    srv.advanceSeconds(MIN_DEFEAT_REWARD_SECONDS);
    const cdDefeat = await reqJson(srv.baseUrl, 'POST', '/api/conquest/report-battle', p1.token, {
      planetId: 'planet_terra_verde',
      won: false,
      heroLevel: 1,
      battleId: sbCdDefeat.battleId,
      creepsKilled: 10,
    });
    assert.equal(cdDefeat.status, 200);
    assert.equal(cdDefeat.body.defeatRewardSuppressed, true);
    assert.equal(cdDefeat.body.rewards.sovereigns, 0);

    // Avança além dos 30s de cooldown -> volta a pagar
    srv.advanceSeconds(DEFEAT_REWARD_COOLDOWN_MS / 1000 + 1);
    const sbAfterCd = await startBattleNonce(srv.baseUrl, p1.token, 'planet_terra_verde', 1);
    srv.advanceSeconds(30);
    const afterCdDefeat = await reqJson(srv.baseUrl, 'POST', '/api/conquest/report-battle', p1.token, {
      planetId: 'planet_terra_verde',
      won: false,
      heroLevel: 1,
      battleId: sbAfterCd.battleId,
      creepsKilled: 10,
    });
    assert.equal(afterCdDefeat.status, 200);
    assert.equal(afterCdDefeat.body.defeatRewardSuppressed, false);
    assert.ok(afterCdDefeat.body.rewards.sovereigns > 0);

    // POST /api/conquest/trigger-siege: bloqueado (403) sem x-internal-key / PD_ENABLE_DEV_ROUTES
    const trgNoKey = await reqJson(srv.baseUrl, 'POST', '/api/conquest/trigger-siege', p1.token, {
      planetId: 'planet_terra_verde',
      strength: 2,
      durationSeconds: 120,
    });
    assert.equal(trgNoKey.status, 403);
    assert.equal(trgNoKey.body.code, 'forbidden_internal_route');

    const trgWrongKey = await reqJson(srv.baseUrl, 'POST', '/api/conquest/trigger-siege', p1.token, {
      planetId: 'planet_terra_verde',
      strength: 2,
      durationSeconds: 120,
    }, { 'x-internal-key': 'wrong-key' });
    assert.equal(trgWrongKey.status, 403);
    assert.equal(trgWrongKey.body.code, 'forbidden_internal_route');

    const internalHdr = { 'x-internal-key': TEST_INTERNAL_KEY };

    // Com x-internal-key válido: Nv.1 bloqueado -> evolui Nv.2 -> aceita -> duplo trigger 409
    const trgLow = await reqJson(srv.baseUrl, 'POST', '/api/conquest/trigger-siege', p1.token, {
      planetId: 'planet_terra_verde',
      strength: 2,
      durationSeconds: 120,
    }, internalHdr);
    assert.equal(trgLow.status, 409);
    assert.equal(trgLow.body.code, 'colony_level_too_low');

    assert.equal((await reqJson(srv.baseUrl, 'POST', '/api/conquest/upgrade-colony', p1.token, {
      planetId: 'planet_terra_verde',
      wallet: { sovereigns: 5000, metals: 500, minerals: 500 },
    })).status, 200);
    srv.advanceSeconds(getColonyUpgradeDurationSeconds(2));

    const trgOk = await reqJson(srv.baseUrl, 'POST', '/api/conquest/trigger-siege', p1.token, {
      planetId: 'planet_terra_verde',
      strength: 2,
      durationSeconds: 120,
    }, internalHdr);
    assert.equal(trgOk.status, 200);
    assert.equal(trgOk.body.siegeActive, true);
    assert.ok(trgOk.body.startedAtIso);

    const trgDup = await reqJson(srv.baseUrl, 'POST', '/api/conquest/trigger-siege', p1.token, {
      planetId: 'planet_terra_verde',
      strength: 4,
    }, internalHdr);
    assert.equal(trgDup.status, 409);
    assert.equal(trgDup.body.code, 'siege_already_active');

    // Nonce de ground não pode ser usado em resolve-siege (409 battle_kind_mismatch) e vice-versa
    const groundNonceForSiege = await startBattleNonce(srv.baseUrl, p1.token, 'planet_terra_verde', 1);
    const siegeNonceForGround = await startSiegeNonce(srv.baseUrl, p1.token, 'planet_terra_verde');
    const wrongKindSiege = await reqJson(srv.baseUrl, 'POST', '/api/conquest/resolve-siege', p1.token, {
      planetId: 'planet_terra_verde',
      won: true,
      battleId: groundNonceForSiege.battleId,
    });
    assert.equal(wrongKindSiege.status, 409);
    assert.equal(wrongKindSiege.body.code, 'battle_kind_mismatch');
    const wrongKindGround = await reqJson(srv.baseUrl, 'POST', '/api/conquest/report-battle', p1.token, {
      planetId: 'planet_terra_verde',
      won: true,
      battleId: siegeNonceForGround.battleId,
    });
    assert.equal(wrongKindGround.status, 409);
    assert.equal(wrongKindGround.body.code, 'battle_kind_mismatch');

    // Expira via GET /api/conquest/state
    srv.advanceSeconds(121);
    const stExpired = await reqJson(srv.baseUrl, 'GET', `/api/conquest/state?accountId=${p1.accountId}`, p1.token);
    assert.equal(stExpired.status, 200);
    assert.equal(stExpired.body.siegeExpired, true);
    assert.deepEqual(stExpired.body.expiredSiegePlanetIds, ['planet_terra_verde']);
    assert.equal(stExpired.body.state.activeSieges.length, 0);

    // Re-trigger imediato após expiração -> 429 siege_cooldown
    const trgImmediate = await reqJson(srv.baseUrl, 'POST', '/api/conquest/trigger-siege', p1.token, {
      planetId: 'planet_terra_verde',
      strength: 3,
      durationSeconds: 60,
    }, internalHdr);
    assert.equal(trgImmediate.status, 429);
    assert.equal(trgImmediate.body.code, 'siege_cooldown');
    assert.ok(trgImmediate.body.retryAfterSec > 0);

    // Avança além do cooldown e testa PD_ENABLE_DEV_ROUTES=1 liberando trigger-siege sem x-internal-key
    srv.advanceSeconds(SIEGE_COOLDOWN_MS / 1000 + 1);
    process.env.PD_ENABLE_DEV_ROUTES = '1';
    const trg2 = await reqJson(srv.baseUrl, 'POST', '/api/conquest/trigger-siege', p1.token, {
      planetId: 'planet_terra_verde',
      strength: 3,
      durationSeconds: 60,
    });
    delete process.env.PD_ENABLE_DEV_ROUTES;
    assert.equal(trg2.status, 200);

    srv.advanceSeconds(61);
    const resExpired = await reqJson(srv.baseUrl, 'POST', '/api/conquest/resolve-siege', p1.token, {
      planetId: 'planet_terra_verde',
      won: true,
    });
    assert.equal(resExpired.status, 200);
    assert.equal(resExpired.body.siegeExpired, true);
    assert.equal(resExpired.body.siegeCleared, false);
    assert.equal(resExpired.body.colonyRetained, true);
    assert.equal(resExpired.body.rewards.sovereigns, 0);
    assert.equal(resExpired.body.state.activeSieges.length, 0);
  } finally {
    if (prevDev === undefined) delete process.env.PD_ENABLE_DEV_ROUTES;
    else process.env.PD_ENABLE_DEV_ROUTES = prevDev;
    await srv.close();
  }
});

test('Planet Conquest concurrency: resolve-siege concorrente tem vencedor único e sem double payout', async () => {
  const srv = await startConquestTestServer();
  try {
    const p = await registerPlayer(srv.baseUrl, 'RaceHero', 'race@planetdiscover.test');
    await conquerPlanet(srv, p.token, 'planet_terra_verde', { heroLevel: 1 });
    assert.equal((await reqJson(srv.baseUrl, 'POST', '/api/conquest/upgrade-colony', p.token, {
      planetId: 'planet_terra_verde',
      wallet: { sovereigns: 5000, metals: 500, minerals: 500 },
    })).status, 200);
    srv.advanceSeconds(getColonyUpgradeDurationSeconds(2));

    const trg = srv.conquestStore.triggerSiege(p.accountId, 'planet_terra_verde', 4, 600);
    assert.equal(trg.status, 200);

    // Duas sessões válidas de defesa de cerco disparadas em paralelo
    const s1 = await startBattleNonce(srv.baseUrl, p.token, 'planet_terra_verde', 1, 'siege');
    const s2 = await startSiegeNonce(srv.baseUrl, p.token, 'planet_terra_verde');
    srv.advanceSeconds(20);

    const [r1, r2] = await Promise.all([
      reqJson(srv.baseUrl, 'POST', '/api/conquest/resolve-siege', p.token, {
        planetId: 'planet_terra_verde',
        won: true,
        battleId: s1.battleId,
      }),
      reqJson(srv.baseUrl, 'POST', '/api/conquest/resolve-siege', p.token, {
        planetId: 'planet_terra_verde',
        won: true,
        battleId: s2.battleId,
      }),
    ]);

    assert.equal(r1.status, 200);
    assert.equal(r2.status, 200);
    const winners = [r1.body, r2.body].filter((b) => b.siegeCleared === true);
    const replays = [r1.body, r2.body].filter((b) => b.alreadyResolved === true);
    assert.equal(winners.length, 1, 'Exatamente um resolve-siege deve vencer a corrida');
    assert.equal(replays.length, 1, 'O segundo resolve-siege deve retornar alreadyResolved');
    assert.equal(winners[0].hasReward, true);
    assert.deepEqual(
      winners[0].rewards,
      computeSiegeVictoryRewards(getConquestPlanetDef('planet_terra_verde'), 2, 4),
    );
    assert.equal(replays[0].hasReward, false);
    assert.equal(replays[0].rewards.sovereigns, 0);

    // kind inválido em start-battle -> 422 invalid_battle_kind
    const badKind = await reqJson(srv.baseUrl, 'POST', '/api/conquest/start-battle', p.token, {
      planetId: 'planet_terra_verde',
      kind: 'orbital',
    });
    assert.equal(badKind.status, 422);
    assert.equal(badKind.body.code, 'invalid_battle_kind');
  } finally {
    await srv.close();
  }
});

test('Planet Conquest SQLite restart: persiste nonces conquest_battle_sessions e cooldowns conquest_defeat_cooldowns', async () => {
  const tmpDir = fs.mkdtempSync(path.join(os.tmpdir(), 'pd-conquest-restart-'));
  const dbPath = path.join(tmpDir, 'conquest.sqlite');
  let clockMs = Date.parse('2026-12-26T10:00:00Z');

  let srv1;
  let srv2;
  try {
    srv1 = await startConquestTestServer({ dbPath, initialNowMs: clockMs });
    const p = await registerPlayer(srv1.baseUrl, 'PersistUser', 'persist@planetdiscover.test');
    assert.equal((await reqJson(srv1.baseUrl, 'POST', '/api/conquest/clear-orbit', p.token, {
      planetId: 'planet_terra_verde',
      heroLevel: 1,
    })).status, 200);

    // Cria nonce de batalha que ficará aberto antes do restart
    const openSession = await startBattleNonce(srv1.baseUrl, p.token, 'planet_terra_verde', 1);

    // Registra derrota válida para persistir cooldown de derrota em SQLite
    const defSession = await startBattleNonce(srv1.baseUrl, p.token, 'planet_terra_verde', 1);
    srv1.advanceSeconds(MIN_DEFEAT_REWARD_SECONDS);
    const defRes = await reqJson(srv1.baseUrl, 'POST', '/api/conquest/report-battle', p.token, {
      planetId: 'planet_terra_verde',
      won: false,
      battleId: defSession.battleId,
      creepsKilled: 8,
    });
    assert.equal(defRes.status, 200);
    assert.equal(defRes.body.defeatRewardSuppressed, false);
    assert.ok(defRes.body.rewards.sovereigns > 0);

    clockMs = srv1.getNowMs();
    await srv1.close();
    srv1 = null;

    // Reabre o MESMO arquivo SQLite em nova instância do servidor
    srv2 = await startConquestTestServer({ dbPath, initialNowMs: clockMs });

    // 1. Cooldown de derrota sobreviveu ao restart (derrota de 15s dentro da janela de 30s -> suprimida!)
    const defSession2 = await startBattleNonce(srv2.baseUrl, p.token, 'planet_terra_verde', 1);
    srv2.advanceSeconds(MIN_DEFEAT_REWARD_SECONDS);
    const defSuppressed = await reqJson(srv2.baseUrl, 'POST', '/api/conquest/report-battle', p.token, {
      planetId: 'planet_terra_verde',
      won: false,
      battleId: defSession2.battleId,
      creepsKilled: 8,
    });
    assert.equal(defSuppressed.status, 200);
    assert.equal(defSuppressed.body.defeatRewardSuppressed, true);
    assert.equal(defSuppressed.body.rewards.sovereigns, 0);

    // 2. Nonce aberto antes do restart continua válido e respeita anti-replay após consumo
    const winAfterRestart = await reqJson(srv2.baseUrl, 'POST', '/api/conquest/report-battle', p.token, {
      planetId: 'planet_terra_verde',
      won: true,
      battleId: openSession.battleId,
    });
    assert.equal(winAfterRestart.status, 200);
    assert.equal(winAfterRestart.body.battleId, openSession.battleId);
    assert.equal(winAfterRestart.body.durationSeconds, 30);

    const replayAfterRestart = await reqJson(srv2.baseUrl, 'POST', '/api/conquest/report-battle', p.token, {
      planetId: 'planet_terra_verde',
      won: true,
      battleId: openSession.battleId,
    });
    assert.equal(replayAfterRestart.status, 409);
    assert.equal(replayAfterRestart.body.code, 'battle_already_reported');
  } finally {
    if (srv1) await srv1.close();
    if (srv2) await srv2.close();
    fs.rmSync(tmpDir, { recursive: true, force: true });
  }
});

test('Planet Conquest /api/story/reset limpa conquest_battle_sessions e conquest_defeat_cooldowns apenas da conta', async () => {
  const srv = await startConquestTestServer();
  try {
    const p1 = await registerPlayer(srv.baseUrl, 'ResetOne', 'reset1@planetdiscover.test');
    const p2 = await registerPlayer(srv.baseUrl, 'ResetTwo', 'reset2@planetdiscover.test');

    for (const p of [p1, p2]) {
      assert.equal((await reqJson(srv.baseUrl, 'POST', '/api/conquest/clear-orbit', p.token, {
        planetId: 'planet_terra_verde',
        heroLevel: 1,
      })).status, 200);
      const sbDef = await startBattleNonce(srv.baseUrl, p.token, 'planet_terra_verde', 1);
      srv.advanceSeconds(MIN_DEFEAT_REWARD_SECONDS);
      const d = await reqJson(srv.baseUrl, 'POST', '/api/conquest/report-battle', p.token, {
        planetId: 'planet_terra_verde',
        won: false,
        battleId: sbDef.battleId,
      });
      assert.equal(d.status, 200);
    }
    const p1Open = await startBattleNonce(srv.baseUrl, p1.token, 'planet_terra_verde', 1);
    const p2Open = await startBattleNonce(srv.baseUrl, p2.token, 'planet_terra_verde', 1);

    assert.ok(srv.db.prepare('SELECT COUNT(*) AS c FROM conquest_battle_sessions WHERE account_id = ?').get(p1.accountId).c >= 1);
    assert.equal(srv.db.prepare('SELECT COUNT(*) AS c FROM conquest_defeat_cooldowns WHERE account_id = ?').get(p1.accountId).c, 1);

    const reset = await reqJson(srv.baseUrl, 'POST', '/api/story/reset', p1.token);
    assert.equal(reset.status, 200);
    assert.equal(reset.body.reset, true);
    assert.ok(reset.body.clearedTables.includes('player_planet_conquests'));
    assert.ok(reset.body.clearedTables.includes('conquest_battle_sessions'));
    assert.ok(reset.body.clearedTables.includes('conquest_defeat_cooldowns'));

    assert.equal(srv.db.prepare('SELECT COUNT(*) AS c FROM player_planet_conquests WHERE account_id = ?').get(p1.accountId).c, 0);
    assert.equal(srv.db.prepare('SELECT COUNT(*) AS c FROM conquest_battle_sessions WHERE account_id = ?').get(p1.accountId).c, 0);
    assert.equal(srv.db.prepare('SELECT COUNT(*) AS c FROM conquest_defeat_cooldowns WHERE account_id = ?').get(p1.accountId).c, 0);

    // Nonce antigo de p1 passa a retornar 404
    const stale = await reqJson(srv.baseUrl, 'POST', '/api/conquest/report-battle', p1.token, {
      planetId: 'planet_terra_verde',
      won: true,
      battleId: p1Open.battleId,
    });
    assert.equal(stale.status, 404);
    assert.equal(stale.body.code, 'battle_not_found');

    // Conta p2 permanece intacta
    assert.ok(srv.db.prepare('SELECT COUNT(*) AS c FROM conquest_battle_sessions WHERE battle_id = ?').get(p2Open.battleId).c === 1);
    assert.equal(srv.db.prepare('SELECT COUNT(*) AS c FROM conquest_defeat_cooldowns WHERE account_id = ?').get(p2.accountId).c, 1);
  } finally {
    await srv.close();
  }
});

test('Planet Conquest clearOrbit origin lock, heroLevel omitido -> 1, e planet_secret_aether 422 rts_not_supported', async () => {
  const srv = await startConquestTestServer();
  try {
    const p = await registerPlayer(srv.baseUrl, 'OriginCheck', 'origin@planetdiscover.test');

    // Khar-Dûn bloqueado em clear-orbit (422)
    const originClr = await reqJson(srv.baseUrl, 'POST', '/api/conquest/clear-orbit', p.token, {
      planetId: 'planet_khardun',
      heroLevel: 50,
    });
    assert.equal(originClr.status, 422);
    assert.equal(originClr.body.code, 'origin_planet_locked');

    // heroLevel omitido ou null -> default 1 (bloqueado em cosmos_planet_12 que exige Nv.10; permitido em Terra Nova Nv.1)
    const omitLvl = await reqJson(srv.baseUrl, 'POST', '/api/conquest/clear-orbit', p.token, {
      planetId: 'cosmos_planet_12',
    });
    assert.equal(omitLvl.status, 403);
    assert.equal(omitLvl.body.code, 'level_required');

    const nullLvl = await reqJson(srv.baseUrl, 'POST', '/api/conquest/clear-orbit', p.token, {
      planetId: 'cosmos_planet_12',
      heroLevel: null,
    });
    assert.equal(nullLvl.status, 403);
    assert.equal(nullLvl.body.code, 'level_required');

    const terraDefaultLvl = await reqJson(srv.baseUrl, 'POST', '/api/conquest/clear-orbit', p.token, {
      planetId: 'planet_terra_verde',
    });
    assert.equal(terraDefaultLvl.status, 200);
    assert.equal(terraDefaultLvl.body.orbitCleared, true);

    // planet_secret_aether não suporta RTS -> 422 rts_not_supported em start-battle e report-battle
    const aetherStart = await reqJson(srv.baseUrl, 'POST', '/api/conquest/start-battle', p.token, {
      planetId: 'planet_secret_aether',
      heroLevel: 99,
    });
    assert.equal(aetherStart.status, 422);
    assert.equal(aetherStart.body.code, 'rts_not_supported');

    const aetherReport = await reqJson(srv.baseUrl, 'POST', '/api/conquest/report-battle', p.token, {
      planetId: 'planet_secret_aether',
      won: true,
      heroLevel: 99,
      battleId: 'btl_should_fail_rts_first',
    });
    assert.equal(aetherReport.status, 422);
    assert.equal(aetherReport.body.code, 'rts_not_supported');
  } finally {
    await srv.close();
  }
});

test('Planet Conquest cap 12 ciclos (upgradeColony), liquidação retroativa 0.5x de cerco expirado e backfill de timestamp zero', async () => {
  const srv = await startConquestTestServer();
  try {
    const p = await registerPlayer(srv.baseUrl, 'CapSiegeUser', 'capsiege@planetdiscover.test');
    await conquerPlanet(srv, p.token, 'planet_terra_verde', { heroLevel: 1 });

    const terra = getConquestPlanetDef('planet_terra_verde');
    const gMult = 1.04;
    const lv1Yield = computeCycleYield(terra, 1);
    const lv2Yield = computeCycleYield(terra, 2);
    const lv1CapSov = Math.round(lv1Yield.sovereigns * gMult) * MAX_ACCUMULATED_CYCLES;
    const lv2CapSov = Math.round(lv2Yield.sovereigns * gMult) * MAX_ACCUMULATED_CYCLES;

    // Bypass de 24 ciclos bloqueado: 20 min em Nv.1 -> inicia upgrade Nv.2 (cap 12) -> +30s conclui -> +20 min em Nv.2 -> collect (cap 12, nunca 24!)
    srv.advanceSeconds(20 * 60);
    const up2 = await reqJson(srv.baseUrl, 'POST', '/api/conquest/upgrade-colony', p.token, {
      planetId: 'planet_terra_verde',
      wallet: { sovereigns: 5000, metals: 500, minerals: 500 },
    });
    assert.equal(up2.status, 200);
    assert.equal(up2.body.colonyLevel, 1);
    assert.equal(up2.body.upgrading, true);
    assert.equal(up2.body.upgradingTargetLevel, 2);
    assert.equal(up2.body.record.accumulatedSovereigns, lv1CapSov);

    srv.advanceSeconds(getColonyUpgradeDurationSeconds(2) + 20 * 60);
    const colCapped = await reqJson(srv.baseUrl, 'POST', '/api/conquest/collect-tributes', p.token, {
      accountId: p.accountId,
      planetId: 'planet_terra_verde',
    });
    assert.equal(colCapped.status, 200);
    assert.equal(colCapped.body.collected.sovereigns, lv2CapSov);
    assert.equal(colCapped.body.collected.metals, Math.max(20, Math.round(lv2Yield.metals * gMult) * MAX_ACCUMULATED_CYCLES));
    assert.equal(colCapped.body.collected.minerals, Math.max(20, Math.round(lv2Yield.minerals * gMult) * MAX_ACCUMULATED_CYCLES));
    assert.equal(colCapped.body.collected.organic, Math.max(20, Math.round(lv2Yield.organic * gMult) * MAX_ACCUMULATED_CYCLES));

    // Liquidação retroativa de cerco expirado: 2 ciclos pré-cerco (1.0x) + 3 ciclos sob cerco (0.5x)
    srv.advanceSeconds(120);
    const trg = srv.conquestStore.triggerSiege(p.accountId, 'planet_terra_verde', 2, 180);
    assert.equal(trg.status, 200);
    srv.advanceSeconds(181);
    const expectedExpireIso = new Date(srv.getNowMs()).toISOString();

    const colRetro = await reqJson(srv.baseUrl, 'POST', '/api/conquest/collect-tributes', p.token, {
      accountId: p.accountId,
      planetId: 'planet_terra_verde',
    });
    assert.equal(colRetro.status, 200);

    const fullSov = Math.round(lv2Yield.sovereigns * gMult);
    const siegeSov = Math.max(1, Math.round(lv2Yield.sovereigns * gMult * SIEGE_TRIBUTE_MULTIPLIER));
    const fullMet = Math.round(lv2Yield.metals * gMult);
    const siegeMet = Math.max(1, Math.round(lv2Yield.metals * gMult * SIEGE_TRIBUTE_MULTIPLIER));
    const fullMin = Math.round(lv2Yield.minerals * gMult);
    const siegeMin = Math.max(1, Math.round(lv2Yield.minerals * gMult * SIEGE_TRIBUTE_MULTIPLIER));
    const fullOrg = Math.round(lv2Yield.organic * gMult);
    const siegeOrg = Math.max(1, Math.round(lv2Yield.organic * gMult * SIEGE_TRIBUTE_MULTIPLIER));

    assert.equal(colRetro.body.collected.sovereigns, 2 * fullSov + 3 * siegeSov);
    assert.equal(colRetro.body.collected.metals, 2 * fullMet + 3 * siegeMet);
    assert.equal(colRetro.body.collected.minerals, 2 * fullMin + 3 * siegeMin);
    assert.equal(colRetro.body.collected.organic, 2 * fullOrg + 3 * siegeOrg);
    assert.ok(colRetro.body.collected.sovereigns < 5 * fullSov);

    const rawRow = srv.db.prepare(
      'SELECT siege_active, siege_started_at_iso, siege_expires_at_iso, siege_last_resolved_at_iso FROM player_planet_conquests WHERE account_id = ? AND planet_id = ?',
    ).get(p.accountId, 'planet_terra_verde');
    assert.equal(rawRow.siege_active, 0);
    assert.equal(rawRow.siege_started_at_iso, '');
    assert.equal(rawRow.siege_expires_at_iso, '');
    assert.equal(rawRow.siege_last_resolved_at_iso, expectedExpireIso);

    const rec = colRetro.body.state.records.find((r) => r.planetId === 'planet_terra_verde');
    assert.equal(rec.siegeLastResolvedAtIso, expectedExpireIso);
    assert.equal(rec.siege_last_resolved_at_iso, expectedExpireIso);

    // Backfill de production_last_collected_ms = 0 em colônia conquistada
    srv.db.prepare(
      'UPDATE player_planet_conquests SET production_last_collected_ms = 0 WHERE account_id = ? AND planet_id = ?',
    ).run(p.accountId, 'planet_terra_verde');
    const stBackfill = await reqJson(srv.baseUrl, 'GET', `/api/conquest/state?accountId=${p.accountId}`, p.token);
    assert.equal(stBackfill.status, 200);
    const backfilledRow = srv.db.prepare(
      'SELECT production_last_collected_ms FROM player_planet_conquests WHERE account_id = ? AND planet_id = ?',
    ).get(p.accountId, 'planet_terra_verde');
    assert.equal(backfilledRow.production_last_collected_ms, srv.getNowMs());
  } finally {
    await srv.close();
  }
});

test('Planet Conquest HTTP hardening: JSON inválido/null/array/primitivo, boundary /api/conquestfoo, 405, invalid strength/duration, spoofing em todas POST e sweepExpiredSieges', async () => {
  const srv = await startConquestTestServer();
  const internalHdr = { 'x-internal-key': TEST_INTERNAL_KEY };
  try {
    const p1 = await registerPlayer(srv.baseUrl, 'SecHero1', 'sec1@planetdiscover.test');
    const p2 = await registerPlayer(srv.baseUrl, 'SecHero2', 'sec2@planetdiscover.test');

    // Boundary /api/conquestfoo não é interceptado pelo handler de conquista (retorna 404 genérico, não 401)
    const boundary = await reqRaw(srv.baseUrl, 'GET', '/api/conquestfoo');
    assert.equal(boundary.status, 404);
    assert.notEqual(boundary.body?.code, 'unauthorized');

    // Rota desconhecida dentro de /api/conquest/* com auth válida -> 404 not_found
    const unknownRoute = await reqJson(srv.baseUrl, 'GET', '/api/conquest/unknown-endpoint', p1.token);
    assert.equal(unknownRoute.status, 404);
    assert.equal(unknownRoute.body.code, 'not_found');

    // 405 method_not_allowed com header Allow
    const wrongStateMethod = await reqJson(srv.baseUrl, 'POST', '/api/conquest/state', p1.token, {});
    assert.equal(wrongStateMethod.status, 405);
    assert.equal(wrongStateMethod.body.code, 'method_not_allowed');
    assert.equal(wrongStateMethod.headers.get('allow'), 'GET');

    const postRoutes = [
      '/api/conquest/clear-orbit',
      '/api/conquest/start-battle',
      '/api/conquest/start-siege-battle',
      '/api/conquest/report-battle',
      '/api/conquest/found-colony',
      '/api/conquest/upgrade-colony',
      '/api/conquest/cancel-colony-upgrade',
      '/api/conquest/collect-tributes',
      '/api/conquest/trigger-siege',
      '/api/conquest/resolve-siege',
      '/api/conquest/reset',
    ];
    for (const route of postRoutes) {
      const m405 = await reqJson(srv.baseUrl, 'GET', route, p1.token);
      assert.equal(m405.status, 405, `Expected 405 on GET ${route}`);
      assert.equal(m405.body.code, 'method_not_allowed');
      assert.equal(m405.headers.get('allow'), 'POST');
    }

    // JSON malformado / null / array / primitivos -> 400
    for (const [raw, expectedCode] of [
      ['{broken', 'invalid_json'],
      ['null', 'invalid_body'],
      ['[1,2,3]', 'invalid_body'],
      ['"just a string"', 'invalid_body'],
      ['42', 'invalid_body'],
      ['true', 'invalid_body'],
    ]) {
      const bad = await reqRaw(srv.baseUrl, 'POST', '/api/conquest/clear-orbit', p1.token, raw);
      assert.equal(bad.status, 400, `raw=${raw}`);
      assert.equal(bad.body.code, expectedCode, `raw=${raw}`);
    }

    // Cross-account spoofing nas rotas de jogador -> 403 account_mismatch;
    // trigger-siege com x-internal-key válido permite alvo cross-account (409 colony_not_founded)
    for (const route of postRoutes) {
      const headers = route === '/api/conquest/trigger-siege' ? internalHdr : {};
      const spoof = await reqJson(srv.baseUrl, 'POST', route, p1.token, {
        accountId: p2.accountId,
        planetId: 'planet_terra_verde',
      }, headers);
      if (route === '/api/conquest/trigger-siege') {
        assert.equal(spoof.status, 409, 'Expected 409 colony_not_founded on internal cross-account trigger-siege');
        assert.equal(spoof.body.code, 'colony_not_founded');
      } else {
        assert.equal(spoof.status, 403, `Expected 403 spoof on ${route}`);
        assert.equal(spoof.body.code, 'account_mismatch', route);
      }
    }

    // Planeta desconhecido -> 404 planet_not_found
    for (const route of [
      '/api/conquest/clear-orbit',
      '/api/conquest/start-battle',
      '/api/conquest/start-siege-battle',
      '/api/conquest/report-battle',
      '/api/conquest/found-colony',
      '/api/conquest/upgrade-colony',
      '/api/conquest/cancel-colony-upgrade',
      '/api/conquest/collect-tributes',
      '/api/conquest/trigger-siege',
      '/api/conquest/resolve-siege',
    ]) {
      const headers = route === '/api/conquest/trigger-siege' ? internalHdr : {};
      const nf = await reqJson(srv.baseUrl, 'POST', route, p1.token, { planetId: 'planet_does_not_exist' }, headers);
      assert.equal(nf.status, 404, `Expected 404 on ${route}`);
      assert.equal(nf.body.code, 'planet_not_found', route);
    }

    // trigger-siege: strength e durationSeconds inválidos -> 422
    for (const badStrength of [0, 6, -1, 2.5, 'abc', true]) {
      const r = await reqJson(srv.baseUrl, 'POST', '/api/conquest/trigger-siege', p1.token, {
        planetId: 'planet_terra_verde',
        strength: badStrength,
        durationSeconds: 120,
      }, internalHdr);
      assert.equal(r.status, 422, `strength=${String(badStrength)}`);
      assert.equal(r.body.code, 'invalid_siege_strength');
    }
    for (const badDur of [59, 604801, 0, -10, 'abc', true]) {
      const r = await reqJson(srv.baseUrl, 'POST', '/api/conquest/trigger-siege', p1.token, {
        planetId: 'planet_terra_verde',
        strength: 2,
        durationSeconds: badDur,
      }, internalHdr);
      assert.equal(r.status, 422, `duration=${String(badDur)}`);
      assert.equal(r.body.code, 'invalid_siege_duration');
    }

    // sweepExpiredSieges(): liquida cercos expirados com 0.5x, limpa timestamps e poda nonces expirados
    await conquerPlanet(srv, p1.token, 'planet_terra_verde', { heroLevel: 1 });
    assert.equal((await reqJson(srv.baseUrl, 'POST', '/api/conquest/upgrade-colony', p1.token, {
      planetId: 'planet_terra_verde',
      wallet: { sovereigns: 5000, metals: 500, minerals: 500 },
    })).status, 200);
    srv.advanceSeconds(getColonyUpgradeDurationSeconds(2));
    const staleNonce = await startBattleNonce(srv.baseUrl, p1.token, 'planet_terra_verde', 1);
    const trg = srv.conquestStore.triggerSiege(p1.accountId, 'planet_terra_verde', 2, 60);
    assert.equal(trg.status, 200);

    // Avança 2h+1s (expira cerco E nonce)
    srv.advanceSeconds(BATTLE_NONCE_TTL_MS / 1000 + 1);
    const swept = srv.conquestStore.sweepExpiredSieges();
    assert.equal(swept.clearedCount, 1);
    assert.deepEqual(swept.expired, [{ accountId: p1.accountId, planetId: 'planet_terra_verde' }]);

    const sweptAgain = srv.conquestStore.sweepExpiredSieges();
    assert.equal(sweptAgain.clearedCount, 0);

    const rowAfterSweep = srv.db.prepare(
      'SELECT siege_active, siege_expires_at_iso, siege_last_resolved_at_iso FROM player_planet_conquests WHERE account_id = ? AND planet_id = ?',
    ).get(p1.accountId, 'planet_terra_verde');
    assert.equal(rowAfterSweep.siege_active, 0);
    assert.equal(rowAfterSweep.siege_expires_at_iso, '');
    assert.ok(rowAfterSweep.siege_last_resolved_at_iso);

    const nonceAfterSweep = srv.db.prepare(
      'SELECT 1 FROM conquest_battle_sessions WHERE battle_id = ?',
    ).get(staleNonce.battleId);
    assert.equal(nonceAfterSweep, undefined);
  } finally {
    await srv.close();
  }
});

test('Wave 0 P0: found-colony guards, repeat-win pre-fundação, booleanos estritos e clear-orbit preserva stage=5/4', async () => {
  const srv = await startConquestTestServer();
  try {
    const p = await registerPlayer(srv.baseUrl, 'Wave0Guards', 'w0guards@planetdiscover.test');

    // found-colony bloqueado em Khar-Dûn e planet_secret_aether (supportsRts=false)
    const fndOrigin = await reqJson(srv.baseUrl, 'POST', '/api/conquest/found-colony', p.token, {
      planetId: 'planet_khardun',
    });
    assert.equal(fndOrigin.status, 422);
    assert.equal(fndOrigin.body.code, 'origin_planet_locked');

    const fndNoRts = await reqJson(srv.baseUrl, 'POST', '/api/conquest/found-colony', p.token, {
      planetId: 'planet_secret_aether',
      heroLevel: 99,
    });
    assert.equal(fndNoRts.status, 422);
    assert.equal(fndNoRts.body.code, 'rts_not_supported');

    const clrNoRts = await reqJson(srv.baseUrl, 'POST', '/api/conquest/clear-orbit', p.token, {
      planetId: 'planet_secret_aether',
      heroLevel: 99,
    });
    assert.equal(clrNoRts.status, 422);
    assert.equal(clrNoRts.body.code, 'rts_not_supported');

    // clear-orbit em planet_terra_verde SEM vencer batalha terrestre -> found-colony bloqueado (409 conquest_not_ready)
    const clrTerra = await reqJson(srv.baseUrl, 'POST', '/api/conquest/clear-orbit', p.token, {
      planetId: 'planet_terra_verde',
      heroLevel: 1,
    });
    assert.equal(clrTerra.status, 200);
    const fndNoBattle = await reqJson(srv.baseUrl, 'POST', '/api/conquest/found-colony', p.token, {
      planetId: 'planet_terra_verde',
    });
    assert.equal(fndNoBattle.status, 409);
    assert.equal(fndNoBattle.body.code, 'conquest_not_ready');

    // found-colony bloqueado por heroLevel < requiredMinLevel (tanto explícito quanto clamp via saves.hero_level)
    const eclipseDef = getConquestPlanetDef('planet_eclipse');
    const fndLowLvl = await reqJson(srv.baseUrl, 'POST', '/api/conquest/found-colony', p.token, {
      planetId: 'planet_eclipse',
      heroLevel: Math.max(1, eclipseDef.requiredMinLevel - 1),
    });
    assert.equal(fndLowLvl.status, 403);
    assert.equal(fndLowLvl.body.code, 'level_required');

    // Com row em saves (hero_level=5), tentar spoofar heroLevel=99 ou omitir em planet_eclipse -> 403 level_required
    srv.db.prepare(`
      INSERT INTO saves (account_id, slot, data, version, size_bytes, updated_at, hero_level)
      VALUES (?, 'save_slot_1', '{}', 1, 2, ?, 5)
    `).run(p.accountId, new Date(srv.getNowMs()).toISOString());
    const fndSpoofLvl = await reqJson(srv.baseUrl, 'POST', '/api/conquest/found-colony', p.token, {
      planetId: 'planet_eclipse',
      heroLevel: 99,
    });
    assert.equal(fndSpoofLvl.status, 403);
    assert.equal(fndSpoofLvl.body.code, 'level_required');
    const fndOmitLvl = await reqJson(srv.baseUrl, 'POST', '/api/conquest/found-colony', p.token, {
      planetId: 'planet_eclipse',
    });
    assert.equal(fndOmitLvl.status, 403);
    assert.equal(fndOmitLvl.body.code, 'level_required');
    srv.db.prepare('DELETE FROM saves WHERE account_id = ?').run(p.accountId);

    // Booleanos estritos em report-battle: "false", "0", 1, "true" são tratados como derrota!
    for (const nonBoolTrue of ['false', '0', 1, 'true']) {
      const sb = await startBattleNonce(srv.baseUrl, p.token, 'planet_terra_verde', 1);
      srv.advanceSeconds(MIN_DEFEAT_REWARD_SECONDS);
      const rep = await reqJson(srv.baseUrl, 'POST', '/api/conquest/report-battle', p.token, {
        planetId: 'planet_terra_verde',
        won: nonBoolTrue,
        heroLevel: 1,
        battleId: sb.battleId,
      });
      assert.equal(rep.status, 200, `won=${JSON.stringify(nonBoolTrue)}`);
      assert.equal(rep.body.won, false, `won=${JSON.stringify(nonBoolTrue)} deve virar false`);
      assert.equal(rep.body.groundBattleWon, false);
      assert.equal(rep.body.record.stage, CONQUEST_STAGE.GroundConquestBattle);
      srv.advanceSeconds(DEFEAT_REWARD_COOLDOWN_MS / 1000 + 1);
    }

    // clear-orbit NÃO pode rebaixar stage=5 (GroundConquestBattle) para stage=3
    const clrAfterLoss = await reqJson(srv.baseUrl, 'POST', '/api/conquest/clear-orbit', p.token, {
      planetId: 'planet_terra_verde',
      heroLevel: 1,
    });
    assert.equal(clrAfterLoss.status, 200);
    assert.equal(clrAfterLoss.body.stage, CONQUEST_STAGE.GroundConquestBattle);
    assert.equal(clrAfterLoss.body.record.stage, CONQUEST_STAGE.GroundConquestBattle);

    // Primeira vitória -> stage=3, ground_battle_won=1
    const sbWin1 = await startBattleNonce(srv.baseUrl, p.token, 'planet_terra_verde', 1);
    srv.advanceSeconds(30);
    const win1 = await reqJson(srv.baseUrl, 'POST', '/api/conquest/report-battle', p.token, {
      planetId: 'planet_terra_verde',
      won: true,
      heroLevel: 1,
      battleId: sbWin1.battleId,
      creepsKilled: 20,
      relaysCaptured: 2,
      generalsDefeated: 1,
      troopsTrained: 10,
    });
    assert.equal(win1.status, 200);
    assert.equal(win1.body.repeatVictory, false);
    assert.equal(win1.body.record.stage, CONQUEST_STAGE.ReadyForMothershipLanding);
    assert.equal(win1.body.record.groundBattleWon, true);

    // Anti-farm repeat-win (0.20x capped) ANTES de found-colony: stage continua 3 e ground_battle_won=1
    const sbWin2 = await startBattleNonce(srv.baseUrl, p.token, 'planet_terra_verde', 1);
    srv.advanceSeconds(30);
    const win2 = await reqJson(srv.baseUrl, 'POST', '/api/conquest/report-battle', p.token, {
      planetId: 'planet_terra_verde',
      won: true,
      heroLevel: 1,
      battleId: sbWin2.battleId,
      creepsKilled: 200,
      relaysCaptured: 10,
      generalsDefeated: 5,
      troopsTrained: 100,
    });
    assert.equal(win2.status, 200);
    assert.equal(win2.body.alreadyConquered, false);
    assert.equal(win2.body.repeatVictory, true);
    assert.equal(win2.body.record.stage, CONQUEST_STAGE.ReadyForMothershipLanding);
    assert.equal(win2.body.record.groundBattleWon, true);
    assert.equal(win2.body.record.groundBattlesWonCount, 2);
    assert.deepEqual(win2.body.rewards, {
      sovereigns: 150,
      metals: 12,
      minerals: 12,
      organic: 4,
      crystalDust: 25,
    });

    // Funda colônia (stage=4) e confirma que clear-orbit não rebaixa stage=4 para 3
    const fnd = await reqJson(srv.baseUrl, 'POST', '/api/conquest/found-colony', p.token, {
      planetId: 'planet_terra_verde',
      tileX: 9,
      tileZ: -2,
    });
    assert.equal(fnd.status, 200);
    assert.equal(fnd.body.record.stage, CONQUEST_STAGE.Conquered);
    const clrAfterConq = await reqJson(srv.baseUrl, 'POST', '/api/conquest/clear-orbit', p.token, {
      planetId: 'planet_terra_verde',
      heroLevel: 1,
    });
    assert.equal(clrAfterConq.status, 200);
    assert.equal(clrAfterConq.body.stage, CONQUEST_STAGE.Conquered);

    // Evolui para Nv.2 e valida booleanos estritos em resolve-siege ("false" / "0" -> derrota sem recompensa)
    assert.equal((await reqJson(srv.baseUrl, 'POST', '/api/conquest/upgrade-colony', p.token, {
      planetId: 'planet_terra_verde',
      wallet: { sovereigns: 5000, metals: 500, minerals: 500 },
    })).status, 200);
    srv.advanceSeconds(getColonyUpgradeDurationSeconds(2));

    for (const nonBoolTrue of ['false', '0', 1, 'true']) {
      const trg = srv.conquestStore.triggerSiege(p.accountId, 'planet_terra_verde', 2, 600);
      assert.equal(trg.status, 200);
      const siegeSession = await startSiegeNonce(srv.baseUrl, p.token, 'planet_terra_verde');
      srv.advanceSeconds(20);
      const res = await reqJson(srv.baseUrl, 'POST', '/api/conquest/resolve-siege', p.token, {
        planetId: 'planet_terra_verde',
        won: nonBoolTrue,
        battleId: siegeSession.battleId,
      });
      assert.equal(res.status, 200, `resolve-siege won=${JSON.stringify(nonBoolTrue)}`);
      assert.equal(res.body.won, false);
      assert.equal(res.body.siegeCleared, false);
      assert.equal(res.body.state.activeSieges.length, 0);
      assert.equal(res.body.colonyRetained, true);
      assert.equal(res.body.hasReward, false);
      assert.equal(res.body.rewards.sovereigns, 0);
      srv.advanceSeconds(SIEGE_COOLDOWN_MS / 1000 + 1);
    }
  } finally {
    await srv.close();
  }
});

test('Wave 0 P0/P1: upgrade-colony wallet string "1e9" (400 invalid_wallet) e dedução atômica em conquest_wallet_ledger', async () => {
  const srv = await startConquestTestServer();
  try {
    const p = await registerPlayer(srv.baseUrl, 'LedgerHero', 'ledger@planetdiscover.test');
    await conquerPlanet(srv, p.token, 'planet_terra_verde', { heroLevel: 1 });

    // Rejeita wallets malformadas com 400 invalid_wallet (incluindo "1e9")
    for (const badWallet of [
      { sovereigns: '1e9', metals: 100, minerals: 100 },
      { sovereigns: -1, metals: 100, minerals: 100 },
      { sovereigns: 1000, metals: '50', minerals: 100 },
      { sovereigns: 1000, metals: 100, minerals: 100, organic: '5' },
      { sovereigns: 1000, metals: 100, minerals: 100, organic: -2 },
      [1000, 100, 100],
      '1e9',
    ]) {
      const r = await reqJson(srv.baseUrl, 'POST', '/api/conquest/upgrade-colony', p.token, {
        planetId: 'planet_terra_verde',
        wallet: badWallet,
      });
      assert.equal(r.status, 400, `wallet=${JSON.stringify(badWallet)}`);
      assert.equal(r.body.code, 'invalid_wallet');
    }

    // Ledger autoritativo: saldo insuficiente bloqueia mesmo com body.wallet gigante
    const cost1 = computeColonyUpgradeCost(1);
    const iso = new Date(srv.getNowMs()).toISOString();
    srv.db.prepare(`
      INSERT INTO conquest_wallet_ledger (account_id, sovereigns, metals, minerals, organic, updated_at_iso)
      VALUES (?, ?, ?, ?, ?, ?)
    `).run(p.accountId, cost1.sovereigns - 1, cost1.metals + 5, cost1.minerals + 5, 10, iso);

    const denied = await reqJson(srv.baseUrl, 'POST', '/api/conquest/upgrade-colony', p.token, {
      planetId: 'planet_terra_verde',
      wallet: { sovereigns: 999999, metals: 999999, minerals: 999999, organic: 999999 },
    });
    assert.equal(denied.status, 422);
    assert.equal(denied.body.code, 'cannot_afford');

    // Saldo suficiente apenas para 1 upgrade: duas requisições concorrentes -> só 1 vence, newWallet exato, zero saldo negativo
    srv.db.prepare(`
      UPDATE conquest_wallet_ledger
      SET sovereigns = ?, metals = ?, minerals = ?, organic = ?
      WHERE account_id = ?
    `).run(cost1.sovereigns + 50, cost1.metals + 5, cost1.minerals + 3, 7, p.accountId);

    const [u1, u2] = await Promise.all([
      reqJson(srv.baseUrl, 'POST', '/api/conquest/upgrade-colony', p.token, { planetId: 'planet_terra_verde' }),
      reqJson(srv.baseUrl, 'POST', '/api/conquest/upgrade-colony', p.token, { planetId: 'planet_terra_verde' }),
    ]);
    const wins = [u1, u2].filter((r) => r.status === 200);
    const fails = [u1, u2].filter((r) => r.status === 409);
    assert.equal(wins.length, 1);
    assert.equal(fails.length, 1);
    assert.equal(fails[0].body.code, 'upgrade_in_progress');
    assert.notEqual(fails[0].body.error, 'upgrade_in_progress');
    assert.ok(fails[0].body.error.length > 10);
    assert.equal(wins[0].body.colonyLevel, 1);
    assert.equal(wins[0].body.upgrading, true);
    assert.equal(wins[0].body.upgradingTargetLevel, 2);
    assert.deepEqual(wins[0].body.newWallet, {
      sovereigns: 50,
      metals: 5,
      minerals: 3,
      organic: 7,
    });

    const ledgerAfter = srv.db.prepare(
      'SELECT sovereigns, metals, minerals, organic FROM conquest_wallet_ledger WHERE account_id = ?',
    ).get(p.accountId);
    assert.deepEqual({ ...ledgerAfter }, { sovereigns: 50, metals: 5, minerals: 3, organic: 7 });
  } finally {
    await srv.close();
  }
});

test('Wave 0 P1: cap de nonces por conta (10) não expulsa outra conta e corrida report-battle concorrente', async () => {
  const srv = await startConquestTestServer();
  try {
    assert.equal(MAX_PENDING_BATTLES_PER_ACCOUNT, 10);
    const p1 = await registerPlayer(srv.baseUrl, 'NonceOne', 'nonce1@planetdiscover.test');
    const p2 = await registerPlayer(srv.baseUrl, 'NonceTwo', 'nonce2@planetdiscover.test');

    for (const p of [p1, p2]) {
      assert.equal((await reqJson(srv.baseUrl, 'POST', '/api/conquest/clear-orbit', p.token, {
        planetId: 'planet_terra_verde',
        heroLevel: 1,
      })).status, 200);
    }

    const p2Nonces = [];
    for (let i = 0; i < 3; i++) {
      p2Nonces.push(await startBattleNonce(srv.baseUrl, p2.token, 'planet_terra_verde', 1));
      srv.advanceSeconds(1);
    }

    const p1Nonces = [];
    for (let i = 0; i < 12; i++) {
      p1Nonces.push(await startBattleNonce(srv.baseUrl, p1.token, 'planet_terra_verde', 1));
      srv.advanceSeconds(1);
    }

    const p1Count = srv.db.prepare(
      'SELECT COUNT(*) AS c FROM conquest_battle_sessions WHERE account_id = ? AND used = 0',
    ).get(p1.accountId).c;
    const p2Count = srv.db.prepare(
      'SELECT COUNT(*) AS c FROM conquest_battle_sessions WHERE account_id = ? AND used = 0',
    ).get(p2.accountId).c;
    assert.equal(p1Count, MAX_PENDING_BATTLES_PER_ACCOUNT);
    assert.equal(p2Count, 3);

    // Os 2 mais antigos de p1 foram podados (404), enquanto todos os de p2 permanecem intactos
    srv.advanceSeconds(10);
    for (let i = 0; i < 2; i++) {
      const evicted = await reqJson(srv.baseUrl, 'POST', '/api/conquest/report-battle', p1.token, {
        planetId: 'planet_terra_verde',
        won: true,
        battleId: p1Nonces[i].battleId,
      });
      assert.equal(evicted.status, 404);
      assert.equal(evicted.body.code, 'battle_not_found');
    }

    // Corrida concorrente de report-battle no MESMO nonce válido de p2 -> exatamente 1 vence, 2º recebe 409/404
    const targetNonce = p2Nonces[0].battleId;
    const [r1, r2] = await Promise.all([
      reqJson(srv.baseUrl, 'POST', '/api/conquest/report-battle', p2.token, {
        planetId: 'planet_terra_verde',
        won: true,
        battleId: targetNonce,
      }),
      reqJson(srv.baseUrl, 'POST', '/api/conquest/report-battle', p2.token, {
        planetId: 'planet_terra_verde',
        won: true,
        battleId: targetNonce,
      }),
    ]);
    const okRes = [r1, r2].filter((r) => r.status === 200);
    const lostRes = [r1, r2].filter((r) => r.status === 409 || r.status === 404);
    assert.equal(okRes.length, 1);
    assert.equal(lostRes.length, 1);
    assert.equal(lostRes[0].body.code, 'battle_already_reported');

    // Demais nonces de p2 continuam existindo
    const p2Remaining = srv.db.prepare(
      'SELECT COUNT(*) AS c FROM conquest_battle_sessions WHERE account_id = ? AND used = 0',
    ).get(p2.accountId).c;
    assert.equal(p2Remaining, 2);
  } finally {
    await srv.close();
  }
});

test('Wave 0 P1/P2: cerco ativo NÃO é retroativo (serializeRecord, collect-tributes, upgrade-colony), collect-tributes mix, internal key sem Bearer, 429 Retry-After e constantes', async () => {
  assert.equal(SIEGE_COOLDOWN_MS, 1_800_000);
  assert.equal(MAX_DEFENSE_SIEGE_MITIGATION, 0.60);
  assert.equal(roundHalfToEven(2.5), 2);
  assert.equal(roundHalfToEven(3.5), 4);
  assert.equal(evaluateSiegeTributeMultiplier(false, 0.5), 1);
  assert.ok(Math.abs(evaluateSiegeTributeMultiplier(true, 0.5) - 0.75) < 1e-9);
  assert.ok(Math.abs(evaluateSiegeTributeMultiplier(true, 9) - 0.8) < 1e-9);

  let rateLimitActive = false;
  const srv = await startConquestTestServer({
    limiter: {
      hit: () => (rateLimitActive ? { allowed: false, retryAfterSec: 11 } : { allowed: true }),
      peek: () => ({ allowed: true }),
      reset: () => {},
    },
  });
  const internalHdr = { 'x-internal-key': TEST_INTERNAL_KEY };

  try {
    const p = await registerPlayer(srv.baseUrl, 'ActiveSiegeMix', 'activesiege@planetdiscover.test');
    await conquerPlanet(srv, p.token, 'planet_terra_verde', { heroLevel: 1 });
    assert.equal((await reqJson(srv.baseUrl, 'POST', '/api/conquest/upgrade-colony', p.token, {
      planetId: 'planet_terra_verde',
      wallet: { sovereigns: 5000, metals: 500, minerals: 500 },
    })).status, 200);
    srv.advanceSeconds(getColonyUpgradeDurationSeconds(2));

    // 2 ciclos pré-cerco (1.0x) -> trigger-siege interno SEM Bearer -> 2 ciclos sob cerco (0.5x)
    srv.advanceSeconds(120);
    const trgNoBearer = await reqJson(srv.baseUrl, 'POST', '/api/conquest/trigger-siege', null, {
      accountId: p.accountId,
      planetId: 'planet_terra_verde',
      strength: 2,
      durationSeconds: 600,
    }, internalHdr);
    assert.equal(trgNoBearer.status, 200, JSON.stringify(trgNoBearer.body));
    assert.equal(trgNoBearer.body.siegeActive, true);

    // Valida query/body mismatch e account_id_required no trigger interno sem Bearer
    const mismatch = await reqJson(
      srv.baseUrl,
      'POST',
      `/api/conquest/trigger-siege?accountId=other_acc`,
      null,
      { accountId: p.accountId, planetId: 'planet_terra_verde' },
      internalHdr,
    );
    assert.equal(mismatch.status, 400);
    assert.equal(mismatch.body.code, 'account_mismatch');

    const missingAcc = await reqJson(
      srv.baseUrl,
      'POST',
      '/api/conquest/trigger-siege',
      null,
      { planetId: 'planet_terra_verde' },
      internalHdr,
    );
    assert.equal(missingAcc.status, 400);
    assert.equal(missingAcc.body.code, 'account_id_required');

    srv.advanceSeconds(120);

    const terraDef = getConquestPlanetDef('planet_terra_verde');
    const gMult1 = 1.04;
    const lv2Yield = computeCycleYield(terraDef, 2);
    const fullSov1 = roundHalfToEven(lv2Yield.sovereigns * gMult1);
    const siegeSov1 = Math.max(1, roundHalfToEven(lv2Yield.sovereigns * gMult1 * SIEGE_TRIBUTE_MULTIPLIER));
    const expectedNonRetroSov = 2 * fullSov1 + 2 * siegeSov1;

    // 1. serializeRecord (GET /api/conquest/state) preserva 2 pré-cerco em 1.0x + 2 sob cerco em 0.5x
    const st = await reqJson(srv.baseUrl, 'GET', `/api/conquest/state?accountId=${p.accountId}`, p.token);
    const recState = st.body.state.records.find((r) => r.planetId === 'planet_terra_verde');
    assert.equal(recState.accumulatedSovereigns, expectedNonRetroSov);
    assert.ok(recState.accumulatedSovereigns > 4 * siegeSov1);
    assert.ok(recState.accumulatedSovereigns < 4 * fullSov1);

    // 2. upgrade-colony com cerco ATIVO liquida 2*1.0x + 2*0.5x em accumulatedSovereigns e inicia timer Nv.3
    const up3 = await reqJson(srv.baseUrl, 'POST', '/api/conquest/upgrade-colony', p.token, {
      planetId: 'planet_terra_verde',
      wallet: { sovereigns: 5000, metals: 500, minerals: 500 },
    });
    assert.equal(up3.status, 200);
    assert.equal(up3.body.colonyLevel, 2);
    assert.equal(up3.body.upgrading, true);
    assert.equal(up3.body.upgradingTargetLevel, 3);
    assert.equal(up3.body.record.accumulatedSovereigns, expectedNonRetroSov);

    // Esvazia acumulado antes do teste de collect-tributes
    assert.equal((await reqJson(srv.baseUrl, 'POST', '/api/conquest/collect-tributes', p.token, {
      planetId: 'planet_terra_verde',
    })).status, 200);

    // Resolve cerco e testa 429 siege_cooldown com Retry-After + retryAfterSec via ?accountId= sem Bearer
    const siegeSession = await startSiegeNonce(srv.baseUrl, p.token, 'planet_terra_verde');
    srv.advanceSeconds(20);
    assert.equal((await reqJson(srv.baseUrl, 'POST', '/api/conquest/resolve-siege', p.token, {
      planetId: 'planet_terra_verde',
      won: true,
      battleId: siegeSession.battleId,
    })).status, 200);

    const cdRes = await reqJson(
      srv.baseUrl,
      'POST',
      `/api/conquest/trigger-siege?accountId=${p.accountId}`,
      null,
      { planetId: 'planet_terra_verde', strength: 2 },
      internalHdr,
    );
    assert.equal(cdRes.status, 429);
    assert.equal(cdRes.body.code, 'siege_cooldown');
    assert.ok(cdRes.body.retryAfterSec > 0);
    assert.equal(cdRes.headers.get('retry-after'), String(cdRes.body.retryAfterSec));

    // Avança cooldown, conquista Oceania e valida collect-tributes: "   " -> 400 + multi-colony mix
    srv.advanceSeconds(SIEGE_COOLDOWN_MS / 1000 + 1);
    const oceaniaDef = getConquestPlanetDef('planet_oceania');
    await conquerPlanet(srv, p.token, 'planet_oceania', { heroLevel: Math.max(1, oceaniaDef.requiredMinLevel) });

    // Coleta tudo para zerar t0 de ambas as colônias
    assert.equal((await reqJson(srv.baseUrl, 'POST', '/api/conquest/collect-tributes', p.token, {
      planetId: null,
    })).status, 200);

    for (const badId of ['   ', '', 123, true, {}]) {
      const badCol = await reqJson(srv.baseUrl, 'POST', '/api/conquest/collect-tributes', p.token, {
        planetId: badId,
      });
      assert.equal(badCol.status, 400, `planetId=${JSON.stringify(badId)}`);
      assert.equal(badCol.body.code, 'invalid_planet_id');
    }

    // 2 ciclos pré-cerco -> cerco ativo em Terra Verde (Nv.3) -> +2 ciclos -> collect-tributes mix (Terra Verde sob cerco + Oceania normal)
    srv.advanceSeconds(120);
    const trgMix = await reqJson(
      srv.baseUrl,
      'POST',
      `/api/conquest/trigger-siege?accountId=${p.accountId}`,
      null,
      { planetId: 'planet_terra_verde', strength: 2, durationSeconds: 600 },
      internalHdr,
    );
    assert.equal(trgMix.status, 200, JSON.stringify(trgMix.body));
    srv.advanceSeconds(120);

    const gMult2 = 1.08;
    const terraLv3 = computeCycleYield(terraDef, 3);
    const oceaniaLv1 = computeCycleYield(oceaniaDef, 1);
    const expectedTerraSov = 2 * roundHalfToEven(terraLv3.sovereigns * gMult2)
      + 2 * Math.max(1, roundHalfToEven(terraLv3.sovereigns * gMult2 * SIEGE_TRIBUTE_MULTIPLIER));
    const expectedOceaniaSov = 4 * roundHalfToEven(oceaniaLv1.sovereigns * gMult2);

    const colMix = await reqJson(srv.baseUrl, 'POST', '/api/conquest/collect-tributes', p.token, {
      planetId: null,
    });
    assert.equal(colMix.status, 200);
    assert.equal(colMix.body.collected.planetsCollected, 2);
    assert.equal(colMix.body.collected.sovereigns, expectedTerraSov + expectedOceaniaSov);

    // Rate limit 429 retorna Retry-After header + retryAfterSec JSON
    rateLimitActive = true;
    const rl = await reqJson(srv.baseUrl, 'GET', '/api/conquest/state', p.token);
    assert.equal(rl.status, 429);
    assert.equal(rl.body.code, 'rate_limited');
    assert.equal(rl.body.retryAfterSec, 11);
    assert.equal(rl.headers.get('retry-after'), '11');
  } finally {
    await srv.close();
  }
});

test('Wave 0 P1: POST /api/conquest/reset exige auth e limpa records/nonces/cooldowns/ledger apenas da conta', async () => {
  const srv = await startConquestTestServer();
  try {
    assert.equal((await reqJson(srv.baseUrl, 'POST', '/api/conquest/reset')).status, 401);

    const p1 = await registerPlayer(srv.baseUrl, 'ConqReset1', 'cr1@planetdiscover.test');
    const p2 = await registerPlayer(srv.baseUrl, 'ConqReset2', 'cr2@planetdiscover.test');

    for (const p of [p1, p2]) {
      await conquerPlanet(srv, p.token, 'planet_terra_verde', { heroLevel: 1 });
      const sbDef = await startBattleNonce(srv.baseUrl, p.token, 'planet_terra_verde', 1);
      srv.advanceSeconds(MIN_DEFEAT_REWARD_SECONDS);
      assert.equal((await reqJson(srv.baseUrl, 'POST', '/api/conquest/report-battle', p.token, {
        planetId: 'planet_terra_verde',
        won: false,
        battleId: sbDef.battleId,
      })).status, 200);
      await startBattleNonce(srv.baseUrl, p.token, 'planet_terra_verde', 1);
      srv.db.prepare(`
        INSERT INTO conquest_wallet_ledger (account_id, sovereigns, metals, minerals, organic, updated_at_iso)
        VALUES (?, 500, 50, 50, 10, ?)
      `).run(p.accountId, new Date(srv.getNowMs()).toISOString());
    }

    const res = await reqJson(srv.baseUrl, 'POST', '/api/conquest/reset', p1.token, {});
    assert.equal(res.status, 200);
    assert.equal(res.body.ok, true);
    assert.equal(res.body.reset, true);
    assert.equal(res.body.clearedRecords, 1);
    assert.equal(res.body.state.totalConquered, 0);
    assert.deepEqual(res.body.state.records, []);

    const resEmpty = await reqJson(srv.baseUrl, 'POST', '/api/conquest/reset', p1.token, {});
    assert.equal(resEmpty.status, 200);
    assert.equal(resEmpty.body.ok, true);
    assert.equal(resEmpty.body.reset, true);
    assert.equal(resEmpty.body.clearedRecords, 0);

    for (const tbl of ['player_planet_conquests', 'conquest_battle_sessions', 'conquest_defeat_cooldowns', 'conquest_wallet_ledger']) {
      assert.equal(srv.db.prepare(`SELECT COUNT(*) AS c FROM ${tbl} WHERE account_id = ?`).get(p1.accountId).c, 0, `${tbl} p1`);
      assert.ok(srv.db.prepare(`SELECT COUNT(*) AS c FROM ${tbl} WHERE account_id = ?`).get(p2.accountId).c >= 1, `${tbl} p2`);
    }
  } finally {
    await srv.close();
  }
});

test('Wave 0 Schema Parity: database_schema.sql CHECK constraints, conquest_wallet_ledger e 10 story FKs ON DELETE CASCADE', () => {
  const schemaPath = path.join(path.dirname(new URL(import.meta.url).pathname), '..', 'database_schema.sql');
  const sql = fs.readFileSync(schemaPath, 'utf8');

  const dbSql = openAccountDatabase(':memory:');
  const dbRt = openAccountDatabase(':memory:');
  try {
    dbSql.exec('PRAGMA foreign_keys = ON;');
    dbSql.exec(sql);
    createAccountStore(dbRt);
    ensurePlanetConquestSchema(dbRt);
    ensureStoryProgressionSchema(dbRt);

    const nowIso = '2026-12-31T10:00:00.000Z';
    for (const db of [dbSql, dbRt]) {
      db.prepare(`
        INSERT OR IGNORE INTO accounts (id, username, username_norm, display_name, password_hash, created_at, updated_at)
        VALUES ('acc_schema_1', 'SchemaOne', 'schemaone', 'SchemaOne', 'hash', ?, ?)
      `).run(nowIso, nowIso);
    }

    // CHECK constraints em player_planet_conquests (database_schema.sql E runtime ensurePlanetConquestSchema)
    for (const [label, db] of [['database_schema.sql', dbSql], ['ensurePlanetConquestSchema', dbRt]]) {
      const insertRow = (stage, colonyLevel, siegeActive, siegeStrength, upgradingTargetLevel = null) => db.prepare(`
        INSERT INTO player_planet_conquests (
          account_id, planet_id, stage, colony_level, siege_active, siege_strength, upgrading_target_level, updated_at
        )
        VALUES ('acc_schema_1', 'planet_test', ?, ?, ?, ?, ?, ?)
      `).run(stage, colonyLevel, siegeActive, siegeStrength, upgradingTargetLevel, nowIso);

      assert.throws(() => insertRow(6, 1, 0, 0), /CHECK/i, `${label}: stage=6`);
      assert.throws(() => insertRow(-1, 1, 0, 0), /CHECK/i, `${label}: stage=-1`);
      assert.throws(() => insertRow(0, 0, 0, 0), /CHECK/i, `${label}: colony_level=0`);
      assert.throws(() => insertRow(0, 6, 0, 0), /CHECK/i, `${label}: colony_level=6`);
      assert.throws(() => insertRow(0, 1, 2, 0), /CHECK/i, `${label}: siege_active=2`);
      assert.throws(() => insertRow(0, 1, 0, 6), /CHECK/i, `${label}: siege_strength=6`);
      assert.throws(() => insertRow(0, 1, 0, -1), /CHECK/i, `${label}: siege_strength=-1`);
      assert.throws(() => insertRow(0, 1, 0, 0, 0), /CHECK/i, `${label}: upgrading_target_level=0`);
      assert.throws(() => insertRow(0, 1, 0, 0, 1), /CHECK/i, `${label}: upgrading_target_level=1`);
      assert.throws(() => insertRow(0, 1, 0, 0, 6), /CHECK/i, `${label}: upgrading_target_level=6`);
      // stage=2 (legado), upgrading_target_level=NULL/2/5 e limites válidos são aceitos
      insertRow(2, 5, 1, 5, 5);
    }

    // Paridade literal 1:1 das 5 cláusulas CHECK em sqlite_master
    const extractChecks = (db) => {
      const row = db.prepare("SELECT sql FROM sqlite_master WHERE type = 'table' AND name = 'player_planet_conquests'").get();
      assert.ok(row?.sql, 'DDL de player_planet_conquests ausente');
      const matches = row.sql.match(/CHECK\s*\((?:[^()]|\([^()]*\))*\)/gi) || [];
      return matches
        .map((s) => s.replace(/\s+/g, ' ').replace(/\(\s+/g, '(').replace(/\s+\)/g, ')').trim().toUpperCase())
        .sort();
    };
    const sqlChecks = extractChecks(dbSql);
    const rtChecks = extractChecks(dbRt);
    assert.deepEqual(sqlChecks, [
      'CHECK (COLONY_LEVEL BETWEEN 1 AND 5)',
      'CHECK (SIEGE_ACTIVE IN (0, 1))',
      'CHECK (SIEGE_STRENGTH BETWEEN 0 AND 5)',
      'CHECK (STAGE BETWEEN 0 AND 5)',
      'CHECK (UPGRADING_TARGET_LEVEL IS NULL OR UPGRADING_TARGET_LEVEL BETWEEN 2 AND 5)',
    ]);
    assert.deepEqual(rtChecks, sqlChecks, 'Cláusulas CHECK divergentes entre runtime e database_schema.sql');

    // conquest_wallet_ledger CHECK >= 0 & FK CASCADE
    for (const [label, db] of [['database_schema.sql', dbSql], ['ensurePlanetConquestSchema', dbRt]]) {
      db.prepare(`
        INSERT OR IGNORE INTO accounts (id, username, username_norm, display_name, password_hash, created_at, updated_at)
        VALUES ('acc_ledger_chk', 'LedgerChk', 'ledgerchk', 'LedgerChk', 'hash', ?, ?)
      `).run(nowIso, nowIso);
      assert.throws(() => db.prepare(`
        INSERT INTO conquest_wallet_ledger (account_id, sovereigns, metals, minerals, organic, updated_at_iso)
        VALUES ('acc_ledger_chk', -1, 0, 0, 0, ?)
      `).run(nowIso), /CHECK/i, `${label}: sovereigns=-1`);
      assert.throws(() => db.prepare(`
        INSERT INTO conquest_wallet_ledger (account_id, sovereigns, metals, minerals, organic, updated_at_iso)
        VALUES ('acc_ledger_chk', 0, -1, 0, 0, ?)
      `).run(nowIso), /CHECK/i, `${label}: metals=-1`);
      assert.throws(() => db.prepare(`
        INSERT INTO conquest_wallet_ledger (account_id, sovereigns, metals, minerals, organic, updated_at_iso)
        VALUES ('acc_ledger_chk', 0, 0, -1, 0, ?)
      `).run(nowIso), /CHECK/i, `${label}: minerals=-1`);
      assert.throws(() => db.prepare(`
        INSERT INTO conquest_wallet_ledger (account_id, sovereigns, metals, minerals, organic, updated_at_iso)
        VALUES ('acc_ledger_chk', 0, 0, 0, -1, ?)
      `).run(nowIso), /CHECK/i, `${label}: organic=-1`);
    }
    dbSql.prepare(`
      INSERT INTO conquest_wallet_ledger (account_id, sovereigns, metals, minerals, organic, updated_at_iso)
      VALUES ('acc_schema_1', 100, 10, 10, 5, ?)
    `).run(nowIso);
    dbSql.prepare(`
      INSERT INTO conquest_idempotency_keys (account_id, idempotency_key, route, status_code, response_json, created_at_ms)
      VALUES ('acc_schema_1', 'k1', '/api/conquest/upgrade-colony', 200, '{"ok":true}', 1000)
    `).run();
    dbSql.prepare('DELETE FROM accounts WHERE id = ?').run('acc_schema_1');
    assert.equal(dbSql.prepare('SELECT COUNT(*) AS c FROM conquest_wallet_ledger').get().c, 0);
    assert.equal(dbSql.prepare('SELECT COUNT(*) AS c FROM conquest_idempotency_keys').get().c, 0);

    // Paridade exata de colunas entre database_schema.sql e runtime (5 tabelas de conquista + 10 de história)
    const conquestTables = [
      'player_planet_conquests',
      'conquest_battle_sessions',
      'conquest_defeat_cooldowns',
      'conquest_wallet_ledger',
      'conquest_idempotency_keys',
    ];
    for (const tbl of conquestTables) {
      const cSql = dbSql.prepare(`PRAGMA table_info(${tbl})`).all().map((r) => r.name);
      const cRt = dbRt.prepare(`PRAGMA table_info(${tbl})`).all().map((r) => r.name);
      assert.deepEqual(cRt, cSql, `Colunas divergentes em ${tbl}`);
    }

    const ledgerFksRt = dbRt.prepare("PRAGMA foreign_key_list('conquest_wallet_ledger')").all();
    assert.ok(ledgerFksRt.some((fk) => fk.table === 'accounts' && fk.from === 'account_id' && fk.to === 'id' && fk.on_delete === 'CASCADE'));

    const storyTables = [
      'account_story_progress',
      'account_anchor_fates',
      'account_quest_progress',
      'account_daily_missions',
      'account_daily_chest_claims',
      'account_cosmic_acts',
      'account_phase_progress',
      'account_crew_scenes',
      'account_habitat_discoveries',
      'account_lore_shrines',
    ];
    assert.equal(storyTables.length, 10);
    for (const tbl of storyTables) {
      const cSql = dbSql.prepare(`PRAGMA table_info(${tbl})`).all().map((r) => r.name);
      const cRt = dbRt.prepare(`PRAGMA table_info(${tbl})`).all().map((r) => r.name);
      assert.deepEqual(cRt, cSql, `Colunas divergentes em ${tbl}`);
      const fksRt = dbRt.prepare(`PRAGMA foreign_key_list(${tbl})`).all();
      assert.ok(
        fksRt.some((fk) => fk.table === 'accounts' && fk.from === 'account_id' && fk.to === 'id' && fk.on_delete === 'CASCADE'),
        `FK CASCADE ausente em runtime ${tbl}`,
      );
    }
  } finally {
    dbSql.close();
    dbRt.close();
  }
});

test('Wave 5: computeCycleYield Nv.1-5 + clamp, cosmos_planet_18 Glacial e requiredMinLevel dos 5 secretos RTS', async () => {
  const terra = getConquestPlanetDef('planet_terra_verde');
  const talassa = getConquestPlanetDef('cosmos_planet_18');
  const duna = getConquestPlanetDef('planet_duna');
  const fallbackEmpty = { planetId: 'planet_empty_test', rarity: 'Common', availableResources: [] };

  assert.equal(talassa.biome, 'Glacial');
  assert.equal(talassa.isSecret, true);
  assert.equal(talassa.supportsRts, true);
  assert.equal(talassa.requiredMinLevel, 48);

  for (let lv = 1; lv <= MAX_COLONY_LEVEL; lv++) {
    assert.deepEqual(
      computeCycleYield(terra, lv),
      { sovereigns: 55 * lv, metals: 2 * lv, minerals: 2 * lv, organic: 4 * lv },
      `terra Nv.${lv}`,
    );
    assert.deepEqual(
      computeCycleYield(talassa, lv),
      { sovereigns: 75 * lv, metals: 0, minerals: 5 * lv, organic: 5 * lv },
      `cosmos_planet_18 Nv.${lv}`,
    );
    assert.deepEqual(
      computeCycleYield(duna, lv),
      { sovereigns: 95 * lv, metals: 6 * lv, minerals: 6 * lv, organic: 6 * lv },
      `duna Nv.${lv}`,
    );
    assert.deepEqual(
      computeCycleYield(fallbackEmpty, lv),
      { sovereigns: 55 * lv, metals: 0, minerals: 0, organic: 3 * lv },
      `fallback Nv.${lv}`,
    );
  }
  assert.deepEqual(computeCycleYield(terra, 0), computeCycleYield(terra, 1));
  assert.deepEqual(computeCycleYield(terra, 99), computeCycleYield(terra, 5));

  const srv = await startConquestTestServer();
  try {
    const p = await registerPlayer(srv.baseUrl, 'SecretLevels', 'secretlvls@planetdiscover.test');
    const secretRts = [
      ['cosmos_planet_14', 45],
      ['cosmos_planet_18', 48],
      ['cosmos_planet_17', 68],
      ['cosmos_planet_19', 72],
      ['cosmos_planet_25', 88],
    ];

    for (const [planetId, minLv] of secretRts) {
      const def = getConquestPlanetDef(planetId);
      assert.equal(def.requiredMinLevel, minLv, `${planetId} requiredMinLevel`);
      assert.equal(def.isSecret, true);
      assert.equal(def.supportsRts, true);

      for (const route of ['/api/conquest/clear-orbit', '/api/conquest/start-battle', '/api/conquest/found-colony']) {
        const blocked = await reqJson(srv.baseUrl, 'POST', route, p.token, {
          planetId,
          heroLevel: minLv - 1,
        });
        assert.equal(blocked.status, 403, `${planetId} ${route} abaixo do nível`);
        assert.equal(blocked.body.code, 'level_required');
        assert.equal(blocked.body.requiredMinLevel, minLv);
      }

      const fnd = await conquerPlanet(srv, p.token, planetId, { heroLevel: minLv, clearOrbitFirst: false });
      assert.equal(fnd.planetId, planetId);
      assert.equal(fnd.colonyLevel, 1);
    }

    const st = await reqJson(srv.baseUrl, 'GET', '/api/conquest/state', p.token);
    assert.equal(st.status, 200);
    const talassaRec = st.body.state.records.find((r) => r.planetId === 'cosmos_planet_18');
    assert.ok(talassaRec);
    assert.equal(talassaRec.biome, 'Glacial');
    assert.equal(talassaRec.isSecret, true);
    assert.equal(talassaRec.supportsRts, true);
    assert.equal(talassaRec.requiredMinLevel, 48);

    const resetAll = await reqJson(srv.baseUrl, 'POST', '/api/conquest/reset', p.token, {});
    assert.equal(resetAll.status, 200);
    assert.equal(resetAll.body.ok, true);
    assert.equal(resetAll.body.reset, true);
    assert.equal(resetAll.body.clearedRecords, 5);
  } finally {
    await srv.close();
  }
});

test('Wave 5: found-colony flags forjadas, repeat-win pré-colônia 0.20x sem teto, cap 10 nonces ignorando usados e corrida 5-way report-battle', async () => {
  const srv = await startConquestTestServer();
  try {
    const p = await registerPlayer(srv.baseUrl, 'Wave5Concurrency', 'w5conc@planetdiscover.test');

    // Flags parciais/forjadas no DB nunca liberam found-colony sem orbit_cleared=1 E ground_battle_won=1
    assert.equal((await reqJson(srv.baseUrl, 'POST', '/api/conquest/clear-orbit', p.token, {
      planetId: 'planet_terra_verde',
      heroLevel: 1,
    })).status, 200);
    srv.db.prepare(
      'UPDATE player_planet_conquests SET stage = ?, orbit_cleared = 1, ground_battle_won = 0 WHERE account_id = ? AND planet_id = ?',
    ).run(CONQUEST_STAGE.ReadyForMothershipLanding, p.accountId, 'planet_terra_verde');
    const missingGround = await reqJson(srv.baseUrl, 'POST', '/api/conquest/found-colony', p.token, {
      planetId: 'planet_terra_verde',
    });
    assert.equal(missingGround.status, 409);
    assert.equal(missingGround.body.code, 'conquest_not_ready');

    srv.db.prepare(
      'UPDATE player_planet_conquests SET stage = ?, orbit_cleared = 0, ground_battle_won = 1 WHERE account_id = ? AND planet_id = ?',
    ).run(CONQUEST_STAGE.ReadyForMothershipLanding, p.accountId, 'planet_terra_verde');
    const missingOrbit = await reqJson(srv.baseUrl, 'POST', '/api/conquest/found-colony', p.token, {
      planetId: 'planet_terra_verde',
    });
    assert.equal(missingOrbit.status, 409);
    assert.equal(missingOrbit.body.code, 'conquest_not_ready');

    // Mesmo com row forjada em planet_secret_aether (supportsRts=false), found-colony continua bloqueado (422)
    srv.db.prepare(`
      INSERT INTO player_planet_conquests (account_id, planet_id, stage, orbit_cleared, ground_battle_won, updated_at)
      VALUES (?, 'planet_secret_aether', ?, 1, 1, ?)
    `).run(p.accountId, CONQUEST_STAGE.ReadyForMothershipLanding, new Date(srv.getNowMs()).toISOString());
    const forgedAether = await reqJson(srv.baseUrl, 'POST', '/api/conquest/found-colony', p.token, {
      planetId: 'planet_secret_aether',
      heroLevel: 99,
    });
    assert.equal(forgedAether.status, 422);
    assert.equal(forgedAether.body.code, 'rts_not_supported');

    // Restaura estado limpo de Terra Verde e valida repeat-win pré-colônia 0.20x SEM bater no teto
    srv.db.prepare(
      'UPDATE player_planet_conquests SET stage = ?, orbit_cleared = 1, ground_battle_won = 0, ground_battles_won_count = 0 WHERE account_id = ? AND planet_id = ?',
    ).run(CONQUEST_STAGE.ReadyForMothershipLanding, p.accountId, 'planet_terra_verde');

    const sb1 = await startBattleNonce(srv.baseUrl, p.token, 'planet_terra_verde', 1);
    srv.advanceSeconds(30);
    const win1 = await reqJson(srv.baseUrl, 'POST', '/api/conquest/report-battle', p.token, {
      planetId: 'planet_terra_verde',
      won: true,
      heroLevel: 1,
      battleId: sb1.battleId,
    });
    assert.equal(win1.status, 200);
    assert.equal(win1.body.repeatVictory, false);

    const sb2 = await startBattleNonce(srv.baseUrl, p.token, 'planet_terra_verde', 1);
    srv.advanceSeconds(30);
    const win2 = await reqJson(srv.baseUrl, 'POST', '/api/conquest/report-battle', p.token, {
      planetId: 'planet_terra_verde',
      won: true,
      heroLevel: 1,
      battleId: sb2.battleId,
      creepsKilled: 0,
      relaysCaptured: 0,
      generalsDefeated: 0,
      troopsTrained: 0,
    });
    assert.equal(win2.status, 200);
    assert.equal(win2.body.alreadyConquered, false);
    assert.equal(win2.body.repeatVictory, true);
    assert.equal(win2.body.record.stage, CONQUEST_STAGE.ReadyForMothershipLanding);
    assert.equal(win2.body.record.groundBattlesWonCount, 2);
    // full = {300, 16, 13, 10, 55} -> Math.round(full * 0.20) = {60, 3, 3, 2, 11}
    assert.deepEqual(win2.body.rewards, {
      sovereigns: 60,
      metals: 3,
      minerals: 3,
      organic: 2,
      crystalDust: 11,
    });

    // Funda colônia, evolui para Nv.2, ativa cerco e testa cap=10 de nonces não-usados (usados não contam no cap)
    assert.equal((await reqJson(srv.baseUrl, 'POST', '/api/conquest/found-colony', p.token, {
      planetId: 'planet_terra_verde',
    })).status, 200);
    assert.equal((await reqJson(srv.baseUrl, 'POST', '/api/conquest/upgrade-colony', p.token, {
      planetId: 'planet_terra_verde',
      wallet: { sovereigns: 5000, metals: 500, minerals: 500 },
    })).status, 200);
    srv.advanceSeconds(getColonyUpgradeDurationSeconds(2));
    assert.equal(srv.conquestStore.triggerSiege(p.accountId, 'planet_terra_verde', 2, 600).status, 200);

    const groundNonces = [];
    for (let i = 0; i < 5; i++) {
      groundNonces.push(await startBattleNonce(srv.baseUrl, p.token, 'planet_terra_verde', 1));
      srv.advanceSeconds(1);
    }
    for (let i = 0; i < 5; i++) {
      await startSiegeNonce(srv.baseUrl, p.token, 'planet_terra_verde');
      srv.advanceSeconds(1);
    }
    assert.equal(srv.db.prepare('SELECT COUNT(*) AS c FROM conquest_battle_sessions WHERE account_id = ? AND used = 0').get(p.accountId).c, MAX_PENDING_BATTLES_PER_ACCOUNT);
    assert.equal(srv.db.prepare('SELECT COUNT(*) AS c FROM conquest_battle_sessions WHERE account_id = ? AND used = 1').get(p.accountId).c, 2);

    const extraGround = await startBattleNonce(srv.baseUrl, p.token, 'planet_terra_verde', 1);
    groundNonces.push(extraGround);
    assert.equal(srv.db.prepare('SELECT COUNT(*) AS c FROM conquest_battle_sessions WHERE account_id = ? AND used = 0').get(p.accountId).c, MAX_PENDING_BATTLES_PER_ACCOUNT);
    assert.equal(srv.db.prepare('SELECT COUNT(*) AS c FROM conquest_battle_sessions WHERE account_id = ? AND used = 1').get(p.accountId).c, 2);
    assert.equal(srv.db.prepare('SELECT 1 FROM conquest_battle_sessions WHERE battle_id = ?').get(groundNonces[0].battleId), undefined);

    // Corrida 5-way concorrente no mesmo nonce válido: exatamente 1 vence e incrementa contadores em 1
    const before = srv.db.prepare(
      'SELECT ground_battles_won_count, total_battles_fought FROM player_planet_conquests WHERE account_id = ? AND planet_id = ?',
    ).get(p.accountId, 'planet_terra_verde');
    srv.advanceSeconds(10);
    const race = await Promise.all(
      Array.from({ length: 5 }, () => reqJson(srv.baseUrl, 'POST', '/api/conquest/report-battle', p.token, {
        planetId: 'planet_terra_verde',
        won: true,
        heroLevel: 1,
        battleId: extraGround.battleId,
      })),
    );
    const winners = race.filter((r) => r.status === 200);
    const conflicts = race.filter((r) => r.status === 409 && r.body.code === 'battle_already_reported');
    assert.equal(winners.length, 1);
    assert.equal(conflicts.length, 4);
    const after = srv.db.prepare(
      'SELECT ground_battles_won_count, total_battles_fought FROM player_planet_conquests WHERE account_id = ? AND planet_id = ?',
    ).get(p.accountId, 'planet_terra_verde');
    assert.equal(after.ground_battles_won_count, before.ground_battles_won_count + 1);
    assert.equal(after.total_battles_fought, before.total_battles_fought + 1);
  } finally {
    await srv.close();
  }
});

test('Wave 5: não-retroatividade do cerco (4 recursos, parcial, 0 pré-ciclos e cap 12), exploits de tipo, cooldown 1800s exato e collect-tributes multi-colônia com trim', async () => {
  const srv = await startConquestTestServer();
  const internalHdr = { 'x-internal-key': TEST_INTERNAL_KEY };
  try {
    const p = await registerPlayer(srv.baseUrl, 'Wave5SiegeExploits', 'w5siege@planetdiscover.test');
    const terraDef = getConquestPlanetDef('planet_terra_verde');
    const oceaniaDef = getConquestPlanetDef('planet_oceania');

    // Exploits stringified/booleanos de won em report-battle
    assert.equal((await reqJson(srv.baseUrl, 'POST', '/api/conquest/clear-orbit', p.token, {
      planetId: 'planet_terra_verde',
      heroLevel: 1,
    })).status, 200);
    for (const badWon of ['false', '0', '1', 'true', 'TRUE', 'yes', 1, 2, {}, []]) {
      const sb = await startBattleNonce(srv.baseUrl, p.token, 'planet_terra_verde', 1);
      srv.advanceSeconds(MIN_DEFEAT_REWARD_SECONDS);
      const rep = await reqJson(srv.baseUrl, 'POST', '/api/conquest/report-battle', p.token, {
        planetId: 'planet_terra_verde',
        won: badWon,
        heroLevel: 1,
        battleId: sb.battleId,
      });
      assert.equal(rep.status, 200, `report-battle won=${JSON.stringify(badWon)}`);
      assert.equal(rep.body.won, false);
      assert.equal(rep.body.groundBattleWon, false);
      srv.advanceSeconds(DEFEAT_REWARD_COOLDOWN_MS / 1000 + 1);
    }

    await conquerPlanet(srv, p.token, 'planet_terra_verde', { heroLevel: 1, clearOrbitFirst: false });

    // Wallets booleanos/não-numéricos rejeitados com 400 invalid_wallet (HTTP + store direto com NaN/Infinity)
    for (const badWallet of [
      { sovereigns: true, metals: 100, minerals: 100 },
      { sovereigns: 1000, metals: false, minerals: 100 },
      { sovereigns: '1000', metals: 100, minerals: 100 },
      { sovereigns: null, metals: 100, minerals: 100 },
      { sovereigns: 1000, metals: 100, minerals: 100, organic: true },
      { sovereigns: 1000, metals: 100, minerals: 100, organic: '0' },
      true,
      5000,
    ]) {
      const r = await reqJson(srv.baseUrl, 'POST', '/api/conquest/upgrade-colony', p.token, {
        planetId: 'planet_terra_verde',
        wallet: badWallet,
      });
      assert.equal(r.status, 400, `wallet=${JSON.stringify(badWallet)}`);
      assert.equal(r.body.code, 'invalid_wallet');
    }
    for (const badDirect of [
      { sovereigns: NaN, metals: 100, minerals: 100 },
      { sovereigns: 1000, metals: Infinity, minerals: 100 },
    ]) {
      const r = srv.conquestStore.upgradeColony(p.accountId, {
        planetId: 'planet_terra_verde',
        wallet: badDirect,
      });
      assert.equal(r.status, 400);
      assert.equal(r.body.code, 'invalid_wallet');
    }

    // Upgrade Nv.2 (30s) + alinha relógio em 60s para fronteira parcial exata (2m30s pré + 1m30s sob cerco = 2*1.0x + 2*0.5x nos 4 recursos)
    assert.equal((await reqJson(srv.baseUrl, 'POST', '/api/conquest/upgrade-colony', p.token, {
      planetId: 'planet_terra_verde',
      wallet: { sovereigns: 5000, metals: 500, minerals: 500 },
    })).status, 200);
    srv.advanceSeconds(60);
    assert.equal((await reqJson(srv.baseUrl, 'POST', '/api/conquest/collect-tributes', p.token, {
      planetId: 'planet_terra_verde',
    })).status, 200);

    const gMult1 = 1.04;
    const lv2 = computeCycleYield(terraDef, 2);
    const full2 = {
      sovereigns: roundHalfToEven(lv2.sovereigns * gMult1),
      metals: roundHalfToEven(lv2.metals * gMult1),
      minerals: roundHalfToEven(lv2.minerals * gMult1),
      organic: roundHalfToEven(lv2.organic * gMult1),
    };
    const siege2 = {
      sovereigns: Math.max(1, roundHalfToEven(lv2.sovereigns * gMult1 * SIEGE_TRIBUTE_MULTIPLIER)),
      metals: Math.max(1, roundHalfToEven(lv2.metals * gMult1 * SIEGE_TRIBUTE_MULTIPLIER)),
      minerals: Math.max(1, roundHalfToEven(lv2.minerals * gMult1 * SIEGE_TRIBUTE_MULTIPLIER)),
      organic: Math.max(1, roundHalfToEven(lv2.organic * gMult1 * SIEGE_TRIBUTE_MULTIPLIER)),
    };
    const expectedAB = {
      sovereigns: 2 * full2.sovereigns + 2 * siege2.sovereigns,
      metals: 2 * full2.metals + 2 * siege2.metals,
      minerals: 2 * full2.minerals + 2 * siege2.minerals,
      organic: 2 * full2.organic + 2 * siege2.organic,
    };

    srv.advanceSeconds(150);
    assert.equal((await reqJson(srv.baseUrl, 'POST', '/api/conquest/trigger-siege', null, {
      accountId: p.accountId,
      planetId: 'planet_terra_verde',
      strength: 2,
      durationSeconds: 600,
    }, internalHdr)).status, 200);
    srv.advanceSeconds(90);

    const stPreview = await reqJson(srv.baseUrl, 'GET', '/api/conquest/state', p.token);
    const recPreview = stPreview.body.state.records.find((r) => r.planetId === 'planet_terra_verde');
    assert.deepEqual({
      sovereigns: recPreview.accumulatedSovereigns,
      metals: recPreview.accumulatedMetals,
      minerals: recPreview.accumulatedMinerals,
      organic: recPreview.accumulatedOrganic,
    }, expectedAB);

    const up3 = await reqJson(srv.baseUrl, 'POST', '/api/conquest/upgrade-colony', p.token, {
      planetId: 'planet_terra_verde',
      wallet: { sovereigns: 5000, metals: 500, minerals: 500 },
    });
    assert.equal(up3.status, 200);
    assert.equal(up3.body.colonyLevel, 2);
    assert.equal(up3.body.upgrading, true);
    assert.equal(up3.body.upgradingTargetLevel, 3);
    assert.deepEqual({
      sovereigns: up3.body.record.accumulatedSovereigns,
      metals: up3.body.record.accumulatedMetals,
      minerals: up3.body.record.accumulatedMinerals,
      organic: up3.body.record.accumulatedOrganic,
    }, expectedAB);

    const colAB = await reqJson(srv.baseUrl, 'POST', '/api/conquest/collect-tributes', p.token, { planetId: 'planet_terra_verde' });
    assert.equal(colAB.status, 200);
    assert.deepEqual({
      sovereigns: colAB.body.collected.sovereigns,
      metals: colAB.body.collected.metals,
      minerals: colAB.body.collected.minerals,
      organic: colAB.body.collected.organic,
    }, expectedAB);
    const colABReplay = await reqJson(srv.baseUrl, 'POST', '/api/conquest/collect-tributes', p.token, { planetId: 'planet_terra_verde' });
    assert.equal(colABReplay.body.collected.sovereigns, 0);

    // Conclui timer Nv.3 (60s): liquida o ciclo de transição no nível antigo (Nv.2) e promove para Nv.3
    srv.advanceSeconds(getColonyUpgradeDurationSeconds(3));
    const colTrans = await reqJson(srv.baseUrl, 'POST', '/api/conquest/collect-tributes', p.token, { planetId: 'planet_terra_verde' });
    assert.equal(colTrans.status, 200);
    assert.equal(colTrans.body.collected.sovereigns, siege2.sovereigns);
    assert.equal(colTrans.body.state.records.find((r) => r.planetId === 'planet_terra_verde').colonyLevel, 3);

    // 0 pré-ciclos (inteiramente durante o cerco ativo em Nv.3 -> 2*0.5x em todos os 4 recursos)
    const lv3 = computeCycleYield(terraDef, 3);
    const full3 = {
      sovereigns: roundHalfToEven(lv3.sovereigns * gMult1),
      metals: roundHalfToEven(lv3.metals * gMult1),
      minerals: roundHalfToEven(lv3.minerals * gMult1),
      organic: roundHalfToEven(lv3.organic * gMult1),
    };
    const siege3 = {
      sovereigns: Math.max(1, roundHalfToEven(lv3.sovereigns * gMult1 * SIEGE_TRIBUTE_MULTIPLIER)),
      metals: Math.max(1, roundHalfToEven(lv3.metals * gMult1 * SIEGE_TRIBUTE_MULTIPLIER)),
      minerals: Math.max(1, roundHalfToEven(lv3.minerals * gMult1 * SIEGE_TRIBUTE_MULTIPLIER)),
      organic: Math.max(1, roundHalfToEven(lv3.organic * gMult1 * SIEGE_TRIBUTE_MULTIPLIER)),
    };
    srv.advanceSeconds(120);
    const colPureSiege = await reqJson(srv.baseUrl, 'POST', '/api/conquest/collect-tributes', p.token, { planetId: 'planet_terra_verde' });
    assert.equal(colPureSiege.status, 200);
    assert.deepEqual({
      sovereigns: colPureSiege.body.collected.sovereigns,
      metals: colPureSiege.body.collected.metals,
      minerals: colPureSiege.body.collected.minerals,
      organic: colPureSiege.body.collected.organic,
    }, {
      sovereigns: 2 * siege3.sovereigns,
      metals: 2 * siege3.metals,
      minerals: 2 * siege3.minerals,
      organic: 2 * siege3.organic,
    });

    // Fronteira exata do cooldown unificado de 1800s (1_800_000ms) + cap 12 pré-ciclos protegidos do 0.5x
    const sSiege = await startSiegeNonce(srv.baseUrl, p.token, 'planet_terra_verde');
    srv.advanceSeconds(20);
    assert.equal((await reqJson(srv.baseUrl, 'POST', '/api/conquest/resolve-siege', p.token, {
      planetId: 'planet_terra_verde',
      won: true,
      battleId: sSiege.battleId,
    })).status, 200);

    const cdStart = await reqJson(srv.baseUrl, 'POST', '/api/conquest/trigger-siege', null, {
      accountId: p.accountId,
      planetId: 'planet_terra_verde',
      strength: 2,
    }, internalHdr);
    assert.equal(cdStart.status, 429);
    assert.equal(cdStart.body.code, 'siege_cooldown');
    assert.equal(cdStart.body.retryAfterSec, 1800);
    assert.equal(cdStart.headers.get('retry-after'), '1800');

    srv.advanceSeconds(1799);
    const cdAlmost = await reqJson(srv.baseUrl, 'POST', '/api/conquest/trigger-siege', null, {
      accountId: p.accountId,
      planetId: 'planet_terra_verde',
      strength: 2,
    }, internalHdr);
    assert.equal(cdAlmost.status, 429);
    assert.equal(cdAlmost.body.retryAfterSec, 1);
    assert.equal(cdAlmost.headers.get('retry-after'), '1');

    srv.advanceSeconds(1); // Exatos 1800s (1_800_000ms) desde resolve-siege
    const cdExactOk = await reqJson(srv.baseUrl, 'POST', '/api/conquest/trigger-siege', null, {
      accountId: p.accountId,
      planetId: 'planet_terra_verde',
      strength: 2,
      durationSeconds: 600,
    }, internalHdr);
    assert.equal(cdExactOk.status, 200);

    // Já existiam 30 ciclos pré-cerco (capped em 12); +3 ciclos sob cerco não aplicam 0.5x retroativamente
    srv.advanceSeconds(180);
    const colCappedFull = await reqJson(srv.baseUrl, 'POST', '/api/conquest/collect-tributes', p.token, { planetId: 'planet_terra_verde' });
    assert.equal(colCappedFull.status, 200);
    assert.deepEqual({
      sovereigns: colCappedFull.body.collected.sovereigns,
      metals: colCappedFull.body.collected.metals,
      minerals: colCappedFull.body.collected.minerals,
      organic: colCappedFull.body.collected.organic,
    }, {
      sovereigns: MAX_ACCUMULATED_CYCLES * full3.sovereigns,
      metals: MAX_ACCUMULATED_CYCLES * full3.metals,
      minerals: MAX_ACCUMULATED_CYCLES * full3.minerals,
      organic: MAX_ACCUMULATED_CYCLES * full3.organic,
    });

    // Multi-colônia (3 conquistadas: Terra Verde sob cerco, Oceania normal, Tálassa recém-fundada com 0 ciclos) + trim/whitespace
    await conquerPlanet(srv, p.token, 'planet_oceania', { heroLevel: oceaniaDef.requiredMinLevel });
    assert.equal((await reqJson(srv.baseUrl, 'POST', '/api/conquest/collect-tributes', p.token, { planetId: null })).status, 200);
    srv.advanceSeconds(120);
    await conquerPlanet(srv, p.token, 'cosmos_planet_18', { heroLevel: 48, clearOrbitFirst: false });

    for (const ws of ['   ', '\t\n  ', '']) {
      const badWs = await reqJson(srv.baseUrl, 'POST', '/api/conquest/collect-tributes', p.token, { planetId: ws });
      assert.equal(badWs.status, 400, `planetId=${JSON.stringify(ws)}`);
      assert.equal(badWs.body.code, 'invalid_planet_id');
    }

    const gMult3 = 1.12;
    const ocLv1 = computeCycleYield(oceaniaDef, 1);
    // Terra Verde: 30s (batalha Oceania) + 120s + 30s (batalha Tálassa) = 180s -> 3 ciclos sob cerco ativo
    // Oceania: 120s + 30s (batalha Tálassa) = 150s -> 2 ciclos normais; Tálassa: 0s -> 0 ciclos
    const expectedMix = {
      sovereigns: 3 * Math.max(1, roundHalfToEven(lv3.sovereigns * gMult3 * SIEGE_TRIBUTE_MULTIPLIER))
        + 2 * roundHalfToEven(ocLv1.sovereigns * gMult3),
      metals: 3 * Math.max(1, roundHalfToEven(lv3.metals * gMult3 * SIEGE_TRIBUTE_MULTIPLIER))
        + 2 * roundHalfToEven(ocLv1.metals * gMult3),
      minerals: 3 * Math.max(1, roundHalfToEven(lv3.minerals * gMult3 * SIEGE_TRIBUTE_MULTIPLIER))
        + 2 * roundHalfToEven(ocLv1.minerals * gMult3),
      organic: 3 * Math.max(1, roundHalfToEven(lv3.organic * gMult3 * SIEGE_TRIBUTE_MULTIPLIER))
        + 2 * roundHalfToEven(ocLv1.organic * gMult3),
    };

    const colMulti = await reqJson(srv.baseUrl, 'POST', '/api/conquest/collect-tributes', p.token, {});
    assert.equal(colMulti.status, 200);
    assert.equal(colMulti.body.collected.planetsCollected, 2);
    assert.deepEqual([...colMulti.body.collected.planetIds].sort(), ['planet_oceania', 'planet_terra_verde']);
    assert.deepEqual({
      sovereigns: colMulti.body.collected.sovereigns,
      metals: colMulti.body.collected.metals,
      minerals: colMulti.body.collected.minerals,
      organic: colMulti.body.collected.organic,
    }, expectedMix);

    // Single-colony com whitespace + uppercase é normalizado e não coleta as demais colônias
    srv.advanceSeconds(60);
    const colTrim = await reqJson(srv.baseUrl, 'POST', '/api/conquest/collect-tributes', p.token, {
      planetId: '  PLANET_OCEANIA  ',
    });
    assert.equal(colTrim.status, 200);
    assert.equal(colTrim.body.collected.planetsCollected, 1);
    assert.deepEqual(colTrim.body.collected.planetIds, ['planet_oceania']);
    const afterTrim = colTrim.body.state.records.find((r) => r.planetId === 'planet_terra_verde');
    const talassaTrim = colTrim.body.state.records.find((r) => r.planetId === 'cosmos_planet_18');
    assert.equal(afterTrim.pendingCycles, 1);
    assert.equal(talassaTrim.pendingCycles, 1);
  } finally {
    await srv.close();
  }
});

test('Wave 5: trigger-siege nega x-internal-key vazio quando internalKey não está configurada', async () => {
  const prevKeys = {
    PD_INTERNAL_API_KEY: process.env.PD_INTERNAL_API_KEY,
    PD_INTERNAL_KEY: process.env.PD_INTERNAL_KEY,
    INTERNAL_API_KEY: process.env.INTERNAL_API_KEY,
    PD_ENABLE_DEV_ROUTES: process.env.PD_ENABLE_DEV_ROUTES,
  };
  delete process.env.PD_INTERNAL_API_KEY;
  delete process.env.PD_INTERNAL_KEY;
  delete process.env.INTERNAL_API_KEY;
  delete process.env.PD_ENABLE_DEV_ROUTES;
  const srv = await startConquestTestServer({ internalKey: '' });
  try {
    const p = await registerPlayer(srv.baseUrl, 'NoKeyUser', 'nokey@planetdiscover.test');
    for (const hdr of [{}, { 'x-internal-key': '' }, { 'x-internal-key': 'x' }]) {
      const r = await reqJson(srv.baseUrl, 'POST', '/api/conquest/trigger-siege', p.token, {
        planetId: 'planet_terra_verde',
      }, hdr);
      assert.equal(r.status, 403);
      assert.equal(r.body.code, 'forbidden_internal_route');
    }
  } finally {
    for (const [k, v] of Object.entries(prevKeys)) {
      if (v === undefined) delete process.env[k];
      else process.env[k] = v;
    }
    await srv.close();
  }
});

test('Colony Upgrade Timers: schedule, 409 double-start, no instant bypass, auto-completion, cancel + 75% refund (no ledger & ledger) e settlement no nível antigo', async () => {
  // 1. Schedule determinístico espelhando C# Core + fórmula de reembolso 75% (Math.floor)
  assert.equal(COLONY_UPGRADE_CANCEL_REFUND_RATIO, 0.75);
  assert.deepEqual(COLONY_UPGRADE_DURATION_SECONDS, { 2: 30, 3: 60, 4: 120, 5: 180 });
  assert.equal(getColonyUpgradeDurationSeconds(2), 30);
  assert.equal(getColonyUpgradeDurationSeconds(3), 60);
  assert.equal(getColonyUpgradeDurationSeconds(4), 120);
  assert.equal(getColonyUpgradeDurationSeconds(5), 180);
  assert.equal(getColonyUpgradeDurationSeconds(1), 30);
  assert.equal(getColonyUpgradeDurationSeconds(99), 180);

  assert.deepEqual(computeColonyUpgradeRefund(computeColonyUpgradeCost(1)), {
    sovereigns: 285, // Math.floor(380 * 0.75)
    metals: 10,      // Math.floor(14 * 0.75 = 10.5)
    minerals: 7,     // Math.floor(10 * 0.75 = 7.5)
    organic: 0,
  });
  assert.deepEqual(computeColonyUpgradeRefund(computeColonyUpgradeCost(3)), {
    sovereigns: 855,
    metals: 31,      // Math.floor(42 * 0.75 = 31.5)
    minerals: 22,    // Math.floor(30 * 0.75 = 22.5)
    organic: 0,
  });

  const srv = await startConquestTestServer();
  try {
    // Bearer obrigatório em cancel-colony-upgrade
    assert.equal(
      (await reqJson(srv.baseUrl, 'POST', '/api/conquest/cancel-colony-upgrade', null, { planetId: 'planet_terra_verde' })).status,
      401,
    );

    const pNoLedger = await registerPlayer(srv.baseUrl, 'TimerNoLedger', 'timernoledger@planetdiscover.test');
    const pLedger = await registerPlayer(srv.baseUrl, 'TimerLedger', 'timerledger@planetdiscover.test');
    await conquerPlanet(srv, pNoLedger.token, 'planet_terra_verde', { heroLevel: 1 });
    await conquerPlanet(srv, pLedger.token, 'planet_terra_verde', { heroLevel: 1 });

    // 409 cancel-when-idle
    const idleCancel = await reqJson(srv.baseUrl, 'POST', '/api/conquest/cancel-colony-upgrade', pNoLedger.token, {
      planetId: 'planet_terra_verde',
    });
    assert.equal(idleCancel.status, 409);
    assert.equal(idleCancel.body.code, 'no_upgrade_in_progress');
    assert.notEqual(idleCancel.body.error, 'no_upgrade_in_progress');
    assert.ok(idleCancel.body.error.length > 10);
    assert.equal(idleCancel.body.record.colonyLevel, 1);
    assert.ok(idleCancel.body.state);

    // Client instant: true NÃO bypassa timer!
    const t0Ms = srv.getNowMs();
    const startUp = await reqJson(srv.baseUrl, 'POST', '/api/conquest/upgrade-colony', pNoLedger.token, {
      planetId: 'planet_terra_verde',
      wallet: { sovereigns: 5000, metals: 500, minerals: 500 },
      instant: true,
    });
    assert.equal(startUp.status, 200);
    assert.equal(startUp.body.ok, true);
    assert.equal(startUp.body.planetId, 'planet_terra_verde');
    assert.equal(startUp.body.colonyLevel, 1);
    assert.equal(startUp.body.upgrading, true);
    assert.equal(startUp.body.upgradingTargetLevel, 2);
    assert.equal(startUp.body.upgradeDurationSeconds, 30);
    assert.equal(startUp.body.upgradeStartedAtIso, new Date(t0Ms).toISOString());
    assert.equal(startUp.body.upgradeCompletesAtIso, new Date(t0Ms + 30_000).toISOString());
    assert.equal(startUp.body.newWallet, undefined);
    assert.equal(startUp.body.hasNextUpgradeCost, true);
    assert.deepEqual(startUp.body.nextUpgradeCost, computeColonyUpgradeCost(2));
    assert.equal(startUp.body.record.upgrading, true);
    assert.equal(startUp.body.record.upgradingTargetLevel, 2);
    assert.equal(startUp.body.record.upgradeTotalSeconds, 30);
    assert.equal(startUp.body.record.upgradeRemainingSeconds, 30);
    assert.equal(startUp.body.record.upgradeProgress01, 0);

    // 409 double-start enquanto ativo
    srv.advanceSeconds(12);
    const dupUp = await reqJson(srv.baseUrl, 'POST', '/api/conquest/upgrade-colony', pNoLedger.token, {
      planetId: 'planet_terra_verde',
      wallet: { sovereigns: 5000, metals: 500, minerals: 500 },
    });
    assert.equal(dupUp.status, 409);
    assert.equal(dupUp.body.code, 'upgrade_in_progress');
    assert.notEqual(dupUp.body.error, 'upgrade_in_progress');
    assert.ok(dupUp.body.error.length > 10);
    assert.equal(dupUp.body.record.upgrading, true);
    assert.equal(dupUp.body.record.upgradeRemainingSeconds, 18);
    assert.ok(Math.abs(dupUp.body.record.upgradeProgress01 - 0.4) < 1e-9);
    assert.ok(dupUp.body.state);

    // Cancel sem ledger: retorna refund 75%, NÃO cria linha no ledger e limpa as 3 colunas
    const cancelNoLedger = await reqJson(srv.baseUrl, 'POST', '/api/conquest/cancel-colony-upgrade', pNoLedger.token, {
      planetId: 'planet_terra_verde',
    });
    assert.equal(cancelNoLedger.status, 200);
    assert.equal(cancelNoLedger.body.ok, true);
    assert.equal(cancelNoLedger.body.canceledTargetLevel, 2);
    assert.deepEqual(cancelNoLedger.body.refund, { sovereigns: 285, metals: 10, minerals: 7, organic: 0 });
    assert.equal(cancelNoLedger.body.newWallet, undefined);
    assert.equal(cancelNoLedger.body.record.colonyLevel, 1);
    assert.equal(cancelNoLedger.body.record.upgrading, false);
    assert.equal(cancelNoLedger.body.record.upgradingTargetLevel, 0);
    assert.equal(cancelNoLedger.body.record.upgradeStartedAtIso, '');
    assert.equal(cancelNoLedger.body.record.upgradeCompletesAtIso, '');
    assert.equal(cancelNoLedger.body.record.upgradeTotalSeconds, 0);
    assert.equal(cancelNoLedger.body.record.upgradeRemainingSeconds, 0);
    assert.equal(cancelNoLedger.body.record.upgradeProgress01, 0);
    assert.equal(
      srv.db.prepare('SELECT COUNT(*) AS c FROM conquest_wallet_ledger WHERE account_id = ?').get(pNoLedger.accountId).c,
      0,
    );

    // Cancel com ledger: deduz custo no start e credita exatos 75% no cancel
    const iso = new Date(srv.getNowMs()).toISOString();
    srv.db.prepare(`
      INSERT INTO conquest_wallet_ledger (account_id, sovereigns, metals, minerals, organic, updated_at_iso)
      VALUES (?, 1000, 50, 40, 12, ?)
    `).run(pLedger.accountId, iso);

    const ledgerStart = await reqJson(srv.baseUrl, 'POST', '/api/conquest/upgrade-colony', pLedger.token, {
      planetId: 'planet_terra_verde',
    });
    assert.equal(ledgerStart.status, 200);
    assert.deepEqual(ledgerStart.body.newWallet, { sovereigns: 620, metals: 36, minerals: 30, organic: 12 });

    const ledgerCancel = await reqJson(srv.baseUrl, 'POST', '/api/conquest/cancel-colony-upgrade', pLedger.token, {
      planetId: 'planet_terra_verde',
    });
    assert.equal(ledgerCancel.status, 200);
    assert.deepEqual(ledgerCancel.body.refund, { sovereigns: 285, metals: 10, minerals: 7, organic: 0 });
    assert.deepEqual(ledgerCancel.body.newWallet, { sovereigns: 905, metals: 46, minerals: 37, organic: 12 });
    assert.deepEqual(
      { ...srv.db.prepare('SELECT sovereigns, metals, minerals, organic FROM conquest_wallet_ledger WHERE account_id = ?').get(pLedger.accountId) },
      { sovereigns: 905, metals: 46, minerals: 37, organic: 12 },
    );

    // Cancel no exato instante da conclusão -> conclui automaticamente e retorna 409 no_upgrade_in_progress (sem double-dip!)
    const restart = await reqJson(srv.baseUrl, 'POST', '/api/conquest/upgrade-colony', pLedger.token, {
      planetId: 'planet_terra_verde',
    });
    assert.equal(restart.status, 200);
    srv.advanceSeconds(30);
    const lateCancel = await reqJson(srv.baseUrl, 'POST', '/api/conquest/cancel-colony-upgrade', pLedger.token, {
      planetId: 'planet_terra_verde',
    });
    assert.equal(lateCancel.status, 409);
    assert.equal(lateCancel.body.code, 'no_upgrade_in_progress');
    assert.notEqual(lateCancel.body.error, 'no_upgrade_in_progress');
    assert.ok(lateCancel.body.error.length > 10);
    assert.equal(lateCancel.body.record.colonyLevel, 2);
    assert.equal(lateCancel.body.record.upgrading, false);
    // Ledger não recebeu reembolso indevido!
    assert.equal(
      srv.db.prepare('SELECT sovereigns FROM conquest_wallet_ledger WHERE account_id = ?').get(pLedger.accountId).sovereigns,
      525, // 905 - 380
    );

    // Liquidação de ciclos de produção no nível ANTIGO ao concluir upgrade pendente + novos ciclos no nível NOVO
    const terraDef = getConquestPlanetDef('planet_terra_verde');
    const gMult = 1.04;
    const baseMs = srv.getNowMs();
    srv.db.prepare(`
      UPDATE player_planet_conquests
      SET colony_level = 2,
          accumulated_sovereigns = 0,
          accumulated_metals = 0,
          accumulated_minerals = 0,
          accumulated_organic = 0,
          production_last_collected_ms = ?,
          upgrading_target_level = 3,
          upgrade_started_at_ms = ?,
          upgrade_completes_at_ms = ?
      WHERE account_id = ? AND planet_id = 'planet_terra_verde'
    `).run(baseMs, baseMs + 10_000, baseMs + 125_000, pNoLedger.accountId);

    // Avança 180s (2 ciclos até 125s no Nv.2 + 1 ciclo após 125s no Nv.3!)
    srv.advanceSeconds(180);
    const stSettled = await reqJson(srv.baseUrl, 'GET', '/api/conquest/state', pNoLedger.token);
    assert.equal(stSettled.status, 200);
    const recSettled = stSettled.body.state.records.find((r) => r.planetId === 'planet_terra_verde');
    const lv2Sov = roundHalfToEven(computeCycleYield(terraDef, 2).sovereigns * gMult);
    const lv3Sov = roundHalfToEven(computeCycleYield(terraDef, 3).sovereigns * gMult);
    assert.equal(recSettled.colonyLevel, 3);
    assert.equal(recSettled.upgrading, false);
    assert.equal(recSettled.accumulatedSovereigns, 2 * lv2Sov + 1 * lv3Sov);

    const rawAfterSettle = srv.db.prepare(`
      SELECT colony_level, accumulated_sovereigns, upgrading_target_level, upgrade_started_at_ms, upgrade_completes_at_ms
      FROM player_planet_conquests
      WHERE account_id = ? AND planet_id = 'planet_terra_verde'
    `).get(pNoLedger.accountId);
    assert.equal(rawAfterSettle.colony_level, 3);
    assert.equal(rawAfterSettle.accumulated_sovereigns, 2 * lv2Sov); // somente os 2 ciclos até completes_at_ms foram gravados no Nv.2
    assert.equal(rawAfterSettle.upgrading_target_level, null);
    assert.equal(rawAfterSettle.upgrade_started_at_ms, null);
    assert.equal(rawAfterSettle.upgrade_completes_at_ms, null);

    // resolveSiege quando cerco expira ANTES do upgrade concluir: preserva siegeExpired=true e promove upgrade!
    const now2 = srv.getNowMs();
    srv.db.prepare(`
      UPDATE player_planet_conquests
      SET colony_level = 3,
          siege_active = 1,
          siege_strength = 2,
          siege_started_at_iso = ?,
          siege_expires_at_iso = ?,
          upgrading_target_level = 4,
          upgrade_started_at_ms = ?,
          upgrade_completes_at_ms = ?,
          production_last_collected_ms = ?
      WHERE account_id = ? AND planet_id = 'planet_terra_verde'
    `).run(
      new Date(now2).toISOString(),
      new Date(now2 + 60_000).toISOString(),
      now2,
      now2 + 120_000,
      now2,
      pNoLedger.accountId,
    );
    srv.advanceSeconds(150);
    const resBoth = await reqJson(srv.baseUrl, 'POST', '/api/conquest/resolve-siege', pNoLedger.token, {
      planetId: 'planet_terra_verde',
      won: true,
    });
    assert.equal(resBoth.status, 200);
    assert.equal(resBoth.body.siegeExpired, true);
    assert.equal(resBoth.body.siegeCleared, false);
    assert.equal(resBoth.body.record.colonyLevel, 4);
    assert.equal(resBoth.body.record.upgrading, false);
    assert.equal(resBoth.body.record.siegeActive, false);

    // triggerSiege liquida upgrade pendente antes de validar colony_level >= 2
    const pTrigger = await registerPlayer(srv.baseUrl, 'TriggerAuto', 'trigauto@planetdiscover.test');
    await conquerPlanet(srv, pTrigger.token, 'planet_terra_verde', { heroLevel: 1 });
    assert.equal((await reqJson(srv.baseUrl, 'POST', '/api/conquest/upgrade-colony', pTrigger.token, {
      planetId: 'planet_terra_verde',
      wallet: { sovereigns: 5000, metals: 500, minerals: 500 },
    })).status, 200);
    assert.equal(srv.conquestStore.triggerSiege(pTrigger.accountId, 'planet_terra_verde', 1).status, 409);
    srv.advanceSeconds(30);
    const trgPromoted = srv.conquestStore.triggerSiege(pTrigger.accountId, 'planet_terra_verde', 1);
    assert.equal(trgPromoted.status, 200);
    assert.equal(trgPromoted.body.state.records.find((r) => r.planetId === 'planet_terra_verde').colonyLevel, 2);

    // Store direto também ignora instant: true salvo opção interna allowInstant
    const blockedInstant = srv.conquestStore.upgradeColony(pTrigger.accountId, {
      planetId: 'planet_terra_verde',
      wallet: { sovereigns: 5000, metals: 500, minerals: 500 },
      instant: true,
    });
    assert.equal(blockedInstant.status, 200);
    assert.equal(blockedInstant.body.colonyLevel, 2);
    assert.equal(blockedInstant.body.upgrading, true);
    assert.equal(blockedInstant.body.upgradingTargetLevel, 3);
  } finally {
    await srv.close();
  }
});

test('Colony Upgrade Timers migration: tabela legada sem as 3 novas colunas preserva linhas e é idempotente', () => {
  const db = openAccountDatabase(':memory:');
  try {
    createAccountStore(db);
    const nowIso = '2026-12-20T00:00:00.000Z';
    db.prepare(`
      INSERT INTO accounts (id, username, username_norm, display_name, password_hash, created_at, updated_at)
      VALUES ('acc_legacy', 'LegacyUser', 'legacyuser', 'LegacyUser', 'hash', ?, ?)
    `).run(nowIso, nowIso);

    // Cria tabela legada SEM upgrading_target_level, upgrade_started_at_ms e upgrade_completes_at_ms
    db.exec(`
      CREATE TABLE player_planet_conquests (
        account_id TEXT NOT NULL,
        planet_id TEXT NOT NULL,
        stage INTEGER NOT NULL DEFAULT 0 CHECK (stage BETWEEN 0 AND 5),
        orbit_cleared INTEGER NOT NULL DEFAULT 0,
        ground_battle_won INTEGER NOT NULL DEFAULT 0,
        ground_battles_won_count INTEGER NOT NULL DEFAULT 0,
        mothership_landed INTEGER NOT NULL DEFAULT 0,
        landing_tile_x INTEGER NOT NULL DEFAULT 9,
        landing_tile_z INTEGER NOT NULL DEFAULT -2,
        conquered_order INTEGER NOT NULL DEFAULT 0,
        conquered_timestamp_iso TEXT NOT NULL DEFAULT '',
        colony_level INTEGER NOT NULL DEFAULT 1 CHECK (colony_level BETWEEN 1 AND 5),
        production_last_collected_ms INTEGER NOT NULL DEFAULT 0,
        accumulated_sovereigns INTEGER NOT NULL DEFAULT 0,
        accumulated_metals INTEGER NOT NULL DEFAULT 0,
        accumulated_minerals INTEGER NOT NULL DEFAULT 0,
        accumulated_organic INTEGER NOT NULL DEFAULT 0,
        siege_active INTEGER NOT NULL DEFAULT 0 CHECK (siege_active IN (0, 1)),
        siege_strength INTEGER NOT NULL DEFAULT 0 CHECK (siege_strength BETWEEN 0 AND 5),
        siege_started_at_iso TEXT NOT NULL DEFAULT '',
        siege_expires_at_iso TEXT NOT NULL DEFAULT '',
        siege_last_resolved_at_iso TEXT NOT NULL DEFAULT '',
        total_battles_fought INTEGER NOT NULL DEFAULT 0,
        total_creeps_killed INTEGER NOT NULL DEFAULT 0,
        total_generals_defeated INTEGER NOT NULL DEFAULT 0,
        updated_at TEXT NOT NULL,
        PRIMARY KEY (account_id, planet_id),
        FOREIGN KEY (account_id) REFERENCES accounts(id) ON DELETE CASCADE
      );
    `);
    db.prepare(`
      INSERT INTO player_planet_conquests (account_id, planet_id, stage, colony_level, accumulated_sovereigns, updated_at)
      VALUES ('acc_legacy', 'planet_terra_verde', 4, 3, 777, ?)
    `).run(nowIso);

    // Executa migração duas vezes (idempotência)
    ensurePlanetConquestSchema(db);
    ensurePlanetConquestSchema(db);

    const cols = db.prepare("PRAGMA table_info('player_planet_conquests')").all().map((r) => r.name);
    assert.ok(cols.includes('upgrading_target_level'));
    assert.ok(cols.includes('upgrade_started_at_ms'));
    assert.ok(cols.includes('upgrade_completes_at_ms'));

    const row = db.prepare(
      "SELECT colony_level, accumulated_sovereigns, upgrading_target_level, upgrade_started_at_ms, upgrade_completes_at_ms FROM player_planet_conquests WHERE account_id = 'acc_legacy' AND planet_id = 'planet_terra_verde'",
    ).get();
    assert.deepEqual({ ...row }, {
      colony_level: 3,
      accumulated_sovereigns: 777,
      upgrading_target_level: null,
      upgrade_started_at_ms: null,
      upgrade_completes_at_ms: null,
    });

    // CHECK constraint ativa mesmo após ALTER TABLE ADD COLUMN
    assert.throws(() => db.prepare(`
      UPDATE player_planet_conquests SET upgrading_target_level = 1 WHERE account_id = 'acc_legacy'
    `).run(), /CHECK/i);
    assert.throws(() => db.prepare(`
      UPDATE player_planet_conquests SET upgrading_target_level = 6 WHERE account_id = 'acc_legacy'
    `).run(), /CHECK/i);
    db.prepare(`
      UPDATE player_planet_conquests SET upgrading_target_level = 4 WHERE account_id = 'acc_legacy'
    `).run();
    assert.equal(
      db.prepare("SELECT upgrading_target_level FROM player_planet_conquests WHERE account_id = 'acc_legacy'").get().upgrading_target_level,
      4,
    );
  } finally {
    db.close();
  }
});

test('Fix P0 #4 & P2 #28: loot determinístico em reportBattle e resolveSiege, draw/surrender e contadores suprimidos', async () => {
  const srv = await startConquestTestServer();
  try {
    const p = await registerPlayer(srv.baseUrl, 'LootHero', 'loothero@planetdiscover.test');
    assert.equal((await reqJson(srv.baseUrl, 'POST', '/api/conquest/clear-orbit', p.token, {
      planetId: 'planet_terra_verde',
      heroLevel: 1,
    })).status, 200);

    // 1. Draw em reportBattle: suprime recompensa, loot, cooldown e contadores de creeps/generais
    const sbDraw = await startBattleNonce(srv.baseUrl, p.token, 'planet_terra_verde', 1);
    srv.advanceSeconds(30);
    const drawRes = await reqJson(srv.baseUrl, 'POST', '/api/conquest/report-battle', p.token, {
      planetId: 'planet_terra_verde',
      won: true, // draw deve prevalecer sobre won=true
      draw: true,
      heroLevel: 1,
      battleId: sbDraw.battleId,
      creepsKilled: 20,
      generalsDefeated: 2,
      structuresDestroyed: 3,
      campsCleared: 2,
      losses: 5,
      damageDealt: 15000,
      peakSupply: 40,
      wavesDispatched: 4,
    });
    assert.equal(drawRes.status, 200);
    assert.equal(drawRes.body.won, false);
    assert.equal(drawRes.body.draw, true);
    assert.equal(drawRes.body.defeatRewardSuppressed, true);
    assert.equal(drawRes.body.suppressedReason, 'draw');
    assert.equal(drawRes.body.hasReward, false);
    assert.equal(drawRes.body.hasLoot, false);
    assert.equal(drawRes.body.rank, 'D');
    assert.equal(drawRes.body.rankScore, 0);
    assert.equal(drawRes.body.stars, 0);
    assert.equal(drawRes.body.xpAwarded, 0);
    assert.equal(drawRes.body.jpAwarded, 0);
    assert.deepEqual(drawRes.body.loot, []);
    assert.equal(drawRes.body.record.totalCreepsKilled, 0);
    assert.equal(drawRes.body.record.totalGeneralsDefeated, 0);
    assert.equal(
      srv.db.prepare('SELECT COUNT(*) AS c FROM conquest_defeat_cooldowns WHERE account_id = ?').get(p.accountId).c,
      0,
    );

    // 2. Surrendered em reportBattle: idem (não ativa cooldown nem soma contadores)
    const sbSurr = await startBattleNonce(srv.baseUrl, p.token, 'planet_terra_verde', 1);
    srv.advanceSeconds(30);
    const surrRes = await reqJson(srv.baseUrl, 'POST', '/api/conquest/report-battle', p.token, {
      planetId: 'planet_terra_verde',
      won: true,
      surrendered: true,
      heroLevel: 1,
      battleId: sbSurr.battleId,
      creepsKilled: 15,
      generalsDefeated: 1,
    });
    assert.equal(surrRes.status, 200);
    assert.equal(surrRes.body.won, false);
    assert.equal(surrRes.body.surrendered, true);
    assert.equal(surrRes.body.defeatRewardSuppressed, true);
    assert.equal(surrRes.body.suppressedReason, 'surrender');
    assert.equal(surrRes.body.hasLoot, false);
    assert.equal(surrRes.body.record.totalCreepsKilled, 0);
    assert.equal(surrRes.body.record.totalGeneralsDefeated, 0);
    assert.equal(
      srv.db.prepare('SELECT COUNT(*) AS c FROM conquest_defeat_cooldowns WHERE account_id = ?').get(p.accountId).c,
      0,
    );

    // 3. Derrota < 15s (too_fast) também não soma contadores
    const sbFastDef = await startBattleNonce(srv.baseUrl, p.token, 'planet_terra_verde', 1);
    srv.advanceSeconds(5);
    const fastDef = await reqJson(srv.baseUrl, 'POST', '/api/conquest/report-battle', p.token, {
      planetId: 'planet_terra_verde',
      won: false,
      heroLevel: 1,
      battleId: sbFastDef.battleId,
      creepsKilled: 9,
      generalsDefeated: 1,
    });
    assert.equal(fastDef.status, 200);
    assert.equal(fastDef.body.defeatRewardSuppressed, true);
    assert.equal(fastDef.body.suppressedReason, 'too_fast');
    assert.equal(fastDef.body.hasLoot, false);
    assert.equal(fastDef.body.record.totalCreepsKilled, 0);
    assert.equal(fastDef.body.record.totalGeneralsDefeated, 0);

    // 4. Derrota elegível (>= 15s) paga salvage loot e soma contadores
    const sbDef = await startBattleNonce(srv.baseUrl, p.token, 'planet_terra_verde', 1);
    srv.advanceSeconds(20);
    const defRes = await reqJson(srv.baseUrl, 'POST', '/api/conquest/report-battle', p.token, {
      planetId: 'planet_terra_verde',
      won: false,
      heroLevel: 1,
      battleId: sbDef.battleId,
      creepsKilled: 8,
      generalsDefeated: 0,
      losses: 10,
    });
    assert.equal(defRes.status, 200);
    assert.equal(defRes.body.defeatRewardSuppressed, false);
    assert.equal(defRes.body.hasLoot, true);
    assert.ok(defRes.body.xpAwarded > 0);
    assert.ok(defRes.body.jpAwarded > 0);
    assert.ok(Array.isArray(defRes.body.loot) && defRes.body.loot.length >= 1);
    assert.equal(defRes.body.record.totalCreepsKilled, 8);

    // 5. Primeira vitória com os 8 campos opcionais de telemetria
    const sbWin = await startBattleNonce(srv.baseUrl, p.token, 'planet_terra_verde', 1);
    srv.advanceSeconds(120);
    const winRes = await reqJson(srv.baseUrl, 'POST', '/api/conquest/report-battle', p.token, {
      planetId: 'planet_terra_verde',
      won: true,
      heroLevel: 1,
      battleId: sbWin.battleId,
      creepsKilled: 14,
      relaysCaptured: 3,
      generalsDefeated: 2,
      troopsTrained: 18,
      structuresDestroyed: 4,
      campsCleared: 2,
      losses: 2,
      damageDealt: 24500,
      peakSupply: 48,
      wavesDispatched: 5,
    });
    assert.equal(winRes.status, 200);
    assert.equal(winRes.body.hasLoot, true);
    assert.ok(['S', 'A', 'B', 'C', 'D'].includes(winRes.body.rank));
    assert.ok(winRes.body.rankScore > 0);
    assert.ok(winRes.body.stars >= 1 && winRes.body.stars <= 3);
    assert.ok(winRes.body.xpAwarded >= 100);
    assert.ok(winRes.body.jpAwarded >= 50);
    assert.ok(Array.isArray(winRes.body.loot) && winRes.body.loot.length >= 1);
    assert.equal(winRes.body.record.totalCreepsKilled, 22);
    assert.equal(winRes.body.record.totalGeneralsDefeated, 2);

    // 6. Fundação + upgrade Nv.2 + resolveSiege com loot (vitória e surrender) + alreadyResolved com campos vazios
    assert.equal((await reqJson(srv.baseUrl, 'POST', '/api/conquest/found-colony', p.token, {
      planetId: 'planet_terra_verde',
      tileX: 9,
      tileZ: -2,
    })).status, 200);
    assert.equal((await reqJson(srv.baseUrl, 'POST', '/api/conquest/upgrade-colony', p.token, {
      planetId: 'planet_terra_verde',
      wallet: { sovereigns: 5000, metals: 500, minerals: 500 },
    })).status, 200);
    srv.advanceSeconds(31);
    assert.equal(srv.conquestStore.triggerSiege(p.accountId, 'planet_terra_verde', 3, 1800).status, 200);
    const siegeNonce = await startSiegeNonce(srv.baseUrl, p.token, 'planet_terra_verde');
    srv.advanceSeconds(25);
    const siegeWin = await reqJson(srv.baseUrl, 'POST', '/api/conquest/resolve-siege', p.token, {
      planetId: 'planet_terra_verde',
      won: true,
      battleId: siegeNonce.battleId,
      creepsKilled: 12,
      campsCleared: 2,
      losses: 1,
      structuresDestroyed: 2,
      damageDealt: 18000,
      peakSupply: 36,
      wavesDispatched: 3,
    });
    assert.equal(siegeWin.status, 200);
    assert.equal(siegeWin.body.siegeCleared, true);
    assert.equal(siegeWin.body.hasLoot, true);
    assert.ok(siegeWin.body.xpAwarded >= 60);
    assert.ok(siegeWin.body.jpAwarded >= 30);
    assert.ok(siegeWin.body.loot.length >= 2);
    assert.ok(siegeWin.body.stars >= 1);

    const alreadyRes = await reqJson(srv.baseUrl, 'POST', '/api/conquest/resolve-siege', p.token, {
      planetId: 'planet_terra_verde',
      won: true,
    });
    assert.equal(alreadyRes.status, 200);
    assert.equal(alreadyRes.body.alreadyResolved, true);
    assert.equal(alreadyRes.body.hasLoot, false);
    assert.deepEqual(alreadyRes.body.loot, []);
    assert.equal(alreadyRes.body.xpAwarded, 0);
  } finally {
    await srv.close();
  }
});

test('Fix P0 #5: Idempotency-Key replay em rotas mutantes, concorrência, reset, validação e TTL', async () => {
  const srv = await startConquestTestServer();
  try {
    const p1 = await registerPlayer(srv.baseUrl, 'IdemOne', 'idemone@planetdiscover.test');
    const p2 = await registerPlayer(srv.baseUrl, 'IdemTwo', 'idemtwo@planetdiscover.test');

    // Header inválido -> 400 invalid_idempotency_key
    const badKey = await reqJson(srv.baseUrl, 'POST', '/api/conquest/clear-orbit', p1.token, {
      planetId: 'planet_terra_verde',
      heroLevel: 1,
    }, { 'Idempotency-Key': 'x'.repeat(MAX_IDEMPOTENCY_KEY_LENGTH + 1) });
    assert.equal(badKey.status, 400);
    assert.equal(badKey.body.code, 'invalid_idempotency_key');

    // clear-orbit com Idempotency-Key
    const co1 = await reqJson(srv.baseUrl, 'POST', '/api/conquest/clear-orbit', p1.token, {
      planetId: 'planet_terra_verde',
      heroLevel: 1,
    }, { 'Idempotency-Key': 'co-key-1' });
    assert.equal(co1.status, 200);
    assert.equal(co1.headers.get('x-idempotency-replayed'), null);
    const co2 = await reqJson(srv.baseUrl, 'POST', '/api/conquest/clear-orbit', p1.token, {
      planetId: 'planet_terra_verde',
      heroLevel: 1,
    }, { 'Idempotency-Key': 'co-key-1' });
    assert.equal(co2.status, 200);
    assert.equal(co2.headers.get('x-idempotency-replayed'), 'true');
    assert.deepEqual(co2.body, co1.body);

    // Conquista planeta e cria ledger para testar upgrade/cancel sem dupla execução
    const sb = await startBattleNonce(srv.baseUrl, p1.token, 'planet_terra_verde', 1);
    srv.advanceSeconds(20);
    assert.equal((await reqJson(srv.baseUrl, 'POST', '/api/conquest/report-battle', p1.token, {
      planetId: 'planet_terra_verde',
      won: true,
      heroLevel: 1,
      battleId: sb.battleId,
    })).status, 200);

    const f1 = await reqJson(srv.baseUrl, 'POST', '/api/conquest/found-colony', p1.token, {
      planetId: 'planet_terra_verde',
      tileX: 9,
      tileZ: -2,
    }, { 'Idempotency-Key': 'found-key-1' });
    assert.equal(f1.status, 200);
    assert.equal(f1.body.hasReward, true);
    const f2 = await reqJson(srv.baseUrl, 'POST', '/api/conquest/found-colony', p1.token, {
      planetId: 'planet_terra_verde',
      tileX: 9,
      tileZ: -2,
    }, { 'Idempotency-Key': 'found-key-1' });
    assert.equal(f2.status, 200);
    assert.equal(f2.headers.get('x-idempotency-replayed'), 'true');
    assert.equal(f2.body.alreadyConquered, false);
    assert.equal(f2.body.hasReward, true);

    // Upgrade concorrente com a mesma Idempotency-Key -> ambos retornam 200 e debitam apenas 1x
    const iso = new Date(srv.getNowMs()).toISOString();
    srv.db.prepare(`
      INSERT INTO conquest_wallet_ledger (account_id, sovereigns, metals, minerals, organic, updated_at_iso)
      VALUES (?, 1000, 50, 50, 0, ?)
    `).run(p1.accountId, iso);
    const [u1, u2] = await Promise.all([
      reqJson(srv.baseUrl, 'POST', '/api/conquest/upgrade-colony', p1.token, { planetId: 'planet_terra_verde' }, { 'Idempotency-Key': 'up-key-1' }),
      reqJson(srv.baseUrl, 'POST', '/api/conquest/upgrade-colony', p1.token, { planetId: 'planet_terra_verde' }, { 'Idempotency-Key': 'up-key-1' }),
    ]);
    assert.equal(u1.status, 200);
    assert.equal(u2.status, 200);
    assert.deepEqual(u1.body.newWallet, { sovereigns: 620, metals: 36, minerals: 40, organic: 0 });
    assert.deepEqual(u2.body.newWallet, { sovereigns: 620, metals: 36, minerals: 40, organic: 0 });
    assert.equal(
      srv.db.prepare('SELECT sovereigns FROM conquest_wallet_ledger WHERE account_id = ?').get(p1.accountId).sovereigns,
      620,
    );

    // Mesma chave em outra conta (p2) não colide
    const p2Co = await reqJson(srv.baseUrl, 'POST', '/api/conquest/clear-orbit', p2.token, {
      planetId: 'planet_terra_verde',
      heroLevel: 1,
    }, { 'Idempotency-Key': 'co-key-1' });
    assert.equal(p2Co.status, 200);
    assert.equal(p2Co.headers.get('x-idempotency-replayed'), null);

    // cancel-colony-upgrade replay
    const can1 = await reqJson(srv.baseUrl, 'POST', '/api/conquest/cancel-colony-upgrade', p1.token, {
      planetId: 'planet_terra_verde',
    }, { 'Idempotency-Key': 'cancel-key-1' });
    const can2 = await reqJson(srv.baseUrl, 'POST', '/api/conquest/cancel-colony-upgrade', p1.token, {
      planetId: 'planet_terra_verde',
    }, { 'Idempotency-Key': 'cancel-key-1' });
    assert.equal(can1.status, 200);
    assert.equal(can2.status, 200);
    assert.equal(can2.headers.get('x-idempotency-replayed'), 'true');
    assert.deepEqual(can2.body, can1.body);
    assert.equal(
      srv.db.prepare('SELECT sovereigns FROM conquest_wallet_ledger WHERE account_id = ?').get(p1.accountId).sovereigns,
      905,
    );

    // collect-tributes replay
    srv.advanceSeconds(120);
    const col1 = await reqJson(srv.baseUrl, 'POST', '/api/conquest/collect-tributes', p1.token, {
      planetId: 'planet_terra_verde',
    }, { 'Idempotency-Key': 'col-key-1' });
    const col2 = await reqJson(srv.baseUrl, 'POST', '/api/conquest/collect-tributes', p1.token, {
      planetId: 'planet_terra_verde',
    }, { 'Idempotency-Key': 'col-key-1' });
    assert.equal(col1.status, 200);
    assert.ok(col1.body.collected.sovereigns > 0);
    assert.equal(col2.status, 200);
    assert.equal(col2.headers.get('x-idempotency-replayed'), 'true');
    assert.deepEqual(col2.body.collected, col1.body.collected);

    // reset replay (salva após clearAccountState!)
    const rst1 = await reqJson(srv.baseUrl, 'POST', '/api/conquest/reset', p1.token, {}, { 'Idempotency-Key': 'rst-key-1' });
    const rst2 = await reqJson(srv.baseUrl, 'POST', '/api/conquest/reset', p1.token, {}, { 'Idempotency-Key': 'rst-key-1' });
    assert.equal(rst1.status, 200);
    assert.equal(rst1.body.clearedRecords, 1);
    assert.equal(rst2.status, 200);
    assert.equal(rst2.headers.get('x-idempotency-replayed'), 'true');
    assert.equal(rst2.body.clearedRecords, 1);

    // TTL expiry: após > 24h a chave é podada pelo sweep/lookup
    srv.advanceSeconds(Math.floor(IDEMPOTENCY_KEY_TTL_MS / 1000) + 60);
    srv.conquestStore.sweepExpiredSieges(srv.getNowMs());
    assert.equal(
      srv.db.prepare('SELECT COUNT(*) AS c FROM conquest_idempotency_keys WHERE account_id = ?').get(p1.accountId).c,
      0,
    );
  } finally {
    await srv.close();
  }
});

test('Fix P1 #12, P1 #15 & P2 #25: allowRelocate estrito, migração 20270101 + trigger cascade, sweep upgrades e guards origin/non-RTS', async () => {
  const srv = await startConquestTestServer();
  try {
    const p = await registerPlayer(srv.baseUrl, 'RelocHero', 'relochero@planetdiscover.test');
    await conquerPlanet(srv, p.token, 'planet_terra_verde', { heroLevel: 1, tileX: 9, tileZ: -2 });

    // allowRelocate: true rejeita fora de ±312 e não-finitos com 422 invalid_tile_coords
    for (const coords of [
      { tileX: 999999, tileZ: 0 },
      { tileX: -313, tileZ: 0 },
      { tileX: 0, tileZ: 313 },
      { tileX: 0, tileZ: -312.5 },
    ]) {
      const r = await reqJson(srv.baseUrl, 'POST', '/api/conquest/found-colony', p.token, {
        planetId: 'planet_terra_verde',
        ...coords,
        allowRelocate: true,
      });
      assert.equal(r.status, 422, JSON.stringify(coords));
      assert.equal(r.body.code, 'invalid_tile_coords');
    }
    const okEdge = await reqJson(srv.baseUrl, 'POST', '/api/conquest/found-colony', p.token, {
      planetId: 'planet_terra_verde',
      tileX: OPEN_WORLD_HALF_TILES,
      tileZ: -OPEN_WORLD_HALF_TILES,
      allowRelocate: true,
    });
    assert.equal(okEdge.status, 200);
    assert.equal(okEdge.body.relocated, true);
    assert.equal(okEdge.body.tileX, OPEN_WORLD_HALF_TILES);
    assert.equal(okEdge.body.tileZ, -OPEN_WORLD_HALF_TILES);

    // upgradeColony / cancelColonyUpgrade rejeitam isOrigin e supportsRts === false
    for (const route of ['/api/conquest/upgrade-colony', '/api/conquest/cancel-colony-upgrade']) {
      const rOrig = await reqJson(srv.baseUrl, 'POST', route, p.token, {
        planetId: 'planet_khardun',
        wallet: { sovereigns: 5000, metals: 500, minerals: 500 },
      });
      assert.equal(rOrig.status, 422, route);
      assert.equal(rOrig.body.code, 'origin_planet_locked');

      const rSecret = await reqJson(srv.baseUrl, 'POST', route, p.token, {
        planetId: 'planet_secret_aether',
        wallet: { sovereigns: 5000, metals: 500, minerals: 500 },
      });
      assert.equal(rSecret.status, 422, route);
      assert.equal(rSecret.body.code, 'rts_not_supported');
    }

    // sweepExpiredSieges liquida upgrades vencidos automaticamente
    assert.equal((await reqJson(srv.baseUrl, 'POST', '/api/conquest/upgrade-colony', p.token, {
      planetId: 'planet_terra_verde',
      wallet: { sovereigns: 5000, metals: 500, minerals: 500 },
    })).status, 200);
    srv.advanceSeconds(31);
    const swept = srv.conquestStore.sweepExpiredSieges(srv.getNowMs());
    assert.equal(swept.completedUpgradesCount, 1);
    assert.deepEqual(swept.completedUpgrades, [{ accountId: p.accountId, planetId: 'planet_terra_verde' }]);
    const stAfter = await reqJson(srv.baseUrl, 'GET', '/api/conquest/state', p.token);
    const rec = stAfter.body.state.records.find((r) => r.planetId === 'planet_terra_verde');
    assert.equal(rec.colonyLevel, 2);
    assert.equal(rec.upgrading, false);
  } finally {
    await srv.close();
  }

  // Migração SQL 20270101: idempotente sobre 20261228 + trigger cascade com foreign_keys = OFF
  const migDir = path.join(path.dirname(new URL(import.meta.url).pathname), '..', 'migrations');
  const mig20261228 = fs.readFileSync(path.join(migDir, '20261228_story_integrity_and_cascades.sql'), 'utf8');
  const mig20270101 = fs.readFileSync(path.join(migDir, '20270101_conquest_timers_and_idempotency.sql'), 'utf8');
  const db = openAccountDatabase(':memory:');
  try {
    createAccountStore(db);
    db.exec('PRAGMA foreign_keys = OFF;');
    db.exec(mig20261228);
    db.exec(mig20270101);
    db.exec(mig20270101); // idempotente

    const nowIso = '2027-01-01T12:00:00.000Z';
    db.prepare(`
      INSERT INTO accounts (id, username, username_norm, display_name, password_hash, created_at, updated_at)
      VALUES ('acc_mig_1', 'MigUser', 'miguser', 'MigUser', 'hash', ?, ?)
    `).run(nowIso, nowIso);

    const idx = db.prepare("SELECT name FROM sqlite_master WHERE type = 'index' AND name = 'idx_planet_conquests_siege_exp'").get();
    assert.ok(idx, 'idx_planet_conquests_siege_exp deve existir após 20270101');

    // CHECK >= 0 em conquest_wallet_ledger
    assert.throws(() => db.prepare(`
      INSERT INTO conquest_wallet_ledger (account_id, sovereigns, metals, minerals, organic, updated_at_iso)
      VALUES ('acc_mig_1', -10, 0, 0, 0, ?)
    `).run(nowIso), /CHECK/i);

    db.prepare(`
      INSERT INTO conquest_battle_sessions (battle_id, account_id, planet_id, session_kind, started_at_ms, expires_at_ms, used, created_at)
      VALUES ('btl_mig_1', 'acc_mig_1', 'planet_terra_verde', 'ground', 1000, 9000, 0, ?)
    `).run(nowIso);
    db.prepare(`
      INSERT INTO conquest_defeat_cooldowns (account_id, planet_id, last_reward_at_ms, updated_at)
      VALUES ('acc_mig_1', 'planet_terra_verde', 1000, ?)
    `).run(nowIso);
    db.prepare(`
      INSERT INTO conquest_wallet_ledger (account_id, sovereigns, metals, minerals, organic, updated_at_iso)
      VALUES ('acc_mig_1', 100, 10, 10, 0, ?)
    `).run(nowIso);
    db.prepare(`
      INSERT INTO conquest_idempotency_keys (account_id, idempotency_key, route, status_code, response_json, created_at_ms)
      VALUES ('acc_mig_1', 'k_mig', '/api/conquest/upgrade-colony', 200, '{}', 1000)
    `).run();

    // DELETE com PRAGMA foreign_keys = OFF depende exclusivamente do trigger atualizado!
    db.prepare('DELETE FROM accounts WHERE id = ?').run('acc_mig_1');
    for (const tbl of ['conquest_battle_sessions', 'conquest_defeat_cooldowns', 'conquest_wallet_ledger', 'conquest_idempotency_keys']) {
      assert.equal(db.prepare(`SELECT COUNT(*) AS c FROM ${tbl}`).get().c, 0, `${tbl} deveria ser limpo pelo trigger`);
    }
  } finally {
    db.close();
  }
});
