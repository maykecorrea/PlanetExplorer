import test from 'node:test';
import assert from 'node:assert/strict';
import { createGemRules, normalizeCatalog, loadGemCatalog } from '../gem_sockets.mjs';

const CRYSTALS = [
  'crystal_01_materia', 'crystal_02_chama_solar', 'crystal_03_cinetico', 'crystal_04_passado',
  'crystal_05_futuro', 'crystal_06_vida', 'crystal_07_polaridade',
];
const FIXTURE = normalizeCatalog({
  version: 2,
  uniqueWeaponUnlockLevels: [15, 30, 50, 70, 85],
  gems: [{ id: 'gem_rubi_t1', family: 'rubi', tier: 1, atk: 4 }],
  items: [
    { id: 'wpn_espada_do_destino', slot: 'Weapon', gemSlots: 2, unique: false },
    { id: 'arm_exo', slot: 'Armor', gemSlots: 2, unique: false },
    { id: 'wpn_other', slot: 'Weapon', gemSlots: 2, unique: false },
  ],
  destinySwordId: 'wpn_espada_do_destino',
  destinySocketBase: 100,
  destinyCrystals: CRYSTALS.map((id, i) => ({ id, fragment: i + 1, socketIndex: 100 + i, name: id, crit: i === 4 ? 0.1 : 0, aspd: i === 2 ? 0.12 : 0 })),
});
const rules = createGemRules(FIXTURE);
const SWORD = 'wpn_espada_do_destino';

const hero = (sockets, over = {}) => ({
  heroId: 'kael', level: 20,
  equipped: [{ slot: 'Weapon', itemId: SWORD }, { slot: 'Armor', itemId: 'arm_exo' }],
  sockets, ...over,
});
const codes = (r) => r.errors.map((e) => e.code);

test('cristal no seu encaixe do destino é válido e soma bônus', () => {
  const r = rules.validateManifest({ heroes: [hero([
    { slot: 'Weapon', index: 100, gem: 'crystal_01_materia', host: SWORD },
    { slot: 'Weapon', index: 104, gem: 'crystal_05_futuro', host: SWORD },
    { slot: 'Weapon', index: 0, gem: 'gem_rubi_t1', host: SWORD },
  ])], bag: [{ id: 'crystal_03_cinetico', qty: 1 }] });
  assert.equal(r.ok, true, JSON.stringify(r.errors));
  assert.equal(r.heroes.kael.count, 3);
  assert.equal(r.heroes.kael.destinyCrystals, 2);
  assert.equal(r.heroes.kael.crit, 0.1);
  assert.equal(r.heroes.kael.atk, 4);
});

test('encaixe do destino aceita SOMENTE o cristal correspondente', () => {
  const r = rules.validateManifest({ heroes: [hero([{ slot: 'Weapon', index: 100, gem: 'crystal_02_chama_solar', host: SWORD }])] });
  assert.deepEqual(codes(r), ['wrong_destiny_crystal']);
  assert.equal(r.errors[0].expected, 'crystal_01_materia');
});

test('cristal recusado em encaixe comum; gema comum recusada em encaixe do destino', () => {
  const a = rules.validateManifest({ heroes: [hero([{ slot: 'Armor', index: 0, gem: 'crystal_01_materia', host: 'arm_exo' }])] });
  assert.deepEqual(codes(a), ['crystal_needs_destiny_socket']);
  const b = rules.validateManifest({ heroes: [hero([{ slot: 'Weapon', index: 0, gem: 'crystal_01_materia', host: SWORD }])] });
  assert.deepEqual(codes(b), ['crystal_needs_destiny_socket']);
  const c = rules.validateManifest({ heroes: [hero([{ slot: 'Weapon', index: 101, gem: 'gem_rubi_t1', host: SWORD }])] });
  assert.deepEqual(codes(c), ['destiny_socket_only_for_crystal']);
});

test('encaixe do destino exige a Espada do Destino', () => {
  const r = rules.validateManifest({ heroes: [hero([{ slot: 'Weapon', index: 100, gem: 'crystal_01_materia', host: 'wpn_other' }],
    { equipped: [{ slot: 'Weapon', itemId: 'wpn_other' }] })] });
  assert.deepEqual(codes(r), ['destiny_socket_requires_sword']);
  const out = rules.validateManifest({ heroes: [hero([{ slot: 'Weapon', index: 107, gem: 'crystal_01_materia', host: SWORD }])] });
  assert.deepEqual(codes(out), ['crystal_needs_destiny_socket']);
});

