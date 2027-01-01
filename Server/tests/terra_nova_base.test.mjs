import test from 'node:test';
import assert from 'node:assert/strict';
import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';
import {
  BASE_BUILDING_CATALOG,
  DEFAULT_BUILD_ZONE,
  DEMOLISH_REFUND_RATIO,
  EXPANDED_BASE_BUILDING_CATALOG,
  EXPANDED_BUILD_ZONE,
  HEADQUARTERS_ID,
  MAX_BRIDGE_CHAIN_TILES,
  MAX_BUILDINGS_COUNT,
  MAX_TILE_LIST_LENGTH,
  canAffordCost,
  computeDemolishRefund,
  evaluateBaseAction,
  getBuildingDef,
  getPublicBaseCatalogSummary,
  getRotatedSize,
  simulateBaseAction,
} from '../terra_nova_base.mjs';
import { createMatchApp, createPvPServerState } from '../server.mjs';

const __dirname = path.dirname(fileURLToPath(import.meta.url));
const REPO_ROOT = path.resolve(__dirname, '..', '..');

const HQ_STATE = () => [
  { buildingId: HEADQUARTERS_ID, originX: 9, originZ: -2, rotationQuarterTurns: 0 },
];

const RICH_WALLET = () => ({ sovereigns: 5000, metals: 100, minerals: 100, organic: 100 });

