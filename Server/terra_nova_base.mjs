/**
 * Validação e simulação autoritativa server-side da Base Planetária Terra Nova.
 * Espelho exato de `Game/Assets/Scripts/Core/Base/BaseBuildingCatalog.cs` e `BasePlacementRules.cs`.
 * Zero dependências externas — usado pelas rotas `/api/base/*` em `Server/server.mjs`.
 */

export const HEADQUARTERS_ID = 'base_hub';
export const DEMOLISH_REFUND_RATIO = 0.5;
export const MAX_BRIDGE_CHAIN_TILES = 8;
export const MAX_TILE_LIST_LENGTH = 2500;
export const MAX_BUILDINGS_COUNT = 128;

export const DEFAULT_BUILD_ZONE = Object.freeze({
  minX: -15,
  maxX: 15,
  minZ: -15,
  maxZ: 15,
});

export const EXPANDED_BUILD_ZONE = Object.freeze({
  minX: -24,
  maxX: 24,
  minZ: -24,
  maxZ: 24,
});

export const TERRA_NOVA_FARM_ZONE = Object.freeze({
  minX: -6,
  maxX: 4,
  minZ: -5,
  maxZ: 5,
});

export const BASE_BUILDING_CATALOG = Object.freeze([
  Object.freeze({
    id: 'base_hub',
    namePt: 'Quartel General',
    nameEn: 'Headquarters',
    width: 2,
    depth: 2,
    cost: Object.freeze({ sovereigns: 0, metals: 0, minerals: 0, organic: 0 }),
    maxCount: 1,
    revealRadiusTiles: 10,
    isHeadquarters: true,
  }),
  Object.freeze({
    id: 'barracks_factory',
    namePt: 'Quartel',
    nameEn: 'Barracks',
    width: 2,
    depth: 2,
    cost: Object.freeze({ sovereigns: 450, metals: 12, minerals: 6, organic: 0 }),
    maxCount: 1,
    revealRadiusTiles: 6,
    isHeadquarters: false,
  }),
  Object.freeze({
    id: 'planetary_mine',
    namePt: 'Mina Planetária',
    nameEn: 'Planetary Mine',
    width: 2,
    depth: 2,
    cost: Object.freeze({ sovereigns: 300, metals: 6, minerals: 4, organic: 0 }),
    maxCount: 1,
    revealRadiusTiles: 6,
    isHeadquarters: false,
  }),
  Object.freeze({
    id: 'hangar_building',
    namePt: 'Hangar Orbital',
    nameEn: 'Orbital Hangar',
    width: 2,
    depth: 2,
    cost: Object.freeze({ sovereigns: 520, metals: 14, minerals: 8, organic: 0 }),
    maxCount: 1,
    revealRadiusTiles: 6,
    isHeadquarters: false,
  }),
  Object.freeze({
    id: 'starship_pad',
    namePt: 'Plataforma Estelar',
    nameEn: 'Starship Pad',
    width: 3,
    depth: 2,
    cost: Object.freeze({ sovereigns: 380, metals: 10, minerals: 6, organic: 0 }),
    maxCount: 1,
    revealRadiusTiles: 5,
    isHeadquarters: false,
  }),
  Object.freeze({
    id: 'barn_building',
    namePt: 'Biodomo Celeiro',
    nameEn: 'Biodome Barn',
    width: 2,
    depth: 2,
    cost: Object.freeze({ sovereigns: 320, metals: 6, minerals: 3, organic: 0 }),
    maxCount: 1,
    revealRadiusTiles: 5,
    isHeadquarters: false,
  }),
  Object.freeze({
    id: 'embassy_comms',
    namePt: 'Embaixada de Comunicações',
    nameEn: 'Comms Embassy',
    width: 2,
    depth: 2,
    cost: Object.freeze({ sovereigns: 420, metals: 8, minerals: 10, organic: 0 }),
    maxCount: 1,
    revealRadiusTiles: 5,
    isHeadquarters: false,
  }),
]);

