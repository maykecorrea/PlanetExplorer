// =============================================================================
// Planet Discover — Mercado Global Online (Leilao / Casa de Comercio Galactica)
// SQLite WAL (compartilha o banco de contas) + Bearer Auth + Rate Limit
// Rotas: /api/market/*
// =============================================================================
import crypto from 'node:crypto';
import { CORS_HEADERS, createRateLimiter } from './account_store.mjs';

export const MARKET_TAX_RATE = 0.05;
export const MARKET_MAX_ACTIVE_LISTINGS_PER_ACCOUNT = 30;
export const MARKET_MAX_ACTIVE_AUCTIONS_PER_ACCOUNT = 20;
export const MARKET_MAX_ACTIVE_BUY_ORDERS_PER_ACCOUNT = 20;
export const MARKET_MAX_WISHLIST_ITEMS = 50;
export const MARKET_MAX_STREAMS_PER_ACCOUNT = 3;
export const AUCTION_SOFT_CLOSE_WINDOW_MS = 120_000;
export const AUCTION_MIN_DURATION_HOURS = 1;
export const AUCTION_MAX_DURATION_HOURS = 168;
export const MARKET_SSE_RING_BUFFER_SIZE = 100;
export const MARKET_SSE_KEEPALIVE_MS = 20_000;
export const MARKET_DEFAULT_EXPIRY_MS = 7 * 24 * 60 * 60 * 1000;
export const MARKET_NON_ALL_CATEGORIES = Object.freeze([
  'equipment',
  'potions',
  'minerals',
  'gems',
  'food',
  'materials',
  'blueprints',
  'other',
]);
export const MARKET_CATEGORIES = new Set([
  'all',
  ...MARKET_NON_ALL_CATEGORIES,
]);
export const MARKET_EQUIP_SLOT_FILTERS = new Set([
  'all',
  'weapons',
  'shields',
  'armor',
  'accessories',
  'jewelry',
]);
const EQUIP_SLOT_FILTER_GROUPS = Object.freeze({
  weapons: Object.freeze(['Weapon', 'HiddenWeapon']),
  shields: Object.freeze(['Shield']),
  armor: Object.freeze(['Armor']),
  accessories: Object.freeze(['Headpiece', 'Gloves', 'LegShinKnee', 'Feet', 'Forearm', 'Arm']),
  jewelry: Object.freeze(['Ring', 'Necklace']),
});
const CANONICAL_EQUIP_SLOTS = new Map([
  ['weapon', 'Weapon'],
  ['hiddenweapon', 'HiddenWeapon'],
  ['shield', 'Shield'],
  ['armor', 'Armor'],
  ['headpiece', 'Headpiece'],
  ['gloves', 'Gloves'],
  ['legshinknee', 'LegShinKnee'],
  ['feet', 'Feet'],
  ['forearm', 'Forearm'],
  ['arm', 'Arm'],
  ['ring', 'Ring'],
  ['necklace', 'Necklace'],
]);
export const MARKET_BLOCKED_ITEM_IDS = new Set([
  'eq_backpack_t1',
  'eq_backpack_t2',
  'eq_backpack_t3',
  'eq_escudo_do_destino',
]);

export const NPC_MARKET_SELLER_ID = 'npc_global_exchange';
export const NPC_MARKET_SELLER_NAME = 'Consórcio Áurea';
const NPC_ARCHIVE_BUYER_ID = 'npc_archive_buyer';
const NPC_ARCHIVE_BUYER_NAME = 'Mercador de Órbita';

const VALID_SORTS = new Set(['price_asc', 'price_desc', 'newest']);
const ITEM_ID_RE = /^[A-Za-z0-9_\-.]{1,96}$/;
const FALLBACK_BLOCKED_PREFIXES = ['pet_', 'frag_', 'key_', 'relic_', 'crystal_'];
const MAX_QUANTITY = 9999;
const MAX_UNIT_PRICE_SOB = 99999999;
const MAX_QUALITY = 3;
const MAX_RARITY_TIER = 6;
const MAX_REQUIRED_LEVEL = 999;
const MAX_META_JSON_LEN = 2048;
const MAX_MARKET_BODY = 32 * 1024;
const MAX_EXPIRE_BATCH = 500;
const LOOPBACK = new Set(['127.0.0.1', '::1', '::ffff:127.0.0.1']);

const MERCHANT_XP_PER_LISTING = 15;
const MERCHANT_XP_PER_PURCHASE = 40;
const MERCHANT_XP_PER_SALE = 55;
const MERCHANT_XP_PER_DEAL_SNIPED_BONUS = 25;
const MERCHANT_MAX_VOLUME_XP_PER_TRADE = 60;
const MERCHANT_SOB_PER_VOLUME_XP = 50;
const MERCHANT_DAILY_MISSION_COUNT = 3;
const MIN_UNIX_MS = -62135596800000;
const MAX_UNIX_MS = 253402300799999;
const MS_PER_DAY = 86_400_000;
const MS_PER_HOUR = 3_600_000;
const MAX_INT32 = 2_147_483_647;
const VALID_AUCTION_STATUSES = new Set(['active', 'settled', 'cancelled', 'expired', 'all']);
const VALID_ORDER_STATUSES = new Set(['active', 'fulfilled', 'cancelled', 'expired', 'all']);
const MAX_NOTIFICATION_BATCH_IDS = 200;
const TOKEN_RE = /^[A-Za-z0-9_\-]{20,200}$/;

export const MERCHANT_RANK_THRESHOLDS = Object.freeze({
  bronze: 0,
  silver: 150,
  gold: 450,
  platinum: 1050,
  sovereign: 2200,
});

// Exact parity with GlobalMarketGamification.cs MissionPool order (FNV-1a selection depends on order).
export const MERCHANT_MISSION_POOL = Object.freeze([
  Object.freeze({ id: 'list_2', kind: 'list', target: 2, rewardXp: 45, badgeId: 'badge_market_list_2' }),
  Object.freeze({ id: 'buy_1', kind: 'buy', target: 1, rewardXp: 40, badgeId: 'badge_market_buy_1' }),
  Object.freeze({ id: 'buy_deal', kind: 'deal', target: 1, rewardXp: 60, badgeId: 'badge_market_buy_deal' }),
  Object.freeze({ id: 'sell_1', kind: 'sell', target: 1, rewardXp: 65, badgeId: 'badge_market_sell_1' }),
  Object.freeze({ id: 'equip_trade', kind: 'equip', target: 1, rewardXp: 55, badgeId: 'badge_market_equip_trade' }),
  Object.freeze({ id: 'volume_500', kind: 'volume', target: 500, rewardXp: 70, badgeId: 'badge_market_volume_500' }),
  Object.freeze({ id: 'list_3', kind: 'list', target: 3, rewardXp: 65, badgeId: 'badge_market_list_3' }),
  Object.freeze({ id: 'trade_2', kind: 'trade', target: 2, rewardXp: 55, badgeId: 'badge_market_trade_2' }),
]);
const MERCHANT_MISSION_BY_ID = new Map(MERCHANT_MISSION_POOL.map((m) => [m.id, m]));

const LEGACY_INDEX_NAMES = Object.freeze([
  'idx_market_listings_browse',
  'idx_market_listings_seller',
  'idx_market_listings_item',
  'idx_market_sales_item',
  'idx_market_sales_seller',
  'idx_market_sales_buyer',
  'idx_market_mailbox_account',
]);

const STARTER_LISTINGS = Object.freeze([
  { id: 'mkt_seed_01', itemId: 'pot_heal', itemName: 'Poção de Vida Inicial (T1)', category: 'potions', quality: 0, quantity: 25, unitPriceSob: 38 },
  { id: 'mkt_seed_02', itemId: 'pot_mana', itemName: 'Poção de Mana Inicial (T1)', category: 'potions', quality: 0, quantity: 20, unitPriceSob: 48 },
  { id: 'mkt_seed_03', itemId: 'pot_heal_t2', itemName: 'Poção de Vida Refinada (T2)', category: 'potions', quality: 1, quantity: 12, unitPriceSob: 105 },
  { id: 'mkt_seed_04', itemId: 'ore_iron', itemName: 'Minério de Ferro', category: 'minerals', quality: 0, quantity: 40, unitPriceSob: 36 },
  { id: 'mkt_seed_05', itemId: 'ore_crystal', itemName: 'Cristal Aether', category: 'minerals', quality: 1, quantity: 18, unitPriceSob: 102 },
  { id: 'mkt_seed_06', itemId: 'ore_meteor', itemName: 'Fragmento Meteórico', category: 'minerals', quality: 2, quantity: 8, unitPriceSob: 195 },
  { id: 'mkt_seed_07', itemId: 'res_metals', itemName: 'Metais', category: 'minerals', quality: 0, quantity: 50, unitPriceSob: 52 },
  { id: 'mkt_seed_08', itemId: 'res_minerals', itemName: 'Minerais', category: 'minerals', quality: 0, quantity: 45, unitPriceSob: 64 },
  { id: 'mkt_seed_09', itemId: 'res_organic', itemName: 'Matéria Orgânica', category: 'minerals', quality: 0, quantity: 50, unitPriceSob: 46 },
  { id: 'mkt_seed_10', itemId: 'item_warp_fuel', itemName: 'Célula de Dobra', category: 'blueprints', quality: 0, quantity: 16, unitPriceSob: 68 },
  { id: 'mkt_seed_11', itemId: 'food_travel_ration', itemName: 'Ração de Viagem Comum', category: 'food', quality: 0, quantity: 30, unitPriceSob: 24 },
  { id: 'mkt_seed_12', itemId: 'gem_rubi_t1', itemName: 'Gema Rubi Bruta (T1)', category: 'gems', quality: 0, quantity: 6, unitPriceSob: 135 },
  { id: 'mkt_seed_13', itemId: 'gem_safira_t1', itemName: 'Gema Safira Bruta (T1)', category: 'gems', quality: 0, quantity: 6, unitPriceSob: 130 },
  { id: 'mkt_seed_14', itemId: 'gem_diamante_t1', itemName: 'Gema Diamante Bruta (T1)', category: 'gems', quality: 0, quantity: 5, unitPriceSob: 140 },
  // 12 equipamentos ASCII verificados em SixTierEquipmentCatalog.cs / TieredGearAndJewelrySystem.cs (com PNGs reais em Textures/UI/Items/)
  { id: 'mkt_seed_15', itemId: 'w1m_t1_lamina_titanio', itemName: 'Lâmina Cinética de Titânio', category: 'equipment', equipSlot: 'Weapon', rarityTier: 1, requiredLevel: 1, quality: 0, quantity: 1, unitPriceSob: 220 },
  { id: 'mkt_seed_16', itemId: 'w1m_t2_sabre_foton', itemName: 'Sabre de Fótons Safira', category: 'equipment', equipSlot: 'Weapon', rarityTier: 2, requiredLevel: 15, quality: 1, quantity: 1, unitPriceSob: 690 },
  { id: 'mkt_seed_17', itemId: 'w2r_t1_arco_composto', itemName: 'Arco Composto Estelar', category: 'equipment', equipSlot: 'Weapon', rarityTier: 1, requiredLevel: 1, quality: 0, quantity: 1, unitPriceSob: 210 },
  { id: 'mkt_seed_18', itemId: 'w2r_t2_cajado_eter', itemName: 'Cajado de Éter Orbital', category: 'equipment', equipSlot: 'Weapon', rarityTier: 2, requiredLevel: 15, quality: 1, quantity: 1, unitPriceSob: 720 },
  { id: 'mkt_seed_19', itemId: 'w1r_t1_pistola_pulso', itemName: 'Pistola de Pulso Compacta', category: 'equipment', equipSlot: 'Weapon', rarityTier: 1, requiredLevel: 1, quality: 0, quantity: 1, unitPriceSob: 205 },
  { id: 'mkt_seed_20', itemId: 'esc_t2_escudo_safira', itemName: 'Escudo Hexagonal Safira', category: 'equipment', equipSlot: 'Shield', rarityTier: 2, requiredLevel: 15, quality: 1, quantity: 1, unitPriceSob: 580 },
  { id: 'mkt_seed_21', itemId: 'eq_t1_md_explorador', itemName: 'Traje Médio do Explorador Estelar', category: 'equipment', equipSlot: 'Armor', rarityTier: 1, requiredLevel: 1, quality: 0, quantity: 1, unitPriceSob: 195 },
  { id: 'mkt_seed_22', itemId: 'eq_t2_hv_colosso', itemName: 'Couraça Pesada do Colosso Safira', category: 'equipment', equipSlot: 'Armor', rarityTier: 2, requiredLevel: 15, quality: 2, quantity: 1, unitPriceSob: 860 },
  { id: 'mkt_seed_23', itemId: 'elm_t2_md_vanguarda', itemName: 'Capacete da Vanguarda', category: 'equipment', equipSlot: 'Headpiece', rarityTier: 2, requiredLevel: 15, quality: 1, quantity: 1, unitPriceSob: 440 },
  { id: 'mkt_seed_24', itemId: 'bot_t2_botas_cineticas', itemName: 'Botas Cinéticas de Propulsão', category: 'equipment', equipSlot: 'Feet', rarityTier: 2, requiredLevel: 15, quality: 0, quantity: 1, unitPriceSob: 360 },
  { id: 'mkt_seed_25', itemId: 'anl_t2_anel_foco_ciano', itemName: 'Anel de Foco Ciano', category: 'equipment', equipSlot: 'Ring', rarityTier: 2, requiredLevel: 15, quality: 1, quantity: 1, unitPriceSob: 420 },
  { id: 'mkt_seed_26', itemId: 'col_t2_colar_prisma_azul', itemName: 'Colar Prisma Safira', category: 'equipment', equipSlot: 'Necklace', rarityTier: 2, requiredLevel: 15, quality: 2, quantity: 1, unitPriceSob: 640 },
]);

const STARTER_SALES = Object.freeze([
  { id: 'mks_seed_01', listingId: 'mkt_seed_01', itemId: 'pot_heal', itemName: 'Poção de Vida Inicial (T1)', category: 'potions', quality: 0, quantity: 5, unitPriceSob: 36, agoMs: 12 * 60 * 60 * 1000 },
  { id: 'mks_seed_02', listingId: 'mkt_seed_04', itemId: 'ore_iron', itemName: 'Minério de Ferro', category: 'minerals', quality: 0, quantity: 10, unitPriceSob: 34, agoMs: 8 * 60 * 60 * 1000 },
  { id: 'mks_seed_03', listingId: 'mkt_seed_05', itemId: 'ore_crystal', itemName: 'Cristal Aether', category: 'minerals', quality: 1, quantity: 4, unitPriceSob: 98, agoMs: 5 * 60 * 60 * 1000 },
  { id: 'mks_seed_04', listingId: 'mkt_seed_12', itemId: 'gem_rubi_t1', itemName: 'Gema Rubi Bruta (T1)', category: 'gems', quality: 0, quantity: 2, unitPriceSob: 132, agoMs: 2 * 60 * 60 * 1000 },
  { id: 'mks_seed_05', listingId: 'mkt_seed_16', itemId: 'w1m_t2_sabre_foton', itemName: 'Sabre de Fótons Safira', category: 'equipment', equipSlot: 'Weapon', rarityTier: 2, requiredLevel: 15, quality: 1, quantity: 1, unitPriceSob: 675, agoMs: 90 * 60 * 1000 },
  { id: 'mks_seed_06', listingId: 'mkt_seed_22', itemId: 'eq_t2_hv_colosso', itemName: 'Couraça Pesada do Colosso Safira', category: 'equipment', equipSlot: 'Armor', rarityTier: 2, requiredLevel: 15, quality: 2, quantity: 1, unitPriceSob: 840, agoMs: 45 * 60 * 1000 },
]);

export function matchesSlotFilter(equipSlot, slotFilter) {
  const filter = String(slotFilter ?? 'all').trim().toLowerCase() || 'all';
  if (filter === 'all') return true;
  const group = EQUIP_SLOT_FILTER_GROUPS[filter];
  if (!group) return false;
  const normalizedSlot = String(equipSlot ?? '').trim().toLowerCase();
  if (!normalizedSlot) return false;
  return group.some((slotName) => slotName.toLowerCase() === normalizedSlot);
}

export function computeMarketFee(totalSob) {
  const amount = Math.floor(Number(totalSob) || 0);
  if (amount < 20) return 0;
  return Math.max(1, Math.floor(amount * MARKET_TAX_RATE));
}

function sanitizeText(raw, maxLen) {
  const cleaned = String(raw ?? '')
    .replace(/[\r\n\t]+/g, ' ')
    .replace(/[\x00-\x1F\x7F]/g, '')
    .trim();
  return cleaned.slice(0, maxLen);
}

function normalizeEquipSlot(raw) {
  const cleaned = sanitizeText(raw, 32);
  if (!cleaned) return '';
  const lower = cleaned.toLowerCase();
  if (lower === 'none') return '';
  if (CANONICAL_EQUIP_SLOTS.has(lower)) return CANONICAL_EQUIP_SLOTS.get(lower);
  return /^[A-Za-z0-9_]+$/.test(cleaned) ? cleaned : '';
}

function validateOptionalBoundedInt(raw, min, max) {
  if (raw === undefined || raw === null || raw === '') return { ok: true, value: 0 };
  const n = parseStrictInt(raw);
  if (n === null || n < min || n > max) return { ok: false, value: 0 };
  return { ok: true, value: n };
}

export function computeFnv1a32(text) {
  let hash = 2166136261 >>> 0;
  const str = String(text ?? '');
  for (let i = 0; i < str.length; i++) {
    hash ^= str.charCodeAt(i);
    hash = Math.imul(hash, 16777619) >>> 0;
  }
  return hash >>> 0;
}

export function getUtcDayKey(nowMs) {
  const num = Number(nowMs);
  const clamped = Number.isFinite(num)
    ? Math.max(MIN_UNIX_MS, Math.min(MAX_UNIX_MS, Math.floor(num)))
    : 0;
  const d = new Date(clamped);
  const yyyy = String(d.getUTCFullYear()).padStart(4, '0');
  const mm = String(d.getUTCMonth() + 1).padStart(2, '0');
  const dd = String(d.getUTCDate()).padStart(2, '0');
  return `${yyyy}-${mm}-${dd}`;
}

function parseUtcDayKeyMs(dayKey) {
  const m = /^(\d{4})-(\d{2})-(\d{2})$/.exec(String(dayKey ?? ''));
  if (!m) return null;
  const year = Number(m[1]);
  const month = Number(m[2]);
  const day = Number(m[3]);
  const ms = Date.UTC(year, month - 1, day);
  const check = new Date(ms);
  if (
    check.getUTCFullYear() !== year
    || check.getUTCMonth() + 1 !== month
    || check.getUTCDate() !== day
  ) {
    return null;
  }
  return ms;
}

export function selectDailyMissionIds(dayKey) {
  const poolIndices = MERCHANT_MISSION_POOL.map((_, idx) => idx);
  let seed = computeFnv1a32(`pd_market_daily_v1:${dayKey}`);
  const ids = [];
  const targetCount = Math.min(MERCHANT_DAILY_MISSION_COUNT, poolIndices.length);
  for (let pick = 0; pick < targetCount; pick++) {
    seed = computeFnv1a32(`${seed}:${pick}`);
    const pickIdx = seed % poolIndices.length;
    const poolIdx = poolIndices.splice(pickIdx, 1)[0];
    ids.push(MERCHANT_MISSION_POOL[poolIdx].id);
  }
  return ids;
}

export function computeMerchantXp(state) {
  const listings = Math.max(0, Math.floor(Number(state?.totalListingsCreated) || 0));
  const purchases = Math.max(0, Math.floor(Number(state?.totalPurchases) || 0));
  const sales = Math.max(0, Math.floor(Number(state?.totalSales) || 0));
  const dealsSniped = Math.max(0, Math.floor(Number(state?.totalDealsSniped) || 0));
  const volumeSob = Math.max(0, Math.floor(Number(state?.totalVolumeSob) || 0));
  const bonusXp = Math.max(0, Math.floor(Number(state?.bonusMissionXp) || 0));
  const totalTrades = purchases + sales;
  const rawVolumeXp = volumeSob > 0 ? Math.floor(volumeSob / MERCHANT_SOB_PER_VOLUME_XP) : 0;
  const maxVolumeXp = totalTrades > 0 ? totalTrades * MERCHANT_MAX_VOLUME_XP_PER_TRADE : 0;
  const volumeXp = Math.min(rawVolumeXp, maxVolumeXp);
  const totalXp = (
    listings * MERCHANT_XP_PER_LISTING
    + purchases * MERCHANT_XP_PER_PURCHASE
    + sales * MERCHANT_XP_PER_SALE
    + dealsSniped * MERCHANT_XP_PER_DEAL_SNIPED_BONUS
    + volumeXp
    + bonusXp
  );
  return Math.max(0, Math.min(MAX_INT32, totalXp));
}

export function computeMerchantTier(xp) {
  const safeXp = Math.max(0, Math.floor(Number(xp) || 0));
  if (safeXp >= MERCHANT_RANK_THRESHOLDS.sovereign) return 'sovereign';
  if (safeXp >= MERCHANT_RANK_THRESHOLDS.platinum) return 'platinum';
  if (safeXp >= MERCHANT_RANK_THRESHOLDS.gold) return 'gold';
  if (safeXp >= MERCHANT_RANK_THRESHOLDS.silver) return 'silver';
  return 'bronze';
}

