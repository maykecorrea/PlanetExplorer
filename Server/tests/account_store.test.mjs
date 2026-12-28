import test from 'node:test';
import assert from 'node:assert/strict';
import { createMatchApp, createPvPServerState } from '../server.mjs';
import { createAccountHttpHandler, createAccountStore, openAccountDatabase, createRateLimiter } from '../account_store.mjs';

async function startApp(clock, handlerOpts = {}) {
  const db = openAccountDatabase(':memory:');
  const store = createAccountStore(db, clock ? { now: clock } : {});
  const app = createMatchApp(createPvPServerState(), async () => {}, {
    accountHandler: createAccountHttpHandler(store, handlerOpts),
    accountStore: store,
  });
  await new Promise((r) => app.listen(0, '127.0.0.1', r));
  const base = `http://127.0.0.1:${app.address().port}`;
  const call = async (method, p, body, token) => {
    const headers = { 'Content-Type': 'application/json' };
    if (token) headers.Authorization = `Bearer ${token}`;
    const r = await fetch(base + p, { method, headers, body: body === undefined ? undefined : JSON.stringify(body) });
    return { status: r.status, body: await r.json(), headers: r.headers };
  };
  return { app, store, db, call };
}

test('register → login → session → refresh → logout', async () => {
  const { app, call, db } = await startApp();
  try {
    const reg = await call('POST', '/api/account/register', { email: 'kael_01@teste.com', username: 'Kael_01', password: 'segredo123', remember30d: true });
    assert.equal(reg.status, 201);
    assert.ok(reg.body.token.length >= 40);
    const days = (Date.parse(reg.body.expiresAt) - Date.now()) / 86400000;
    assert.ok(days > 29.9 && days <= 30.01);
    // senha nunca em claro; token só como hash
    const acc = db.prepare('SELECT password_hash FROM accounts').get();
    assert.match(acc.password_hash, /^\$argon2id\$/);
    const s = db.prepare('SELECT token_hash FROM sessions').get();
    assert.notEqual(s.token_hash, reg.body.token);

    const dup = await call('POST', '/api/account/register', { email: 'kael2@teste.com', username: 'kael_01', password: 'outrasenha' });
    assert.equal(dup.status, 409);

    const bad = await call('POST', '/api/account/login', { username: 'kael_01', password: 'errada!!' });
    assert.equal(bad.status, 401);
    const login = await call('POST', '/api/account/login', { username: 'KAEL_01', password: 'segredo123' });
    assert.equal(login.status, 200);
    const shortDays = (Date.parse(login.body.expiresAt) - Date.now()) / 86400000;
    assert.ok(shortDays < 1);

    const v = await call('GET', '/api/account/session', undefined, login.body.token);
    assert.equal(v.status, 200);
    assert.equal(v.body.account.username, 'Kael_01');

    const ref = await call('POST', '/api/account/session/refresh', {}, login.body.token);
    assert.equal(ref.status, 200);
    assert.notEqual(ref.body.token, login.body.token);
    assert.equal((await call('GET', '/api/account/session', undefined, login.body.token)).status, 401);
    assert.equal((await call('GET', '/api/account/session', undefined, ref.body.token)).status, 200);
    const up = await call('POST', '/api/account/session/refresh', { remember30d: true }, ref.body.token);
    assert.equal(up.body.remember, true);
    assert.ok((Date.parse(up.body.expiresAt) - Date.now()) / 86400000 > 29.9);
    ref.body.token = up.body.token;

    assert.equal((await call('POST', '/api/account/logout', {}, ref.body.token)).status, 200);
    assert.equal((await call('GET', '/api/account/session', undefined, ref.body.token)).status, 401);
    assert.equal((await call('GET', '/api/account/session', undefined, reg.body.token)).status, 200);
  } finally { app.close(); }
});

