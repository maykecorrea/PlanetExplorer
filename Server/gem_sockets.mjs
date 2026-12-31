// Planet Discover — Engaste de Gemas: espelho servidor das regras de Game/Assets/Scripts/Core/Items/GemSocketRules.cs
//
// O save do jogador sobe cifrado (ENC1/CHK1) e o servidor não tem a chave; por isso o cliente envia junto do
// save um MANIFESTO em texto (data.gems) com heróis, itens equipados, gemas engastadas e gemas na bolsa.
// Este módulo valida o manifesto com o catálogo exportado do Unity (catalog/gem_socket_catalog.json) e expõe a
// mesma matemática de engastar/remover/trocar para testes de paridade e para a rota /api/gems/validate.
//
// Regras (idênticas ao cliente):
//  1. Só ids gem_{rubi|safira|esmeralda|diamante|ametista|opala}_t{1..6} cabem em encaixes; qualquer família
//     encaixa em qualquer equipamento.
//  2. Encaixes por item = gemSlots do catálogo (0..5). Arma Única T6 (unique=true): 5 encaixes que despertam
//     nos Nv. 15/30/50/70/85 do herói.
//  3. Uma gema por encaixe; a gema fica vinculada ao item equipado (host).
//  4. Remover devolve a gema intacta à bolsa; trocar devolve a anterior à bolsa.
//  5. Desequipar/substituir o item devolve todas as gemas dele à bolsa.
//  6. Cristais do Destino (catálogo destinyCrystals): gemas lendárias ÚNICAS (≤1 somando bolsa + encaixes de toda a
//     party). Só cabem nos 7 encaixes do destino da Espada do Destino (índices destinySocketBase..+6, slot Weapon),
//     cada encaixe aceita SOMENTE o seu cristal; nunca entram em encaixes comuns e gemas comuns não entram neles.
//     Catálogo antigo (sem destinyCrystals) = cristais tratados como "not_a_gem" (comportamento legado).
import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const __dirname = path.dirname(fileURLToPath(import.meta.url));
export const GEM_CATALOG_PATH = path.join(__dirname, 'catalog', 'gem_socket_catalog.json');

export const GEM_ID_RE = /^gem_(rubi|safira|esmeralda|diamante|ametista|opala)_t([1-6])$/;
export const SOCKETABLE_SLOTS = Object.freeze([
  'Weapon', 'Shield', 'Armor', 'Shoulder', 'Forearm', 'Arm', 'LegShinKnee', 'Feet',
  'Headpiece', 'Necklace', 'Ring', 'Ring2', 'Gloves', 'HiddenWeapon', 'Pet',
]);
export const MAX_SOCKETS_PER_ITEM = 5;
export const UNIQUE_WEAPON_UNLOCK_LEVELS = Object.freeze([15, 30, 50, 70, 85]);
const MAX_HEROES = 64;
const MAX_BAG_QTY = 99 * 200;
const ITEM_ID_RE = /^[A-Za-z0-9_\-.]{1,96}$/;
export const DESTINY_SOCKET_COUNT = 7;
const DEFAULT_DESTINY_SOCKET_BASE = 100;
const BONUS_KEYS = ['atk', 'mag', 'def', 'mdef', 'str', 'int', 'dex', 'sta', 'speed', 'maxHp', 'maxMp', 'crit', 'hit', 'aspd', 'elemRes', 'debuffRes'];

export function isGemId(id) {
  return typeof id === 'string' && GEM_ID_RE.test(id.trim().toLowerCase());
}

export function loadGemCatalog(filePath = GEM_CATALOG_PATH) {
  const raw = JSON.parse(fs.readFileSync(filePath, 'utf8'));
  return normalizeCatalog(raw);
}

