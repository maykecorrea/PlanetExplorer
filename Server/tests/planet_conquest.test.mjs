import test from 'node:test';
import assert from 'node:assert/strict';
import { createAccountHttpHandler, createAccountStore, openAccountDatabase } from '../account_store.mjs';
import { createCompleteGameDatabase } from '../game_database.mjs';
import {
  CONQUEST_STAGE,
  DEFEAT_REWARD_COOLDOWN_MS,
  MAX_COLONY_LEVEL,
  MIN_COLONY_LEVEL_FOR_SIEGE,
  MIN_DEFEAT_REWARD_SECONDS,
  OPEN_WORLD_HALF_TILES,
  PLANET_CONQUEST_CATALOG,
  REPEAT_WIN_REWARD_CAP,
  REPEAT_WIN_REWARD_MULTIPLIER,
  SIEGE_TRIBUTE_MULTIPLIER,
  computeBattleRewards,
  computeColonyUpgradeCost,
  computeCycleYield,
  computeGalacticBonuses,
  createPlanetConquestHttpHandler,
  createPlanetConquestStore,
  ensurePlanetConquestSchema,
  getConquestPlanetDef,
} from '../planet_conquest.mjs';
import { createMatchApp, createPvPServerState } from '../server.mjs';

async function startConquestTestServer() {
  let fakeNowMs = Date.parse('2026-12-25T12:00:00Z');
  const db = openAccountDatabase(':memory:');
  const accountStore = createAccountStore(db);
  const conquestStore = createPlanetConquestStore(db, { now: () => fakeNowMs });
  const accountHandler = createAccountHttpHandler(accountStore);
  const planetConquestHandler = createPlanetConquestHttpHandler(accountStore, conquestStore, {
    limiter: { hit: () => ({ allowed: true }) },
  });
  const app = createMatchApp(createPvPServerState(), async () => {}, {
    accountHandler,
    planetConquestHandler,
    accountStore,
  });

  await new Promise((resolve) => app.listen(0, '127.0.0.1', resolve));
  const { port } = app.address();
  const baseUrl = `http://127.0.0.1:${port}`;
  return {
    baseUrl,
    db,
    conquestStore,
    advanceSeconds: (sec) => { fakeNowMs += Math.round(sec * 1000); },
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

test('Planet Conquest unit: fórmulas de rendimento, custo de upgrade e recompensas de batalha', () => {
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

  // CRUD em game_database.mjs
  const gameDb = createCompleteGameDatabase();
  const up = gameDb.upsertPlanetConquest('acc_test', 'planet_oceania', { stage: 4, colonyLevel: 2 });
  assert.equal(up.ok, true);
  assert.equal(gameDb.getPlanetConquest('acc_test', 'planet_oceania').colonyLevel, 2);
  assert.equal(gameDb.listPlanetConquests('acc_test').length, 1);
  assert.equal(gameDb.deletePlanetConquest('acc_test', 'planet_oceania').ok, true);
  assert.equal(gameDb.listPlanetConquests('acc_test').length, 0);
});

test('Planet Conquest HTTP: auth, spoofing, órbita/nível, batalha, fundação, upgrade Nv.5, tributos anti-replay e cerco não-destrutivo', async () => {
  const srv = await startConquestTestServer();
  try {
    // 1. Auth 401
    assert.equal((await reqJson(srv.baseUrl, 'GET', '/api/conquest/state')).status, 401);
    assert.equal((await reqJson(srv.baseUrl, 'POST', '/api/conquest/found-colony', null, { planetId: 'planet_oceania' })).status, 401);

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

    // Vitória em Terra Nova com órbita limpa no DB -> groundBattleWon + recompensas autoritativas
    const battleOk = await reqJson(srv.baseUrl, 'POST', '/api/conquest/report-battle', p1.token, {
      accountId: p1.accountId,
      planetId: 'planet_terra_verde',
      won: true,
      durationSeconds: 210,
      troopsTrained: 15,
      creepsKilled: 30,
      relaysCaptured: 2,
      generalsDefeated: 1,
    });
    assert.equal(battleOk.status, 200);
    assert.equal(battleOk.body.ok, true);
    assert.equal(battleOk.body.groundBattleWon, true);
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
    assert.equal(found1.body.reward.isFirstBase, true);
    assert.equal(found1.body.state.firstBasePlanetId, 'planet_terra_verde');
    assert.equal(found1.body.state.totalConquered, 1);
    assert.ok(found1.body.state.galacticBonuses.xpBonusPercent > 0);

    // Anti-dupe na fundação: reposiciona QG sem pagar recompensa novamente
    const dupFound = await reqJson(srv.baseUrl, 'POST', '/api/conquest/found-colony', p1.token, {
      accountId: p1.accountId,
      planetId: 'planet_terra_verde',
      tileX: 12,
      tileZ: -5,
    });
    assert.equal(dupFound.status, 200);
    assert.equal(dupFound.body.alreadyConquered, true);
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

    // Upgrade até Nv. 5 sem exigir Matéria Orgânica (organic: 0 / omitido) e bloqueio em Nv. 6
    for (let targetLv = 2; targetLv <= MAX_COLONY_LEVEL; targetLv++) {
      const wallet = targetLv === MAX_COLONY_LEVEL
        ? { sovereigns: 99999, metals: 9999, minerals: 9999 }
        : { sovereigns: 99999, metals: 9999, minerals: 9999, organic: 0 };
      const up = await reqJson(srv.baseUrl, 'POST', '/api/conquest/upgrade-colony', p1.token, {
        accountId: p1.accountId,
        planetId: 'planet_terra_verde',
        wallet,
      });
      assert.equal(up.status, 200);
      assert.equal(up.body.colonyLevel, targetLv);
      assert.equal(up.body.cost.organic, 0);
    }
    const overMax = await reqJson(srv.baseUrl, 'POST', '/api/conquest/upgrade-colony', p1.token, {
      accountId: p1.accountId,
      planetId: 'planet_terra_verde',
    });
    assert.equal(overMax.status, 422);
    assert.equal(overMax.body.code, 'max_level_reached');

    // Tributos anti-replay: imediatamente após fundar -> 0; após 3 minutos -> 3 ciclos; repetir sem tempo -> 0
    const col0 = await reqJson(srv.baseUrl, 'POST', '/api/conquest/collect-tributes', p1.token, {
      accountId: p1.accountId,
      planetId: 'planet_terra_verde',
    });
    assert.equal(col0.status, 200);
    assert.equal(col0.body.collected.sovereigns, 0);

    srv.advanceSeconds(180);
    const col1 = await reqJson(srv.baseUrl, 'POST', '/api/conquest/collect-tributes', p1.token, {
      accountId: p1.accountId,
      planetId: null, // coleta todas as colônias
    });
    assert.equal(col1.status, 200);
    assert.equal(col1.body.collected.planetsCollected, 1);
    assert.equal(col1.body.collected.sovereigns, Math.round(computeCycleYield(getConquestPlanetDef('planet_terra_verde'), 5).sovereigns * 1.04) * 3);

    const colReplay = await reqJson(srv.baseUrl, 'POST', '/api/conquest/collect-tributes', p1.token, {
      accountId: p1.accountId,
    });
    assert.equal(colReplay.status, 200);
    assert.equal(colReplay.body.collected.sovereigns, 0);

    // Cerco: vitória concede Soberanos + crystalDust e limpa cerco
    const trg1 = srv.conquestStore.triggerSiege(p1.accountId, 'planet_terra_verde', 3);
    assert.equal(trg1.status, 200);
    const stSiege = await reqJson(srv.baseUrl, 'GET', `/api/conquest/state?accountId=${p1.accountId}`, p1.token);
    assert.equal(stSiege.body.state.activeSieges.length, 1);

    const resWin = await reqJson(srv.baseUrl, 'POST', '/api/conquest/resolve-siege', p1.token, {
      accountId: p1.accountId,
      planetId: 'planet_terra_verde',
      won: true,
    });
    assert.equal(resWin.status, 200);
    assert.equal(resWin.body.siegeCleared, true);
    assert.equal(resWin.body.colonyRetained, true);
    assert.ok(resWin.body.rewards.sovereigns > 0);
    assert.ok(resWin.body.rewards.crystalDust > 0);
    assert.equal(resWin.body.state.activeSieges.length, 0);

    // Anti-replay de recompensa de cerco
    const resReplay = await reqJson(srv.baseUrl, 'POST', '/api/conquest/resolve-siege', p1.token, {
      accountId: p1.accountId,
      planetId: 'planet_terra_verde',
      won: true,
    });
    assert.equal(resReplay.status, 200);
    assert.equal(resReplay.body.alreadyResolved, true);
    assert.equal(resReplay.body.rewards.sovereigns, 0);

    // Derrota no cerco NUNCA deleta ou rebaixa a colônia
    srv.conquestStore.triggerSiege(p1.accountId, 'planet_terra_verde', 2);
    const resLoss = await reqJson(srv.baseUrl, 'POST', '/api/conquest/resolve-siege', p1.token, {
      accountId: p1.accountId,
      planetId: 'planet_terra_verde',
      won: false,
    });
    assert.equal(resLoss.status, 200);
    assert.equal(resLoss.body.colonyRetained, true);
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

  // Matemática alinhada com PlanetConquestSystem.cs:625-639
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

  // Cap de -25% no desconto de combustível warp com 7 colônias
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

    // Conquista Terra Nova (Nv. 1): limpa órbita no DB antes da batalha terrestre
    const clr = await reqJson(srv.baseUrl, 'POST', '/api/conquest/clear-orbit', p.token, {
      accountId: p.accountId,
      planetId: 'planet_terra_verde',
      heroLevel: 1,
    });
    assert.equal(clr.status, 200);
    const bat = await reqJson(srv.baseUrl, 'POST', '/api/conquest/report-battle', p.token, {
      accountId: p.accountId,
      planetId: 'planet_terra_verde',
      won: true,
      durationSeconds: 30,
    });
    assert.equal(bat.status, 200);
    const fnd = await reqJson(srv.baseUrl, 'POST', '/api/conquest/found-colony', p.token, {
      accountId: p.accountId,
      planetId: 'planet_terra_verde',
      tileX: 5,
      tileZ: 5,
    });
    assert.equal(fnd.status, 200);
    assert.equal(fnd.body.colonyLevel, 1);

    // Verifica bônus galácticos via HTTP
    assert.equal(fnd.body.state.galacticBonuses.passiveProductionBonusPct, 4);
    assert.equal(fnd.body.state.galacticBonuses.warpFuelDiscountPct, 5);
    assert.equal(fnd.body.state.galacticBonuses.initialRtsSupplyBonus, 2);

    // Cerco em colônia Nv. 1 deve ser REJEITADO
    const siegeLv1 = srv.conquestStore.triggerSiege(p.accountId, 'planet_terra_verde', 1);
    assert.equal(siegeLv1.status, 409);
    assert.equal(siegeLv1.body.code, 'colony_level_too_low');

    // Evolui para Nv. 2 -> cerco ACEITO
    const up2 = await reqJson(srv.baseUrl, 'POST', '/api/conquest/upgrade-colony', p.token, {
      accountId: p.accountId,
      planetId: 'planet_terra_verde',
      wallet: { sovereigns: 5000, metals: 500, minerals: 500, organic: 500 },
    });
    assert.equal(up2.status, 200);
    assert.equal(up2.body.colonyLevel, 2);

    const siegeLv2 = srv.conquestStore.triggerSiege(p.accountId, 'planet_terra_verde', 2);
    assert.equal(siegeLv2.status, 200);
    assert.equal(siegeLv2.body.siegeActive, true);

    // Avança 2 ciclos sob cerco e verifica penalidade de -50% com bônus galáctico (1.04×)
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

    // Resolve cerco e confirma volta a 100% (* galacticMult) no próximo ciclo
    const clear = await reqJson(srv.baseUrl, 'POST', '/api/conquest/resolve-siege', p.token, {
      accountId: p.accountId,
      planetId: 'planet_terra_verde',
      won: true,
    });
    assert.equal(clear.status, 200);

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

test('Planet Conquest catalog parity: 26 conquistáveis, 11 extras cosmos_planet_*, planet_secret_aether Nv.1 e schema FK/index', () => {
  const conquerable = PLANET_CONQUEST_CATALOG.filter((p) => !p.isOrigin);
  assert.equal(PLANET_CONQUEST_CATALOG.length, 27);
  assert.equal(conquerable.length, 26);

  const expectedExtras = [
    ['cosmos_planet_12', 'Vespera Prime', 'Temperate', 1, 'Common'],
    ['cosmos_planet_13', 'Kaelor Abissal', 'Oceanic', 3, 'Rare'],
    ['cosmos_planet_15', 'Zefíria IV', 'Temperate', 2, 'Rare'],
    ['cosmos_planet_16', 'Cinturão de Ágata', 'Crystalline', 2, 'Common'],
    ['cosmos_planet_18', 'Tálassa Gelada', 'Oceanic', 3, 'Rare'],
    ['cosmos_planet_20', 'Santuário de Jade', 'Temperate', 2, 'Rare'],
    ['cosmos_planet_21', 'Escarpa Carmesim', 'Arid', 2, 'Common'],
    ['cosmos_planet_22', 'Aurelia Nova', 'Crystalline', 3, 'Rare'],
    ['cosmos_planet_23', 'Bastião de Quartzo', 'Crystalline', 3, 'Rare'],
    ['cosmos_planet_24', 'Horizonte Cinza', 'Arid', 4, 'Legendary'],
    ['cosmos_planet_jupiter', 'Júpiter Titã', 'Oceanic', 4, 'Legendary'],
  ];

  for (const [id, name, biome, dangerLevel, rarity] of expectedExtras) {
    const def = getConquestPlanetDef(id);
    assert.ok(def, `Missing ${id}`);
    assert.equal(def.name, name);
    assert.equal(def.biome, biome);
    assert.equal(def.dangerLevel, dangerLevel);
    assert.equal(def.rarity, rarity);
    assert.equal(def.isOrigin, false);
    assert.equal(def.isSecret, false);
  }

  const secretAether = getConquestPlanetDef('planet_secret_aether');
  assert.ok(secretAether);
  assert.equal(secretAether.isSecret, true);
  assert.equal(secretAether.requiredMinLevel, 1);

  const db = openAccountDatabase(':memory:');
  try {
    createAccountStore(db);
    ensurePlanetConquestSchema(db);
    const fks = db.prepare("PRAGMA foreign_key_list('player_planet_conquests')").all();
    assert.ok(fks.some((fk) => fk.table === 'accounts' && fk.from === 'account_id' && fk.to === 'id' && fk.on_delete === 'CASCADE'));
    const idx = db.prepare("SELECT name FROM sqlite_master WHERE type = 'index' AND name = 'idx_planet_conquests_acc_stage'").get();
    assert.equal(idx?.name, 'idx_planet_conquests_acc_stage');
  } finally {
    db.close();
  }
});

test('Planet Conquest hardening: tileX/tileZ validação/clamp/relocate, trigger-siege HTTP & expiração, start-battle nonce e anti-farm', async () => {
  const srv = await startConquestTestServer();
  try {
    // Rotas novas exigem auth 401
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

    const sb = await reqJson(srv.baseUrl, 'POST', '/api/conquest/start-battle', p1.token, {
      planetId: 'planet_terra_verde',
      heroLevel: 1,
    });
    assert.equal(sb.status, 200);
    assert.match(sb.body.battleId, /^btl_[0-9a-f]{24}$/);
    assert.ok(Number.isFinite(sb.body.startedAtMs));

    // report-battle com battleId rejeita planeta errado / conta errada / desconhecido / rápido demais no relógio server
    const wrongAcc = await reqJson(srv.baseUrl, 'POST', '/api/conquest/report-battle', p2.token, {
      planetId: 'planet_terra_verde',
      won: true,
      heroLevel: 1,
      battleId: sb.body.battleId,
      durationSeconds: 999,
    });
    assert.equal(wrongAcc.status, 403);
    assert.equal(wrongAcc.body.code, 'battle_account_mismatch');

    const wrongPlanet = await reqJson(srv.baseUrl, 'POST', '/api/conquest/report-battle', p1.token, {
      planetId: 'cosmos_planet_12',
      won: true,
      heroLevel: 15,
      battleId: sb.body.battleId,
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
      battleId: sb.body.battleId,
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
      battleId: sb.body.battleId,
      creepsKilled: 20,
      relaysCaptured: 2,
      generalsDefeated: 1,
      troopsTrained: 10,
    });
    assert.equal(firstWin.status, 200);
    assert.equal(firstWin.body.alreadyConquered, false);
    assert.equal(firstWin.body.repeatVictory, false);
    assert.equal(firstWin.body.battleId, sb.body.battleId);
    assert.equal(firstWin.body.durationSeconds, 20);

    const replayNonce = await reqJson(srv.baseUrl, 'POST', '/api/conquest/report-battle', p1.token, {
      planetId: 'planet_terra_verde',
      won: true,
      heroLevel: 1,
      battleId: sb.body.battleId,
    });
    assert.equal(replayNonce.status, 409);
    assert.equal(replayNonce.body.code, 'battle_already_reported');

    // Validação estrita tileX/tileZ (NaN/Infinity/lixo rejeitados; fora de [-250,250] clampados)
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

    // Sem allowRelocate: true -> NÃO reloca QG silenciosamente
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

    // Com allowRelocate: true -> reloca QG sem duplicar recompensa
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

    // Anti-farm: re-vencer planeta já conquistado retorna alreadyConquered: true e payout reduzido (25% capped)
    const fullWinEst = computeBattleRewards(getConquestPlanetDef('planet_terra_verde'), true, {
      creepsKilled: 200,
      relaysCaptured: 10,
      generalsDefeated: 5,
      troopsTrained: 100,
    });
    const repeatWin = await reqJson(srv.baseUrl, 'POST', '/api/conquest/report-battle', p1.token, {
      planetId: 'planet_terra_verde',
      won: true,
      heroLevel: 1,
      durationSeconds: 120,
      creepsKilled: 200,
      relaysCaptured: 10,
      generalsDefeated: 5,
      troopsTrained: 100,
    });
    assert.equal(repeatWin.status, 200);
    assert.equal(repeatWin.body.alreadyConquered, true);
    assert.equal(repeatWin.body.repeatVictory, true);
    assert.equal(repeatWin.body.rewards.sovereigns, Math.min(REPEAT_WIN_REWARD_CAP.sovereigns, Math.round(fullWinEst.sovereigns * REPEAT_WIN_REWARD_MULTIPLIER)));
    assert.ok(repeatWin.body.rewards.sovereigns < fullWinEst.sovereigns);
    assert.ok(repeatWin.body.rewards.crystalDust <= REPEAT_WIN_REWARD_CAP.crystalDust);

    // Anti-farm: derrota rápida (<15s) paga 0; derrota válida paga; cooldown 30s suprime spam seguinte; após cooldown volta a pagar
    const spamDefeat = await reqJson(srv.baseUrl, 'POST', '/api/conquest/report-battle', p1.token, {
      planetId: 'planet_terra_verde',
      won: false,
      heroLevel: 1,
      durationSeconds: MIN_DEFEAT_REWARD_SECONDS - 1,
      creepsKilled: 10,
    });
    assert.equal(spamDefeat.status, 200);
    assert.equal(spamDefeat.body.defeatRewardSuppressed, true);
    assert.deepEqual(spamDefeat.body.rewards, { sovereigns: 0, metals: 0, minerals: 0, organic: 0, crystalDust: 0 });

    const validDefeat = await reqJson(srv.baseUrl, 'POST', '/api/conquest/report-battle', p1.token, {
      planetId: 'planet_terra_verde',
      won: false,
      heroLevel: 1,
      durationSeconds: MIN_DEFEAT_REWARD_SECONDS,
      creepsKilled: 10,
    });
    assert.equal(validDefeat.status, 200);
    assert.equal(validDefeat.body.defeatRewardSuppressed, false);
    assert.ok(validDefeat.body.rewards.sovereigns > 0);

    const cdDefeat = await reqJson(srv.baseUrl, 'POST', '/api/conquest/report-battle', p1.token, {
      planetId: 'planet_terra_verde',
      won: false,
      heroLevel: 1,
      durationSeconds: 30,
      creepsKilled: 10,
    });
    assert.equal(cdDefeat.status, 200);
    assert.equal(cdDefeat.body.defeatRewardSuppressed, true);
    assert.equal(cdDefeat.body.rewards.sovereigns, 0);

    srv.advanceSeconds(DEFEAT_REWARD_COOLDOWN_MS / 1000 + 1);
    const afterCdDefeat = await reqJson(srv.baseUrl, 'POST', '/api/conquest/report-battle', p1.token, {
      planetId: 'planet_terra_verde',
      won: false,
      heroLevel: 1,
      durationSeconds: 30,
      creepsKilled: 10,
    });
    assert.equal(afterCdDefeat.status, 200);
    assert.equal(afterCdDefeat.body.defeatRewardSuppressed, false);
    assert.ok(afterCdDefeat.body.rewards.sovereigns > 0);

    // POST /api/conquest/trigger-siege: Nv.1 bloqueado -> evolui Nv.2 -> aceita -> duplo trigger 409 -> expiração automática em state & resolve-siege
    const trgLow = await reqJson(srv.baseUrl, 'POST', '/api/conquest/trigger-siege', p1.token, {
      planetId: 'planet_terra_verde',
      strength: 2,
      durationSeconds: 120,
    });
    assert.equal(trgLow.status, 409);
    assert.equal(trgLow.body.code, 'colony_level_too_low');

    assert.equal((await reqJson(srv.baseUrl, 'POST', '/api/conquest/upgrade-colony', p1.token, {
      planetId: 'planet_terra_verde',
      wallet: { sovereigns: 5000, metals: 500, minerals: 500 },
    })).status, 200);

    const trgOk = await reqJson(srv.baseUrl, 'POST', '/api/conquest/trigger-siege', p1.token, {
      planetId: 'planet_terra_verde',
      strength: 2,
      durationSeconds: 120,
    });
    assert.equal(trgOk.status, 200);
    assert.equal(trgOk.body.siegeActive, true);
    assert.ok(trgOk.body.startedAtIso);

    const trgDup = await reqJson(srv.baseUrl, 'POST', '/api/conquest/trigger-siege', p1.token, {
      planetId: 'planet_terra_verde',
      strength: 4,
    });
    assert.equal(trgDup.status, 409);
    assert.equal(trgDup.body.code, 'siege_already_active');

    // Expira via GET /api/conquest/state
    srv.advanceSeconds(121);
    const stExpired = await reqJson(srv.baseUrl, 'GET', `/api/conquest/state?accountId=${p1.accountId}`, p1.token);
    assert.equal(stExpired.status, 200);
    assert.equal(stExpired.body.siegeExpired, true);
    assert.deepEqual(stExpired.body.expiredSiegePlanetIds, ['planet_terra_verde']);
    assert.equal(stExpired.body.state.activeSieges.length, 0);

    // Trigger novamente (agora livre!) e expira via POST /api/conquest/resolve-siege
    const trg2 = await reqJson(srv.baseUrl, 'POST', '/api/conquest/trigger-siege', p1.token, {
      planetId: 'planet_terra_verde',
      strength: 3,
      durationSeconds: 60,
    });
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
    await srv.close();
  }
});
