import test from 'node:test';
import assert from 'node:assert/strict';
import { createAccountHttpHandler, createAccountStore, openAccountDatabase } from '../account_store.mjs';
import { createSocialHttpHandler, createSocialStore } from '../social_chat_clans.mjs';
import { createMatchApp, createPvPServerState } from '../server.mjs';

async function startTestServer() {
  const db = openAccountDatabase(':memory:');
  const accountStore = createAccountStore(db);
  const socialStore = createSocialStore(db);
  const accountHandler = createAccountHttpHandler(accountStore);
  const socialHandler = createSocialHttpHandler(accountStore, socialStore);
  const app = createMatchApp(createPvPServerState(), async () => {}, { accountHandler, socialHandler });
  await new Promise((resolve) => app.listen(0, '127.0.0.1', resolve));
  const { port } = app.address();
  const baseUrl = `http://127.0.0.1:${port}`;
  return {
    baseUrl,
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

test('Global Online Chat (Chat · Trade · Clan) and Full Clan Lifecycle over HTTP + SQLite', async () => {
  const srv = await startTestServer();
  try {
    const p1 = await registerPlayer(srv.baseUrl, 'AetherLord', 'p1@planetdiscover.test');
    const p2 = await registerPlayer(srv.baseUrl, 'NovaHunter', 'p2@planetdiscover.test');
    const p3 = await registerPlayer(srv.baseUrl, 'VoidScribe', 'p3@planetdiscover.test');

    // 1. Unauthenticated chat rejected
    const unauth = await reqJson(srv.baseUrl, 'GET', '/api/chat/messages?channel=chat');
    assert.equal(unauth.status, 401);

    // 2. Global Chat & Trade messages with item link
    const sendChat = await reqJson(srv.baseUrl, 'POST', '/api/chat/send', p1.token, {
      channel: 'chat',
      message: 'Salve exploradores de Khar-Dûn!',
      heroName: 'AetherLord',
      heroLevel: 24,
      locationLabel: 'Khar-Dûn · Caverna',
    });
    assert.equal(sendChat.status, 201);
    assert.equal(sendChat.body.message.channel, 'chat');

    const sendTrade = await reqJson(srv.baseUrl, 'POST', '/api/chat/send', p2.token, {
      channel: 'trade',
      message: 'Vendo Katana de Prisma +7, aceito oferta!',
      heroName: 'NovaHunter',
      heroLevel: 31,
      tradeItemId: 'w1m_t3_katana_prisma',
      tradeItemName: 'Katana de Prisma Cristalino',
      tradePrice: 4500,
    });
    assert.equal(sendTrade.status, 201);
    assert.equal(sendTrade.body.message.tradeItemId, 'w1m_t3_katana_prisma');
    assert.equal(sendTrade.body.message.tradePrice, 4500);

    // Clan chat blocked when not in a clan
    const noClanSend = await reqJson(srv.baseUrl, 'POST', '/api/chat/send', p1.token, {
      channel: 'clan',
      message: 'Oi clã?',
      heroName: 'AetherLord',
    });
    assert.equal(noClanSend.status, 403);
    assert.equal(noClanSend.body.code, 'not_in_clan');

    // 3. Create Clan (p1 becomes Leader)
    const created = await reqJson(srv.baseUrl, 'POST', '/api/clans', p1.token, {
      name: 'Guardiões de Anu',
      tag: 'ANU',
      emblemId: 'crest_clan_solar_crown',
      accentHex: '#FFD166',
      description: 'Exploradores veteranos da galáxia.',
      recruitmentMode: 'approval',
      heroName: 'AetherLord',
      heroLevel: 24,
      powerScore: 1850,
    });
    assert.equal(created.status, 201);
    assert.equal(created.body.inClan, true);
    assert.equal(created.body.myRole, 'leader');
    assert.equal(created.body.clan.tag, 'ANU');
    const clanId = created.body.clan.clanId;

    // Duplicate tag rejected
    const dupTag = await reqJson(srv.baseUrl, 'POST', '/api/clans', p2.token, {
      name: 'Outro Clã',
      tag: 'anu',
      heroName: 'NovaHunter',
    });
    assert.equal(dupTag.status, 409);
    assert.equal(dupTag.body.code, 'tag_taken');

    // 4. Browse & Search Clans
    const listed = await reqJson(srv.baseUrl, 'GET', '/api/clans?search=anu', p2.token);
    assert.equal(listed.status, 200);
    assert.equal(listed.body.clans.length, 1);
    assert.equal(listed.body.clans[0].clanId, clanId);

    // 5. p2 requests to join (approval mode) -> p1 approves
    const joinReq = await reqJson(srv.baseUrl, 'POST', `/api/clans/${clanId}/join`, p2.token, {
      heroName: 'NovaHunter',
      heroLevel: 31,
      note: 'Quero ajudar nas raids!',
    });
    assert.equal(joinReq.status, 202);
    assert.equal(joinReq.body.status, 'requested');

    const myClanBefore = await reqJson(srv.baseUrl, 'GET', '/api/clans/me', p1.token);
    assert.equal(myClanBefore.body.pendingRequests.length, 1);
    const reqId = myClanBefore.body.pendingRequests[0].requestId;

    const approved = await reqJson(srv.baseUrl, 'POST', `/api/clans/requests/${reqId}/respond`, p1.token, { approve: true });
    assert.equal(approved.status, 200);
    assert.equal(approved.body.approved, true);

    // 6. p1 promotes p2 to Officer, then p2 invites p3 -> p3 accepts
    const promoted = await reqJson(srv.baseUrl, 'POST', `/api/clans/members/${p2.accountId}/role`, p1.token, { role: 'officer' });
    assert.equal(promoted.status, 200);
    assert.equal(promoted.body.members.find((m) => m.accountId === p2.accountId).role, 'officer');

    const invited = await reqJson(srv.baseUrl, 'POST', '/api/clans/invite', p2.token, { targetUsername: 'VoidScribe' });
    assert.equal(invited.status, 201);
    const inviteId = invited.body.inviteId;

    const p3Before = await reqJson(srv.baseUrl, 'GET', '/api/clans/me', p3.token);
    assert.equal(p3Before.body.myPendingInvites.length, 1);

    const accepted = await reqJson(srv.baseUrl, 'POST', `/api/clans/invites/${inviteId}/respond`, p3.token, {
      accept: true,
      heroName: 'VoidScribe',
      heroLevel: 18,
    });
    assert.equal(accepted.status, 200);
    assert.equal(accepted.body.inClan, true);
    assert.equal(accepted.body.members.length, 3);

    // 7. Clan Chat scoped to clan members & senderClanTag populated!
    const sendClan = await reqJson(srv.baseUrl, 'POST', '/api/chat/send', p3.token, {
      channel: 'clan',
      message: 'Pronto para o Boss Vael!',
      heroName: 'VoidScribe',
      heroLevel: 18,
    });
    assert.equal(sendClan.status, 201);
    assert.equal(sendClan.body.message.senderClanTag, 'ANU');

    const clanFeed = await reqJson(srv.baseUrl, 'GET', '/api/chat/messages?channel=clan&sinceId=0', p2.token);
    assert.equal(clanFeed.status, 200);
    assert.equal(clanFeed.body.inClan, true);
    assert.ok(clanFeed.body.messages.some((m) => m.message.includes('Boss Vael')));

    // 8. Treasury donation levels up clan (1000 XP -> Level 2!)
    const donate = await reqJson(srv.baseUrl, 'POST', '/api/clans/donate', p1.token, { amount: 1200 });
    assert.equal(donate.status, 200);
    assert.equal(donate.body.leveledUp, true);
    assert.equal(donate.body.newLevel, 2);
    assert.equal(donate.body.clan.treasurySovereigns, 1200);
    assert.equal(donate.body.clan.maxMembers, 32);

    // 9. Update MOTD & Kick member & Leader leave transfers leadership
    const settings = await reqJson(srv.baseUrl, 'PATCH', '/api/clans/settings', p2.token, {
      motd: 'Raid da Serpente às 21h!',
      recruitmentMode: 'open',
    });
    assert.equal(settings.status, 200);
    assert.equal(settings.body.clan.motd, 'Raid da Serpente às 21h!');

    const kicked = await reqJson(srv.baseUrl, 'POST', `/api/clans/members/${p3.accountId}/kick`, p2.token);
    assert.equal(kicked.status, 200);
    assert.equal(kicked.body.members.length, 2);

    const leaderLeave = await reqJson(srv.baseUrl, 'POST', '/api/clans/leave', p1.token);
    assert.equal(leaderLeave.status, 200);
    assert.equal(leaderLeave.body.disbanded, false);
    assert.equal(leaderLeave.body.newLeaderName, 'NovaHunter');

    const p2After = await reqJson(srv.baseUrl, 'GET', '/api/clans/me', p2.token);
    assert.equal(p2After.body.myRole, 'leader');

    // Disband by new leader
    const disband = await reqJson(srv.baseUrl, 'DELETE', '/api/clans/me', p2.token);
    assert.equal(disband.status, 200);
    assert.equal(disband.body.disbanded, true);
  } finally {
    await srv.close();
  }
});