function touchTradeStreakState(state, nowMs) {
  const todayKey = getUtcDayKey(nowMs);
  if (!state.lastTradeDayKeyUtc) {
    state.streakDays = 1;
    state.lastTradeDayKeyUtc = todayKey;
    return;
  }
  if (state.lastTradeDayKeyUtc === todayKey) {
    if (state.streakDays < 1) state.streakDays = 1;
    return;
  }
  const lastMs = parseUtcDayKeyMs(state.lastTradeDayKeyUtc);
  const todayMs = parseUtcDayKeyMs(todayKey);
  if (lastMs === null || todayMs === null) {
    state.streakDays = 1;
    state.lastTradeDayKeyUtc = todayKey;
    return;
  }
  const diffDays = Math.trunc((todayMs - lastMs) / MS_PER_DAY);
  if (diffDays === 1) {
    state.streakDays = Math.min(MAX_INT32, Math.max(1, state.streakDays) + 1);
    state.lastTradeDayKeyUtc = todayKey;
  } else if (diffDays > 1) {
    state.streakDays = 1;
    state.lastTradeDayKeyUtc = todayKey;
  }
}

function parseJsonArraySafe(raw) {
  if (typeof raw !== 'string' || !raw) return [];
  try {
    const parsed = JSON.parse(raw);
    return Array.isArray(parsed) ? parsed : [];
  } catch {
    return [];
  }
}

function hasValidDailyMissionEntries(entries) {
  if (!Array.isArray(entries) || entries.length !== MERCHANT_DAILY_MISSION_COUNT) return false;
  const seen = new Set();
  for (const entry of entries) {
    if (!entry || typeof entry !== 'object') return false;
    const id = String(entry.id ?? '').trim();
    if (!MERCHANT_MISSION_BY_ID.has(id) || seen.has(id)) return false;
    seen.add(id);
  }
  return true;
}

function loadMerchantState(row, nowMs) {
  const state = {
    totalListingsCreated: Math.max(0, Math.floor(Number(row?.total_listings_created) || 0)),
    totalPurchases: Math.max(0, Math.floor(Number(row?.total_purchases) || 0)),
    totalSales: Math.max(0, Math.floor(Number(row?.total_sales) || 0)),
    totalVolumeSob: Math.max(0, Math.floor(Number(row?.total_volume_sob) || 0)),
    totalDealsSniped: Math.max(0, Math.floor(Number(row?.total_deals_sniped) || 0)),
    bonusMissionXp: Math.max(0, Math.floor(Number(row?.bonus_mission_xp) || 0)),
    streakDays: Math.max(0, Math.floor(Number(row?.streak_days) || 0)),
    lastTradeDayKeyUtc: String(row?.last_trade_day_utc || ''),
    dailyDayKeyUtc: String(row?.daily_day_utc || ''),
    missions: [],
    unlockedBadges: [],
    serverUpdatedAtMs: Math.max(0, Math.floor(Number(row?.updated_at) || 0)),
  };

  const badgeSeen = new Set();
  for (const rawBadge of parseJsonArraySafe(row?.unlocked_badges_json)) {
    const badge = String(rawBadge ?? '').trim();
    if (badge && !badgeSeen.has(badge)) {
      badgeSeen.add(badge);
      state.unlockedBadges.push(badge);
    }
  }

  const dayKey = getUtcDayKey(nowMs);
  const rawMissions = parseJsonArraySafe(row?.daily_missions_json);
  if (state.dailyDayKeyUtc === dayKey && hasValidDailyMissionEntries(rawMissions)) {
    state.missions = rawMissions.map((entry) => {
      const id = String(entry.id).trim();
      const def = MERCHANT_MISSION_BY_ID.get(id);
      const rawProg = Math.max(0, Math.floor(Number(entry.progress) || 0));
      return {
        id,
        progress: Math.min(def.target, rawProg),
        claimed: entry.claimed === true,
      };
    });
  } else {
    state.dailyDayKeyUtc = dayKey;
    state.missions = selectDailyMissionIds(dayKey).map((id) => ({ id, progress: 0, claimed: false }));
  }

  return state;
}

function advanceDailyMissions(state, kind, delta) {
  const safeDelta = Math.floor(Number(delta) || 0);
  if (safeDelta <= 0) return;
  for (const mission of state.missions) {
    const def = MERCHANT_MISSION_BY_ID.get(mission.id);
    if (!def || def.kind !== kind) continue;
    mission.progress = Math.min(def.target, Math.min(MAX_INT32, mission.progress + safeDelta));
  }
}

function formatMerchantProgress(row, nowMs) {
  const state = loadMerchantState(row, nowMs);
  const xp = computeMerchantXp(state);
  const tier = computeMerchantTier(xp);
  return {
    totalListingsCreated: state.totalListingsCreated,
    totalPurchases: state.totalPurchases,
    totalSales: state.totalSales,
    totalVolumeSob: state.totalVolumeSob,
    totalDealsSniped: state.totalDealsSniped,
    bonusMissionXp: state.bonusMissionXp,
    streakDays: state.streakDays,
    lastTradeDayKeyUtc: state.lastTradeDayKeyUtc,
    dailyDayKeyUtc: state.dailyDayKeyUtc,
    dailyMissionIds: state.missions.map((m) => m.id),
    dailyMissionProgress: state.missions.map((m) => m.progress),
    dailyMissionClaimed: state.missions.map((m) => m.claimed),
    unlockedBadges: [...state.unlockedBadges],
    serverUpdatedAtMs: state.serverUpdatedAtMs,
    xp,
    tier,
  };
}

function sanitizeMetaJson(raw) {
  if (raw === undefined || raw === null || raw === '') return '{}';
  let str;
  if (typeof raw === 'string') {
    str = raw.trim();
  } else if (typeof raw === 'object' && !Array.isArray(raw)) {
    try {
      str = JSON.stringify(raw);
    } catch {
      return '{}';
    }
  } else {
    return '{}';
  }
  if (!str || str.length > MAX_META_JSON_LEN) return '{}';
  try {
    const parsed = JSON.parse(str);
    if (!parsed || typeof parsed !== 'object' || Array.isArray(parsed)) return '{}';
    const canonical = JSON.stringify(parsed);
    return canonical.length <= MAX_META_JSON_LEN ? canonical : '{}';
  } catch {
    return '{}';
  }
}

function escapeLike(str) {
  return String(str).replace(/[\\%_]/g, (ch) => `\\${ch}`);
}

function parseStrictInt(raw) {
  if (typeof raw === 'number') return Number.isInteger(raw) ? raw : null;
  if (typeof raw === 'string') {
    const trimmed = raw.trim();
    if (!/^-?\d+$/.test(trimmed)) return null;
    const n = Number(trimmed);
    return Number.isSafeInteger(n) ? n : null;
  }
  return null;
}

function resolveNowMs(nowFn) {
  const value = nowFn();
  return value instanceof Date ? value.getTime() : Math.floor(Number(value));
}

function resolveAccountName(account, override = '') {
  return sanitizeText(override, 40)
    || sanitizeText(account?.display_name, 40)
    || sanitizeText(account?.displayName, 40)
    || sanitizeText(account?.username, 40)
    || 'Explorador';
}

function newId(prefix) {
  return `${prefix}_${crypto.randomBytes(8).toString('hex')}`;
}

function addColumnIfMissing(db, tableName, columnName, columnDefSql) {
  const cols = db.prepare(`PRAGMA table_info(${tableName})`).all();
  if (!cols.some((c) => c.name === columnName)) {
    db.exec(`ALTER TABLE ${tableName} ADD COLUMN ${columnName} ${columnDefSql}`);
  }
}

function ensureEquipmentColumns(db, tableName) {
  addColumnIfMissing(db, tableName, 'equip_slot', `TEXT NOT NULL DEFAULT ''`);
  addColumnIfMissing(db, tableName, 'rarity_tier', 'INTEGER NOT NULL DEFAULT 0');
  addColumnIfMissing(db, tableName, 'required_level', 'INTEGER NOT NULL DEFAULT 0');
  addColumnIfMissing(db, tableName, 'meta_json', `TEXT NOT NULL DEFAULT '{}'`);
}

export function ensureGlobalMarketSchema(db) {
  db.exec(`
    CREATE TABLE IF NOT EXISTS market_listings (
      id TEXT PRIMARY KEY,
      seller_account_id TEXT NOT NULL,
      seller_name TEXT NOT NULL,
      item_id TEXT NOT NULL,
      item_name TEXT NOT NULL,
      category TEXT NOT NULL,
      quality INTEGER NOT NULL DEFAULT 0,
      quantity INTEGER NOT NULL,
      remaining_qty INTEGER NOT NULL,
      unit_price_sob INTEGER NOT NULL,
      status TEXT NOT NULL,
      expires_at INTEGER NOT NULL,
      created_at INTEGER NOT NULL,
      updated_at INTEGER NOT NULL,
      equip_slot TEXT NOT NULL DEFAULT '',
      rarity_tier INTEGER NOT NULL DEFAULT 0,
      required_level INTEGER NOT NULL DEFAULT 0,
      meta_json TEXT NOT NULL DEFAULT '{}'
    );

    CREATE TABLE IF NOT EXISTS market_sales_history (
      id TEXT PRIMARY KEY,
      listing_id TEXT NOT NULL,
      item_id TEXT NOT NULL,
      item_name TEXT NOT NULL,
      category TEXT NOT NULL,
      quality INTEGER NOT NULL,
      quantity INTEGER NOT NULL,
      unit_price_sob INTEGER NOT NULL,
      total_sob INTEGER NOT NULL,
      fee_sob INTEGER NOT NULL,
      seller_account_id TEXT NOT NULL,
      seller_name TEXT NOT NULL,
      buyer_account_id TEXT NOT NULL,
      buyer_name TEXT NOT NULL,
      sold_at INTEGER NOT NULL,
      equip_slot TEXT NOT NULL DEFAULT '',
      rarity_tier INTEGER NOT NULL DEFAULT 0,
      required_level INTEGER NOT NULL DEFAULT 0,
      meta_json TEXT NOT NULL DEFAULT '{}'
    );

    CREATE TABLE IF NOT EXISTS market_mailbox (
      id TEXT PRIMARY KEY,
      account_id TEXT NOT NULL,
      kind TEXT NOT NULL,
      listing_id TEXT NOT NULL DEFAULT '',
      item_id TEXT NOT NULL DEFAULT '',
      item_name TEXT NOT NULL DEFAULT '',
      category TEXT NOT NULL DEFAULT 'other',
      quality INTEGER NOT NULL DEFAULT 0,
      quantity INTEGER NOT NULL DEFAULT 0,
      sob_amount INTEGER NOT NULL DEFAULT 0,
      note TEXT NOT NULL DEFAULT '',
      created_at INTEGER NOT NULL,
      claimed_at INTEGER,
      equip_slot TEXT NOT NULL DEFAULT '',
      rarity_tier INTEGER NOT NULL DEFAULT 0,
      required_level INTEGER NOT NULL DEFAULT 0,
      meta_json TEXT NOT NULL DEFAULT '{}'
    );

    CREATE TABLE IF NOT EXISTS market_merchant_progress (
      account_id TEXT PRIMARY KEY REFERENCES accounts(id) ON DELETE CASCADE,
      total_listings_created INTEGER NOT NULL DEFAULT 0 CHECK (total_listings_created >= 0),
      total_purchases INTEGER NOT NULL DEFAULT 0 CHECK (total_purchases >= 0),
      total_sales INTEGER NOT NULL DEFAULT 0 CHECK (total_sales >= 0),
      total_volume_sob INTEGER NOT NULL DEFAULT 0 CHECK (total_volume_sob >= 0),
      total_deals_sniped INTEGER NOT NULL DEFAULT 0 CHECK (total_deals_sniped >= 0),
      bonus_mission_xp INTEGER NOT NULL DEFAULT 0 CHECK (bonus_mission_xp >= 0),
      streak_days INTEGER NOT NULL DEFAULT 0 CHECK (streak_days >= 0),
      last_trade_day_utc TEXT NOT NULL DEFAULT '',
      daily_day_utc TEXT NOT NULL DEFAULT '',
      daily_missions_json TEXT NOT NULL DEFAULT '[]',
      unlocked_badges_json TEXT NOT NULL DEFAULT '[]',
      updated_at INTEGER NOT NULL DEFAULT 0
    );

    CREATE TABLE IF NOT EXISTS market_merchant_counted_events (
      account_id TEXT NOT NULL REFERENCES accounts(id) ON DELETE CASCADE,
      event_kind TEXT NOT NULL CHECK (event_kind IN ('listing', 'purchase', 'sale', 'mission_claim')),
      event_id TEXT NOT NULL,
      created_at INTEGER NOT NULL,
      PRIMARY KEY (account_id, event_kind, event_id)
    );

    CREATE TABLE IF NOT EXISTS market_auctions (
      id TEXT PRIMARY KEY,
      seller_account_id TEXT NOT NULL,
      seller_name TEXT NOT NULL,
      item_id TEXT NOT NULL,
      item_name TEXT NOT NULL,
      category TEXT NOT NULL,
      quantity INTEGER NOT NULL,
      starting_bid_sob INTEGER NOT NULL,
      min_increment_sob INTEGER NOT NULL DEFAULT 1,
      buyout_price_sob INTEGER NOT NULL DEFAULT 0,
      current_bid_sob INTEGER NOT NULL DEFAULT 0,
      current_bidder_account_id TEXT NOT NULL DEFAULT '',
      current_bidder_name TEXT NOT NULL DEFAULT '',
      bid_count INTEGER NOT NULL DEFAULT 0,
      equip_slot TEXT NOT NULL DEFAULT '',
      rarity_tier INTEGER NOT NULL DEFAULT 0,
      required_level INTEGER NOT NULL DEFAULT 0,
      meta_json TEXT NOT NULL DEFAULT '{}',
      status TEXT NOT NULL CHECK (status IN ('active', 'settled', 'cancelled', 'expired')),
      ends_at INTEGER NOT NULL,
      created_at INTEGER NOT NULL,
      updated_at INTEGER NOT NULL
    );

    CREATE TABLE IF NOT EXISTS market_auction_bids (
      id TEXT PRIMARY KEY,
      auction_id TEXT NOT NULL REFERENCES market_auctions(id) ON DELETE CASCADE,
      bidder_account_id TEXT NOT NULL,
      bidder_name TEXT NOT NULL,
      amount_sob INTEGER NOT NULL,
      created_at INTEGER NOT NULL,
      refunded_at INTEGER
    );

    CREATE TABLE IF NOT EXISTS market_buy_orders (
      id TEXT PRIMARY KEY,
      buyer_account_id TEXT NOT NULL,
      buyer_name TEXT NOT NULL,
      item_id TEXT NOT NULL,
      item_name TEXT NOT NULL,
      category TEXT NOT NULL,
      quantity INTEGER NOT NULL,
      remaining_qty INTEGER NOT NULL,
      unit_offer_sob INTEGER NOT NULL,
      equip_slot TEXT NOT NULL DEFAULT '',
      rarity_tier INTEGER NOT NULL DEFAULT 0,
      required_level INTEGER NOT NULL DEFAULT 0,
      status TEXT NOT NULL CHECK (status IN ('active', 'fulfilled', 'cancelled', 'expired')),
      expires_at INTEGER NOT NULL,
      created_at INTEGER NOT NULL,
      updated_at INTEGER NOT NULL
    );

    CREATE TABLE IF NOT EXISTS market_wishlist (
      account_id TEXT NOT NULL REFERENCES accounts(id) ON DELETE CASCADE,
      item_id TEXT NOT NULL,
      item_name TEXT NOT NULL,
      target_max_price_sob INTEGER NOT NULL DEFAULT 0,
      created_at INTEGER NOT NULL,
      PRIMARY KEY (account_id, item_id)
    );

    CREATE TABLE IF NOT EXISTS market_notifications (
      id INTEGER PRIMARY KEY AUTOINCREMENT,
      account_id TEXT NOT NULL REFERENCES accounts(id) ON DELETE CASCADE,
      kind TEXT NOT NULL,
      payload_json TEXT NOT NULL,
      read_at INTEGER,
      created_at INTEGER NOT NULL
    );
  `);

  ensureEquipmentColumns(db, 'market_listings');
  ensureEquipmentColumns(db, 'market_sales_history');
  ensureEquipmentColumns(db, 'market_mailbox');

  const dropLegacySql = LEGACY_INDEX_NAMES.map((name) => `DROP INDEX IF EXISTS ${name};`).join('\n    ');
  db.exec(`
    ${dropLegacySql}
    CREATE INDEX IF NOT EXISTS idx_market_listings_status_cat_price ON market_listings(status, category, unit_price_sob);
    CREATE INDEX IF NOT EXISTS idx_market_listings_browse_slot ON market_listings(status, category, equip_slot, unit_price_sob);
    CREATE INDEX IF NOT EXISTS idx_market_listings_seller_status ON market_listings(seller_account_id, status);
    CREATE INDEX IF NOT EXISTS idx_market_listings_item_status ON market_listings(item_id, status);
    CREATE INDEX IF NOT EXISTS idx_market_sales_item_sold_at ON market_sales_history(item_id, sold_at);
    CREATE INDEX IF NOT EXISTS idx_market_sales_seller_sold_at ON market_sales_history(seller_account_id, sold_at);
    CREATE INDEX IF NOT EXISTS idx_market_sales_buyer_sold_at ON market_sales_history(buyer_account_id, sold_at);
    CREATE INDEX IF NOT EXISTS idx_market_mailbox_account_claimed ON market_mailbox(account_id, claimed_at);
    CREATE INDEX IF NOT EXISTS idx_market_auctions_status_cat_ends ON market_auctions(status, category, ends_at);
    CREATE INDEX IF NOT EXISTS idx_market_auctions_seller_status ON market_auctions(seller_account_id, status);
    CREATE INDEX IF NOT EXISTS idx_market_auctions_item_status ON market_auctions(item_id, status);
    CREATE INDEX IF NOT EXISTS idx_market_auctions_status_ends ON market_auctions(status, ends_at);
    CREATE INDEX IF NOT EXISTS idx_market_auction_bids_auction_created ON market_auction_bids(auction_id, created_at);
    CREATE INDEX IF NOT EXISTS idx_market_auction_bids_bidder_created ON market_auction_bids(bidder_account_id, created_at);
    CREATE INDEX IF NOT EXISTS idx_market_buy_orders_status_cat_price ON market_buy_orders(status, category, unit_offer_sob);
    CREATE INDEX IF NOT EXISTS idx_market_buy_orders_buyer_status ON market_buy_orders(buyer_account_id, status);
    CREATE INDEX IF NOT EXISTS idx_market_buy_orders_item_status ON market_buy_orders(item_id, status);
    CREATE INDEX IF NOT EXISTS idx_market_buy_orders_status_expires ON market_buy_orders(status, expires_at);
    CREATE INDEX IF NOT EXISTS idx_market_wishlist_item ON market_wishlist(item_id);
    CREATE INDEX IF NOT EXISTS idx_market_notifications_account_id ON market_notifications(account_id, id);
    CREATE INDEX IF NOT EXISTS idx_market_notifications_account_read ON market_notifications(account_id, read_at);
  `);
}

