import test from 'node:test';
import assert from 'node:assert/strict';
import { createMatchApp, createPvPServerState } from '../server.mjs';
import { createAccountHttpHandler, createAccountStore, openAccountDatabase, createRateLimiter } from '../account_store.mjs';

async function startApp(clock) {
  const db = openAccountDatabase(':memory:');
  const store = createAccountStore(db, clock ? { now: clock } : {});
  const app = createMatchApp(createPvPServerState(), async () => {}, { accountHandler: createAccountHttpHandler(store) });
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
    const reg = await call('POST', '/api/account/register', { username: 'Kael_01', password: 'segredo123', remember30d: true });
    assert.equal(reg.status, 201);
    assert.ok(reg.body.token.length >= 40);
    const days = (Date.parse(reg.body.expiresAt) - Date.now()) / 86400000;
    assert.ok(days > 29.9 && days <= 30.01);
    // senha nunca em claro; token só como hash
    const acc = db.prepare('SELECT password_hash FROM accounts').get();
    assert.match(acc.password_hash, /^\$argon2id\$/);
    const s = db.prepare('SELECT token_hash FROM sessions').get();
    assert.notEqual(s.token_hash, reg.body.token);

    const dup = await call('POST', '/api/account/register', { username: 'kael_01', password: 'outrasenha' });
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
    const reg = await call('POST', '/api/account/register', { username: 'vega', password: 'abcdef12', remember30d: true });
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
    const { body: { token } } = await call('POST', '/api/account/register', { username: 'saver', password: 'abcdef12' });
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
    const other = await call('POST', '/api/account/register', { username: 'other', password: 'abcdef12' });
    assert.equal((await call('GET', '/api/account/saves', undefined, other.body.token)).body.saves.length, 0);
  } finally { app.close(); }
});

test('validação, token inválido, delete de conta', async () => {
  const { app, call, db } = await startApp();
  try {
    assert.equal((await call('POST', '/api/account/register', { username: 'ab', password: 'abcdef12' })).status, 400);
    assert.equal((await call('POST', '/api/account/register', { username: 'okname', password: '123' })).status, 400);
    assert.equal((await call('GET', '/api/account/session')).status, 401);
    assert.equal((await call('GET', '/api/account/session', undefined, 'x'.repeat(43))).status, 401);
    const r = await call('POST', '/api/account/register', { username: 'tobedel', password: 'abcdef12' });
    await call('PUT', '/api/account/saves/save_slot_2', { data: { a: 1 }, baseVersion: 0 }, r.body.token);
    assert.equal((await call('DELETE', '/api/account', { password: 'wrong' }, r.body.token)).status, 401);
    assert.equal((await call('DELETE', '/api/account', { password: 'abcdef12' }, r.body.token)).status, 200);
    assert.equal(db.prepare('SELECT COUNT(*) n FROM saves').get().n, 0);
    assert.equal(db.prepare('SELECT COUNT(*) n FROM sessions').get().n, 0);
    // cloud save legado continua funcionando
    const legacy = await call('POST', '/api/cloud/save/p9', { snapshot: { a: 1 } });
    assert.equal(legacy.status, 200);
    assert.equal((await call('GET', '/api/cloud/save/p9')).status, 200);
  } finally { app.close(); }
});

test('sessão expira', async () => {
  let t = Date.parse('2026-01-01T00:00:00Z');
  const { app, call } = await startApp(() => new Date(t));
  try {
    const r = await call('POST', '/api/account/register', { username: 'expira', password: 'abcdef12', remember30d: true });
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
