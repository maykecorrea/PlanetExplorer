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