export function normalizeCatalog(raw) {
  const gems = new Map();
  for (const g of raw?.gems ?? []) {
    if (!isGemId(g?.id)) continue;
    const bonuses = {};
    for (const k of BONUS_KEYS) bonuses[k] = Number(g[k] ?? 0) || 0;
    gems.set(g.id.toLowerCase(), { id: g.id.toLowerCase(), family: g.family, tier: g.tier, name: g.name, bonuses });
  }
  const items = new Map();
  for (const it of raw?.items ?? []) {
    if (typeof it?.id !== 'string') continue;
    items.set(it.id.toLowerCase(), {
      id: it.id,
      slot: it.slot,
      gemSlots: Math.max(0, Math.min(MAX_SOCKETS_PER_ITEM, Number(it.gemSlots) | 0)),
      unique: !!it.unique,
    });
  }
  const unlock = Array.isArray(raw?.uniqueWeaponUnlockLevels) && raw.uniqueWeaponUnlockLevels.length === MAX_SOCKETS_PER_ITEM
    ? raw.uniqueWeaponUnlockLevels.map(Number) : [...UNIQUE_WEAPON_UNLOCK_LEVELS];
  const crystals = new Map();
  const destinySocketBase = Number.isInteger(raw?.destinySocketBase) ? raw.destinySocketBase : DEFAULT_DESTINY_SOCKET_BASE;
  for (const c of raw?.destinyCrystals ?? []) {
    if (typeof c?.id !== 'string' || !ITEM_ID_RE.test(c.id)) continue;
    const idx = Number(c.socketIndex);
    if (!Number.isInteger(idx) || idx < destinySocketBase || idx >= destinySocketBase + DESTINY_SOCKET_COUNT) continue;
    const bonuses = {};
    for (const k of BONUS_KEYS) bonuses[k] = Number(c[k] ?? 0) || 0;
    crystals.set(c.id.toLowerCase(), { id: c.id.toLowerCase(), fragment: Number(c.fragment) | 0, socketIndex: idx, name: c.name, bonuses });
  }
  const destinySwordId = typeof raw?.destinySwordId === 'string' ? raw.destinySwordId.toLowerCase() : null;
  // Itens protegidos (camada HISTÓRICO / ÚNICO + Pets): nunca vendidos, listados em loja nem descartados.
  const protectedItems = new Map();
  for (const p of raw?.protectedItems ?? []) {
    if (typeof p?.id !== 'string' || !ITEM_ID_RE.test(p.id)) continue;
    protectedItems.set(p.id.toLowerCase(), { id: p.id.toLowerCase(), reason: p.reason === 'pet' ? 'pet' : 'historical' });
  }
  for (const id of crystals.keys()) if (!protectedItems.has(id)) protectedItems.set(id, { id, reason: 'historical' });
  return { version: raw?.version ?? 1, gems, items, uniqueWeaponUnlockLevels: unlock, crystals, destinySwordId, destinySocketBase, protectedItems };
}