// Espelho dos 7 novos predios/defesas Drive em BaseBuildingCatalog.ExpandedDefenses
export const EXPANDED_BASE_BUILDING_CATALOG = Object.freeze([
  ...BASE_BUILDING_CATALOG,
  Object.freeze({ id: 'anu_defense_turret', namePt: 'Torreta de Defesa ANU', nameEn: 'ANU Defense Turret', width: 1, depth: 1, cost: Object.freeze({ sovereigns: 220, metals: 8, minerals: 6, organic: 0 }), maxCount: 8, revealRadiusTiles: 8, isHeadquarters: false }),
  Object.freeze({ id: 'anu_wall_straight', namePt: 'Muralha ANU', nameEn: 'ANU Wall Segment', width: 2, depth: 1, cost: Object.freeze({ sovereigns: 90, metals: 4, minerals: 2, organic: 0 }), maxCount: 24, revealRadiusTiles: 4, isHeadquarters: false }),
  Object.freeze({ id: 'anu_gatehouse', namePt: 'Portão Fortificado ANU', nameEn: 'ANU Gatehouse', width: 3, depth: 1, cost: Object.freeze({ sovereigns: 260, metals: 10, minerals: 6, organic: 0 }), maxCount: 4, revealRadiusTiles: 6, isHeadquarters: false }),
  Object.freeze({ id: 'anu_bridge', namePt: 'Ponte Modular ANU', nameEn: 'ANU Modular Bridge', width: 3, depth: 1, cost: Object.freeze({ sovereigns: 140, metals: 6, minerals: 4, organic: 0 }), maxCount: 8, revealRadiusTiles: 4, isHeadquarters: false, canPlaceOnWater: true }),
  Object.freeze({ id: 'anu_relay_beacon', namePt: 'Sinalizador Relé ANU', nameEn: 'ANU Relay Beacon', width: 1, depth: 1, cost: Object.freeze({ sovereigns: 280, metals: 6, minerals: 10, organic: 0 }), maxCount: 4, revealRadiusTiles: 12, isHeadquarters: false }),
  Object.freeze({ id: 'anu_spire_tower', namePt: 'Torre Espiral Orbital', nameEn: 'Orbital Spire Tower', width: 2, depth: 2, cost: Object.freeze({ sovereigns: 480, metals: 14, minerals: 12, organic: 0 }), maxCount: 4, revealRadiusTiles: 10, isHeadquarters: false }),
  Object.freeze({ id: 'anu_astral_shrine', namePt: 'Santuário Astral', nameEn: 'Astral Shrine', width: 2, depth: 2, cost: Object.freeze({ sovereigns: 420, metals: 8, minerals: 10, organic: 0 }), maxCount: 2, revealRadiusTiles: 8, isHeadquarters: false }),
]);

const CATALOG_BY_ID = new Map(EXPANDED_BASE_BUILDING_CATALOG.map((b) => [b.id, b]));

export function getBuildingDef(buildingId) {
  if (!buildingId) return null;
  return CATALOG_BY_ID.get(String(buildingId).trim().toLowerCase()) || null;
}

export function normalizeRotation(quarterTurns) {
  const n = Math.trunc(Number(quarterTurns) || 0);
  return ((n % 4) + 4) % 4;
}

export function getRotatedSize(def, rotationQuarterTurns) {
  const rot = normalizeRotation(rotationQuarterTurns);
  const swap = rot % 2 === 1;
  return {
    width: swap ? def.depth : def.width,
    depth: swap ? def.width : def.depth,
    rotationQuarterTurns: rot,
  };
}

export function computeDemolishRefund(def) {
  if (!def || def.isHeadquarters) {
    return { sovereigns: 0, metals: 0, minerals: 0, organic: 0 };
  }
  return {
    sovereigns: Math.floor(def.cost.sovereigns * DEMOLISH_REFUND_RATIO),
    metals: Math.floor(def.cost.metals * DEMOLISH_REFUND_RATIO),
    minerals: Math.floor(def.cost.minerals * DEMOLISH_REFUND_RATIO),
    organic: 0,
  };
}

function parseNonNegFiniteWalletField(value) {
  if (typeof value !== 'number' || !Number.isFinite(value) || value < 0) return null;
  return Math.trunc(value);
}

