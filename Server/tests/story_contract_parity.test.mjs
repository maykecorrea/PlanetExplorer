import test from 'node:test';
import assert from 'node:assert/strict';
import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';
import { createAccountHttpHandler, createAccountStore, openAccountDatabase } from '../account_store.mjs';
import { createCompleteGameDatabase } from '../game_database.mjs';
import {
  AUREA_NEXO_CONTRACTS,
  AUREA_NEXO_CONTRACT_SPECS,
  MAIN_STORY_CHAPTERS,
  PLANETARY_FOUR_LAYER_QUESTS,
  SIDE_QUESTS,
} from '../story_codex.mjs';
import {
  HABITAT_DISCOVERY_DUST_REWARD,
  HABITAT_DISCOVERY_XP_REWARD,
  createStoryProgressionHttpHandler,
  createStoryProgressionStore,
} from '../story_progression.mjs';
import {
  createSpaceMissionsHttpHandler,
  createSpaceMissionsStore,
} from '../space_missions.mjs';
import {
  createPlanetConquestHttpHandler,
  createPlanetConquestStore,
} from '../planet_conquest.mjs';
import { createMatchApp, createPvPServerState } from '../server.mjs';

const __dirname = path.dirname(fileURLToPath(import.meta.url));
const REPO_ROOT = path.resolve(__dirname, '../..');

function readRepoFile(relPath) {
  return fs.readFileSync(path.join(REPO_ROOT, relPath), 'utf8');
}