export function createGemRules(catalog) {
  const unlockLevels = catalog.uniqueWeaponUnlockLevels;
  const crystals = catalog.crystals ?? new Map();
  const destinyBase = catalog.destinySocketBase ?? DEFAULT_DESTINY_SOCKET_BASE;
  const swordId = catalog.destinySwordId ?? null;
  const lc = (v) => String(v ?? '').trim().toLowerCase();

  const protectedItems = catalog.protectedItems ?? new Map();
  /** Item histórico/Pet? (catálogo legado sem protectedItems = nada protegido além dos cristais conhecidos). */
  function protectedInfo(id) { return typeof id === 'string' ? protectedItems.get(lc(id)) ?? null : null; }
  /**
   * Valida uma ação de item vinda do cliente: sell | discard | list (estoque de loja) | trade.
   * Histórico/Pet → { ok:false, code:'item_protected', reason }.
   */
  function validateItemAction({ action, itemId } = {}) {
    if (!['sell', 'discard', 'list', 'trade'].includes(action)) return { ok: false, code: 'invalid_action' };
    if (typeof itemId !== 'string' || !ITEM_ID_RE.test(itemId)) return { ok: false, code: 'invalid_item_id' };
    const p = protectedInfo(itemId);
    if (p) return { ok: false, code: 'item_protected', reason: p.reason, itemId: p.id };
    return { ok: true, code: 'allowed', itemId: lc(itemId) };
  }

  function isCrystal(id) { return typeof id === 'string' && crystals.has(lc(id)); }
  /** Gema comum ou Cristal do Destino (o que pode ir num encaixe). */
  function isSocketable(id) { return isGemId(id) || isCrystal(id); }
  function isDestinyIndex(idx) { return Number.isInteger(idx) && idx >= destinyBase && idx < destinyBase + DESTINY_SOCKET_COUNT; }
  function isSword(itemId) { return !!swordId && lc(itemId) === swordId; }
  function expectedCrystal(idx) {
    for (const c of crystals.values()) if (c.socketIndex === idx) return c.id;
    return null;
  }
  function bonusesOf(id) {
    const k = lc(id);
    return catalog.gems.get(k)?.bonuses ?? crystals.get(k)?.bonuses ?? null;
  }

  function itemInfo(itemId) {
    return typeof itemId === 'string' ? catalog.items.get(lc(itemId)) ?? null : null;
  }

  /** Encaixes que o item pode ter (0 para pets protegidos sem encaixes no catálogo; null = item desconhecido do catálogo do servidor). */
  function maxSockets(itemId) {
    const it = itemInfo(itemId);
    if (!it) return protectedInfo(itemId)?.reason === 'pet' ? 0 : null;
    return it.unique ? MAX_SOCKETS_PER_ITEM : it.gemSlots;
  }

  function unlockedSockets(itemId, heroLevel) {
    const it = itemInfo(itemId);
    if (!it) return protectedInfo(itemId)?.reason === 'pet' ? 0 : null;
    if (!it.unique) return it.gemSlots;
    const lv = Number(heroLevel) || 1;
    return unlockLevels.filter((req) => lv >= req).length;
  }

  function emptyTotals() {
    const t = { count: 0 };
    for (const k of BONUS_KEYS) t[k] = 0;
    return t;
  }

  function aggregate(sockets) {
    const t = emptyTotals();
    for (const s of sockets) {
      const b = bonusesOf(s.gem);
      if (!b) continue;
      t.count++;
      if (isCrystal(s.gem)) t.destinyCrystals = (t.destinyCrystals ?? 0) + 1;
      for (const k of BONUS_KEYS) t[k] = Math.round((t[k] + b[k]) * 1000) / 1000;
    }
    return t;
  }

  /**
   * Valida o manifesto enviado com o save. Retorna { ok, errors, warnings, heroes: { heroId: totals } }.
   * errors = violação de regra (save recusado no modo enforce); warnings = itens fora do catálogo do servidor.
   */
  function validateManifest(manifest) {
    const errors = [];
    const warnings = [];
    const heroesOut = {};
    const err = (code, extra = {}) => { if (errors.length < 50) errors.push({ code, ...extra }); };

    if (manifest === undefined || manifest === null) return { ok: true, errors, warnings, heroes: heroesOut, skipped: true };
    if (typeof manifest !== 'object' || Array.isArray(manifest)) {
      err('invalid_manifest');
      return { ok: false, errors, warnings, heroes: heroesOut };
    }
    const heroes = Array.isArray(manifest.heroes) ? manifest.heroes : [];
    const bag = Array.isArray(manifest.bag) ? manifest.bag : [];
    if (heroes.length > MAX_HEROES) err('too_many_heroes', { count: heroes.length });

    const crystalCount = new Map(); // unicidade: bolsa + encaixes de todos os heróis ≤ 1
    const countCrystal = (id, n) => { const k = lc(id); crystalCount.set(k, (crystalCount.get(k) ?? 0) + n); };
    for (const b of bag) {
      const q = Number(b?.qty);
      if (isCrystal(b?.id)) {
        if (!Number.isInteger(q) || q < 0 || q > 1) err('bag_invalid_qty', { gem: String(b?.id ?? ''), qty: b?.qty });
        else countCrystal(b.id, q);
        continue;
      }
      if (!isGemId(b?.id)) err('bag_not_a_gem', { gem: String(b?.id ?? '') });
      else if (!catalog.gems.has(b.id.toLowerCase())) err('bag_unknown_gem', { gem: b.id });
      if (!Number.isInteger(q) || q < 0 || q > MAX_BAG_QTY) err('bag_invalid_qty', { gem: String(b?.id ?? ''), qty: b?.qty });
    }

    const seenHeroes = new Set();
    for (const h of heroes.slice(0, MAX_HEROES)) {
      const heroId = typeof h?.heroId === 'string' ? h.heroId.slice(0, 64) : '';
      if (!heroId) { err('hero_without_id'); continue; }
      if (seenHeroes.has(heroId)) { err('duplicate_hero', { heroId }); continue; }
      seenHeroes.add(heroId);
      const level = Number(h.level);
      if (!Number.isInteger(level) || level < 1 || level > 100) err('invalid_level', { heroId, level: h.level });

      const equipped = new Map();
      for (const e of Array.isArray(h.equipped) ? h.equipped : []) {
        if (!SOCKETABLE_SLOTS.includes(e?.slot)) { err('invalid_slot', { heroId, slot: e?.slot }); continue; }
        if (typeof e.itemId !== 'string' || !ITEM_ID_RE.test(e.itemId)) { err('invalid_item_id', { heroId, slot: e.slot }); continue; }
        if (equipped.has(e.slot)) { err('duplicate_slot', { heroId, slot: e.slot }); continue; }
        equipped.set(e.slot, e.itemId);
      }

      const valid = [];
      const used = new Set();
      const sockets = Array.isArray(h.sockets) ? h.sockets : [];
      const maxEntries = SOCKETABLE_SLOTS.length * MAX_SOCKETS_PER_ITEM + DESTINY_SOCKET_COUNT;
      if (sockets.length > maxEntries) err('too_many_sockets', { heroId, count: sockets.length });
      for (const s of sockets.slice(0, maxEntries)) {
        const where = { heroId, slot: s?.slot, index: s?.index };
        if (!SOCKETABLE_SLOTS.includes(s?.slot)) { err('invalid_slot', where); continue; }
        const crystal = isCrystal(s.gem);
        if (!crystal && !isGemId(s.gem)) { err('not_a_gem', { ...where, gem: String(s.gem ?? '') }); continue; }
        if (!crystal && !catalog.gems.has(s.gem.toLowerCase())) { err('unknown_gem', { ...where, gem: s.gem }); continue; }
        const host = equipped.get(s.slot);
        if (!host) { err('socket_without_item', where); continue; }
        if (s.host && String(s.host).toLowerCase() !== host.toLowerCase()) { err('host_mismatch', { ...where, host: s.host, equipped: host }); continue; }
        const idx = Number(s.index);
        if (isDestinyIndex(idx)) {
          if (s.slot !== 'Weapon' || !isSword(host)) { err('destiny_socket_requires_sword', where); continue; }
          if (!crystal) { err('destiny_socket_only_for_crystal', { ...where, gem: s.gem }); continue; }
          if (expectedCrystal(idx) !== lc(s.gem)) { err('wrong_destiny_crystal', { ...where, gem: s.gem, expected: expectedCrystal(idx) }); continue; }
          const key = `${s.slot}#${idx}`;
          if (used.has(key)) { err('duplicate_socket', where); continue; }
          used.add(key);
          countCrystal(s.gem, 1);
          valid.push(s);
          continue;
        }
        if (crystal) { err('crystal_needs_destiny_socket', { ...where, gem: s.gem }); continue; }
        if (!Number.isInteger(idx) || idx < 0 || idx >= MAX_SOCKETS_PER_ITEM) { err('socket_out_of_range', where); continue; }
        const key = `${s.slot}#${idx}`;
        if (used.has(key)) { err('duplicate_socket', where); continue; }
        used.add(key);
        const max = maxSockets(host);
        if (max === null) {
          warnings.push({ code: 'unknown_host_item', heroId, slot: s.slot, itemId: host });
          valid.push(s);
          continue;
        }
        if (idx >= max) { err('socket_out_of_range', { ...where, max }); continue; }
        const open = unlockedSockets(host, level);
        if (idx >= open) { err('socket_locked', { ...where, requiredLevel: unlockLevels[idx] }); continue; }
        valid.push(s);
      }
      heroesOut[heroId] = aggregate(valid);
    }
    for (const [id, n] of crystalCount) if (n > 1) err('destiny_crystal_duplicate', { gem: id, count: n });
    // Ações de item relatadas no manifesto (opcional): vender/descartar item histórico ou Pet é violação.
    for (const a of Array.isArray(manifest.itemActions) ? manifest.itemActions.slice(0, 200) : []) {
      const v = validateItemAction({ action: a?.action, itemId: a?.itemId });
      if (!v.ok) err(v.code === 'item_protected' ? 'protected_item_action' : v.code, { action: a?.action, itemId: String(a?.itemId ?? ''), reason: v.reason });
    }
    return { ok: errors.length === 0, errors, warnings, heroes: heroesOut };
  }

  // ---- Operações puras (paridade com GemSocketRules.TrySocket / TryUnsocket) --------------------
  // state = { level, equipped: { [slot]: itemId }, sockets: [{slot,index,gem,host}], bag: { [gemId]: qty } }
  function cloneState(st) {
    return {
      level: st.level,
      equipped: { ...st.equipped },
      sockets: (st.sockets ?? []).map((s) => ({ ...s })),
      bag: { ...st.bag },
    };
  }

  function socket(state, { slot, index, gem }) {
    const st = cloneState(state);
    if (isDestinyIndex(index) || isCrystal(gem)) return socketDestiny(st, state, { slot, index, gem });
    if (!isGemId(gem)) return { ok: false, code: 'not_a_gem', state };
    if (!catalog.gems.has(gem)) return { ok: false, code: 'unknown_gem', state };
    const host = st.equipped[slot];
    if (!host) return { ok: false, code: 'no_item_equipped', state };
    const max = maxSockets(host) ?? 0;
    if (max <= 0) return { ok: false, code: 'no_sockets', state };
    if (!Number.isInteger(index) || index < 0 || index >= max) return { ok: false, code: 'socket_out_of_range', state };
    if (index >= unlockedSockets(host, st.level)) return { ok: false, code: 'socket_locked', requiredLevel: unlockLevels[index], state };
    if (!(st.bag[gem] > 0)) return { ok: false, code: 'gem_not_owned', state };
    const i = st.sockets.findIndex((s) => s.slot === slot && s.index === index);
    const prev = i >= 0 ? st.sockets[i] : null;
    if (prev && prev.gem === gem && (!prev.host || prev.host === host)) return { ok: false, code: 'same_gem_already_socketed', state };
    st.bag[gem] -= 1;
    if (st.bag[gem] === 0) delete st.bag[gem];
    if (prev && isGemId(prev.gem)) st.bag[prev.gem] = (st.bag[prev.gem] ?? 0) + 1;
    const entry = { slot, index, gem, host };
    if (i >= 0) st.sockets[i] = entry; else st.sockets.push(entry);
    return { ok: true, code: prev ? 'replaced' : 'socketed', previous: prev?.gem ?? null, state: st };
  }

  function socketDestiny(st, state, { slot, index, gem }) {
    if (!isDestinyIndex(index)) return { ok: false, code: 'crystal_needs_destiny_socket', state };
    const host = st.equipped[slot];
    if (slot !== 'Weapon' || !host || !isSword(host)) return { ok: false, code: 'destiny_socket_requires_sword', state };
    if (!isCrystal(gem)) return { ok: false, code: 'destiny_socket_only_for_crystal', state };
    const expected = expectedCrystal(index);
    if (expected !== lc(gem)) return { ok: false, code: 'wrong_destiny_crystal', expected, state };
    if (!(st.bag[gem] > 0)) return { ok: false, code: 'gem_not_owned', state };
    const i = st.sockets.findIndex((s) => s.slot === slot && s.index === index);
    if (i >= 0 && lc(st.sockets[i].gem) === lc(gem)) return { ok: false, code: 'same_gem_already_socketed', state };
    st.bag[gem] -= 1;
    if (st.bag[gem] === 0) delete st.bag[gem];
    const entry = { slot, index, gem, host };
    if (i >= 0) st.sockets[i] = entry; else st.sockets.push(entry);
    return { ok: true, code: 'socketed', previous: null, state: st };
  }

  function unsocket(state, { slot, index }) {
    const st = cloneState(state);
    const i = st.sockets.findIndex((s) => s.slot === slot && s.index === index && s.gem);
    if (i < 0) return { ok: false, code: 'socket_already_empty', state };
    const gem = st.sockets[i].gem;
    st.sockets.splice(i, 1);
    if (isSocketable(gem)) st.bag[gem] = (st.bag[gem] ?? 0) + 1;
    return { ok: true, code: 'removed', gem, state: st };
  }

  /** Desequipar/trocar o item do slot: todas as gemas dele voltam à bolsa. */
  function returnAllFromSlot(state, slot) {
    const st = cloneState(state);
    const keep = [];
    let returned = 0;
    for (const s of st.sockets) {
      if (s.slot === slot) {
        if (isSocketable(s.gem)) { st.bag[s.gem] = (st.bag[s.gem] ?? 0) + 1; returned++; }
      } else keep.push(s);
    }
    st.sockets = keep;
    return { ok: true, returned, state: st };
  }

  function publicSummary() {
    return {
      version: catalog.version,
      maxSocketsPerItem: MAX_SOCKETS_PER_ITEM,
      uniqueWeaponUnlockLevels: unlockLevels,
      socketableSlots: SOCKETABLE_SLOTS,
      rules: [
        'Qualquer gema (6 famílias × T1..T6) encaixa em qualquer equipamento com encaixe livre.',
        'Encaixes por item = gemSlots do catálogo; Arma Única T6 desperta 5 encaixes nos Nv. 15/30/50/70/85.',
        'Engastar consome 1 gema da bolsa e vincula a gema ao item equipado.',
        'Remover devolve a gema intacta à bolsa, sem custo; trocar devolve a gema anterior.',
        'Desequipar ou substituir o item devolve todas as gemas dele à bolsa.',
        'Se a bolsa não comportar a devolução, a operação é recusada (nada se perde).',
        'Cristais do Destino: únicos, só nos 7 encaixes do destino da Espada do Destino (cada encaixe aceita só o seu cristal); remover é grátis.',
      ],
      destinySwordId: swordId,
      destinySocketBase: destinyBase,
      protectedItems: [...protectedItems.values()],
      destinyCrystals: [...crystals.values()].map((c) => ({ id: c.id, fragment: c.fragment, socketIndex: c.socketIndex, name: c.name, bonuses: c.bonuses })),
      gems: [...catalog.gems.values()].map((g) => ({ id: g.id, family: g.family, tier: g.tier, name: g.name, bonuses: g.bonuses })),
      socketableItemCount: catalog.items.size,
    };
  }

  return { maxSockets, unlockedSockets, validateManifest, socket, unsocket, returnAllFromSlot, aggregate, publicSummary, isCrystal, isSocketable, expectedCrystal, validateItemAction, protectedInfo };
}