function parseWalletStrict(raw) {
  if (!raw || typeof raw !== 'object' || Array.isArray(raw)) return { ok: false };
  const sovereigns = parseNonNegFiniteWalletField(raw.sovereigns);
  const metals = parseNonNegFiniteWalletField(raw.metals);
  const minerals = parseNonNegFiniteWalletField(raw.minerals);
  if (sovereigns === null || metals === null || minerals === null) return { ok: false };
  let organic = 0;
  if (raw.organic !== undefined) {
    organic = parseNonNegFiniteWalletField(raw.organic);
    if (organic === null) return { ok: false };
  }
  return {
    ok: true,
    value: { sovereigns, metals, minerals, organic },
  };
}

function zeroWallet() {
  return { sovereigns: 0, metals: 0, minerals: 0, organic: 0 };
}

export function canAffordCost(wallet, cost) {
  const parsed = parseWalletStrict(wallet);
  if (!parsed.ok) return false;
  const w = parsed.value;
  return (
    w.sovereigns >= (cost?.sovereigns || 0) &&
    w.metals >= (cost?.metals || 0) &&
    w.minerals >= (cost?.minerals || 0)
  );
}

function tileKey(x, z) {
  return `${x},${z}`;
}

function isInZone(zone, x, z) {
  return x >= zone.minX && x <= zone.maxX && z >= zone.minZ && z <= zone.maxZ;
}

function isInFarmZone(farmZone, x, z) {
  if (!farmZone) return false;
  return x >= farmZone.minX && x <= farmZone.maxX && z >= farmZone.minZ && z <= farmZone.maxZ;
}

function parseFiniteInt(value) {
  if (
    value === null ||
    value === undefined ||
    typeof value === 'boolean' ||
    typeof value === 'symbol' ||
    typeof value === 'object'
  ) {
    return null;
  }
  if (typeof value === 'string' && value.trim() === '') return null;
  const n = Number(value);
  if (!Number.isFinite(n)) return null;
  return Math.trunc(n);
}

function parseTileSet(list) {
  const set = new Set();
  if (!Array.isArray(list)) return set;
  for (const t of list) {
    if (!t || typeof t !== 'object') continue;
    const tx = parseFiniteInt(t.x);
    const tz = parseFiniteInt(t.z);
    if (tx === null || tz === null) continue;
    set.add(tileKey(tx, tz));
  }
  return set;
}

function hasLandAnchorForBridge(originX, originZ, width, depth, activeBuildings, isGroundBuildable) {
  const bridgeTiles = new Set();
  for (const b of activeBuildings) {
    const bDef = getBuildingDef(b.buildingId);
    if (!bDef || !bDef.canPlaceOnWater) continue;
    for (let dz = 0; dz < b.depth; dz++) {
      for (let dx = 0; dx < b.width; dx++) {
        bridgeTiles.add(tileKey(b.originX + dx, b.originZ + dz));
      }
    }
  }

  const visited = new Set();
  const queue = [];
  for (let dz = 0; dz < depth; dz++) {
    for (let dx = 0; dx < width; dx++) {
      const tx = originX + dx;
      const tz = originZ + dz;
      if (isGroundBuildable(tx, tz)) return true;
      const k = tileKey(tx, tz);
      if (!visited.has(k)) {
        visited.add(k);
        queue.push({ x: tx, z: tz, dist: 0 });
      }
    }
  }

  const dirs = [
    [1, 0],
    [-1, 0],
    [0, 1],
    [0, -1],
  ];
  let head = 0;
  while (head < queue.length) {
    const cur = queue[head++];
    for (const [dx, dz] of dirs) {
      const nx = cur.x + dx;
      const nz = cur.z + dz;
      if (isGroundBuildable(nx, nz)) return true;
      if (cur.dist >= MAX_BRIDGE_CHAIN_TILES) continue;
      const nk = tileKey(nx, nz);
      if (!visited.has(nk) && bridgeTiles.has(nk)) {
        visited.add(nk);
        queue.push({ x: nx, z: nz, dist: cur.dist + 1 });
      }
    }
  }
  return false;
}

function normalizePlacedBuilding(raw) {
  if (!raw || typeof raw !== 'object') return null;
  const def = getBuildingDef(raw.buildingId);
  if (!def) return null;
  const ox = parseFiniteInt(raw.originX ?? 0);
  const oz = parseFiniteInt(raw.originZ ?? 0);
  if (ox === null || oz === null) return null;
  const rot = normalizeRotation(raw.rotationQuarterTurns);
  const { width, depth } = getRotatedSize(def, rot);
  return {
    buildingId: def.id,
    originX: ox,
    originZ: oz,
    width,
    depth,
    rotationQuarterTurns: rot,
  };
}

