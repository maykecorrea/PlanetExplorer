import test from 'node:test';
import assert from 'node:assert/strict';
import { createAccountHttpHandler, createAccountStore, openAccountDatabase } from '../account_store.mjs';
import { createGroundDropsHttpHandler, createGroundDropsStore } from '../world_ground_drops.mjs';
import { createMatchApp, createPvPServerState } from '../server.mjs';

async function startGroundDropsTestServer(storeOptions = {}) {
  let fakeNowMs = 1_760_000_000_000;
  const db = openAccountDatabase(':memory:');
  const accountStore = createAccountStore(db);
  const groundDropsStore = createGroundDropsStore(db, {
    now: () => fakeNowMs,
    ...storeOptions,
  });
  const accountHandler = createAccountHttpHandler(accountStore);
  const groundDropsHandler = createGroundDropsHttpHandler(accountStore, groundDropsStore);
  const app = createMatchApp(createPvPServerState(), async () => {}, {
    accountHandler,
    groundDropsHandler,
    accountStore,
  });

  await new Promise((resolve) => app.listen(0, '127.0.0.1', resolve));
  const { port } = app.address();
  const baseUrl = `http://127.0.0.1:${port}`;
  return {
    baseUrl,
    groundDropsStore,
    advanceSeconds: (sec) => { fakeNowMs += Math.round(sec * 1000); },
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

test('Ground Drops HTTP: auth, protected historical/pet refusal, and idempotent drop creation', async () => {
  const srv = await startGroundDropsTestServer();
  try {
    const p1 = await registerPlayer(srv.baseUrl, 'DropOwner', 'drop_owner@planetdiscover.test');
    const zoneId = encodeURIComponent(`priv:${p1.accountId}:Scene_KharDun_CenarioA`);

    // 1. Unauthenticated rejected
    const unauth = await reqJson(srv.baseUrl, 'GET', `/api/world/zones/${zoneId}/drops`);
    assert.equal(unauth.status, 401);

    // 2. Protected historical & pet items cannot be dropped
    const hist = await reqJson(srv.baseUrl, 'POST', `/api/world/zones/${zoneId}/drops`, p1.token, {
      itemId: 'relic_cristal_genese_viva',
      quantity: 1,
      sceneName: 'Scene_KharDun_CenarioA',
      isPrivateInstance: true,
    });
    assert.equal(hist.status, 422);
    assert.equal(hist.body.code, 'item_protected');

    const pet = await reqJson(srv.baseUrl, 'POST', `/api/world/zones/${zoneId}/drops`, p1.token, {
      itemId: 'pet_pug',
      quantity: 1,
      sceneName: 'Scene_KharDun_CenarioA',
      isPrivateInstance: true,
    });
    assert.equal(pet.status, 422);
    assert.equal(pet.body.code, 'item_protected');

    // 3. Idempotent drop creation (same idempotencyKey never duplicates!)
    const idem = 'drop-idem-key-001';
    const d1 = await reqJson(srv.baseUrl, 'POST', `/api/world/zones/${zoneId}/drops`, p1.token, {
      itemId: 'eq_t1_md_explorador',
      quantity: 1,
      rarityTier: 1,
      sceneName: 'Scene_KharDun_CenarioA',
      isPrivateInstance: true,
      pos: { x: 10.5, y: 0.2, z: -4.0 },
      idempotencyKey: idem,
    });
    assert.equal(d1.status, 201);
    assert.equal(d1.body.ok, true);
    assert.equal(d1.body.idempotentReplay, false);
    assert.ok(d1.body.drop.dropId.length >= 32);

    const d2 = await reqJson(srv.baseUrl, 'POST', `/api/world/zones/${zoneId}/drops`, p1.token, {
      itemId: 'eq_t1_md_explorador',
      quantity: 1,
      rarityTier: 1,
      sceneName: 'Scene_KharDun_CenarioA',
      isPrivateInstance: true,
      pos: { x: 10.5, y: 0.2, z: -4.0 },
      idempotencyKey: idem,
    });
    assert.equal(d2.status, 200);
    assert.equal(d2.body.idempotentReplay, true);
    assert.equal(d2.body.drop.dropId, d1.body.drop.dropId);

    const list = await reqJson(srv.baseUrl, 'GET', `/api/world/zones/${zoneId}/drops`, p1.token);
    assert.equal(list.status, 200);
    assert.equal(list.body.drops.length, 1);
  } finally {
    await srv.close();
  }
});

test('Ground Drops HTTP: private instance isolation and complete wipe on map exit', async () => {
  const srv = await startGroundDropsTestServer();
  try {
    const p1 = await registerPlayer(srv.baseUrl, 'SoloHero', 'solo@planetdiscover.test');
    const p2 = await registerPlayer(srv.baseUrl, 'Intruder', 'intruder@planetdiscover.test');
    const privZone = encodeURIComponent(`priv:${p1.accountId}:Scene_KharDun_CenarioB`);

    const created = await reqJson(srv.baseUrl, 'POST', `/api/world/zones/${privZone}/drops`, p1.token, {
      itemId: 'pot_heal',
      quantity: 3,
      sceneName: 'Scene_KharDun_CenarioB',
      isPrivateInstance: true,
      pos: { x: 4, y: 0, z: 6 },
    });
    assert.equal(created.status, 201);
    const dropId = created.body.drop.dropId;

    // Another player CANNOT list or claim inside p1's private instance
    const p2List = await reqJson(srv.baseUrl, 'GET', `/api/world/zones/${privZone}/drops`, p2.token);
    assert.equal(p2List.status, 403);
    assert.equal(p2List.body.code, 'private_zone_forbidden');

    const p2Claim = await reqJson(srv.baseUrl, 'POST', `/api/world/zones/${privZone}/drops/${dropId}/claim`, p2.token, {
      claimerPos: { x: 4, y: 0, z: 6 },
    });
    assert.equal(p2Claim.status, 403);
    assert.equal(p2Claim.body.code, 'owner_protected');

    // Leaving the private map clears ALL drops immediately
    const leave = await reqJson(srv.baseUrl, 'POST', `/api/world/zones/${privZone}/leave`, p1.token, {
      isPrivateInstance: true,
    });
    assert.equal(leave.status, 200);
    assert.equal(leave.body.zoneCleared, true);
    assert.equal(leave.body.clearedCount, 1);

    // Re-entering sees 0 drops, and trying to claim the old dropId fails with 410 zone_cleared
    const afterList = await reqJson(srv.baseUrl, 'GET', `/api/world/zones/${privZone}/drops`, p1.token);
    assert.equal(afterList.status, 200);
    assert.equal(afterList.body.drops.length, 0);

    const claimAfterLeave = await reqJson(srv.baseUrl, 'POST', `/api/world/zones/${privZone}/drops/${dropId}/claim`, p1.token, {});
    assert.equal(claimAfterLeave.status, 410);
    assert.equal(claimAfterLeave.body.code, 'zone_cleared');
  } finally {
    await srv.close();
  }
});

test('Ground Drops HTTP: shared public zone owner lock (45s), atomic anti-dupe single-winner claim, and range check', async () => {
  const srv = await startGroundDropsTestServer();
  try {
    const p1 = await registerPlayer(srv.baseUrl, 'HubDropper', 'hub1@planetdiscover.test');
    const p2 = await registerPlayer(srv.baseUrl, 'LooterTwo', 'hub2@planetdiscover.test');
    const p3 = await registerPlayer(srv.baseUrl, 'LooterThree', 'hub3@planetdiscover.test');
    const pubZone = encodeURIComponent('pub:Scene_AureaNexo:ch1');

    // All three players enter the shared hub
    await reqJson(srv.baseUrl, 'GET', `/api/world/zones/${pubZone}/drops?isPrivate=0`, p1.token);
    await reqJson(srv.baseUrl, 'GET', `/api/world/zones/${pubZone}/drops?isPrivate=0`, p2.token);
    await reqJson(srv.baseUrl, 'GET', `/api/world/zones/${pubZone}/drops?isPrivate=0`, p3.token);

    // p1 drops a rare sword with 45s owner protection
    const dropRes = await reqJson(srv.baseUrl, 'POST', `/api/world/zones/${pubZone}/drops`, p1.token, {
      itemId: 'w1m_t3_katana_prisma',
      quantity: 1,
      rarityTier: 3,
      sceneName: 'Scene_AureaNexo',
      isPrivateInstance: false,
      ownerProtectionSeconds: 45,
      maxTtlSeconds: 300,
      pos: { x: 12, y: 0, z: 8 },
    });
    assert.equal(dropRes.status, 201);
    const dropId = dropRes.body.drop.dropId;

    // p2 sees the drop as owner-protected and cannot steal it during the 45s window
    const p2View = await reqJson(srv.baseUrl, 'GET', `/api/world/zones/${pubZone}/drops?isPrivate=0`, p2.token);
    assert.equal(p2View.status, 200);
    assert.equal(p2View.body.drops.length, 1);
    assert.equal(p2View.body.drops[0].ownerProtected, true);
    assert.ok(p2View.body.drops[0].remainingOwnerProtectionSec > 0);

    const earlySteal = await reqJson(srv.baseUrl, 'POST', `/api/world/zones/${pubZone}/drops/${dropId}/claim`, p2.token, {
      claimerPos: { x: 12, y: 0, z: 8 },
    });
    assert.equal(earlySteal.status, 403);
    assert.equal(earlySteal.body.code, 'owner_protected');
    assert.ok(earlySteal.body.retryAfterSec >= 40);

    // Advance 46s -> protection expires and item becomes public
    srv.advanceSeconds(46);

    // Out-of-range claim rejected without consuming the drop
    const tooFar = await reqJson(srv.baseUrl, 'POST', `/api/world/zones/${pubZone}/drops/${dropId}/claim`, p2.token, {
      claimerPos: { x: 80, y: 0, z: 80 },
    });
    assert.equal(tooFar.status, 422);
    assert.equal(tooFar.body.code, 'out_of_range');

    // Simultaneous claim race between p2 and p3 -> STRICTLY ONE WINNER (anti-dupe!)
    const [r2, r3] = await Promise.all([
      reqJson(srv.baseUrl, 'POST', `/api/world/zones/${pubZone}/drops/${dropId}/claim`, p2.token, {
        claimerPos: { x: 12.5, y: 0, z: 8.2 },
      }),
      reqJson(srv.baseUrl, 'POST', `/api/world/zones/${pubZone}/drops/${dropId}/claim`, p3.token, {
        claimerPos: { x: 11.8, y: 0, z: 8.1 },
      }),
    ]);

    const winners = [r2, r3].filter((r) => r.status === 200 && r.body.ok === true);
    const losers = [r2, r3].filter((r) => r.status === 409 && r.body.code === 'already_claimed');
    assert.equal(winners.length, 1, `Expected strictly 1 winner, got r2=${JSON.stringify(r2)}, r3=${JSON.stringify(r3)}`);
    assert.equal(losers.length, 1);

    // Even the owner retrying after claim receives 409 already_claimed
    const retryOwner = await reqJson(srv.baseUrl, 'POST', `/api/world/zones/${pubZone}/drops/${dropId}/claim`, p1.token, {
      claimerPos: { x: 12, y: 0, z: 8 },
    });
    assert.equal(retryOwner.status, 409);
    assert.equal(retryOwner.body.code, 'already_claimed');
  } finally {
    await srv.close();
  }
});

test('Ground Drops HTTP: shared zone leave preserves other players drops, releases departed owner lock, and wipes when last player leaves + TTL expiry', async () => {
  const srv = await startGroundDropsTestServer({ maxDropsPerPlayerPerZone: 3 });
  try {
    const p1 = await registerPlayer(srv.baseUrl, 'ZoneAlpha', 'za@planetdiscover.test');
    const p2 = await registerPlayer(srv.baseUrl, 'ZoneBeta', 'zb@planetdiscover.test');
    const pubZone = encodeURIComponent('pub:Scene_AureaNexo:ch2');

    // Both players drop items in shared zone
    const d1 = await reqJson(srv.baseUrl, 'POST', `/api/world/zones/${pubZone}/drops`, p1.token, {
      itemId: 'pot_mana',
      quantity: 2,
      isPrivateInstance: false,
      ownerProtectionSeconds: 45,
      maxTtlSeconds: 120,
      pos: { x: 1, y: 0, z: 1 },
    });
    const d2 = await reqJson(srv.baseUrl, 'POST', `/api/world/zones/${pubZone}/drops`, p2.token, {
      itemId: 'ore_crystal',
      quantity: 5,
      isPrivateInstance: false,
      ownerProtectionSeconds: 45,
      maxTtlSeconds: 120,
      pos: { x: 3, y: 0, z: 3 },
    });
    assert.equal(d1.status, 201);
    assert.equal(d2.status, 201);

    // p1 leaves while p2 is still in the zone:
    // - p2's drop MUST remain untouched
    // - p1's drop has its 45s owner lock released early so p2 can loot it immediately!
    const leave1 = await reqJson(srv.baseUrl, 'POST', `/api/world/zones/${pubZone}/leave`, p1.token, {
      isPrivateInstance: false,
    });
    assert.equal(leave1.status, 200);
    assert.equal(leave1.body.zoneCleared, false);
    assert.equal(leave1.body.remainingPlayers, 1);
    assert.equal(leave1.body.releasedOwnershipCount, 1);

    // p2 can immediately pick up p1's abandoned drop without waiting 45s!
    const claimAbandoned = await reqJson(srv.baseUrl, 'POST', `/api/world/zones/${pubZone}/drops/${d1.body.drop.dropId}/claim`, p2.token, {
      claimerPos: { x: 1, y: 0, z: 1 },
    });
    assert.equal(claimAbandoned.status, 200);
    assert.equal(claimAbandoned.body.drop.itemId, 'pot_mana');

    // p2's own drop is still active; now p2 leaves -> zone becomes empty (0 players) -> wipes ALL remaining drops!
    const leave2 = await reqJson(srv.baseUrl, 'POST', `/api/world/zones/${pubZone}/leave`, p2.token, {
      isPrivateInstance: false,
    });
    assert.equal(leave2.status, 200);
    assert.equal(leave2.body.zoneCleared, true);
    assert.equal(leave2.body.clearedCount, 1);
    assert.equal(leave2.body.remainingPlayers, 0);

    // TTL expiry check + per-player flood cap (maxDropsPerPlayerPerZone = 3)
    const ttlDrop = await reqJson(srv.baseUrl, 'POST', `/api/world/zones/${pubZone}/drops`, p1.token, {
      itemId: 'pot_heal',
      quantity: 1,
      isPrivateInstance: false,
      maxTtlSeconds: 60,
    });
    assert.equal(ttlDrop.status, 201);
    for (let i = 0; i < 3; i++) {
      const r = await reqJson(srv.baseUrl, 'POST', `/api/world/zones/${pubZone}/drops`, p1.token, {
        itemId: 'ore_crystal',
        quantity: 1,
        isPrivateInstance: false,
        maxTtlSeconds: 60,
      });
      assert.equal(r.status, 201);
    }
    const cappedList = await reqJson(srv.baseUrl, 'GET', `/api/world/zones/${pubZone}/drops?isPrivate=0`, p1.token);
    assert.equal(cappedList.body.drops.length, 3, 'Per-player flood cap should hold at 3 active drops');

    // Advance past 60s TTL -> all drops expire and claiming returns 410 expired
    const targetDropId = cappedList.body.drops[0].dropId;
    srv.advanceSeconds(65);
    const expiredClaim = await reqJson(srv.baseUrl, 'POST', `/api/world/zones/${pubZone}/drops/${targetDropId}/claim`, p1.token, {});
    assert.equal(expiredClaim.status, 410);
    assert.equal(expiredClaim.body.code, 'expired');

    const afterExpiry = await reqJson(srv.baseUrl, 'GET', `/api/world/zones/${pubZone}/drops?isPrivate=0`, p1.token);
    assert.equal(afterExpiry.body.drops.length, 0);
  } finally {
    await srv.close();
  }
});
