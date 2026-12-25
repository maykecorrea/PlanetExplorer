import test from 'node:test';
import assert from 'node:assert/strict';
import { createAccountHttpHandler, createAccountStore, openAccountDatabase } from '../account_store.mjs';
import { OFFICIAL_CHECKPOINT_DISCS } from '../game_database.mjs';
import { createStoryProgressionHttpHandler, createStoryProgressionStore, getUtcDayString } from '../story_progression.mjs';
import { createMatchApp, createPvPServerState } from '../server.mjs';

async function startStoryTestServer() {
  let fakeNowMs = Date.parse('2026-12-25T12:00:00Z');
  const db = openAccountDatabase(':memory:');
  const accountStore = createAccountStore(db);
  const storyStore = createStoryProgressionStore(db, { now: () => fakeNowMs });
  const accountHandler = createAccountHttpHandler(accountStore);
  const storyProgressionHandler = createStoryProgressionHttpHandler(accountStore, storyStore, {
    limiter: { hit: () => ({ allowed: true }) },
  });
  const app = createMatchApp(createPvPServerState(), async () => {}, {
    accountHandler,
    storyProgressionHandler,
    accountStore,
    storyProgressionStore: storyStore,
  });

  await new Promise((resolve) => app.listen(0, '127.0.0.1', resolve));
  const { port } = app.address();
  const baseUrl = `http://127.0.0.1:${port}`;
  return {
    baseUrl,
    storyStore,
    advanceDays: (days) => { fakeNowMs += Math.round(days * 86400 * 1000); },
    nowMs: () => fakeNowMs,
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
  assert.equal(r.status, 201, `register ${username} failed: ${JSON.stringify(r.body)}`);
  return { accountId: r.body.account.accountId, token: r.body.token, username };
}

test('Codex público (/api/codex/story) e 19 discos de checkpoint oficiais', async () => {
  const srv = await startStoryTestServer();
  try {
    assert.equal(OFFICIAL_CHECKPOINT_DISCS.length, 19);
    const discIds = new Set(OFFICIAL_CHECKPOINT_DISCS.map((d) => d.discId));
    for (const id of [
      'disc_11_ferrum_ix_refinery',
      'disc_12_no_zero_metronome',
      'disc_13_miragem_cloister',
      'disc_14_selva_vyr_spores',
      'disc_15_fenda_destrocos_hub',
      'disc_16_eclipse_sanctuary',
      'disc_17_mar_nevoa_convoy',
      'disc_18_coracao_anu_throne',
      'disc_19_porto_livre_anu',
    ]) {
      assert.ok(discIds.has(id), `Disco oficial ausente: ${id}`);
    }

    const codex = await reqJson(srv.baseUrl, 'GET', '/api/codex/story');
    assert.equal(codex.status, 200);
    assert.equal(codex.body.ok, true);
    assert.equal(codex.body.chaptersCount, 12);
    assert.equal(codex.body.swordFragmentsCount, 7);
    assert.equal(codex.body.anchorNpcsCount, 11);
    assert.equal(codex.body.sideQuestsCount, 26);
    assert.equal(codex.body.dailyTemplatesCount, 12);
    assert.equal(codex.body.planetaryQuestsCount, 22);
    assert.equal(codex.body.pioneerQuestsCount, 5);
    assert.equal(codex.body.cosmicActsCount, 10);
    assert.equal(codex.body.crewScenesCount, 14);
    assert.equal(codex.body.totalQuestsCataloged, 77);
  } finally {
    await srv.close();
  }
});

test('História Principal HTTP: auth 401, anti-skip, anti-enigma, Memorial vs Salvos, Troca Angelica, Monumento e anti-dupe', async () => {
  const srv = await startStoryTestServer();
  try {
    // 1. Auth 401 em rotas protegidas
    assert.equal((await reqJson(srv.baseUrl, 'GET', '/api/story/state')).status, 401);
    assert.equal((await reqJson(srv.baseUrl, 'GET', '/api/quests/state')).status, 401);
    assert.equal((await reqJson(srv.baseUrl, 'GET', '/api/dailies/today')).status, 401);

    const p = await registerPlayer(srv.baseUrl, 'ChronicleHero', 'chronicle@planetdiscover.test');

    // 2. Anti-skip em sync e complete
    const skipSync = await reqJson(srv.baseUrl, 'POST', '/api/story/chapter/sync', p.token, { chapterIndex: 2 });
    assert.equal(skipSync.status, 409);
    assert.equal(skipSync.body.code, 'chapter_skip_forbidden');

    const skipComplete = await reqJson(srv.baseUrl, 'POST', '/api/story/chapter/complete', p.token, {
      chapterId: 'anu_02_vael_mora',
      stance: 1,
    });
    assert.equal(skipComplete.status, 409);
    assert.equal(skipComplete.body.code, 'previous_chapter_required');

    // 3. Anti-enigma para Terceira Via (stance 3 sem puzzleSolved)
    const badThirdWay = await reqJson(srv.baseUrl, 'POST', '/api/story/chapter/stance', p.token, { stance: 3 });
    assert.equal(badThirdWay.status, 422);
    assert.equal(badThirdWay.body.code, 'enigma_required');

    // 4. Prólogo com Terceira Via após resolver enigma
    const sync0 = await reqJson(srv.baseUrl, 'POST', '/api/story/chapter/sync', p.token, {
      chapterIndex: 0,
      currentChapterProgress: 1,
      puzzleSolved: true,
    });
    assert.equal(sync0.status, 200);
    const st0 = await reqJson(srv.baseUrl, 'POST', '/api/story/chapter/stance', p.token, { stance: 3 });
    assert.equal(st0.status, 200);
    const c0 = await reqJson(srv.baseUrl, 'POST', '/api/story/chapter/complete', p.token, {
      chapterId: 'anu_00_prologo',
      stance: 3,
      puzzleSolved: true,
    });
    assert.equal(c0.status, 200);
    assert.equal(c0.body.state.savedAnchors.length, 1);
    assert.equal(c0.body.state.savedAnchors[0].anchor_npc_id, 'npc_toren');

    // Anti-dupe do Prólogo
    const dup0 = await reqJson(srv.baseUrl, 'POST', '/api/story/chapter/complete', p.token, {
      chapterId: 'anu_00_prologo',
      stance: 3,
      puzzleSolved: true,
    });
    assert.equal(dup0.status, 409);
    assert.equal(dup0.body.code, 'already_completed');

    // 5. Cap. I — Compaixão salva Ferreiro Mako e concede Fragmento 1/7 + Korr
    const c1 = await reqJson(srv.baseUrl, 'POST', '/api/story/chapter/complete', p.token, {
      chapterId: 'anu_01_khar_dun',
      stance: 2,
    });
    assert.equal(c1.status, 200);
    assert.equal(c1.body.state.swordFragmentsCollected, 1);
    assert.ok(c1.body.state.recruitedLegendaryIds.includes('grao_arquiteto_lamina'));
    assert.ok(c1.body.state.savedAnchors.some((a) => a.anchor_npc_id === 'npc_mako'));

    // 6. Cap. II — Atalho mata Escudeiro Lir (Memorial) + troca [Portador] para Angelica Solis
    const c2 = await reqJson(srv.baseUrl, 'POST', '/api/story/chapter/complete', p.token, {
      chapterId: 'anu_02_vael_mora',
      stance: 1,
      bearerChoice: 'bearer_angelica',
    });
    assert.equal(c2.status, 200);
    assert.equal(c2.body.state.swordFragmentsCollected, 2);
    assert.equal(c2.body.state.sovereignSacrificeOccurred, true);
    assert.equal(c2.body.state.playAsAngelicaSolisBearer, true);
    assert.equal(c2.body.state.activeBearerName, 'Angelica Solis (Portadora de ANU)');
    assert.ok(c2.body.state.fallenMemorial.some((a) => a.anchor_npc_id === 'npc_lir'));
    assert.equal(c2.body.state.currentChapterIndex, 3);
  } finally {
    await srv.close();
  }
});

test('Quests (Side/Pioneer/Planetary/Aurea), Cosmos anti-skip, Diárias UTC/Streak, Cenas da Tripulação e Fases', async () => {
  const srv = await startStoryTestServer();
  try {
    const p = await registerPlayer(srv.baseUrl, 'QuestMaster', 'questmaster@planetdiscover.test');

    // Side Quest accept -> incomplete claim 422 -> valid claim -> duplicate 409 + classe liberada
    const acc = await reqJson(srv.baseUrl, 'POST', '/api/quests/side/accept', p.token, { questId: 'sq_class_luminar' });
    assert.equal(acc.status, 200);
    const inc = await reqJson(srv.baseUrl, 'POST', '/api/quests/side/claim', p.token, { questId: 'sq_class_luminar' });
    assert.equal(inc.status, 422);
    assert.equal(inc.body.code, 'objective_incomplete');
    const clm = await reqJson(srv.baseUrl, 'POST', '/api/quests/side/claim', p.token, { questId: 'sq_class_luminar', progress: 2 });
    assert.equal(clm.status, 200);
    assert.equal(clm.body.unlockedClassId, 'luminar');
    const dupSide = await reqJson(srv.baseUrl, 'POST', '/api/quests/side/claim', p.token, { questId: 'sq_class_luminar', progress: 2 });
    assert.equal(dupSide.status, 409);

    // Pioneer + Aurea-Nexo + Planetary (sq_10_mina_po_cristal = 2500 Dust)
    const pio = await reqJson(srv.baseUrl, 'POST', '/api/quests/pioneer/claim', p.token, { questId: 'ch1_first_harvest' });
    assert.equal(pio.status, 200);
    assert.equal((await reqJson(srv.baseUrl, 'POST', '/api/quests/pioneer/claim', p.token, { questId: 'ch1_first_harvest' })).status, 409);

    const aur = await reqJson(srv.baseUrl, 'POST', '/api/quests/aurea/claim', p.token, { contractId: 'ctr_aurea_01_crystal_tithe' });
    assert.equal(aur.status, 200);
    assert.equal((await reqJson(srv.baseUrl, 'POST', '/api/quests/aurea/claim', p.token, { contractId: 'ctr_aurea_01_crystal_tithe' })).status, 409);

    const plProg = await reqJson(srv.baseUrl, 'POST', '/api/quests/planetary/progress', p.token, { questId: 'sq_10_mina_po_cristal' });
    assert.equal(plProg.status, 200);
    const plClaim = await reqJson(srv.baseUrl, 'POST', '/api/quests/planetary/claim', p.token, { questId: 'sq_10_mina_po_cristal' });
    assert.equal(plClaim.status, 200);
    assert.equal(plClaim.body.rewards.dust, 2500);
    assert.equal((await reqJson(srv.baseUrl, 'POST', '/api/quests/planetary/claim', p.token, { questId: 'sq_10_mina_po_cristal' })).status, 409);

    // Cosmic Act anti-skip + first clear
    const badAct = await reqJson(srv.baseUrl, 'POST', '/api/cosmic/act/complete', p.token, { actId: 'cosmic_act_02_cathedral_blockade' });
    assert.equal(badAct.status, 409);
    const act1 = await reqJson(srv.baseUrl, 'POST', '/api/cosmic/act/complete', p.token, {
      actId: 'cosmic_act_01_orion_ambush',
      enemyShipsDestroyed: 10,
    });
    assert.equal(act1.status, 200);
    assert.equal(act1.body.firstClear, true);
    assert.equal(act1.body.revealedBodyId, 'hub_planetary_mothership');

    // Cenas da Tripulação: bloqueada 403, primeira visualização (+15 Pó / +40 JP), revisão sem recompensa
    const lockedScene = await reqJson(srv.baseUrl, 'POST', '/api/story/crew-scene/watch', p.token, { sceneId: 'scene_02_cha_ferrugem' });
    assert.equal(lockedScene.status, 403);
    const firstWatch = await reqJson(srv.baseUrl, 'POST', '/api/story/crew-scene/watch', p.token, { sceneId: 'scene_01_hangar_anu' });
    assert.equal(firstWatch.status, 200);
    assert.equal(firstWatch.body.firstWatch, true);
    assert.equal(firstWatch.body.rewards.dust, 15);
    assert.equal(firstWatch.body.rewards.jp, 40);
    const rewatch = await reqJson(srv.baseUrl, 'POST', '/api/story/crew-scene/watch', p.token, { sceneId: 'scene_01_hangar_anu' });
    assert.equal(rewatch.status, 200);
    assert.equal(rewatch.body.firstWatch, false);
    assert.equal(rewatch.body.rewards.dust, 0);

    // Progresso de fase (Fenda dos Destroços)
    const ph = await reqJson(srv.baseUrl, 'POST', '/api/phases/planet_fenda_destrocos/progress', p.token, {
      progressSerialized: 'v1|intro=1|kieran=1|a=1|b=1|g=1',
      enigmaSolved: true,
      bossDefeated: false,
      dilemmaChoice: 3,
      completed: false,
    });
    assert.equal(ph.status, 200);
    assert.equal(ph.body.enigmaSolved, true);
    const st = await reqJson(srv.baseUrl, 'GET', '/api/story/state', p.token);
    assert.equal(st.body.state.phases.planet_fenda_destrocos.dilemmaChoice, 3);

    // Diárias UTC + Baú 5/5 + Streak (+10%/dia até +50%) + reset após dia perdido
    async function completeAllDailiesToday() {
      const board = await reqJson(srv.baseUrl, 'GET', '/api/dailies/today', p.token);
      assert.equal(board.status, 200);
      assert.equal(board.body.missions.length, 5);
      for (const m of board.body.missions) {
        const pr = await reqJson(srv.baseUrl, 'POST', '/api/dailies/progress', p.token, { templateId: m.templateId, amount: m.target });
        assert.equal(pr.status, 200);
        const cl = await reqJson(srv.baseUrl, 'POST', '/api/dailies/claim', p.token, { templateId: m.templateId });
        assert.equal(cl.status, 200);
        assert.equal((await reqJson(srv.baseUrl, 'POST', '/api/dailies/claim', p.token, { templateId: m.templateId })).status, 409);
      }
      return board.body.utcDay;
    }

    const d1 = await completeAllDailiesToday();
    assert.equal(d1, getUtcDayString(srv.nowMs()));
    const chest1 = await reqJson(srv.baseUrl, 'POST', '/api/dailies/chest/claim', p.token);
    assert.equal(chest1.status, 200);
    assert.equal(chest1.body.streakDays, 1);
    assert.equal(chest1.body.rewards.dust, 165); // 150 * 1.10

    // Avança 1 dia -> streak 2 (+20% = 180)
    srv.advanceDays(1);
    await completeAllDailiesToday();
    const chest2 = await reqJson(srv.baseUrl, 'POST', '/api/dailies/chest/claim', p.token);
    assert.equal(chest2.status, 200);
    assert.equal(chest2.body.streakDays, 2);
    assert.equal(chest2.body.rewards.dust, 180);

    // Avança até streak 6 -> cap em +50% (225)
    for (let k = 3; k <= 6; k++) {
      srv.advanceDays(1);
      await completeAllDailiesToday();
      const ch = await reqJson(srv.baseUrl, 'POST', '/api/dailies/chest/claim', p.token);
      assert.equal(ch.status, 200);
      assert.equal(ch.body.streakDays, k);
      if (k >= 5) assert.equal(ch.body.rewards.dust, 225);
    }

    // Perde 1 dia -> streak volta para 1
    srv.advanceDays(2);
    const afterMiss = await reqJson(srv.baseUrl, 'GET', '/api/dailies/today', p.token);
    assert.equal(afterMiss.body.streakDays, 0);
    await completeAllDailiesToday();
    const chestReset = await reqJson(srv.baseUrl, 'POST', '/api/dailies/chest/claim', p.token);
    assert.equal(chestReset.status, 200);
    assert.equal(chestReset.body.streakDays, 1);
    assert.equal(chestReset.body.rewards.dust, 165);
  } finally {
    await srv.close();
  }
});