export function isTileRevealed(buildings, x, z) {
  for (const b of buildings) {
    const def = getBuildingDef(b.buildingId);
    const radius = def ? def.revealRadiusTiles : 4;
    const cx = b.originX + (b.width - 1) * 0.5;
    const cz = b.originZ + (b.depth - 1) * 0.5;
    const dx = x - cx;
    const dz = z - cz;
    const r = radius + Math.max(b.width, b.depth) * 0.5;
    if (dx * dx + dz * dz <= r * r) return true;
  }
  return false;
}

function parseSourceOrigin(sourceOriginX, sourceOriginZ) {
  const hasX = sourceOriginX !== undefined && sourceOriginX !== null;
  const hasZ = sourceOriginZ !== undefined && sourceOriginZ !== null;
  if (!hasX && !hasZ) return { ok: true, hasSourceOrigin: false, x: 0, z: 0 };
  if (hasX !== hasZ) return { ok: false, code: 'InvalidSourceOrigin', message: 'Informe sourceOriginX e sourceOriginZ juntos.' };
  const nx = parseFiniteInt(sourceOriginX);
  const nz = parseFiniteInt(sourceOriginZ);
  if (nx === null || nz === null) {
    return { ok: false, code: 'InvalidSourceOrigin', message: 'sourceOriginX/sourceOriginZ devem ser números finitos.' };
  }
  return { ok: true, hasSourceOrigin: true, x: nx, z: nz };
}

