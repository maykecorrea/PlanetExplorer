import test from 'node:test';
import assert from 'node:assert/strict';
import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';
import {
  BASE_BUILDING_CATALOG,
  DEMOLISH_REFUND_RATIO,
  EXPANDED_BASE_BUILDING_CATALOG,
  HEADQUARTERS_ID,
  canAffordCost,
  computeDemolishRefund,
  evaluateBaseAction,
  getBuildingDef,
  getPublicBaseCatalogSummary,
  getRotatedSize,
  simulateBaseAction,
} from '../terra_nova_base.mjs';

const __dirname = path.dirname(fileURLToPath(import.meta.url));
const REPO_ROOT = path.resolve(__dirname, '..', '..');

const HQ_STATE = () => [
  { buildingId: HEADQUARTERS_ID, originX: 9, originZ: -2, rotationQuarterTurns: 0 },
];

const RICH_WALLET = () => ({ sovereigns: 5000, metals: 100, minerals: 100, organic: 100 });

test('Catálogo server-side espelha exatamente os 7 prédios de BaseBuildingCatalog.cs', () => {
  const csPath = path.join(REPO_ROOT, 'Game/Assets/Scripts/Core/Base/BaseBuildingCatalog.cs');
  const csText = fs.readFileSync(csPath, 'utf8');

  const summary = getPublicBaseCatalogSummary();
  assert.equal(summary.totalBuildings, 7);
  assert.equal(summary.paletteCount, 6);
  assert.equal(summary.demolishRefundRatio, 0.5);

  for (const b of BASE_BUILDING_CATALOG) {
    assert.equal(b.cost.organic, 0, `Custo de organic deve ser 0 em ${b.id}`);
    assert.ok(
      csText.includes(b.isHeadquarters ? 'Id = HeadquartersId' : `Id = "${b.id}"`),
      `ID ausente em BaseBuildingCatalog.cs: ${b.id}`
    );
    const thumbPath = path.join(REPO_ROOT, `Game/Assets/Resources/Textures/UI/BaseBuild/thumb_${b.id}.png`);
    assert.ok(fs.existsSync(thumbPath), `Miniatura 2D ausente: ${thumbPath}`);
  }
  for (const b of EXPANDED_BASE_BUILDING_CATALOG) {
    assert.equal(b.cost.organic, 0, `Custo de organic deve ser 0 em ${b.id}`);
  }
  assert.equal(
    canAffordCost({ sovereigns: 500, metals: 20, minerals: 10, organic: 0 }, { sovereigns: 100, metals: 10, minerals: 5, organic: 99 }),
    true
  );
});

test('Assets críticos de Terra Nova (USS AAA, SFX, ambiente, mundo JSON e modelos) existem no projeto', () => {
  const requiredFiles = [
    'Game/Assets/Resources/UI/TerraNovaBaseAaa.uss',
    'Game/Assets/Resources/UI/TerraNovaBaseAaa.uss.meta',
    'Game/Assets/Resources/Models/TerraNovaBase/tnb_world.json',
    'Game/Assets/Resources/Models/TerraNovaBase/tnb_terrain.fbx',
    'Game/Assets/Resources/Models/TerraNovaBase/tnb_props.fbx',
    'Game/Assets/Resources/Audio/SFX/ui/sfx_base_build_confirm.wav',
    'Game/Assets/Resources/Audio/SFX/world/sfx_world_amb_terranova_base_loop_01.wav',
  ];
  for (const rel of requiredFiles) {
    assert.ok(fs.existsSync(path.join(REPO_ROOT, rel)), `Asset obrigatório ausente: ${rel}`);
  }
});

test('Rotação da Plataforma Estelar (3x2 <-> 2x3) e validação de zona/fazenda/sobreposição/revelação', () => {
  const pad = getBuildingDef('starship_pad');
  assert.deepEqual(getRotatedSize(pad, 0), { width: 3, depth: 2, rotationQuarterTurns: 0 });
  assert.deepEqual(getRotatedSize(pad, 1), { width: 2, depth: 3, rotationQuarterTurns: 1 });
  assert.deepEqual(getRotatedSize(pad, -1), { width: 2, depth: 3, rotationQuarterTurns: 3 });

  // Fora da zona [-15..15]
  const out = evaluateBaseAction({
    action: 'place',
    buildingId: 'barracks_factory',
    originX: 15,
    originZ: 0,
    buildings: HQ_STATE(),
    wallet: RICH_WALLET(),
  });
  assert.equal(out.ok, false);
  assert.equal(out.code, 'OutOfZone');

  // Dentro da fazenda [-6..4, -5..5]
  const farm = evaluateBaseAction({
    action: 'place',
    buildingId: 'barracks_factory',
    originX: 2,
    originZ: 0,
    buildings: HQ_STATE(),
    wallet: RICH_WALLET(),
  });
  assert.equal(farm.ok, false);
  assert.equal(farm.code, 'BlockedGround');

  // Sobreposição com o QG em (9, -2)
  const overlap = evaluateBaseAction({
    action: 'place',
    buildingId: 'barracks_factory',
    originX: 10,
    originZ: -1,
    buildings: HQ_STATE(),
    wallet: RICH_WALLET(),
  });
  assert.equal(overlap.ok, false);
  assert.equal(overlap.code, 'Overlap');

  // Longe do raio de revelação do QG
  const far = evaluateBaseAction({
    action: 'place',
    buildingId: 'barracks_factory',
    originX: -14,
    originZ: -14,
    buildings: HQ_STATE(),
    wallet: RICH_WALLET(),
  });
  assert.equal(far.ok, false);
  assert.equal(far.code, 'NotRevealed');
});

