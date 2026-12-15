import test from 'node:test';
import assert from 'node:assert/strict';
import { createGemRules, normalizeCatalog, evaluateGemWorkbenchAccess, gemSocketSignature, isPremiumActive, normalizeGemVenue } from '../gem_sockets.mjs';
import { createMatchApp, createPvPServerState } from '../server.mjs';
import { createAccountHttpHandler, createAccountStore, openAccountDatabase } from '../account_store.mjs';

const rules = createGemRules(normalizeCatalog({
  version: 1,
  uniqueWeaponUnlockLevels: [15, 30, 50, 70, 85],
  gems: [
    { id: 'gem_rubi_t1', family: 'rubi', tier: 1, atk: 4 },
    { id: 'gem_rubi_t2', family: 'rubi', tier: 2, atk: 8 },
  ],
  items: [{ id: 'arm_exo', slot: 'Armor', gemSlots: 3, unique: false }],
}));
const manifest = (sockets) => ({ v: 1, heroes: [{ heroId: 'kael', level: 20, equipped: [{ slot: 'Armor', itemId: 'arm_exo' }], sockets }], bag: [] });
const S0 = [{ slot: 'Armor', index: 0, gem: 'gem_rubi_t1', host: 'arm_exo' }];
const S1 = [...S0, { slot: 'Armor', index: 1, gem: 'gem_rubi_t2', host: 'arm_exo' }];

test('regra pura: Anão livre, menu só Premium', () => {
  assert.equal(evaluateGemWorkbenchAccess({ isPremium: false, venue: 'dwarf_workshop' }).ok, true);
  assert.equal(evaluateGemWorkbenchAccess({ isPremium: true, venue: 'menu' }).ok, true);
  const no = evaluateGemWorkbenchAccess({ isPremium: false, venue: 'menu' });
  assert.equal(no.ok, false);
  assert.equal(no.code, 'premium_required');
  assert.match(no.error, /Anão/);
  assert.equal(normalizeGemVenue(undefined), null);
  assert.equal(normalizeGemVenue('qualquer'), 'menu');
});

test('isPremiumActive respeita validade', () => {
  const now = new Date('2026-12-15T12:00:00Z');
  assert.equal(isPremiumActive({ is_premium: 0 }, now), false);
  assert.equal(isPremiumActive({ is_premium: 1, premium_until: null }, now), true);
  assert.equal(isPremiumActive({ is_premium: 1, premium_until: '2027-01-01T00:00:00Z' }, now), true);
  assert.equal(isPremiumActive({ is_premium: 1, premium_until: '2026-12-01T00:00:00Z' }, now), false);
});

test('assinatura de engastes ignora ordem', () => {
  assert.equal(gemSocketSignature(manifest(S1)), gemSocketSignature(manifest([...S1].reverse())));
  assert.notEqual(gemSocketSignature(manifest(S0)), gemSocketSignature(manifest(S1)));
});

async function startApp() {
  const db = openAccountDatabase(':memory:');
  const store = createAccountStore(db, { gemRules: rules, gemMode: 'enforce' });
  const app = createMatchApp(createPvPServerState(), async () => {}, { accountHandler: createAccountHttpHandler(store), gemRules: rules, accountStore: store });
  await new Promise((r) => app.listen(0, '127.0.0.1', r));
  const base = 'http://127.0.0.1:' + app.address().port;
  const call = async (method, p, body, token) => {
    const headers = { 'Content-Type': 'application/json' };
    if (token) headers.Authorization = 'Bearer ' + token;
    const r = await fetch(base + p, { method, headers, body: body === undefined ? undefined : JSON.stringify(body) });
    return { status: r.status, body: await r.json() };
  };
  return { app, call, store, db };
}

test('DB: colunas is_premium/premium_until e conta nova sem Premium', async () => {
  const { app, call, db } = await startApp();
  try {
    const cols = new Set(db.prepare('PRAGMA table_info(accounts)').all().map((c) => c.name));
    assert.ok(cols.has('is_premium') && cols.has('premium_until'));
    const reg = await call('POST', '/api/account/register', { email: 'p0@teste.com', username: 'premium00', password: 'segredo123' });
    assert.equal(reg.status, 201);
    assert.equal(reg.body.account.isPremium, false);
  } finally { app.close(); }
});

test('PUT save: engaste novo pelo menu sem Premium = 403; no Anão = 200; Premium pelo menu = 200', async () => {
  const { app, call, store } = await startApp();
  try {
    const reg = await call('POST', '/api/account/register', { email: 'p1@teste.com', username: 'premium01', password: 'segredo123' });
    const token = reg.body.token;
    const first = await call('PUT', '/api/account/saves/s1', { data: { content: 'a', gems: manifest(S0), gemsVenue: 'menu' }, baseVersion: 0 }, token);
    assert.equal(first.status, 200, 'primeiro save não tem com o que comparar');

    const menu = await call('PUT', '/api/account/saves/s1', { data: { content: 'b', gems: manifest(S1), gemsVenue: 'menu' }, baseVersion: 1 }, token);
    assert.equal(menu.status, 403);
    assert.equal(menu.body.code, 'premium_required');

    const same = await call('PUT', '/api/account/saves/s1', { data: { content: 'b2', gems: manifest(S0), gemsVenue: 'menu' }, baseVersion: 1 }, token);
    assert.equal(same.status, 200, 'sem mudança nos engastes não há bloqueio');

    const dwarf = await call('PUT', '/api/account/saves/s1', { data: { content: 'c', gems: manifest(S1), gemsVenue: 'dwarf_workshop' }, baseVersion: 2 }, token);
    assert.equal(dwarf.status, 200);

    const legacy = await call('PUT', '/api/account/saves/s1', { data: { content: 'd', gems: manifest(S0) }, baseVersion: 3 }, token);
    assert.equal(legacy.status, 200);
    assert.equal(legacy.body.gemVenueWarning, 'legacy_client_without_gems_venue');

    const acc = store.authenticate(token).account;
    const set = store.setPremium(acc.id, { isPremium: true });
    assert.equal(set.account.isPremium, true);
    const prem = await call('PUT', '/api/account/saves/s1', { data: { content: 'e', gems: manifest(S1), gemsVenue: 'menu' }, baseVersion: 4 }, token);
    assert.equal(prem.status, 200);
    const sess = await call('GET', '/api/account/session', undefined, token);
    assert.equal(sess.body.account.isPremium, true);
  } finally { app.close(); }
});

test('/api/gems/simulate com venue: menu sem Premium = 403, Anão = 200', async () => {
  const { app, call } = await startApp();
  try {
    const body = { state: { level: 20, equipped: { Armor: 'arm_exo' }, sockets: [], bag: { gem_rubi_t1: 1 } }, action: 'socket', slot: 'Armor', index: 0, gem: 'gem_rubi_t1' };
    const menu = await call('POST', '/api/gems/simulate', { ...body, venue: 'menu' });
    assert.equal(menu.status, 403);
    assert.equal(menu.body.code, 'premium_required');
    const dwarf = await call('POST', '/api/gems/simulate', { ...body, venue: 'dwarf_workshop' });
    assert.equal(dwarf.status, 200);
  } finally { app.close(); }
});