export function evaluateBaseAction({
  action = 'place',
  buildingId,
  originX = 0,
  originZ = 0,
  sourceOriginX = undefined,
  sourceOriginZ = undefined,
  rotationQuarterTurns = 0,
  colonyFounded = true,
  buildings = [],
  blockedTiles = [],
  waterTiles = [],
  wallet = null,
  zone = EXPANDED_BUILD_ZONE,
  farmZone = TERRA_NOVA_FARM_ZONE,
}) {
  const normalizedAction = String(action ?? 'place').trim().toLowerCase() || 'place';
  if (normalizedAction !== 'place' && normalizedAction !== 'move' && normalizedAction !== 'demolish') {
    return { ok: false, code: 'InvalidAction', message: 'Ação de base desconhecida.' };
  }

  if (Array.isArray(buildings) && buildings.length > MAX_BUILDINGS_COUNT) {
    return { ok: false, code: 'TooManyBuildings', message: `Limite máximo de construções excedido (máx. ${MAX_BUILDINGS_COUNT}).` };
  }
  if (Array.isArray(blockedTiles) && blockedTiles.length > MAX_TILE_LIST_LENGTH) {
    return { ok: false, code: 'TooManyTiles', message: `Lista blockedTiles excede o limite (máx. ${MAX_TILE_LIST_LENGTH}).` };
  }
  if (Array.isArray(waterTiles) && waterTiles.length > MAX_TILE_LIST_LENGTH) {
    return { ok: false, code: 'TooManyTiles', message: `Lista waterTiles excede o limite (máx. ${MAX_TILE_LIST_LENGTH}).` };
  }

  if (rotationQuarterTurns !== undefined && rotationQuarterTurns !== null && parseFiniteInt(rotationQuarterTurns) === null) {
    return { ok: false, code: 'InvalidRotation', message: 'rotationQuarterTurns deve ser um número finito.' };
  }

  const def = getBuildingDef(buildingId);
  if (!def) {
    return { ok: false, code: 'UnknownBuilding', message: 'Prédio desconhecido.' };
  }

  if (wallet !== null && wallet !== undefined && !parseWalletStrict(wallet).ok) {
    return { ok: false, code: 'InvalidWallet', message: 'Valores de wallet devem ser números finitos não-negativos.' };
  }

  const isColonyFounded = colonyFounded === true;
  const normalizedBuildings = (Array.isArray(buildings) ? buildings : [])
    .map(normalizePlacedBuilding)
    .filter(Boolean);

  if (normalizedAction === 'demolish') {
    if (!isColonyFounded) {
      return { ok: false, code: 'ColonyNotFounded', message: 'Nenhuma colônia ativa neste planeta.' };
    }
    if (def.isHeadquarters) {
      return {
        ok: false,
        code: 'HeadquartersProtected',
        message: 'O Quartel General é o núcleo da colônia e não pode ser demolido.',
      };
    }
    const src = parseSourceOrigin(sourceOriginX, sourceOriginZ);
    if (!src.ok) {
      return { ok: false, code: src.code, message: src.message };
    }
    const targetIndex = normalizedBuildings.findIndex(
      (b) => b.buildingId === def.id && (!src.hasSourceOrigin || (b.originX === src.x && b.originZ === src.z))
    );
    if (targetIndex === -1) {
      return {
        ok: false,
        code: 'NotBuilt',
        message: src.hasSourceOrigin
          ? `${def.namePt} não encontrado em (${src.x}, ${src.z}).`
          : `${def.namePt} não está construído nesta base.`,
      };
    }
    const existing = normalizedBuildings[targetIndex];
    const refund = computeDemolishRefund(def);
    return {
      ok: true,
      code: 'None',
      buildingId: def.id,
      targetIndex,
      sourceOriginX: existing.originX,
      sourceOriginZ: existing.originZ,
      refund,
      message: `${def.namePt} pronto para demolição (reembolso de 50%).`,
    };
  }

  const isMove = normalizedAction === 'move';
  if (isMove && !isColonyFounded) {
    return { ok: false, code: 'ColonyNotFounded', message: 'Nenhuma colônia ativa neste planeta.' };
  }
  if (isMove && def.isHeadquarters) {
    return {
      ok: false,
      code: 'HeadquartersProtected',
      message: 'O Quartel General é fixo no ponto de pouso da Nave-Mãe.',
    };
  }
  let src = null;
  if (isMove) {
    src = parseSourceOrigin(sourceOriginX, sourceOriginZ);
    if (!src.ok) {
      return { ok: false, code: src.code, message: src.message };
    }
  }

  const ox = parseFiniteInt(originX);
  const oz = parseFiniteInt(originZ);
  if (ox === null || oz === null) {
    return { ok: false, code: 'InvalidOrigin', message: 'originX/originZ devem ser números finitos.' };
  }

  let targetIndex = -1;
  let targetBuilding = null;
  if (isMove) {
    targetIndex = normalizedBuildings.findIndex(
      (b) => b.buildingId === def.id && (!src.hasSourceOrigin || (b.originX === src.x && b.originZ === src.z))
    );
    if (targetIndex === -1) {
      return {
        ok: false,
        code: 'NotBuilt',
        message: src.hasSourceOrigin
          ? `${def.namePt} não encontrado em (${src.x}, ${src.z}).`
          : `${def.namePt} ainda não foi construído nesta base.`,
      };
    }
    targetBuilding = normalizedBuildings[targetIndex];
  }

  const activeBuildings = isMove
    ? normalizedBuildings.filter((_, idx) => idx !== targetIndex)
    : normalizedBuildings;

  const occupied = new Set();
  for (const b of activeBuildings) {
    for (let dz = 0; dz < b.depth; dz++) {
      for (let dx = 0; dx < b.width; dx++) {
        occupied.add(tileKey(b.originX + dx, b.originZ + dz));
      }
    }
  }
  const blocked = parseTileSet(blockedTiles);
  const water = parseTileSet(waterTiles);
  const isWaterGround = (x, z) => {
    const k = tileKey(x, z);
    return isInZone(zone, x, z) && !isInFarmZone(farmZone, x, z) && !blocked.has(k) && water.has(k);
  };
  const isGroundBuildable = (x, z) => {
    const k = tileKey(x, z);
    return isInZone(zone, x, z) && !isInFarmZone(farmZone, x, z) && !blocked.has(k) && !water.has(k);
  };
  const canTileHostBuilding = (x, z) =>
    isGroundBuildable(x, z) || (Boolean(def.canPlaceOnWater) && isWaterGround(x, z));

  const { width, depth, rotationQuarterTurns: rot } = getRotatedSize(def, rotationQuarterTurns);
  const hasHq = activeBuildings.some((b) => b.buildingId === HEADQUARTERS_ID);
  const countOf = activeBuildings.filter((b) => b.buildingId === def.id).length;

  let touchesWater = false;
  for (let dz = 0; dz < depth && !touchesWater; dz++) {
    for (let dx = 0; dx < width; dx++) {
      if (isWaterGround(ox + dx, oz + dz)) {
        touchesWater = true;
        break;
      }
    }
  }
  const bridgeWaterAnchored =
    !touchesWater ||
    !def.canPlaceOnWater ||
    hasLandAnchorForBridge(ox, oz, width, depth, activeBuildings, isGroundBuildable);

  const tiles = [];
  let tileFailure = null;
  for (let dz = 0; dz < depth; dz++) {
    for (let dx = 0; dx < width; dx++) {
      const tx = ox + dx;
      const tz = oz + dz;
      let f = null;
      if (!isInZone(zone, tx, tz)) f = 'OutOfZone';
      else if (!canTileHostBuilding(tx, tz)) f = 'BlockedGround';
      else if (def.canPlaceOnWater && !bridgeWaterAnchored && isWaterGround(tx, tz)) f = 'BlockedGround';
      else if (occupied.has(tileKey(tx, tz))) f = 'Overlap';
      else if (!def.isHeadquarters && !isTileRevealed(activeBuildings, tx, tz)) f = 'NotRevealed';

      tiles.push({ x: tx, z: tz, valid: f === null });
      if (!tileFailure && f) tileFailure = f;
    }
  }

  let failure = 'None';
  if (!def.isHeadquarters && !isColonyFounded) failure = 'ColonyNotFounded';
  else if (!def.isHeadquarters && !hasHq) failure = 'HeadquartersMissing';
  else if (!isMove && countOf >= Math.max(1, def.maxCount)) failure = 'LimitReached';
  else if (tileFailure) failure = tileFailure;
  else if (!isMove && !def.isHeadquarters && wallet !== null && wallet !== undefined && !canAffordCost(wallet, def.cost)) {
    failure = 'CannotAfford';
  }

  // Paridade com BasePlacementRules.cs:632-655:
  // se falhou apenas por NotRevealed porque o próprio prédio estava revelando a borda ao girar/mover no local,
  // valida se todos os tiles do destino eram construíveis e já estavam revelados na grade original (antes da remoção).
  if (isMove && failure === 'NotRevealed') {
    const waterOk =
      !touchesWater ||
      !def.canPlaceOnWater ||
      hasLandAnchorForBridge(ox, oz, width, depth, activeBuildings, isGroundBuildable);
    let allRevealedBefore = waterOk;
    for (const t of tiles) {
      if (!allRevealedBefore) break;
      if (
        !isInZone(zone, t.x, t.z) ||
        !canTileHostBuilding(t.x, t.z) ||
        occupied.has(tileKey(t.x, t.z)) ||
        !isTileRevealed(normalizedBuildings, t.x, t.z)
      ) {
        allRevealedBefore = false;
        break;
      }
    }
    if (allRevealedBefore) {
      failure = 'None';
      for (const t of tiles) t.valid = true;
    }
  }

  const messages = {
    None: isMove
      ? `${def.namePt}: posição livre. Clique para realocar gratuitamente.`
      : `${def.namePt}: posição livre. Clique para construir.`,
    ColonyNotFounded: 'Pouse a Nave-Mãe e funde a colônia antes de construir.',
    HeadquartersMissing: 'A base precisa do Quartel General para construir.',
    LimitReached: def.maxCount > 1
      ? `Limite atingido para ${def.namePt} (${def.maxCount}/${def.maxCount}).`
      : `${def.namePt} já foi construído nesta base.`,
    OutOfZone: 'Fora da área construível da base.',
    NotRevealed: 'Terreno não revelado: construa perto do QG ou de outro prédio.',
    BlockedGround: 'Chão impróprio (água, fazenda, plantação ou recurso).',
    Overlap: 'Sobrepõe outra construção.',
    CannotAfford: `Recursos insuficientes para ${def.namePt}.`,
  };

  return {
    ok: failure === 'None',
    code: failure,
    buildingId: def.id,
    ...(isMove && targetBuilding ? { targetIndex, sourceOriginX: targetBuilding.originX, sourceOriginZ: targetBuilding.originZ } : {}),
    originX: ox,
    originZ: oz,
    width,
    depth,
    rotationQuarterTurns: rot,
    tiles,
    message: messages[failure] || 'Operação inválida.',
  };
}

