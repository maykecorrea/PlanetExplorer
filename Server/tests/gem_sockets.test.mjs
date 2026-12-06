import test from 'node:test';
import assert from 'node:assert/strict';
import fs from 'node:fs';
import { createGemRules, normalizeCatalog, loadGemCatalog, GEM_CATALOG_PATH, gemValidationMode } from '../gem_sockets.mjs';
import { createMatchApp, createPvPServerState } from '../server.mjs';
import { createAccountHttpHandler, createAccountStore, openAccountDatabase } from '../account_store.mjs';

const FIXTURE = normalizeCatalog({
  version: 1,
  uniqueWeaponUnlockLevels: [15, 30, 50, 70, 85],
  gems: [
    { id: 'gem_rubi_t1', family: 'rubi', tier: 1, atk: 4, str: 2, crit: 0.02 },
    { id: 'gem_rubi_t2', family: 'rubi', tier: 2, atk: 8, str: 4, crit: 0.03 },
    { id: 'gem_diamante_t4', family: 'diamante', tier: 4, def: 22, mdef: 22, maxHp: 170, sta: 11 },
  ],
  items: [
    { id: 'arm_exo', slot: 'Armor', gemSlots: 3, unique: false },
    { id: 'wpn_unique', slot: 'Weapon', gemSlots: 0, unique: true },
    { id: 'ring_one', slot: 'Ring', gemSlots: 1, unique: false },
  ],
});
const rules = createGemRules(FIXTURE);

const hero = (over = {}) => ({
  heroId: 'kael', level: 20,
  equipped: [{ slot: 'Armor', itemId: 'arm_exo' }, { slot: 'Weapon', itemId: 'wpn_unique' }],
  sockets: [{ slot: 'Armor', index: 0, gem: 'gem_rubi_t1', host: 'arm_exo' }],
  ...over,
});

test('manifesto válido passa e soma os bônus das gemas ativas', () => {
  const r = rules.validateManifest({ v: 1, heroes: [hero({ sockets: [
    { slot: 'Armor', index: 0, gem: 'gem_rubi_t1', host: 'arm_exo' },
    { slot: 'Armor', index: 2, gem: 'gem_diamante_t4', host: 'arm_exo' },
    { slot: 'Weapon', index: 0, gem: 'gem_rubi_t2', host: 'wpn_unique' },
  ] })], bag: [{ id: 'gem_rubi_t1', qty: 3 }] });
  assert.equal(r.ok, true, JSON.stringify(r.errors));
  const t = r.heroes.kael;
  assert.equal(t.count, 3);
  assert.equal(t.atk, 12);
  assert.equal(t.maxHp, 170);
  assert.equal(t.crit, 0.05);
});

test('regras do servidor recusam engastes adulterados', () => {
  const codes = (h, bag = []) => rules.validateManifest({ heroes: [h], bag }).errors.map((e) => e.code);
  assert.deepEqual(codes(hero({ sockets: [{ slot: 'Armor', index: 0, gem: 'pot_heal_high', host: 'arm_exo' }] })), ['not_a_gem']);
  assert.deepEqual(codes(hero({ sockets: [{ slot: 'Armor', index: 3, gem: 'gem_rubi_t1', host: 'arm_exo' }] })), ['socket_out_of_range']);
  assert.deepEqual(codes(hero({ sockets: [{ slot: 'Armor', index: 0, gem: 'gem_rubi_t1', host: 'outro' }] })), ['host_mismatch']);
  assert.deepEqual(codes(hero({ sockets: [{ slot: 'Ring', index: 0, gem: 'gem_rubi_t1' }] })), ['socket_without_item']);
  assert.deepEqual(codes(hero({ sockets: [{ slot: 'Cabeca', index: 0, gem: 'gem_rubi_t1' }] })), ['invalid_slot']);
  // Arma Única no Nv.20: só o encaixe 0 está desperto
  assert.deepEqual(codes(hero({ sockets: [{ slot: 'Weapon', index: 1, gem: 'gem_rubi_t1', host: 'wpn_unique' }] })), ['socket_locked']);
  assert.deepEqual(codes(hero({ sockets: [
    { slot: 'Armor', index: 0, gem: 'gem_rubi_t1', host: 'arm_exo' },
    { slot: 'Armor', index: 0, gem: 'gem_rubi_t2', host: 'arm_exo' },
  ] })), ['duplicate_socket']);
  assert.deepEqual(codes(hero(), [{ id: 'gem_rubi_t1', qty: -1 }]), ['bag_invalid_qty']);
  assert.deepEqual(codes(hero({ level: 999 })), ['invalid_level']);
});