export function seedStarterMarketListingsIfEmpty(db, nowMs = Date.now()) {
  const existingListings = Number(db.prepare('SELECT COUNT(*) AS cnt FROM market_listings').get()?.cnt || 0);
  const existingEquipSeeds = existingListings > 0
    ? Number(db.prepare(`SELECT COUNT(*) AS cnt FROM market_listings WHERE id LIKE 'mkt_seed_%' AND category = 'equipment'`).get()?.cnt || 0)
    : 0;
  const shouldInsertAll = existingListings === 0;
  const shouldTopUpEquip = existingListings > 0 && existingEquipSeeds === 0;

  const ts = Math.floor(Number(nowMs) || Date.now());
  const npcExpiresAt = ts + MARKET_DEFAULT_EXPIRY_MS * 4;
  const insListing = db.prepare(`
    INSERT OR IGNORE INTO market_listings (
      id, seller_account_id, seller_name, item_id, item_name, category,
      quality, quantity, remaining_qty, unit_price_sob, status,
      expires_at, created_at, updated_at,
      equip_slot, rarity_tier, required_level, meta_json
    ) VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?, 'active', ?, ?, ?, ?, ?, ?, ?)
  `);
  const insSale = db.prepare(`
    INSERT OR IGNORE INTO market_sales_history (
      id, listing_id, item_id, item_name, category, quality, quantity,
      unit_price_sob, total_sob, fee_sob, seller_account_id, seller_name,
      buyer_account_id, buyer_name, sold_at,
      equip_slot, rarity_tier, required_level, meta_json
    ) VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?)
  `);
  const backfillListing = db.prepare(`
    UPDATE market_listings
    SET equip_slot = CASE WHEN equip_slot = '' THEN ? ELSE equip_slot END,
        rarity_tier = CASE WHEN rarity_tier = 0 THEN ? ELSE rarity_tier END,
        required_level = CASE WHEN required_level = 0 THEN ? ELSE required_level END
    WHERE LOWER(item_id) = LOWER(?) AND (equip_slot = '' OR rarity_tier = 0 OR required_level = 0)
  `);
  const backfillSale = db.prepare(`
    UPDATE market_sales_history
    SET equip_slot = CASE WHEN equip_slot = '' THEN ? ELSE equip_slot END,
        rarity_tier = CASE WHEN rarity_tier = 0 THEN ? ELSE rarity_tier END,
        required_level = CASE WHEN required_level = 0 THEN ? ELSE required_level END
    WHERE LOWER(item_id) = LOWER(?) AND (equip_slot = '' OR rarity_tier = 0 OR required_level = 0)
  `);
  const backfillMailbox = db.prepare(`
    UPDATE market_mailbox
    SET equip_slot = CASE WHEN equip_slot = '' THEN ? ELSE equip_slot END,
        rarity_tier = CASE WHEN rarity_tier = 0 THEN ? ELSE rarity_tier END,
        required_level = CASE WHEN required_level = 0 THEN ? ELSE required_level END
    WHERE LOWER(item_id) = LOWER(?) AND (equip_slot = '' OR rarity_tier = 0 OR required_level = 0)
  `);

  const salesCount = Number(db.prepare('SELECT COUNT(*) AS cnt FROM market_sales_history').get()?.cnt || 0);
  const equipSeeds = STARTER_LISTINGS.filter((s) => s.category === 'equipment');
  const equipSales = STARTER_SALES.filter((h) => h.category === 'equipment');

  let inserted = 0;
  const tx = db.transaction(() => {
    if (shouldInsertAll || shouldTopUpEquip) {
      const targetListings = shouldInsertAll ? STARTER_LISTINGS : equipSeeds;
      for (let i = 0; i < targetListings.length; i++) {
        const s = targetListings[i];
        const createdAt = ts - (STARTER_LISTINGS.length - STARTER_LISTINGS.indexOf(s)) * 60 * 1000;
        const info = insListing.run(
          s.id,
          NPC_MARKET_SELLER_ID,
          NPC_MARKET_SELLER_NAME,
          s.itemId,
          s.itemName,
          s.category,
          s.quality,
          s.quantity,
          s.quantity,
          s.unitPriceSob,
          npcExpiresAt,
          createdAt,
          createdAt,
          s.equipSlot || '',
          Number(s.rarityTier || 0),
          Number(s.requiredLevel || 0),
          s.metaJson || '{}',
        );
        inserted += info.changes;
      }

      const targetSales = (shouldInsertAll && salesCount === 0) ? STARTER_SALES : (shouldTopUpEquip ? equipSales : []);
      for (const h of targetSales) {
        const totalSob = h.quantity * h.unitPriceSob;
        const feeSob = computeMarketFee(totalSob);
        insSale.run(
          h.id,
          h.listingId,
          h.itemId,
          h.itemName,
          h.category,
          h.quality,
          h.quantity,
          h.unitPriceSob,
          totalSob,
          feeSob,
          NPC_MARKET_SELLER_ID,
          NPC_MARKET_SELLER_NAME,
          NPC_ARCHIVE_BUYER_ID,
          NPC_ARCHIVE_BUYER_NAME,
          ts - h.agoMs,
          h.equipSlot || '',
          Number(h.rarityTier || 0),
          Number(h.requiredLevel || 0),
          h.metaJson || '{}',
        );
      }
    }

    if (existingListings > 0) {
      for (const s of equipSeeds) {
        const slot = s.equipSlot || '';
        const rarity = Number(s.rarityTier || 0);
        const reqLv = Number(s.requiredLevel || 0);
        backfillListing.run(slot, rarity, reqLv, s.itemId);
        backfillSale.run(slot, rarity, reqLv, s.itemId);
        backfillMailbox.run(slot, rarity, reqLv, s.itemId);
      }
    }
  });
  tx();
  return inserted;
}

function formatListing(row) {
  if (!row) return null;
  const remainingQty = Number(row.remaining_qty || 0);
  const unitPriceSob = Number(row.unit_price_sob || 0);
  return {
    id: row.id,
    sellerAccountId: row.seller_account_id,
    sellerName: row.seller_name,
    isNpc: row.seller_account_id === NPC_MARKET_SELLER_ID,
    itemId: row.item_id,
    itemName: row.item_name,
    category: row.category,
    quality: Number(row.quality || 0),
    quantity: Number(row.quantity || 0),
    remainingQty,
    unitPriceSob,
    totalRemainingSob: remainingQty * unitPriceSob,
    status: row.status,
    expiresAt: Number(row.expires_at || 0),
    createdAt: Number(row.created_at || 0),
    updatedAt: Number(row.updated_at || 0),
    equipSlot: row.equip_slot || '',
    rarityTier: Number(row.rarity_tier || 0),
    requiredLevel: Number(row.required_level || 0),
    metaJson: row.meta_json || '{}',
  };
}

function formatSale(row) {
  if (!row) return null;
  return {
    id: row.id,
    listingId: row.listing_id,
    itemId: row.item_id,
    itemName: row.item_name,
    category: row.category,
    quality: Number(row.quality || 0),
    quantity: Number(row.quantity || 0),
    unitPriceSob: Number(row.unit_price_sob || 0),
    totalSob: Number(row.total_sob || 0),
    feeSob: Number(row.fee_sob || 0),
    sellerAccountId: row.seller_account_id,
    sellerName: row.seller_name,
    buyerAccountId: row.buyer_account_id,
    buyerName: row.buyer_name,
    soldAt: Number(row.sold_at || 0),
    equipSlot: row.equip_slot || '',
    rarityTier: Number(row.rarity_tier || 0),
    requiredLevel: Number(row.required_level || 0),
    metaJson: row.meta_json || '{}',
  };
}

function formatMailbox(row) {
  if (!row) return null;
  const claimedAt = row.claimed_at === null || row.claimed_at === undefined ? null : Number(row.claimed_at);
  return {
    id: row.id,
    accountId: row.account_id,
    kind: row.kind,
    listingId: row.listing_id || '',
    itemId: row.item_id || '',
    itemName: row.item_name || '',
    category: row.category || 'other',
    quality: Number(row.quality || 0),
    quantity: Number(row.quantity || 0),
    sobAmount: Number(row.sob_amount || 0),
    note: row.note || '',
    createdAt: Number(row.created_at || 0),
    claimedAt,
    claimed: claimedAt !== null,
    equipSlot: row.equip_slot || '',
    rarityTier: Number(row.rarity_tier || 0),
    requiredLevel: Number(row.required_level || 0),
    metaJson: row.meta_json || '{}',
  };
}

function parseJsonObjectSafe(raw) {
  if (typeof raw !== 'string' || !raw) return {};
  try {
    const parsed = JSON.parse(raw);
    return parsed && typeof parsed === 'object' && !Array.isArray(parsed) ? parsed : {};
  } catch {
    return {};
  }
}

function computeMinNextBid(row) {
  const bidCount = Number(row?.bid_count || 0);
  if (bidCount <= 0) return Number(row?.starting_bid_sob || 0);
  return Number(row?.current_bid_sob || 0) + Math.max(1, Number(row?.min_increment_sob || 1));
}

function formatAuction(row) {
  if (!row) return null;
  const bidCount = Number(row.bid_count || 0);
  const currentBidSob = Number(row.current_bid_sob || 0);
  const minIncrementSob = Math.max(1, Number(row.min_increment_sob || 1));
  return {
    id: row.id,
    sellerAccountId: row.seller_account_id,
    sellerName: row.seller_name,
    itemId: row.item_id,
    itemName: row.item_name,
    category: row.category,
    quantity: Number(row.quantity || 0),
    startingBidSob: Number(row.starting_bid_sob || 0),
    minIncrementSob,
    buyoutPriceSob: Number(row.buyout_price_sob || 0),
    currentBidSob,
    currentBidderAccountId: row.current_bidder_account_id || '',
    currentBidderName: row.current_bidder_name || '',
    bidCount,
    minNextBidSob: computeMinNextBid(row),
    equipSlot: row.equip_slot || '',
    rarityTier: Number(row.rarity_tier || 0),
    requiredLevel: Number(row.required_level || 0),
    metaJson: row.meta_json || '{}',
    status: row.status,
    endsAt: Number(row.ends_at || 0),
    createdAt: Number(row.created_at || 0),
    updatedAt: Number(row.updated_at || 0),
  };
}

function formatBuyOrder(row) {
  if (!row) return null;
  const remainingQty = Number(row.remaining_qty || 0);
  const unitOfferSob = Number(row.unit_offer_sob || 0);
  return {
    id: row.id,
    buyerAccountId: row.buyer_account_id,
    buyerName: row.buyer_name,
    itemId: row.item_id,
    itemName: row.item_name,
    category: row.category,
    quantity: Number(row.quantity || 0),
    remainingQty,
    unitOfferSob,
    escrowRemainingSob: remainingQty * unitOfferSob,
    equipSlot: row.equip_slot || '',
    rarityTier: Number(row.rarity_tier || 0),
    requiredLevel: Number(row.required_level || 0),
    status: row.status,
    expiresAt: Number(row.expires_at || 0),
    createdAt: Number(row.created_at || 0),
    updatedAt: Number(row.updated_at || 0),
  };
}

function formatNotification(row) {
  if (!row) return null;
  const readAt = row.read_at === null || row.read_at === undefined ? null : Number(row.read_at);
  const payloadJson = row.payload_json || '{}';
  return {
    id: Number(row.id),
    kind: row.kind,
    payloadJson,
    payload: parseJsonObjectSafe(payloadJson),
    readAt,
    isRead: readAt !== null,
    createdAt: Number(row.created_at || 0),
  };
}

function formatSseFrame(ev) {
  return `id: ${ev.eventId}\nevent: ${ev.kind}\ndata: ${JSON.stringify({
    id: ev.id,
    eventId: ev.eventId,
    kind: ev.kind,
    payload: ev.payload,
    createdAt: ev.createdAt,
  })}\n\n`;
}