test('Catálogo server-side espelha os 14 prédios (7 core + 7 expandidos) de BaseBuildingCatalog.cs', () => {
  const csPath = path.join(REPO_ROOT, 'Game/Assets/Scripts/Core/Base/BaseBuildingCatalog.cs');
  const csText = fs.readFileSync(csPath, 'utf8');

  const summary = getPublicBaseCatalogSummary();
  assert.equal(summary.totalBuildings, 14);
  assert.equal(summary.paletteCount, 13);
  assert.equal(summary.coreBuildingsCount, 7);
  assert.equal(summary.demolishRefundRatio, 0.5);
  assert.deepEqual(summary.buildZone, EXPANDED_BUILD_ZONE);
  assert.deepEqual(summary.legacyBuildZone, DEFAULT_BUILD_ZONE);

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
    assert.ok(
      csText.includes(b.isHeadquarters ? 'Id = HeadquartersId' : `Id = "${b.id}"`),
      `ID expandido ausente em BaseBuildingCatalog.cs: ${b.id}`
    );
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

  // Fora da zona expandida padrão [-24..24]
  const out = evaluateBaseAction({
    action: 'place',
    buildingId: 'barracks_factory',
    originX: 25,
    originZ: 0,
    buildings: HQ_STATE(),
    wallet: RICH_WALLET(),
  });
  assert.equal(out.ok, false);
  assert.equal(out.code, 'OutOfZone');

  // Borda x=15 é aceita em EXPANDED_BUILD_ZONE, mas rejeitada na DEFAULT_BUILD_ZONE legada [-15..15]
  const inExpanded = evaluateBaseAction({
    action: 'place',
    buildingId: 'barracks_factory',
    originX: 15,
    originZ: 0,
    buildings: HQ_STATE(),
    wallet: RICH_WALLET(),
  });
  assert.equal(inExpanded.ok, true);
  const outLegacy = evaluateBaseAction({
    action: 'place',
    buildingId: 'barracks_factory',
    originX: 15,
    originZ: 0,
    buildings: HQ_STATE(),
    wallet: RICH_WALLET(),
    zone: DEFAULT_BUILD_ZONE,
  });
  assert.equal(outLegacy.ok, false);
  assert.equal(outLegacy.code, 'OutOfZone');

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

test('Multi-instância com sourceOriginX/sourceOriginZ em move/demolish e paridade allRevealedBefore', () => {
  let buildings = HQ_STATE();
  let wallet = RICH_WALLET();

  // Construir 2 torretas anu_defense_turret (maxCount: 8, 1x1)
  const t1 = simulateBaseAction({
    action: 'place',
    buildingId: 'anu_defense_turret',
    originX: 13,
    originZ: -2,
    buildings,
    wallet,
  });
  assert.equal(t1.ok, true, t1.message);
  buildings = t1.buildings;
  wallet = t1.wallet;

  const t2 = simulateBaseAction({
    action: 'place',
    buildingId: 'anu_defense_turret',
    originX: 13,
    originZ: -4,
    buildings,
    wallet,
  });
  assert.equal(t2.ok, true, t2.message);
  buildings = t2.buildings;
  wallet = t2.wallet;
  assert.equal(buildings.filter((b) => b.buildingId === 'anu_defense_turret').length, 2);

  // sourceOriginX/Z inválidos (apenas um informado, boolean, NaN) -> InvalidSourceOrigin
  for (const bad of [
    { sourceOriginX: 13 },
    { sourceOriginZ: -4 },
    { sourceOriginX: true, sourceOriginZ: -4 },
    { sourceOriginX: Number.NaN, sourceOriginZ: -4 },
    { sourceOriginX: 13, sourceOriginZ: Infinity },
  ]) {
    const badMove = evaluateBaseAction({
      action: 'move',
      buildingId: 'anu_defense_turret',
      originX: 14,
      originZ: -4,
      buildings,
      wallet,
      ...bad,
    });
    assert.equal(badMove.ok, false, JSON.stringify(bad));
    assert.equal(badMove.code, 'InvalidSourceOrigin', JSON.stringify(bad));

    const badDem = evaluateBaseAction({
      action: 'demolish',
      buildingId: 'anu_defense_turret',
      buildings,
      wallet,
      ...bad,
    });
    assert.equal(badDem.ok, false, JSON.stringify(bad));
    assert.equal(badDem.code, 'InvalidSourceOrigin', JSON.stringify(bad));
  }

  // Origem inexistente -> NotBuilt
  const missingSrc = evaluateBaseAction({
    action: 'move',
    buildingId: 'anu_defense_turret',
    sourceOriginX: 19,
    sourceOriginZ: 19,
    originX: 14,
    originZ: -4,
    buildings,
    wallet,
  });
  assert.equal(missingSrc.ok, false);
  assert.equal(missingSrc.code, 'NotBuilt');

  // Mover APENAS a segunda torreta (13, -4) -> (14, -4), preservando (13, -2) intacta
  const moved = simulateBaseAction({
    action: 'move',
    buildingId: 'anu_defense_turret',
    sourceOriginX: 13,
    sourceOriginZ: -4,
    originX: 14,
    originZ: -4,
    buildings,
    wallet,
  });
  assert.equal(moved.ok, true, moved.message);
  assert.equal(moved.sourceOriginX, 13);
  assert.equal(moved.sourceOriginZ, -4);
  assert.equal(moved.wallet.sovereigns, wallet.sovereigns);
  const turretsAfterMove = moved.buildings.filter((b) => b.buildingId === 'anu_defense_turret');
  assert.equal(turretsAfterMove.length, 2);
  assert.ok(turretsAfterMove.some((b) => b.originX === 13 && b.originZ === -2));
  assert.ok(turretsAfterMove.some((b) => b.originX === 14 && b.originZ === -4));
  buildings = moved.buildings;

  // Demolir APENAS a primeira torreta (13, -2), preservando (14, -4) intacta e reembolsando 50%
  const expectedRefund = computeDemolishRefund(getBuildingDef('anu_defense_turret'));
  const demolished = simulateBaseAction({
    action: 'demolish',
    buildingId: 'anu_defense_turret',
    sourceOriginX: 13,
    sourceOriginZ: -2,
    buildings,
    wallet,
  });
  assert.equal(demolished.ok, true, demolished.message);
  assert.equal(demolished.wallet.sovereigns, wallet.sovereigns + expectedRefund.sovereigns);
  const turretsAfterDem = demolished.buildings.filter((b) => b.buildingId === 'anu_defense_turret');
  assert.equal(turretsAfterDem.length, 1);
  assert.equal(turretsAfterDem[0].originX, 14);
  assert.equal(turretsAfterDem[0].originZ, -4);

  // allRevealedBefore: relé posicionado na borda da revelação do QG (20, -1) pode mover para (23, -1),
  // que estava revelado pelo próprio relé antes da remoção, mas NÃO pelo QG sozinho.
  const relayPlaced = simulateBaseAction({
    action: 'place',
    buildingId: 'anu_relay_beacon',
    originX: 20,
    originZ: -1,
    buildings: HQ_STATE(),
    wallet: RICH_WALLET(),
  });
  assert.equal(relayPlaced.ok, true, relayPlaced.message);

  // Sem o relé, (23, -1) estaria NotRevealed para um novo prédio
  const checkWithoutRelay = evaluateBaseAction({
    action: 'place',
    buildingId: 'anu_defense_turret',
    originX: 23,
    originZ: -1,
    buildings: HQ_STATE(),
    wallet: RICH_WALLET(),
  });
  assert.equal(checkWithoutRelay.ok, false);
  assert.equal(checkWithoutRelay.code, 'NotRevealed');

  // Mover o próprio relé para (23, -1) passa via allRevealedBefore
  const edgeMove = evaluateBaseAction({
    action: 'move',
    buildingId: 'anu_relay_beacon',
    sourceOriginX: 20,
    sourceOriginZ: -1,
    originX: 23,
    originZ: -1,
    buildings: relayPlaced.buildings,
    wallet: relayPlaced.wallet,
  });
  assert.equal(edgeMove.ok, true, edgeMove.message);
  assert.equal(edgeMove.code, 'None');
  assert.ok(edgeMove.tiles.every((t) => t.valid));

  // Mover para fora até do próprio raio anterior continua falhando com NotRevealed
  const tooFarMove = evaluateBaseAction({
    action: 'move',
    buildingId: 'anu_relay_beacon',
    sourceOriginX: 20,
    sourceOriginZ: -1,
    originX: -20,
    originZ: -20,
    buildings: relayPlaced.buildings,
    wallet: relayPlaced.wallet,
  });
  assert.equal(tooFarMove.ok, false);
  assert.equal(tooFarMove.code, 'NotRevealed');
});

test('HTTP /api/base/{catalog,validate,simulate}: catálogo expandido, validação 200/422 e simulação completa', async () => {
  const app = createMatchApp(createPvPServerState(), async () => {});
  await new Promise((resolve) => app.listen(0, '127.0.0.1', resolve));
  const baseUrl = `http://127.0.0.1:${app.address().port}`;
  const req = async (method, urlPath, body = null) => {
    const headers = { Accept: 'application/json' };
    if (body !== null) headers['Content-Type'] = 'application/json';
    const res = await fetch(baseUrl + urlPath, {
      method,
      headers,
      body: body !== null ? JSON.stringify(body) : undefined,
    });
    return { status: res.status, body: await res.json() };
  };

  try {
    // GET /api/base/catalog
    const cat = await req('GET', '/api/base/catalog');
    assert.equal(cat.status, 200);
    assert.equal(cat.body.ok, true);
    assert.equal(cat.body.totalBuildings, 14);
    assert.equal(cat.body.coreBuildingsCount, 7);
    assert.equal(cat.body.paletteCount, 13);
    assert.deepEqual(cat.body.buildZone, EXPANDED_BUILD_ZONE);
    assert.deepEqual(cat.body.legacyBuildZone, DEFAULT_BUILD_ZONE);
    assert.equal(cat.body.buildings.length, 14);

    // POST /api/base/validate (ok e falhas 422)
    const valOk = await req('POST', '/api/base/validate', {
      action: 'place',
      buildingId: 'anu_defense_turret',
      originX: 15,
      originZ: 0,
      buildings: HQ_STATE(),
      wallet: RICH_WALLET(),
    });
    assert.equal(valOk.status, 200);
    assert.equal(valOk.body.ok, true);

    const valOut = await req('POST', '/api/base/validate', {
      action: 'place',
      buildingId: 'barracks_factory',
      originX: 25,
      originZ: 0,
      buildings: HQ_STATE(),
      wallet: RICH_WALLET(),
    });
    assert.equal(valOut.status, 422);
    assert.equal(valOut.body.ok, false);
    assert.equal(valOut.body.code, 'OutOfZone');

    const valBadSrc = await req('POST', '/api/base/validate', {
      action: 'move',
      buildingId: 'anu_defense_turret',
      sourceOriginX: 15,
      originX: 16,
      originZ: 0,
      buildings: HQ_STATE(),
      wallet: RICH_WALLET(),
    });
    assert.equal(valBadSrc.status, 422);
    assert.equal(valBadSrc.body.code, 'InvalidSourceOrigin');

    // POST /api/base/simulate: place x2 -> move específico -> demolish específico -> erro 422
    const p1 = await req('POST', '/api/base/simulate', {
      action: 'place',
      buildingId: 'anu_defense_turret',
      originX: 13,
      originZ: -2,
      buildings: HQ_STATE(),
      wallet: RICH_WALLET(),
    });
    assert.equal(p1.status, 200);
    assert.equal(p1.body.ok, true);
    assert.equal(p1.body.buildings.length, 2);

    const p2 = await req('POST', '/api/base/simulate', {
      action: 'place',
      buildingId: 'anu_defense_turret',
      originX: 13,
      originZ: -4,
      buildings: p1.body.buildings,
      wallet: p1.body.wallet,
    });
    assert.equal(p2.status, 200);
    assert.equal(p2.body.buildings.length, 3);

    const mv = await req('POST', '/api/base/simulate', {
      action: 'move',
      buildingId: 'anu_defense_turret',
      sourceOriginX: 13,
      sourceOriginZ: -4,
      originX: 14,
      originZ: -4,
      buildings: p2.body.buildings,
      wallet: p2.body.wallet,
    });
    assert.equal(mv.status, 200);
    assert.equal(mv.body.wallet.sovereigns, p2.body.wallet.sovereigns);

    const dm = await req('POST', '/api/base/simulate', {
      action: 'demolish',
      buildingId: 'anu_defense_turret',
      sourceOriginX: 13,
      sourceOriginZ: -2,
      buildings: mv.body.buildings,
      wallet: mv.body.wallet,
    });
    assert.equal(dm.status, 200);
    assert.equal(dm.body.buildings.length, 2);
    assert.ok(dm.body.buildings.some((b) => b.buildingId === 'anu_defense_turret' && b.originX === 14 && b.originZ === -4));

    const poor = await req('POST', '/api/base/simulate', {
      action: 'place',
      buildingId: 'anu_spire_tower',
      originX: 15,
      originZ: -2,
      buildings: dm.body.buildings,
      wallet: { sovereigns: 1, metals: 0, minerals: 0, organic: 0 },
    });
    assert.equal(poor.status, 422);
    assert.equal(poor.body.code, 'CannotAfford');
  } finally {
    await new Promise((resolve) => app.close(resolve));
  }
});

test('Wave 0 terra_nova_base: anu_bridge água/BFS (8 ok, 9 rejeitado, flutuante, auto-âncora), LimitReached, InvalidOrigin, tiles ruins, action e colonyFounded', () => {
  assert.equal(MAX_BRIDGE_CHAIN_TILES, 8);
  const bridgeDef = getBuildingDef('anu_bridge');
  assert.equal(bridgeDef.canPlaceOnWater, true);
  for (const b of EXPANDED_BASE_BUILDING_CATALOG) {
    if (b.id !== 'anu_bridge') {
      assert.ok(!b.canPlaceOnWater, `${b.id} não deve permitir água`);
    }
  }

  // HQ fora da água (z=-7..-6) e da fazenda (z=-5..5); água cobre x=6..24, z=-4..6
  const hqDry = [{ buildingId: HEADQUARTERS_ID, originX: 9, originZ: -7, rotationQuarterTurns: 0 }];
  const waterStrip = [];
  for (let x = 6; x <= 24; x++) {
    for (let z = -4; z <= 6; z++) {
      waterStrip.push({ x, z });
    }
  }
  const wallet = { sovereigns: 5000, metals: 500, minerals: 500, organic: 0 };

  // Prédio comum não pode ficar sobre água
  const nonBridgeOnWater = evaluateBaseAction({
    action: 'place',
    buildingId: 'anu_defense_turret',
    originX: 6,
    originZ: 0,
    buildings: hqDry,
    waterTiles: waterStrip,
    wallet,
  });
  assert.equal(nonBridgeOnWater.ok, false);
  assert.equal(nonBridgeOnWater.code, 'BlockedGround');

  // Ponte tocando terra seca (x=5, z=0) -> OK
  const anchoredBridge = evaluateBaseAction({
    action: 'place',
    buildingId: 'anu_bridge',
    originX: 6,
    originZ: 0,
    rotationQuarterTurns: 0,
    buildings: hqDry,
    waterTiles: waterStrip,
    wallet,
  });
  assert.equal(anchoredBridge.ok, true, anchoredBridge.message);

  // Ponte flutuante isolada no meio da água -> BlockedGround
  const floatingBridge = evaluateBaseAction({
    action: 'place',
    buildingId: 'anu_bridge',
    originX: 12,
    originZ: 0,
    rotationQuarterTurns: 0,
    buildings: hqDry,
    waterTiles: waterStrip,
    wallet,
  });
  assert.equal(floatingBridge.ok, false);
  assert.equal(floatingBridge.code, 'BlockedGround');

  // Cadeia BFS: b1=[6..8], b2=[9..11], b3=[12..14] em z=0
  const chainBuildings = [
    ...hqDry,
    { buildingId: 'anu_bridge', originX: 6, originZ: 0, rotationQuarterTurns: 0 },
    { buildingId: 'anu_bridge', originX: 9, originZ: 0, rotationQuarterTurns: 0 },
    { buildingId: 'anu_bridge', originX: 12, originZ: 0, rotationQuarterTurns: 0 },
  ];

  // Rotacionada 1x3 em (13, 1): 8 tiles de ponte até terra seca (x=5, z=0) -> OK
  const chain8Ok = evaluateBaseAction({
    action: 'place',
    buildingId: 'anu_bridge',
    originX: 13,
    originZ: 1,
    rotationQuarterTurns: 1,
    buildings: chainBuildings,
    waterTiles: waterStrip,
    wallet,
  });
  assert.equal(chain8Ok.ok, true, chain8Ok.message);

  // Rotacionada 1x3 em (14, 1): 9 tiles de ponte até terra seca -> BlockedGround
  const chain9Blocked = evaluateBaseAction({
    action: 'place',
    buildingId: 'anu_bridge',
    originX: 14,
    originZ: 1,
    rotationQuarterTurns: 1,
    buildings: chainBuildings,
    waterTiles: waterStrip,
    wallet,
  });
  assert.equal(chain9Blocked.ok, false);
  assert.equal(chain9Blocked.code, 'BlockedGround');

  // Mover uma ponte não pode usar a própria pegada antiga como âncora
  const selfAnchorMove = evaluateBaseAction({
    action: 'move',
    buildingId: 'anu_bridge',
    sourceOriginX: 6,
    sourceOriginZ: 0,
    originX: 12,
    originZ: 2,
    rotationQuarterTurns: 0,
    buildings: [
      ...hqDry,
      { buildingId: 'anu_bridge', originX: 6, originZ: 0, rotationQuarterTurns: 0 },
    ],
    waterTiles: waterStrip,
    wallet,
  });
  assert.equal(selfAnchorMove.ok, false);
  assert.equal(selfAnchorMove.code, 'BlockedGround');

  // Tile de água também presente em blockedTiles ou farmZone não conta como água nem como âncora de terra
  const blockedWaterAnchor = evaluateBaseAction({
    action: 'place',
    buildingId: 'anu_bridge',
    originX: 6,
    originZ: 0,
    buildings: hqDry,
    waterTiles: waterStrip,
    blockedTiles: [{ x: 5, z: 0 }],
    wallet,
  });
  assert.equal(blockedWaterAnchor.ok, false);
  assert.equal(blockedWaterAnchor.code, 'BlockedGround');

  // LimitReached: maxCount > 1 exibe contagem (2/2), maxCount == 1 mantém mensagem singular
  const shrine1 = simulateBaseAction({
    action: 'place',
    buildingId: 'anu_astral_shrine',
    originX: 9,
    originZ: -10,
    buildings: hqDry,
    wallet,
  });
  assert.equal(shrine1.ok, true, shrine1.message);
  const shrine2 = simulateBaseAction({
    action: 'place',
    buildingId: 'anu_astral_shrine',
    originX: 12,
    originZ: -10,
    buildings: shrine1.buildings,
    wallet: shrine1.wallet,
  });
  assert.equal(shrine2.ok, true, shrine2.message);
  const shrine3 = evaluateBaseAction({
    action: 'place',
    buildingId: 'anu_astral_shrine',
    originX: 15,
    originZ: -10,
    buildings: shrine2.buildings,
    wallet: shrine2.wallet,
  });
  assert.equal(shrine3.ok, false);
  assert.equal(shrine3.code, 'LimitReached');
  assert.equal(shrine3.message, 'Limite atingido para Santuário Astral (2/2).');

  const barracks1 = simulateBaseAction({
    action: 'place',
    buildingId: 'barracks_factory',
    originX: 9,
    originZ: -10,
    buildings: hqDry,
    wallet,
  });
  assert.equal(barracks1.ok, true, barracks1.message);
  const barracks2 = evaluateBaseAction({
    action: 'place',
    buildingId: 'barracks_factory',
    originX: 12,
    originZ: -10,
    buildings: barracks1.buildings,
    wallet: barracks1.wallet,
  });
  assert.equal(barracks2.ok, false);
  assert.equal(barracks2.code, 'LimitReached');
  assert.equal(barracks2.message, 'Quartel já foi construído nesta base.');

  // originX / originZ não-finitos ou inválidos -> InvalidOrigin em place e move (undefined usa default 0 na assinatura)
  for (const badCoord of [NaN, Infinity, -Infinity, null, true, '', '   ', {}]) {
    const badPlace = evaluateBaseAction({
      action: 'place',
      buildingId: 'anu_defense_turret',
      originX: badCoord,
      originZ: 0,
      buildings: HQ_STATE(),
      wallet: RICH_WALLET(),
    });
    assert.equal(badPlace.ok, false, `place originX=${String(badCoord)}`);
    assert.equal(badPlace.code, 'InvalidOrigin', `place originX=${String(badCoord)}`);

    const badMove = evaluateBaseAction({
      action: 'move',
      buildingId: 'barracks_factory',
      originX: 9,
      originZ: badCoord,
      buildings: barracks1.buildings,
      wallet: barracks1.wallet,
    });
    assert.equal(badMove.ok, false, `move originZ=${String(badCoord)}`);
    assert.equal(badMove.code, 'InvalidOrigin', `move originZ=${String(badCoord)}`);
  }

  // blockedTiles / waterTiles com null, undefined, tipos ruins e não-finitos não lançam TypeError
  const dirtyBlocked = evaluateBaseAction({
    action: 'place',
    buildingId: 'anu_defense_turret',
    originX: 13,
    originZ: -2,
    buildings: HQ_STATE(),
    blockedTiles: [null, undefined, 42, 'bad', { x: NaN, z: 0 }, { x: 1, z: Infinity }, { x: 13, z: -2 }],
    waterTiles: [null, undefined, 'x', { x: null, z: -2 }],
    wallet: RICH_WALLET(),
  });
  assert.equal(dirtyBlocked.ok, false);
  assert.equal(dirtyBlocked.code, 'BlockedGround');

  // action case-insensitive com espaços e rejeição de ações desconhecidas
  const placeUpper = simulateBaseAction({
    action: '  PLACE  ',
    buildingId: 'anu_defense_turret',
    originX: 13,
    originZ: -2,
    buildings: HQ_STATE(),
    wallet: RICH_WALLET(),
  });
  assert.equal(placeUpper.ok, true, placeUpper.message);

  const moveMixed = simulateBaseAction({
    action: ' Move ',
    buildingId: 'anu_defense_turret',
    sourceOriginX: 13,
    sourceOriginZ: -2,
    originX: 14,
    originZ: -2,
    buildings: placeUpper.buildings,
    wallet: placeUpper.wallet,
  });
  assert.equal(moveMixed.ok, true, moveMixed.message);

  const demolishUpper = simulateBaseAction({
    action: 'DEMOLISH',
    buildingId: 'anu_defense_turret',
    sourceOriginX: 14,
    sourceOriginZ: -2,
    buildings: moveMixed.buildings,
    wallet: moveMixed.wallet,
  });
  assert.equal(demolishUpper.ok, true, demolishUpper.message);

  for (const invalidAct of ['destroy', 'teleport', 'upgrade']) {
    const r = evaluateBaseAction({
      action: invalidAct,
      buildingId: 'anu_defense_turret',
      originX: 13,
      originZ: -2,
      buildings: HQ_STATE(),
      wallet: RICH_WALLET(),
    });
    assert.equal(r.ok, false, invalidAct);
    assert.equal(r.code, 'InvalidAction', invalidAct);
  }

  // colonyFounded: false / 'false' em move e demolish -> ColonyNotFounded (antes de HeadquartersProtected/NotBuilt)
  for (const flag of [false, 'false']) {
    const moveUnfounded = evaluateBaseAction({
      action: 'move',
      buildingId: HEADQUARTERS_ID,
      originX: 9,
      originZ: -2,
      colonyFounded: flag,
      buildings: HQ_STATE(),
      wallet: RICH_WALLET(),
    });
    assert.equal(moveUnfounded.ok, false, `move flag=${String(flag)}`);
    assert.equal(moveUnfounded.code, 'ColonyNotFounded', `move flag=${String(flag)}`);

    const demUnfounded = evaluateBaseAction({
      action: 'demolish',
      buildingId: HEADQUARTERS_ID,
      colonyFounded: flag,
      buildings: HQ_STATE(),
      wallet: RICH_WALLET(),
    });
    assert.equal(demUnfounded.ok, false, `demolish flag=${String(flag)}`);
    assert.equal(demUnfounded.code, 'ColonyNotFounded', `demolish flag=${String(flag)}`);
  }

  // Colocar QG continua permitido quando colonyFounded: false
  const placeHqUnfounded = evaluateBaseAction({
    action: 'place',
    buildingId: HEADQUARTERS_ID,
    originX: 9,
    originZ: -2,
    colonyFounded: false,
    buildings: [],
    wallet: RICH_WALLET(),
  });
  assert.equal(placeHqUnfounded.ok, true, placeHqUnfounded.message);
});

test('Wave 0 HTTP /api/base/*: canPlaceOnWater no catálogo, 405+Allow, 404 not_found e 429 rate_limited', async () => {
  let limitBlock = false;
  const baseLimiter = {
    hit: () => (limitBlock ? { allowed: false, retryAfterSec: 9 } : { allowed: true }),
  };
  const app = createMatchApp(createPvPServerState(), async () => {}, { baseLimiter });
  await new Promise((resolve) => app.listen(0, '127.0.0.1', resolve));
  const baseUrl = `http://127.0.0.1:${app.address().port}`;
  const req = async (method, urlPath, body = null) => {
    const headers = { Accept: 'application/json' };
    if (body !== null) headers['Content-Type'] = 'application/json';
    const res = await fetch(baseUrl + urlPath, {
      method,
      headers,
      body: body !== null ? JSON.stringify(body) : undefined,
    });
    return { status: res.status, body: await res.json(), headers: res.headers };
  };

  try {
    const cat = await req('GET', '/api/base/catalog');
    assert.equal(cat.status, 200);
    const bridge = cat.body.buildings.find((b) => b.id === 'anu_bridge');
    assert.ok(bridge);
    assert.equal(bridge.canPlaceOnWater, true);

    // 405 + Allow em métodos errados
    const catPost = await req('POST', '/api/base/catalog', {});
    assert.equal(catPost.status, 405);
    assert.equal(catPost.body.code, 'method_not_allowed');
    assert.equal(catPost.headers.get('allow'), 'GET');

    const valGet = await req('GET', '/api/base/validate');
    assert.equal(valGet.status, 405);
    assert.equal(valGet.body.code, 'method_not_allowed');
    assert.equal(valGet.headers.get('allow'), 'POST');

    const simGet = await req('GET', '/api/base/simulate');
    assert.equal(simGet.status, 405);
    assert.equal(simGet.body.code, 'method_not_allowed');
    assert.equal(simGet.headers.get('allow'), 'POST');

    // 404 not_found em subrota desconhecida
    const unknown = await req('GET', '/api/base/does-not-exist');
    assert.equal(unknown.status, 404);
    assert.equal(unknown.body.code, 'not_found');

    // Validação com tiles ruins e InvalidOrigin retorna 422 (nunca 500)
    const badOrigin = await req('POST', '/api/base/validate', {
      action: 'place',
      buildingId: 'anu_defense_turret',
      originX: null,
      originZ: 0,
      buildings: HQ_STATE(),
      blockedTiles: [null, 'oops'],
      waterTiles: [null, { x: 'bad', z: 1 }],
      wallet: RICH_WALLET(),
    });
    assert.equal(badOrigin.status, 422);
    assert.equal(badOrigin.body.code, 'InvalidOrigin');

    // 429 rate_limited + Retry-After + retryAfterSec
    limitBlock = true;
    const rl = await req('GET', '/api/base/catalog');
    assert.equal(rl.status, 429);
    assert.equal(rl.body.code, 'rate_limited');
    assert.equal(rl.body.retryAfterSec, 9);
    assert.equal(rl.headers.get('retry-after'), '9');
  } finally {
    await new Promise((resolve) => app.close(resolve));
  }
});

test('Wave 5: anu_bridge place/move/rotate estritamente sobre água (4 rotações, perda de âncora, não-pontes bloqueadas e terra seca permitida)', () => {
  const hqDry = [{ buildingId: HEADQUARTERS_ID, originX: 9, originZ: -7, rotationQuarterTurns: 0 }];
  const deepWater = [];
  for (let x = 6; x <= 24; x++) {
    for (let z = -4; z <= 12; z++) {
      deepWater.push({ x, z });
    }
  }
  const waterSet = new Set(deepWater.map((t) => `${t.x},${t.z}`));
  const wallet = { sovereigns: 10000, metals: 500, minerals: 500, organic: 0 };

  // Todos os 13 prédios sem canPlaceOnWater são rejeitados sobre água com BlockedGround
  for (const b of EXPANDED_BASE_BUILDING_CATALOG) {
    if (b.id === 'anu_bridge') continue;
    const onWater = evaluateBaseAction({
      action: 'place',
      buildingId: b.id,
      originX: 6,
      originZ: 0,
      buildings: b.isHeadquarters ? [] : hqDry,
      waterTiles: deepWater,
      wallet,
    });
    assert.equal(onWater.ok, false, `${b.id} não deve ser permitido sobre água`);
    assert.equal(onWater.code, 'BlockedGround', `${b.id} deve retornar BlockedGround sobre água`);
  }

  // Place sobre água com todos os 3 tiles em waterTiles, ancorado na margem oeste (x=5, z=0)
  const placed = simulateBaseAction({
    action: 'place',
    buildingId: 'anu_bridge',
    originX: 6,
    originZ: 0,
    rotationQuarterTurns: 0,
    buildings: hqDry,
    waterTiles: deepWater,
    wallet,
  });
  assert.equal(placed.ok, true, placed.message);
  assert.equal(placed.width, 3);
  assert.equal(placed.depth, 1);
  assert.ok(placed.tiles.every((t) => t.valid && waterSet.has(`${t.x},${t.z}`)));
  assert.equal(placed.wallet.organic, 0);

  // Move + rotate pelos quarter turns 1 (1x3), 2 (3x1) e 3 (1x3), mantendo TODOS os tiles sobre água e custo 0
  let curBuildings = placed.buildings;
  const walletAfterPlace = placed.wallet;
  for (const rot of [1, 2, 3]) {
    const prev = curBuildings.find((b) => b.buildingId === 'anu_bridge');
    const moved = simulateBaseAction({
      action: 'move',
      buildingId: 'anu_bridge',
      sourceOriginX: prev.originX,
      sourceOriginZ: prev.originZ,
      originX: 6,
      originZ: -4,
      rotationQuarterTurns: rot,
      buildings: curBuildings,
      waterTiles: deepWater,
      wallet: walletAfterPlace,
    });
    assert.equal(moved.ok, true, `rot=${rot}: ${moved.message}`);
    assert.equal(moved.rotationQuarterTurns, rot);
    assert.equal(moved.width, rot % 2 === 1 ? 1 : 3);
    assert.equal(moved.depth, rot % 2 === 1 ? 3 : 1);
    assert.ok(moved.tiles.every((t) => t.valid && waterSet.has(`${t.x},${t.z}`)), `rot=${rot} deve ficar inteiramente sobre água`);
    assert.deepEqual(moved.wallet, walletAfterPlace, `rot=${rot} deve ser gratuito`);
    curBuildings = moved.buildings;
  }

  // Rotação no local que perde âncora da cadeia de pontes -> BlockedGround
  const chainBase = [
    ...hqDry,
    { buildingId: 'anu_bridge', originX: 15, originZ: -4, rotationQuarterTurns: 1 }, // (15,-4..-2), ancorada em (15,-5)
    { buildingId: 'anu_bridge', originX: 15, originZ: -1, rotationQuarterTurns: 1 }, // (15,-1..1)
  ];
  const branchPlaced = simulateBaseAction({
    action: 'place',
    buildingId: 'anu_bridge',
    originX: 14,
    originZ: 2,
    rotationQuarterTurns: 0, // (14,2), (15,2), (16,2) -> (15,2) encosta em (15,1)
    buildings: chainBase,
    waterTiles: deepWater,
    wallet,
  });
  assert.equal(branchPlaced.ok, true, branchPlaced.message);
  assert.ok(branchPlaced.tiles.every((t) => t.valid && waterSet.has(`${t.x},${t.z}`)));

  const rotateBreaksAnchor = evaluateBaseAction({
    action: 'move',
    buildingId: 'anu_bridge',
    sourceOriginX: 14,
    sourceOriginZ: 2,
    originX: 14,
    originZ: 2,
    rotationQuarterTurns: 1, // (14,2), (14,3), (14,4) -> perde contato com (15,1)
    buildings: branchPlaced.buildings,
    waterTiles: deepWater,
    wallet: branchPlaced.wallet,
  });
  assert.equal(rotateBreaksAnchor.ok, false);
  assert.equal(rotateBreaksAnchor.code, 'BlockedGround');

  const rotateKeepsAnchor = evaluateBaseAction({
    action: 'move',
    buildingId: 'anu_bridge',
    sourceOriginX: 14,
    sourceOriginZ: 2,
    originX: 14,
    originZ: 2,
    rotationQuarterTurns: 2, // (14,2), (15,2), (16,2) -> mantém contato com (15,1)
    buildings: branchPlaced.buildings,
    waterTiles: deepWater,
    wallet: branchPlaced.wallet,
  });
  assert.equal(rotateKeepsAnchor.ok, true, rotateKeepsAnchor.message);

  // Move para água não ancorada que só estava revelada pela própria ponte continua bloqueado
  const soloOnWater = [
    ...hqDry,
    { buildingId: 'anu_bridge', originX: 6, originZ: 5, rotationQuarterTurns: 0 },
  ];
  const moveUnanchoredInOwnSight = evaluateBaseAction({
    action: 'move',
    buildingId: 'anu_bridge',
    sourceOriginX: 6,
    sourceOriginZ: 5,
    originX: 10,
    originZ: 5,
    rotationQuarterTurns: 0,
    buildings: soloOnWater,
    waterTiles: deepWater,
    wallet,
  });
  assert.equal(moveUnanchoredInOwnSight.ok, false);
  assert.equal(moveUnanchoredInOwnSight.code, 'BlockedGround');

  // Documenta contrato atual: rejeição "land-only" NÃO é modelada em terra_nova_base.mjs nem BasePlacementRules.cs
  // (canTileHostBuilding aceita terra seca OU água ancorada para canPlaceOnWater: true).
  const onDryLand = evaluateBaseAction({
    action: 'place',
    buildingId: 'anu_bridge',
    originX: 9,
    originZ: -10,
    rotationQuarterTurns: 0,
    buildings: hqDry,
    waterTiles: deepWater,
    wallet,
  });
  assert.equal(onDryLand.ok, true, 'anu_bridge também é permitida em terra seca no contrato atual');
});

test('Wave 5: matriz completa HTTP 405 Method Not Allowed + Allow e 404 nas rotas /api/base/*', async () => {
  const app = createMatchApp(createPvPServerState(), async () => {});
  await new Promise((resolve) => app.listen(0, '127.0.0.1', resolve));
  const baseUrl = `http://127.0.0.1:${app.address().port}`;

  const cases = [
    { route: '/api/base/catalog', allow: 'GET', disallowed: ['POST', 'PUT', 'PATCH', 'DELETE', 'HEAD'] },
    { route: '/api/base/validate', allow: 'POST', disallowed: ['GET', 'PUT', 'PATCH', 'DELETE', 'HEAD'] },
    { route: '/api/base/simulate', allow: 'POST', disallowed: ['GET', 'PUT', 'PATCH', 'DELETE', 'HEAD'] },
  ];

  try {
    for (const c of cases) {
      for (const method of c.disallowed) {
        const res = await fetch(baseUrl + c.route, {
          method,
          headers: { Accept: 'application/json' },
        });
        assert.equal(res.status, 405, `${method} ${c.route} deve retornar 405`);
        assert.equal(res.headers.get('allow'), c.allow, `${method} ${c.route} deve enviar Allow: ${c.allow}`);
        if (method !== 'HEAD') {
          const body = await res.json();
          assert.equal(body.ok, false);
          assert.equal(body.code, 'method_not_allowed');
          assert.ok(String(body.error || '').includes(method), `${method} ${c.route} deve citar método no erro`);
        }
      }
    }

    for (const missingRoute of ['/api/base', '/api/base/', '/api/base/unknown']) {
      const res = await fetch(baseUrl + missingRoute, { headers: { Accept: 'application/json' } });
      assert.equal(res.status, 404, `${missingRoute} deve retornar 404`);
      const body = await res.json();
      assert.equal(body.ok, false);
      assert.equal(body.code, 'not_found');
    }
  } finally {
    await new Promise((resolve) => app.close(resolve));
  }
});

test('Wave 5: rate limiter padrão aplica HTTP 429 exato após 120 req/10s por IP e isola clientes distintos', async () => {
  const defaultApp = createMatchApp(createPvPServerState(), async () => {});
  await new Promise((resolve) => defaultApp.listen(0, '127.0.0.1', resolve));
  const defaultUrl = `http://127.0.0.1:${defaultApp.address().port}`;

  try {
    const ipA = '10.20.30.1';
    const ipB = '10.20.30.2';

    for (let i = 1; i <= 120; i++) {
      const res = await fetch(`${defaultUrl}/api/base/catalog`, {
        headers: { Accept: 'application/json', 'x-real-ip': ipA },
      });
      assert.equal(res.status, 200, `req #${i} para ${ipA} deve ser 200`);
      await res.arrayBuffer();
    }

    // 121ª requisição -> 429 rate_limited + Retry-After
    const blockedGet = await fetch(`${defaultUrl}/api/base/catalog`, {
      headers: { Accept: 'application/json', 'x-real-ip': ipA },
    });
    assert.equal(blockedGet.status, 429);
    const blockedBody = await blockedGet.json();
    assert.equal(blockedBody.ok, false);
    assert.equal(blockedBody.code, 'rate_limited');
    assert.ok(Number.isInteger(blockedBody.retryAfterSec) && blockedBody.retryAfterSec >= 1 && blockedBody.retryAfterSec <= 10);
    assert.equal(blockedGet.headers.get('retry-after'), String(blockedBody.retryAfterSec));

    // Mesmo balde bloqueia /validate e /simulate para o mesmo IP
    for (const postRoute of ['/api/base/validate', '/api/base/simulate']) {
      const blockedPost = await fetch(defaultUrl + postRoute, {
        method: 'POST',
        headers: { Accept: 'application/json', 'Content-Type': 'application/json', 'x-real-ip': ipA },
        body: JSON.stringify({ action: 'place', buildingId: 'anu_defense_turret', originX: 13, originZ: -2, buildings: HQ_STATE() }),
      });
      assert.equal(blockedPost.status, 429, `${postRoute} também deve retornar 429 para ${ipA}`);
      const body = await blockedPost.json();
      assert.equal(body.code, 'rate_limited');
    }

    // IP distinto mantém cota própria -> 200
    const otherIp = await fetch(`${defaultUrl}/api/base/catalog`, {
      headers: { Accept: 'application/json', 'x-real-ip': ipB },
    });
    assert.equal(otherIp.status, 200);
    const otherBody = await otherIp.json();
    assert.equal(otherBody.ok, true);
  } finally {
    await new Promise((resolve) => defaultApp.close(resolve));
  }

  // Confere assinatura exata passada ao limiter (rlKey, 120, 10_000)
  const calls = [];
  const spyApp = createMatchApp(createPvPServerState(), async () => {}, {
    baseLimiter: {
      hit: (key, limit, windowMs) => {
        calls.push({ key, limit, windowMs });
        return { allowed: true };
      },
    },
  });
  await new Promise((resolve) => spyApp.listen(0, '127.0.0.1', resolve));
  try {
    const res = await fetch(`http://127.0.0.1:${spyApp.address().port}/api/base/catalog`, {
      headers: { 'x-real-ip': '10.20.30.9' },
    });
    assert.equal(res.status, 200);
    assert.deepEqual(calls, [{ key: 'base-ip:10.20.30.9', limit: 120, windowMs: 10_000 }]);
  } finally {
    await new Promise((resolve) => spyApp.close(resolve));
  }
});

test('Wave 5: mensagens LimitReached para TODOS os prédios multi-instância (maxCount > 1) e singulares (maxCount == 1)', async () => {
  const hqDry = [{ buildingId: HEADQUARTERS_ID, originX: 9, originZ: -7, rotationQuarterTurns: 0 }];
  const wallet = { sovereigns: 50000, metals: 5000, minerals: 5000, organic: 0 };

  // Todos os 7 prédios com maxCount > 1 (torretas, muralhas, portões, pontes, relés, espirais, santuários)
  const multiDefs = EXPANDED_BASE_BUILDING_CATALOG.filter((b) => b.maxCount > 1);
  assert.equal(multiDefs.length, 7);

  for (const def of multiDefs) {
    const buildings = [...hqDry];
    if (def.id === 'anu_bridge') {
      const waterTiles = [];
      for (let x = 6; x <= 24; x++) {
        for (let z = -4; z <= 12; z++) waterTiles.push({ x, z });
      }
      // 8 pontes 3x1 paralelas na água em x=6..8, z=-4..3 (todas ancoradas na margem oeste x=5)
      for (let i = 0; i < def.maxCount; i++) {
        buildings.push({ buildingId: def.id, originX: 6, originZ: -4 + i, rotationQuarterTurns: 0 });
      }
      const overCap = evaluateBaseAction({
        action: 'place',
        buildingId: def.id,
        originX: 6,
        originZ: -4 + def.maxCount,
        buildings,
        waterTiles,
        wallet,
      });
      assert.equal(overCap.ok, false, def.id);
      assert.equal(overCap.code, 'LimitReached', def.id);
      assert.equal(overCap.message, `Limite atingido para ${def.namePt} (${def.maxCount}/${def.maxCount}).`);

      // Mover uma ponte existente já no limite 8/8 continua permitido (exclui a si mesma)
      const moveAtCap = evaluateBaseAction({
        action: 'move',
        buildingId: def.id,
        sourceOriginX: 6,
        sourceOriginZ: 3,
        originX: 6,
        originZ: 4,
        buildings,
        waterTiles,
        wallet,
      });
      assert.equal(moveAtCap.ok, true, moveAtCap.message);
      continue;
    }

    const cols = Math.max(1, Math.floor(20 / def.width));
    for (let i = 0; i < def.maxCount; i++) {
      const ox = -18 + (i % cols) * (def.width + 1);
      const oz = -18 + Math.floor(i / cols) * (def.depth + 1);
      buildings.push({ buildingId: def.id, originX: ox, originZ: oz, rotationQuarterTurns: 0 });
    }
    const overCap = evaluateBaseAction({
      action: 'place',
      buildingId: def.id,
      originX: 13,
      originZ: -7,
      buildings,
      wallet,
    });
    assert.equal(overCap.ok, false, def.id);
    assert.equal(overCap.code, 'LimitReached', def.id);
    assert.equal(overCap.message, `Limite atingido para ${def.namePt} (${def.maxCount}/${def.maxCount}).`);

    if (def.id === 'anu_defense_turret') {
      const moveAtCap = evaluateBaseAction({
        action: 'move',
        buildingId: def.id,
        sourceOriginX: buildings[1].originX,
        sourceOriginZ: buildings[1].originZ,
        originX: 13,
        originZ: -7,
        buildings,
        wallet,
      });
      assert.equal(moveAtCap.ok, true, moveAtCap.message);
    }
  }

  // Todos os 7 prédios nucleares com maxCount === 1 exibem mensagem singular
  const singleDefs = EXPANDED_BASE_BUILDING_CATALOG.filter((b) => b.maxCount === 1);
  assert.equal(singleDefs.length, 7);
  for (const def of singleDefs) {
    const buildings = def.isHeadquarters
      ? [...hqDry]
      : [...hqDry, { buildingId: def.id, originX: 13, originZ: -10, rotationQuarterTurns: 0 }];
    const dup = evaluateBaseAction({
      action: 'place',
      buildingId: def.id,
      originX: 16,
      originZ: -10,
      buildings,
      wallet,
    });
    assert.equal(dup.ok, false, def.id);
    assert.equal(dup.code, 'LimitReached', def.id);
    assert.equal(dup.message, `${def.namePt} já foi construído nesta base.`);
  }

  // Verifica mensagem LimitReached multi-instância também via HTTP POST /api/base/validate (422)
  const app = createMatchApp(createPvPServerState(), async () => {});
  await new Promise((resolve) => app.listen(0, '127.0.0.1', resolve));
  try {
    const bridgeCap = [
      ...hqDry,
      ...Array.from({ length: 8 }, (_, i) => ({ buildingId: 'anu_bridge', originX: 6, originZ: -4 + i, rotationQuarterTurns: 0 })),
    ];
    const res = await fetch(`http://127.0.0.1:${app.address().port}/api/base/validate`, {
      method: 'POST',
      headers: { Accept: 'application/json', 'Content-Type': 'application/json' },
      body: JSON.stringify({
        action: 'place',
        buildingId: 'anu_bridge',
        originX: 6,
        originZ: 4,
        buildings: bridgeCap,
        wallet,
      }),
    });
    assert.equal(res.status, 422);
    const body = await res.json();
    assert.equal(body.code, 'LimitReached');
    assert.equal(body.message, 'Limite atingido para Ponte Modular ANU (8/8).');
  } finally {
    await new Promise((resolve) => app.close(resolve));
  }
});

test('Wave 5: custo organic === 0 em todos os 14 prédios (JS/HTTP/C#) e nos 6 módulos de BaseUpgradeSystem.cs', async () => {
  const walletZeroOrganic = { sovereigns: 50000, metals: 5000, minerals: 5000, organic: 0 };

  // Todos os 14 prédios no módulo JS: cost.organic, refund.organic e place/demolish com organic=0
  for (const b of EXPANDED_BASE_BUILDING_CATALOG) {
    assert.equal(b.cost.organic, 0, `cost.organic deve ser 0 em ${b.id}`);
    assert.equal(computeDemolishRefund(b).organic, 0, `refund.organic deve ser 0 em ${b.id}`);
    assert.equal(canAffordCost(walletZeroOrganic, b.cost), true, `wallet sem organic deve bancar ${b.id}`);

    if (!b.isHeadquarters) {
      const placed = simulateBaseAction({
        action: 'place',
        buildingId: b.id,
        originX: 13,
        originZ: -2,
        buildings: HQ_STATE(),
        wallet: walletZeroOrganic,
      });
      assert.equal(placed.ok, true, `${b.id}: ${placed.message}`);
      assert.equal(placed.spent.organic, 0, `${b.id}: spent.organic deve ser 0`);
      assert.equal(placed.wallet.organic, 0, `${b.id}: wallet.organic deve permanecer 0`);

      const demolished = simulateBaseAction({
        action: 'demolish',
        buildingId: b.id,
        sourceOriginX: 13,
        sourceOriginZ: -2,
        buildings: placed.buildings,
        wallet: placed.wallet,
      });
      assert.equal(demolished.ok, true, `${b.id}: ${demolished.message}`);
      assert.equal(demolished.refund.organic, 0, `${b.id}: refund.organic deve ser 0`);
      assert.equal(demolished.wallet.organic, 0, `${b.id}: wallet.organic após demolição deve ser 0`);
    }
  }

  // HTTP /api/base/catalog expõe organic === 0 em todos os 14 prédios
  const app = createMatchApp(createPvPServerState(), async () => {});
  await new Promise((resolve) => app.listen(0, '127.0.0.1', resolve));
  try {
    const res = await fetch(`http://127.0.0.1:${app.address().port}/api/base/catalog`, {
      headers: { Accept: 'application/json' },
    });
    assert.equal(res.status, 200);
    const body = await res.json();
    assert.equal(body.buildings.length, 14);
    for (const b of body.buildings) {
      assert.equal(b.cost.organic, 0, `HTTP catalog ${b.id}.cost.organic deve ser 0`);
    }
  } finally {
    await new Promise((resolve) => app.close(resolve));
  }

  // C# BaseBuildingCatalog.cs: todos os 14 new BaseBuildCost(s, m, min, org) têm org === 0
  const catalogCs = fs.readFileSync(path.join(REPO_ROOT, 'Game/Assets/Scripts/Core/Base/BaseBuildingCatalog.cs'), 'utf8');
  const costMatches = [...catalogCs.matchAll(/new BaseBuildCost\(\s*\d+\s*,\s*\d+\s*,\s*\d+\s*,\s*(-?\d+)\s*\)/g)];
  assert.equal(costMatches.length, 14, 'Esperados 14 BaseBuildCost em BaseBuildingCatalog.cs');
  for (const m of costMatches) {
    assert.equal(Number(m[1]), 0, `BaseBuildCost com organic != 0: ${m[0]}`);
  }

  // C# BaseUpgradeSystem.cs: todos os 6 módulos têm BaseOrganicCost = 0
  const upgradeCs = fs.readFileSync(path.join(REPO_ROOT, 'Game/Assets/Scripts/Core/Base/BaseUpgradeSystem.cs'), 'utf8');
  const expectedModules = ['Silo', 'Barn', 'Greenhouse', 'ArmoryLab', 'WarpDock', 'PlanetaryShield'];
  for (const mod of expectedModules) {
    assert.ok(upgradeCs.includes(`[BaseModuleType.${mod}]`), `Módulo ausente em BaseUpgradeSystem.cs: ${mod}`);
  }
  const moduleOrganicMatches = [...upgradeCs.matchAll(/BaseOrganicCost\s*=\s*(-?\d+)/g)];
  assert.equal(moduleOrganicMatches.length, expectedModules.length, 'Esperados 6 BaseOrganicCost em BaseUpgradeSystem.cs');
  for (const m of moduleOrganicMatches) {
    assert.equal(Number(m[1]), 0, `Módulo com BaseOrganicCost != 0: ${m[0]}`);
  }
});

test('Hardening P1 #19: wallet obrigatório/não-negativo/finito em simulateBaseAction, caps de arrays e rotação finita', async () => {
  assert.equal(MAX_TILE_LIST_LENGTH, 2500);
  assert.equal(MAX_BUILDINGS_COUNT, 128);

  // place sem wallet ou com wallet null -> CannotAfford, nunca ok:true com saldo negativo
  for (const missingWallet of [undefined, null]) {
    const res = simulateBaseAction({
      action: 'place',
      buildingId: 'barracks_factory',
      originX: 9,
      originZ: -6,
      buildings: HQ_STATE(),
      wallet: missingWallet,
    });
    assert.equal(res.ok, false);
    assert.equal(res.code, 'CannotAfford');
    assert.ok(res.wallet.sovereigns >= 0 && res.wallet.metals >= 0 && res.wallet.minerals >= 0 && res.wallet.organic >= 0);
  }

  // place/evaluate com wallet negativo ou não-finito -> InvalidWallet (e canAffordCost false)
  for (const badWallet of [
    { sovereigns: -1, metals: 100, minerals: 100 },
    { sovereigns: NaN, metals: 100, minerals: 100 },
    { sovereigns: Infinity, metals: 100, minerals: 100 },
    { sovereigns: 5000, metals: -5, minerals: 100 },
    { sovereigns: 5000, metals: 100, minerals: Infinity },
    { sovereigns: 5000, metals: 100, minerals: 100, organic: -1 },
    { sovereigns: '5000', metals: 100, minerals: 100 },
    [5000, 100, 100],
  ]) {
    assert.equal(canAffordCost(badWallet, { sovereigns: 10, metals: 1, minerals: 1 }), false);
    const ev = evaluateBaseAction({
      action: 'place',
      buildingId: 'barracks_factory',
      originX: 9,
      originZ: -6,
      buildings: HQ_STATE(),
      wallet: badWallet,
    });
    assert.equal(ev.ok, false, `eval wallet=${String(JSON.stringify(badWallet))}`);
    assert.equal(ev.code, 'InvalidWallet');

    const sim = simulateBaseAction({
      action: 'place',
      buildingId: 'barracks_factory',
      originX: 9,
      originZ: -6,
      buildings: HQ_STATE(),
      wallet: badWallet,
    });
    assert.equal(sim.ok, false, `sim wallet=${String(JSON.stringify(badWallet))}`);
    assert.equal(sim.code, 'InvalidWallet');
    assert.ok(sim.wallet.sovereigns >= 0 && sim.wallet.metals >= 0 && sim.wallet.minerals >= 0 && sim.wallet.organic >= 0);
  }

  // rotationQuarterTurns não-finito -> InvalidRotation
  for (const badRot of [NaN, Infinity, -Infinity, 'abc', true, {}]) {
    const ev = evaluateBaseAction({
      action: 'place',
      buildingId: 'barracks_factory',
      originX: 9,
      originZ: -6,
      rotationQuarterTurns: badRot,
      buildings: HQ_STATE(),
      wallet: RICH_WALLET(),
    });
    assert.equal(ev.ok, false, `rot=${String(badRot)}`);
    assert.equal(ev.code, 'InvalidRotation');
  }

  // Caps de blockedTiles (<= 2500), waterTiles (<= 2500) e buildings (<= 128)
  const tooManyTiles = Array.from({ length: MAX_TILE_LIST_LENGTH + 1 }, (_, i) => ({ x: i, z: 0 }));
  const tooManyBuildings = Array.from({ length: MAX_BUILDINGS_COUNT + 1 }, () => ({
    buildingId: 'anu_wall_straight',
    originX: 0,
    originZ: 0,
    rotationQuarterTurns: 0,
  }));

  assert.equal(evaluateBaseAction({
    action: 'place',
    buildingId: 'barracks_factory',
    originX: 9,
    originZ: -6,
    buildings: HQ_STATE(),
    blockedTiles: tooManyTiles,
    wallet: RICH_WALLET(),
  }).code, 'TooManyTiles');

  assert.equal(evaluateBaseAction({
    action: 'place',
    buildingId: 'barracks_factory',
    originX: 9,
    originZ: -6,
    buildings: HQ_STATE(),
    waterTiles: tooManyTiles,
    wallet: RICH_WALLET(),
  }).code, 'TooManyTiles');

  assert.equal(simulateBaseAction({
    action: 'place',
    buildingId: 'barracks_factory',
    originX: 9,
    originZ: -6,
    buildings: tooManyBuildings,
    wallet: RICH_WALLET(),
  }).code, 'TooManyBuildings');

  // Via HTTP: POST /api/base/simulate sem wallet retorna 422 CannotAfford (nunca saldo negativo)
  const app = createMatchApp(createPvPServerState(), async () => {});
  await new Promise((resolve) => app.listen(0, '127.0.0.1', resolve));
  try {
    const port = app.address().port;
    const res = await fetch(`http://127.0.0.1:${port}/api/base/simulate`, {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({
        action: 'place',
        buildingId: 'barracks_factory',
        originX: 9,
        originZ: -6,
        buildings: HQ_STATE(),
      }),
    });
    assert.equal(res.status, 422);
    const body = await res.json();
    assert.equal(body.ok, false);
    assert.equal(body.code, 'CannotAfford');
    assert.equal(body.wallet.sovereigns, 0);
  } finally {
    await new Promise((resolve) => app.close(resolve));
  }
});
