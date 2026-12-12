import test from 'node:test';
import assert from 'node:assert/strict';
import { createAccountHttpHandler, createAccountStore, openAccountDatabase } from '../account_store.mjs';
import { createSocialHttpHandler, createSocialStore } from '../social_chat_clans.mjs';
import {
  CLAN_FACTION_SYNERGY_MULTIPLIER,
  createFactionConflictHttpHandler,
  createFactionConflictStore,
  ensureFactionConflictSchema,
  WAR_WIN_POINTS_REWARD,
  WAR_WIN_XP_REWARD,
} from '../faction_conflict.mjs';
import { createMatchApp, createPvPServerState } from '../server.mjs';

async function startConflictServer({ nowFn = () => Date.now(), seedStarterClans = false, switchCooldownMs = 60_000 } = {}) {
  const db = openAccountDatabase(':memory:');
  const accountStore = createAccountStore(db);
  const socialStore = createSocialStore(db, { now: nowFn, seedStarterClans });
  const conflictStore = createFactionConflictStore(db, {
    now: nowFn,
    factionSwitchCooldownMs: switchCooldownMs,
    clanFactionCooldownMs: switchCooldownMs,
  });
  const accountHandler = createAccountHttpHandler(accountStore);
  const socialHandler = createSocialHttpHandler(accountStore, socialStore);
  const factionConflictHandler = createFactionConflictHttpHandler(accountStore, conflictStore);
  const app = createMatchApp(createPvPServerState(), async () => {}, {
    accountHandler,
    socialHandler,
    factionConflictHandler,
  });
  await new Promise((resolve) => app.listen(0, '127.0.0.1', resolve));
  const { port } = app.address();
  const baseUrl = `http://127.0.0.1:${port}`;
  return {
    db,
    baseUrl,
    conflictStore,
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

test('Starter clans seed cleanly and players can immediately join [NOVA] without 404', async () => {
  const srv = await startConflictServer({ seedStarterClans: true });
  try {
    const p1 = await registerPlayer(srv.baseUrl, 'ExplorerNova', 'exp1@planetdiscover.test');

    const list = await reqJson(srv.baseUrl, 'GET', '/api/clans', p1.token);
    assert.equal(list.status, 200);
    assert.equal(list.body.clans.length, 5);
    const nova = list.body.clans.find((c) => c.tag === 'NOVA');
    assert.ok(nova, 'Starter clan [NOVA] deve existir');
    assert.equal(nova.factionId, 'aqua_guild');

    const joined = await reqJson(srv.baseUrl, 'POST', `/api/clans/${nova.clanId}/join`, p1.token, {
      heroName: 'ExplorerNova',
      heroLevel: 15,
    });
    assert.equal(joined.status, 200);
    assert.equal(joined.body.inClan, true);
    assert.equal(joined.body.clan.tag, 'NOVA');

    const filtered = await reqJson(srv.baseUrl, 'GET', '/api/clans?factionId=aqua_guild', p1.token);
    assert.equal(filtered.status, 200);
    assert.equal(filtered.body.clans.length, 1);
    assert.equal(filtered.body.clans[0].tag, 'NOVA');
  } finally {
    await srv.close();
  }
});

test('Faction Conflict: pledge, switch cooldown, clan synergy (+25%), sector capture & global broadcast', async () => {
  let fakeNow = Date.parse('2026-12-12T12:00:00Z');
  const srv = await startConflictServer({ nowFn: () => fakeNow, switchCooldownMs: 30 * 60 * 1000 });
  try {
    // Public overview works unauthenticated
    const pubOv = await reqJson(srv.baseUrl, 'GET', '/api/factions/overview');
    assert.equal(pubOv.status, 200);
    assert.equal(pubOv.body.factions.length, 5);
    assert.equal(pubOv.body.sectors.length, 6);

    // Unauthenticated pledge rejected
    const unauthPledge = await reqJson(srv.baseUrl, 'POST', '/api/factions/pledge', null, { factionId: 'pyro_forge' });
    assert.equal(unauthPledge.status, 401);

    const p1 = await registerPlayer(srv.baseUrl, 'IgnisCommander', 'ignis@planetdiscover.test');

    // Pledge to pyro_forge
    const pledge1 = await reqJson(srv.baseUrl, 'POST', '/api/factions/pledge', p1.token, {
      factionId: 'pyro_forge',
      heroName: 'IgnisCommander',
    });
    assert.equal(pledge1.status, 200);
    assert.equal(pledge1.body.playerProfile.hasPledged, true);
    assert.equal(pledge1.body.playerProfile.factionId, 'pyro_forge');

    // First switch succeeds, immediate second switch blocked by cooldown
    const sw1 = await reqJson(srv.baseUrl, 'POST', '/api/factions/pledge', p1.token, { factionId: 'crystal_conclave' });
    assert.equal(sw1.status, 200);
    const sw2 = await reqJson(srv.baseUrl, 'POST', '/api/factions/pledge', p1.token, { factionId: 'pyro_forge' });
    assert.equal(sw2.status, 429);
    assert.equal(sw2.body.code, 'faction_switch_cooldown');

    // Advance time past cooldown and switch back to pyro_forge
    fakeNow += 35 * 60 * 1000;
    const sw3 = await reqJson(srv.baseUrl, 'POST', '/api/factions/pledge', p1.token, { factionId: 'pyro_forge' });
    assert.equal(sw3.status, 200);

    // Create clan aligned with pyro_forge -> activates +25% Clan-Faction Synergy!
    const clanRes = await reqJson(srv.baseUrl, 'POST', '/api/clans', p1.token, {
      name: 'Guarda Vulcânica',
      tag: 'VULC',
      factionId: 'pyro_forge',
      heroName: 'IgnisCommander',
      heroLevel: 40,
    });
    assert.equal(clanRes.status, 201);
    assert.equal(clanRes.body.clan.factionId, 'pyro_forge');

    // Contribute to neutral sector_aether_citadel (captureThreshold = 1200)
    // Supply drop of 2000 Sovereigns -> floor(2000/5)=400 capped to 350 -> * 1.25 = 438 influence per drop!
    const c1 = await reqJson(srv.baseUrl, 'POST', '/api/factions/sectors/sector_aether_citadel/contribute', p1.token, {
      actionType: 'supply_drop',
      sovereignsAmount: 2000,
      heroName: 'IgnisCommander',
    });
    assert.equal(c1.status, 200);
    assert.equal(c1.body.contribution.clanSynergyApplied, true);
    assert.equal(c1.body.contribution.influenceDelta, Math.round(350 * CLAN_FACTION_SYNERGY_MULTIPLIER));
    assert.equal(c1.body.contribution.sectorCaptured, false);

    // Two more supply drops push total to 438 * 3 = 1314 >= 1200 -> CAPTURES sector_aether_citadel!
    await reqJson(srv.baseUrl, 'POST', '/api/factions/sectors/sector_aether_citadel/contribute', p1.token, {
      actionType: 'supply_drop',
      sovereignsAmount: 2000,
      heroName: 'IgnisCommander',
    });
    const c3 = await reqJson(srv.baseUrl, 'POST', '/api/factions/sectors/sector_aether_citadel/contribute', p1.token, {
      actionType: 'supply_drop',
      sovereignsAmount: 2000,
      heroName: 'IgnisCommander',
    });
    assert.equal(c3.status, 200);
    assert.equal(c3.body.contribution.sectorCaptured, true);
    assert.equal(c3.body.updatedSector.controllingFactionId, 'pyro_forge');
    assert.equal(c3.body.updatedSector.controllingClanTag, 'VULC');
    assert.equal(c3.body.playerProfile.sectorsCaptured, 1);

    // Verify clan territories_held & warPoints & activity log updated + global chat broadcast posted
    const myClan = await reqJson(srv.baseUrl, 'GET', '/api/clans/me', p1.token);
    assert.equal(myClan.body.clan.territoriesHeld, 1);
    assert.ok(myClan.body.clan.warPoints >= 250);

    const activity = await reqJson(srv.baseUrl, 'GET', '/api/clans/activity', p1.token);
    assert.equal(activity.status, 200);
    assert.ok(activity.body.activities.some((a) => a.eventType === 'sector_captured'));

    const globalChat = await reqJson(srv.baseUrl, 'GET', '/api/chat/messages?channel=chat&sinceId=0', p1.token);
    assert.ok(globalChat.body.messages.some((m) => m.isSystem && m.message.includes('SETOR CONQUISTADO')));

    // Leaderboard reflects commander & clan rankings
    const lb = await reqJson(srv.baseUrl, 'GET', '/api/factions/leaderboard', p1.token);
    assert.equal(lb.status, 200);
    assert.equal(lb.body.clans[0].tag, 'VULC');
    assert.equal(lb.body.commanders[0].heroName, 'IgnisCommander');
  } finally {
    await srv.close();
  }
});

test('Clan Wars: declare, wager escrow, active war faction lock, score resolution & payout', async () => {
  let fakeNow = Date.parse('2026-12-12T15:00:00Z');
  const srv = await startConflictServer({ nowFn: () => fakeNow });
  try {
    const pA = await registerPlayer(srv.baseUrl, 'AlphaLeader', 'alpha@planetdiscover.test');
    const pB = await registerPlayer(srv.baseUrl, 'BetaLeader', 'beta@planetdiscover.test');

    const clanA = (await reqJson(srv.baseUrl, 'POST', '/api/clans', pA.token, {
      name: 'Legião Alpha',
      tag: 'ALPH',
      factionId: 'terran_union',
      heroName: 'AlphaLeader',
    })).body.clan;

    const clanB = (await reqJson(srv.baseUrl, 'POST', '/api/clans', pB.token, {
      name: 'Corsários Beta',
      tag: 'BETA',
      factionId: 'nomad_freefolk',
      heroName: 'BetaLeader',
    })).body.clan;

    // Fund both treasuries with 2000 Sovereigns
    await reqJson(srv.baseUrl, 'POST', '/api/clans/donate', pA.token, { amount: 2000 });
    await reqJson(srv.baseUrl, 'POST', '/api/clans/donate', pB.token, { amount: 2000 });

    // Wager above treasury rejected
    const badWager = await reqJson(srv.baseUrl, 'POST', '/api/clans/wars/declare', pA.token, {
      defenderClanId: clanB.clanId,
      wagerSovereigns: 9000,
    });
    assert.equal(badWager.status, 400);
    assert.equal(badWager.body.code, 'insufficient_treasury');

    // Declare valid war (wager 1000, target 200)
    const decl = await reqJson(srv.baseUrl, 'POST', '/api/clans/wars/declare', pA.token, {
      defenderClanId: clanB.clanId,
      wagerSovereigns: 1000,
      targetScore: 200,
      durationHours: 12,
    });
    assert.equal(decl.status, 201);
    assert.equal(decl.body.war.status, 'pending');
    const warId = decl.body.war.warId;

    // Attacker cannot accept own war
    const selfAccept = await reqJson(srv.baseUrl, 'POST', `/api/clans/wars/${warId}/respond`, pA.token, { accept: true });
    assert.equal(selfAccept.status, 403);
    assert.equal(selfAccept.body.code, 'not_defender');

    // Defender accepts -> 1000 escrowed from both treasuries (leaving 1000 each)
    const acc = await reqJson(srv.baseUrl, 'POST', `/api/clans/wars/${warId}/respond`, pB.token, { accept: true });
    assert.equal(acc.status, 200);
    assert.equal(acc.body.war.status, 'active');

    const aMid = (await reqJson(srv.baseUrl, 'GET', '/api/clans/me', pA.token)).body.clan;
    const bMid = (await reqJson(srv.baseUrl, 'GET', '/api/clans/me', pB.token)).body.clan;
    assert.equal(aMid.treasurySovereigns, 1000);
    assert.equal(bMid.treasurySovereigns, 1000);

    // Changing clan faction is locked during active war
    const facLock = await reqJson(srv.baseUrl, 'POST', '/api/clans/faction', pA.token, { factionId: 'aqua_guild' });
    assert.equal(facLock.status, 409);
    assert.equal(facLock.body.code, 'active_war_lock');

    // Score points until Alpha wins (2 x pvp_win = 115 + 115 = 230 >= 200)
    const s1 = await reqJson(srv.baseUrl, 'POST', `/api/clans/wars/${warId}/score`, pA.token, { actionType: 'pvp_win' });
    assert.equal(s1.status, 200);
    assert.equal(s1.body.warFinished, false);
    assert.equal(s1.body.war.attackerScore, 115);

    const s2 = await reqJson(srv.baseUrl, 'POST', `/api/clans/wars/${warId}/score`, pA.token, { actionType: 'pvp_win' });
    assert.equal(s2.status, 200);
    assert.equal(s2.body.warFinished, true);
    assert.equal(s2.body.winnerClanId, clanA.clanId);
    assert.equal(s2.body.war.status, 'finished');

    // Winner receives 2x wager (1000 + 2000 = 3000) + warWins=1 + warPoints + XP!
    const aAfter = (await reqJson(srv.baseUrl, 'GET', '/api/clans/me', pA.token)).body.clan;
    const bAfter = (await reqJson(srv.baseUrl, 'GET', '/api/clans/me', pB.token)).body.clan;
    assert.equal(aAfter.treasurySovereigns, 3000);
    assert.equal(aAfter.warWins, 1);
    assert.equal(aAfter.warPoints, WAR_WIN_POINTS_REWARD);
    assert.equal(aAfter.xp, 2000 + WAR_WIN_XP_REWARD);
    assert.equal(bAfter.treasurySovereigns, 1000);
    assert.equal(bAfter.warLosses, 1);

    // Now that war ended, Alpha leader can align clan to another faction
    const facOk = await reqJson(srv.baseUrl, 'POST', '/api/clans/faction', pA.token, { factionId: 'aqua_guild' });
    assert.equal(facOk.status, 200);
    assert.equal(facOk.body.factionId, 'aqua_guild');
  } finally {
    await srv.close();
  }
});

test('Expired clan war with tie score refunds escrowed wager cleanly', async () => {
  let fakeNow = Date.parse('2026-12-12T18:00:00Z');
  const srv = await startConflictServer({ nowFn: () => fakeNow });
  try {
    const pA = await registerPlayer(srv.baseUrl, 'TieLeaderA', 'tiea@planetdiscover.test');
    const pB = await registerPlayer(srv.baseUrl, 'TieLeaderB', 'tieb@planetdiscover.test');

    await reqJson(srv.baseUrl, 'POST', '/api/clans', pA.token, { name: 'Ordem Tie A', tag: 'TIEA', heroName: 'TieLeaderA' });
    const clanB = (await reqJson(srv.baseUrl, 'POST', '/api/clans', pB.token, { name: 'Ordem Tie B', tag: 'TIEB', heroName: 'TieLeaderB' })).body.clan;

    await reqJson(srv.baseUrl, 'POST', '/api/clans/donate', pA.token, { amount: 1500 });
    await reqJson(srv.baseUrl, 'POST', '/api/clans/donate', pB.token, { amount: 1500 });

    const decl = await reqJson(srv.baseUrl, 'POST', '/api/clans/wars/declare', pA.token, {
      defenderClanId: clanB.clanId,
      wagerSovereigns: 500,
      targetScore: 1000,
      durationHours: 2,
    });
    const warId = decl.body.war.warId;
    await reqJson(srv.baseUrl, 'POST', `/api/clans/wars/${warId}/respond`, pB.token, { accept: true });

    // Advance 3 hours so war expires at 0 x 0 tie
    fakeNow += 3 * 3600 * 1000;
    const wars = await reqJson(srv.baseUrl, 'GET', '/api/clans/wars', pA.token);
    assert.equal(wars.status, 200);
    assert.equal(wars.body.wars[0].status, 'finished');
    assert.equal(wars.body.wars[0].winnerClanId, '');

    const aAfter = (await reqJson(srv.baseUrl, 'GET', '/api/clans/me', pA.token)).body.clan;
    const bAfter = (await reqJson(srv.baseUrl, 'GET', '/api/clans/me', pB.token)).body.clan;
    assert.equal(aAfter.treasurySovereigns, 1500);
    assert.equal(bAfter.treasurySovereigns, 1500);
  } finally {
    await srv.close();
  }
});

test('Additive migration on legacy clans table preserves existing clans with default faction', () => {
  const db = openAccountDatabase(':memory:');
  try {
    const ts = new Date().toISOString();
    db.prepare(`
      INSERT INTO accounts (id, username, username_norm, display_name, password_hash, created_at, updated_at)
      VALUES ('acc_legacy', 'legacy', 'legacy', 'LegacyHero', '!hash', ?, ?)
    `).run(ts, ts);

    // Simulate old clans table before faction_conflict columns existed
    db.exec(`
      CREATE TABLE clans (
        id TEXT PRIMARY KEY,
        name TEXT NOT NULL,
        name_norm TEXT NOT NULL UNIQUE,
        tag TEXT NOT NULL,
        tag_norm TEXT NOT NULL UNIQUE,
        emblem_id TEXT NOT NULL DEFAULT 'crest_clan_solar_crown',
        accent_hex TEXT NOT NULL DEFAULT '#38E8FF',
        description TEXT NOT NULL DEFAULT '',
        motd TEXT NOT NULL DEFAULT '',
        recruitment_mode TEXT NOT NULL DEFAULT 'open',
        level INTEGER NOT NULL DEFAULT 1,
        xp INTEGER NOT NULL DEFAULT 0,
        treasury_sovereigns INTEGER NOT NULL DEFAULT 0,
        max_members INTEGER NOT NULL DEFAULT 30,
        leader_account_id TEXT NOT NULL REFERENCES accounts(id),
        created_at TEXT NOT NULL,
        updated_at TEXT NOT NULL
      );
    `);
    db.prepare(`
      INSERT INTO clans (id, name, name_norm, tag, tag_norm, leader_account_id, created_at, updated_at)
      VALUES ('clan_old_1', 'Veteranos Antigos', 'veteranos antigos', 'VET', 'VET', 'acc_legacy', ?, ?)
    `).run(ts, ts);

    ensureFactionConflictSchema(db);
    const row = db.prepare(`SELECT * FROM clans WHERE id = 'clan_old_1'`).get();
    assert.equal(row.name, 'Veteranos Antigos');
    assert.equal(row.faction_id, 'terran_union');
    assert.equal(row.war_points, 0);
    assert.equal(row.territories_held, 0);
  } finally {
    db.close();
  }
});