let cachedRules;
/** Regras com o catálogo padrão (lazy). Devolve null se o catálogo não existir (validação desativada). */
export function getDefaultGemRules() {
  if (cachedRules !== undefined) return cachedRules;
  try {
    cachedRules = createGemRules(loadGemCatalog());
  } catch (e) {
    console.warn('[gems] catálogo de engaste indisponível — validação de gemas desativada:', e && e.code);
    cachedRules = null;
  }
  return cachedRules;
}

/** enforce (padrão) = recusa save inválido · report = aceita e devolve avisos · off = ignora o manifesto. */
export function gemValidationMode(env = process.env) {
  const m = String(env.PD_GEM_VALIDATION || 'enforce').toLowerCase();
  return m === 'report' || m === 'off' ? m : 'enforce';
}

// =============================================================================
// Regra Premium do engaste (Dez/2026): engastar/remover/fundir gemas pelo MENU, em qualquer lugar,
// é exclusivo Premium (accounts.is_premium). Sem Premium, só no Anão (venue 'dwarf_workshop').
// Espelho do cliente: Game/Assets/Scripts/Core/Items/GemWorkbenchAccess.cs.
// =============================================================================
export const GEM_WORKBENCH_VENUES = Object.freeze(['menu', 'dwarf_workshop']);
export const GEM_PREMIUM_REQUIRED_ERROR = 'Engastar, remover e fundir gemas pelo menu é exclusivo Premium. Visite o Anão na Oficina (Sala de Máquinas, Deck 02).';