async function startIntegratedServer() {
  let fakeNowMs = Date.parse('2026-12-28T12:00:00Z');
  const db = openAccountDatabase(':memory:');
  const accountStore = createAccountStore(db);
  const spaceStore = createSpaceMissionsStore(db, { now: () => fakeNowMs });
  const storyStore = createStoryProgressionStore(db, { now: () => fakeNowMs, spaceMissionsStore: spaceStore });
  const conquestStore = createPlanetConquestStore(db, { now: () => fakeNowMs });
  const noLimit = { hit: () => ({ allowed: true }), peek: () => ({ allowed: true }), reset: () => {} };
  const app = createMatchApp(createPvPServerState(), async () => {}, {
    accountHandler: createAccountHttpHandler(accountStore, { limiter: noLimit }),
    storyProgressionHandler: createStoryProgressionHttpHandler(accountStore, storyStore, { limiter: noLimit }),
    spaceMissionsHandler: createSpaceMissionsHttpHandler(accountStore, spaceStore, { limiter: noLimit }),
    planetConquestHandler: createPlanetConquestHttpHandler(accountStore, conquestStore, { limiter: noLimit }),
    accountStore,
  });
  await new Promise((resolve) => app.listen(0, '127.0.0.1', resolve));
  const baseUrl = `http://127.0.0.1:${app.address().port}`;
  return {
    db,
    baseUrl,
    advanceSeconds: (sec) => { fakeNowMs += Math.round(sec * 1000); },
    close: () => new Promise((resolve) => {
      app.closeAllConnections?.();
      app.close(() => { db.close(); resolve(); });
    }),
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

async function registerPlayer(baseUrl, username, email, password = 'StrongPassword123!') {
  const r = await reqJson(baseUrl, 'POST', '/api/account/register', null, {
    email,
    username,
    password,
    displayName: username,
    remember30d: false,
  });
  assert.equal(r.status, 201, `register ${username}: ${JSON.stringify(r.body)}`);
  return { accountId: r.body.account.accountId, token: r.body.token, password };
}

test('Paridade C# <-> Server: 6/6 contratos AureaNexoHubRules.cs', () => {
  const cs = readRepoFile('Game/Assets/Scripts/Core/World/AureaNexoHubRules.cs');
  const contractIds = [...cs.matchAll(/ContractId\s*=\s*"([^"]+)"/g)].map((m) => m[1]);
  assert.equal(contractIds.length, 6);
  assert.deepEqual([...AUREA_NEXO_CONTRACTS], contractIds);

  for (const spec of AUREA_NEXO_CONTRACT_SPECS) {
    const blockRe = new RegExp(`ContractId\\s*=\\s*"${spec.contractId}"[\\s\\S]{0,600}?RewardSob\\s*=\\s*(\\d+)[\\s\\S]{0,120}?RewardXp\\s*=\\s*(\\d+)[\\s\\S]{0,120}?MinLevel\\s*=\\s*(\\d+)`);
    const m = blockRe.exec(cs);
    assert.ok(m, `Bloco C# não encontrado para ${spec.contractId}`);
    assert.equal(spec.rewardGold, Number(m[1]), `RewardSob mismatch para ${spec.contractId}`);
    assert.equal(spec.rewardXp, Number(m[2]), `RewardXp mismatch para ${spec.contractId}`);
    assert.equal(spec.minLevel, Number(m[3]), `MinLevel mismatch para ${spec.contractId}`);
  }
});

test('Paridade C# <-> Server: Ch00..Ch11 recompensas, thirdWayDust explícito e monumentos mon_*', () => {
  const cs = readRepoFile('Game/Assets/Scripts/Core/Story/MainStoryChroniclesSystem.cs');
  assert.equal(MAIN_STORY_CHAPTERS.length, 12);

  for (const ch of MAIN_STORY_CHAPTERS) {
    const idx = cs.indexOf(`ChapterId = "${ch.chapterId}"`);
    assert.ok(idx >= 0, `ChapterId ausente em MainStoryChroniclesSystem.cs: ${ch.chapterId}`);
    const nextIdx = cs.indexOf('ChapterId = "anu_', idx + 20);
    const slice = cs.slice(idx, nextIdx > idx ? nextIdx : idx + 6000);

    const grab = (field, fallback = 0) => {
      const m = new RegExp(`\\b${field}\\s*=\\s*(\\d+)`).exec(slice);
      return m ? Number(m[1]) : fallback;
    };

    assert.equal(ch.rewardGold, grab('RewardGold'), `${ch.chapterId} rewardGold`);
    assert.equal(ch.rewardDust, grab('RewardCrystalDust'), `${ch.chapterId} rewardDust`);
    assert.equal(ch.rewardXp, grab('RewardXp'), `${ch.chapterId} rewardXp`);
    assert.equal(ch.rewardJp, grab('RewardJp'), `${ch.chapterId} rewardJp`);
    assert.equal(ch.shortcutGold, grab('ShortcutBonusGold'), `${ch.chapterId} shortcutGold`);
    assert.equal(ch.shortcutXp, grab('ShortcutBonusXp'), `${ch.chapterId} shortcutXp`);
    assert.equal(ch.shortcutJp, grab('ShortcutBonusJp'), `${ch.chapterId} shortcutJp`);
    assert.equal(ch.compassionDust, grab('CompassionBonusCrystalDust'), `${ch.chapterId} compassionDust`);
    assert.equal(ch.thirdWayDust, grab('ThirdWayBonusCrystalDust'), `${ch.chapterId} thirdWayDust`);
  }

  for (const mon of ['mon_brasao_ponte', 'mon_circulo_dez', 'mon_flor_vyr']) {
    assert.ok(cs.includes(`"${mon}"`), `Monumento canônico ausente em MainStoryChroniclesSystem.cs: ${mon}`);
  }
});

test('Paridade C# <-> Server: 26 SideQuests e 22 Planetary Quests (sq_10/sq_11/hm_01..11)', () => {
  const sideCs = readRepoFile('Game/Assets/Scripts/Core/Quests/SideQuestAndClassUnlockSystem.cs');
  assert.equal(SIDE_QUESTS.length, 26);
  for (const q of SIDE_QUESTS) {
    assert.ok(sideCs.includes(`"${q.questId}"`), `SideQuest ausente em C#: ${q.questId}`);
  }

  const fourLayerCs = readRepoFile('Game/Assets/Scripts/Core/Cosmos/CosmicWorldFourLayerBackend.cs');
  const sessionCs = readRepoFile('Game/Assets/Scripts/Backend/GameSession.cs');
  assert.equal(PLANETARY_FOUR_LAYER_QUESTS.length, 22);
  for (const pq of PLANETARY_FOUR_LAYER_QUESTS) {
    assert.ok(fourLayerCs.includes(`"${pq.questId}"`), `Quest planetária ausente em CosmicWorldFourLayerBackend.cs: ${pq.questId}`);
    if (/^hm_0[1-9]_/.test(pq.questId)) {
      assert.equal(pq.rewardDust, 220, `${pq.questId} dust`);
      assert.equal(pq.rewardGold, 600, `${pq.questId} gold`);
    }
  }
  const byId = new Map(PLANETARY_FOUR_LAYER_QUESTS.map((q) => [q.questId, q]));
  assert.equal(byId.get('sq_10_mina_po_cristal').rewardDust, 2500);
  assert.equal(byId.get('sq_10_mina_po_cristal').rewardGold, 900);
  assert.equal(byId.get('sq_11_bastiao_arquitetos').rewardDust, 320);
  assert.equal(byId.get('sq_11_bastiao_arquitetos').rewardGold, 1500);
  assert.equal(byId.get('hm_10_memoria_anu').rewardDust, 350);
  assert.equal(byId.get('hm_10_memoria_anu').rewardGold, 1200);
  assert.equal(byId.get('hm_10_memoria_anu').unlocksLegendaryId, 'quebradora_sistemas');
  assert.equal(byId.get('hm_11_forja_divindade').rewardDust, 600);
  assert.equal(byId.get('hm_11_forja_divindade').rewardGold, 2200);
  assert.ok(sessionCs.includes('sq_10_mina_po_cristal'));
  assert.ok(sessionCs.includes('hm_11_forja_divindade'));
});

test('Ledger único Atos Cósmicos, POST /api/story/reset e DELETE /api/account limpando 14 tabelas', async () => {
  const srv = await startIntegratedServer();
  try {
    const p1 = await registerPlayer(srv.baseUrl, 'LedgerHero1', 'ledger1@planetdiscover.test');
    const p2 = await registerPlayer(srv.baseUrl, 'LedgerHero2', 'ledger2@planetdiscover.test');

    // Conta 1: completa via /api/space/act/complete e tenta re-clamar via /api/cosmic/act/complete
    const s1 = await reqJson(srv.baseUrl, 'POST', '/api/space/act/complete', p1.token, {
      actId: 'cosmic_act_01_orion_ambush',
      playerKills: 8,
      durationSeconds: 90,
    });
    assert.equal(s1.status, 200);
    assert.equal(s1.body.firstTime, true);
    assert.ok(s1.body.rewards.sovereigns > 0);
    const dustAfterFirst = (await reqJson(srv.baseUrl, 'GET', '/api/story/state', p1.token)).body.state.crystalDustEarnedServer;
    assert.equal(dustAfterFirst, s1.body.rewards.crystalDust);

    const c1Dup = await reqJson(srv.baseUrl, 'POST', '/api/cosmic/act/complete', p1.token, {
      actId: 'cosmic_act_01_orion_ambush',
      enemyShipsDestroyed: 15,
    });
    assert.equal(c1Dup.status, 200);
    assert.equal(c1Dup.body.firstClear, false);
    assert.equal(c1Dup.body.rewards.gold, 0);
    assert.equal(c1Dup.body.rewards.dust, 0);
    assert.equal((await reqJson(srv.baseUrl, 'GET', '/api/story/state', p1.token)).body.state.crystalDustEarnedServer, dustAfterFirst);

    // Conta 2: sentido inverso (/api/cosmic/act/complete -> /api/space/act/complete) também paga 1x
    const c2 = await reqJson(srv.baseUrl, 'POST', '/api/cosmic/act/complete', p2.token, {
      actId: 'cosmic_act_01_orion_ambush',
      enemyShipsDestroyed: 5,
    });
    assert.equal(c2.status, 200);
    assert.equal(c2.body.firstClear, true);
    const s2Dup = await reqJson(srv.baseUrl, 'POST', '/api/space/act/complete', p2.token, {
      actId: 'cosmic_act_01_orion_ambush',
      playerKills: 12,
    });
    assert.equal(s2Dup.status, 200);
    assert.equal(s2Dup.body.firstTime, false);
    assert.equal(s2Dup.body.rewards.sovereigns, 0);

    // Popula tabelas de campanha/habitats/bounties/conquest/diárias para p1
    await reqJson(srv.baseUrl, 'POST', '/api/story/chapter/sync', p1.token, { chapterIndex: 0, currentChapterProgress: 1, puzzleSolved: true });
    await reqJson(srv.baseUrl, 'POST', '/api/story/chapter/complete', p1.token, { chapterId: 'anu_00_prologo', stance: 3 });
    await reqJson(srv.baseUrl, 'POST', '/api/quests/side/accept', p1.token, { questId: 'sq_class_luminar' });
    await reqJson(srv.baseUrl, 'POST', '/api/phases/planet_fenda_destrocos/progress', p1.token, { progressSerialized: 'v1|intro=1', completed: false });
    await reqJson(srv.baseUrl, 'POST', '/api/story/crew-scene/watch', p1.token, { sceneId: 'scene_01_hangar_anu' });
    await reqJson(srv.baseUrl, 'POST', '/api/world/habitats/discover', p1.token, { planetKey: 'khar_dun', habitatId: 'hab_reset_01', xpReward: 99999, dustReward: 99999 });
    await reqJson(srv.baseUrl, 'POST', '/api/world/shrines/read', p1.token, { planetKey: 'khar_dun', shrineId: 'shrine_reset_01' });
    const bList = await reqJson(srv.baseUrl, 'GET', '/api/space/bounties?pilotLevel=10&chapterOrder=0', p1.token);
    await reqJson(srv.baseUrl, 'POST', '/api/space/bounties/accept', p1.token, { bountyId: bList.body.bounties[0].bountyId });
    await reqJson(srv.baseUrl, 'POST', '/api/conquest/clear-orbit', p1.token, { planetId: 'planet_terra_verde', heroLevel: 1 });
    await reqJson(srv.baseUrl, 'GET', '/api/dailies/today', p1.token);
    const habCheck = await reqJson(srv.baseUrl, 'GET', '/api/world/habitats', p1.token);
    assert.equal(habCheck.body.discoveredHabitats[0].xpReward, HABITAT_DISCOVERY_XP_REWARD);
    assert.equal(habCheck.body.discoveredHabitats[0].dustReward, HABITAT_DISCOVERY_DUST_REWARD);

    // POST /api/story/reset limpa campanha sem colisão 409 ao re-completar Prólogo!
    const resetRes = await reqJson(srv.baseUrl, 'POST', '/api/story/reset', p1.token);
    assert.equal(resetRes.status, 200);
    assert.equal(resetRes.body.reset, true);
    assert.equal(resetRes.body.state.currentChapterIndex, 0);
    assert.deepEqual(resetRes.body.state.completedChapterIds, []);
    assert.deepEqual(resetRes.body.state.completedCosmicActIds, []);

    await reqJson(srv.baseUrl, 'POST', '/api/story/chapter/sync', p1.token, { chapterIndex: 0, currentChapterProgress: 1, puzzleSolved: true });
    const reComplete = await reqJson(srv.baseUrl, 'POST', '/api/story/chapter/complete', p1.token, { chapterId: 'anu_00_prologo', stance: 3 });
    assert.equal(reComplete.status, 200);

    // Re-popula todas as 14 tabelas para validar DELETE /api/account
    srv.db.prepare("INSERT OR REPLACE INTO account_cosmic_acts (account_id, act_id, enemy_ships_destroyed, revealed_body_id, completed_at) VALUES (?, 'cosmic_act_01_orion_ambush', 3, 'hub_planetary_mothership', '2026-12-28T12:00:00Z')").run(p1.accountId);
    srv.db.prepare("INSERT OR REPLACE INTO account_daily_chest_claims (account_id, utc_day, streak_days, dust_awarded, gold_awarded, claimed_at) VALUES (?, '2026-12-28', 1, 165, 500, '2026-12-28T12:00:00Z')").run(p1.accountId);
    await reqJson(srv.baseUrl, 'POST', '/api/space/act/complete', p1.token, { actId: 'cosmic_act_01_orion_ambush', playerKills: 5 });
    await reqJson(srv.baseUrl, 'GET', '/api/space/bounties?pilotLevel=10&chapterOrder=0', p1.token);
    await reqJson(srv.baseUrl, 'POST', '/api/space/bounties/accept', p1.token, { bountyId: bList.body.bounties[0].bountyId });
    await reqJson(srv.baseUrl, 'POST', '/api/conquest/clear-orbit', p1.token, { planetId: 'planet_terra_verde', heroLevel: 1 });
    await reqJson(srv.baseUrl, 'POST', '/api/world/habitats/discover', p1.token, { planetKey: 'khar_dun', habitatId: 'hab_del_01' });
    await reqJson(srv.baseUrl, 'POST', '/api/world/shrines/read', p1.token, { planetKey: 'khar_dun', shrineId: 'shrine_del_01' });
    await reqJson(srv.baseUrl, 'POST', '/api/story/crew-scene/watch', p1.token, { sceneId: 'scene_01_hangar_anu' });
    await reqJson(srv.baseUrl, 'POST', '/api/phases/planet_fenda_destrocos/progress', p1.token, { progressSerialized: 'v1|intro=1' });
    await reqJson(srv.baseUrl, 'POST', '/api/quests/side/accept', p1.token, { questId: 'sq_class_luminar' });

    const del = await reqJson(srv.baseUrl, 'DELETE', '/api/account', p1.token, { password: p1.password });
    assert.equal(del.status, 200);
    assert.equal(del.body.purgedCampaignTables, 14);

    const all14 = [
      'account_story_progress',
      'account_anchor_fates',
      'account_quest_progress',
      'account_daily_missions',
      'account_daily_chest_claims',
      'account_cosmic_acts',
      'account_phase_progress',
      'account_crew_scenes',
      'player_planet_conquests',
      'player_cosmic_acts',
      'player_space_bounties',
      'player_space_bounty_quotes',
      'account_habitat_discoveries',
      'account_lore_shrines',
    ];
    for (const tbl of all14) {
      const n = srv.db.prepare(`SELECT COUNT(*) AS c FROM ${tbl} WHERE account_id = ?`).get(p1.accountId).c;
      assert.equal(n, 0, `Sobrou registro órfão na tabela ${tbl} após DELETE /api/account`);
    }
    // Dados da conta 2 permanecem intactos
    const p2Acts = srv.db.prepare('SELECT COUNT(*) AS c FROM player_cosmic_acts WHERE account_id = ?').get(p2.accountId).c;
    assert.equal(p2Acts, 1);
  } finally {
    await srv.close();
  }
});

test('Anti-cheat: completeBounty usa tempo real, planet_conquest cruza saves e exige duração, rotas legadas protegidas e schema consistente', async () => {
  const srv = await startIntegratedServer();
  try {
    const p = await registerPlayer(srv.baseUrl, 'GuardTester', 'guard@planetdiscover.test');
    srv.db.prepare('INSERT INTO saves (account_id, slot, data, version, size_bytes, updated_at, hero_level) VALUES (?, ?, ?, 1, 2, ?, 10)')
      .run(p.accountId, 'slot_1', '{}', '2026-12-28T12:00:00Z');

    // planet_conquest: cruza heroLevel com saves (10 + 5 grace = 15) -> bloqueia eclipse (85) e exige duração >= 5s
    const spoofOrbit = await reqJson(srv.baseUrl, 'POST', '/api/conquest/clear-orbit', p.token, {
      planetId: 'planet_eclipse',
      heroLevel: 99,
    });
    assert.equal(spoofOrbit.status, 403);
    assert.equal(spoofOrbit.body.code, 'level_required');

    await reqJson(srv.baseUrl, 'POST', '/api/conquest/clear-orbit', p.token, { planetId: 'planet_terra_verde', heroLevel: 10 });
    const missingNonce = await reqJson(srv.baseUrl, 'POST', '/api/conquest/report-battle', p.token, {
      planetId: 'planet_terra_verde',
      won: true,
      heroLevel: 10,
      durationSeconds: 60,
    });
    assert.equal(missingNonce.status, 422);
    assert.equal(missingNonce.body.code, 'battle_id_required');

    const startRes = await reqJson(srv.baseUrl, 'POST', '/api/conquest/start-battle', p.token, {
      planetId: 'planet_terra_verde',
      heroLevel: 10,
    });
    assert.equal(startRes.status, 200);
    const fastWin = await reqJson(srv.baseUrl, 'POST', '/api/conquest/report-battle', p.token, {
      planetId: 'planet_terra_verde',
      won: true,
      heroLevel: 10,
      battleId: startRes.body.battleId,
      durationSeconds: 999,
    });
    assert.equal(fastWin.status, 422);
    assert.equal(fastWin.body.code, 'battle_too_fast');

    // completeBounty rejeita elapsedSeconds forjado no cliente se tempo real < 5s
    const bList = await reqJson(srv.baseUrl, 'GET', '/api/space/bounties?pilotLevel=99&chapterOrder=0', p.token);
    assert.equal(bList.body.pilotLevel, 15);
    const bId = bList.body.bounties[0].bountyId;
    await reqJson(srv.baseUrl, 'POST', '/api/space/bounties/accept', p.token, { bountyId: bId });
    const fakeFastBounty = await reqJson(srv.baseUrl, 'POST', '/api/space/bounties/complete', p.token, {
      bountyId: bId,
      success: true,
      elapsedSeconds: 999,
    });
    assert.equal(fakeFastBounty.status, 422);
    assert.equal(fakeFastBounty.body.code, 'bounty_too_fast');
    srv.advanceSeconds(6);
    const okBounty = await reqJson(srv.baseUrl, 'POST', '/api/space/bounties/complete', p.token, {
      bountyId: bId,
      success: true,
      elapsedSeconds: 0,
    });
    assert.equal(okBounty.status, 200);
    assert.equal(okBounty.body.elapsedSeconds, 6);

    // Rotas legadas protegidas (sem PD_ENABLE_DEV_ROUTES=1)
    assert.equal((await reqJson(srv.baseUrl, 'POST', '/api/checkpoint/save', null, { accountId: p.accountId })).status, 401);
    assert.equal((await reqJson(srv.baseUrl, 'POST', '/api/checkpoint/respawn', null, { accountId: p.accountId })).status, 401);
    assert.equal((await reqJson(srv.baseUrl, 'GET', `/api/db/account/${p.accountId}`)).status, 401);
    assert.equal((await reqJson(srv.baseUrl, 'GET', '/api/security/audit')).status, 403);
    assert.equal((await reqJson(srv.baseUrl, 'GET', `/api/cloud/save/${p.accountId}`)).status, 401);
    assert.equal((await reqJson(srv.baseUrl, 'GET', '/api/db/account/other_acc', p.token)).status, 403);

    // server.mjs não possui rota duplicada GET /api/codex/story
    const serverSrc = readRepoFile('Server/server.mjs');
    assert.ok(!serverSrc.includes("req.method === 'GET' && pathname === '/api/codex/story'"), 'server.mjs não deve duplicar GET /api/codex/story');
    assert.ok(!serverSrc.includes('getFullStoryCodexSummary'), 'server.mjs não deve chamar getFullStoryCodexSummary diretamente');

    // database_schema.sql possui player_space_bounty_quotes e colunas reais de accounts
    const schemaSql = readRepoFile('Server/database_schema.sql');
    assert.ok(schemaSql.includes('CREATE TABLE IF NOT EXISTS player_space_bounty_quotes'));
    for (const col of ['username_norm', 'password_hash', 'email', 'steam_id', 'created_at', 'updated_at']) {
      assert.ok(schemaSql.includes(col), `Coluna real de accounts ausente em database_schema.sql: ${col}`);
    }

    // game_database.mjs chaves alinhadas entre init e upsert
    const gdb = createCompleteGameDatabase();
    const storyUp = gdb.upsertStoryAndPlanetaryBase('acc_align', { currentStoryChapter: 2 });
    assert.equal(storyUp.storyAndPlanetaryBase.currentStoryChapter, 2);
    assert.ok('sovereignSacrificeCarrier' in storyUp.storyAndPlanetaryBase);
    assert.ok('solvedPuzzlesJson' in storyUp.storyAndPlanetaryBase);
    assert.ok('baseBuildingsJson' in storyUp.storyAndPlanetaryBase);
    assert.ok(!('currentChapterIndex' in storyUp.storyAndPlanetaryBase));

    const cosUp = gdb.upsertCosmic4LayersAndPlanets('acc_align', { activeCosmicLayer: 2 });
    assert.equal(cosUp.cosmic4LayersAndPlanets.activeCosmicLayer, 2);
    assert.ok('visitedPlanetsJson' in cosUp.cosmic4LayersAndPlanets);
    assert.ok('completedQuests2Json' in cosUp.cosmic4LayersAndPlanets);
    assert.ok(!('visitedPlanetIds' in cosUp.cosmic4LayersAndPlanets));
  } finally {
    await srv.close();
  }
});