test('change-password revoga todas as sessões', async () => {
  const { app, call } = await startApp();
  try {
    const reg = await call('POST', '/api/account/register', { email: 'vega@teste.com', username: 'vega', password: 'abcdef12', remember30d: true });
    const l2 = await call('POST', '/api/account/login', { username: 'vega', password: 'abcdef12' });
    const wrong = await call('POST', '/api/account/change-password', { currentPassword: 'nope', newPassword: 'novaSenha9' }, reg.body.token);
    assert.equal(wrong.status, 401);
    const ch = await call('POST', '/api/account/change-password', { currentPassword: 'abcdef12', newPassword: 'novaSenha9' }, reg.body.token);
    assert.equal(ch.status, 200);
    assert.equal((await call('GET', '/api/account/session', undefined, reg.body.token)).status, 401);
    assert.equal((await call('GET', '/api/account/session', undefined, l2.body.token)).status, 401);
    assert.equal((await call('GET', '/api/account/session', undefined, ch.body.token)).status, 200);
    assert.equal((await call('POST', '/api/account/login', { username: 'vega', password: 'abcdef12' })).status, 401);
    assert.equal((await call('POST', '/api/account/login', { username: 'vega', password: 'novaSenha9' })).status, 200);
  } finally { app.close(); }
});

test('saves com versão otimista e conflito 409', async () => {
  const { app, call } = await startApp();
  try {
    const { body: { token } } = await call('POST', '/api/account/register', { email: 'saver@teste.com', username: 'saver', password: 'abcdef12' });
    assert.equal((await call('GET', '/api/account/saves/save_slot_1', undefined, token)).status, 404);
    const p1 = await call('PUT', '/api/account/saves/save_slot_1', { data: { format: 'pd-raw-v1', content: 'ENC1:abc' }, baseVersion: 0 }, token);
    assert.equal(p1.status, 200); assert.equal(p1.body.version, 1);
    const stale = await call('PUT', '/api/account/saves/save_slot_1', { data: { content: 'x' }, baseVersion: 0 }, token);
    assert.equal(stale.status, 409); assert.equal(stale.body.serverVersion, 1);
    const p2 = await call('PUT', '/api/account/saves/save_slot_1', { data: { format: 'pd-raw-v1', content: 'ENC1:def' }, baseVersion: 1 }, token);
    assert.equal(p2.body.version, 2);
    const g = await call('GET', '/api/account/saves/save_slot_1', undefined, token);
    assert.equal(g.body.data.content, 'ENC1:def'); assert.equal(g.body.version, 2);
    const list = await call('GET', '/api/account/saves', undefined, token);
    assert.equal(list.body.saves.length, 1);
    assert.equal((await call('PUT', '/api/account/saves/..%2Fetc', { data: {}, baseVersion: 0 }, token)).status, 400);
    assert.equal((await call('DELETE', '/api/account/saves/save_slot_1', { baseVersion: 1 }, token)).status, 409);
    assert.equal((await call('DELETE', '/api/account/saves/save_slot_1', { baseVersion: 2 }, token)).status, 200);
    // outro usuário não vê
    const other = await call('POST', '/api/account/register', { email: 'other@teste.com', username: 'other', password: 'abcdef12' });
    assert.equal((await call('GET', '/api/account/saves', undefined, other.body.token)).body.saves.length, 0);
  } finally { app.close(); }
});

test('validação, token inválido, delete de conta', async () => {
  const { app, call, db } = await startApp();
  try {
    assert.equal((await call('POST', '/api/account/register', { email: 'ab@teste.com', username: 'ab', password: 'abcdef12' })).status, 400);
    assert.equal((await call('POST', '/api/account/register', { email: 'okname@teste.com', username: 'okname', password: '123' })).status, 400);
    assert.equal((await call('GET', '/api/account/session')).status, 401);
    assert.equal((await call('GET', '/api/account/session', undefined, 'x'.repeat(43))).status, 401);
    const r = await call('POST', '/api/account/register', { email: 'tobedel@teste.com', username: 'tobedel', password: 'abcdef12' });
    await call('PUT', '/api/account/saves/save_slot_2', { data: { a: 1 }, baseVersion: 0 }, r.body.token);
    assert.equal((await call('DELETE', '/api/account', { password: 'wrong' }, r.body.token)).status, 401);
    assert.equal((await call('DELETE', '/api/account', { password: 'abcdef12' }, r.body.token)).status, 200);
    assert.equal(db.prepare('SELECT COUNT(*) n FROM saves').get().n, 0);
    assert.equal(db.prepare('SELECT COUNT(*) n FROM sessions').get().n, 0);
    // cloud save legado exige Bearer compatível (ou PD_ENABLE_DEV_ROUTES=1)
    assert.equal((await call('POST', '/api/cloud/save/p9', { snapshot: { a: 1 } })).status, 401);
    const live = await call('POST', '/api/account/register', { email: 'cloudowner@teste.com', username: 'cloudowner', password: 'abcdef12' });
    assert.equal((await call('POST', '/api/cloud/save/p9', { snapshot: { a: 1 } }, live.body.token)).status, 403);
    const ownId = live.body.account.accountId;
    const legacy = await call('POST', `/api/cloud/save/${ownId}`, { snapshot: { a: 1 } }, live.body.token);
    assert.equal(legacy.status, 200);
    assert.equal((await call('GET', `/api/cloud/save/${ownId}`, undefined, live.body.token)).status, 200);
  } finally { app.close(); }
});