test('item fora do catálogo do servidor vira aviso (não bloqueia o save)', () => {
  const r = rules.validateManifest({ heroes: [hero({ equipped: [{ slot: 'Gloves', itemId: 'glv_novo' }], sockets: [{ slot: 'Gloves', index: 0, gem: 'gem_rubi_t1' }] })] });
  assert.equal(r.ok, true);
  assert.equal(r.warnings[0].code, 'unknown_host_item');
});

test('engastar / trocar / remover / desequipar seguem as regras do cliente', () => {
  let st = { level: 40, equipped: { Armor: 'arm_exo' }, sockets: [], bag: { gem_rubi_t1: 1, gem_rubi_t2: 1 } };
  let r = rules.socket(st, { slot: 'Armor', index: 0, gem: 'gem_rubi_t1' });
  assert.equal(r.code, 'socketed');
  assert.equal(r.state.bag.gem_rubi_t1, undefined, 'consome a gema');
  st = r.state;
  assert.equal(rules.socket(st, { slot: 'Armor', index: 0, gem: 'gem_rubi_t1' }).code, 'gem_not_owned');
  r = rules.socket(st, { slot: 'Armor', index: 0, gem: 'gem_rubi_t2' });
  assert.equal(r.code, 'replaced');
  assert.equal(r.previous, 'gem_rubi_t1');
  assert.equal(r.state.bag.gem_rubi_t1, 1, 'anterior volta à bolsa');
  st = r.state;
  assert.equal(rules.socket(st, { slot: 'Armor', index: 5, gem: 'gem_rubi_t1' }).code, 'socket_out_of_range');
  assert.equal(rules.socket(st, { slot: 'Ring', index: 0, gem: 'gem_rubi_t1' }).code, 'no_item_equipped');
  r = rules.unsocket(st, { slot: 'Armor', index: 0 });
  assert.equal(r.code, 'removed');
  assert.equal(r.state.bag.gem_rubi_t2, 1);
  assert.equal(rules.unsocket(r.state, { slot: 'Armor', index: 0 }).code, 'socket_already_empty');
  st = rules.socket(r.state, { slot: 'Armor', index: 1, gem: 'gem_rubi_t2' }).state;
  r = rules.returnAllFromSlot(st, 'Armor');
  assert.equal(r.returned, 1);
  assert.equal(r.state.sockets.length, 0);
  // locked unique
  const u = { level: 14, equipped: { Weapon: 'wpn_unique' }, sockets: [], bag: { gem_rubi_t1: 1 } };
  const lk = rules.socket(u, { slot: 'Weapon', index: 0, gem: 'gem_rubi_t1' });
  assert.equal(lk.code, 'socket_locked');
  assert.equal(lk.requiredLevel, 15);
});

test('modo de validação por env', () => {
  assert.equal(gemValidationMode({}), 'enforce');
  assert.equal(gemValidationMode({ PD_GEM_VALIDATION: 'report' }), 'report');
  assert.equal(gemValidationMode({ PD_GEM_VALIDATION: 'off' }), 'off');
  assert.equal(gemValidationMode({ PD_GEM_VALIDATION: 'xyz' }), 'enforce');
});

test('catálogo real exportado do Unity: 36 gemas e itens com encaixe', { skip: !fs.existsSync(GEM_CATALOG_PATH) }, () => {
  const cat = loadGemCatalog();
  assert.equal(cat.gems.size, 36);
  assert.ok(cat.items.size > 0);
  const real = createGemRules(cat);
  assert.equal(real.publicSummary().gems.length, 36);
  for (const it of cat.items.values()) assert.ok(it.gemSlots >= 0 && it.gemSlots <= 5);
});

async function startApp(gemMode = 'enforce') {
  const db = openAccountDatabase(':memory:');
  const store = createAccountStore(db, { gemRules: rules, gemMode });
  const app = createMatchApp(createPvPServerState(), async () => {}, { accountHandler: createAccountHttpHandler(store), gemRules: rules });
  await new Promise((r) => app.listen(0, '127.0.0.1', r));
  const base = `http://127.0.0.1:${app.address().port}`;
  const call = async (method, p, body, token) => {
    const headers = { 'Content-Type': 'application/json' };
    if (token) headers.Authorization = `Bearer ${token}`;
    const r = await fetch(base + p, { method, headers, body: body === undefined ? undefined : JSON.stringify(body) });
    return { status: r.status, body: await r.json() };
  };
  return { app, call };
}