/** undefined/null = cliente antigo (sem o campo); qualquer outro valor desconhecido conta como 'menu'. */
export function normalizeGemVenue(venue) {
  if (venue === undefined || venue === null || venue === '') return null;
  return String(venue).toLowerCase() === 'dwarf_workshop' ? 'dwarf_workshop' : 'menu';
}

export function isPremiumActive(row, now = new Date()) {
  if (!row || !(row.is_premium === 1 || row.is_premium === true)) return false;
  if (!row.premium_until) return true;
  const t = Date.parse(row.premium_until);
  return Number.isFinite(t) ? t > now.getTime() : false;
}

export function evaluateGemWorkbenchAccess({ isPremium = false, venue } = {}) {
  const v = normalizeGemVenue(venue) ?? 'menu';
  if (v === 'dwarf_workshop' || isPremium === true) return { ok: true, code: 'ok', venue: v };
  return { ok: false, code: 'premium_required', venue: v, error: GEM_PREMIUM_REQUIRED_ERROR };
}

/** Assinatura canônica dos engastes (herói/slot/índice/gema) para detectar mudança entre dois saves. */
export function gemSocketSignature(manifest) {
  if (!manifest || typeof manifest !== 'object' || !Array.isArray(manifest.heroes)) return '';
  const out = [];
  for (const h of manifest.heroes) {
    const heroId = typeof h?.heroId === 'string' ? h.heroId : '';
    for (const s of Array.isArray(h?.sockets) ? h.sockets : []) {
      out.push([heroId, s?.slot, Number(s?.index), String(s?.gem ?? '').toLowerCase()].join('|'));
    }
  }
  return out.sort().join(';');
}