test('sessão expira', async () => {
  let t = Date.parse('2026-01-01T00:00:00Z');
  const { app, call } = await startApp(() => new Date(t));
  try {
    const r = await call('POST', '/api/account/register', { email: 'expira@teste.com', username: 'expira', password: 'abcdef12', remember30d: true });
    t += 29 * 86400000;
    assert.equal((await call('GET', '/api/account/session', undefined, r.body.token)).status, 200);
    t += 2 * 86400000;
    assert.equal((await call('GET', '/api/account/session', undefined, r.body.token)).status, 401);
  } finally { app.close(); }
});

test('rate limit de login', async () => {
  const { app, call } = await startApp();
  try {
    let last;
    for (let i = 0; i < 9; i++) last = await call('POST', '/api/account/login', { username: 'ghost', password: 'nope' + i });
    assert.equal(last.status, 429);
    assert.ok(Number(last.headers.get('retry-after')) > 0);
  } finally { app.close(); }
});

test('IP real via X-Real-IP do nginx local', async () => {
  const { app, call } = await startApp();
  try {
    // Mesmo IP de loopback, mas X-Real-IP diferente por cliente → buckets separados.
    const base = `http://127.0.0.1:${app.address().port}`;
    const tryLogin = (ip) => fetch(base + '/api/account/login', {
      method: 'POST', headers: { 'Content-Type': 'application/json', 'X-Real-IP': ip },
      body: JSON.stringify({ username: 'ghost2', password: 'nope' }),
    }).then((r) => r.status);
    for (let i = 0; i < 8; i++) assert.equal(await tryLogin('203.0.113.1'), 401);
    assert.equal(await tryLogin('203.0.113.1'), 429);
    assert.equal(await tryLogin('203.0.113.2'), 401);
  } finally { app.close(); }
});

test('rate limiter janela', () => {
  const l = createRateLimiter();
  for (let i = 0; i < 3; i++) assert.equal(l.hit('k', 3, 1000, 0).allowed, true);
  assert.equal(l.hit('k', 3, 1000, 10).allowed, false);
  assert.equal(l.hit('k', 3, 1000, 1001).allowed, true);
});

