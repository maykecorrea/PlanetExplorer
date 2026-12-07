import test from 'node:test';
import assert from 'node:assert/strict';
import { createGemRules, normalizeCatalog, loadGemCatalog } from '../gem_sockets.mjs';
import { createMatchApp, createPvPServerState } from '../server.mjs';

const FIXTURE = normalizeCatalog({
  gems: [{ id: 'gem_rubi_t1', family: 'rubi', tier: 1, atk: 4 }],
  items: [{ id: 'wpn_espada_do_destino', slot: 'Weapon', gemSlots: 2 }],
  destinySwordId: 'wpn_espada_do_destino',
  destinyCrystals: [{ id: 'crystal_01_materia', fragment: 1, socketIndex: 100 }],
  protectedItems: [
    { id: 'relic_cristal_genese_viva', reason: 'historical' },
    { id: 'wpn_espada_do_destino', reason: 'historical' },
    { id: 'pet_pug', reason: 'pet' },
  ],
});
const rules = createGemRules(FIXTURE);

test('históricos e Pets: venda/descarte/listagem recusados; itens comuns liberados', () => {
  for (const action of ['sell', 'discard', 'list', 'trade']) {
    assert.deepEqual(rules.validateItemAction({ action, itemId: 'relic_cristal_genese_viva' }).code, 'item_protected');
    assert.equal(rules.validateItemAction({ action, itemId: 'pet_pug' }).reason, 'pet');
    assert.equal(rules.validateItemAction({ action, itemId: 'crystal_01_materia' }).code, 'item_protected', 'cristais protegidos mesmo fora da lista');
    assert.equal(rules.validateItemAction({ action, itemId: 'ore_iron' }).ok, true);
  }
  assert.equal(rules.validateItemAction({ action: 'eat', itemId: 'ore_iron' }).code, 'invalid_action');
});

test('manifesto com itemActions de item protegido é recusado', () => {
  const r = rules.validateManifest({ heroes: [], bag: [], itemActions: [{ action: 'sell', itemId: 'relic_cristal_genese_viva' }, { action: 'discard', itemId: 'ore_iron' }] });
  assert.equal(r.ok, false);
  assert.deepEqual(r.errors.map((e) => e.code), ['protected_item_action']);
});

test('catálogo legado (sem protectedItems) continua aceitando tudo (fallback)', () => {
  const legacy = createGemRules(normalizeCatalog({ gems: [], items: [] }));
  assert.equal(legacy.validateItemAction({ action: 'sell', itemId: 'relic_cristal_genese_viva' }).ok, true);
  assert.equal(legacy.validateManifest({ heroes: [], bag: [] }).ok, true);
});

test('catálogo exportado do Unity protege os 7 cristais, a Gênese, a Espada e todos os Pets', () => {
  const r = createGemRules(loadGemCatalog());
  for (const id of ['crystal_01_materia', 'crystal_07_polaridade', 'relic_cristal_genese_viva', 'wpn_espada_do_destino', 'relic_dimensional_ring', 'key_vaelmora_chave_1_arvore'])
    assert.equal(r.protectedInfo(id)?.reason, 'historical', id);
  for (const id of ['pet_pug', 'pet_roundrover', 'pet_spacesgip'])
    assert.equal(r.protectedInfo(id)?.reason, 'pet', id);
  assert.equal(r.protectedInfo('gem_rubi_t1'), null);
});

test('rota POST /api/items/check', async () => {
  const app = createMatchApp(createPvPServerState(), async () => {}, { gemRules: rules });
  await new Promise((r) => app.listen(0, '127.0.0.1', r));
  const base = `http://127.0.0.1:${app.address().port}`;
  try {
    const post = (body) => fetch(base + '/api/items/check', { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify(body) });
    const a = await post({ action: 'sell', itemId: 'pet_pug' });
    assert.equal(a.status, 422);
    assert.equal((await a.json()).code, 'item_protected');
    const b = await post({ action: 'sell', itemId: 'ore_iron' });
    assert.equal(b.status, 200);
  } finally { app.close(); }
});