export function createGlobalMarketStore(db, { now = () => Date.now(), seedStarter = true, gemRules = null } = {}) {
  ensureGlobalMarketSchema(db);
  if (seedStarter) seedStarterMarketListingsIfEmpty(db, resolveNowMs(now));

  const st = {
    findExpiredBatch: db.prepare(`
      SELECT * FROM market_listings
      WHERE status = 'active' AND expires_at <= ?
      LIMIT ?
    `),
    markExpired: db.prepare(`
      UPDATE market_listings
      SET status = 'expired', updated_at = ?
      WHERE id = ? AND status = 'active'
    `),
    countActiveAll: db.prepare(`
      SELECT COUNT(*) AS cnt FROM market_listings
      WHERE status = 'active' AND expires_at > ? AND remaining_qty > 0
    `),
    countActiveBySeller: db.prepare(`
      SELECT COUNT(*) AS cnt FROM market_listings
      WHERE seller_account_id = ? AND status = 'active' AND expires_at > ? AND remaining_qty > 0
    `),
    findListingById: db.prepare('SELECT * FROM market_listings WHERE id = ?'),
    insertListing: db.prepare(`
      INSERT INTO market_listings (
        id, seller_account_id, seller_name, item_id, item_name, category,
        quality, quantity, remaining_qty, unit_price_sob, status,
        expires_at, created_at, updated_at,
        equip_slot, rarity_tier, required_level, meta_json
      ) VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?, 'active', ?, ?, ?, ?, ?, ?, ?)
    `),
    decrementListing: db.prepare(`
      UPDATE market_listings
      SET remaining_qty = remaining_qty - ?,
          status = CASE WHEN remaining_qty - ? <= 0 THEN 'sold' ELSE 'active' END,
          updated_at = ?
      WHERE id = ? AND status = 'active' AND expires_at > ? AND remaining_qty >= ?
    `),
    cancelListing: db.prepare(`
      UPDATE market_listings
      SET status = 'cancelled', updated_at = ?
      WHERE id = ? AND status = 'active'
    `),
    insertSale: db.prepare(`
      INSERT INTO market_sales_history (
        id, listing_id, item_id, item_name, category, quality, quantity,
        unit_price_sob, total_sob, fee_sob, seller_account_id, seller_name,
        buyer_account_id, buyer_name, sold_at,
        equip_slot, rarity_tier, required_level, meta_json
      ) VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?)
    `),
    findSaleById: db.prepare('SELECT * FROM market_sales_history WHERE id = ?'),
    insertMailbox: db.prepare(`
      INSERT INTO market_mailbox (
        id, account_id, kind, listing_id, item_id, item_name, category,
        quality, quantity, sob_amount, note, created_at, claimed_at,
        equip_slot, rarity_tier, required_level, meta_json
      ) VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, NULL, ?, ?, ?, ?)
    `),
    findMailboxById: db.prepare('SELECT * FROM market_mailbox WHERE id = ?'),
    listMyListings: db.prepare(`
      SELECT * FROM market_listings
      WHERE seller_account_id = ?
      ORDER BY CASE status WHEN 'active' THEN 0 ELSE 1 END ASC, updated_at DESC
      LIMIT 100
    `),
    listMyMailbox: db.prepare(`
      SELECT * FROM market_mailbox
      WHERE account_id = ?
      ORDER BY CASE WHEN claimed_at IS NULL THEN 0 ELSE 1 END ASC, created_at DESC
      LIMIT 100
    `),
    countPendingMailbox: db.prepare(`
      SELECT COUNT(*) AS cnt FROM market_mailbox
      WHERE account_id = ? AND claimed_at IS NULL
    `),
    listUnclaimedMailbox: db.prepare(`
      SELECT * FROM market_mailbox
      WHERE account_id = ? AND claimed_at IS NULL
      ORDER BY created_at ASC
    `),
    claimMailboxOne: db.prepare(`
      UPDATE market_mailbox
      SET claimed_at = ?
      WHERE id = ? AND account_id = ? AND claimed_at IS NULL
    `),
    claimMailboxAll: db.prepare(`
      UPDATE market_mailbox
      SET claimed_at = ?
      WHERE account_id = ? AND claimed_at IS NULL
    `),
    listMyRecentSales: db.prepare(`
      SELECT * FROM market_sales_history
      WHERE seller_account_id = ? OR buyer_account_id = ?
      ORDER BY sold_at DESC
      LIMIT 40
    `),
    itemSalesStats: db.prepare(`
      SELECT
        COUNT(*) AS cnt,
        ROUND(AVG(unit_price_sob)) AS avg_price,
        MIN(unit_price_sob) AS min_price,
        MAX(unit_price_sob) AS max_price
      FROM market_sales_history
      WHERE LOWER(item_id) = LOWER(?)
    `),
    itemRecentSales: db.prepare(`
      SELECT * FROM market_sales_history
      WHERE LOWER(item_id) = LOWER(?)
      ORDER BY sold_at DESC
      LIMIT 25
    `),
    itemActiveLowest: db.prepare(`
      SELECT MIN(unit_price_sob) AS min_price
      FROM market_listings
      WHERE LOWER(item_id) = LOWER(?) AND status = 'active' AND expires_at > ? AND remaining_qty > 0
    `),
    itemAvgSalePrice: db.prepare(`
      SELECT CAST(ROUND(AVG(unit_price_sob)) AS INTEGER) AS avg_price
      FROM market_sales_history
      WHERE LOWER(item_id) = LOWER(?)
    `),
    countActiveByCategory: db.prepare(`
      SELECT category, COUNT(*) AS cnt
      FROM market_listings
      WHERE status = 'active' AND expires_at > ? AND remaining_qty > 0
      GROUP BY category
    `),
    countHotDealsAll: db.prepare(`
      WITH avg_p AS (
        SELECT LOWER(item_id) AS item_id, CAST(ROUND(AVG(unit_price_sob)) AS INTEGER) AS avg_price
        FROM market_sales_history
        GROUP BY LOWER(item_id)
      )
      SELECT COUNT(*) AS cnt
      FROM market_listings l
      INNER JOIN avg_p ON avg_p.item_id = LOWER(l.item_id)
      WHERE l.status = 'active' AND l.expires_at > ? AND l.remaining_qty > 0
        AND avg_p.avg_price > 0
        AND l.unit_price_sob * 100 <= avg_p.avg_price * 80
    `),
    selectFeaturedGlobal: db.prepare(`
      WITH avg_p AS (
        SELECT LOWER(item_id) AS item_id, CAST(ROUND(AVG(unit_price_sob)) AS INTEGER) AS avg_price
        FROM market_sales_history
        GROUP BY LOWER(item_id)
      ),
      max_ts AS (
        SELECT COALESCE(MAX(created_at), 0) AS newest_ts
        FROM market_listings
        WHERE status = 'active' AND expires_at > ? AND remaining_qty > 0 AND unit_price_sob > 0
      ),
      scored AS (
        SELECT
          l.*,
          COALESCE(avg_p.avg_price, 0) AS avg_price,
          CASE
            WHEN COALESCE(avg_p.avg_price, 0) > 0
            THEN CAST(ROUND(((avg_p.avg_price - l.unit_price_sob) * 100.0) / avg_p.avg_price) AS INTEGER)
            ELSE 0
          END AS discount_pct,
          CASE
            WHEN ? <> '' AND LOWER(l.seller_account_id) = LOWER(?) THEN 1
            ELSE 0
          END AS is_own,
          max_ts.newest_ts AS newest_ts
        FROM market_listings l
        LEFT JOIN avg_p ON avg_p.item_id = LOWER(l.item_id)
        CROSS JOIN max_ts
        WHERE l.status = 'active' AND l.expires_at > ? AND l.remaining_qty > 0 AND l.unit_price_sob > 0
      )
      SELECT
        s.*,
        (
          CASE
            WHEN s.avg_price <= 0 THEN 0
            WHEN s.unit_price_sob * 100 <= s.avg_price * 80 THEN 60 + MAX(0, MIN(60, s.discount_pct * 2))
            WHEN s.unit_price_sob * 100 <= s.avg_price * 95 THEN 35 + MAX(0, MIN(30, s.discount_pct * 2))
            WHEN s.unit_price_sob * 100 <= s.avg_price * 112 THEN 10
            ELSE -20
          END
          + CASE WHEN s.rarity_tier > 0 THEN s.rarity_tier * 20 ELSE 0 END
          + CASE WHEN s.quality > 0 THEN s.quality * 10 ELSE 0 END
          + CASE WHEN s.category = 'equipment' OR TRIM(COALESCE(s.equip_slot, '')) <> '' THEN 15 ELSE 0 END
          + CASE
              WHEN s.newest_ts > 0 AND s.created_at > 0 AND s.created_at <= s.newest_ts
              THEN MAX(0, 10 - MIN(10, CAST(((s.newest_ts - s.created_at) / 3600000) / 16 AS INTEGER)))
              ELSE 0
            END
        ) AS featured_score
      FROM scored s
      ORDER BY s.is_own ASC, featured_score DESC, s.created_at DESC, s.discount_pct DESC, s.id ASC
      LIMIT 1
    `),
    accountExists: db.prepare('SELECT 1 FROM accounts WHERE id = ?'),
    getMerchantProgress: db.prepare('SELECT * FROM market_merchant_progress WHERE account_id = ?'),
    upsertMerchantProgress: db.prepare(`
      INSERT INTO market_merchant_progress (
        account_id, total_listings_created, total_purchases, total_sales,
        total_volume_sob, total_deals_sniped, bonus_mission_xp, streak_days,
        last_trade_day_utc, daily_day_utc, daily_missions_json,
        unlocked_badges_json, updated_at
      ) VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?)
      ON CONFLICT(account_id) DO UPDATE SET
        total_listings_created = excluded.total_listings_created,
        total_purchases = excluded.total_purchases,
        total_sales = excluded.total_sales,
        total_volume_sob = excluded.total_volume_sob,
        total_deals_sniped = excluded.total_deals_sniped,
        bonus_mission_xp = excluded.bonus_mission_xp,
        streak_days = excluded.streak_days,
        last_trade_day_utc = excluded.last_trade_day_utc,
        daily_day_utc = excluded.daily_day_utc,
        daily_missions_json = excluded.daily_missions_json,
        unlocked_badges_json = excluded.unlocked_badges_json,
        updated_at = excluded.updated_at
    `),
    insertCountedMerchantEvent: db.prepare(`
      INSERT OR IGNORE INTO market_merchant_counted_events (account_id, event_kind, event_id, created_at)
      VALUES (?, ?, ?, ?)
    `),
    findExpiredAuctionsBatch: db.prepare(`
      SELECT * FROM market_auctions
      WHERE status = 'active' AND ends_at <= ?
      LIMIT ?
    `),
    markAuctionExpired: db.prepare(`
      UPDATE market_auctions
      SET status = 'expired', updated_at = ?
      WHERE id = ? AND status = 'active' AND bid_count = 0
    `),
    settleExpiredAuction: db.prepare(`
      UPDATE market_auctions
      SET status = 'settled', updated_at = ?
      WHERE id = ? AND status = 'active' AND bid_count > 0
    `),
    countActiveAuctionsAll: db.prepare(`
      SELECT COUNT(*) AS cnt FROM market_auctions
      WHERE status = 'active' AND ends_at > ?
    `),
    countActiveAuctionsBySeller: db.prepare(`
      SELECT COUNT(*) AS cnt FROM market_auctions
      WHERE seller_account_id = ? AND status = 'active' AND ends_at > ?
    `),
    findAuctionById: db.prepare('SELECT * FROM market_auctions WHERE id = ?'),
    insertAuction: db.prepare(`
      INSERT INTO market_auctions (
        id, seller_account_id, seller_name, item_id, item_name, category,
        quantity, starting_bid_sob, min_increment_sob, buyout_price_sob,
        current_bid_sob, current_bidder_account_id, current_bidder_name, bid_count,
        equip_slot, rarity_tier, required_level, meta_json,
        status, ends_at, created_at, updated_at
      ) VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?, 0, '', '', 0, ?, ?, ?, ?, 'active', ?, ?, ?)
    `),
    casUpdateAuctionBid: db.prepare(`
      UPDATE market_auctions
      SET current_bid_sob = ?,
          current_bidder_account_id = ?,
          current_bidder_name = ?,
          bid_count = bid_count + 1,
          ends_at = ?,
          updated_at = ?
      WHERE id = ?
        AND status = 'active'
        AND ends_at > ?
        AND bid_count = ?
        AND current_bid_sob = ?
    `),
    casBuyoutAuction: db.prepare(`
      UPDATE market_auctions
      SET status = 'settled',
          current_bid_sob = ?,
          current_bidder_account_id = ?,
          current_bidder_name = ?,
          updated_at = ?
      WHERE id = ?
        AND status = 'active'
        AND ends_at > ?
        AND bid_count = ?
        AND current_bid_sob = ?
    `),
    casCancelAuction: db.prepare(`
      UPDATE market_auctions
      SET status = 'cancelled', updated_at = ?
      WHERE id = ? AND status = 'active' AND bid_count = 0
    `),
    insertAuctionBid: db.prepare(`
      INSERT INTO market_auction_bids (
        id, auction_id, bidder_account_id, bidder_name, amount_sob, created_at, refunded_at
      ) VALUES (?, ?, ?, ?, ?, ?, NULL)
    `),
    markPriorBidsRefunded: db.prepare(`
      UPDATE market_auction_bids
      SET refunded_at = ?
      WHERE auction_id = ? AND refunded_at IS NULL
    `),
    findExpiredBuyOrdersBatch: db.prepare(`
      SELECT * FROM market_buy_orders
      WHERE status = 'active' AND expires_at <= ?
      LIMIT ?
    `),
    markBuyOrderExpired: db.prepare(`
      UPDATE market_buy_orders
      SET status = 'expired', updated_at = ?
      WHERE id = ? AND status = 'active'
    `),
    countActiveBuyOrdersAll: db.prepare(`
      SELECT COUNT(*) AS cnt FROM market_buy_orders
      WHERE status = 'active' AND expires_at > ? AND remaining_qty > 0
    `),
    countActiveBuyOrdersByBuyer: db.prepare(`
      SELECT COUNT(*) AS cnt FROM market_buy_orders
      WHERE buyer_account_id = ? AND status = 'active' AND expires_at > ? AND remaining_qty > 0
    `),
    findBuyOrderById: db.prepare('SELECT * FROM market_buy_orders WHERE id = ?'),
    insertBuyOrder: db.prepare(`
      INSERT INTO market_buy_orders (
        id, buyer_account_id, buyer_name, item_id, item_name, category,
        quantity, remaining_qty, unit_offer_sob,
        equip_slot, rarity_tier, required_level,
        status, expires_at, created_at, updated_at
      ) VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, 'active', ?, ?, ?)
    `),
    casDecrementBuyOrder: db.prepare(`
      UPDATE market_buy_orders
      SET remaining_qty = remaining_qty - ?,
          status = CASE WHEN remaining_qty - ? <= 0 THEN 'fulfilled' ELSE 'active' END,
          updated_at = ?
      WHERE id = ? AND status = 'active' AND expires_at > ? AND remaining_qty >= ?
    `),
    casCancelBuyOrder: db.prepare(`
      UPDATE market_buy_orders
      SET status = 'cancelled', updated_at = ?
      WHERE id = ? AND status = 'active'
    `),
    listWishlistByAccount: db.prepare(`
      SELECT * FROM market_wishlist
      WHERE account_id = ?
      ORDER BY created_at DESC, item_id ASC
    `),
    countWishlistByAccount: db.prepare('SELECT COUNT(*) AS cnt FROM market_wishlist WHERE account_id = ?'),
    getWishlistEntry: db.prepare('SELECT * FROM market_wishlist WHERE account_id = ? AND item_id = ?'),
    upsertWishlistEntry: db.prepare(`
      INSERT INTO market_wishlist (account_id, item_id, item_name, target_max_price_sob, created_at)
      VALUES (?, ?, ?, ?, ?)
      ON CONFLICT(account_id, item_id) DO UPDATE SET
        item_name = excluded.item_name,
        target_max_price_sob = excluded.target_max_price_sob
    `),
    deleteWishlistEntry: db.prepare('DELETE FROM market_wishlist WHERE account_id = ? AND item_id = ?'),
    findWishlistMatches: db.prepare(`
      SELECT account_id, target_max_price_sob
      FROM market_wishlist
      WHERE LOWER(item_id) = LOWER(?)
        AND (target_max_price_sob = 0 OR target_max_price_sob >= ?)
        AND account_id <> ?
    `),
    itemActiveLowestAndCount: db.prepare(`
      SELECT MIN(unit_price_sob) AS min_price, COUNT(*) AS cnt
      FROM market_listings
      WHERE LOWER(item_id) = LOWER(?) AND status = 'active' AND expires_at > ? AND remaining_qty > 0
    `),
    insertNotification: db.prepare(`
      INSERT INTO market_notifications (account_id, kind, payload_json, read_at, created_at)
      VALUES (?, ?, ?, NULL, ?)
    `),
    listNotificationsInitial: db.prepare(`
      SELECT * FROM market_notifications
      WHERE account_id = ?
      ORDER BY id DESC
      LIMIT ?
    `),
    listNotificationsSince: db.prepare(`
      SELECT * FROM market_notifications
      WHERE account_id = ? AND id > ?
      ORDER BY id ASC
      LIMIT ?
    `),
    countUnreadNotifications: db.prepare(`
      SELECT COUNT(*) AS cnt FROM market_notifications
      WHERE account_id = ? AND read_at IS NULL
    `),
    latestNotificationId: db.prepare(`
      SELECT COALESCE(MAX(id), 0) AS latest_id FROM market_notifications
      WHERE account_id = ?
    `),
    markNotificationsReadUpTo: db.prepare(`
      UPDATE market_notifications
      SET read_at = ?
      WHERE account_id = ? AND read_at IS NULL AND id <= ?
    `),
  };

  let nextEventId = 0;
  let txDepth = 0;
  let pendingSseEvents = [];
  const eventRingBuffer = [];
  const subscribers = new Map();
  let keepaliveTimer = null;

  function totalSubscriberCount() {
    let total = 0;
    for (const set of subscribers.values()) total += set.size;
    return total;
  }

  function stopKeepaliveIfIdle() {
    if (totalSubscriberCount() === 0 && keepaliveTimer !== null) {
      clearInterval(keepaliveTimer);
      keepaliveTimer = null;
    }
  }

  function detachSubscriber(accountId, res) {
    const set = subscribers.get(accountId);
    if (!set) return;
    set.delete(res);
    if (set.size === 0) subscribers.delete(accountId);
    stopKeepaliveIfIdle();
  }

  function writeSseChunk(accountId, res, chunk) {
    if (res.writableEnded || res.destroyed) {
      detachSubscriber(accountId, res);
      return false;
    }
    try {
      res.write(chunk);
      return true;
    } catch {
      detachSubscriber(accountId, res);
      return false;
    }
  }

  function ensureKeepalive() {
    if (keepaliveTimer !== null) return;
    keepaliveTimer = setInterval(() => {
      for (const [accId, set] of [...subscribers.entries()]) {
        for (const res of [...set]) {
          writeSseChunk(accId, res, ': keepalive\n\n');
        }
      }
      stopKeepaliveIfIdle();
    }, MARKET_SSE_KEEPALIVE_MS);
    if (typeof keepaliveTimer.unref === 'function') keepaliveTimer.unref();
  }

  function flushPendingSse() {
    if (pendingSseEvents.length === 0) return;
    const batch = pendingSseEvents;
    pendingSseEvents = [];
    for (const item of batch) {
      const eventId = ++nextEventId;
      const ev = {
        eventId,
        id: item.dbId,
        accountId: item.accountId,
        kind: item.kind,
        payload: item.payload,
        createdAt: item.createdAt,
      };
      eventRingBuffer.push(ev);
      if (eventRingBuffer.length > MARKET_SSE_RING_BUFFER_SIZE) {
        eventRingBuffer.shift();
      }
      const set = subscribers.get(item.accountId);
      if (!set || set.size === 0) continue;
      const frame = formatSseFrame(ev);
      for (const res of [...set]) {
        writeSseChunk(item.accountId, res, frame);
      }
    }
  }

  function runTx(fn) {
    const isOuter = txDepth === 0;
    txDepth++;
    try {
      const result = db.transaction(fn)();
      txDepth--;
      if (isOuter) flushPendingSse();
      return result;
    } catch (err) {
      txDepth--;
      if (isOuter) pendingSseEvents = [];
      throw err;
    }
  }

  function emitNotification(accountId, kind, payloadObj, ts) {
    if (!accountId || accountId === NPC_MARKET_SELLER_ID || !st.accountExists.get(accountId)) return null;
    const payload = payloadObj && typeof payloadObj === 'object' ? payloadObj : {};
    const payloadJson = JSON.stringify(payload);
    const info = st.insertNotification.run(accountId, String(kind), payloadJson, ts);
    const item = {
      dbId: Number(info.lastInsertRowid),
      accountId,
      kind: String(kind),
      payload,
      createdAt: ts,
    };
    pendingSseEvents.push(item);
    if (txDepth === 0) flushPendingSse();
    return item;
  }

  function validateTradableItem(rawItemIdInput, action = 'list') {
    const rawItemId = String(rawItemIdInput ?? '').trim();
    if (!ITEM_ID_RE.test(rawItemId)) {
      return {
        ok: false,
        response: { status: 400, body: { ok: false, code: 'invalid_item_id', error: 'Identificador de item inválido.' } },
      };
    }
    const itemId = rawItemId.toLowerCase();

    if (gemRules && typeof gemRules.validateItemAction === 'function') {
      const check = gemRules.validateItemAction({ action, itemId });
      if (!check.ok) {
        if (check.code === 'item_protected') {
          return {
            ok: false,
            response: {
              status: 422,
              body: {
                ok: false,
                code: 'item_protected',
                reason: check.reason || 'protected',
                itemId,
                error: 'Este item é protegido ou histórico e não pode ser negociado no Mercado Global.',
              },
            },
          };
        }
        return {
          ok: false,
          response: {
            status: 400,
            body: { ok: false, code: check.code || 'invalid_item_id', error: 'Não foi possível validar este item.' },
          },
        };
      }
    }

    if (MARKET_BLOCKED_ITEM_IDS.has(itemId)) {
      const isBackpack = itemId.startsWith('eq_backpack_');
      return {
        ok: false,
        response: {
          status: 422,
          body: {
            ok: false,
            code: 'item_protected',
            reason: isBackpack ? 'backpack_bound' : 'historical',
            itemId,
            error: isBackpack
              ? 'Mochilas equipáveis não podem ser negociadas no Mercado Global.'
              : 'Este item é protegido ou histórico e não pode ser negociado no Mercado Global.',
          },
        },
      };
    }

    if (FALLBACK_BLOCKED_PREFIXES.some((prefix) => itemId.startsWith(prefix))) {
      return {
        ok: false,
        response: {
          status: 422,
          body: {
            ok: false,
            code: 'item_protected',
            reason: itemId.startsWith('pet_') ? 'pet' : 'historical',
            itemId,
            error: 'Pets, fragmentos, chaves, relíquias e cristais do destino não podem ser negociados no Mercado Global.',
          },
        },
      };
    }

    return { ok: true, itemId };
  }

  function validateDurationHours(raw, defaultHours) {
    if (raw === undefined || raw === null || raw === '') {
      return { ok: true, value: defaultHours };
    }
    const hours = parseStrictInt(raw);
    if (hours === null || hours < AUCTION_MIN_DURATION_HOURS || hours > AUCTION_MAX_DURATION_HOURS) {
      return { ok: false, value: 0 };
    }
    return { ok: true, value: hours };
  }

  function saveMerchantState(accountId, state, ts) {
    st.upsertMerchantProgress.run(
      accountId,
      state.totalListingsCreated,
      state.totalPurchases,
      state.totalSales,
      state.totalVolumeSob,
      state.totalDealsSniped,
      state.bonusMissionXp,
      state.streakDays,
      state.lastTradeDayKeyUtc,
      state.dailyDayKeyUtc,
      JSON.stringify(state.missions),
      JSON.stringify(state.unlockedBadges),
      ts,
    );
  }

  function recordMerchantListing(accountId, listingId, category, ts) {
    if (!accountId || accountId === NPC_MARKET_SELLER_ID || !st.accountExists.get(accountId)) return;
    const ev = st.insertCountedMerchantEvent.run(accountId, 'listing', listingId, ts);
    if (ev.changes !== 1) return;
    const state = loadMerchantState(st.getMerchantProgress.get(accountId), ts);
    state.totalListingsCreated = Math.min(MAX_INT32, state.totalListingsCreated + 1);
    advanceDailyMissions(state, 'list', 1);
    if (category === 'equipment') advanceDailyMissions(state, 'equip', 1);
    saveMerchantState(accountId, state, ts);
  }

  function recordMerchantPurchase(buyerAccountId, saleId, category, totalSob, isGoodDeal, ts) {
    if (!buyerAccountId || buyerAccountId === NPC_MARKET_SELLER_ID || !st.accountExists.get(buyerAccountId)) return;
    const ev = st.insertCountedMerchantEvent.run(buyerAccountId, 'purchase', saleId, ts);
    if (ev.changes !== 1) return;
    const state = loadMerchantState(st.getMerchantProgress.get(buyerAccountId), ts);
    const safeVolume = Math.max(0, Math.floor(Number(totalSob) || 0));
    state.totalPurchases = Math.min(MAX_INT32, state.totalPurchases + 1);
    state.totalVolumeSob = state.totalVolumeSob + safeVolume;
    if (isGoodDeal) state.totalDealsSniped = Math.min(MAX_INT32, state.totalDealsSniped + 1);
    touchTradeStreakState(state, ts);
    advanceDailyMissions(state, 'buy', 1);
    advanceDailyMissions(state, 'trade', 1);
    if (isGoodDeal) advanceDailyMissions(state, 'deal', 1);
    if (category === 'equipment') advanceDailyMissions(state, 'equip', 1);
    if (safeVolume > 0) advanceDailyMissions(state, 'volume', Math.min(MAX_INT32, safeVolume));
    saveMerchantState(buyerAccountId, state, ts);
  }

  function recordMerchantSale(sellerAccountId, saleId, category, totalSob, ts) {
    if (!sellerAccountId || sellerAccountId === NPC_MARKET_SELLER_ID || !st.accountExists.get(sellerAccountId)) return;
    const ev = st.insertCountedMerchantEvent.run(sellerAccountId, 'sale', saleId, ts);
    if (ev.changes !== 1) return;
    const state = loadMerchantState(st.getMerchantProgress.get(sellerAccountId), ts);
    const safeVolume = Math.max(0, Math.floor(Number(totalSob) || 0));
    state.totalSales = Math.min(MAX_INT32, state.totalSales + 1);
    state.totalVolumeSob = state.totalVolumeSob + safeVolume;
    touchTradeStreakState(state, ts);
    advanceDailyMissions(state, 'sell', 1);
    advanceDailyMissions(state, 'trade', 1);
    if (category === 'equipment') advanceDailyMissions(state, 'equip', 1);
    if (safeVolume > 0) advanceDailyMissions(state, 'volume', Math.min(MAX_INT32, safeVolume));
    saveMerchantState(sellerAccountId, state, ts);
  }

  function loadItemAvgPrices(itemIds) {
    if (itemIds.length === 0) return [];
    const placeholders = itemIds.map(() => '?').join(', ');
    const rows = db.prepare(`
      SELECT
        LOWER(item_id) AS item_id,
        CAST(ROUND(AVG(unit_price_sob)) AS INTEGER) AS avg_price,
        COUNT(*) AS sales_count
      FROM market_sales_history
      WHERE LOWER(item_id) IN (${placeholders})
      GROUP BY LOWER(item_id)
      ORDER BY LOWER(item_id) ASC
    `).all(...itemIds);
    return rows.map((row) => ({
      itemId: row.item_id,
      avgPrice: Number(row.avg_price || 0),
      salesCount: Number(row.sales_count || 0),
    }));
  }

  function expireStaleListings(ts) {
    const expired = st.findExpiredBatch.all(ts, MAX_EXPIRE_BATCH);
    if (expired.length === 0) return 0;
    const tx = db.transaction(() => {
      let count = 0;
      for (const row of expired) {
        const info = st.markExpired.run(ts, row.id);
        if (info.changes !== 1) continue;
        count++;
        if (Number(row.remaining_qty || 0) > 0 && row.seller_account_id !== NPC_MARKET_SELLER_ID) {
          st.insertMailbox.run(
            newId('mkm'),
            row.seller_account_id,
            'item_return',
            row.id,
            row.item_id,
            row.item_name,
            row.category,
            row.quality,
            row.remaining_qty,
            0,
            'Anúncio expirado — item devolvido.',
            ts,
            row.equip_slot || '',
            Number(row.rarity_tier || 0),
            Number(row.required_level || 0),
            row.meta_json || '{}',
          );
        }
      }
      return count;
    });
    return tx();
  }

  function listListings({
    category = 'all',
    slot = 'all',
    search = '',
    sort = 'price_asc',
    limit = 50,
    offset = 0,
    deals = '',
    hotDealsOnly = false,
    viewerAccountId = '',
  } = {}) {
    const ts = resolveNowMs(now);
    expireStaleListings(ts);

    const rawCat = String(category ?? 'all').trim().toLowerCase() || 'all';
    if (!MARKET_CATEGORIES.has(rawCat)) {
      return {
        status: 400,
        body: { ok: false, code: 'invalid_category', error: 'Categoria de mercado inválida.' },
      };
    }

    const rawSlot = String(slot ?? 'all').trim().toLowerCase() || 'all';
    if (!MARKET_EQUIP_SLOT_FILTERS.has(rawSlot)) {
      return {
        status: 400,
        body: { ok: false, code: 'invalid_slot', error: 'Filtro de slot de equipamento inválido.' },
      };
    }

    const rawSort = String(sort ?? 'price_asc').trim().toLowerCase() || 'price_asc';
    const orderKey = VALID_SORTS.has(rawSort) ? rawSort : 'price_asc';
    const orderSql = orderKey === 'price_desc'
      ? 'l.unit_price_sob DESC, l.created_at DESC, l.id ASC'
      : (orderKey === 'newest' ? 'l.created_at DESC, l.id DESC' : 'l.unit_price_sob ASC, l.created_at DESC, l.id ASC');

    const lim = Math.max(1, Math.min(100, Math.floor(Number(limit) || 50)));
    const off = Math.max(0, Math.floor(Number(offset) || 0));
    const q = sanitizeText(search, 64).toLowerCase();
    const hotDealsRaw = String(hotDealsOnly ?? '').trim().toLowerCase();
    const dealsHot = String(deals ?? '').trim().toLowerCase() === 'hot'
      || hotDealsOnly === true
      || hotDealsRaw === '1'
      || hotDealsRaw === 'true';

    const where = [`l.status = 'active'`, 'l.expires_at > ?', 'l.remaining_qty > 0'];
    const params = [ts];
    if (rawCat !== 'all') {
      where.push('l.category = ?');
      params.push(rawCat);
    }
    if (rawSlot !== 'all') {
      const slotGroup = EQUIP_SLOT_FILTER_GROUPS[rawSlot] || [];
      if (slotGroup.length > 0) {
        const placeholders = slotGroup.map(() => '?').join(', ');
        where.push(`l.equip_slot IN (${placeholders})`);
        params.push(...slotGroup);
      }
    }
    if (q) {
      const like = `%${escapeLike(q)}%`;
      where.push(`(LOWER(l.item_name) LIKE ? ESCAPE '\\' OR LOWER(l.item_id) LIKE ? ESCAPE '\\' OR LOWER(l.seller_name) LIKE ? ESCAPE '\\')`);
      params.push(like, like, like);
    }
    if (dealsHot) {
      where.push('avg_p.avg_price > 0');
      where.push('l.unit_price_sob * 100 <= avg_p.avg_price * 80');
    }
    const whereSql = where.join(' AND ');

    const avgCte = dealsHot
      ? `WITH avg_p AS (
        SELECT LOWER(item_id) AS item_id, CAST(ROUND(AVG(unit_price_sob)) AS INTEGER) AS avg_price
        FROM market_sales_history
        GROUP BY LOWER(item_id)
      )`
      : '';
    const joinSql = dealsHot
      ? 'INNER JOIN avg_p ON avg_p.item_id = LOWER(l.item_id)'
      : '';

    const totalRow = db.prepare(`
      ${avgCte}
      SELECT COUNT(*) AS cnt
      FROM market_listings l
      ${joinSql}
      WHERE ${whereSql}
    `).get(...params);
    const rows = db.prepare(`
      ${avgCte}
      SELECT l.*
      FROM market_listings l
      ${joinSql}
      WHERE ${whereSql}
      ORDER BY ${orderSql}
      LIMIT ? OFFSET ?
    `).all(...params, lim, off);

    const catRows = st.countActiveByCategory.all(ts);
    const catMap = new Map(MARKET_NON_ALL_CATEGORIES.map((c) => [c, 0]));
    for (const row of catRows) {
      const cat = String(row.category || '').toLowerCase();
      const cnt = Number(row.cnt || 0);
      if (catMap.has(cat)) catMap.set(cat, catMap.get(cat) + cnt);
      else catMap.set('other', catMap.get('other') + cnt);
    }
    let totalActive = 0;
    for (const cnt of catMap.values()) totalActive += cnt;
    const categoryCounts = [
      { category: 'all', count: totalActive },
      ...MARKET_NON_ALL_CATEGORIES.map((cat) => ({ category: cat, count: catMap.get(cat) })),
    ];

    const hotDealsCount = Number(st.countHotDealsAll.get(ts)?.cnt || 0);
    const safeViewerId = String(viewerAccountId ?? '').trim();
    const featuredRow = st.selectFeaturedGlobal.get(ts, safeViewerId, safeViewerId, ts) || null;
    const featured = featuredRow ? formatListing(featuredRow) : null;
    const featuredAvgPrice = featuredRow ? Number(featuredRow.avg_price || 0) : 0;

    const uniqueItemIds = new Set();
    for (const row of rows) {
      if (row.item_id) uniqueItemIds.add(String(row.item_id).toLowerCase());
    }
    if (featuredRow?.item_id) uniqueItemIds.add(String(featuredRow.item_id).toLowerCase());
    const itemAvgPrices = loadItemAvgPrices([...uniqueItemIds]);

    const total = Number(totalRow?.cnt || 0);
    const hasMore = off + rows.length < total;

    return {
      status: 200,
      body: {
        ok: true,
        listings: rows.map(formatListing),
        total,
        activeCount: totalActive,
        totalActive,
        hasMore,
        categoryCounts,
        itemAvgPrices,
        hotDealsCount,
        featured,
        featuredAvgPrice,
      },
    };
  }

  function getMyMarket(accountId) {
    const id = String(accountId ?? '').trim();
    if (!id) {
      return { status: 400, body: { ok: false, code: 'invalid_account', error: 'Conta inválida.' } };
    }
    const ts = resolveNowMs(now);
    expireStaleListings(ts);

    const listings = st.listMyListings.all(id).map(formatListing);
    const mailbox = st.listMyMailbox.all(id).map(formatMailbox);
    const recentSales = st.listMyRecentSales.all(id, id).map(formatSale);
    const pendingClaimCount = Number(st.countPendingMailbox.get(id)?.cnt || 0);
    const merchantProgress = formatMerchantProgress(st.getMerchantProgress.get(id), ts);

    return {
      status: 200,
      body: {
        ok: true,
        listings,
        mailbox,
        recentSales,
        pendingClaimCount,
        merchantProgress,
      },
    };
  }

  function getItemStats(itemId) {
    const rawId = String(itemId ?? '').trim();
    if (!ITEM_ID_RE.test(rawId)) {
      return { status: 400, body: { ok: false, code: 'invalid_item_id', error: 'Identificador de item inválido.' } };
    }
    const ts = resolveNowMs(now);
    expireStaleListings(ts);

    const normalizedId = rawId.toLowerCase();
    const stats = st.itemSalesStats.get(normalizedId);
    const lowestRow = st.itemActiveLowest.get(normalizedId, ts);
    const recentSales = st.itemRecentSales.all(normalizedId).map(formatSale);
    const count = Number(stats?.cnt || 0);

    return {
      status: 200,
      body: {
        ok: true,
        itemId: normalizedId,
        avgPrice: count > 0 ? Number(stats.avg_price || 0) : 0,
        minPrice: count > 0 ? Number(stats.min_price || 0) : 0,
        maxPrice: count > 0 ? Number(stats.max_price || 0) : 0,
        activeLowest: lowestRow?.min_price === null || lowestRow?.min_price === undefined ? 0 : Number(lowestRow.min_price),
        recentSalesCount: count,
        recentSales,
      },
    };
  }

  function createListing(account, payload = {}) {
    const accountId = String(account?.id ?? '').trim();
    if (!accountId) {
      return { status: 401, body: { ok: false, code: 'invalid_session', error: 'Sessão inválida.' } };
    }
    if (!payload || typeof payload !== 'object' || Array.isArray(payload)) {
      return { status: 400, body: { ok: false, code: 'invalid_payload', error: 'Dados do anúncio inválidos.' } };
    }

    const itemCheck = validateTradableItem(payload.itemId, 'list');
    if (!itemCheck.ok) return itemCheck.response;
    const itemId = itemCheck.itemId;

    const quantity = parseStrictInt(payload.quantity);
    if (quantity === null || quantity < 1 || quantity > MAX_QUANTITY) {
      return {
        status: 400,
        body: { ok: false, code: 'invalid_quantity', error: `Quantidade deve ser um número inteiro entre 1 e ${MAX_QUANTITY}.` },
      };
    }

    const unitPriceSob = parseStrictInt(payload.unitPriceSob);
    if (unitPriceSob === null || unitPriceSob < 1 || unitPriceSob > MAX_UNIT_PRICE_SOB) {
      return {
        status: 400,
        body: { ok: false, code: 'invalid_price', error: `Preço unitário deve ser um inteiro entre 1 e ${MAX_UNIT_PRICE_SOB} SOB.` },
      };
    }

    const totalPriceSob = quantity * unitPriceSob;
    if (!Number.isSafeInteger(totalPriceSob) || totalPriceSob <= 0 || totalPriceSob > MAX_INT32) {
      return {
        status: 400,
        body: { ok: false, code: 'invalid_price', error: 'Valor total do anúncio excede o limite permitido.' },
      };
    }

    const quality = payload.quality === undefined || payload.quality === null ? 0 : parseStrictInt(payload.quality);
    if (quality === null || quality < 0 || quality > MAX_QUALITY) {
      return {
        status: 400,
        body: { ok: false, code: 'invalid_quality', error: `Qualidade deve ser um inteiro entre 0 e ${MAX_QUALITY}.` },
      };
    }

    const category = String(payload.category ?? 'other').trim().toLowerCase() || 'other';
    if (category === 'all' || !MARKET_CATEGORIES.has(category)) {
      return {
        status: 400,
        body: { ok: false, code: 'invalid_category', error: 'Categoria de item inválida.' },
      };
    }

    const rarityRes = validateOptionalBoundedInt(payload.rarityTier, 0, MAX_RARITY_TIER);
    if (!rarityRes.ok) {
      return {
        status: 400,
        body: { ok: false, code: 'invalid_payload', error: `rarityTier deve ser um inteiro entre 0 e ${MAX_RARITY_TIER}.` },
      };
    }

    const levelRes = validateOptionalBoundedInt(payload.requiredLevel, 0, MAX_REQUIRED_LEVEL);
    if (!levelRes.ok) {
      return {
        status: 400,
        body: { ok: false, code: 'invalid_payload', error: `requiredLevel deve ser um inteiro entre 0 e ${MAX_REQUIRED_LEVEL}.` },
      };
    }

    const itemName = sanitizeText(payload.itemName, 80) || itemId;
    const equipSlot = normalizeEquipSlot(payload.equipSlot);
    const rarityTier = rarityRes.value;
    const requiredLevel = levelRes.value;
    const metaJson = sanitizeMetaJson(payload.metaJson);
    const sellerName = resolveAccountName(account, payload.sellerName);
    const ts = resolveNowMs(now);

    return runTx(() => {
      expireStaleListings(ts);
      const activeCount = Number(st.countActiveBySeller.get(accountId, ts)?.cnt || 0);
      if (activeCount >= MARKET_MAX_ACTIVE_LISTINGS_PER_ACCOUNT) {
        return {
          status: 409,
          body: {
            ok: false,
            code: 'listing_limit_reached',
            error: `Limite de ${MARKET_MAX_ACTIVE_LISTINGS_PER_ACCOUNT} anúncios ativos atingido.`,
          },
        };
      }

      const id = newId('mkt');
      const expiresAt = ts + MARKET_DEFAULT_EXPIRY_MS;
      st.insertListing.run(
        id,
        accountId,
        sellerName,
        itemId,
        itemName,
        category,
        quality,
        quantity,
        quantity,
        unitPriceSob,
        expiresAt,
        ts,
        ts,
        equipSlot,
        rarityTier,
        requiredLevel,
        metaJson,
      );
      recordMerchantListing(accountId, id, category, ts);
      const wishRows = st.findWishlistMatches.all(itemId, unitPriceSob, accountId);
      for (const w of wishRows) {
        emitNotification(
          w.account_id,
          'wishlist_match',
          {
            listingId: id,
            itemId,
            itemName,
            unitPriceSob,
            quantity,
            sellerName,
            targetMaxPriceSob: Number(w.target_max_price_sob || 0),
          },
          ts,
        );
      }
      const created = st.findListingById.get(id);
      return {
        status: 201,
        body: { ok: true, listing: formatListing(created) },
      };
    });
  }

  function buyListing(account, listingId, { quantity = 1, deliverToMailboxOnly = false, buyerName = '' } = {}) {
    const buyerAccountId = String(account?.id ?? '').trim();
    if (!buyerAccountId) {
      return { status: 401, body: { ok: false, code: 'invalid_session', error: 'Sessão inválida.' } };
    }
    const id = String(listingId ?? '').trim();
    if (!id) {
      return { status: 404, body: { ok: false, code: 'listing_not_found', error: 'Anúncio não encontrado.' } };
    }
    const qty = parseStrictInt(quantity);
    if (qty === null || qty < 1 || qty > MAX_QUANTITY) {
      return { status: 400, body: { ok: false, code: 'insufficient_quantity', error: 'Quantidade solicitada inválida.' } };
    }

    const safeBuyerName = resolveAccountName(account, buyerName);
    const toMailbox = deliverToMailboxOnly === true;
    const ts = resolveNowMs(now);

    return runTx(() => {
      expireStaleListings(ts);
      const listing = st.findListingById.get(id);
      if (!listing) {
        return { status: 404, body: { ok: false, code: 'listing_not_found', error: 'Anúncio não encontrado.' } };
      }
      if (listing.status !== 'active' || Number(listing.expires_at) <= ts || Number(listing.remaining_qty) <= 0) {
        return { status: 409, body: { ok: false, code: 'listing_not_active', error: 'Este anúncio não está mais disponível.' } };
      }
      if (listing.seller_account_id === buyerAccountId) {
        return { status: 400, body: { ok: false, code: 'cannot_buy_own_listing', error: 'Você não pode comprar o próprio anúncio.' } };
      }
      if (qty > Number(listing.remaining_qty)) {
        return {
          status: 400,
          body: {
            ok: false,
            code: 'insufficient_quantity',
            remainingQty: Number(listing.remaining_qty),
            error: `Quantidade disponível insuficiente (restam ${listing.remaining_qty}).`,
          },
        };
      }

      const upd = st.decrementListing.run(qty, qty, ts, listing.id, ts, qty);
      if (upd.changes !== 1) {
        return { status: 409, body: { ok: false, code: 'listing_not_active', error: 'Este anúncio já foi vendido ou alterado.' } };
      }

      // Compute historical average BEFORE inserting this sale so the purchase does not bias its own deal check.
      const prevAvgPrice = Number(st.itemAvgSalePrice.get(listing.item_id)?.avg_price || 0);
      const unitPriceSob = Number(listing.unit_price_sob);
      const isGoodDeal = prevAvgPrice > 0 && unitPriceSob * 100 <= prevAvgPrice * 95;

      const totalSob = qty * unitPriceSob;
      const feeSob = computeMarketFee(totalSob);
      const netSob = Math.max(0, totalSob - feeSob);

      const saleId = newId('mks');
      st.insertSale.run(
        saleId,
        listing.id,
        listing.item_id,
        listing.item_name,
        listing.category,
        listing.quality,
        qty,
        listing.unit_price_sob,
        totalSob,
        feeSob,
        listing.seller_account_id,
        listing.seller_name,
        buyerAccountId,
        safeBuyerName,
        ts,
        listing.equip_slot || '',
        Number(listing.rarity_tier || 0),
        Number(listing.required_level || 0),
        listing.meta_json || '{}',
      );

      recordMerchantPurchase(buyerAccountId, saleId, listing.category, totalSob, isGoodDeal, ts);

      if (listing.seller_account_id !== NPC_MARKET_SELLER_ID) {
        recordMerchantSale(listing.seller_account_id, saleId, listing.category, totalSob, ts);
        const proceedsNote = feeSob > 0
          ? `Venda concluída (taxa de 5%: ${feeSob} SOB descontados).`
          : 'Venda concluída (isento de taxa).';
        st.insertMailbox.run(
          newId('mkm'),
          listing.seller_account_id,
          'proceeds',
          listing.id,
          listing.item_id,
          listing.item_name,
          listing.category,
          listing.quality,
          qty,
          netSob,
          proceedsNote,
          ts,
          listing.equip_slot || '',
          Number(listing.rarity_tier || 0),
          Number(listing.required_level || 0),
          listing.meta_json || '{}',
        );
        emitNotification(
          listing.seller_account_id,
          'listing_sold',
          {
            listingId: listing.id,
            saleId,
            itemId: listing.item_id,
            itemName: listing.item_name,
            quantity: qty,
            unitPriceSob,
            totalSob,
            feeSob,
            netSob,
            buyerName: safeBuyerName,
          },
          ts,
        );
      }

      if (toMailbox) {
        st.insertMailbox.run(
          newId('mkm'),
          buyerAccountId,
          'purchase_overflow',
          listing.id,
          listing.item_id,
          listing.item_name,
          listing.category,
          listing.quality,
          qty,
          0,
          'Compra enviada ao Correio do Mercado.',
          ts,
          listing.equip_slot || '',
          Number(listing.rarity_tier || 0),
          Number(listing.required_level || 0),
          listing.meta_json || '{}',
        );
      }

      const updatedListing = st.findListingById.get(listing.id);
      const saleRow = st.findSaleById.get(saleId);
      return {
        status: 200,
        body: {
          ok: true,
          sale: formatSale(saleRow),
          listing: formatListing(updatedListing),
          totalSob,
          feeSob,
          deliveredToMailbox: toMailbox,
        },
      };
    });
  }

  function cancelListing(account, listingId) {
    const accountId = String(account?.id ?? '').trim();
    if (!accountId) {
      return { status: 401, body: { ok: false, code: 'invalid_session', error: 'Sessão inválida.' } };
    }
    const id = String(listingId ?? '').trim();
    if (!id) {
      return { status: 404, body: { ok: false, code: 'listing_not_found', error: 'Anúncio não encontrado.' } };
    }
    const ts = resolveNowMs(now);

    const tx = db.transaction(() => {
      expireStaleListings(ts);
      const listing = st.findListingById.get(id);
      if (!listing) {
        return { status: 404, body: { ok: false, code: 'listing_not_found', error: 'Anúncio não encontrado.' } };
      }
      if (listing.seller_account_id !== accountId) {
        return { status: 403, body: { ok: false, code: 'not_owner', error: 'Você só pode cancelar seus próprios anúncios.' } };
      }
      if (listing.status !== 'active') {
        return { status: 409, body: { ok: false, code: 'listing_not_active', error: 'Este anúncio não está mais ativo.' } };
      }

      const upd = st.cancelListing.run(ts, listing.id);
      if (upd.changes !== 1) {
        return { status: 409, body: { ok: false, code: 'listing_not_active', error: 'Este anúncio não está mais ativo.' } };
      }

      let mailRow = null;
      if (Number(listing.remaining_qty || 0) > 0) {
        const mailId = newId('mkm');
        st.insertMailbox.run(
          mailId,
          accountId,
          'item_return',
          listing.id,
          listing.item_id,
          listing.item_name,
          listing.category,
          listing.quality,
          listing.remaining_qty,
          0,
          'Anúncio cancelado — item devolvido.',
          ts,
          listing.equip_slot || '',
          Number(listing.rarity_tier || 0),
          Number(listing.required_level || 0),
          listing.meta_json || '{}',
        );
        mailRow = st.findMailboxById.get(mailId);
      }

      const updatedListing = st.findListingById.get(listing.id);
      return {
        status: 200,
        body: {
          ok: true,
          listing: formatListing(updatedListing),
          mail: mailRow ? formatMailbox(mailRow) : null,
        },
      };
    });

    return tx();
  }

  function claimMailboxItem(account, mailId) {
    const accountId = String(account?.id ?? '').trim();
    if (!accountId) {
      return { status: 401, body: { ok: false, code: 'invalid_session', error: 'Sessão inválida.' } };
    }
    const id = String(mailId ?? '').trim();
    if (!id) {
      return { status: 404, body: { ok: false, code: 'mail_not_found', error: 'Correspondência não encontrada.' } };
    }
    const ts = resolveNowMs(now);

    const tx = db.transaction(() => {
      const mail = st.findMailboxById.get(id);
      if (!mail) {
        return { status: 404, body: { ok: false, code: 'mail_not_found', error: 'Correspondência não encontrada.' } };
      }
      if (mail.account_id !== accountId) {
        return { status: 403, body: { ok: false, code: 'not_owner', error: 'Esta correspondência pertence a outra conta.' } };
      }
      if (mail.claimed_at !== null && mail.claimed_at !== undefined) {
        return { status: 409, body: { ok: false, code: 'already_claimed', error: 'Este item ou saldo já foi resgatado.' } };
      }

      const upd = st.claimMailboxOne.run(ts, mail.id, accountId);
      if (upd.changes !== 1) {
        return { status: 409, body: { ok: false, code: 'already_claimed', error: 'Este item ou saldo já foi resgatado.' } };
      }

      const updated = st.findMailboxById.get(mail.id);
      return { status: 200, body: { ok: true, claim: formatMailbox(updated) } };
    });

    return tx();
  }

  function claimAllMailbox(account) {
    const accountId = String(account?.id ?? '').trim();
    if (!accountId) {
      return { status: 401, body: { ok: false, code: 'invalid_session', error: 'Sessão inválida.' } };
    }
    const ts = resolveNowMs(now);

    const tx = db.transaction(() => {
      const pending = st.listUnclaimedMailbox.all(accountId);
      if (pending.length === 0) {
        return { status: 200, body: { ok: true, claims: [] } };
      }
      st.claimMailboxAll.run(ts, accountId);
      const claims = pending.map((row) => formatMailbox({ ...row, claimed_at: ts }));
      return { status: 200, body: { ok: true, claims } };
    });

    return tx();
  }

  function claimDailyMission(account, missionId) {
    const accountId = String(account?.id ?? '').trim();
    if (!accountId) {
      return { status: 401, body: { ok: false, code: 'invalid_session', error: 'Sessão inválida.' } };
    }
    const id = String(missionId ?? '').trim();
    const ts = resolveNowMs(now);
    const dayKey = getUtcDayKey(ts);

    const tx = db.transaction(() => {
      const state = loadMerchantState(st.getMerchantProgress.get(accountId), ts);
      const mission = state.missions.find((m) => m.id === id);
      const def = MERCHANT_MISSION_BY_ID.get(id);
      if (!mission || !def) {
        return { status: 400, body: { ok: false, code: 'invalid_mission', error: 'Missão diária inválida para hoje.' } };
      }
      if (mission.progress < def.target) {
        return { status: 400, body: { ok: false, code: 'mission_not_completed', error: 'Esta missão ainda não foi concluída.' } };
      }

      if (mission.claimed) {
        return { status: 409, body: { ok: false, code: 'already_claimed', error: 'Recompensa desta missão já foi resgatada.' } };
      }

      const eventId = `${dayKey}:${def.id}`;
      const ev = st.insertCountedMerchantEvent.run(accountId, 'mission_claim', eventId, ts);
      if (ev.changes !== 1) {
        return { status: 409, body: { ok: false, code: 'already_claimed', error: 'Recompensa desta missão já foi resgatada.' } };
      }

      mission.claimed = true;
      state.bonusMissionXp = Math.min(MAX_INT32, state.bonusMissionXp + Math.max(0, def.rewardXp));
      if (def.badgeId && !state.unlockedBadges.includes(def.badgeId)) {
        state.unlockedBadges.push(def.badgeId);
      }
      saveMerchantState(accountId, state, ts);
      const updated = st.getMerchantProgress.get(accountId);
      return {
        status: 200,
        body: {
          ok: true,
          missionId: def.id,
          rewardXp: def.rewardXp,
          merchantProgress: formatMerchantProgress(updated, ts),
        },
      };
    });

    return tx();
  }

  function expireStaleAuctions(tsInput) {
    const ts = tsInput === undefined ? resolveNowMs(now) : Math.floor(Number(tsInput));
    const expired = st.findExpiredAuctionsBatch.all(ts, MAX_EXPIRE_BATCH);
    if (expired.length === 0) return 0;
    return runTx(() => {
      let count = 0;
      for (const row of expired) {
        const bidCount = Number(row.bid_count || 0);
        const currentBidSob = Number(row.current_bid_sob || 0);
        const winnerId = String(row.current_bidder_account_id || '').trim();
        const qty = Math.max(1, Number(row.quantity || 1));

        if (bidCount > 0 && winnerId && currentBidSob > 0) {
          const info = st.settleExpiredAuction.run(ts, row.id);
          if (info.changes !== 1) continue;
          count++;
          const grossSob = currentBidSob;
          const feeSob = computeMarketFee(grossSob);
          const sellerNetSob = Math.max(0, grossSob - feeSob);
          const unitPriceSob = Math.max(1, Math.round(grossSob / qty));
          const saleId = newId('mks');

          st.insertMailbox.run(
            newId('mkm'),
            winnerId,
            'purchase_overflow',
            row.id,
            row.item_id,
            row.item_name,
            row.category,
            0,
            qty,
            0,
            'Leilão vencido — item entregue no Correio do Mercado.',
            ts,
            row.equip_slot || '',
            Number(row.rarity_tier || 0),
            Number(row.required_level || 0),
            row.meta_json || '{}',
          );

          if (row.seller_account_id !== NPC_MARKET_SELLER_ID) {
            const proceedsNote = feeSob > 0
              ? `Leilão concluído (taxa de 5%: ${feeSob} SOB descontados).`
              : 'Leilão concluído (isento de taxa).';
            st.insertMailbox.run(
              newId('mkm'),
              row.seller_account_id,
              'proceeds',
              row.id,
              row.item_id,
              row.item_name,
              row.category,
              0,
              qty,
              sellerNetSob,
              proceedsNote,
              ts,
              row.equip_slot || '',
              Number(row.rarity_tier || 0),
              Number(row.required_level || 0),
              row.meta_json || '{}',
            );
          }

          st.insertSale.run(
            saleId,
            row.id,
            row.item_id,
            row.item_name,
            row.category,
            0,
            qty,
            unitPriceSob,
            grossSob,
            feeSob,
            row.seller_account_id,
            row.seller_name,
            winnerId,
            row.current_bidder_name || 'Explorador',
            ts,
            row.equip_slot || '',
            Number(row.rarity_tier || 0),
            Number(row.required_level || 0),
            row.meta_json || '{}',
          );

          recordMerchantPurchase(winnerId, saleId, row.category, grossSob, false, ts);
          if (row.seller_account_id !== NPC_MARKET_SELLER_ID) {
            recordMerchantSale(row.seller_account_id, saleId, row.category, grossSob, ts);
            emitNotification(
              row.seller_account_id,
              'listing_sold',
              {
                auctionId: row.id,
                saleId,
                itemId: row.item_id,
                itemName: row.item_name,
                quantity: qty,
                totalSob: grossSob,
                feeSob,
                netSob: sellerNetSob,
                buyerName: row.current_bidder_name || 'Explorador',
                via: 'auction_expiry',
              },
              ts,
            );
          }
          emitNotification(
            winnerId,
            'auction_won',
            {
              auctionId: row.id,
              itemId: row.item_id,
              itemName: row.item_name,
              quantity: qty,
              amountSob: grossSob,
              via: 'auction_expiry',
            },
            ts,
          );
        } else {
          const info = st.markAuctionExpired.run(ts, row.id);
          if (info.changes !== 1) continue;
          count++;
          if (row.seller_account_id !== NPC_MARKET_SELLER_ID && Number(row.quantity || 0) > 0) {
            st.insertMailbox.run(
              newId('mkm'),
              row.seller_account_id,
              'item_return',
              row.id,
              row.item_id,
              row.item_name,
              row.category,
              0,
              Number(row.quantity || 0),
              0,
              'Leilão expirado sem lances — item devolvido.',
              ts,
              row.equip_slot || '',
              Number(row.rarity_tier || 0),
              Number(row.required_level || 0),
              row.meta_json || '{}',
            );
          }
        }
      }
      return count;
    });
  }

  function listAuctions({
    category = 'all',
    search = '',
    status = 'active',
    limit = 50,
    offset = 0,
  } = {}) {
    const ts = resolveNowMs(now);
    expireStaleAuctions(ts);

    const rawCat = String(category ?? 'all').trim().toLowerCase() || 'all';
    if (!MARKET_CATEGORIES.has(rawCat)) {
      return {
        status: 400,
        body: { ok: false, code: 'invalid_category', error: 'Categoria de mercado inválida.' },
      };
    }

    const rawStatus = String(status ?? 'active').trim().toLowerCase() || 'active';
    if (!VALID_AUCTION_STATUSES.has(rawStatus)) {
      return {
        status: 400,
        body: { ok: false, code: 'invalid_status', error: 'Status de leilão inválido.' },
      };
    }

    const lim = Math.max(1, Math.min(100, Math.floor(Number(limit) || 50)));
    const off = Math.max(0, Math.floor(Number(offset) || 0));
    const q = sanitizeText(search, 64).toLowerCase();

    const where = [];
    const params = [];
    if (rawStatus === 'active') {
      where.push(`status = 'active'`, 'ends_at > ?');
      params.push(ts);
    } else if (rawStatus !== 'all') {
      where.push('status = ?');
      params.push(rawStatus);
    }
    if (rawCat !== 'all') {
      where.push('category = ?');
      params.push(rawCat);
    }
    if (q) {
      const like = `%${escapeLike(q)}%`;
      where.push(`(LOWER(item_name) LIKE ? ESCAPE '\\' OR LOWER(item_id) LIKE ? ESCAPE '\\' OR LOWER(seller_name) LIKE ? ESCAPE '\\')`);
      params.push(like, like, like);
    }
    const whereSql = where.length > 0 ? `WHERE ${where.join(' AND ')}` : '';
    const orderSql = rawStatus === 'active'
      ? 'ends_at ASC, created_at ASC, id ASC'
      : 'updated_at DESC, id DESC';

    const total = Number(db.prepare(`SELECT COUNT(*) AS cnt FROM market_auctions ${whereSql}`).get(...params)?.cnt || 0);
    const rows = db.prepare(`SELECT * FROM market_auctions ${whereSql} ORDER BY ${orderSql} LIMIT ? OFFSET ?`).all(...params, lim, off);
    const activeCount = Number(st.countActiveAuctionsAll.get(ts)?.cnt || 0);

    return {
      status: 200,
      body: {
        ok: true,
        auctions: rows.map(formatAuction),
        total,
        activeCount,
      },
    };
  }

  function createAuction(account, payload = {}) {
    const accountId = String(account?.id ?? '').trim();
    if (!accountId) {
      return { status: 401, body: { ok: false, code: 'invalid_session', error: 'Sessão inválida.' } };
    }
    if (!payload || typeof payload !== 'object' || Array.isArray(payload)) {
      return { status: 400, body: { ok: false, code: 'invalid_payload', error: 'Dados do leilão inválidos.' } };
    }

    const itemCheck = validateTradableItem(payload.itemId, 'list');
    if (!itemCheck.ok) return itemCheck.response;
    const itemId = itemCheck.itemId;

    const category = String(payload.category ?? 'other').trim().toLowerCase() || 'other';
    if (category === 'all' || !MARKET_CATEGORIES.has(category)) {
      return { status: 400, body: { ok: false, code: 'invalid_category', error: 'Categoria de item inválida.' } };
    }

    const quantity = parseStrictInt(payload.quantity);
    if (quantity === null || quantity < 1 || quantity > MAX_QUANTITY) {
      return {
        status: 400,
        body: { ok: false, code: 'invalid_quantity', error: `Quantidade deve ser um inteiro entre 1 e ${MAX_QUANTITY}.` },
      };
    }

    const startingBidSob = parseStrictInt(payload.startingBidSob);
    if (startingBidSob === null || startingBidSob < 1 || startingBidSob > MAX_UNIT_PRICE_SOB) {
      return {
        status: 400,
        body: { ok: false, code: 'invalid_price', error: `Lance inicial deve ser um inteiro entre 1 e ${MAX_UNIT_PRICE_SOB} SOB.` },
      };
    }

    const minIncRaw = payload.minIncrementSob;
    const minIncrementSob = minIncRaw === undefined || minIncRaw === null || minIncRaw === ''
      ? 1
      : parseStrictInt(minIncRaw);
    if (minIncrementSob === null || minIncrementSob < 1 || minIncrementSob > MAX_UNIT_PRICE_SOB) {
      return {
        status: 400,
        body: { ok: false, code: 'invalid_price', error: `Incremento mínimo deve ser um inteiro entre 1 e ${MAX_UNIT_PRICE_SOB} SOB.` },
      };
    }

    const buyoutRaw = payload.buyoutPriceSob;
    const buyoutPriceSob = buyoutRaw === undefined || buyoutRaw === null || buyoutRaw === ''
      ? 0
      : parseStrictInt(buyoutRaw);
    if (
      buyoutPriceSob === null
      || buyoutPriceSob < 0
      || buyoutPriceSob > MAX_INT32
      || (buyoutPriceSob > 0 && buyoutPriceSob < startingBidSob)
    ) {
      return {
        status: 400,
        body: { ok: false, code: 'invalid_price', error: 'Preço de compra imediata inválido.' },
      };
    }

    const durationRes = validateDurationHours(payload.durationHours, 24);
    if (!durationRes.ok) {
      return {
        status: 400,
        body: {
          ok: false,
          code: 'invalid_duration',
          error: `Duração deve ser um inteiro entre ${AUCTION_MIN_DURATION_HOURS} e ${AUCTION_MAX_DURATION_HOURS} horas.`,
        },
      };
    }

    const rarityRes = validateOptionalBoundedInt(payload.rarityTier, 0, MAX_RARITY_TIER);
    if (!rarityRes.ok) {
      return {
        status: 400,
        body: { ok: false, code: 'invalid_payload', error: `rarityTier deve ser um inteiro entre 0 e ${MAX_RARITY_TIER}.` },
      };
    }

    const levelRes = validateOptionalBoundedInt(payload.requiredLevel, 0, MAX_REQUIRED_LEVEL);
    if (!levelRes.ok) {
      return {
        status: 400,
        body: { ok: false, code: 'invalid_payload', error: `requiredLevel deve ser um inteiro entre 0 e ${MAX_REQUIRED_LEVEL}.` },
      };
    }

    const itemName = sanitizeText(payload.itemName, 80) || itemId;
    const equipSlot = normalizeEquipSlot(payload.equipSlot);
    const metaJson = sanitizeMetaJson(payload.metaJson);
    const sellerName = resolveAccountName(account, payload.sellerName);
    const ts = resolveNowMs(now);
    const endsAt = ts + durationRes.value * MS_PER_HOUR;

    return runTx(() => {
      expireStaleAuctions(ts);
      const activeCount = Number(st.countActiveAuctionsBySeller.get(accountId, ts)?.cnt || 0);
      if (activeCount >= MARKET_MAX_ACTIVE_AUCTIONS_PER_ACCOUNT) {
        return {
          status: 409,
          body: {
            ok: false,
            code: 'auction_limit_reached',
            error: `Limite de ${MARKET_MAX_ACTIVE_AUCTIONS_PER_ACCOUNT} leilões ativos atingido.`,
          },
        };
      }

      const id = newId('auc');
      st.insertAuction.run(
        id,
        accountId,
        sellerName,
        itemId,
        itemName,
        category,
        quantity,
        startingBidSob,
        minIncrementSob,
        buyoutPriceSob,
        equipSlot,
        rarityRes.value,
        levelRes.value,
        metaJson,
        endsAt,
        ts,
        ts,
      );
      const created = st.findAuctionById.get(id);
      return {
        status: 201,
        body: { ok: true, auction: formatAuction(created) },
      };
    });
  }

  function placeAuctionBid(account, auctionId, payload = {}) {
    const bidderAccountId = String(account?.id ?? '').trim();
    if (!bidderAccountId) {
      return { status: 401, body: { ok: false, code: 'invalid_session', error: 'Sessão inválida.' } };
    }
    const id = String(auctionId ?? '').trim();
    if (!id) {
      return { status: 404, body: { ok: false, code: 'auction_not_found', error: 'Leilão não encontrado.' } };
    }
    if (!payload || typeof payload !== 'object' || Array.isArray(payload)) {
      return { status: 400, body: { ok: false, code: 'invalid_payload', error: 'Dados do lance inválidos.' } };
    }
    const amountSob = parseStrictInt(payload.amountSob);
    if (amountSob === null || amountSob < 1 || amountSob > MAX_INT32) {
      return { status: 400, body: { ok: false, code: 'invalid_price', error: 'Valor do lance inválido.' } };
    }

    const bidderName = resolveAccountName(account, payload.bidderName);
    const ts = resolveNowMs(now);

    return runTx(() => {
      expireStaleAuctions(ts);
      const auction = st.findAuctionById.get(id);
      if (!auction) {
        return { status: 404, body: { ok: false, code: 'auction_not_found', error: 'Leilão não encontrado.' } };
      }
      if (auction.status !== 'active' || Number(auction.ends_at) <= ts) {
        return { status: 409, body: { ok: false, code: 'auction_ended', error: 'Este leilão já foi encerrado.' } };
      }
      if (auction.seller_account_id === bidderAccountId) {
        return { status: 400, body: { ok: false, code: 'own_auction', error: 'Você não pode dar lance no próprio leilão.' } };
      }
      if (String(auction.current_bidder_account_id || '').trim() === bidderAccountId) {
        return { status: 400, body: { ok: false, code: 'already_highest_bidder', error: 'Você já possui o maior lance neste leilão.' } };
      }

      const minNextBid = computeMinNextBid(auction);
      if (amountSob < minNextBid) {
        return {
          status: 400,
          body: {
            ok: false,
            code: 'bid_too_low',
            minNextBid,
            error: `O lance mínimo atual é ${minNextBid} SOB.`,
          },
        };
      }
      const buyoutSob = Number(auction.buyout_price_sob || 0);
      if (buyoutSob > 0 && amountSob >= buyoutSob) {
        return {
          status: 400,
          body: {
            ok: false,
            code: 'bid_exceeds_buyout',
            buyoutPriceSob: buyoutSob,
            error: `O lance não pode atingir ou superar o preço de compra imediata (${buyoutSob} SOB). Use a compra imediata.`,
          },
        };
      }

      const oldEndsAt = Number(auction.ends_at);
      const remainingMs = oldEndsAt - ts;
      const softCloseExtended = remainingMs < AUCTION_SOFT_CLOSE_WINDOW_MS;
      const newEndsAt = softCloseExtended ? oldEndsAt + AUCTION_SOFT_CLOSE_WINDOW_MS : oldEndsAt;

      const upd = st.casUpdateAuctionBid.run(
        amountSob,
        bidderAccountId,
        bidderName,
        newEndsAt,
        ts,
        auction.id,
        ts,
        Number(auction.bid_count || 0),
        Number(auction.current_bid_sob || 0),
      );
      if (upd.changes !== 1) {
        const latest = st.findAuctionById.get(auction.id);
        if (latest && latest.status === 'active' && Number(latest.ends_at) > ts) {
          const latestMin = computeMinNextBid(latest);
          return {
            status: 400,
            body: { ok: false, code: 'bid_too_low', minNextBid: latestMin, error: `Lance superado. Mínimo atual: ${latestMin} SOB.` },
          };
        }
        return { status: 409, body: { ok: false, code: 'auction_ended', error: 'Este leilão já foi encerrado.' } };
      }

      const prevBidderId = String(auction.current_bidder_account_id || '').trim();
      const prevBidSob = Number(auction.current_bid_sob || 0);
      st.markPriorBidsRefunded.run(ts, auction.id);
      st.insertAuctionBid.run(newId('mab'), auction.id, bidderAccountId, bidderName, amountSob, ts);

      let outbidRefundQueued = false;
      if (prevBidderId && prevBidSob > 0) {
        st.insertMailbox.run(
          newId('mkm'),
          prevBidderId,
          'bid_refund',
          auction.id,
          auction.item_id,
          auction.item_name,
          auction.category,
          0,
          0,
          prevBidSob,
          `Lance superado no leilão (${amountSob} SOB) — reembolso integral.`,
          ts,
          auction.equip_slot || '',
          Number(auction.rarity_tier || 0),
          Number(auction.required_level || 0),
          auction.meta_json || '{}',
        );
        outbidRefundQueued = true;
        if (prevBidderId !== bidderAccountId) {
          emitNotification(
            prevBidderId,
            'auction_outbid',
            {
              auctionId: auction.id,
              itemId: auction.item_id,
              itemName: auction.item_name,
              newBidSob: amountSob,
              refundSob: prevBidSob,
              outbidBy: bidderName,
            },
            ts,
          );
        }
      }

      const updated = st.findAuctionById.get(auction.id);
      emitNotification(
        auction.seller_account_id,
        'auction_bid',
        {
          auctionId: auction.id,
          itemId: auction.item_id,
          itemName: auction.item_name,
          amountSob,
          bidderName,
          bidCount: Number(updated.bid_count || 0),
          endsAt: Number(updated.ends_at || 0),
        },
        ts,
      );

      return {
        status: 200,
        body: {
          ok: true,
          auction: formatAuction(updated),
          minNextBid: computeMinNextBid(updated),
          outbidRefundQueued,
          softCloseExtended,
        },
      };
    });
  }

  function buyoutAuction(account, auctionId, payload = {}) {
    const buyerAccountId = String(account?.id ?? '').trim();
    if (!buyerAccountId) {
      return { status: 401, body: { ok: false, code: 'invalid_session', error: 'Sessão inválida.' } };
    }
    const id = String(auctionId ?? '').trim();
    if (!id) {
      return { status: 404, body: { ok: false, code: 'auction_not_found', error: 'Leilão não encontrado.' } };
    }
    const buyerName = resolveAccountName(account, payload?.buyerName);
    const ts = resolveNowMs(now);

    return runTx(() => {
      expireStaleAuctions(ts);
      const auction = st.findAuctionById.get(id);
      if (!auction) {
        return { status: 404, body: { ok: false, code: 'auction_not_found', error: 'Leilão não encontrado.' } };
      }
      if (auction.status !== 'active' || Number(auction.ends_at) <= ts) {
        return { status: 409, body: { ok: false, code: 'auction_ended', error: 'Este leilão já foi encerrado.' } };
      }
      const grossSob = Number(auction.buyout_price_sob || 0);
      if (grossSob <= 0) {
        return { status: 400, body: { ok: false, code: 'buyout_disabled', error: 'Este leilão não permite compra imediata.' } };
      }
      if (Number(auction.current_bid_sob || 0) >= grossSob) {
        return { status: 409, body: { ok: false, code: 'buyout_unavailable', error: 'Compra imediata indisponível porque o lance atual já atingiu ou superou o valor.' } };
      }
      if (auction.seller_account_id === buyerAccountId) {
        return { status: 400, body: { ok: false, code: 'own_auction', error: 'Você não pode comprar o próprio leilão.' } };
      }

      const upd = st.casBuyoutAuction.run(
        grossSob,
        buyerAccountId,
        buyerName,
        ts,
        auction.id,
        ts,
        Number(auction.bid_count || 0),
        Number(auction.current_bid_sob || 0),
      );
      if (upd.changes !== 1) {
        return { status: 409, body: { ok: false, code: 'auction_ended', error: 'Este leilão já foi encerrado ou alterado.' } };
      }

      const prevBidderId = String(auction.current_bidder_account_id || '').trim();
      const prevBidSob = Number(auction.current_bid_sob || 0);
      if (prevBidderId && prevBidSob > 0) {
        st.markPriorBidsRefunded.run(ts, auction.id);
        st.insertMailbox.run(
          newId('mkm'),
          prevBidderId,
          'bid_refund',
          auction.id,
          auction.item_id,
          auction.item_name,
          auction.category,
          0,
          0,
          prevBidSob,
          'Leilão encerrado por compra imediata — lance reembolsado.',
          ts,
          auction.equip_slot || '',
          Number(auction.rarity_tier || 0),
          Number(auction.required_level || 0),
          auction.meta_json || '{}',
        );
        if (prevBidderId !== buyerAccountId) {
          emitNotification(
            prevBidderId,
            'auction_outbid',
            {
              auctionId: auction.id,
              itemId: auction.item_id,
              itemName: auction.item_name,
              buyout: true,
              refundSob: prevBidSob,
              outbidBy: buyerName,
            },
            ts,
          );
        }
      }
      st.insertAuctionBid.run(newId('mab'), auction.id, buyerAccountId, buyerName, grossSob, ts);

      const qty = Math.max(1, Number(auction.quantity || 1));
      const feeSob = computeMarketFee(grossSob);
      const sellerNetSob = Math.max(0, grossSob - feeSob);
      const unitPriceSob = Math.max(1, Math.round(grossSob / qty));
      const saleId = newId('mks');

      st.insertMailbox.run(
        newId('mkm'),
        buyerAccountId,
        'purchase_overflow',
        auction.id,
        auction.item_id,
        auction.item_name,
        auction.category,
        0,
        qty,
        0,
        'Compra imediata do leilão — item entregue no Correio do Mercado.',
        ts,
        auction.equip_slot || '',
        Number(auction.rarity_tier || 0),
        Number(auction.required_level || 0),
        auction.meta_json || '{}',
      );

      if (auction.seller_account_id !== NPC_MARKET_SELLER_ID) {
        const proceedsNote = feeSob > 0
          ? `Leilão vendido por compra imediata (taxa de 5%: ${feeSob} SOB descontados).`
          : 'Leilão vendido por compra imediata (isento de taxa).';
        st.insertMailbox.run(
          newId('mkm'),
          auction.seller_account_id,
          'proceeds',
          auction.id,
          auction.item_id,
          auction.item_name,
          auction.category,
          0,
          qty,
          sellerNetSob,
          proceedsNote,
          ts,
          auction.equip_slot || '',
          Number(auction.rarity_tier || 0),
          Number(auction.required_level || 0),
          auction.meta_json || '{}',
        );
      }

      st.insertSale.run(
        saleId,
        auction.id,
        auction.item_id,
        auction.item_name,
        auction.category,
        0,
        qty,
        unitPriceSob,
        grossSob,
        feeSob,
        auction.seller_account_id,
        auction.seller_name,
        buyerAccountId,
        buyerName,
        ts,
        auction.equip_slot || '',
        Number(auction.rarity_tier || 0),
        Number(auction.required_level || 0),
        auction.meta_json || '{}',
      );

      recordMerchantPurchase(buyerAccountId, saleId, auction.category, grossSob, false, ts);
      if (auction.seller_account_id !== NPC_MARKET_SELLER_ID) {
        recordMerchantSale(auction.seller_account_id, saleId, auction.category, grossSob, ts);
        emitNotification(
          auction.seller_account_id,
          'listing_sold',
          {
            auctionId: auction.id,
            saleId,
            itemId: auction.item_id,
            itemName: auction.item_name,
            quantity: qty,
            totalSob: grossSob,
            feeSob,
            netSob: sellerNetSob,
            buyerName,
            via: 'auction_buyout',
          },
          ts,
        );
      }
      emitNotification(
        buyerAccountId,
        'auction_won',
        {
          auctionId: auction.id,
          itemId: auction.item_id,
          itemName: auction.item_name,
          quantity: qty,
          amountSob: grossSob,
          via: 'auction_buyout',
        },
        ts,
      );

      const updated = st.findAuctionById.get(auction.id);
      return {
        status: 200,
        body: {
          ok: true,
          auction: formatAuction(updated),
          feeSob,
          sellerNetSob,
        },
      };
    });
  }

  function cancelAuction(account, auctionId) {
    const accountId = String(account?.id ?? '').trim();
    if (!accountId) {
      return { status: 401, body: { ok: false, code: 'invalid_session', error: 'Sessão inválida.' } };
    }
    const id = String(auctionId ?? '').trim();
    if (!id) {
      return { status: 404, body: { ok: false, code: 'auction_not_found', error: 'Leilão não encontrado.' } };
    }
    const ts = resolveNowMs(now);

    return runTx(() => {
      expireStaleAuctions(ts);
      const auction = st.findAuctionById.get(id);
      if (!auction) {
        return { status: 404, body: { ok: false, code: 'auction_not_found', error: 'Leilão não encontrado.' } };
      }
      if (auction.seller_account_id !== accountId) {
        return { status: 403, body: { ok: false, code: 'not_owner', error: 'Você só pode cancelar seus próprios leilões.' } };
      }
      if (auction.status !== 'active' || Number(auction.ends_at) <= ts) {
        return { status: 409, body: { ok: false, code: 'auction_ended', error: 'Este leilão já foi encerrado.' } };
      }
      if (Number(auction.bid_count || 0) > 0) {
        return { status: 409, body: { ok: false, code: 'auction_has_bids', error: 'Não é possível cancelar um leilão com lances.' } };
      }

      const upd = st.casCancelAuction.run(ts, auction.id);
      if (upd.changes !== 1) {
        const latest = st.findAuctionById.get(auction.id);
        if (latest && latest.status === 'active' && Number(latest.bid_count || 0) > 0) {
          return { status: 409, body: { ok: false, code: 'auction_has_bids', error: 'Não é possível cancelar um leilão com lances.' } };
        }
        return { status: 409, body: { ok: false, code: 'auction_ended', error: 'Este leilão já foi encerrado.' } };
      }

      let mailRow = null;
      if (Number(auction.quantity || 0) > 0) {
        const mailId = newId('mkm');
        st.insertMailbox.run(
          mailId,
          accountId,
          'item_return',
          auction.id,
          auction.item_id,
          auction.item_name,
          auction.category,
          0,
          Number(auction.quantity || 0),
          0,
          'Leilão cancelado — item devolvido.',
          ts,
          auction.equip_slot || '',
          Number(auction.rarity_tier || 0),
          Number(auction.required_level || 0),
          auction.meta_json || '{}',
        );
        mailRow = st.findMailboxById.get(mailId);
      }

      const updated = st.findAuctionById.get(auction.id);
      return {
        status: 200,
        body: {
          ok: true,
          auction: formatAuction(updated),
          mail: mailRow ? formatMailbox(mailRow) : null,
        },
      };
    });
  }

  function expireStaleBuyOrders(tsInput) {
    const ts = tsInput === undefined ? resolveNowMs(now) : Math.floor(Number(tsInput));
    const expired = st.findExpiredBuyOrdersBatch.all(ts, MAX_EXPIRE_BATCH);
    if (expired.length === 0) return 0;
    return runTx(() => {
      let count = 0;
      for (const row of expired) {
        const info = st.markBuyOrderExpired.run(ts, row.id);
        if (info.changes !== 1) continue;
        count++;
        const refundSob = Number(row.remaining_qty || 0) * Number(row.unit_offer_sob || 0);
        if (refundSob > 0 && row.buyer_account_id !== NPC_MARKET_SELLER_ID) {
          st.insertMailbox.run(
            newId('mkm'),
            row.buyer_account_id,
            'order_refund',
            row.id,
            row.item_id,
            row.item_name,
            row.category,
            0,
            0,
            refundSob,
            'Ordem de compra expirada — saldo reembolsado.',
            ts,
            row.equip_slot || '',
            Number(row.rarity_tier || 0),
            Number(row.required_level || 0),
            '{}',
          );
        }
      }
      return count;
    });
  }

  function listBuyOrders({
    category = 'all',
    search = '',
    status = 'active',
    limit = 50,
    offset = 0,
  } = {}) {
    const ts = resolveNowMs(now);
    expireStaleBuyOrders(ts);

    const rawCat = String(category ?? 'all').trim().toLowerCase() || 'all';
    if (!MARKET_CATEGORIES.has(rawCat)) {
      return {
        status: 400,
        body: { ok: false, code: 'invalid_category', error: 'Categoria de mercado inválida.' },
      };
    }

    const rawStatus = String(status ?? 'active').trim().toLowerCase() || 'active';
    if (!VALID_ORDER_STATUSES.has(rawStatus)) {
      return {
        status: 400,
        body: { ok: false, code: 'invalid_status', error: 'Status de ordem de compra inválido.' },
      };
    }

    const lim = Math.max(1, Math.min(100, Math.floor(Number(limit) || 50)));
    const off = Math.max(0, Math.floor(Number(offset) || 0));
    const q = sanitizeText(search, 64).toLowerCase();

    const where = [];
    const params = [];
    if (rawStatus === 'active') {
      where.push(`status = 'active'`, 'expires_at > ?', 'remaining_qty > 0');
      params.push(ts);
    } else if (rawStatus !== 'all') {
      where.push('status = ?');
      params.push(rawStatus);
    }
    if (rawCat !== 'all') {
      where.push('category = ?');
      params.push(rawCat);
    }
    if (q) {
      const like = `%${escapeLike(q)}%`;
      where.push(`(LOWER(item_name) LIKE ? ESCAPE '\\' OR LOWER(item_id) LIKE ? ESCAPE '\\' OR LOWER(buyer_name) LIKE ? ESCAPE '\\')`);
      params.push(like, like, like);
    }
    const whereSql = where.length > 0 ? `WHERE ${where.join(' AND ')}` : '';
    const orderSql = rawStatus === 'active'
      ? 'unit_offer_sob DESC, created_at ASC, id ASC'
      : 'updated_at DESC, id DESC';

    const total = Number(db.prepare(`SELECT COUNT(*) AS cnt FROM market_buy_orders ${whereSql}`).get(...params)?.cnt || 0);
    const rows = db.prepare(`SELECT * FROM market_buy_orders ${whereSql} ORDER BY ${orderSql} LIMIT ? OFFSET ?`).all(...params, lim, off);
    const activeCount = Number(st.countActiveBuyOrdersAll.get(ts)?.cnt || 0);

    return {
      status: 200,
      body: {
        ok: true,
        orders: rows.map(formatBuyOrder),
        total,
        activeCount,
      },
    };
  }

  function createBuyOrder(account, payload = {}) {
    const accountId = String(account?.id ?? '').trim();
    if (!accountId) {
      return { status: 401, body: { ok: false, code: 'invalid_session', error: 'Sessão inválida.' } };
    }
    if (!payload || typeof payload !== 'object' || Array.isArray(payload)) {
      return { status: 400, body: { ok: false, code: 'invalid_payload', error: 'Dados da ordem inválidos.' } };
    }

    const itemCheck = validateTradableItem(payload.itemId, 'list');
    if (!itemCheck.ok) return itemCheck.response;
    const itemId = itemCheck.itemId;

    const category = String(payload.category ?? 'other').trim().toLowerCase() || 'other';
    if (category === 'all' || !MARKET_CATEGORIES.has(category)) {
      return { status: 400, body: { ok: false, code: 'invalid_category', error: 'Categoria de item inválida.' } };
    }

    const quantity = parseStrictInt(payload.quantity);
    if (quantity === null || quantity < 1 || quantity > MAX_QUANTITY) {
      return {
        status: 400,
        body: { ok: false, code: 'invalid_quantity', error: `Quantidade deve ser um inteiro entre 1 e ${MAX_QUANTITY}.` },
      };
    }

    const unitOfferSob = parseStrictInt(payload.unitOfferSob);
    if (unitOfferSob === null || unitOfferSob < 1 || unitOfferSob > MAX_UNIT_PRICE_SOB) {
      return {
        status: 400,
        body: { ok: false, code: 'invalid_price', error: `Oferta unitária deve ser um inteiro entre 1 e ${MAX_UNIT_PRICE_SOB} SOB.` },
      };
    }

    const escrowSob = quantity * unitOfferSob;
    if (!Number.isSafeInteger(escrowSob) || escrowSob <= 0 || escrowSob > MAX_INT32) {
      return {
        status: 400,
        body: { ok: false, code: 'invalid_price', error: 'Valor total reservado excede o limite permitido.' },
      };
    }

    const durationRes = validateDurationHours(payload.durationHours, 168);
    if (!durationRes.ok) {
      return {
        status: 400,
        body: {
          ok: false,
          code: 'invalid_duration',
          error: `Duração deve ser um inteiro entre ${AUCTION_MIN_DURATION_HOURS} e ${AUCTION_MAX_DURATION_HOURS} horas.`,
        },
      };
    }

    const rarityRes = validateOptionalBoundedInt(payload.rarityTier, 0, MAX_RARITY_TIER);
    if (!rarityRes.ok) {
      return {
        status: 400,
        body: { ok: false, code: 'invalid_payload', error: `rarityTier deve ser um inteiro entre 0 e ${MAX_RARITY_TIER}.` },
      };
    }

    const levelRes = validateOptionalBoundedInt(payload.requiredLevel, 0, MAX_REQUIRED_LEVEL);
    if (!levelRes.ok) {
      return {
        status: 400,
        body: { ok: false, code: 'invalid_payload', error: `requiredLevel deve ser um inteiro entre 0 e ${MAX_REQUIRED_LEVEL}.` },
      };
    }

    const itemName = sanitizeText(payload.itemName, 80) || itemId;
    const equipSlot = normalizeEquipSlot(payload.equipSlot);
    const buyerName = resolveAccountName(account, payload.buyerName);
    const ts = resolveNowMs(now);
    const expiresAt = ts + durationRes.value * MS_PER_HOUR;

    return runTx(() => {
      expireStaleBuyOrders(ts);
      const activeCount = Number(st.countActiveBuyOrdersByBuyer.get(accountId, ts)?.cnt || 0);
      if (activeCount >= MARKET_MAX_ACTIVE_BUY_ORDERS_PER_ACCOUNT) {
        return {
          status: 409,
          body: {
            ok: false,
            code: 'order_limit_reached',
            error: `Limite de ${MARKET_MAX_ACTIVE_BUY_ORDERS_PER_ACCOUNT} ordens de compra ativas atingido.`,
          },
        };
      }

      const id = newId('mbo');
      st.insertBuyOrder.run(
        id,
        accountId,
        buyerName,
        itemId,
        itemName,
        category,
        quantity,
        quantity,
        unitOfferSob,
        equipSlot,
        rarityRes.value,
        levelRes.value,
        expiresAt,
        ts,
        ts,
      );
      const created = st.findBuyOrderById.get(id);
      return {
        status: 201,
        body: { ok: true, order: formatBuyOrder(created), escrowSob },
      };
    });
  }

  function fulfillBuyOrder(account, orderId, payload = {}) {
    const sellerAccountId = String(account?.id ?? '').trim();
    if (!sellerAccountId) {
      return { status: 401, body: { ok: false, code: 'invalid_session', error: 'Sessão inválida.' } };
    }
    const id = String(orderId ?? '').trim();
    if (!id) {
      return { status: 404, body: { ok: false, code: 'order_not_found', error: 'Ordem de compra não encontrada.' } };
    }
    if (payload !== null && payload !== undefined && (typeof payload !== 'object' || Array.isArray(payload))) {
      return { status: 400, body: { ok: false, code: 'invalid_payload', error: 'Dados inválidos.' } };
    }
    const qtyRaw = payload?.quantity === undefined || payload?.quantity === null ? 1 : payload.quantity;
    const qty = parseStrictInt(qtyRaw);
    if (qty === null || qty < 1 || qty > MAX_QUANTITY) {
      return { status: 400, body: { ok: false, code: 'invalid_quantity', error: 'Quantidade informada inválida.' } };
    }

    const sellerName = resolveAccountName(account, payload?.sellerName);
    const ts = resolveNowMs(now);

    return runTx(() => {
      expireStaleBuyOrders(ts);
      const order = st.findBuyOrderById.get(id);
      if (!order) {
        return { status: 404, body: { ok: false, code: 'order_not_found', error: 'Ordem de compra não encontrada.' } };
      }
      if (order.status !== 'active' || Number(order.expires_at) <= ts || Number(order.remaining_qty) <= 0) {
        return { status: 409, body: { ok: false, code: 'order_closed', error: 'Esta ordem de compra não está mais ativa.' } };
      }
      if (order.buyer_account_id === sellerAccountId) {
        return { status: 400, body: { ok: false, code: 'own_order', error: 'Você não pode atender a própria ordem de compra.' } };
      }

      const itemCheck = validateTradableItem(order.item_id, 'list');
      if (!itemCheck.ok) return itemCheck.response;

      if (qty > Number(order.remaining_qty)) {
        return {
          status: 400,
          body: {
            ok: false,
            code: 'insufficient_quantity',
            remainingQty: Number(order.remaining_qty),
            error: `Quantidade excede o restante da ordem (${order.remaining_qty}).`,
          },
        };
      }

      const upd = st.casDecrementBuyOrder.run(qty, qty, ts, order.id, ts, qty);
      if (upd.changes !== 1) {
        return { status: 409, body: { ok: false, code: 'order_closed', error: 'Esta ordem de compra foi alterada ou encerrada.' } };
      }

      const grossSob = qty * Number(order.unit_offer_sob);
      const feeSob = computeMarketFee(grossSob);
      const netSob = Math.max(0, grossSob - feeSob);
      const saleId = newId('mks');

      const proceedsNote = feeSob > 0
        ? `Ordem de compra atendida (taxa de 5%: ${feeSob} SOB descontados).`
        : 'Ordem de compra atendida (isento de taxa).';
      st.insertMailbox.run(
        newId('mkm'),
        sellerAccountId,
        'proceeds',
        order.id,
        order.item_id,
        order.item_name,
        order.category,
        0,
        qty,
        netSob,
        proceedsNote,
        ts,
        order.equip_slot || '',
        Number(order.rarity_tier || 0),
        Number(order.required_level || 0),
        '{}',
      );

      st.insertMailbox.run(
        newId('mkm'),
        order.buyer_account_id,
        'purchase_overflow',
        order.id,
        order.item_id,
        order.item_name,
        order.category,
        0,
        qty,
        0,
        'Ordem de compra atendida — item entregue no Correio do Mercado.',
        ts,
        order.equip_slot || '',
        Number(order.rarity_tier || 0),
        Number(order.required_level || 0),
        '{}',
      );

      st.insertSale.run(
        saleId,
        order.id,
        order.item_id,
        order.item_name,
        order.category,
        0,
        qty,
        Number(order.unit_offer_sob),
        grossSob,
        feeSob,
        sellerAccountId,
        sellerName,
        order.buyer_account_id,
        order.buyer_name,
        ts,
        order.equip_slot || '',
        Number(order.rarity_tier || 0),
        Number(order.required_level || 0),
        '{}',
      );

      recordMerchantPurchase(order.buyer_account_id, saleId, order.category, grossSob, false, ts);
      recordMerchantSale(sellerAccountId, saleId, order.category, grossSob, ts);

      const updated = st.findBuyOrderById.get(order.id);
      emitNotification(
        order.buyer_account_id,
        'order_filled',
        {
          orderId: order.id,
          saleId,
          itemId: order.item_id,
          itemName: order.item_name,
          filledQty: qty,
          remainingQty: Number(updated.remaining_qty || 0),
          grossSob,
          sellerName,
        },
        ts,
      );
      emitNotification(
        sellerAccountId,
        'listing_sold',
        {
          orderId: order.id,
          saleId,
          itemId: order.item_id,
          itemName: order.item_name,
          quantity: qty,
          totalSob: grossSob,
          feeSob,
          netSob,
          buyerName: order.buyer_name,
          via: 'buy_order',
        },
        ts,
      );

      return {
        status: 200,
        body: {
          ok: true,
          order: formatBuyOrder(updated),
          filledQty: qty,
          grossSob,
          feeSob,
          netSob,
        },
      };
    });
  }

  function cancelBuyOrder(account, orderId) {
    const accountId = String(account?.id ?? '').trim();
    if (!accountId) {
      return { status: 401, body: { ok: false, code: 'invalid_session', error: 'Sessão inválida.' } };
    }
    const id = String(orderId ?? '').trim();
    if (!id) {
      return { status: 404, body: { ok: false, code: 'order_not_found', error: 'Ordem de compra não encontrada.' } };
    }
    const ts = resolveNowMs(now);

    return runTx(() => {
      expireStaleBuyOrders(ts);
      const order = st.findBuyOrderById.get(id);
      if (!order) {
        return { status: 404, body: { ok: false, code: 'order_not_found', error: 'Ordem de compra não encontrada.' } };
      }
      if (order.buyer_account_id !== accountId) {
        return { status: 403, body: { ok: false, code: 'not_owner', error: 'Você só pode cancelar suas próprias ordens de compra.' } };
      }
      if (order.status !== 'active') {
        return { status: 409, body: { ok: false, code: 'order_closed', error: 'Esta ordem de compra não está mais ativa.' } };
      }

      const upd = st.casCancelBuyOrder.run(ts, order.id);
      if (upd.changes !== 1) {
        return { status: 409, body: { ok: false, code: 'order_closed', error: 'Esta ordem de compra não está mais ativa.' } };
      }

      const refundSob = Number(order.remaining_qty || 0) * Number(order.unit_offer_sob || 0);
      if (refundSob > 0) {
        st.insertMailbox.run(
          newId('mkm'),
          accountId,
          'order_refund',
          order.id,
          order.item_id,
          order.item_name,
          order.category,
          0,
          0,
          refundSob,
          'Ordem de compra cancelada — saldo reembolsado.',
          ts,
          order.equip_slot || '',
          Number(order.rarity_tier || 0),
          Number(order.required_level || 0),
          '{}',
        );
      }

      const updated = st.findBuyOrderById.get(order.id);
      return {
        status: 200,
        body: { ok: true, order: formatBuyOrder(updated), refundSob },
      };
    });
  }

  function getWishlist(accountId) {
    const id = String(accountId ?? '').trim();
    if (!id) {
      return { status: 401, body: { ok: false, code: 'invalid_session', error: 'Sessão inválida.' } };
    }
    const ts = resolveNowMs(now);
    expireStaleListings(ts);

    const rows = st.listWishlistByAccount.all(id);
    const items = [];
    const matches = [];
    for (const row of rows) {
      const lowest = st.itemActiveLowestAndCount.get(row.item_id, ts);
      const activeLowestPriceSob = lowest?.min_price === null || lowest?.min_price === undefined
        ? 0
        : Number(lowest.min_price);
      const activeListingCount = Number(lowest?.cnt || 0);
      const targetMaxPriceSob = Number(row.target_max_price_sob || 0);
      const hasMatch = activeLowestPriceSob > 0 && (targetMaxPriceSob === 0 || activeLowestPriceSob <= targetMaxPriceSob);
      const formatted = {
        itemId: row.item_id,
        itemName: row.item_name,
        targetMaxPriceSob,
        createdAt: Number(row.created_at || 0),
        activeLowestPriceSob,
        activeListingCount,
        hasMatch,
      };
      items.push(formatted);
      if (hasMatch) {
        matches.push({
          itemId: row.item_id,
          itemName: row.item_name,
          targetMaxPriceSob,
          activeLowestPriceSob,
          activeListingCount,
        });
      }
    }

    return { status: 200, body: { ok: true, items, matches } };
  }

  function upsertWishlist(account, payload = {}) {
    const accountId = String(account?.id ?? '').trim();
    if (!accountId) {
      return { status: 401, body: { ok: false, code: 'invalid_session', error: 'Sessão inválida.' } };
    }
    if (!payload || typeof payload !== 'object' || Array.isArray(payload)) {
      return { status: 400, body: { ok: false, code: 'invalid_payload', error: 'Dados da lista de desejos inválidos.' } };
    }
    const itemCheck = validateTradableItem(payload.itemId, 'list');
    if (!itemCheck.ok) return itemCheck.response;
    const itemId = itemCheck.itemId;
    const targetRes = validateOptionalBoundedInt(payload.targetMaxPriceSob, 0, MAX_UNIT_PRICE_SOB);
    if (!targetRes.ok) {
      return { status: 400, body: { ok: false, code: 'invalid_price', error: 'Preço máximo desejado inválido.' } };
    }
    const itemName = sanitizeText(payload.itemName, 80) || itemId;
    const ts = resolveNowMs(now);

    return runTx(() => {
      const existing = st.getWishlistEntry.get(accountId, itemId);
      if (!existing) {
        const currentCount = Number(st.countWishlistByAccount.get(accountId)?.cnt || 0);
        if (currentCount >= MARKET_MAX_WISHLIST_ITEMS) {
          return {
            status: 409,
            body: {
              ok: false,
              code: 'wishlist_full',
              error: `Limite de ${MARKET_MAX_WISHLIST_ITEMS} itens na lista de desejos atingido.`,
            },
          };
        }
      }
      st.upsertWishlistEntry.run(accountId, itemId, itemName, targetRes.value, ts);
      const saved = st.getWishlistEntry.get(accountId, itemId);
      const total = Number(st.countWishlistByAccount.get(accountId)?.cnt || 0);
      const lowest = st.itemActiveLowestAndCount.get(itemId, ts);
      const activeLowestPriceSob = lowest?.min_price === null || lowest?.min_price === undefined
        ? 0
        : Number(lowest.min_price);
      const targetMaxPriceSob = Number(saved.target_max_price_sob || 0);
      const hasMatch = activeLowestPriceSob > 0 && (targetMaxPriceSob === 0 || activeLowestPriceSob <= targetMaxPriceSob);
      return {
        status: 200,
        body: {
          ok: true,
          entry: {
            itemId: saved.item_id,
            itemName: saved.item_name,
            targetMaxPriceSob,
            createdAt: Number(saved.created_at || 0),
            activeLowestPriceSob,
            activeListingCount: Number(lowest?.cnt || 0),
            hasMatch,
          },
          total,
        },
      };
    });
  }

  function removeWishlist(account, rawItemIdInput) {
    const accountId = String(account?.id ?? '').trim();
    if (!accountId) {
      return { status: 401, body: { ok: false, code: 'invalid_session', error: 'Sessão inválida.' } };
    }
    const rawItemId = String(rawItemIdInput ?? '').trim();
    if (!ITEM_ID_RE.test(rawItemId)) {
      return { status: 400, body: { ok: false, code: 'invalid_item_id', error: 'Identificador de item inválido.' } };
    }
    const itemId = rawItemId.toLowerCase();
    const info = st.deleteWishlistEntry.run(accountId, itemId);
    return { status: 200, body: { ok: true, removed: info.changes > 0 } };
  }

  function getNotifications(accountId, { sinceId = 0, limit = 30 } = {}) {
    const id = String(accountId ?? '').trim();
    if (!id) {
      return { status: 401, body: { ok: false, code: 'invalid_session', error: 'Sessão inválida.' } };
    }
    const parsedSince = sinceId === '' || sinceId === null || sinceId === undefined ? 0 : parseStrictInt(sinceId);
    const safeSince = parsedSince !== null && parsedSince > 0 ? parsedSince : 0;
    const lim = Math.max(1, Math.min(100, Math.floor(Number(limit) || 30)));

    const rows = safeSince > 0
      ? st.listNotificationsSince.all(id, safeSince, lim)
      : st.listNotificationsInitial.all(id, lim);
    const unreadCount = Number(st.countUnreadNotifications.get(id)?.cnt || 0);
    const latestId = Number(st.latestNotificationId.get(id)?.latest_id || 0);

    return {
      status: 200,
      body: {
        ok: true,
        notifications: rows.map(formatNotification),
        unreadCount,
        latestId,
      },
    };
  }

  function markNotificationsRead(account, payload = {}) {
    const accountId = String(account?.id ?? '').trim();
    if (!accountId) {
      return { status: 401, body: { ok: false, code: 'invalid_session', error: 'Sessão inválida.' } };
    }
    if (!payload || typeof payload !== 'object' || Array.isArray(payload)) {
      return { status: 400, body: { ok: false, code: 'invalid_payload', error: 'Dados inválidos.' } };
    }
    const ts = resolveNowMs(now);

    if (Array.isArray(payload.ids)) {
      if (payload.ids.length > MAX_NOTIFICATION_BATCH_IDS) {
        return { status: 400, body: { ok: false, code: 'invalid_payload', error: `Máximo de ${MAX_NOTIFICATION_BATCH_IDS} IDs por vez.` } };
      }
      const cleanIds = [];
      for (const rawId of payload.ids) {
        const parsed = parseStrictInt(rawId);
        if (parsed === null || parsed < 1) {
          return { status: 400, body: { ok: false, code: 'invalid_payload', error: 'IDs de notificação inválidos.' } };
        }
        cleanIds.push(parsed);
      }
      let updated = 0;
      if (cleanIds.length > 0) {
        const uniqueIds = [...new Set(cleanIds)];
        const placeholders = uniqueIds.map(() => '?').join(', ');
        const info = db.prepare(`
          UPDATE market_notifications
          SET read_at = ?
          WHERE account_id = ? AND read_at IS NULL AND id IN (${placeholders})
        `).run(ts, accountId, ...uniqueIds);
        updated = info.changes;
      }
      const unreadCount = Number(st.countUnreadNotifications.get(accountId)?.cnt || 0);
      return { status: 200, body: { ok: true, updated, unreadCount } };
    }

    if (payload.upToId !== undefined && payload.upToId !== null && payload.upToId !== '') {
      const upToId = parseStrictInt(payload.upToId);
      if (upToId === null || upToId < 0) {
        return { status: 400, body: { ok: false, code: 'invalid_payload', error: 'upToId inválido.' } };
      }
      const updated = upToId > 0
        ? st.markNotificationsReadUpTo.run(ts, accountId, upToId).changes
        : 0;
      const unreadCount = Number(st.countUnreadNotifications.get(accountId)?.cnt || 0);
      return { status: 200, body: { ok: true, updated, unreadCount } };
    }

    return { status: 400, body: { ok: false, code: 'invalid_payload', error: 'Informe upToId ou ids.' } };
  }

  function subscribeStream(accountId, req, res, { lastEventId = 0 } = {}) {
    const id = String(accountId ?? '').trim();
    if (!id) {
      return { status: 401, streamed: false, body: { ok: false, code: 'invalid_session', error: 'Sessão inválida.' } };
    }
    let set = subscribers.get(id);
    if (set && set.size >= MARKET_MAX_STREAMS_PER_ACCOUNT) {
      return {
        status: 429,
        streamed: false,
        body: {
          ok: false,
          code: 'too_many_streams',
          error: `Limite de ${MARKET_MAX_STREAMS_PER_ACCOUNT} conexões em tempo real simultâneas atingido.`,
        },
      };
    }

    if (!set) {
      set = new Set();
      subscribers.set(id, set);
    }
    set.add(res);
    res.socket?.setTimeout?.(0);

    res.writeHead(200, {
      'Content-Type': 'text/event-stream; charset=utf-8',
      'Cache-Control': 'no-cache',
      Connection: 'keep-alive',
      'X-Accel-Buffering': 'no',
      ...CORS_HEADERS,
    });
    if (typeof res.flushHeaders === 'function') res.flushHeaders();
    writeSseChunk(id, res, ': connected\n\n');

    const safeLastId = Math.max(0, Math.floor(Number(lastEventId) || 0));
    if (safeLastId > 0) {
      for (const ev of eventRingBuffer) {
        if (ev.accountId === id && ev.eventId > safeLastId) {
          if (!writeSseChunk(id, res, formatSseFrame(ev))) break;
        }
      }
    }

    ensureKeepalive();

    let closed = false;
    const cleanup = () => {
      if (closed) return;
      closed = true;
      detachSubscriber(id, res);
    };
    req?.on?.('close', cleanup);
    res.on('close', cleanup);
    res.on('error', cleanup);

    return { status: 200, streamed: true };
  }

  function close() {
    if (keepaliveTimer !== null) {
      clearInterval(keepaliveTimer);
      keepaliveTimer = null;
    }
    pendingSseEvents = [];
    for (const [, set] of [...subscribers.entries()]) {
      for (const res of [...set]) {
        try {
          if (!res.writableEnded && !res.destroyed) res.end();
        } catch {
          // ignore close errors on already-aborted sockets
        }
      }
    }
    subscribers.clear();
  }

  return {
    listListings,
    getMyMarket,
    getItemStats,
    createListing,
    buyListing,
    cancelListing,
    claimMailboxItem,
    claimAllMailbox,
    claimDailyMission,
    expireStaleAuctions,
    listAuctions,
    createAuction,
    placeAuctionBid,
    buyoutAuction,
    cancelAuction,
    expireStaleBuyOrders,
    listBuyOrders,
    createBuyOrder,
    fulfillBuyOrder,
    cancelBuyOrder,
    getWishlist,
    upsertWishlist,
    removeWishlist,
    getNotifications,
    markNotificationsRead,
    subscribeStream,
    close,
  };
}