test('e-mail obrigatório, único (sem diferenciar maiúsculas) e login por e-mail ou usuário', async () => {
  const noLimit = { hit: () => ({ allowed: true, retryAfterSec: 1 }), peek: () => ({ allowed: true, retryAfterSec: 1 }), reset() {} };
  const { app, call, db } = await startApp(undefined, { limiter: noLimit });
  try {
    const noEmail = await call('POST', '/api/account/register', { username: 'semmail', password: 'abcdef12' });
    assert.equal(noEmail.status, 400);
    assert.equal(noEmail.body.code, 'email_required');
    const badEmail = await call('POST', '/api/account/register', { email: 'cabelo2@gmail', username: 'cabelo', password: 'abcdef12' });
    assert.equal(badEmail.status, 400);
    assert.equal(badEmail.body.code, 'invalid_email');
    const atUser = await call('POST', '/api/account/register', { email: 'cabelo2@gmail.com', username: 'cabelo2@gmail.com', password: 'abcdef12' });
    assert.equal(atUser.status, 400);
    assert.equal(atUser.body.code, 'invalid_username');

    const ok = await call('POST', '/api/account/register', { email: ' Cabelo2@Gmail.com ', username: 'Filhote', password: 'abcdef12' });
    assert.equal(ok.status, 201);
    assert.equal(ok.body.account.email, 'cabelo2@gmail.com');
    const dupEmail = await call('POST', '/api/account/register', { email: 'CABELO2@gmail.com', username: 'outro', password: 'abcdef12' });
    assert.equal(dupEmail.status, 409);
    assert.equal(dupEmail.body.code, 'email_taken');
    const dupUser = await call('POST', '/api/account/register', { email: 'novo@teste.com', username: 'filhote', password: 'abcdef12' });
    assert.equal(dupUser.status, 409);
    assert.equal(dupUser.body.code, 'username_taken');

    assert.equal((await call('POST', '/api/account/login', { login: 'CABELO2@gmail.com', password: 'abcdef12' })).status, 200);
    assert.equal((await call('POST', '/api/account/login', { username: 'cabelo2@gmail.com', password: 'abcdef12' })).status, 200, 'build antigo manda o e-mail em username');
    assert.equal((await call('POST', '/api/account/login', { login: 'Filhote', password: 'abcdef12' })).status, 200);
    assert.equal((await call('POST', '/api/account/login', { login: 'cabelo2@gmail.com', password: 'errada12' })).status, 401);

    // conta antiga (antes da migração) sem e-mail continua entrando pelo usuário
    db.prepare(`INSERT INTO accounts (id, username, username_norm, display_name, password_hash, created_at, updated_at)
                SELECT 'vps_legacy', 'legado', 'legado', 'legado', password_hash, created_at, updated_at FROM accounts WHERE username_norm = 'filhote'`).run();
    assert.equal((await call('POST', '/api/account/login', { username: 'legado', password: 'abcdef12' })).status, 200);
    const cols = db.prepare('PRAGMA table_info(accounts)').all().map((c) => c.name);
    assert.ok(cols.includes('email') && cols.includes('steam_id'));
  } finally { app.close(); }
});

test('migração aditiva em banco antigo não apaga contas', async () => {
  const { default: Database } = await import('better-sqlite3');
  const { migrateAccountsSchema } = await import('../account_store.mjs');
  const db = new Database(':memory:');
  db.exec(`CREATE TABLE accounts (id TEXT PRIMARY KEY, username TEXT NOT NULL, username_norm TEXT NOT NULL UNIQUE,
           display_name TEXT NOT NULL, password_hash TEXT NOT NULL, created_at TEXT NOT NULL, updated_at TEXT NOT NULL, last_login_at TEXT);
           INSERT INTO accounts VALUES ('a1','velho','velho','velho','h','t','t',NULL);`);
  migrateAccountsSchema(db);
  migrateAccountsSchema(db); // idempotente
  const row = db.prepare('SELECT * FROM accounts').get();
  assert.equal(row.username, 'velho');
  assert.equal(row.email, null);
  assert.equal(row.steam_id, null);
  db.prepare("UPDATE accounts SET steam_id = '76561198000000001' WHERE id = 'a1'").run();
  db.exec("INSERT INTO accounts (id, username, username_norm, display_name, password_hash, created_at, updated_at) VALUES ('a2','b','b','b','h','t','t')");
  assert.throws(() => db.prepare("UPDATE accounts SET steam_id = '76561198000000001' WHERE id = 'a2'").run(), /UNIQUE/);
});

test('limite de cadastro: só sucessos contam no 5/h; erros têm teto separado de 30/h', async () => {
  const { app, call } = await startApp();
  try {
    for (let i = 0; i < 6; i++) {
      const typo = await call('POST', '/api/account/register', { email: 'erro@gmail', username: 'typo' + i, password: 'abcdef12' });
      assert.equal(typo.status, 400);
    }
    const ok = await call('POST', '/api/account/register', { email: 'certo@teste.com', username: 'certo', password: 'abcdef12' });
    assert.equal(ok.status, 201, '6 erros de digitação não bloqueiam o cadastro válido');
    for (let i = 1; i < 5; i++) {
      assert.equal((await call('POST', '/api/account/register', { email: `ok${i}@teste.com`, username: `okuser${i}`, password: 'abcdef12' })).status, 201);
    }
    const sixth = await call('POST', '/api/account/register', { email: 'ok6@teste.com', username: 'okuser6', password: 'abcdef12' });
    assert.equal(sixth.status, 429, '5 cadastros com sucesso por hora por IP');
  } finally { app.close(); }
});