export function simulateBaseAction(input) {
  const action = String(input?.action ?? 'place').trim().toLowerCase() || 'place';
  const rawBuildings = Array.isArray(input?.buildings) ? input.buildings : [];
  if (rawBuildings.length > MAX_BUILDINGS_COUNT) {
    return {
      ok: false,
      code: 'TooManyBuildings',
      message: `Limite máximo de construções excedido (máx. ${MAX_BUILDINGS_COUNT}).`,
      buildings: [],
      wallet: zeroWallet(),
    };
  }
  const buildings = rawBuildings.map(normalizePlacedBuilding).filter(Boolean);
  const hasWallet = input?.wallet !== null && input?.wallet !== undefined;
  const parsedWallet = hasWallet ? parseWalletStrict(input.wallet) : { ok: true, value: zeroWallet() };
  const wallet = parsedWallet.ok ? parsedWallet.value : zeroWallet();

  const evalRes = evaluateBaseAction({ ...input, action });
  if (!evalRes.ok) {
    return { ...evalRes, buildings, wallet };
  }

  const def = getBuildingDef(evalRes.buildingId);
  if (action === 'place') {
    if (!def.isHeadquarters && !hasWallet) {
      return {
        ...evalRes,
        ok: false,
        code: 'CannotAfford',
        buildings,
        wallet: zeroWallet(),
        message: `Recursos insuficientes: informe wallet válido para ${def.namePt}.`,
      };
    }
    if (!def.isHeadquarters && !canAffordCost(wallet, def.cost)) {
      return {
        ...evalRes,
        ok: false,
        code: 'CannotAfford',
        buildings,
        wallet,
        message: `Recursos insuficientes para ${def.namePt}.`,
      };
    }
    wallet.sovereigns -= def.cost.sovereigns;
    wallet.metals -= def.cost.metals;
    wallet.minerals -= def.cost.minerals;
    buildings.push({
      buildingId: def.id,
      originX: evalRes.originX,
      originZ: evalRes.originZ,
      width: evalRes.width,
      depth: evalRes.depth,
      rotationQuarterTurns: evalRes.rotationQuarterTurns,
    });
    return {
      ...evalRes,
      buildings,
      wallet,
      spent: { ...def.cost, organic: 0 },
      message: `${def.namePt} construído com sucesso.`,
    };
  }

  if (action === 'move') {
    const nextBuildings = buildings.filter((_, idx) => idx !== evalRes.targetIndex);
    nextBuildings.push({
      buildingId: def.id,
      originX: evalRes.originX,
      originZ: evalRes.originZ,
      width: evalRes.width,
      depth: evalRes.depth,
      rotationQuarterTurns: evalRes.rotationQuarterTurns,
    });
    return {
      ...evalRes,
      buildings: nextBuildings,
      wallet,
      message: `${def.namePt} realocado para (${evalRes.originX}, ${evalRes.originZ}) · ${evalRes.rotationQuarterTurns * 90}°.`,
    };
  }

  if (action === 'demolish') {
    const refund = computeDemolishRefund(def);
    wallet.sovereigns += refund.sovereigns;
    wallet.metals += refund.metals;
    wallet.minerals += refund.minerals;
    const nextBuildings = buildings.filter((_, idx) => idx !== evalRes.targetIndex);
    return {
      ...evalRes,
      buildings: nextBuildings,
      wallet,
      refund,
      message: `${def.namePt} demolido com reembolso de 50%.`,
    };
  }

  return { ok: false, code: 'InvalidAction', message: 'Ação de base desconhecida.', buildings, wallet };
}

export function getPublicBaseCatalogSummary() {
  return {
    planetId: 'planet_terra_verde',
    headquartersId: HEADQUARTERS_ID,
    demolishRefundRatio: DEMOLISH_REFUND_RATIO,
    buildZone: EXPANDED_BUILD_ZONE,
    legacyBuildZone: DEFAULT_BUILD_ZONE,
    farmZone: TERRA_NOVA_FARM_ZONE,
    totalBuildings: EXPANDED_BASE_BUILDING_CATALOG.length,
    coreBuildingsCount: BASE_BUILDING_CATALOG.length,
    paletteCount: EXPANDED_BASE_BUILDING_CATALOG.filter((b) => !b.isHeadquarters).length,
    buildings: EXPANDED_BASE_BUILDING_CATALOG,
  };
}