test('Ciclo completo autoritativo: construir -> mover/girar grátis -> demolir com reembolso 50% -> reconstruir', () => {
  let buildings = HQ_STATE();
  let wallet = RICH_WALLET();

  // 1. Construir Quartel próximo ao QG
  const built = simulateBaseAction({
    action: 'place',
    buildingId: 'barracks_factory',
    originX: 9,
    originZ: -6,
    rotationQuarterTurns: 0,
    buildings,
    wallet,
  });
  assert.equal(built.ok, true, built.message);
  assert.equal(built.buildings.length, 2);
  assert.equal(built.wallet.sovereigns, 5000 - 450);
  assert.equal(built.wallet.metals, 100 - 12);
  assert.equal(built.wallet.organic, 100);
  assert.equal(built.spent.organic, 0);
  buildings = built.buildings;
  wallet = built.wallet;

  // 2. Tentar construir um 2º Quartel deve falhar (LimitReached)
  const dup = simulateBaseAction({
    action: 'place',
    buildingId: 'barracks_factory',
    originX: 6,
    originZ: -6,
    buildings,
    wallet,
  });
  assert.equal(dup.ok, false);
  assert.equal(dup.code, 'LimitReached');

  // 3. Mover / girar no mesmo espaço (ignora própria pegada antiga, custo 0!)
  const moved = simulateBaseAction({
    action: 'move',
    buildingId: 'barracks_factory',
    originX: 9,
    originZ: -6,
    rotationQuarterTurns: 1,
    buildings,
    wallet,
  });
  assert.equal(moved.ok, true, moved.message);
  assert.equal(moved.wallet.sovereigns, wallet.sovereigns);
  assert.equal(moved.wallet.organic, wallet.organic);
  const movedBarracks = moved.buildings.find((b) => b.buildingId === 'barracks_factory');
  assert.equal(movedBarracks.rotationQuarterTurns, 1);
  buildings = moved.buildings;

  // 4. Proteção do Quartel General contra demolição e movimento
  const hqDemolish = simulateBaseAction({
    action: 'demolish',
    buildingId: HEADQUARTERS_ID,
    buildings,
    wallet,
  });
  assert.equal(hqDemolish.ok, false);
  assert.equal(hqDemolish.code, 'HeadquartersProtected');

  const hqMove = simulateBaseAction({
    action: 'move',
    buildingId: HEADQUARTERS_ID,
    originX: 6,
    originZ: -2,
    buildings,
    wallet,
  });
  assert.equal(hqMove.ok, false);
  assert.equal(hqMove.code, 'HeadquartersProtected');

  // 5. Demolir Quartel devolve exatamente 50% dos recursos (organic sempre 0 e intocado) e libera reconstrução
  const expectedRefund = computeDemolishRefund(getBuildingDef('barracks_factory'));
  assert.deepEqual(expectedRefund, {
    sovereigns: Math.floor(450 * DEMOLISH_REFUND_RATIO),
    metals: Math.floor(12 * DEMOLISH_REFUND_RATIO),
    minerals: Math.floor(6 * DEMOLISH_REFUND_RATIO),
    organic: 0,
  });

  const demolished = simulateBaseAction({
    action: 'demolish',
    buildingId: 'barracks_factory',
    buildings,
    wallet,
  });
  assert.equal(demolished.ok, true, demolished.message);
  assert.equal(demolished.buildings.length, 1);
  assert.equal(demolished.wallet.sovereigns, wallet.sovereigns + expectedRefund.sovereigns);
  assert.equal(demolished.wallet.metals, wallet.metals + expectedRefund.metals);
  assert.equal(demolished.wallet.minerals, wallet.minerals + expectedRefund.minerals);
  assert.equal(demolished.wallet.organic, wallet.organic);

  // 6. Reconstruir depois da demolição funciona sem exigir organic
  const rebuilt = simulateBaseAction({
    action: 'place',
    buildingId: 'barracks_factory',
    originX: 9,
    originZ: -6,
    rotationQuarterTurns: 2,
    buildings: demolished.buildings,
    wallet: { ...demolished.wallet, organic: 0 },
  });
  assert.equal(rebuilt.ok, true, rebuilt.message);
  assert.equal(rebuilt.buildings.length, 2);
  assert.equal(rebuilt.wallet.organic, 0);
  assert.equal(rebuilt.spent.organic, 0);
});