test('teto anti-abuso: 30 cadastros com erro por hora por IP', async () => {
  const { app, call } = await startApp();
  try {
    for (let i = 0; i < 30; i++) {
      assert.equal((await call('POST', '/api/account/register', { username: 'semmail' + i, password: 'abcdef12' })).status, 400);
    }
    assert.equal((await call('POST', '/api/account/register', { email: 'x@teste.com', username: 'xuser', password: 'abcdef12' })).status, 429);
  } finally { app.close(); }
});

test('conta sem e-mail define o e-mail uma vez (POST /api/account/email)', async () => {
  const noLimit = { hit: () => ({ allowed: true, retryAfterSec: 1 }), peek: () => ({ allowed: true, retryAfterSec: 1 }), reset() {} };
  const { app, call, db } = await startApp(undefined, { limiter: noLimit });
  try {
    await call('POST', '/api/account/register', { email: 'dono@teste.com', username: 'dono', password: 'abcdef12' });
    db.prepare(`INSERT INTO accounts (id, username, username_norm, display_name, password_hash, created_at, updated_at)
                SELECT 'vps_old', 'cabelo', 'cabelo', 'cabelo', password_hash, created_at, updated_at FROM accounts WHERE username_norm = 'dono'`).run();
    const login = await call('POST', '/api/account/login', { username: 'cabelo', password: 'abcdef12' });
    assert.equal(login.status, 200);
    assert.equal(login.body.account.email, null, 'cliente sabe que falta e-mail');
    const t = login.body.token;
    assert.equal((await call('POST', '/api/account/email', { email: 'x@y.com' })).status, 401, 'exige sessão');
    const bad = await call('POST', '/api/account/email', { email: 'cabelo2@gmail' }, t);
    assert.equal(bad.status, 400); assert.equal(bad.body.code, 'invalid_email');
    const empty = await call('POST', '/api/account/email', {}, t);
    assert.equal(empty.status, 400); assert.equal(empty.body.code, 'email_required');
    const taken = await call('POST', '/api/account/email', { email: 'DONO@teste.com' }, t);
    assert.equal(taken.status, 409); assert.equal(taken.body.code, 'email_taken');
    const ok = await call('POST', '/api/account/email', { email: ' Cabelo2@Gmail.com ' }, t);
    assert.equal(ok.status, 200); assert.equal(ok.body.account.email, 'cabelo2@gmail.com');
    const again = await call('POST', '/api/account/email', { email: 'outro@teste.com' }, t);
    assert.equal(again.status, 409); assert.equal(again.body.code, 'email_already_set');
    assert.equal((await call('POST', '/api/account/login', { login: 'cabelo2@gmail.com', password: 'abcdef12' })).status, 200);
    assert.equal((await call('GET', '/api/account/session', undefined, t)).body.account.email, 'cabelo2@gmail.com');
  } finally { app.close(); }
});