test('PUT do save valida data.gems: 422 se adulterado, 200 se válido ou legado', async () => {
  const { app, call } = await startApp();
  try {
    const reg = await call('POST', '/api/account/register', { email: 'gemas@teste.com', username: 'gemas01', password: 'segredo123' });
    assert.equal(reg.status, 201);
    const token = reg.body.token;

    const legacy = await call('PUT', '/api/account/saves/save_slot_1', { data: { format: 'pd-raw-v1', content: 'ENC1:x' }, baseVersion: 0 }, token);
    assert.equal(legacy.status, 200);

    const bad = await call('PUT', '/api/account/saves/save_slot_1', {
      data: { format: 'pd-raw-v1', content: 'ENC1:y', gems: { v: 1, heroes: [hero({ sockets: [{ slot: 'Armor', index: 4, gem: 'gem_rubi_t1', host: 'arm_exo' }] })], bag: [] } },
      baseVersion: 1,
    }, token);
    assert.equal(bad.status, 422);
    assert.equal(bad.body.code, 'invalid_gem_sockets');
    assert.equal(bad.body.errors[0].code, 'socket_out_of_range');

    const ok = await call('PUT', '/api/account/saves/save_slot_1', {
      data: { format: 'pd-raw-v1', content: 'ENC1:z', gems: { v: 1, heroes: [hero()], bag: [{ id: 'gem_rubi_t2', qty: 2 }] } },
      baseVersion: 1,
    }, token);
    assert.equal(ok.status, 200, JSON.stringify(ok.body));
    assert.equal(ok.body.version, 2);

    // manifesto vazio (JsonUtility serializa null como objeto vazio) é aceito
    const empty = await call('PUT', '/api/account/saves/save_slot_1', { data: { format: 'pd-raw-v1', content: 'ENC1:w', gems: { v: 1, heroes: [], bag: [] } }, baseVersion: 2 }, token);
    assert.equal(empty.status, 200);
  } finally {
    app.close();
  }
});

test('modo report aceita o save e devolve avisos', async () => {
  const { app, call } = await startApp('report');
  try {
    const reg = await call('POST', '/api/account/register', { email: 'gemas2@teste.com', username: 'gemas02', password: 'segredo123' });
    const res = await call('PUT', '/api/account/saves/s1', {
      data: { content: 'x', gems: { heroes: [hero({ sockets: [{ slot: 'Armor', index: 0, gem: 'gem_fake_t1' }] })] } }, baseVersion: 0,
    }, reg.body.token);
    assert.equal(res.status, 200);
    assert.equal(res.body.gemWarnings[0].code, 'not_a_gem');
  } finally {
    app.close();
  }
});

test('rotas públicas /api/gems/rules, /validate e /simulate', async () => {
  const { app, call } = await startApp();
  try {
    const rulesRes = await call('GET', '/api/gems/rules');
    assert.equal(rulesRes.status, 200);
    assert.deepEqual(rulesRes.body.uniqueWeaponUnlockLevels, [15, 30, 50, 70, 85]);
    assert.equal(rulesRes.body.gems.length, 3);

    const v = await call('POST', '/api/gems/validate', { gems: { heroes: [hero()] } });
    assert.equal(v.status, 200);
    assert.equal(v.body.heroes.kael.atk, 4);

    const sim = await call('POST', '/api/gems/simulate', {
      state: { level: 40, equipped: { Armor: 'arm_exo' }, sockets: [], bag: { gem_diamante_t4: 1 } },
      action: 'socket', slot: 'Armor', index: 1, gem: 'gem_diamante_t4',
    });
    assert.equal(sim.status, 200);
    assert.equal(sim.body.code, 'socketed');
    assert.equal(sim.body.totals.maxHp, 170);

    const simBad = await call('POST', '/api/gems/simulate', { state: { level: 1, equipped: {}, sockets: [], bag: {} }, action: 'socket', slot: 'Armor', index: 0, gem: 'gem_rubi_t1' });
    assert.equal(simBad.status, 422);
    assert.equal(simBad.body.code, 'no_item_equipped');
  } finally {
    app.close();
  }
});