// =============================================================================
// HTTP HANDLER (/api/market/*)
// =============================================================================
async function readJsonBody(req, limit) {
  const declared = Number(req.headers['content-length'] || 0);
  if (declared > limit) throw Object.assign(new Error('Corpo grande demais.'), { status: 413, code: 'too_large' });
  const chunks = [];
  let total = 0;
  for await (const chunk of req) {
    total += chunk.length;
    if (total > limit) throw Object.assign(new Error('Corpo grande demais.'), { status: 413, code: 'too_large' });
    chunks.push(chunk);
  }
  const raw = Buffer.concat(chunks).toString('utf8');
  if (!raw) return {};
  try {
    const parsed = JSON.parse(raw);
    if (!parsed || typeof parsed !== 'object' || Array.isArray(parsed)) throw new Error('x');
    return parsed;
  } catch {
    throw Object.assign(new Error('JSON inválido.'), { status: 400, code: 'invalid_json' });
  }
}

function bearer(req) {
  const h = req.headers.authorization || '';
  const m = /^Bearer\s+([A-Za-z0-9_\-]{20,200})$/.exec(h);
  return m ? m[1] : null;
}

function queryToken(url) {
  const raw = String(url?.searchParams?.get('token') || '').trim();
  return TOKEN_RE.test(raw) ? raw : null;
}