test('isolamento de checkpoint por campanha: campaign_mismatch, checkpoint_history e resolve-checkpoint', async () => {
  const noLimit = { hit: () => ({ allowed: true, retryAfterSec: 1 }), peek: () => ({ allowed: true, retryAfterSec: 1 }), reset() {} };
  const { app, call } = await startApp(undefined, { limiter: noLimit });
  try {
    const reg = await call('POST', '/api/account/register', { email: 'camp@teste.com', username: 'campuser', password: 'abcdef12' });
    assert.equal(reg.status, 201);
    const t = reg.body.token;

    // 1. Campanha A grava save_slot_1 e seu auto-checkpoint isolado cp_camp_alpha_001
    const s1 = await call('PUT', '/api/account/saves/save_slot_1', {
      baseVersion: 0,
      data: { format: 'pd-raw-v1', content: 'ENC1:ALPHA' },
      meta: {
        campaignId: 'camp_alpha_001',
        heroName: 'Aelira',
        heroLevel: 12,
        locationLabel: 'Khar-Dûn · Cenário A',
        sceneName: 'Scene_KharDun_CenarioA',
        slotKind: 'manual',
      },
      autoCheckpoint: false,
    }, t);
    assert.equal(s1.status, 200);
    assert.equal(s1.body.campaignId, 'camp_alpha_001');

    const cpA = await call('PUT', '/api/account/saves/cp_camp_alpha_001', {
      baseVersion: 0,
      data: { format: 'pd-raw-v1', content: 'ENC1:ALPHA_CP' },
      meta: {
        campaignId: 'camp_alpha_001',
        heroName: 'Aelira',
        heroLevel: 12,
        locationLabel: 'Khar-Dûn · Disco Sul',
        sceneName: 'Scene_KharDun_CenarioA',
        slotKind: 'campaign_checkpoint',
      },
      autoCheckpoint: true,
    }, t);
    assert.equal(cpA.status, 200);

    // 2. Campanha B tenta gravar auto-checkpoint por cima do save_slot_1 (da Campanha A) -> 409 campaign_mismatch!
    const hijack = await call('PUT', '/api/account/saves/save_slot_1', {
      baseVersion: 1,
      data: { format: 'pd-raw-v1', content: 'ENC1:BETA_HIJACK' },
      meta: {
        campaignId: 'camp_beta_002',
        heroName: 'Mayke',
        heroLevel: 1,
        locationLabel: 'Khar-Dûn · Entrada',
        sceneName: 'Scene_KharDun_CenarioA',
        slotKind: 'manual',
      },
      autoCheckpoint: true,
    }, t);
    assert.equal(hijack.status, 409);
    assert.equal(hijack.body.code, 'campaign_mismatch');
    assert.equal(hijack.body.serverCampaignId, 'camp_alpha_001');

    // 3. Leitura com ?campaignId= errado também é bloqueada com 409 campaign_mismatch
    const badGet = await call('GET', '/api/account/saves/save_slot_1?campaignId=camp_beta_002', undefined, t);
    assert.equal(badGet.status, 409);
    assert.equal(badGet.body.code, 'campaign_mismatch');

    // 4. Campanha B grava no próprio slot isolado cp_camp_beta_002 e resolve-checkpoint jamais puxa o da Campanha A
    const cpB = await call('PUT', '/api/account/saves/cp_camp_beta_002', {
      baseVersion: 0,
      data: { format: 'pd-raw-v1', content: 'ENC1:BETA_CP' },
      meta: {
        campaignId: 'camp_beta_002',
        heroName: 'Mayke',
        heroLevel: 2,
        locationLabel: 'Khar-Dûn · Disco Norte',
        sceneName: 'Scene_KharDun_CenarioA',
        slotKind: 'campaign_checkpoint',
      },
      autoCheckpoint: true,
    }, t);
    assert.equal(cpB.status, 200);

    const resolvedB = await call('POST', '/api/account/saves/resolve-checkpoint', { campaignId: 'camp_beta_002' }, t);
    assert.equal(resolvedB.status, 200);
    assert.equal(resolvedB.body.slot, 'cp_camp_beta_002');
    assert.equal(resolvedB.body.data.content, 'ENC1:BETA_CP');

    // Campanha C (nova, sem checkpoints) -> 404 (nunca retorna checkpoint de A ou B!)
    const resolvedC = await call('POST', '/api/account/saves/resolve-checkpoint', { campaignId: 'camp_gamma_003' }, t);
    assert.equal(resolvedC.status, 404);

    // 5. Histórico e filtro por campaignId funcionam sem misturar campanhas
    const histB = await call('GET', '/api/account/checkpoints?campaignId=camp_beta_002', undefined, t);
    assert.equal(histB.status, 200);
    assert.equal(histB.body.checkpoints.length, 1);
    assert.equal(histB.body.checkpoints[0].slot, 'cp_camp_beta_002');
    assert.equal(histB.body.checkpoints[0].heroName, 'Mayke');

    const savesA = await call('GET', '/api/account/saves?campaignId=camp_alpha_001', undefined, t);
    assert.equal(savesA.status, 200);
    assert.equal(savesA.body.saves.length, 2);
    assert.ok(savesA.body.saves.every((s) => s.campaignId === 'camp_alpha_001'));

    // 6. Sobrescrita MANUAL (autoCheckpoint: false) pelo jogador continua permitida com confirmação explícita
    const manualOverwrite = await call('PUT', '/api/account/saves/save_slot_1', {
      baseVersion: 1,
      data: { format: 'pd-raw-v1', content: 'ENC1:BETA_MANUAL_SLOT1' },
      meta: { campaignId: 'camp_beta_002', heroName: 'Mayke', heroLevel: 3, slotKind: 'manual' },
      autoCheckpoint: false,
    }, t);
    assert.equal(manualOverwrite.status, 200);
    assert.equal(manualOverwrite.body.campaignId, 'camp_beta_002');
  } finally { app.close(); }
});