test('cristais são únicos: bolsa + encaixes de toda a party ≤ 1', () => {
  const dupBag = rules.validateManifest({ heroes: [hero([{ slot: 'Weapon', index: 100, gem: 'crystal_01_materia', host: SWORD }])],
    bag: [{ id: 'crystal_01_materia', qty: 1 }] });
  assert.deepEqual(codes(dupBag), ['destiny_crystal_duplicate']);
  const qty2 = rules.validateManifest({ heroes: [], bag: [{ id: 'crystal_06_vida', qty: 2 }] });
  assert.deepEqual(codes(qty2), ['bag_invalid_qty']);
  const twoHeroes = rules.validateManifest({ heroes: [
    hero([{ slot: 'Weapon', index: 105, gem: 'crystal_06_vida', host: SWORD }]),
    hero([{ slot: 'Weapon', index: 105, gem: 'crystal_06_vida', host: SWORD }], { heroId: 'lyra' }),
  ] });
  assert.deepEqual(codes(twoHeroes), ['destiny_crystal_duplicate']);
});

test('simulação: engastar/remover/desequipar com cristais (remoção grátis, volta à bolsa)', () => {
  const st = { level: 10, equipped: { Weapon: SWORD }, sockets: [], bag: { crystal_04_passado: 1, gem_rubi_t1: 1 } };
  assert.equal(rules.socket(st, { slot: 'Weapon', index: 100, gem: 'crystal_04_passado' }).code, 'wrong_destiny_crystal');
  assert.equal(rules.socket(st, { slot: 'Weapon', index: 0, gem: 'crystal_04_passado' }).code, 'crystal_needs_destiny_socket');
  assert.equal(rules.socket(st, { slot: 'Weapon', index: 103, gem: 'gem_rubi_t1' }).code, 'destiny_socket_only_for_crystal');
  assert.equal(rules.socket(st, { slot: 'Weapon', index: 104, gem: 'crystal_05_futuro' }).code, 'gem_not_owned');
  const ok = rules.socket(st, { slot: 'Weapon', index: 103, gem: 'crystal_04_passado' });
  assert.equal(ok.ok, true);
  assert.equal(ok.state.bag.crystal_04_passado, undefined);
  const off = rules.unsocket(ok.state, { slot: 'Weapon', index: 103 });
  assert.equal(off.ok, true);
  assert.equal(off.state.bag.crystal_04_passado, 1);
  const un = rules.returnAllFromSlot(ok.state, 'Weapon');
  assert.equal(un.returned, 1);
  assert.equal(un.state.bag.crystal_04_passado, 1);
  const other = { ...st, equipped: { Weapon: 'wpn_other' } };
  assert.equal(rules.socket(other, { slot: 'Weapon', index: 103, gem: 'crystal_04_passado' }).code, 'destiny_socket_requires_sword');
});

test('catálogo legado (sem destinyCrystals): cristais continuam recusados como antes', () => {
  const legacy = createGemRules(normalizeCatalog({ gems: [{ id: 'gem_rubi_t1', family: 'rubi', tier: 1 }], items: [{ id: SWORD, slot: 'Weapon', gemSlots: 2 }] }));
  const r = legacy.validateManifest({ heroes: [hero([{ slot: 'Weapon', index: 100, gem: 'crystal_01_materia', host: SWORD }])] });
  assert.equal(r.ok, false);
  assert.deepEqual(codes(r), ['not_a_gem']);
});

test('catálogo exportado do Unity traz os 7 cristais na ordem dos encaixes da espada', () => {
  const cat = loadGemCatalog();
  assert.equal(cat.destinySwordId, SWORD);
  assert.equal(cat.crystals.size, 7);
  const r = createGemRules(cat);
  for (let i = 0; i < 7; i++) assert.ok(r.expectedCrystal(100 + i), `encaixe ${100 + i}`);
  assert.equal(r.publicSummary().destinyCrystals.length, 7);
});