function safeDecode(raw) {
  try {
    return decodeURIComponent(raw);
  } catch {
    throw Object.assign(new Error('Identificador inválido na URL.'), { status: 400, code: 'invalid_id' });
  }
}

export function createGlobalMarketHttpHandler(accountStore, marketStore, { trustProxy = false, limiter = createRateLimiter() } = {}) {
  function clientIp(req) {
    const remote = req.socket?.remoteAddress || 'unknown';
    if (LOOPBACK.has(remote)) {
      const real = String(req.headers['x-real-ip'] || '').trim();
      if (real && real.length <= 64) return real;
    }
    if (trustProxy) {
      const xff = String(req.headers['x-forwarded-for'] || '').split(',')[0].trim();
      if (xff) return xff;
    }
    return remote;
  }

  function send(res, status, body, extra = {}) {
    res.writeHead(status, {
      'Content-Type': 'application/json; charset=utf-8',
      'Cache-Control': 'no-store',
      ...CORS_HEADERS,
      ...extra,
    });
    res.end(JSON.stringify(body));
  }

  function enforceLimit(res, key, max, windowMs) {
    const rl = limiter.hit(key, max, windowMs);
    if (!rl.allowed) {
      send(
        res,
        429,
        {
          ok: false,
          code: 'rate_limited',
          error: `Aguarde ${rl.retryAfterSec}s antes de tentar novamente.`,
          retryAfterSec: rl.retryAfterSec,
        },
        { 'Retry-After': String(rl.retryAfterSec) },
      );
      return false;
    }
    return true;
  }

  return async function handle(req, res, pathname, url) {
    if (pathname !== '/api/market' && !pathname.startsWith('/api/market/')) return false;

    const method = req.method;
    const ip = clientIp(req);

    try {
      // ---- LEITURAS PUBLICAS ----
      if (method === 'GET' && pathname === '/api/market/listings') {
        const optToken = bearer(req);
        const optAuth = optToken ? accountStore.authenticate(optToken) : null;
        const out = marketStore.listListings({
          category: url.searchParams.get('category') || 'all',
          slot: url.searchParams.get('slot') || 'all',
          search: url.searchParams.get('q') ?? url.searchParams.get('search') ?? '',
          sort: url.searchParams.get('sort') || 'price_asc',
          limit: url.searchParams.get('limit') || 50,
          offset: url.searchParams.get('offset') || 0,
          deals: url.searchParams.get('deals') || '',
          hotDealsOnly: url.searchParams.get('hotDealsOnly') || '',
          viewerAccountId: optAuth?.account?.id || '',
        });
        send(res, out.status, out.body);
        return true;
      }

      if (method === 'GET' && pathname === '/api/market/auctions') {
        const out = marketStore.listAuctions({
          category: url.searchParams.get('category') || 'all',
          search: url.searchParams.get('q') ?? url.searchParams.get('search') ?? '',
          status: url.searchParams.get('status') || 'active',
          limit: url.searchParams.get('limit') || 50,
          offset: url.searchParams.get('offset') || 0,
        });
        send(res, out.status, out.body);
        return true;
      }

      if (method === 'GET' && pathname === '/api/market/buy-orders') {
        const out = marketStore.listBuyOrders({
          category: url.searchParams.get('category') || 'all',
          search: url.searchParams.get('q') ?? url.searchParams.get('search') ?? '',
          status: url.searchParams.get('status') || 'active',
          limit: url.searchParams.get('limit') || 50,
          offset: url.searchParams.get('offset') || 0,
        });
        send(res, out.status, out.body);
        return true;
      }

      let m;
      if (method === 'GET' && (m = /^\/api\/market\/item-stats\/([^/]+)$/.exec(pathname))) {
        const out = marketStore.getItemStats(safeDecode(m[1]));
        send(res, out.status, out.body);
        return true;
      }

      // ---- STREAM SSE (Bearer ou ?token=) ----
      if (method === 'GET' && pathname === '/api/market/stream') {
        const streamToken = bearer(req) || queryToken(url);
        const streamAuth = streamToken ? accountStore.authenticate(streamToken) : null;
        if (!streamAuth) {
          send(res, 401, { ok: false, code: 'invalid_session', error: 'Faça login online para ouvir notificações do Mercado Global.' });
          return true;
        }
        if (!enforceLimit(res, `market:stream:${streamAuth.account.id}:${ip}`, 20, 60_000)) return true;
        const rawLastId = req.headers['last-event-id'] ?? url.searchParams.get('lastEventId') ?? '0';
        const parsedLastId = parseStrictInt(Array.isArray(rawLastId) ? rawLastId[0] : rawLastId);
        const out = marketStore.subscribeStream(streamAuth.account.id, req, res, {
          lastEventId: parsedLastId !== null && parsedLastId > 0 ? parsedLastId : 0,
        });
        if (!out.streamed) send(res, out.status, out.body);
        return true;
      }

      // ---- ROTAS AUTENTICADAS ----
      const token = bearer(req);
      const auth = token ? accountStore.authenticate(token) : null;
      if (!auth) {
        send(res, 401, { ok: false, code: 'invalid_session', error: 'Faça login online para operar no Mercado Global.' });
        return true;
      }

      if (method === 'GET' && pathname === '/api/market/my') {
        const out = marketStore.getMyMarket(auth.account.id);
        send(res, out.status, out.body);
        return true;
      }

      if (method === 'POST' && pathname === '/api/market/listings') {
        if (!enforceLimit(res, `market:list:${auth.account.id}:${ip}`, 15, 60_000)) return true;
        const body = await readJsonBody(req, MAX_MARKET_BODY);
        const out = marketStore.createListing(auth.account, body);
        send(res, out.status, out.body);
        return true;
      }

      if (method === 'POST' && (m = /^\/api\/market\/listings\/([^/]+)\/buy$/.exec(pathname))) {
        if (!enforceLimit(res, `market:buy:${auth.account.id}:${ip}`, 30, 60_000)) return true;
        const body = await readJsonBody(req, MAX_MARKET_BODY);
        const out = marketStore.buyListing(auth.account, safeDecode(m[1]), body);
        send(res, out.status, out.body);
        return true;
      }

      if (method === 'POST' && (m = /^\/api\/market\/listings\/([^/]+)\/cancel$/.exec(pathname))) {
        if (!enforceLimit(res, `market:cancel:${auth.account.id}:${ip}`, 30, 60_000)) return true;
        const out = marketStore.cancelListing(auth.account, safeDecode(m[1]));
        send(res, out.status, out.body);
        return true;
      }

      if (method === 'POST' && pathname === '/api/market/auctions') {
        if (!enforceLimit(res, `market:auction-create:${auth.account.id}:${ip}`, 15, 60_000)) return true;
        const body = await readJsonBody(req, MAX_MARKET_BODY);
        const out = marketStore.createAuction(auth.account, body);
        send(res, out.status, out.body);
        return true;
      }

      if (method === 'POST' && (m = /^\/api\/market\/auctions\/([^/]+)\/bid$/.exec(pathname))) {
        if (!enforceLimit(res, `market:auction-bid:${auth.account.id}:${ip}`, 40, 60_000)) return true;
        const body = await readJsonBody(req, MAX_MARKET_BODY);
        const out = marketStore.placeAuctionBid(auth.account, safeDecode(m[1]), body);
        send(res, out.status, out.body);
        return true;
      }

      if (method === 'POST' && (m = /^\/api\/market\/auctions\/([^/]+)\/buyout$/.exec(pathname))) {
        if (!enforceLimit(res, `market:auction-buyout:${auth.account.id}:${ip}`, 20, 60_000)) return true;
        const body = await readJsonBody(req, MAX_MARKET_BODY);
        const out = marketStore.buyoutAuction(auth.account, safeDecode(m[1]), body);
        send(res, out.status, out.body);
        return true;
      }

      if (method === 'POST' && (m = /^\/api\/market\/auctions\/([^/]+)\/cancel$/.exec(pathname))) {
        if (!enforceLimit(res, `market:auction-cancel:${auth.account.id}:${ip}`, 30, 60_000)) return true;
        const out = marketStore.cancelAuction(auth.account, safeDecode(m[1]));
        send(res, out.status, out.body);
        return true;
      }

      if (method === 'POST' && pathname === '/api/market/buy-orders') {
        if (!enforceLimit(res, `market:order-create:${auth.account.id}:${ip}`, 15, 60_000)) return true;
        const body = await readJsonBody(req, MAX_MARKET_BODY);
        const out = marketStore.createBuyOrder(auth.account, body);
        send(res, out.status, out.body);
        return true;
      }

      if (method === 'POST' && (m = /^\/api\/market\/buy-orders\/([^/]+)\/fulfill$/.exec(pathname))) {
        if (!enforceLimit(res, `market:order-fulfill:${auth.account.id}:${ip}`, 30, 60_000)) return true;
        const body = await readJsonBody(req, MAX_MARKET_BODY);
        const out = marketStore.fulfillBuyOrder(auth.account, safeDecode(m[1]), body);
        send(res, out.status, out.body);
        return true;
      }

      if (method === 'POST' && (m = /^\/api\/market\/buy-orders\/([^/]+)\/cancel$/.exec(pathname))) {
        if (!enforceLimit(res, `market:order-cancel:${auth.account.id}:${ip}`, 30, 60_000)) return true;
        const out = marketStore.cancelBuyOrder(auth.account, safeDecode(m[1]));
        send(res, out.status, out.body);
        return true;
      }

      if (method === 'GET' && pathname === '/api/market/wishlist') {
        const out = marketStore.getWishlist(auth.account.id);
        send(res, out.status, out.body);
        return true;
      }

      if (method === 'POST' && pathname === '/api/market/wishlist') {
        if (!enforceLimit(res, `market:wishlist-add:${auth.account.id}:${ip}`, 40, 60_000)) return true;
        const body = await readJsonBody(req, MAX_MARKET_BODY);
        const out = marketStore.upsertWishlist(auth.account, body);
        send(res, out.status, out.body);
        return true;
      }

      if (method === 'DELETE' && (m = /^\/api\/market\/wishlist\/([^/]+)$/.exec(pathname))) {
        if (!enforceLimit(res, `market:wishlist-del:${auth.account.id}:${ip}`, 40, 60_000)) return true;
        const out = marketStore.removeWishlist(auth.account, safeDecode(m[1]));
        send(res, out.status, out.body);
        return true;
      }

      if (method === 'GET' && pathname === '/api/market/notifications') {
        const out = marketStore.getNotifications(auth.account.id, {
          sinceId: url.searchParams.get('sinceId') ?? '0',
          limit: url.searchParams.get('limit') ?? '30',
        });
        send(res, out.status, out.body);
        return true;
      }

      if (method === 'POST' && pathname === '/api/market/notifications/read') {
        if (!enforceLimit(res, `market:notif-read:${auth.account.id}:${ip}`, 60, 60_000)) return true;
        const body = await readJsonBody(req, MAX_MARKET_BODY);
        const out = marketStore.markNotificationsRead(auth.account, body);
        send(res, out.status, out.body);
        return true;
      }

      if (method === 'POST' && pathname === '/api/market/mailbox/claim-all') {
        if (!enforceLimit(res, `market:claim-all:${auth.account.id}:${ip}`, 15, 60_000)) return true;
        const out = marketStore.claimAllMailbox(auth.account);
        send(res, out.status, out.body);
        return true;
      }

      if (method === 'POST' && (m = /^\/api\/market\/mailbox\/([^/]+)\/claim$/.exec(pathname))) {
        if (!enforceLimit(res, `market:claim:${auth.account.id}:${ip}`, 30, 60_000)) return true;
        const out = marketStore.claimMailboxItem(auth.account, safeDecode(m[1]));
        send(res, out.status, out.body);
        return true;
      }

      if (method === 'POST' && (m = /^\/api\/market\/missions\/([^/]+)\/claim$/.exec(pathname))) {
        if (!enforceLimit(res, `market:mission-claim:${auth.account.id}:${ip}`, 30, 60_000)) return true;
        const out = marketStore.claimDailyMission(auth.account, safeDecode(m[1]));
        send(res, out.status, out.body);
        return true;
      }

      send(res, 404, { ok: false, code: 'not_found', error: 'Rota de mercado não encontrada.' });
      return true;
    } catch (err) {
      const status = err?.status || 500;
      send(res, status, { ok: false, code: err?.code || 'internal', error: status < 500 ? err.message : 'Erro interno.' });
      return true;
    }
  };
}
